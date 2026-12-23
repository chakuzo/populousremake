using System.Collections.Generic;

namespace PopulousRemake
{
    // One reusable row for the spectator panel. Read the orders that are
    // actually running, without asking a controller to make a decision.
    internal sealed class ShoreActivity
    {
        internal readonly List<DwellingSite> Projects=new(4),Schools=new(4);
        internal readonly List<(int model,int ready,float fraction)> Charges=new(8);
        internal int People,Capacity;
        internal string Shaman;

        internal void Read(IslandSimulation sim,Tribe tribe)
        {
            Projects.Clear();
            Schools.Clear();
            Charges.Clear();
            People=sim.TribePopulation(tribe);
            Capacity=sim.HousingCapacity(tribe);
            if(sim.TribeDefeated(tribe))
            {
                Shaman="Fallen";
                return;
            }

            using var authority=sim.As(tribe);
            Shaman=Action(sim);
            foreach(var site in sim.Dwellings)
            {
                if(site.Tribe!=tribe || site.IsGuardPost || site.Dismantling)continue;
                if(!site.Complete)Projects.Add(site);
                if(site.TrainingRole.HasValue && site.Construction.Trainee!=null)Schools.Add(site);
            }
            for(int model=2;model<=21;model++)
            {
                if(!sim.IsChargingSpell(model))continue;
                int ready=sim.SpellShots(model);
                if(ready<sim.SpellCapacity(model))Charges.Add((model,ready,sim.SpellRecharge(model)));
            }
        }

        private static string Action(IslandSimulation sim)
        {
            var leader=sim.Leader;
            if(!leader.IsAlive || leader.IsDying)return "Returning";
            if(leader.IsDrowning)return "Drowning";
            if(leader.IsAirborne || leader.GroundShoved)return "Thrown";
            if(leader.IsPanicking)return "Fleeing";
            if(sim.IsConvertCasting)return "Converting";
            if(sim.IsLightningCasting)return "Lightning";
            if(sim.IsBlastCasting)return "Blast";
            if(sim.IsShamanCasting)return "Casting";
            if(leader.Boat!=null)return leader.Boat.IsBalloon?"Flying":"Sailing";
            if(leader.InGuardTower)return "In tower";
            if(leader.InCombat)return "Fighting";
            if(leader.BoardingBoat!=null)return "Boarding";
            if(leader.BuildingTarget!=null)return "Raiding";
            if(leader.HasAttackOrder)return "Attacking";
            if(leader.IsWaitingForRoute)return "Seeking path";
            return leader.IsMoving?"Moving":"Standing";
        }
    }
}
