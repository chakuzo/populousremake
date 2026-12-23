using System;
using System.IO;
using System.Linq;
using System.Reflection;
using PopulousRemake;

internal static class HarbourChecks
{
    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException("Harbour: "+message);
    }

    // Build with real workers and pay for three launches without intervening
    // between them. One click must still be able to send a pilot to an occupied cell.
    internal static void Launches()
    {
        foreach(int model in new[]{13,15})
        {
            var world=new Program.Field(48){CellNavigation=true};
            for (int z=4;z<34;z++)
            for (int x=4;x<32;x++)
                if (x<=12 || x>=22) world.SetHeight(x,z,64);
            var workers=Enumerable.Range(0,8).Select(i=>((float)(6+i%4),(float)(8+i/4))).ToArray();
            var sim=IslandSimulation.CreateFourTribeMatch(world,6,8,workers,new[]{(Tribe.Dakini,UnitRole.Brave,26,20)},4752);
            bool balloon=model==15;
            sim.AddLooseTimber(7,12,balloon ? 2000 : 1700);
            var yard=balloon ? sim.PlaceSettlementPlan(Tribe.Blue,15,9,15,0) :
                sim.PlaceSettlementPlan(Tribe.Blue,13,11,15,1);
            Check(yard!=null,"test site");
            foreach (var person in sim.Braves) Check(sim.OrderBuild(person,yard),"construction");
            while(!yard.Complete && sim.TickNumber<2700) sim.Tick();
            Check(yard.Complete,"workers could not complete workshop");
            foreach(var worker in sim.Braves.Take(4)) Check(sim.OrderEnterDwelling(worker,yard),"pilot assignment");
            while((sim.Boats.Count<3 || sim.Boats.Any(b=>b.Route!=null)) && sim.TickNumber<6500) sim.Tick();
            Check(sim.Boats.Count==3 && sim.Boats.All(b=>b.Route==null && b.Passengers.Count==1),
                $"model {model} produced {sim.Boats.Count} crews by {sim.TickNumber}");
            var places=sim.Boats.Select(b=>(b.X,b.Z)).ToArray();
            int distinct=places.Distinct().Count();
            Check(distinct==3,$"model {model} sent three pilots to {distinct} berths");
            var first=sim.Boats[0];var last=sim.Boats[2];
            Check(sim.Orders.OrderBoatMove(last,(int)first.X,(int)first.Z),"explicit move");
            for (int i=0;i<100 && last.Route!=null;i++) sim.Tick();
            Check(last.X==first.X && last.Z==first.Z,"an explicit destination got reassigned");
        }
        Console.WriteLine("Three paid boats and three balloons reserved distinct destinations. Explicit moves retained the chosen cell.");
    }

    internal static void Pilots(string level)
    {
        foreach(bool flooded in new[]{false,true})
        {
            var world=new Program.Field(128){CellNavigation=true};
            for(int z=0;z<128;z++)
            for(int x=0;x<128;x++)
                if (x<15 || x>=54 && x<94) world.SetHeight(x,z,80);
            var green=Tribe.Matak;
            var sim=IslandSimulation.CreateFourTribeMatch(world,6,8,new[]{(10f,12f)},
                new[]{(green,UnitRole.Shaman,68,82),(green,UnitRole.Brave,55,80),(green,UnitRole.Brave,55,88),
                    (green,UnitRole.Warrior,55,90)},4752);
            sim.StartDwellings(Array.Empty<(int,int,int)>());
            SimBoat PutAboard(SimUnit person,int x,int z)
            {
                var hull=sim.LaunchVehicle(person.Tribe,1,x,z);
                typeof(IslandSimulation).GetMethod("Board",BindingFlags.NonPublic|BindingFlags.Instance)
                    .Invoke(sim,new object[]{person,hull});
                return hull;
            }
            var workers=sim.Enemies.Where(p=>p.Role==UnitRole.Brave).ToArray();
            var pilot=workers[0];
            var first=PutAboard(pilot,43,80);
            var second=PutAboard(workers[1],43,88);
            var passenger=PutAboard(sim.Enemies.Single(p=>p.Role==UnitRole.Warrior),38,92);
            var blue=PutAboard(sim.Brave,35,18);
            while (sim.TickNumber<127) sim.Tick();
            var plan=InfernoOpening.Load(Path.GetDirectoryName(level)).Single(p=>p.Owner==green);
            if (flooded)
            {
                for (int z=80;z<=84;z++)
                for (int x=66;x<=70;x++) world.SetHeight(x,z,0);
                var caster=sim.Enemies.Single(p=>p.Role==UnitRole.Shaman);
                caster.X=76;caster.Z=86;
            }
            sim.StartInfernoOpponents(new[]{plan});
            Check(sim.OrderBoatMove(second,20,28),"reserved voyage");
            var route=second.Route;
            sim.Tick();
            Check(second.Route==route && second.Landing.Count==0,"an active journey was redirected");
            Check(blue.Route==null && passenger.Route==null,"player or non-worker was recalled");
            Check(first.Route!=null && first.Landing.Contains(pilot) && pilot.Boat==first,"pilot did not sail");
            var hash=sim.InfernoStateFingerprint();
            first.BeachZ++;
            Check(hash!=sim.InfernoStateFingerprint(),"landing destination missing from fingerprint");
            first.BeachZ--;
            while ((pilot.Boat!=null || pilot.IsAirborne || pilot.WadingAshore) && sim.TickNumber<350) sim.Tick();
            Check(pilot.IsAlive && !pilot.IsDrowning && pilot.Boat==null && !pilot.IsAirborne &&
                !pilot.WadingAshore && pilot.X>=52 && first.Passengers.Count==0,"pilot did not return on dry ground");
            Check(blue.Passengers.Count==1 && blue.Route==null && passenger.Passengers.Count==1,"another pilot's order was lost");
        }
        Console.WriteLine("Idle workers returned after dock loss, including with a flooded home. Active voyages, Blue boats and soldier crews were preserved.");
    }
}
