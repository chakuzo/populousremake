using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private enum MarkerAttackStage { Home, March, Attack, Retreat }
        private sealed class MarkerDetachment
        {
            internal readonly List<SimUnit> Members=new();
            internal MarkerAttackStage Stage;
            internal (int x,int z) Goal;
            internal int ReturnDue;
            internal bool Searched;
            internal SimUnit Target;
        }
        private readonly List<MarkerDetachment> markerDetachments=new();
        private MarkerDetachment lastMarkerDetachment=new();
        internal int DakiniMarkerSearches { get; private set; }
        internal int DakiniMarkerAttacks { get; private set; }
        internal IReadOnlyList<SimUnit> DakiniMarkerParty => lastMarkerDetachment.Members;

        private bool OnDakiniSortie(SimUnit person)
        {
            if (person.Tribe!=Tribe.Dakini) return OnRivalExpedition(person);
            foreach (var detachment in markerDetachments) if (detachment.Members.Contains(person)) return true;
            foreach (var party in dakiniColumns) if (party.Members.Contains(person)) return true;
            return false;
        }

        private void StartDakiniMarkerAttack(InfernoOpening plan)
        {
            // CP 023 orders four Firewarriors to marker 14 in the same decision
            // as the five-Warrior ambush. One original party included a spare Brave.
            var party=new MarkerDetachment();
            party.Goal=(plan.TowerX,GridRoutes.Wrap(plan.TowerZ+1,world.Size));
            world.Buildings.Redirect(ref party.Goal.x,ref party.Goal.z);
            CollectRaidRole(party.Members,UnitRole.Firewarrior,4,party.Goal);
            if (party.Members.Count<4) CollectRaidRole(party.Members,UnitRole.Brave,4-party.Members.Count,party.Goal);
            if (party.Members.Count==0) return;
            markerDetachments.Add(party);
            lastMarkerDetachment=party;
            foreach (var person in party.Members)
            {
                ClearCurrentOrder(person);
                SetMoveGoal(person,party.Goal.x,party.Goal.z);
            }
        }

        private void AdvanceDakiniMarkerAttacks(InfernoOpening plan)
        {
            if ((TickNumber&7)!=0) return;
            for (int i=0;i<markerDetachments.Count;i++)
            {
                var party=markerDetachments[i];
                AdvanceDakiniMarkerAttack(plan,party);
                if (party.Members.Count==0) markerDetachments.RemoveAt(i--);
            }
        }

        private void AdvanceDakiniMarkerAttack(InfernoOpening plan,MarkerDetachment party)
        {
            party.Members.RemoveAll(p=>!p.IsAlive || p.IsDrowning || p.Tribe!=plan.Owner);
            if (party.Members.Count==0 || TickNumber<party.ReturnDue) return;
            if (party.Stage==MarkerAttackStage.Attack)
            {
                if (!party.Searched && party.Members.Exists(p=>InsideScriptMarker(party.Goal,8,p.X,p.Z)))
                {
                    party.Searched=true;
                    party.Target=FindMarkerOpponent(plan.Marker(14),party.Members[0]);
                    if (party.Target!=null) DakiniMarkerSearches++;
                }
                if (party.Target!=null && party.Target.IsAlive && !party.Target.IsInvisible && !party.Target.IsInsideHut)
                {
                    party.Goal=(GridRoutes.Nearest(party.Target.X,world.Size),GridRoutes.Nearest(party.Target.Z,world.Size));
                    world.Buildings.Redirect(ref party.Goal.x,ref party.Goal.z);
                }
            }
            bool settled=true;
            foreach (var person in party.Members)
            {
                if (person.InCombat || person.HasAttackOrder || person.IsAirborne || person.GroundShoved) { settled=false; continue; }
                if (party.Stage==MarkerAttackStage.Attack && SentryTarget(person,4.5f) is {} target &&
                    target.ListeningTo?.Tribe!=person.Tribe && OrderTribalAttack(person,target)) { settled=false; continue; }
                if (CellDistance(person.X,person.Z,party.Goal.x,party.Goal.z)<=1) continue;
                SetMoveGoal(person,party.Goal.x,party.Goal.z);
                settled=false;
            }
            if (!settled) return;
            switch (party.Stage)
            {
                case MarkerAttackStage.Home:
                    party.Stage=MarkerAttackStage.March;
                    // The original westbound group rendezvoused at (17,101).
                    party.Goal=(17,101);
                    break;
                case MarkerAttackStage.March:
                    party.Stage=MarkerAttackStage.Attack;
                    party.Goal=plan.Marker(14);
                    DakiniMarkerAttacks++;
                    break;
                case MarkerAttackStage.Attack:
                    party.Stage=MarkerAttackStage.Retreat;
                    party.Goal=(plan.TowerX,GridRoutes.Wrap(plan.TowerZ+1,world.Size));
                    party.ReturnDue=TickNumber+32;
                    break;
                default:
                    party.Members.Clear();
                    return;
            }
            world.Buildings.Redirect(ref party.Goal.x,ref party.Goal.z);
        }

        private SimUnit FindMarkerOpponent((int x,int z) center,SimUnit scout,Tribe? opponent=null)
        {
            // A native four-Firewarrior party approaching marker 14 switched its
            // search from (23,82) to a living Green Preacher 22 cells east. The
            // authored attacking-player operand remains Blue in all three runs.
            SimUnit nearest=null;
            float best=24*24;
            void Consider(SimUnit person)
            {
                if (person.Tribe==scout.Tribe || person.DisplayTribe==scout.Tribe || opponent.HasValue && person.Tribe!=opponent || !person.IsAlive ||
                    person.IsDrowning || person.IsInvisible || person.IsInsideHut || person.IsGhost ||
                    person.ListeningTo?.Tribe==scout.Tribe) return;
                float distance=CellDistance(person.X,person.Z,center.x,center.z);
                if (distance>=best || !Reachable(scout,person)) return;
                best=distance;
                nearest=person;
            }
            Consider(Shaman);
            foreach (var person in braves) Consider(person);
            foreach (var person in enemies) Consider(person);
            return nearest;
        }
    }
}
