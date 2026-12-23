using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PopulousRemake
{
    internal sealed class InfernoJournal
    {
        // Simulation changes which deliberately alter saved trajectories need a new version.
        internal const int CurrentVersion = 9;
        private const int Magic = 0x464E4950;
        private const int MaxPayload = 64 * 1024 * 1024;
        private const int MaxCommands = 750000;
        private const int MaxTurns = 3000000;
        private readonly List<JournalOrder> entries=new();
        internal readonly int Seed;
        internal readonly bool Bonus, FullSpellbook;
        private bool visibleHeadAwards=true;
        internal readonly string DataRevision;
        internal IEnumerable<JournalOrder> Entries => entries;
        internal int CommandCount => entries.Count;
        internal int SavedTurn;
        internal string RecoveredPath;
        internal string Title=string.Empty;
        private static readonly Encoding NameEncoding=new UTF8Encoding(false,true);
        internal bool Paused;
        internal ulong SavedState;
        internal float CameraX,CameraZ,Heading,Distance;
        internal (float bearing,float cloudX,float cloudZ,float phase)? ArenaCamera;
        internal int[] Selection=Array.Empty<int>();
        internal int SelectedBoat=-1;
        internal const int GroupCount=6;
        internal int[][] NumberedGroups;
        internal const int MapPointCount=4;
        internal (float x,float z,float heading)?[] MapPoints;

        internal InfernoJournal(int seed,bool bonus,string dataRevision,bool fullSpellbook=false)
        {
            Seed=seed; Bonus=bonus || fullSpellbook; FullSpellbook=fullSpellbook; DataRevision=dataRevision;
        }

        internal void Add(JournalOrder order) => entries.Add(order);

        private static int ArgumentCount(InfernoOrder op) => op switch
        {
            InfernoOrder.ReleaseWaiters or InfernoOrder.FocusCharge or InfernoOrder.HoldGround or InfernoOrder.Stop or InfernoOrder.Cancel or InfernoOrder.ExitTower or InfernoOrder.ReleaseEscort or InfernoOrder.HutRecruit or InfernoOrder.ExposeSpy or InfernoOrder.RallyShaman => 1,
            InfernoOrder.RemoveSwamp or InfernoOrder.AllCharge or InfernoOrder.SkyBolt or InfernoOrder.FocusDragon or InfernoOrder.Attack or InfernoOrder.AttackBuilding or InfernoOrder.Worship or InfernoOrder.Charge or InfernoOrder.Build or
            InfernoOrder.Enter or InfernoOrder.Train or InfernoOrder.Gather or InfernoOrder.BurnTimber or InfernoOrder.Escort or InfernoOrder.Board or
            InfernoOrder.Disguise or InfernoOrder.Sabotage or InfernoOrder.Interrogate or InfernoOrder.Dismantle or InfernoOrder.SetDismantle or
            InfernoOrder.LeaveVehicle or InfernoOrder.ReleaseCrew or InfernoOrder.ReleaseResident or InfernoOrder.SendNearest or InfernoOrder.HutBuild or InfernoOrder.HutTrain or InfernoOrder.IdleGroup or InfernoOrder.GatheringIdle => 2,
            InfernoOrder.Move or InfernoOrder.GatheringMove or InfernoOrder.Preach or InfernoOrder.Sail or InfernoOrder.Land or InfernoOrder.Cast or InfernoOrder.Rally => 3,
            InfernoOrder.ApproachSpell or InfernoOrder.FollowUp => 4,
            InfernoOrder.Place => 5,
            InfernoOrder.Group or InfernoOrder.GatheringGroup or InfernoOrder.CommandList or InfernoOrder.AppendCommands or
            InfernoOrder.GatheringCommands or InfernoOrder.AppendGatheringCommands => -1,
            _ => throw new InvalidDataException("Unknown saved order.")
        };

        private static void CheckLength(InfernoOrder op,int count)
        {
            if ((op is InfernoOrder.CommandList or InfernoOrder.AppendCommands or InfernoOrder.GatheringCommands or InfernoOrder.AppendGatheringCommands) && (count<4 || count>1+3*FollowerCommandList.Capacity || (count-1)%3!=0))
                throw new InvalidDataException("Invalid follower command list length.");
            int expected=ArgumentCount(op);
            if(expected<0 ? count<3 || count>4098 : count!=expected)
                throw new InvalidDataException("Invalid saved order length.");
        }

        internal void Write(string path)
        {
            if(entries.Count>MaxCommands || SavedTurn>MaxTurns) throw new IOException("Match is too long for this save format.");
            using var buffer=new MemoryStream();
            using(var w=new BinaryWriter(buffer,Encoding.UTF8,true))
            {
                w.Write(Magic); w.Write(CurrentVersion); w.Write(Seed);
                foreach(char character in Title)if(char.IsControl(character))throw new InvalidDataException("Use a single-line save name.");
                byte[] title;
                try {title=NameEncoding.GetBytes(Title);}
                catch(EncoderFallbackException e){throw new InvalidDataException("Invalid save name.",e);}
                if(title.Length>128)throw new InvalidDataException("Save name is too long.");
                w.Write((byte)((Bonus ? 1 : 0) | (Paused ? 2 : 0) | (title.Length>0 ? 4 : 0) | (visibleHeadAwards ? 8 : 0) | (ArenaCamera.HasValue ? 16 : 0) | (NumberedGroups!=null ? 32 : 0) | (MapPoints!=null ? 64 : 0) | (FullSpellbook ? 128 : 0)));
                if(title.Length>0) {w.Write((byte)title.Length); w.Write(title);}
                byte[] revision=Encoding.ASCII.GetBytes(DataRevision);
                if(revision.Length!=64) throw new InvalidDataException("Invalid level fingerprint.");
                w.Write(revision); w.Write(SavedTurn); w.Write(SavedState);
                if(ArenaCamera is {} camera)
                {
                    w.Write(camera.bearing); w.Write(camera.cloudX); w.Write(camera.cloudZ); w.Write(camera.phase);
                }
                w.Write(CameraX); w.Write(CameraZ); w.Write(Heading); w.Write(Distance);
                w.Write(SelectedBoat); w.Write(Selection.Length);
                foreach(int slot in Selection)w.Write(slot);
                if(NumberedGroups!=null)
                {
                    if(NumberedGroups.Length!=GroupCount)throw new InvalidDataException("Invalid number of follower groups.");
                    foreach(var group in NumberedGroups)
                    {
                        int length=group?.Length ?? 0;
                        if(length>4096)throw new InvalidDataException("Invalid follower group length.");
                        w.Write(length);
                        if(group!=null)foreach(int member in group)w.Write(member);
                    }
                }
                if (MapPoints != null)
                {
                    if (MapPoints.Length != MapPointCount) throw new InvalidDataException("Invalid number of map points.");
                    foreach (var point in MapPoints)
                    {
                        w.Write(point.HasValue);
                        if (point is not {} view) continue;
                        w.Write(view.x); w.Write(view.z); w.Write(view.heading);
                    }
                }
                w.Write(entries.Count);
                foreach(var e in entries)
                {
                    CheckLength(e.Kind,e.Arguments.Length);
                    w.Write(e.Turn); w.Write((byte)e.Kind); w.Write((ushort)e.Arguments.Length);
                    foreach(int a in e.Arguments)w.Write(a);
                }
            }
            if(buffer.Length>MaxPayload) throw new IOException("Save exceeds the format size limit.");
            byte[] bytes=buffer.ToArray();
            using var sha=SHA256.Create();
            byte[] digest=sha.ComputeHash(bytes);
            string directory=Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(directory);
            string temporary=Path.Combine(directory,".inferno-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    output.Write(bytes,0,bytes.Length);
                    output.Write(digest,0,digest.Length);
                    output.Flush(true);
                }
                using var writerLock=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
                bool preserveBackup=string.Equals(RecoveredPath,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);
                if(File.Exists(path)) File.Replace(temporary,path,preserveBackup ? null : path+".bak");
                else File.Move(temporary,path);
                if(preserveBackup)RecoveredPath=null;
            }
            finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static (string name,int turn) ReadSlotSummary(string path)
        {
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            using var reader=new BinaryReader(file);
            var slot=ReadHeader(reader);
            return (slot.Title,slot.SavedTurn);
        }

        private static InfernoJournal ReadHeader(BinaryReader r)
        {
            int magic = r.ReadInt32(), savedVersion = r.ReadInt32();
            if (magic != Magic || savedVersion != CurrentVersion)
                throw new InvalidDataException("Open this save with the game build that created it.");
            int seed=r.ReadInt32();
            byte rules=r.ReadByte();
            // Normal saves keep their old header and replay rules. The high
            // bit marks an explicitly precharged bonus start.
            bool filled=(rules & 128)!=0;
            if(filled && (rules & 1)==0)throw new InvalidDataException("Unknown match options.");
            string title=string.Empty;
            if((rules & 4)!=0)
            {
                int length=r.ReadByte();
                if(length==0 || length>128)throw new InvalidDataException("Invalid save name length.");
                byte[] name=r.ReadBytes(length);
                if(name.Length!=length)throw new EndOfStreamException();
                try { title=NameEncoding.GetString(name); }
                catch(DecoderFallbackException e){throw new InvalidDataException("Invalid save name.",e);}
                foreach(char character in title)if(char.IsControl(character))throw new InvalidDataException("Invalid save name.");
            }
            var result=new InfernoJournal(seed,(rules & 1)!=0,Encoding.ASCII.GetString(r.ReadBytes(64)),filled)
                { Paused=(rules & 2)!=0, Title=title, visibleHeadAwards=(rules & 8)!=0 };
            if((rules & 32)!=0)result.NumberedGroups=new int[GroupCount][];
            if ((rules & 64)!=0) result.MapPoints=new (float,float,float)?[MapPointCount];
            result.SavedTurn=r.ReadInt32(); result.SavedState=r.ReadUInt64();
            if((rules & 16)!=0)
            {
                float bearing=r.ReadSingle(), cloudX=r.ReadSingle(), cloudZ=r.ReadSingle(), phase=r.ReadSingle();
                if(!Finite(bearing) || !Finite(cloudX) || !Finite(cloudZ) || !(phase>=0 && phase<1))
                    throw new InvalidDataException("Invalid saved arena view.");
                result.ArenaCamera=(bearing,cloudX,cloudZ,phase);
            }
            if(result.SavedTurn<0 || result.SavedTurn>MaxTurns) throw new InvalidDataException("Invalid saved turn.");
            return result;
        }

        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);

        internal static InfernoJournal Read(string path)
        {
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(file.Length<148 || file.Length>MaxPayload+32) throw new InvalidDataException("Invalid save size.");
            using var source=new BinaryReader(file);
            byte[] bytes=source.ReadBytes((int)file.Length-32), hash=source.ReadBytes(32);
            using var sha=SHA256.Create();
            byte[] actual=sha.ComputeHash(bytes);
            if(hash.Length!=32) throw new InvalidDataException("Truncated save.");
            for(int i=0;i<32;i++) if(hash[i]!=actual[i]) throw new InvalidDataException("Save checksum does not match.");
            using var input=new MemoryStream(bytes,false);
            using var r=new BinaryReader(input);
            var result=ReadHeader(r);
            result.CameraX=r.ReadSingle(); result.CameraZ=r.ReadSingle(); result.Heading=r.ReadSingle(); result.Distance=r.ReadSingle();
            if(!Finite(result.CameraX)||!Finite(result.CameraZ)||!Finite(result.Heading)||!Finite(result.Distance))
                throw new InvalidDataException("Invalid saved view.");
            result.SelectedBoat=r.ReadInt32();
            int selection=r.ReadInt32();
            if(selection<0 || selection>4096) throw new InvalidDataException("Invalid saved selection.");
            result.Selection=new int[selection];
            for(int i=0;i<selection;i++)result.Selection[i]=r.ReadInt32();
            if(result.NumberedGroups!=null)
                for(int i=0;i<GroupCount;i++)
                {
                    int length=r.ReadInt32();
                    if(length<0 || length>4096 || length>(input.Length-input.Position)/4)
                        throw new InvalidDataException("Invalid follower group length.");
                    var group=new int[length];
                    for(int member=0;member<length;member++)group[member]=r.ReadInt32();
                    result.NumberedGroups[i]=group;
                }
            if (result.MapPoints!=null)
                for (int i=0; i<MapPointCount; i++)
                {
                    if (!r.ReadBoolean()) continue;
                    float x=r.ReadSingle(),z=r.ReadSingle(),heading=r.ReadSingle();
                    if (!Finite(x) || !Finite(z) || !Finite(heading)) throw new InvalidDataException("Invalid saved map point.");
                    result.MapPoints[i]=(x,z,heading);
                }
            int count=r.ReadInt32(),previous=0;
            if(count<0 || count>MaxCommands || count>(input.Length-input.Position)/11)
                throw new InvalidDataException("Invalid order count.");
            for(int i=0;i<count;i++)
            {
                int t=r.ReadInt32();
                if(t<previous || t>result.SavedTurn) throw new InvalidDataException("Invalid order time.");
                previous=t;
                var op=(InfernoOrder)r.ReadByte();
                int length=r.ReadUInt16(); CheckLength(op,length);
                if(length>(input.Length-input.Position)/4) throw new InvalidDataException("Truncated order.");
                var args=new int[length];
                for(int n=0;n<length;n++)args[n]=r.ReadInt32();
                result.entries.Add(new JournalOrder(t,op,args));
            }
            if(input.Position!=input.Length) throw new InvalidDataException("Unexpected save tail.");
            return result;
        }

        internal void Restore(IslandSimulation sim,CancellationToken cancellation,Action<int> progress=null)
        {
            cancellation.ThrowIfCancellationRequested();

            if (sim.FirestormHead!=null) sim.FirestormHead.UseVisibleAwardTiming=visibleHeadAwards;
            int index=0;
            while(true)
            {
                while(index<entries.Count && entries[index].Turn==sim.TickNumber)
                {
                    var order=entries[index++];
                    try { sim.Orders.Replay(order); }
                    catch(Exception e) when(e is ArgumentOutOfRangeException || e is IndexOutOfRangeException || e is InvalidDataException)
                    {
                        throw new InvalidDataException($"This build could not replay an order on turn {order.Turn:N0}. Open this save in the build that created it.",e);
                    }
                }
                if(sim.TickNumber==SavedTurn) break;
                if((sim.TickNumber&127)==0) { cancellation.ThrowIfCancellationRequested(); progress?.Invoke(sim.TickNumber); }
                sim.Tick();
            }
            cancellation.ThrowIfCancellationRequested();
            if(index!=entries.Count || sim.InfernoStateFingerprint()!=SavedState)
                throw new InvalidDataException($"This build reached a different match state on turn {SavedTurn:N0}. Open this save in the build that created it.");
            sim.Orders.Journal=this;
        }
    }

    public sealed partial class IslandSimulation
    {
        // The journal is attached only after replay. Select the rules before the first tick.

        internal void ShowRestoredSpells()
        {
            foreach(var s in blastShots) BlastStarted?.Invoke(s);
            foreach(var s in pendingLightning) LightningStarted?.Invoke(s);
            foreach(var s in swarms) SwarmStarted?.Invoke(s);
            foreach(var s in conversions) ConvertStarted?.Invoke(s);
            foreach(var s in flattenCasts) FlattenStarted?.Invoke(s);
            foreach(var meteor in spellMeteors) MeteorStarted?.Invoke(meteor);
            foreach(var s in fireDisasters) FireDisasterStarted?.Invoke(s);
            foreach(var s in groundSpells) GroundSpellStarted?.Invoke(s);
            foreach(var h in hazards) HazardStarted?.Invoke(h.Cast);
            foreach(var h in fadingWinds) HazardStarted?.Invoke(h.Cast);
            foreach(var s in followerCasts)
            {
                if(s.Model==7) HypnotismStarted?.Invoke(s);
                else if(s.Model is 4 or 11) HazardStarted?.Invoke(s);
                else if(s.Model is 9 or 13) SummonStarted?.Invoke(s);
                else if(s.Model is 18 or 20 or 21) ExceptionalStarted?.Invoke(s);
                else EnchantmentStarted?.Invoke(s);
            }
        }

        internal ulong InfernoStateFingerprint()
        {
            ulong h=14695981039346656037UL;
            void Int(int v){unchecked {h=(h^(uint)v)*1099511628211UL;} }
            void Real(float f)=>Int(BitConverter.SingleToInt32Bits(f));
            void Person(SimUnit p)
            {
                Int((int)p.Tribe); Int((int)p.Role); Real(p.X); Real(p.Z); Int(p.Life); Int(p.MaxLife);
                if (p.GroundVelocityX!=0 || p.GroundVelocityZ!=0)
                { Int(0x50414345); Int(p.GroundVelocityX); Int(p.GroundVelocityZ); }
                if (p.VillageIdleTurns!=0) { Int(0x4A4F4253);Int(p.VillageIdleTurns); }
                if (p.HasSpecialAttacker) Int(0x52414e47);
                if (p.AutoVolley) Int(0x564f4c4c);
                if (p.HoldingGround) Int(0x484f4c44);
                if (p.CommandList is {} list)
                {
                    if (p.Advancing)
                    {
                        Int(0x4D415243); Int(p.SearchAgain);
                        if(p.PursuitOrigin is {} origin)
                        { Real(origin.X); Real(origin.Z); Int(origin.Turn); }
                    }
                    if (list.Gather) Int(0x47525043);
                    Int(0x4F524452); Int(list.Index); Int(list.Steps.Length);
                    foreach (var command in list.Steps)
                    {
                        Int((int)command.Action); Int(Orders.CommandArgument(command)); Int(command.Z);
                    }
                }
                if (p.WorkAction>=HutWorkAction.EnterHouseToBuild || p.WorkAction==HutWorkAction.Build && p.HutOrder?.IsDwelling==true && p.Tribe==Tribe.Blue)
                {
                    Int(0x43524557);Int((int)p.WorkAction);Int(p.NextHutAction);Real(p.WallX);Real(p.WallZ);
                }
                if (p.WorkAction==HutWorkAction.ClearFriendlyPerson)
                {
                    Int(0x504C4F54); Int(Orders.UnitId(p.PlotVisitor)); Int(p.WorkActionTurn);
                }
                if (p.ArrivalCell>=0) { Int(0x474F494E); Int(p.ArrivalCell); }
                if (p.InterruptedSettlement!=null)
                {
                    Int(0x484F4D45); Int(dwellings.IndexOf(p.InterruptedSettlement)); Int(Orders.UnitId(p.SettlementOpponent));
                    Int(p.DoorwayClashTurn);
                    if (p.Relief!=ReliefStage.None) { Int(0x47415445); Int((int)p.Relief); }
                }
                if (p.FirstRoofStrike>=0 && p.BuildingTarget?.Settlement?.Construction.Trainee!=null)
                {
                    Int(0x524F4F46); Int(p.FirstRoofStrike); Int(dwellings.IndexOf(p.BuildingTarget.Settlement));
                }
                if (p.BuildingTarget?.UnderConstruction==true)
                {
                    Int(0x504C414E); Int(dwellings.IndexOf(p.BuildingTarget.Settlement)); Int(p.BuildingDraw); Int(p.WorkUntil);
                    Int(p.BuildingTarget.Damage); Int(p.BuildingTarget.Destroyed?1:0);
                }
                if (p.Standing!=null) { Int(0x49444C45); Int(p.Standing.Cell); Int(p.Standing.Slot(p)); }
                Int(p.HasDestination?1:0); Int(p.GoalX); Int(p.GoalZ); Int(p.Sheltered?1:0);
                if (p.FinishCastingStep) Int(0x41494D21);
                if (p!=Shaman && TickNumber<=p.ResumeMovementAfterCast) Int(p.ResumeMovementAfterCast);
                if (p.BalloonDestination is {} flight)
                {
                    Int(0x464C5954); Int(flight.x); Int(flight.z); Int(boats.IndexOf(p.BoardingBoat??p.Boat));
                }
                if (p.VoyageBuilding!=null) { Int(0x4445434B); Int(WallOrderId(p.VoyageBuilding)); }
                if (p.VoyageTarget!=null)
                {
                    Int((int)p.VoyageTarget.Tribe); Real(p.VoyageTarget.X); Real(p.VoyageTarget.Z);
                    if (p.Boat?.IsBalloon==true && p.Role==UnitRole.Firewarrior) { Int(p.PursuitX); Int(p.PursuitZ); }
                }
                if(p.ResumeSermonsAt>TickNumber)Int(p.ResumeSermonsAt);
                if(p.GuardStation?.IsGuardPost==true)Int(p.GuardPatrolStep);
                Int(p.IsGhost?1:0); Int(p.IsInvisible?1:0); Int(p.IsShielded?1:0); Int(p.GuardedShaman==null?0:1);
            }
            Int(TickNumber); Int(SkirmishEnded?1:0); Int(LivingEnemies); Int(ActiveBraveCount);
            if (Shaman.HasDestination && Shaman.WalkingToPlayerDestination) Int(0x57414C4B);
            if (TickNumber<=Shaman.ResumeMovementAfterCast) Int(Shaman.ResumeMovementAfterCast);
            if (spellApproach is {} castOrder)
            {
                Int((int)InfernoOrder.ApproachSpell); Int(castOrder.Model); Real(castOrder.X); Real(castOrder.Z);
                Int(castOrder.AutoCast?1:0); Int(castOrder.NextSearchTurn); Int(castOrder.Dragon?.Id??-1);
            }
            if (defeatedTribes!=0) Int(defeatedTribes);
            for(int z=0;z<world.Size;z++)for(int x=0;x<world.Size;x++)Int(world.GetHeight(x,z));
            Person(Shaman); foreach(var p in braves) Person(p); foreach(var p in enemies) Person(p);
            for(int i=2;i<=21;i++){Int(SpellShots(i));Real(SpellRecharge(i));Int(IsChargingSpell(i)?1:0);}
            void Deflection(int model,Tribe owner,float x,float z,int turn,int altitude)
            {
                Int(0x53484C44); Int(model); Int((int)owner); Real(x); Real(z); Int(turn); Int(altitude);
            }
            foreach(var shot in blastShots)
                if(shot.IsDeflected) Deflection(2,shot.Owner,shot.TargetX,shot.TargetZ,shot.ImpactTurn,shot.TargetAltitude);
            foreach(var wind in followerCasts)
                if(wind.Flight.IsDeflected) Deflection(wind.Model,wind.Owner,wind.X,wind.Z,wind.ImpactTurn,wind.Flight.TargetAltitude);
            foreach(var swarm in swarms)
                if(swarm.Flight.IsDeflected) Deflection(5,swarm.Owner,swarm.TargetX,swarm.TargetZ,swarm.ImpactTurn,swarm.Flight.TargetAltitude);
            foreach(var hazard in hazards)
            {
                if (hazard.RemovalOrdered)
                {
                    Int(0x4D415253); Int(hazard.Cast.ImpactTurn); Real(hazard.X); Real(hazard.Z);
                }
                if(hazard.Cast.Flight.IsDeflected)
                    Deflection(hazard.Cast.Model,hazard.Cast.Owner,hazard.X,hazard.Z,hazard.Cast.ImpactTurn,hazard.Cast.Flight.TargetAltitude);
            }
            if (chargingBeforeFocus>=0) { Int(0x46524E45); Int(chargingBeforeFocus); }
            foreach(var s in dwellings)
            {
                Int((int)s.Tribe);Int(s.Model);Int(s.X);Int(s.Z);Int(s.Stage);Int(s.Wood);Int(s.WorkerCount);Int(s.Births);
                if(s.NextDefeatLoss>=0)Int(s.NextDefeatLoss);
                if(s.CrewClearTurn>=0){Int(0x43524557);Int(s.CrewClearTurn);}
                if(s.FirstResidentSearch!=0){Int(0x444F4F52);Int(s.FirstResidentSearch);}
            }
            if (conversions.Count > 0)
            {
                Int(0x434e5654); Int(recruitmentSeedPhase); Int(conversions.Count);
                foreach (var spell in conversions)
                {
                    Int((int)spell.Owner); Int(spell.StartTurn); Int(spell.ImpactTurn);
                    Real(spell.X); Real(spell.Z); Int(spell.NextPulse); Int(spell.ExpiresAt);
                }
            }
            foreach (var angel in angels)
            {
                Int(0x4452414b);Int(angel.Id);Int(angel.Life);Int(angel.Kills);Int(angel.DiedAt);
                Real(angel.X);Real(angel.Z);Real(angel.Altitude);Int(angel.Facing);Int(angel.TravelAngle);
                Int(angel.CapturedAt);Int(angel.HitTurn);Int(angel.GunnerTurn);Int(angel.BiteTurn);
                Int(Orders.UnitId(angel.LastGunner));Int(Orders.UnitId(angel.Target));Int(angel.Rival?.Id??-1);
                var hunt=angel.Hunt;
                Int((int)hunt.Current);Int(hunt.Speed);Int(hunt.Since);Int(hunt.Direction);
                Real(hunt.LiftAltitude);Real(hunt.DiveAltitude);
            }
            foreach (var roof in raisedBuildings)
                if (roof.HasSpecialAttacker) { Int(0x524f4f46); Int(roof.X); Int(roof.Z); }
            foreach (var site in settlingFoundations)
            {
                Int(0x464C4F52); Int(site.X); Int(site.Z); Int(site.FoundationAltitude ?? -1); Int(site.CollapseTurn);
                if (site.ChannelStart>=0) { Int(0x444F434B); Int(site.ChannelStart); }
            }
            foreach(var t in woodSources){Int(t.X);Int(t.Z);Int(t.Wood);}
            foreach(var b in boats)
            {
                Int((int)b.Tribe);Int(b.Model);Real(b.X);Real(b.Z);Int(b.Life);Int(b.Passengers.Count);
                if (b.CollisionWait>0) { Int(0x48554C4C);Int(b.CollisionWait);Int(b.CollisionTurn);Int(b.Speed); }
                if (b.Route!=null)
                {
                    Int(0x5341494C); Int(b.TravelStart); Int(b.NextCell); Int(b.Route.Count);
                    for (int j=b.NextCell;j<b.Route.Count;j++) Int(b.Route[j]);
                    Int(b.Landing.Count);
                    if (b.Landing.Count!=0)
                    {
                        Int(b.InlandX); Int(b.InlandZ); Int(b.BeachX); Int(b.BeachZ);
                        foreach (var rider in b.Landing) Int(Orders.UnitId(rider));
                    }
                }
            }
            foreach (var balloon in boats)
            {
                if (!balloon.IsBalloon || balloon.Passengers.Count!=0) continue;
                Int(0x42414C4C);Int(balloon.BalloonDriftTurn);Int(balloon.DriftSince);
                if (balloon.DriftSince>=0) { Int(balloon.DriftNextSearch);Real(balloon.DriftX);Real(balloon.DriftZ); }
            }
            foreach(var w in wildmen){Real(w.X);Real(w.Z);Int(w.IsWild?1:0);}
            if (spellTerritory!=null)
            {
                Int(0x54575244);
                for (int i=0;i<spellTerritory.Length;i++)
                    if (spellTerritory[i]!=0) { Int(i);Int(spellTerritory[i]); }
            }
            if (matakTowerWait>0 || matakBorderTowerAttacked || matakTowerMarchUsed ||
                GreenStrategyStage!=0 || YellowStrategyStage!=0)
            {
                Int(0x52414944); Int(GreenStrategyStage); Int(YellowStrategyStage);
                Int(matakTowerWait); Int(matakBorderTowerAttacked?1:0); Int(matakTowerMarchUsed?1:0);
            }
            if(computerOpenings!=null)foreach(var p in computerOpenings)
            {
                Int(p.Mana);Int(p.NextDecision);Int(p.NextProjectTurn);
                Int(p.NextConvert);Int(p.WildExpansion);Int(p.ConvertPaymentTurn);
                if (p.WildWalkUntil>=TickNumber) { Int(0x57494C44);Int(p.WildWalkUntil);Int(p.WildTargetX);Int(p.WildTargetZ); }
                if (p.BoatyardSearch>=0) { Int(0x444F434B);Int(p.BoatyardSearch);Int(p.BoatyardX);Int(p.BoatyardZ); }
                if (p.DefenceCell>=0) { Int(0x4350414C);Int(p.DefenceCell);Int(p.DefenceCount); }
                foreach (var spell in p.SpellEntries)
                    if (spell.Spent>0) { Int(0x43505253);Int(spell.Model);Int(spell.Spent);Int(spell.NextRefill); }
                if (p.VillageModel!=0)
                {
                    Int(0x504C4F54);Int(p.VillageModel);Int(p.VillageIndex);
                    Int(p.VillageFacing);Int(p.VillageX);Int(p.VillageZ);
                }
                for (int model=1;model<p.VillageRetry.Length;model++)
                    if (p.VillageRetry[model]>TickNumber) { Int(0x52504C54);Int(model);Int(p.VillageRetry[model]); }
                if (p.HomeTowerSearch>=0) { Int(0x484F4D45); Int(p.HomeTowerSearch); Int(p.HomeTowerFacing); }
                if (p.NextTowerOrder!=0 || p.TowerSearch>=0) { Int(0x464F5254); Int(p.NextTowerOrder); Int(p.TowerSearch); }
                if (lossesToBlue[(int)p.Owner]>0) { Int(0x4C415354); Int(lossesToBlue[(int)p.Owner]); Int(p.LastAttack ? 1 : 0); }
            }
            return h;
        }
    }
}
