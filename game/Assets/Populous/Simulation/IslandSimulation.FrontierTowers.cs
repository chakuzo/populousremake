using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    internal sealed partial class InfernoOpening
    {
        internal readonly List<(int x,int z)> TowerOrders=new();
        internal int NextTowerOrder, TowerSearch=-1;

        internal void ReadTowerOrders(byte[] script)
        {
            int Word(int i)=>BitConverter.ToUInt16(script,2*i);
            int Coordinate(int field)
            {
                if (field>=512 || BitConverter.ToInt32(script,8192+8*field)!=0)
                    throw new InvalidDataException("Expected a constant for the Inferno tower order.");
                int value=BitConverter.ToInt32(script,8196+8*field);
                if ((uint)value>255) throw new InvalidDataException("Inferno tower order outside the map.");
                return value/2;
            }
            for (int i=1;i<4093 && Word(i)!=1019;i++)
                if (Word(i)==1006 && Word(i+1)==1082) // DO BUILD_DRUM_TOWER x z
                    TowerOrders.Add((Coordinate(Word(i+2)),Coordinate(Word(i+3))));
            if (TowerOrders.Count!=(Owner==Tribe.Matak ? 4 : 5))
                throw new InvalidDataException("Unexpected number of Inferno tower orders.");
        }
    }

    public sealed partial class IslandSimulation
    {
        private void RequestFrontierTower(InfernoOpening plan)
        {
            int index=plan.NextTowerOrder;
            if (plan.TowerSearch>=0 || index>=plan.TowerOrders.Count || !dwellings.Exists(site=>
                site.Tribe==plan.Owner && site.Model==3 && site.Complete)) return;
            int population=TribePopulation(plan.Owner);
            if (index>=2 && population<=30+index*5 ||
                plan.Owner==Tribe.Dakini && index==4 && TribePopulation(Tribe.Matak)>=10) return;
            // The mission checks for at least two free entries before requesting another tower.
            if (expeditions.FindAll(p=>p.Plan==plan).Count>=9) return;
            plan.TowerSearch=0;
        }

        private void SearchFrontierTower(InfernoOpening plan)
        {
            if (plan.TowerSearch<0) return;
            var (x,z)=plan.TowerOrders[plan.NextTowerOrder];
            int radius=(world.Size+1)/2;
            int candidates=4*radius*(radius+1);
            int limit=Math.Min(plan.TowerSearch+40,candidates);
            // Native probes isolating a single valid square observed rings 1–3 on
            // the first turn, ring 6 three turns later, and ring 10 nine turns later.
            while (plan.TowerSearch<limit)
            {
                var (dx,dz)=TowerSearchOffset(plan.TowerSearch++);
                int angle=(x+z+TickNumber/256)&3;
                for (int i=0;i<4;i++)
                {
                    var site=PlaceSettlementPlan(plan.Owner,4,x+dx,z+dz,(angle+i)&3,preserveVillageAccess:true);
                    if (site==null) continue;
                    site.FrontierIndex=plan.NextTowerOrder++;
                    plan.TowerSearch=-1;
                    return;
                }
            }
            if (plan.TowerSearch==candidates)
            {
                plan.NextTowerOrder++;
                plan.TowerSearch=-1;
            }
        }

        private static (int x,int z) TowerSearchOffset(int index)
        {
            int radius=((int)Math.Sqrt(index+1)+1)/2,side=2*radius;
            int position=index-4*radius*(radius-1),along=position%side;
            return (position/side) switch
            {
                0=>(radius,radius-along),
                1=>(radius-along,-radius),
                2=>(-radius,-radius+along),
                _=>(-radius+along,radius)
            };
        }

        private void StaffFrontierTowers(InfernoOpening plan)
        {
            int count=RoleCount(plan.Owner,UnitRole.Firewarrior);
            int stage=plan.NextTowerOrder;
            bool dakini=plan.Owner==Tribe.Dakini;
            if (stage<=(dakini ? 0 : 1) || count<=1) return;
            int last=plan.Owner==Tribe.Matak ? 0 : 1;
            if (count>3 && (dakini ? stage>=4 : stage==plan.TowerOrders.Count)) last=plan.TowerOrders.Count-1;
            foreach (var site in dwellings)
            {
                if (site.Tribe!=plan.Owner || site.Model!=4 || !site.Complete ||
                    site.FrontierIndex>last || IsSpellDefenceTower(plan,site)) continue;
                if (site.Occupants.Count>0 && (site.Garrison==null || site.Garrison.Role is UnitRole.Shaman or UnitRole.Firewarrior)) continue;
                OrderTowerSpecialist(site,UnitRole.Firewarrior,replaceGuard:true);
            }
        }

        // If a raid requests her, the Shaman can leave the defence tower with the party.
        private static bool AvailableRaidBody(SimUnit person) =>
            CanAttend(person) || person.Role==UnitRole.Shaman && person.IsAlive && person.InGuardTower;

        private static bool IsSpellDefenceTower(InfernoOpening plan,DwellingSite tower) =>
            tower.FrontierIndex>=0 && plan.SpellDefence.HasValue &&
            plan.TowerOrders[tower.FrontierIndex]==plan.SpellDefence.Value;
    }
}
