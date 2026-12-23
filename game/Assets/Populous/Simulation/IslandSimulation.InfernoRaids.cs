using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal enum DakiniAttackStage { School, Ambush, Shrine, MarkerOrPreachers, Hold, Reset }

    internal sealed class DakiniWarParty
    {
        internal readonly List<SimUnit> Members=new();
        internal readonly Dictionary<SimUnit,(int x,int z)> Searches=new();
        internal int NextOrders, ReturnTurn, AssaultEnd, NextSpell;
        internal int[] Spells=Array.Empty<int>();
        internal int Shots => Spells.Length-NextSpell;
        internal int Spell => Shots>0 ? Spells[NextSpell] : 0;
        internal int CloakTurn=-1;
        internal Dictionary<SimUnit,int> HomeSlots;
        internal bool HomeMuster, Advancing, CloakAtHome, RetreatIfBaseThreatened;
        internal (int x,int z) Area;
        internal (int x,int z)? Marker, ForwardRally;
        internal SimUnit SearchTarget, Shaman;
        internal DwellingSite School;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<DakiniWarParty> dakiniColumns=new();
        private DakiniWarParty schoolRaid=new(),shrineRaid=new();
        private DakiniWarParty shrineDefense=new();
        private bool dakiniBaseThreatened;
        internal int DakiniRaidWithdrawals { get; private set; }
        internal int DakiniAreaSearches { get; private set; }
        internal int DakiniRaidDepartures { get; private set; }
        internal IReadOnlyList<SimUnit> DakiniRaid => schoolRaid.Members;
        internal IReadOnlyList<SimUnit> DakiniShrineRaid => shrineRaid.Members;

        internal void AdvanceInfernoRaids()
        {
            if (!IsFourTribeMatch || SkirmishEnded || computerOpenings == null || computerOpenings.Length==0) return;
            var plan=computerOpenings[0];
            if (plan.Owner!=Tribe.Dakini || plan.LastAttack) return;
            // The recorded CP sampled a one-turn intruder on 7091 and 7169.
            // Later returns were 68 to 75 turns apart. Use a six-second survey.
            if (TickNumber%72==40)
                dakiniBaseThreatened=HasIntruderInDakiniTown();
            if (TickNumber==dakiniPrayerTurn) AssignTribalPrayer(plan.Owner);
            if (((TickNumber+64)&2047)==0) AdvanceDakiniStrategy(plan);
            AdvanceDakiniMarkerAttacks(plan);
            for (int i=0;i<dakiniColumns.Count;i++)
            {
                var column=dakiniColumns[i];
                AdvanceDakiniParty(plan,column);
                if (column.Members.Count==0) dakiniColumns.RemoveAt(i--);
            }
        }

        private bool HasIntruderInDakiniTown()
        {
            bool IsIntruder(SimUnit person) => person.Tribe!=Tribe.Dakini && person.DisplayTribe!=Tribe.Dakini &&
                person.IsAlive && !person.IsInvisible && !person.IsInsideHut && !person.IsDrowning &&
                IsSpellTerritory(Tribe.Dakini,GridRoutes.Nearest(person.X,world.Size),GridRoutes.Nearest(person.Z,world.Size));

            return IsIntruder(Shaman) || braves.Exists(IsIntruder) || enemies.Exists(IsIntruder);
        }

        private void AdvanceDakiniParty(InfernoOpening plan,DakiniWarParty column)
        {
            if (column.Members.Count==0) return;
            if (TickNumber < column.NextOrders) return;
            column.NextOrders = TickNumber + 8;
            column.Members.RemoveAll(person => !person.IsAlive || person.IsDrowning || person.Tribe!=Tribe.Dakini);
            if (column.Shaman!=null && !column.Members.Contains(column.Shaman)) column.Shaman=null;
            if (column.Members.Count==0) return;
            if (!column.Advancing && !GatherDakiniParty(plan,column)) return;
            if (column.ReturnTurn>0)
            {
                ReturnDakiniParty(column);
                return;
            }
            if (!column.Advancing)
            {
                // The native CMD_ATTACK_AREA_2 carries a map coordinate and an 8x8 area.
                // On the idle map it initially pointed to (30,29) or (32,29).
                column.Area=column.School is {} school ? (school.X,school.Z) : column.Marker ?? FindBlueRaidArea(plan);
                column.Advancing=true;
                DakiniRaidDepartures++;
            }
            if (column.RetreatIfBaseThreatened && dakiniBaseThreatened)
            {
                column.ReturnTurn=TickNumber;
                DakiniRaidWithdrawals++;
                ReturnDakiniParty(column);
                return;
            }
            bool attacking=false;
            foreach (var fighter in column.Members)
            {
                // After contact each original attacker can issue a separate 4x4 search
                // at its opponent's last position, including a Shaman thrown away from camp.
                if (fighter.HasAttackOrder && fighter.AttackTarget is {} engaged && engaged.Tribe==Tribe.Blue && engaged.ListeningTo?.Tribe!=fighter.Tribe)
                    column.Searches[fighter]=(GridRoutes.Nearest(engaged.X,world.Size),GridRoutes.Nearest(engaged.Z,world.Size));
                bool pursuing=column.Searches.TryGetValue(fighter,out var local);
                int x=pursuing ? local.x : column.Area.x,z=pursuing ? local.z : column.Area.z;
                world.Buildings.Redirect(ref x,ref z);
                if (!fighter.InCombat && fighter.AttackTarget?.ListeningTo?.Tribe==fighter.Tribe) CancelAttack(fighter);
                if (fighter.IsAirborne || fighter.InCombat || fighter.GroundShoved || fighter.HasAttackOrder ||
                    fighter.BuildingTarget!=null) { attacking=true; continue; }
                if (fighter.Role==UnitRole.Shaman)
                {
                    if ((column.School==null && column.Marker==null) || column.Shots==0) SetMoveGoal(fighter,x,z);
                    continue;
                }
                if (fighter.Role==UnitRole.Preacher)
                {
                    // Native CMD_AUTO_RELIGIOUS_PREACH starts near listeners as the
                    // column reaches Blue. It doesn't continually reissue a sermon.
                    if (fighter.HasPreachOrder || fighter.SermonStart>=0)
                    {
                        if (column.CloakAtHome && HasSermonAudience(fighter)) attacking=true;
                        continue;
                    }
                    if (InviteListeners(fighter,true))
                    {
                        OrderPreach(fighter,fighter.X,fighter.Z);
                        if (column.CloakAtHome) attacking=true;
                    }
                    else if (CellDistance(fighter.X,fighter.Z,x,z)>1)
                    {
                        SetMoveGoal(fighter,x,z);
                        if (column.CloakAtHome) attacking=true;
                    }
                    continue;
                }
                var foe=column.Marker.HasValue && column.SearchTarget?.Tribe!=Tribe.Blue
                    ? SentryTarget(fighter,4.5f) : LocalRaidTarget(fighter,x,z,pursuing || column.SearchTarget!=null ? 2 : 4);
                if (foe?.ListeningTo?.Tribe==fighter.Tribe) foe=null;
                if (foe!=null) attacking|=OrderTribalAttack(fighter,foe);
                else if (fighter.Role==UnitRole.Warrior && RaidBuilding(fighter,column.Area)) attacking=true;
                else if (CellDistance(fighter.X,fighter.Z,x,z)>1 &&
                    (!fighter.IsWaitingForRoute || !fighter.KeepsDestination(x,z)))
                {
                    SetMoveGoal(fighter,x,z);
                    attacking=true;
                }
            }
            if (!attacking)
            {
                // The CP gives the whole party the same new 4x4 area when the current
                // search ends. In three controls it selected a Brave eleven cells
                // west while the two nearer surviving Braves were listening to sermons.
                var next=column.Marker.HasValue
                    ? FindMarkerOpponent(column.Marker.Value,column.Members[0]) : FindNextRaidSearch(column);
                if (next!=null && next!=column.SearchTarget)
                {
                    column.SearchTarget=next;
                    column.Area=(GridRoutes.Nearest(next.X,world.Size),GridRoutes.Nearest(next.Z,world.Size));
                    column.Searches.Clear();
                    DakiniAreaSearches++;
                    int x=column.Area.x,z=column.Area.z;
                    world.Buildings.Redirect(ref x,ref z);
                    foreach (var member in column.Members)
                    {
                        if (FinishingRaidSermon(member)) continue;
                        ClearCurrentOrder(member);
                        SetMoveGoal(member,x,z);
                    }
                    return;
                }
                foreach (var fighter in column.Members)
                {
                    if (FinishingRaidSermon(fighter)) continue;
                    ClearCurrentOrder(fighter);
                    fighter.Stop();
                }
                // In the native land raid, survivors paused for about 30 turns between
                // the last area-attack command and their return march.
                column.ReturnTurn=TickNumber+30;
                DakiniRaidWithdrawals++;
            }
        }

        // CP 023 evaluates EVERY 2047 63 at turns 1984, 4032, 6080, 8128...
        private void AdvanceDakiniStrategy(InfernoOpening plan)
        {
            var marker=plan.Marker(13);
            int blue=PeopleInMarker(Tribe.Blue,marker,7),red=PeopleInMarker(plan.Owner,marker,7);
            if (blue>red && plan.Mana>100000)
            {
                if (DakiniRoleCount(UnitRole.Firewarrior)>7 && DakiniRoleCount(UnitRole.Warrior)>7)
                {
                    if (shrineDefense.Members.Count==0)
                    {
                        shrineDefense=new DakiniWarParty();
                        MusterDakiniRaid(plan,shrineDefense,blue,0,marker,4,3);
                    }
                    dakiniPrayerTurn=TickNumber+4;
                }
                return;
            }
            switch (plan.AttackStage)
            {
                case DakiniAttackStage.School:
                    StartDakiniRaid(plan);
                    if (DakiniRoleCount(UnitRole.Preacher)<=3 || plan.AttackStage==DakiniAttackStage.Ambush)
                        dakiniPrayerTurn=TickNumber+4;
                    break;
                case DakiniAttackStage.Ambush:
                    if (plan.Mana<=SpellCost(6) || DakiniRoleCount(UnitRole.Warrior)<=6) return;
                    plan.AttackStage=DakiniAttackStage.Shrine;
                    plan.VeilDue=TickNumber;
                    StartDakiniMarkerAttack(plan);
                    if (schoolRaid.Shaman!=null) schoolRaid.Members.Remove(schoolRaid.Shaman);
                    schoolRaid.Shaman=null;
                    schoolRaid.School=null;
                    break;
                case DakiniAttackStage.Shrine:
                    OrderShrineRaid(plan,red>blue);
                    break;
                case DakiniAttackStage.MarkerOrPreachers:
                    var otherMarker=plan.Marker(15);
                    if (PeopleInMarker(Tribe.Blue,otherMarker,12)>4 && DakiniRoleCount(UnitRole.Firewarrior)>6)
                    {
                        MusterDakiniRaid(plan,new DakiniWarParty(),12,0,otherMarker,4,3,4);
                        plan.AttackStage=DakiniAttackStage.Hold;
                    }
                    else if (DakiniRoleCount(UnitRole.Preacher)>5 && plan.Mana>SpellCost(6))
                    {
                        MusterDakiniRaid(plan,new DakiniWarParty { CloakAtHome=true },5,7,null,6);
                        plan.AttackStage=DakiniAttackStage.Hold;
                    }
                    break;
                case DakiniAttackStage.Hold:
                    plan.AttackStage=DakiniAttackStage.Reset;
                    break;
                case DakiniAttackStage.Reset:
                    plan.AttackStage=DakiniAttackStage.School;
                    break;
            }
        }

        private int DakiniRoleCount(UnitRole role)
        {
            int count=0;
            foreach (var person in enemies)
                if (person.Tribe==Tribe.Dakini && person.IsAlive && !person.IsGhost && person.Role==role) count++;
            return count;
        }

        private bool GatherDakiniParty(InfernoOpening plan,DakiniWarParty column)
        {
            var rally=column.Marker.HasValue ? (x:34,z:103) : BlueVillageRally;
            if (!column.HomeMuster && column==schoolRaid && column.School is {} target)
            {
                if (TickNumber>=column.AssaultEnd)
                {
                    column.ReturnTurn=TickNumber;
                    return true;
                }
                if (!column.ForwardRally.HasValue)
                {
                    // The leaders halt on their incoming route. The entire column
                    // gathers here before the 8x8 search starts at the target.
                    var leader=column.Members.Find(p=>CellDistance(p.X,p.Z,
                        target.Construction.ApproachX,target.Construction.ApproachZ)<=22*22);
                    if (leader==null) return false;
                    column.ForwardRally=(GridRoutes.Nearest(leader.X,world.Size),GridRoutes.Nearest(leader.Z,world.Size));
                    foreach (var member in column.Members) SetMoveGoal(member,column.ForwardRally.Value.x,column.ForwardRally.Value.z);
                }
                rally=column.ForwardRally.Value;
            }
            var muster=column.HomeMuster ? TowerMuster(plan) : rally;
            foreach (var person in column.Members)
            {
                // The original departure follows the cast by twenty turns. The
                // Preachers have already assembled when the Shaman starts it.
                if (column.HomeMuster && column.CloakTurn>=0) break;
                int x=muster.x,z=muster.z;
                bool inSlot=column.HomeMuster && column.HomeSlots!=null;
                if (inSlot)
                {
                    int cell=column.HomeSlots[person];
                    x=cell%world.Size; z=cell/world.Size;
                }
                if (CellDistance(person.X,person.Z,x,z)<=(inSlot ? .04f : 4) ||
                    inSlot && person.AlreadyAtGoal(x,z)) continue;
                if (person.InCombat || person.IsAirborne || person.GroundShoved) return false;
                SetMoveGoal(person,x,z);
                return false;
            }
            if (!column.HomeMuster) return true;
            if (column.CloakAtHome && column.Shaman!=null && !ReleaseVeiledPreachers(plan,column)) return false;
            column.HomeMuster=false;
            if (column==schoolRaid && column.School is {} site)
                rally=(site.Construction.ApproachX,site.Construction.ApproachZ);
            foreach (var person in column.Members) SetMoveGoal(person,rally.x,rally.z);
            return false;
        }

        private bool ReleaseVeiledPreachers(InfernoOpening plan,DakiniWarParty column)
        {
            var shaman=column.Shaman;
            if (column.CloakTurn<0)
            {
                SimUnit target=column.Members.Find(p=>p!=shaman && CellDistance(p.X,p.Z,shaman.X,shaman.Z)<=4);
                if (target==null || RivalCastAge(plan.Owner)>=0 || !CastRivalSpell(plan,shaman,6,target.X,target.Z)) return false;
                column.NextSpell++;
                column.CloakTurn=TickNumber;
                column.NextOrders=TickNumber+20;
                return false;
            }
            if (TickNumber-column.CloakTurn<20) return false;
            column.Members.Remove(shaman);
            column.Shaman=null;
            var home=plan.SpellDefence ?? (plan.TowerX,plan.TowerZ);
            SetMoveGoal(shaman,home.x,home.z);
            return true;
        }

        private (int x,int z) FindBlueRaidArea(InfernoOpening plan)
        {
            var home=tribalHomes[(int)Tribe.Blue];
            (int x,int z) area=(GridRoutes.Nearest(home.x,world.Size),GridRoutes.Nearest(home.z,world.Size));
            float best=float.MaxValue;
            foreach (var person in braves)
            {
                if (!person.IsAlive || person.IsInsideHut || person.IsInvisible ||
                    CellDistance(person.X,person.Z,home.x,home.z)>16) continue;
                float distance=CellDistance(person.X,person.Z,plan.TowerX,plan.TowerZ);
                if (distance>=best) continue;
                area=(GridRoutes.Nearest(person.X,world.Size),GridRoutes.Nearest(person.Z,world.Size));
                best=distance;
            }
            return area;
        }

        private static readonly (int x,int z) BlueVillageRally=(29,48);

        private (int x,int z) TowerMuster(InfernoOpening plan)
        {
            var tower=plan.HomeTower;
            int x=GridRoutes.Wrap((tower?.X ?? plan.TowerX)+1,world.Size),z=tower?.Z ?? plan.TowerZ;
            if (tower!=null && GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight)
                return (tower.Construction.ApproachX,tower.Construction.ApproachZ);
            world.Buildings.Redirect(ref x,ref z);
            return (x,z);
        }

        private void StartDakiniRaid(InfernoOpening plan)
        {
            if (plan.Mana<=100000 || DakiniRoleCount(UnitRole.Preacher)<=3 || DakiniRoleCount(UnitRole.Firewarrior)<=5) return;
            plan.AttackStage=DakiniAttackStage.Ambush;
            schoolRaid=new DakiniWarParty();
            MusterDakiniRaid(plan,schoolRaid,10,8,null,4,4);
        }

        private void OrderShrineRaid(InfernoOpening plan,bool controlsShrine)
        {
            bool earned=FirestormHeadShots(plan.Owner)>0;
            if (earned ? DakiniRoleCount(UnitRole.Warrior)<=5 : DakiniRoleCount(UnitRole.Preacher)<=4) return;
            plan.AttackStage=DakiniAttackStage.MarkerOrPreachers;
            shrineRaid=new DakiniWarParty();
            MusterDakiniRaid(plan,shrineRaid,earned ? 16 : 15,7,controlsShrine ? null : plan.Marker(13),earned ? new[]{8} : new[]{4,4});
            if (earned) dakiniPrayerTurn=TickNumber+4;
        }

        private void MusterDakiniRaid(InfernoOpening plan,DakiniWarParty column,int size,int schoolModel,
            (int x,int z)? marker,params int[] spells)
        {
            column.Marker=marker;
            column.RetreatIfBaseThreatened=column==schoolRaid && plan.RetreatWhenBaseAttacked;
            column.School=marker.HasValue ? null : dwellings.Find(site=>site.Tribe==Tribe.Blue && site.Model==schoolModel && site.Complete);
            if (column==schoolRaid && column.School==null)
            {
                var home=tribalHomes[(int)Tribe.Blue];
                column.School=FindSchoolRaidTarget(home.x,home.z);
            }
            column.Spells=spells;
            column.AssaultEnd=TickNumber+2048;
            int warriors=column.CloakAtHome ? 0 : size*30/100;
            int priests=column.CloakAtHome ? size : size*30/100;
            int fire=column.CloakAtHome ? 0 : size*40/100;
            var muster=TowerMuster(plan);
            CollectRaidRole(column.Members,UnitRole.Warrior,warriors,muster);
            CollectRaidRole(column.Members,UnitRole.Preacher,priests,muster);
            CollectRaidRole(column.Members,UnitRole.Firewarrior,fire,muster);
            if (column.Members.Count<size) CollectRaidRole(column.Members,UnitRole.Brave,size-column.Members.Count,muster);
            CollectRaidRole(column.Members,UnitRole.Shaman,1,muster);
            column.Shaman=column.Members.Find(p=>p.Role==UnitRole.Shaman);
            if (column.Shaman!=null) plan.AssaultColumn=column;
            if (column.Members.Count>0) dakiniColumns.Add(column);
            var slots=column.CloakAtHome ? GroupMoveCells(muster.x,muster.z,column.Members.Count) : null;
            if (slots!=null) column.HomeSlots=new Dictionary<SimUnit,int>();
            for (int i=0;i<column.Members.Count;i++)
            {
                var person=column.Members[i];
                int x=muster.x,z=muster.z;
                if (slots!=null)
                {
                    int cell=slots[i%slots.Count];
                    column.HomeSlots[person]=cell;
                    x=cell%world.Size; z=cell/world.Size;
                }
                ClearCurrentOrder(person);
                SetMoveGoal(person,x,z);
            }
            column.HomeMuster=true;
            column.NextOrders=TickNumber+8;
        }

        private bool FinishingRaidSermon(SimUnit priest)
        {
            return priest.Role==UnitRole.Preacher && priest.SermonStart>=0 &&
                HasSermonAudience(priest);
        }

        private void ReturnDakiniParty(DakiniWarParty column)
        {
            if (TickNumber<column.ReturnTurn) return;
            var plan=computerOpenings[(int)Tribe.Dakini-1];
            int x=plan.TowerX,z=plan.TowerZ;
            world.Buildings.Redirect(ref x,ref z);
            for (int i=column.Members.Count-1;i>=0;i--)
            {
                var fighter=column.Members[i];
                if (fighter.InCombat || fighter.IsAirborne || fighter.GroundShoved || fighter.IsPanicking || FinishingRaidSermon(fighter)) continue;
                if (fighter.HasPreachOrder || fighter.SermonStart>=0) CancelPreaching(fighter);
                if (CellDistance(fighter.X,fighter.Z,x,z)<4 ||
                    (fighter.IsWaitingForRoute && fighter.KeepsDestination(x,z) && !CanReachCell(fighter,x,z)))
                {
                    fighter.Stop();
                    column.Members.RemoveAt(i);
                    if (fighter==column.Shaman) column.Shaman=null;
                    continue;
                }
                if (fighter.Role==UnitRole.Firewarrior && TickNumber>=fighter.NextFireTurn &&
                    LocalRaidTarget(fighter,GridRoutes.Nearest(fighter.X,world.Size),GridRoutes.Nearest(fighter.Z,world.Size),5) is {} target)
                {
                    Face(fighter,target.X,target.Z);
                    ReleaseVolley(fighter,target,null);
                }
                if (fighter.HasAttackOrder) CancelAttack(fighter);
                SetMoveGoal(fighter,x,z);
            }
        }

        private void CollectRaidRole(List<SimUnit> party,UnitRole role,int desired,(int x,int z) muster)
        {
            if (desired<=0) return;
            foreach (var person in enemies)
            {
                if (person.Tribe != Tribe.Dakini || person.Role != role || !person.IsAlive ||
                    person.IsGhost || !AvailableRaidBody(person) || person.Boat!=null || person.HasAttackOrder || HasWorshipOrder(person) || OnDakiniSortie(person)) continue;
                if (!CanReachCell(person,muster.x,muster.z)) continue;
                party.Add(person);
                if (--desired == 0) return;
            }
        }

        private bool RaidBuilding(SimUnit fighter,(int x,int z) area)
        {
            DakiniBuilding target = null;
            float distance = float.MaxValue;
            foreach (var site in dakiniBuildings)
            {
                if (site.Owner != Tribe.Blue || site.Destroyed || CellDistance(site.X,site.Z,area.x,area.z)>64) continue;
                float candidate = CellDistance(fighter.X,fighter.Z,site.EntranceX,site.EntranceZ);
                if (candidate >= distance) continue;
                int x = GridRoutes.Nearest(fighter.X,world.Size), z = GridRoutes.Nearest(fighter.Z,world.Size);
                world.Buildings.Redirect(ref x,ref z);
                if (GridRoutes.Find(world,x,z,site.EntranceX,site.EntranceZ) == null) continue;
                distance = candidate;
                target = site;
            }
            return target != null && OrderBuildingAttack(fighter,target);
        }

        private SimUnit FindNextRaidSearch(DakiniWarParty column)
        {
            SimUnit next=null;
            float best=float.MaxValue;
            for (int i=-1;i<ActiveBraveCount;i++)
            {
                var follower=i<0 ? Shaman : braves[i];
                if (!follower.IsAlive || follower.IsDrowning || follower.IsInvisible || follower.IsInsideHut ||
                    follower.DisplayTribe==Tribe.Dakini || follower.ListeningTo?.Tribe==Tribe.Dakini) continue;
                float distance=CellDistance(follower.X,follower.Z,column.Area.x,column.Area.z);
                if (distance>=best || (follower==column.SearchTarget && distance<1)) continue;
                if (!column.Members.Exists(p=>p.Role!=UnitRole.Preacher && p.Role!=UnitRole.Shaman && Reachable(p,follower))) continue;
                next=follower;
                best=distance;
            }
            return next;
        }

        private SimUnit LocalRaidTarget(SimUnit fighter,int x,int z,int radius)
        {
            SimUnit nearest=null;
            float best=4.5f*4.5f;
            for (int i=-1;i<ActiveBraveCount;i++)
            {
                var person=i<0 ? Shaman : braves[i];
                if (!person.IsAlive || person.IsDrowning || person.IsInsideHut || person.IsInvisible ||
                    person.DisplayTribe==fighter.Tribe || person.ListeningTo?.Tribe==fighter.Tribe) continue;
                if (Math.Abs(GridRoutes.Delta(x,person.X,world.Size))>radius ||
                    Math.Abs(GridRoutes.Delta(z,person.Z,world.Size))>radius) continue;
                float distance=DistanceSquared(fighter,person);
                if (distance>=best || !Reachable(fighter,person)) continue;
                nearest=person;
                best=distance;
            }
            return nearest;
        }
    }
}
