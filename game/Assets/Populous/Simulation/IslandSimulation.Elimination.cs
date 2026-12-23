using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private int defeatedTribes;
        private readonly int[] populationRemovalTurn=new int[4];

        internal bool TribeDefeated(Tribe tribe) => (defeatedTribes & 1<<(int)tribe)!=0;

        internal bool SkirmishWon => OnShores ? Won(Commander) : SkirmishEnded &&
            (computerOpenings!=null && computerOpenings.Length>0 ? !TribeDefeated(Tribe.Blue) && (defeatedTribes&14)==14 : LivingEnemies==0);

        private void CheckTribalEliminations()
        {
            if ((SkirmishEnded && !ArmageddonActive) || computerOpenings==null || !OnShores && computerOpenings.Length==0 || (TickNumber&15)!=0) return;
            for(int i=0;i<TribeSlots;i++)
            {
                var tribe=(Tribe)i;
                // The original polls the previous official population. After a normal fatal
                // hit on 2413 it declared defeat on 2416. A hit on 2414 waited until 2432.
                if (TribeDefeated(tribe) || TickNumber<=populationRemovalTurn[i] || TribePopulation(tribe)!=0) continue;
                Eliminate(tribe);
            }
            if(OnShores)CheckLastSide();
            else if (TribeDefeated(Tribe.Blue) || (defeatedTribes&14)==14) SkirmishEnded=true;
        }

        internal bool Surrender(Tribe tribe)
        {
            if(!OnShores || SkirmishEnded || !Shores.Playing(tribe) || TribeDefeated(tribe))return false;
            var house=households[(int)tribe];
            DamagePerson(house.Leader,house.Leader.Life);
            foreach(var person in house.Followers)DamagePerson(person,person.Life);
            Eliminate(tribe);
            CheckLastSide();
            return true;
        }

        private void Eliminate(Tribe tribe)
        {
            int i=(int)tribe;
            if(OnShores)
            {
                if(tribe==Tribe.Blue)shamanReturnTurn=-1;
                tribalReturn[i]=-1;
                books[i].Approach=null;
                foreach(var person in households[i].Followers)
                    if(person.IsAlive && person.IsGhost)DamagePerson(person,person.Life);
                foreach(var angel in angels)if(angel.Tribe==tribe)angel.Life=0;
            }
            defeatedTribes |= 1<<i;
            Report?.Invoke(new IslandReport(IslandEvent.Defeat,TickNumber,tribe,tribalHomes[i].x,tribalHomes[i].z));
            // The original clears the charm flag and timer on the same defeat poll.
            expiringHypnosis.Clear();
            foreach (var pair in hypnotised)
                if (pair.Value.original==tribe) expiringHypnosis.Add(pair.Key);
            foreach (var person in expiringHypnosis) hypnotised.Remove(person);
            for(int j=dwellings.Count-1;j>=0;j--)
            {
                var site=dwellings[j];
                if (site.Tribe!=tribe) continue;
                if (site.Stage<0 || site.IsGuardPost) RemoveSettlement(site);
                else site.NextDefeatLoss=TickNumber+buildingRandom.Next(4);
            }
        }

        // Completed buildings lose loads through the same wall and debris system as a
        // battle. A foundation without walls still occupies its plot until its last load.
        private bool AdvanceDefeatedBuilding(DwellingSite site)
        {
            if (TickNumber<site.NextDefeatLoss) return false;
            if (site.Walls!=null)
            {
                if (!site.Walls.Destroyed) site.Walls.LoseWood(TickNumber);
            }
            else
            {
                var hut=site.Construction;
                hut.Wood=Math.Max(0,hut.Wood-100);
                hut.Stage=4*hut.Wood/hut.RequiredWood;
                if (hut.Wood==0)
                {
                    world.Buildings.SetOccupied(site.X,site.Z,0,0,false);
                    RemoveSettlement(site);
                    return true;
                }
            }
            // Native intervals ranged from 17 to 27 turns, with 22–24 most frequent.
            site.NextDefeatLoss=TickNumber+17+buildingRandom.Next(6)+buildingRandom.Next(6);
            return false;
        }
    }
}
