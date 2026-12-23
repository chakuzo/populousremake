using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private enum ShorePage { None, Training, Title, Rematch, Restart }
        private ShorePage nextPage;
        private bool shoreRequested,trainingRequested;
        private int waitingFrame;
        internal ShoreRoom Table { get; private set; }
        internal bool InHarbour=>Table!=null &&
            Table.Stage is ShoreStage.Joining or ShoreStage.Loading or ShoreStage.Lobby or ShoreStage.Failed;
        internal bool MatchPaused=>Table?.Paused??SoloPaused;
        internal bool CanPause=>Table!=null ? Table.IsHost && Table.Stage==ShoreStage.Playing : CanPauseSolo;
        internal void EnterTraining()=>nextPage=ShorePage.Training;
        private void BeginTraining()
        {
            trainingRequested=false;
            SitAt(ShoreRoom.TrainingMatch(PlayerPrefs.GetString("ShoreName","Player")));
            Debug.Log("Training island ready.");
        }

        internal void ReturnToTitle()=>nextPage=ShorePage.Title;
        internal void ReturnToLobby()=>nextPage=ShorePage.Rematch;
        internal void RestartSkirmish()
        {
            if(Table?.CanRestartSolo==true)nextPage=ShorePage.Restart;
        }

        internal void SitAt(ShoreRoom room)
        {
            if(Sim!=null || Table!=null || room==null)throw new InvalidOperationException("Leave the current room first.");
            Table=room;
            ModelledSkirmish=true;
            if(!Table.IsHost)
            {
                Table.PresentTicket(ShorePass.Find(ShoreFolder,Table.Address,Table.PlayerName));
                Table.TicketIssued+=RememberShoreSeat;
            }
            Table.BeforeTurn+=RememberPositions;
            Table.AfterTurn+=AfterShoreTurn;
            Table.Rejected+=ShoreRejection;
            Table.Pulsed+=hud.ShoreBell;
            waitingFrame=0;
            hud.ResetMap();
            hud.ResetShoreWindows();
            if(Table.Stage==ShoreStage.Lobby)Debug.Log("Skirmish lobby ready.");
        }

        internal string ShoreFolder=>ShoreArchive.SaveFolder(System.IO.Path.GetDirectoryName(SlotPath(0)));

        private void RememberShoreSeat(string pass)
        {
            if(!ShorePass.Remember(ShoreFolder,Table.Address,Table.PlayerName,pass))
                Debug.LogWarning("Cannot remember the seat on disk. Keep the game open to reconnect.");
        }

        private void LeaveTable()
        {
            if(Table==null)return;
            Table.TicketIssued-=RememberShoreSeat;
            Table.BeforeTurn-=RememberPositions;
            Table.AfterTurn-=AfterShoreTurn;
            Table.Rejected-=ShoreRejection;
            Table.Pulsed-=hud.ShoreBell;
            Table.Dispose();
            Table=null;
        }

        private void AfterShoreTurn()
        {
            RecordBridgeEffects();
            PruneSelection();
        }

        private void ShoreRejection(InfernoOrder kind)
        {
            if(kind==InfernoOrder.Place)Message("This plot is no longer available.",showInWorld:true);
        }

        private void OpenMainMenu()
        {
            if(Sim!=null)ClearIsland();
            hud.ResetMap();
            hud.ResetShoreWindows();
            waitingForTitle=villageRequested=shoreRequested=false;
            waitingFrame=0;
            LoadError=Notice=null;
            VillageOpening=BonusSpellRules=FullSpellbook=false;
            // The title and lobby only need the installed soundtrack and button
            // feedback. Load a map, characters and battle audio once play starts.
            if(!island)
            {
                island=new GameObject("Main menu");
                music=island.AddComponent<IslandMusic>();
                music.Initialize(this,MusicVolume,MusicEnabled);
            }
            hud.OpenTitle();
            Debug.Log("Main menu ready.");
        }

        // Pump sockets while the lobby, loading barrier, pause menu, world
        // view and results are up. Only the room may advance a shore match.
        private bool AttendShores()
        {
            if(nextPage!=ShorePage.None)
            {
                var page=nextPage;
                nextPage=ShorePage.None;
                if(page==ShorePage.Restart)
                {
                    if(Table?.CanRestartSolo!=true)return true;
                    var fresh=Table.RestartSolo();
                    LeaveTable();
                    ClearIsland();
                    SitAt(fresh);
                }
                else if(page==ShorePage.Rematch)Table?.Rematch();
                else if(page==ShorePage.Training)BeginTraining();
                else if(page==ShorePage.Title)
                {
                    LeaveTable();
                    OpenMainMenu();
                    return true;
                }
            }
            if(Table==null)return false;
            Table?.Pump(Time.realtimeSinceStartupAsDouble);
            if(Table?.NeedsWorld==true)
            {
                if(waitingFrame==0)waitingFrame=Time.frameCount+1;
                else if(Time.frameCount>=waitingFrame)
                {
                    waitingFrame=0;
                    OpenIsland(Folder,false);
                    if(Sim==null)
                    {
                        string why=LoadError;
                        LeaveTable();
                        OpenMainMenu();
                        hud.ShoreError(why);
                    }
                    return true;
                }
            }
            if(Table?.Stage==ShoreStage.Loading && Sim!=null && Table.World==Sim)Table.Advance(0);
            if(!InHarbour)return false;
            if(Sim!=null && Table?.Stage is ShoreStage.Lobby or ShoreStage.Failed)
            {
                ClearIsland();
                hud.ResetMap();
                hud.ResetShoreWindows();
            }
            Video?.ConfineForEdges(false);
            pointerArt?.Release();
            if(Application.isFocused && Keyboard.current is {} keys)
            {
                if(keys.f11Key.wasPressedThisFrame)Video?.Resize();
                if(keys.escapeKey.wasPressedThisFrame)hud.HarbourBack();
            }
            return true;
        }
    }
}
