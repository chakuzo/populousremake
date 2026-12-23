using System;
using System.Linq;
using PopulousRemake;

internal static class FireDisasterChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException("Firestorm/Volcano: "+detail);
    }

    private static IslandSimulation Opening(Program.Field land,int altitude)
    {
        for(int z=0;z<land.Size;z++)
        for(int x=0;x<land.Size;x++) land.SetHeight(x,z,altitude);
        var people=Enumerable.Range(0,24).Select(i=>((float)(2+i%4),(float)(30+i/4))).ToArray();
        return IslandSimulation.CreateFourTribeMatch(land,3,4,people,new[] {
            (Tribe.Matak,UnitRole.Shaman,18,22),(Tribe.Matak,UnitRole.Brave,21,21),
            (Tribe.Dakini,UnitRole.Shaman,25,26),(Tribe.Dakini,UnitRole.Brave,27,26)},4752);
    }

    internal static void Run()
    {
        foreach(var (model,altitude) in new[] {(8,64),(16,64),(16,512)})
        {
            var land=new Program.Field(64);
            var sim=Opening(land,altitude);
            sim.SetSpellCharging(2,false);sim.SetSpellCharging(17,false);
            Check(sim.SetSpellCharging(model,true),"arm charging");
            while(sim.SpellShots(model)==0 && sim.TickNumber<30000) sim.Tick();
            FireDisasterCast spell=null; sim.FireDisasterStarted+=cast=>spell=cast;
            Check(sim.CheckFireDisaster(model,29,30)==IslandSimulation.CastTarget.OutOfRange,"range");
            Check(sim.CastFireDisaster(model,63,4) && !sim.CastFireDisaster(model,63,4) && spell!=null,"earned cast");
            while(sim.TickNumber<spell.ImpactTurn) sim.Tick();
            Check(sim.SpellShots(model)==0,"consume on impact");
            if(model==8)
            {
                while(sim.TickNumber<spell.ImpactTurn+230)sim.Tick();
                Check(spell.Meteors.Count==55,"opening rock and 54 successive shots");
                for(int i=0;i<55;i++)
                {
                    var stone=spell.Meteors[i];
                    float dx=GridRoutes.Delta(63,stone.X,64),dz=GridRoutes.Delta(4,stone.Z,64);
                    float radius=i==0?0:FireDisasterCast.StormRadius;
                    Check(stone.Start==spell.ImpactTurn+4*i && stone.Altitude==altitude+(i==0?1180:1540) &&
                        dx*dx+dz*dz<=radius*radius && stone.Land==stone.Start+(i==0?6:10),
                        "meteor interval, height and spread");
                }
            }
            else if(altitude==512)
            {
                int MarkedInPatch()
                {
                    int marked=0;
                    for(int z=-10;z<=10;z++)
                    for(int x=-10;x<=10;x++)
                        if(sim.IsScorched(GridRoutes.Wrap(63+x,land.Size),GridRoutes.Wrap(4+z,land.Size))) marked++;
                    return marked;
                }
                while(sim.TickNumber<spell.ImpactTurn+180) sim.Tick();
                int early=MarkedInPatch();
                Check(early>=120 && early<=185,"lava spilled beyond the measured early footprint: "+early);
                while(sim.TickNumber<spell.ImpactTurn+212) sim.Tick();
                int core=land.GetHeight(63,4);
                Check(MarkedInPatch()>=370 && core>=960 && core<=985,"late deposits and cooled crater height: "+core);
            }
            else
            {
                while(sim.TickNumber<spell.ImpactTurn+80)sim.Tick();
                Check(land.GetHeight(2,4)==64,"ground moved before the audible warning");
                sim.Tick();
                Check(land.GetHeight(2,4)==76 && land.GetHeight(63,4)==63,"first rim rise and central depression");
                while(sim.TickNumber<spell.ImpactTurn+139)sim.Tick();
                Check(land.GetHeight(2,4)==819 && land.GetHeight(3,4)==409 && land.GetHeight(63,4)>=908 &&
                    land.GetHeight(5,4)==64 && spell.Meteors.Count>0,"native crater and wraparound eruption");
                int visitors=0;
                SimUnit Visitor(int age)
                {
                    while(sim.TickNumber<spell.ImpactTurn+age-1) sim.Tick();
                    var visitor=sim.Braves[visitors++];
                    visitor.X=63; visitor.Z=4;
                    visitor.SetLife(20000);
                    sim.Tick();
                    return visitor;
                }
                Check(Visitor(190).GroundFire==spell.Fire,"late arrival on the active volcano escaped the fire");
                Check(Visitor(213).GroundFire==spell.Fire,"final hot turn of the central flow");
                Check(Visitor(214).GroundFire==null,"new arrival after the native flow became safe");
            }
        }
        Console.WriteLine("Firestorm and Volcano passed natural stock, range, flight and expenditure; 54 meteors every four turns, the 80-turn eruption warning, four measured rim heights and a wrapped crater.");
    }
}
