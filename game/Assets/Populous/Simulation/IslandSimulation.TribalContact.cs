using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal (int x,int z,int arrival,bool player)? InterruptedMarch;
        internal int MarchLookPhase;
        internal StoneHead InterruptedShrine;
    }

    public sealed partial class IslandSimulation
    {
        // The unlocked Inferno tribes pursue each other locally, even with no issued attack.
        // Four-cell buckets cover local melee and the longer Firewarrior shot.
        private List<SimUnit>[] localFighters;
        private int contactWidth;
        private int marchPhase;
        // The next person created scanned one turn earlier on the four-turn clock.
        internal int NextMarchLookPhase() => marchPhase=(marchPhase+3)&3;
        private readonly HashSet<SimUnit> contactClaims = new HashSet<SimUnit>();
        private const int ContactBucketSize = 4;
        private const float LocalPursuitRange = 3f;
        private const float PriestChallengeRange = 1.35f;

        private (int x,int z,int arrival,bool player)? GroundMarch(SimUnit person)
        {
            if (!person.HasDestination || (OnShores || person.Tribe==Tribe.Blue) && !person.WalkingToPlayerDestination ||
                person.HasAttackOrder || person.BuildingTarget!=null || person.HutOrder!=null || person.ManualTimber ||
                person.BoardingBoat!=null || person.Boat!=null || person.GuardStation!=null || person.GuardedShaman!=null ||
                person.Patrol!=null || person.VoyageTarget!=null || person.DepartingSchool!=null || HasWorshipOrder(person) ||
                person.HasPreachOrder || person.SabotageTarget!=null || person.ArsonWood!=null || person.InterrogateTarget!=null)
                return null;
            return (person.GoalX,person.GoalZ,person.ArrivalCell,person.WalkingToPlayerDestination);
        }

        private void ResumeInterruptedMarch(SimUnit person)
        {
            if (person.InterruptedMarch is not { } goal || person.HasAttackOrder || person.InCombat ||
                person.TribalFight!=null || person.IsAirborne || person.GroundShoved || person.IsPanicking ||
                person.HasPreachOrder || person.SermonStart>=0 || person.ListeningTo!=null) return;
            person.InterruptedMarch=null;
            if (!person.IsAlive || person.IsDrowning || person.IsInsideHut || person.Boat!=null) return;
            SetMoveGoal(person,goal.x,goal.z);
            person.WalkingToPlayerDestination=goal.player && person.HasDestination;
            person.ArrivalCell=goal.arrival;
        }

        private void FindIdleTribalOpponents()
        {
            int phase=TickNumber&3;
            bool idleScan=phase==2 || OnShores && phase==0;
            bool MarchDue(SimUnit person) => person.HasDestination && !person.HasAttackOrder && person.MarchLookPhase==phase &&
                (person.Role is UnitRole.Warrior or UnitRole.Brave or UnitRole.Preacher ||
                 person.Advancing && (person.Role is UnitRole.Shaman or UnitRole.Spy) ||
                 person.Role==UnitRole.Firewarrior && TickNumber>=person.NextFireTurn);
            if (!idleScan && !MarchDue(Shaman) && !braves.Exists(MarchDue) && !enemies.Exists(MarchDue)) return;
            if (localFighters == null)
            {
                contactWidth = (world.Size + ContactBucketSize - 1) / ContactBucketSize;
                localFighters = new List<SimUnit>[contactWidth * contactWidth];
            }
            foreach (var cell in localFighters) cell?.Clear();
            contactClaims.Clear();
            Add(Shaman);
            foreach (var follower in braves) Add(follower);
            foreach (var rival in enemies) Add(rival);
            Look(Shaman);
            foreach (var follower in braves) Look(follower);
            foreach (var rival in enemies) Look(rival);

            int Bucket(float position) => GridRoutes.Wrap((int)Math.Floor(position),world.Size)/ContactBucketSize;

            void Add(SimUnit person)
            {
                if (!person.IsAlive || person.IsDrowning || person.IsAirborne || person.IsInsideHut ||
                    person.IsPanicking || person.GroundShoved) return;
                int index = Bucket(person.X)+Bucket(person.Z)*contactWidth;
                (localFighters[index] ??= new List<SimUnit>()).Add(person);
            }
            void Look(SimUnit person)
            {
                var shrine=ShrineOrder(person);
                bool guardingShrine=shrine!=null && NearShrine(person,shrine,4f);
                if (person.HasDestination && !guardingShrine ? !MarchDue(person) : !idleScan) return;
                bool worshipping=shrine!=null || HasWorshipOrder(person);
                var march=person.HasDestination ? GroundMarch(person) : null;
                bool meetsWhileWalking=march.HasValue;
                bool advancing=meetsWhileWalking && person.Advancing;
                bool ranged=person.Role==UnitRole.Firewarrior;
                var escort=OnShores && person.GuardedShaman is {IsAlive:true} ? person.GuardedShaman : null;
                bool passingShot=OnShores && ranged && !worshipping && !advancing &&
                    (meetsWhileWalking || person.GuardStation?.IsGuardPost==true || person.CommandList?.Patrol==true ||
                    person.Patrol!=null || person.GuardedShaman!=null);
                if(passingShot && TickNumber<person.NextFireTurn)return;
                bool idleBook=OnShores && person.Role==UnitRole.Preacher && person.SermonStart>=0 &&
                    !HasSermonAudience(person) && !person.HasDestination;
                bool freeGuard=(OnShores || person.Tribe==Tribe.Blue) &&
                    !meetsWhileWalking && !worshipping && person.Patrol==null && person.CommandList==null &&
                    person.InterruptedMarch==null && person.InterruptedSettlement==null;
                if (advancing && TickNumber<person.SearchAgain) return;
                if (!CanAttend(person) || person.AfterFight!=null || person.HouseAlarmTurn>=0 || person.IsGhost || person.IsInvisible || person.IsDisguised || person.DisguiseReady>=0 ||
                    person.HasDestination && !meetsWhileWalking && !guardingShrine && !passingShot && escort==null || person.ManualTimber || person.HasAttackOrder || person.BuildingTarget != null || person.HutOrder != null ||
                    person.Boat != null || person.BoardingBoat != null || !passingShot && (person.GuardStation != null || person.GuardedShaman != null && escort==null) || person.InterrogateTarget != null ||
                    person.SabotageTarget != null || person.ArsonWood != null || !idleBook && (person.SermonStart >= 0 || person.HasPreachOrder) || person.ListeningTo != null ||
                    TickNumber < person.ContactAfter ||
                    person.Role == UnitRole.Shaman && (Casting(person) ||
                    RivalCastAge(person.Tribe) >= 0 || FollowerCastAge(person.Tribe) >= 0 || ConvertCastAgeFor(person.Tribe) >= 0)) return;
                int cx = Bucket(person.X), cz = Bucket(person.Z);
                int priority=int.MaxValue;
                int marchRadius=meetsWhileWalking && ranged ? MarchingVolleyCells(person) : 0;
                float range=ranged ? GroundVolleyRange(person) : LocalPursuitRange;
                // Free villagers protect their neighbourhood, with short
                // routes so they do not try to walk round the bay.
                bool defend=(freeGuard || escort!=null) && !person.HoldingGround &&
                    person.Role is UnitRole.Brave or UnitRole.Warrior or UnitRole.Preacher;
                if(defend || guardingShrine && !ranged)range=4.75f;
                if(OnShores && defend)range=person.Role==UnitRole.Warrior?7.5f:6.5f;
                if(person.HoldingGround && !ranged)range=ContactRange;
                // Idle Shamans and Spies hold, even when the other is within
                // striking distance. An incoming fighter can still engage them.
                bool retaliatesOnly=!advancing && !guardingShrine && (person.Role is UnitRole.Spy or UnitRole.Shaman);
                if (retaliatesOnly) range=ContactRange;
                float closest = range * range;
                int reach = (int)Math.Ceiling(range / ContactBucketSize);
                SimUnit target = null;
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int ix = GridRoutes.Wrap(cx + dx, contactWidth);
                    int iz = GridRoutes.Wrap(cz + dz, contactWidth);
                    var cell = localFighters[ix + iz * contactWidth];
                    if (cell == null) continue;
                    foreach (var other in cell)
                    {
                        if ((!ranged && other.Boat != null) || Allied(other.Tribe,person.Tribe) || other.IsDisguised || other.ListeningTo!=null && Allied(other.ListeningTo.Tribe,person.Tribe) || other.IsInvisible) continue;
                        if (worshipping && (!guardingShrine || !NearShrine(other,shrine,4.75f) &&
                            other.AttackTarget!=person && !shrine.HasOrder(other.AttackTarget))) continue;
                        if (retaliatesOnly && other.AttackTarget!=person) continue;
                        // A passing Brave or Warrior met a rival in the same map cell.
                        // A close body across the cell boundary kept walking.
                        bool challenge=person.Role==UnitRole.Preacher && PriestCanFight(other);
                        if (meetsWhileWalking && !advancing && !challenge && !passingShot &&
                            (person.Role==UnitRole.Preacher || !InSightSquare(person,other,marchRadius))) continue;
                        float distance = DistanceSquared(person, other);
                        if (ranged ? !CanFireFromGround(person,other.X,other.Z,(int)(other.Boat?.PassengerHeight ?? other.AirHeight)) : distance>range*range) continue;
                        if (other.Role == UnitRole.Preacher && other.SermonStart >= 0 && Preachable(person) &&
                            InEarshot(other,person)) continue;
                        if (challenge)
                        {
                            float radius=OnShores ? (defend?5.75f:2.75f) : PriestChallengeRange;
                            if (distance>radius*radius) continue;
                        }
                        else if (person.Role==UnitRole.Preacher && (!Preachable(other) || idleBook || TickNumber<person.StaggeredUntil)) continue;
                        if(escort!=null && !ranged && DistanceSquared(escort,other)>EscortPursuit*EscortPursuit &&
                            other.AttackTarget!=person)continue;
                        int rank = other.AttackTarget==person || escort!=null && other.AttackTarget==escort ? 0 :
                            (other.TribalFight!=null || contactClaims.Contains(other) ? 2 : 1);
                        if (ranged && other.HasSpecialAttacker) rank+=3;
                        if (rank > priority || rank == priority && distance > closest) continue;
                        if ((advancing || defend) && !ranged && !ShortPursuit(person,other)) continue;
                        priority=rank;
                        closest = distance;
                        target = other;
                    }
                }
                if (target==null)
                {
                    if (escort==null && !worshipping && !meetsWhileWalking && !person.HoldingGround && !passingShot) FindIdleRoof(person);
                    return;
                }
                if (!ranged && !advancing && !defend && !Reachable(person,target)) return;
                contactClaims.Add(target);
                if (passingShot || meetsWhileWalking && !advancing && ranged)
                {
                    Face(person,target.X,target.Z);
                    ReleaseVolley(person,target,null,marching:true);
                    return;
                }
                bool hold=person.HoldingGround;
                if (target.AttackTarget == person && target.Role != UnitRole.Firewarrior && target.Role != UnitRole.Preacher &&
                    (person.Role != UnitRole.Firewarrior && person.Role != UnitRole.Preacher || closest <= ContactRange*ContactRange))
                    DefendAgainst(person, target);
                else if (OrderTribalAttack(person,target))
                {
                    person.InterruptedShrine=shrine;
                    if(OnShores && hold)person.HoldingGround=true;
                    person.AutoVolley=ranged && !worshipping;
                    person.InterruptedMarch??=march;
                }
                // Seeking a listener uses the same path as a direct preaching
                // order, which normally replaces protection. Keep the assignment
                // for these automatic engagements until a new order arrives.
                if(escort!=null && (person.AttackTarget==target || person.SermonTarget==target))
                {
                    person.GuardedShaman=escort;
                    person.EscortTarget=target;
                    person.EscortStepping=false;
                }
            }
        }

        private void FindIdleRoof(SimUnit person)
        {
            // A tribe on its final person-target order waits below a sheltered Shaman.
            if (person.Role is not (UnitRole.Brave or UnitRole.Warrior or UnitRole.Firewarrior) ||
                person.Patrol!=null || person.CommandList!=null || person.InterruptedSettlement!=null ||
                OnDakiniSortie(person) || OpeningFor(person.Tribe)?.LastAttack==true) return;
            int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
            DakiniBuilding nearest=null;
            float best=float.PositiveInfinity;
            foreach (var site in dwellings)
            {
                var wall=site.AssaultTarget;
                if (wall==null || wall.Destroyed || Allied(wall.Owner,person.Tribe)) continue;
                // The actor searches map cells. A diagonal offset of three cells
                // still qualifies, while an axial offset of four requires a closer step.
                bool ranged=person.Role==UnitRole.Firewarrior && !wall.IsMarkedPlan;
                var aim=wall.ShotTarget;
                if (ranged)
                {
                    if (!CanFireFromGround(person,aim.x,aim.z)) continue;
                }
                else if (Math.Abs(GridRoutes.Delta(x,wall.X,world.Size))>3 || Math.Abs(GridRoutes.Delta(z,wall.Z,world.Size))>3) continue;
                float distance=CellDistance(person.X,person.Z,wall.X,wall.Z);
                if (ranged && nearest!=null && nearest.HasSpecialAttacker!=wall.HasSpecialAttacker)
                {
                    if (wall.HasSpecialAttacker) continue;
                }
                else if (distance>=best) continue;
                if (!ranged && !CanReachCell(person,wall.EntranceX,wall.EntranceZ)) continue;
                nearest=wall;
                best=distance;
            }
            if (nearest!=null && OrderBuildingAttack(person,nearest))
                person.AutoVolley=person.Role==UnitRole.Firewarrior && !nearest.IsMarkedPlan;
        }

        private void DefendAgainst(SimUnit person, SimUnit attacker)
        {
            if (person.Role==UnitRole.Preacher && !PriestCanFight(attacker))
            {
                if (Preachable(attacker)) AdvancePreacher(person);
                return;
            }
            person.InterruptedMarch??=GroundMarch(person);
            CancelPreaching(person);
            if (person.Role == UnitRole.Spy)
            {
                CancelSabotage(person);
                UnmaskSpy(person);
            }
            var shrine=ShrineOrder(person) ?? person.InterruptedShrine;
            StartWalkingAttack(person, attacker);
            person.InterruptedShrine=shrine;
            person.DefendingMelee = true;
            person.OpeningPush = false;
        }
    }
}
