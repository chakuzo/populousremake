using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Keep the actual lobby/controller identity but supply the same
        // human orders in every run. This helper exists only in Tests~.
        internal void ScriptEconomy(Tribe tribe)
        {
            if(stewards[(int)tribe] is {} ai)ai.NextDecision=int.MaxValue;
        }
    }
}

internal static partial class ShoreChecks
{
    private static void EqualEconomy()
    {
        IEnumerable<(int turn,int population,int housing,int income,int shots,int charge,
            int home,int school,int fees,int graduates)> Script(Tribe owner,ShorePlayer role)
        {
            int seat=(int)owner;
            var roster=Roster(ShoreRules.Seats,ShoreRules.Seats);
            if(seat!=0)roster[seat]=roster[seat].With(player:role);
            var (sim,_)=World(new ShoreRules(roster));
            // The lobby requires a human host. Use the same takeover
            // as a simulation trial to give the host an AI controller.
            if(seat==0)Check(sim.SetSteward(owner,role),"host takeover");
            sim.SetViewer(owner);
            sim.ScriptEconomy(owner);
            Check(sim.StewardOf(owner)==role,"lost the requested controller");
            Check(sim.Orders.FocusSpellCharging(3),"save for one Lightning");
            var builders=sim.MyPeople.ToArray();
            DwellingSite Place(int model,int x,int z)
            {
                var p=sim.Shores.Map.Camp(roster[seat].Start,x,z);
                return sim.Orders.PlaceSettlementPlan(owner,model,p.x,p.z,0);
            }
            var house=Place(1,-6,2);
            var school=Place(7,7,2);
            Check(house!=null && school!=null,"building plots");
            int graduates=0;
            sim.SettlementTrained+=(_,p)=>{if(p.Tribe==owner)graduates++;};
            for(int i=0;i<builders.Length;i++)
                Check(sim.Orders.OrderBuild(builders[i],i<3?house:school),"same work order");
            bool enrolled=false;
            for(int i=0;i<2160;i++)
            {
                sim.Tick();
                if(!enrolled && house.Complete && school.Complete)
                {
                    Check(sim.Orders.OrderTrain(builders[3],school),"same tuition");
                    enrolled=true;
                }
                yield return (sim.TickNumber,sim.TribePopulation(owner),sim.HousingCapacity(owner),
                    sim.SpellChargeRate().income,sim.SpellShots(3),sim.SpellChargeBalance(3).mana,
                    house.Complete?-1:house.Wood,school.Complete?-1:school.Wood,
                    school.Construction.TrainingMana,graduates);
            }
            Check(enrolled && graduates==1 && sim.SpellShots(3)>0,"script needs an actual graduate and spell");
        }
        for(int seat=0;seat<ShoreRules.Seats;seat++)
        {
            var control=Script((Tribe)seat,ShorePlayer.Human).ToArray();
            foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
            {
                int tick=0;
                foreach(var row in Script((Tribe)seat,level))
                {
                    Check(row==control[tick],$"{level} at seat {seat} diverged on turn {tick+1}: {row} vs {control[tick]}");
                    tick++;
                }
            }
            Console.WriteLine($"Seat {seat} human and all four controllers agreed for {control.Length} turns. "+
                $"House {control.First(r=>r.home<0).turn}, school {control.First(r=>r.school<0).turn}, "+
                $"graduate {control.First(r=>r.graduates>0).turn}, Lightning {control.First(r=>r.shots>0).turn}.");
        }
    }
}
