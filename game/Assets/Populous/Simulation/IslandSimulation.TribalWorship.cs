using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private readonly int[] rivalFirestormShots=new int[4];
        private int dakiniPrayerTurn=-1;

        internal int FirestormHeadShots(Tribe tribe) =>
            tribe==Tribe.Blue ? HeadShots(8) : (uint)tribe<4 ? rivalFirestormShots[(int)tribe] : 0;

        private void AwardFirestormHead(Tribe owner)
        {
            if (owner==Tribe.Blue)
            {
                FirestormsDiscovered++;
                GrantHeadShot(8);
            }
            else
            {
                int i=(int)owner;
                rivalFirestormShots[i]=Math.Min(SpellCapacity(8),rivalFirestormShots[i]+1);
            }
        }

        private void AssignTribalPrayer(Tribe owner)
        {
            if (owner==Tribe.Dakini) dakiniPrayerTurn=-1;
            if (FirestormHead==null || FirestormHead.Depleted) return;
            int needed=6;
            var candidates=new List<(SimUnit person,int busy,float distance,int index)>();
            for (int i=0;i<enemies.Count;i++)
            {
                var person=enemies[i];
                if (!person.IsAlive || person.Role!=UnitRole.Brave || person.Tribe!=owner || person.IsGhost) continue;
                if (FirestormHead.HasOrder(person)) { needed--; continue; }
                if (person.HasAttackOrder || person.IsAirborne || person.IsDrowning || person.IsPanicking || person.InCombat || person.GroundShoved ||
                    person.Boat!=null || person.BoardingBoat!=null || OnDakiniSortie(person) || person.WoodCarrying>0 ||
                    person.IsInsideHut && !person.Sheltered) continue;
                int busy=person.HutOrder==null || person.Sheltered ? 0 : 1;
                candidates.Add((person,busy,CellDistance(person.X,person.Z,FirestormHead.X,FirestormHead.Z),i));
            }
            candidates.Sort((a,b)=> {
                int byJob=a.busy.CompareTo(b.busy);
                if (byJob!=0) return byJob;
                int byDistance=a.distance.CompareTo(b.distance);
                return byDistance!=0 ? byDistance : a.index.CompareTo(b.index);
            });
            foreach (var candidate in candidates)
            {
                if (needed<=0) break;
                if (CanReachCell(candidate.person,FirestormHead.X-1,FirestormHead.Z) &&
                    FirestormHead.Order(this,candidate.person)) needed--;
            }
        }
    }
}
