using System.Collections.Generic;
using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool HasPreachOrder;
        internal int SermonStart = -1, SermonGesture = 176, ResumeSermonsAt, StaggeredUntil;
        internal int PhraseStart=-1, NextPhraseCheck;
        internal uint PhraseRandom;
        internal int SermonX, SermonZ, ListenerSince, ListenerSeat, Conviction, SteadfastUntil;
        internal SimUnit ListeningTo, SermonTarget;
        internal float ListenerX, ListenerZ;

        internal int PreachingDraw(int turn)
        {
            if (ListeningTo != null)
            {
                // Do not slide across the ground on bent knees. The
                // first listening rows are closer than the outer ones.
                return Math.Abs(X-ListenerX)+Math.Abs(Z-ListenerZ)>.012f ? 40 : 144;
            }
            if (SermonStart < 0) return -1;
            int elapsed = turn - SermonStart;
            if (elapsed<3) return -1;
            if (elapsed<11) return 160;
            return PhraseStart>=0 && turn-PhraseStart<GestureLength ? SermonGesture : 168;
        }

        internal int GestureLength => SermonGesture==176 ? 10 : 18;

        internal int PreachingFrame(int turn,int draw)
        {
            if (SermonStart<0 || draw is not (160 or 168 or 176 or 184)) return -1;
            int age=turn-SermonStart;
            if (draw==160) return ((age-2)/2)&3;
            if (PhraseStart<0) return (age-11)%6;
            int frame=turn-PhraseStart;
            return draw==168 ? (frame-GestureLength+1)%6 : frame;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly Random sermonRandom = new Random(108);
        internal event Action<SimUnit, string> SermonSound;

        internal bool OrderPreach(SimUnit preacher, float x, float z,SimUnit target=null)
        {
            if (!IsFourTribeMatch || SkirmishEnded || preacher?.Role != UnitRole.Preacher || preacher.IsGhost || !InRoster(preacher) ||
                !CanAttend(preacher) || TickNumber<preacher.StaggeredUntil || BoundToFight(preacher) || float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return false;
            int px = GridRoutes.Nearest(x,world.Size), pz = GridRoutes.Nearest(z,world.Size);
            if (!TryMoveCell(ref px,ref pz)) return false;
            world.Buildings.Redirect(ref px,ref pz);
            if (preacher.Boat!=null && !SailToLand(preacher.Boat,px,pz,preacher)) return false;
            ClearCurrentOrder(preacher);
            preacher.ResumeSermonsAt=0;
            preacher.HasPreachOrder = true;
            preacher.SermonTarget=target;
            preacher.SermonX = px; preacher.SermonZ = pz;
            if (preacher.Boat==null) SetMoveGoal(preacher,px,pz);
            return true;
        }

        private static bool CanAttend(SimUnit unit,bool seated=false) => unit.IsAlive && !unit.IsDrowning && !unit.IsInsideHut &&
            (!unit.IsAirborne || seated && unit.FallingWithGround) &&
            !unit.GroundShoved && !unit.IsPanicking && !unit.InCombat;

        // A true Shaman or rival priest cannot be converted.
        internal static bool PriestCanFight(SimUnit target) =>
            target is { IsGhost:false } && (target.Role==UnitRole.Shaman ||
            target.UsesShoreClock && target.Role==UnitRole.Preacher);

        private void BreakConcentration(SimUnit priest)
        {
            // Reissuing the same order cannot erase a hit. Other speakers are
            // free to gather these listeners again on their next sermon.
            priest.StaggeredUntil=TickNumber+22;
            if(priest.SermonStart<0)return;
            CancelPreaching(priest);
            void Release(List<SimUnit> crowd)
            {
                foreach(var listener in crowd)
                {
                    if(listener.ListeningTo!=priest)continue;
                    listener.ListeningTo=null;
                    listener.Conviction=0;
                }
            }
            Release(braves);
            Release(enemies);
        }

        private static bool Preachable(SimUnit unit) =>
            unit.Role == UnitRole.Brave || unit.Role == UnitRole.Warrior || unit.Role == UnitRole.Firewarrior || unit.Role == UnitRole.Spy;

        private void CancelPreaching(SimUnit unit)
        {
            if (unit.SermonStart >= 0 || unit.HasPreachOrder)
            {
                unit.SermonStart = -1;
                unit.HasPreachOrder = false;
            }
            unit.SermonTarget=null;
            unit.Conviction=0;
            unit.ListeningTo = null;
        }

        private void AdvancePreaching()
        {
            if (SkirmishEnded && !ArmageddonActive) return;
            for (int i=0; i<ActiveBraveCount; i++) AdvancePreacher(braves[i]);
            for (int i=0; i<enemies.Count; i++) AdvancePreacher(enemies[i]);
            for (int i=0; i<ActiveBraveCount; i++) AdvanceListener(braves[i]);
            for (int i=0; i<enemies.Count; i++) AdvanceListener(enemies[i]);
        }

        private bool AtSermonSite(SimUnit preacher) =>
            CellDistance(preacher.X,preacher.Z,preacher.SermonX,preacher.SermonZ)<=.25f;

        // A click on a person follows that person. A click on the ground
        // reserves the site even when a crowd stops the speaker en route.
        private void PursueListener(SimUnit preacher,SimUnit target)
        {
            if (!target.IsAlive || Allied(target.Tribe,preacher.Tribe) || target.IsDrowning ||
                target.Boat!=null || target.IsInsideHut && !target.InGuardTower || !Preachable(target))
            {
                preacher.Stop();
                CancelPreaching(preacher);
                return;
            }
            if (InEarshot(preacher,target) || (TickNumber&3)!=0) return;
            int px=GridRoutes.Nearest(target.X,world.Size),pz=GridRoutes.Nearest(target.Z,world.Size);
            if (!TryMoveCell(ref px,ref pz)) return;
            world.Buildings.Redirect(ref px,ref pz);
            if (preacher.SermonX==px && preacher.SermonZ==pz) return;
            preacher.SermonX=px;
            preacher.SermonZ=pz;
            SetMoveGoal(preacher,px,pz);
        }

        private void AdvancePreacher(SimUnit preacher)
        {
            if (preacher.Role != UnitRole.Preacher || preacher.IsGhost) return;
            if (preacher.HasPreachOrder && preacher.IsAirborne &&
                (preacher.GroundContactTurn>=0 || blastThrows.Exists(jump=>jump.Unit==preacher && jump.WalkAfterLandingX>=0))) return;
            if ((!CanAttend(preacher,preacher.SermonStart>=0) && !preacher.InGuardTower) || preacher.HasAttackOrder || preacher.BuildingTarget != null)
            {
                CancelPreaching(preacher);
                return;
            }
            if(preacher.FallingWithGround || TickNumber<preacher.ResumeSermonsAt || TickNumber<preacher.StaggeredUntil)return;
            // A seated Preacher keeps his travel order and opens his book after landing.
            if (preacher.Boat!=null) return;
            var march=preacher.HasDestination ? GroundMarch(preacher) : null;
            bool guarding=preacher.GuardedShaman!=null || preacher.GuardStation?.IsGuardPost==true ||
                preacher.CommandList?.Patrol==true;
            if (preacher.HasDestination && !march.HasValue && !preacher.HasPreachOrder && !guarding) return;
            if (preacher.SermonStart < 0)
            {
                if (preacher.SermonTarget is {} target) PursueListener(preacher,target);
                bool arrived=preacher.HasPreachOrder && AtSermonSite(preacher);
                if (!preacher.InGuardTower && !arrived && !InviteListeners(preacher,true)) return;
                preacher.InterruptedMarch??=march;
                StartSermon(preacher);
            }
            int age = TickNumber - preacher.SermonStart;
            bool travelling=preacher.HasPreachOrder && (preacher.SermonTarget!=null || !AtSermonSite(preacher));
            if (age>=41 && (guarding || travelling || preacher.InterruptedMarch.HasValue) &&
                !HasSermonAudience(preacher) && !InviteListeners(preacher,true))
            {
                if (!travelling) CancelPreaching(preacher);
                else
                {
                    preacher.SermonStart=-1;
                    if (preacher.SermonTarget is {} target) PursueListener(preacher,target);
                    if (preacher.HasPreachOrder) SetMoveGoal(preacher,preacher.SermonX,preacher.SermonZ);
                }
                return;
            }
            if (age >= (preacher.InGuardTower ? 849 : 840) && !HasSermonAudience(preacher))
            {
                CancelPreaching(preacher);
                return;
            }
            if (InviteListeners(preacher,false) || HasSermonAudience(preacher))
            {
                RevealFollower(preacher);
                if ((age&7)==0) FaceFirstListener(preacher);
            }
            if (TickNumber==preacher.NextPhraseCheck)
            {
                // Original speakers each use a fixed phase on a 16-turn clock.
                // An occupied book gesture must finish before the next one can begin.
                preacher.NextPhraseCheck+=16;
                if (preacher.PhraseStart>=0 && TickNumber-preacher.PhraseStart<preacher.GestureLength) return;
                preacher.PhraseRandom=unchecked(preacher.PhraseRandom*1664525+1013904223);
                if ((preacher.PhraseRandom>>24)>=96) return;
                if (preacher.PhraseStart>=0) preacher.SermonGesture=(preacher.PhraseRandom&0x10000)==0 ? 176 : 184;
                preacher.PhraseStart=TickNumber;
                if (HasSermonAudience(preacher))
                    SermonSound?.Invoke(preacher,preacher.Tribe==Tribe.Blue ? "PREACH" : "ENEMY_PREACH");
            }
        }

        private void StartSermon(SimUnit preacher)
        {
            preacher.Stop();
            preacher.EscortStepping=false;
            // The garrison enters after the preaching pass on the preceding turn.
            preacher.SermonStart = TickNumber - (preacher.InGuardTower ? 1 : 0);
            preacher.SermonGesture = sermonRandom.Next(2)==0 ? 176 : 184;
            preacher.PhraseStart=-1;
            preacher.PhraseRandom=unchecked((uint)(TickNumber*7919+GridRoutes.Nearest(preacher.X,world.Size)*2654435761u+
                GridRoutes.Nearest(preacher.Z,world.Size)*2246822519u+(int)preacher.Tribe*257));
            preacher.NextPhraseCheck=TickNumber+11+(int)((preacher.PhraseRandom>>7)&15);
        }

        private bool HasSermonAudience(SimUnit preacher) =>
            braves.Exists(p=>p.IsAlive && p.ListeningTo==preacher) || enemies.Exists(p=>p.IsAlive && p.ListeningTo==preacher);

        private void FaceFirstListener(SimUnit preacher)
        {
            SimUnit closest=null;
            float distance=float.MaxValue;
            for (int i=0;i<ActiveBraveCount+enemies.Count;i++)
            {
                var person=i<ActiveBraveCount ? braves[i] : enemies[i-ActiveBraveCount];
                if (person.ListeningTo!=preacher) continue;
                float offset=CellDistance(preacher.X,preacher.Z,person.X,person.Z);
                if (offset>=distance) continue;
                distance=offset;
                closest=person;
            }
            if (closest!=null) Face(preacher,closest.X,closest.Z);
        }

        private static readonly (float x,float z)[] listeningPositions = ListeningPositions();

        private static (float x,float z)[] ListeningPositions()
        {
            var positions=new (float,float)[48];
            int seat=0;
            for (int ring=1;ring<=3;ring++)
            {
                int count=ring*8,radius=ring*256;
                for (int i=0;i<count;i++)
                {
                    double angle=(2048*i/count)*(Math.PI/1024);
                    positions[seat++]=((float)Math.Floor(radius*Math.Cos(angle)+1e-8)/512,
                        (float)Math.Floor(radius*Math.Sin(angle)+1e-8)/512);
                }
            }
            return positions;
        }

        private int ClosestListeningSeat(SimUnit preacher,SimUnit listener,ulong occupied,bool inPlace)
        {
            float dx=GridRoutes.Delta(preacher.X,listener.X,world.Size),dz=GridRoutes.Delta(preacher.Z,listener.Z,world.Size);
            int bestSeat=-1;
            float bestDistance=float.MaxValue;
            for(int i=0;i<listeningPositions.Length;i++)
            {
                if ((occupied & (1UL<<i))!=0) continue;
                if (inPlace) return i;
                var offset=listeningPositions[i];
                float x=dx-offset.x,z=dz-offset.z;
                float distance=x*x+z*z;
                if(distance>=bestDistance) continue;
                int cx=GridRoutes.Nearest(preacher.X+offset.x,world.Size),cz=GridRoutes.Nearest(preacher.Z+offset.z,world.Size);
                if (world.GetHeight(cx,cz)<=world.WaterHeight || world.Buildings.Contains(cx,cz)) continue;
                bestSeat=i;
                bestDistance=distance;
            }
            return bestSeat;
        }

        private const float SermonRadius=2.6f;
        private bool InEarshot(SimUnit speaker,SimUnit listener) => InEarshot(speaker,listener,out _);

        private bool InEarshot(SimUnit speaker,SimUnit listener,out bool inPlace)
        {
            inPlace=false;
            // Give a convert time to serve the new tribe. Overlapping rival
            // sermons otherwise recycle the same followers indefinitely.
            if (listener.SteadfastUntil>TickNumber) return false;
            float radius=speaker.InGuardTower ? 3.5f : SermonRadius;
            float distance=DistanceSquared(speaker,listener);
            if(!OnShores)return distance<=radius*radius;
            // Same four altitude bands as a Fire Warrior, half a cell each.
            // Reject distant candidates before sampling the terrain.
            if(distance>(radius+2)*(radius+2))return false;
            int height=TerrainSurface.SpellAltitude(world,speaker.X,speaker.Z);
            float reach=radius+.5f*VolleyElevationBonus(height);
            if(distance>reach*reach)return false;
            inPlace=distance>radius*radius || height-TerrainSurface.SpellAltitude(world,listener.X,listener.Z)>=128;
            if(!inPlace)return true;
            float dx=GridRoutes.Delta(speaker.X,listener.X,world.Size),dz=GridRoutes.Delta(speaker.Z,listener.Z,world.Size);
            return VolleyLineClear(speaker.X,speaker.Z,dx,dz,height+speaker.TowerDeckHeight,listener.TowerDeckHeight);
        }

        private bool InviteListeners(SimUnit preacher, bool scanOnly)
        {
            ulong seats=0;
            if (!scanOnly)
            {
                foreach (var p in braves) if (p.ListeningTo==preacher) seats |= 1UL<<p.ListenerSeat;
                foreach (var p in enemies) if (p.ListeningTo==preacher) seats |= 1UL<<p.ListenerSeat;
            }
            for (int i=0; i<ActiveBraveCount+enemies.Count; i++)
            {
                var listener = i<ActiveBraveCount ? braves[i] : enemies[i-ActiveBraveCount];
                // The defender can be in a formed pair before its own attack pose
                // starts. Pulling it out on every windup resets both the sermon
                // and the fight, keeping a whole crowd trapped indefinitely.
                if (listener.Boat!=null || listener.IsGhost || !Preachable(listener) || Allied(listener.Tribe,preacher.Tribe) ||
                    BoundToFight(listener) ||
                    !InEarshot(preacher,listener,out bool inPlace) || listener.IsDisguised && preacher.SermonTarget!=listener ||
                    (!CanAttend(listener) && !(listener.IsAlive && listener.InGuardTower))) continue;
                if (listener.ListeningTo!=null)
                {
                    // A second voice can reinforce a sermon already in progress.
                    if (listener.ListeningTo.Tribe==preacher.Tribe)
                    {
                        if (scanOnly) return true;
                        if (listener.ListeningTo!=preacher) RevealFollower(preacher);
                    }
                    continue;
                }
                // A voice can carry down a cliff even when the congregation
                // cannot walk up it. Reserve a seat without moving them.
                if (!inPlace && !Reachable(preacher,listener)) continue;
                if (scanOnly) return true;
                if (listener.IsDisguised) UnmaskSpy(listener);
                int seat=ClosestListeningSeat(preacher,listener,seats,inPlace);
                if (seat<0) break;
                var offset=listeningPositions[seat];
                float seatX=GridRoutes.Wrap(preacher.X+offset.x,world.Size);
                float seatZ=GridRoutes.Wrap(preacher.Z+offset.z,world.Size);
                seats |= 1UL<<seat;
                var march=listener.InterruptedMarch ?? GroundMarch(listener);
                var home=listener.HouseAlarmTurn>=0 ? listener.InterruptedSettlement : null;
                int alarm=listener.HouseAlarmTurn;
                ClearCurrentOrder(listener);
                if (home!=null)
                {
                    listener.InterruptedSettlement=home;
                    listener.HouseAlarmTurn=alarm;
                    listener.SettlementOpponent=preacher;
                }
                listener.InterruptedMarch=march;
                listener.Stop();
                listener.ListeningTo = preacher;
                listener.ListenerSince = TickNumber;
                listener.Conviction=0;
                listener.ListenerSeat=seat;
                listener.ListenerX=inPlace?listener.X:seatX;
                listener.ListenerZ=inPlace?listener.Z:seatZ;
            }
            return seats!=0;
        }

        private void AdvanceListener(SimUnit person)
        {
            var preacher=person.ListeningTo;
            if (preacher==null) return;
            if (person.Boat!=null || preacher.Boat!=null || !CanAttend(person,seated:true) || (!CanAttend(preacher,seated:true) && !preacher.InGuardTower) || preacher.SermonStart<0 || Allied(preacher.Tribe,person.Tribe) ||
                !InEarshot(preacher,person) || person.HasDestination || person.HasAttackOrder || person.BuildingTarget!=null)
            {
                person.Conviction=0;
                person.ListeningTo=null;
                return;
            }
            // The ground can settle under a listener, for example as the
            // starting platform levels. Pause until touchdown, without
            // erasing conviction. A real throw still breaks the sermon.
            if(person.FallingWithGround || preacher.FallingWithGround)return;
            float dx=GridRoutes.Delta(person.X,person.ListenerX,world.Size), dz=GridRoutes.Delta(person.Z,person.ListenerZ,world.Size);
            float scale=Math.Min(1f,.18f/Math.Max(.001f,(float)Math.Sqrt(dx*dx+dz*dz)));
            person.X=GridRoutes.Wrap(person.X+dx*scale,world.Size);
            person.Z=GridRoutes.Wrap(person.Z+dz*scale,world.Size);
            if(scale<1)Face(person,person.ListenerX,person.ListenerZ);
            else Face(person,preacher.X,preacher.Z);
            // A full sermon lasts ten seconds. Each nearby voice contributes
            // one turn of progress. Reinforcements start or stop helping live.
            int voices=1;
            void Hear(SimUnit other)
            {
                if (voices==4 || other==preacher || other.SermonStart<0 || other.Tribe!=preacher.Tribe ||
                    !other.IsAlive || !InEarshot(other,person)) return;
                voices++;
                RevealFollower(other);
            }
            foreach (var ally in braves) Hear(ally);
            foreach (var other in enemies) Hear(other);
            person.Conviction+=voices;
            if (person.Conviction<10*TicksPerSecond) return;
            var replacement=ChangeFollowerTribe(person,preacher.Tribe);
            if (replacement!=null)
            {
                replacement.ConversionFlashTurn = TickNumber;
                replacement.SeekingCamp=OnShores && replacement.Role==UnitRole.Brave;
                replacement.SteadfastUntil=TickNumber+12*TicksPerSecond;
                SermonSound?.Invoke(replacement,"CONVERT");
            }
        }
    }
}
