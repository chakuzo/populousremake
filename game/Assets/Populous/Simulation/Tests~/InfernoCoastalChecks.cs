using System;
using System.Linq;
using PopulousRemake;

internal static class InfernoCoastalChecks
{
    // EE 4752, Inferno seed 1323064260. Blue built homes at (36,25) and (26,35).
    // Its Shaman and a Brave crossed the same two paid bridges in sequence.
    internal static void Compare(string map)
    {
        var sim=InfernoChecks.LoadMatch(map,out var land,seed:1323064260);
        var shaman=sim.Shaman;
        var walker=sim.Braves[0];
        void Advance(int turn) { while(sim.TickNumber<turn)sim.Tick(); }
        static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Inferno coastal crossing: "+message);
        }

        void AssignBuilders(DwellingSite site)
        {
            Require(site!=null,"native house plan rejected");
            foreach(var worker in sim.Braves.Where(p=>p.IsAlive)
                .OrderBy(p=>(p.X-site.X)*(p.X-site.X)+(p.Z-site.Z)*(p.Z-site.Z)).Take(4))
                sim.Orders.OrderBuild(worker,site);
        }

        bool At(SimUnit person,int x,int z)
        {
            float dx=GridRoutes.Delta(person.X,x,land.Size),dz=GridRoutes.Delta(person.Z,z,land.Size);
            return person.IsAlive && dx*dx+dz*dz<=600f*600f/(512*512);
        }

        Advance(1);
        for(int model=2;model<=21;model++)sim.Orders.SetSpellCharging(model,model==12);
        Advance(16);
        var first=sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,36,25);
        Advance(48);
        AssignBuilders(first);
        Advance(304);
        Require(sim.Orders.OrderMove(shaman,126,55),"western ridge unreachable");
        Advance(560);
        var second=sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,26,35);
        var householder=sim.Braves.Last(p=>p.IsAlive && p!=walker);
        sim.Orders.OrderEnterDwelling(householder,first);
        Advance(592);
        AssignBuilders(second);
        Advance(900);
        sim.Orders.OrderMove(shaman,126,55);
        Require(sim.Orders.OrderMove(walker,126,55),"starting Brave rejected the ridge");

        foreach(var leg in new[]{(turn:1942,fromX:126,fromZ:55,toX:117,toZ:49),
                                 (turn:3412,fromX:117,fromZ:49,toX:112,toZ:47)})
        {
            Advance(leg.turn);
            while(sim.SpellShots(12)==0 && sim.TickNumber<leg.turn+512)sim.Tick();
            int shots=sim.SpellShots(12),release=sim.TickNumber;
            Require(shots>0 && At(shaman,leg.fromX,leg.fromZ) && At(walker,leg.fromX,leg.fromZ),
                "both people and an earned Land Bridge charge must reach the launch point");
            Require(sim.Orders.CastSpell(12,leg.toX,leg.toZ),"paid Land Bridge rejected");
            Advance(release+32);
            Require(sim.SpellShots(12)==shots-1,"bridge did not debit one shot");
            Advance(release+92);
            Require(sim.Orders.OrderMove(shaman,leg.toX,leg.toZ) &&
                    sim.Orders.OrderMove(walker,leg.toX,leg.toZ),"new ground rejected a walking order");
            while((!At(shaman,leg.toX,leg.toZ) || !At(walker,leg.toX,leg.toZ)) &&
                  sim.TickNumber<release+480)sim.Tick();
            Require(At(shaman,leg.toX,leg.toZ) && At(walker,leg.toX,leg.toZ),"people did not cross");
            Console.WriteLine($"Blue Land Bridge ({leg.toX},{leg.toZ}) cast on {release}, EE {leg.turn}. Both people across on {sim.TickNumber}.");
        }

        var samples=new[]{(126,54,875),(122,53,492),(120,52,276),(118,51,102),
                          (117,49,90),(115,50,275),(113,49,551),(112,47,614)};
        var heights=samples.Select(c=>TerrainSurface.SpellAltitude(land,c.Item1,c.Item2)).ToArray();
        int largestDifference=heights.Select((height,i)=>Math.Abs(height-samples[i].Item3)).Max();
        Console.WriteLine($"Final coastal heights {string.Join("/",heights)}, worst difference from EE {largestDifference}.");
        Require(largestDifference<=32,"bridge height samples diverged from the original profile");
    }
}