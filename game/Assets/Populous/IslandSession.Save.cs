using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private sealed class RestoredInferno
        {
            internal WorldMap Map;
            internal IslandSimulation Match;
            internal InfernoJournal Journal;
            internal bool PreviousSave;
            internal ushort[] InitialHeights;
        }

        private Task<RestoredInferno> infernoLoad;
        private CancellationTokenSource loadCancellation;
        private int loadingTurn, loadingTotal;
        private string saveDirectory = null;
        internal const int NamedInfernoSlots=8;
        private string SlotPath(int slot)
        {
            if(slot<0 || slot>NamedInfernoSlots)throw new ArgumentOutOfRangeException(nameof(slot));
            string root=saveDirectory ?? Path.Combine(Application.persistentDataPath,"Saves");
            return Path.Combine(root,slot==0 ? "Inferno.popsave" : $"Inferno-{slot:00}.popsave");
        }
        internal bool HasInfernoSave => HasSlot(0);
        internal bool HasSlot(int slot)
        {
            string path=SlotPath(slot);
            return File.Exists(path) || File.Exists(path+".bak");
        }
        internal (string name,int turn)? InfernoSlotInfo(int slot)
        {
            string path=SlotPath(slot);
            foreach(string candidate in new[]{path,path+".bak"})
            {
                if(!File.Exists(candidate))continue;
                try {return InfernoJournal.ReadSlotSummary(candidate);}
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is InvalidDataException) {}
            }
            return null;
        }
        internal bool LoadingInferno => infernoLoad!=null;
        private bool startingVillage;
        private const string VillageError="Could not prepare the village. Check your game files.";
        internal string LoadTitle => startingVillage?"Preparing village":"Restoring Inferno";
        internal string LoadProgress => loadingTotal>0 ? $"{Math.Min(100,100L*Volatile.Read(ref loadingTurn)/loadingTotal)}%" : "";

        private static string LevelRevision(string directory)
        {
            string levels=Path.Combine(directory,"levels");
            byte[] header=File.ReadAllBytes(Path.Combine(levels,"levl2023.hdr"));
            if(header.Length<92)throw new InvalidDataException("Inferno level header is incomplete.");
            using var sha=SHA256.Create();
            using var data=new MemoryStream();
            data.Write(header,0,header.Length);
            void Include(string file)
            {
                byte[] bytes=File.ReadAllBytes(Path.Combine(levels,file));
                data.Write(bytes,0,bytes.Length);
            }
            Include("levl2023.dat");
            for(int i=1;i<=3;i++)Include($"cpscr{header[88+i]:000}.dat");
            data.Position=0;
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }

        // Keep ordinary matches varied but allow exact solo test and replay
        // starts. Loading a saved game always uses its own recorded seed.
        private static int NewMatchSeed()
        {
            string[] args=Environment.GetCommandLineArgs();
            int index=System.Array.IndexOf(args,"--match-seed");
            if(index>=0 && index+1<args.Length && int.TryParse(args[index+1],out int seed))return seed;
            return Environment.TickCount;
        }

        private static IslandSimulation NewInfernoMatch(WorldMap map,string directory,int seed,bool bonus,bool fullSpellbook)
        {
            var spawns=map.BraveSpawns.Select(p=>((float)p.x,(float)p.y)).ToArray();
            var origin=map.ShamanSpawn;
            var sim=IslandSimulation.CreateFourTribeMatch(map,origin.x,origin.y,spawns,map.Opponents,seed);
            sim.ReserveReincarnationSites();
            sim.StartDwellings(map.Trees);
            sim.StartWildmen(map.Wildmen);
            if(map.FirestormHead is Vector2Int cell)
            {
                var t=map.GetWorshipTrigger(cell);
                sim.StartFirestormHead(cell.x,cell.y,t.PrayerTime,t.Occurrences,t.RequiredWorshippers,t.Reactivation);
            }
            sim.StartingSpells(bonus,fullSpellbook);
            sim.StartInfernoOpponents(InfernoOpening.Load(Path.Combine(directory,"levels")));
            sim.FaceBravesToward(origin.x,origin.y);
            sim.Orders.Journal=new InfernoJournal(seed,bonus,LevelRevision(directory),fullSpellbook);
            return sim;
        }

        internal bool TrySaveInferno() => SaveInfernoSlot(0,string.Empty);

        internal bool SaveInfernoSlot(int slot,string title)
        {
            if(!CanPauseSolo || Sim?.IsFourTribeMatch!=true || LoadingInferno) return false;
            var journal=Sim.Orders.Journal;
            if(journal==null) return false;
            try
            {
                journal.Title=title??string.Empty;
                journal.SavedTurn=Sim.TickNumber;
                journal.Paused=SoloPaused && !hud.PausedForSystemMenu;
                journal.SavedState=Sim.InfernoStateFingerprint();
                journal.CameraX=Rig.Focus.x;
                journal.CameraZ=Rig.Focus.y;
                journal.Heading=Rig.Heading;
                journal.Distance=Rig.SaveDistance;
                journal.ArenaCamera=ArenaView ? Rig.CaptureArena(Mathf.Clamp((float)(accumulated*IslandSimulation.TicksPerSecond),0,.99999f)) : null;
                journal.MapPoints=Array.Exists(Rig.MapPoints, point => point.HasValue) ? Rig.MapPoints : null;
                journal.Selection=selectedIndices.ToArray();
                journal.NumberedGroups=SaveGroups();
                journal.SelectedBoat=SelectedBoat==null ? -1 : Sim.Boats.ToList().IndexOf(SelectedBoat);
                journal.Write(SlotPath(slot));
                Message($"Inferno saved on turn {journal.SavedTurn:N0}.",showInWorld:true);
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                Message("Could not save Inferno. "+e.Message,showInWorld:true);
                return false;
            }
        }

        internal bool TryLoadInferno() => LoadInfernoSlot(0);

        internal bool LoadInfernoSlot(int slot)
        {
            if((!CanPauseSolo && !hud.AtTitle) || pendingJoin!=null || LoadingInferno || !HasSlot(slot))return false;
            try
            {
                string path=SlotPath(slot);
                bool backup=false;
                InfernoJournal journal;
                try { journal=InfernoJournal.Read(path); }
                catch(Exception e) when((e is IOException || e is InvalidDataException) && File.Exists(path+".bak"))
                {
                    journal=InfernoJournal.Read(path+".bak");
                    journal.RecoveredPath=Path.GetFullPath(path);
                    backup=true;
                }
                BeginInfernoLoad(journal,backup);
                return true;
            }
            catch(Exception e) when(e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                Message("Could not load Inferno. "+e.Message,showInWorld:true);
                return false;
            }
        }

        internal bool VillageOpening { get; private set; }

        internal bool StartCoastalVillage()
        {
            if(LoadingInferno || pendingJoin!=null || Sim!=null && !CanPauseSolo)return false;
            try
            {
                BeginInfernoLoad(null,false);
                waitingForTitle=false;
                return true;
            }
            catch(Exception e) when(e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("The coastal village could not open. "+e.Message);
                if(Sim==null && !hud.AtTitle)waitingForTitle=true;
                else ReportLoadMessage(VillageError);
                return false;
            }
        }

        private void BeginInfernoLoad(InfernoJournal journal,bool backup)
        {
            // A null journal means the optional village opening. It uses the
            // same background simulation and progress screen as a saved game.
            var directory=Folder;
            var map=WorldMap.Load(directory,23);
            var initialHeights=map.CopyHeights();
            var match=NewInfernoMatch(map,directory,journal?.Seed??CoastalVillage.Seed,
                                      journal?.Bonus??true,journal?.FullSpellbook??true);
            if(journal!=null)
            {
                if(match.Orders.Journal.DataRevision!=journal.DataRevision)
                    throw new InvalidDataException("This save uses different Inferno level or computer files.");
                match.Orders.Journal=null;
            }
            startingVillage=journal==null;
            loadingTurn=0;
            loadingTotal=journal?.SavedTurn??CoastalVillage.Takeover;
            loadCancellation=new CancellationTokenSource();
            CancellationToken cancellation=loadCancellation.Token;
            infernoLoad=Task.Run(()=>
            {
                void Progress(int t)=>Volatile.Write(ref loadingTurn,t);
                if(journal==null)journal=CoastalVillage.Prepare(match,cancellation,Progress);
                else journal.Restore(match,cancellation,Progress);
                return new RestoredInferno { Map=map, Match=match, Journal=journal, PreviousSave=backup, InitialHeights=initialHeights };
            },cancellation);
        }

        private bool UpdateInfernoLoad()
        {
            if(infernoLoad==null)return false;
            if(!infernoLoad.IsCompleted)return true;
            bool village=startingVillage;
            startingVillage=false;
            var finished=infernoLoad;
            infernoLoad=null;
            bool cancelled=loadCancellation.IsCancellationRequested;
            loadCancellation.Dispose();
            loadCancellation=null;
            try
            {
                var state=finished.GetAwaiter().GetResult();
                if(cancelled)throw new OperationCanceledException();
                soloMap=SoloMap.Inferno;
                BonusSpellRules=state.Journal.Bonus;
                FullSpellbook=state.Journal.FullSpellbook;
                OpenIsland(Folder,false,state);
                if(village && VillageOpening && Sim!=null)BeginBuildingTour();
                if(!village && Sim!=null) Message((state.PreviousSave ? "Restored the previous save" : "Inferno restored")+$" on turn {state.Journal.SavedTurn:N0}.",showInWorld:true);
            }
            catch(OperationCanceledException) { Failure("Load cancelled."); }
            catch(Exception e) { Failure(village?VillageError:"Could not restore Inferno. "+e.Message); Debug.LogWarning(e.Message); }

            void Failure(string reason)
            {
                if(village && Sim==null && !hud.AtTitle)
                {
                    waitingForTitle=true;
                    Open(Folder);
                }
                ReportLoadMessage(reason);
            }
            return true;
        }

        private void ReportLoadMessage(string detail)
        {
            hud.ShowLoadMessage(detail);
            Message(detail,showInWorld:true);
        }

        internal void CancelInfernoLoad() => loadCancellation?.Cancel();

        internal bool RestoringSpellViews { get; private set; }

        private void RestoreInfernoView(InfernoJournal journal)
        {
            LoadGroups(journal.NumberedGroups);
            selectedIndices.Clear();
            foreach(int index in journal.Selection)
                if(index>=0 && index<=Sim.MyPeopleCount && UnitAt(index).IsAlive && !selectedIndices.Contains(index))
                    selectedIndices.Add(index);
            if(selectedIndices.Count>0)selectedIndex=selectedIndices[0];
            SelectedBoat=journal.SelectedBoat>=0 && journal.SelectedBoat<Sim.Boats.Count ? Sim.Boats[journal.SelectedBoat] : null;
            Rig.RestoreView(journal.CameraX,journal.CameraZ,journal.Heading,journal.Distance);
            if (journal.MapPoints != null) Array.Copy(journal.MapPoints,Rig.MapPoints,InfernoJournal.MapPointCount);
            if (ArenaView)
            {
                float phase = journal.ArenaCamera?.phase ?? 0;
                accumulated = phase / IslandSimulation.TicksPerSecond;
                var center = Sim.ArenaCenter;
                Rig.RestoreArena(center.x,center.z,Sim.ArenaAge+phase,Sim.ArenaCountdown-phase,journal.ArenaCamera);
                Rig.Position(landscape);
            }
            else Rig.Position(landscape);
            RememberPositions();
            PoseFollowers(1);
            UpdateFollowerSelection();
            RestoringSpellViews=true;
            try { Sim.ShowRestoredSpells(); }
            finally { RestoringSpellViews=false; }
            if(journal.Paused && !SoloPaused)ToggleSoloPause();
        }
    }
}
