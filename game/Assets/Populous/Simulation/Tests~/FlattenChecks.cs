using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class FlattenChecks
{
    private static uint TerrainHash(IPlayfield land,int x,int z)
    {
        uint hash=2166136261;
        for (int iz=z-5;iz<=z+5;iz++)
        for (int ix=x-5;ix<=x+5;ix++) hash=unchecked((hash^(uint)land.GetHeight(ix,iz))*16777619);
        return hash;
    }

    private static void CheckSeaFloor()
    {
        foreach (var (outer,inner,centre,first,seventh,last) in new[]{
            (320,320,0,1837162551u,2125684920u,3812568244u),
            (0,0,0,3454935615u,3454935615u,1324469172u),
            (0,32,0,369262167u,854586299u,3619917556u),
            (320,0,0,2450810431u,2450810431u,661232908u),
            (0,0,1,1621292663u,1621292663u,1324469172u),
            (0,3,0,3001290294u,3001290294u,1168660716u)})
        {
            var land=new Program.Field(32);
            const int x=16,z=16;
            for (int iz=-10;iz<=10;iz++)
            for (int ix=-10;ix<=10;ix++)
                land.SetHeight(x+ix,z+iz,ix>=0 && ix<=1 && iz>=0 && iz<=1 ? centre :
                    Math.Abs(ix)<=3 && Math.Abs(iz)<=3 ? inner : outer);
            var cast=new FlattenCast(land,new SimUnit(UnitRole.Shaman,x-4,z,32,Tribe.Blue),x,z,0);
            for (int age=0;age<=15;age++)
            {
                cast.AdvanceGround(land,cast.ImpactTurn+age);
                if (age!=1 && age!=7 && age!=15) continue;
                uint expected=age==1 ? first : age==7 ? seventh : last;
                if (TerrainHash(land,x,z)!=expected)
                    throw new InvalidOperationException($"Flatten over water ({outer},{inner},{centre}) age {age}, got {TerrainHash(land,x,z)} expected {expected}.");
            }
        }
    }

    private static void CheckFoundations()
    {
        var rows=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","flatten-buildings-4752.csv"))
            .Skip(1).Select(line=>line.Split(',').Select(long.Parse).ToArray());
        int scenarios=0,samples=0;
        foreach (var group in rows.GroupBy(r=>(model:(int)r[0],angle:(int)r[1],dx:(int)r[2],dz:(int)r[3],goal:(int)r[4],phase:(int)r[5])))
        {
            var (model,angle,dx,dz,goal,phase)=group.Key;
            const int x=30,z=30;
            var land=new Program.Field(64);
            for (int iz=0;iz<64;iz++)
            for (int ix=0;ix<64;ix++) land.SetHeight(ix,iz,320);
            var sim=IslandSimulation.CreateFourTribeMatch(land,x-5,z,new[]{(18f,19f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,48,50),(Tribe.Dakini,UnitRole.Brave,47,49)},4752);
            var site=sim.PlaceSettlementPlan(Tribe.Blue,model,x+dx,z+dz,angle);
            if (site==null) throw new InvalidOperationException("Unable to place foundation "+group.Key);
            // The native probe creates the completed building on level ground before disturbing the four central vertices.
            site.Construction.Stage=4;
            site.Construction.Wood=site.Construction.RequiredWood;
            sim.Tick();
            if (site.Walls==null) throw new InvalidOperationException("Missing completed wall");
            sim.GrantHeadShot(15);
            for (int iz=z;iz<=z+1;iz++)
            for (int ix=x;ix<=x+1;ix++) land.SetHeight(ix,iz,goal);
            var flight=new FlattenCast(land,sim.Shaman,x,z,0);
            while ((sim.TickNumber+flight.Flight.ReleaseTurn)%4!=phase) sim.Tick();
            int impact=sim.TickNumber+flight.Flight.ReleaseTurn;
            if (!sim.Orders.CastSpell(15,x,z)) throw new InvalidOperationException("Flatten was refused");
            foreach (var row in group.OrderBy(r=>r[6]))
            {
                while (sim.TickNumber<impact+row[6]) sim.Tick();
                int state=site.Walls.Destroyed ? 0 : site.CollapseTurn==sim.TickNumber+1 ? 3 : 2;
                uint hash=TerrainHash(land,x,z);
                int roof=site.FoundationAltitude ?? (row[6]==0 ? 320 : TerrainSurface.SpellAltitude(land,site.X,site.Z));
                if (state!=row[7] || state!=0 && roof!=row[8] || hash!=(uint)row[9])
                    throw new InvalidOperationException($"Flatten foundation {group.Key} age {row[6]}: state {state}/{row[7]}, roof {roof}/{row[8]}, terrain {hash}/{row[9]}.");
                if (state==0 && sim.Dwellings.Contains(site)) throw new InvalidOperationException("Destroyed roof still owns its plot.");
                samples++;
            }
            scenarios++;
        }
        Console.WriteLine($"Flatten foundations matched {scenarios} native cases at {samples} sample turns, including roof height, collapse and every vertex on the surrounding 11x11 patch.");
    }

    internal static void Run()
    {
        TerrainBuildingChecks.Run();
        CheckSeaFloor();
        CheckFoundations();
        int n=0, matches=0, worst=0;
        var rows=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","flatten-4752.csv"))
            .Skip(1).Select(line=>line.Split(',').Select(int.Parse).ToArray());
        foreach (var probe in rows.GroupBy(row=>(x:row[0],z:row[1],offset:row[2])))
        {
            var land=new Program.Field(128);
            var (x,z,offset)=probe.Key;
            // The extra coastal vertices determine when a zero-height parcel becomes land.
            foreach (var row in probe) land.SetHeight(x+row[4],z+row[5],row[6]);
            float aim=x+offset/512f;
            if (TerrainSurface.SpellAltitude(land,aim,z)!=probe.First()[3])
                throw new InvalidOperationException($"Flatten altitude at {aim},{z}.");
            var caster=new SimUnit(UnitRole.Shaman,x-4,z,128,Tribe.Blue);
            var cast=new FlattenCast(land,caster,aim,z,0);
            for (int t=0;t<=15;t++)
            {
                cast.AdvanceGround(land,cast.ImpactTurn+t);
                if (t==0) continue;
                foreach (var row in probe)
                {
                    int actual=land.GetHeight(x+row[4],z+row[5]);
                    int delta=Math.Abs(actual-row[6+t]);
                    n++;
                    if (delta==0) matches++;
                    worst=Math.Max(worst,delta);
                    if (t==15 && Math.Abs(row[4])<=3 && Math.Abs(row[5])<=3 &&
                        !(Math.Abs(row[4])==3 && Math.Abs(row[5])==3) && actual!=row[3])
                        throw new InvalidOperationException("Incomplete Flatten footprint.");
                }
            }
        }
        if (matches!=n) throw new InvalidOperationException($"Flatten trace {matches}/{n}, max {worst}.");

        var field=new Program.Field(32);
        for (int z=0;z<32;z++)
        for (int x=0;x<32;x++) field.SetHeight(x,z,70+x+z);
        var sim=IslandSimulation.CreateFourTribeMatch(field,1,2,new[]{(1f,3f)},
            new[]{(Tribe.Matak,UnitRole.Shaman,16,18),(Tribe.Matak,UnitRole.Brave,16,17)},4752);
        sim.SetSpellCharging(2,false);
        sim.SetSpellCharging(17,false);
        sim.SetSpellCharging(15,true);
        while (sim.SpellShots(15)==0 && sim.TickNumber<15000) sim.Tick();
        if (sim.CheckFlattenTarget(16,18)!=IslandSimulation.CastTarget.OutOfRange || !sim.CastFlatten(31,3) ||
            !sim.IsShamanCasting || sim.CastFlatten(30,3)) throw new InvalidOperationException("Flatten normal cast gating.");
        int altitude=TerrainSurface.SpellAltitude(field,31,3);
        for (int i=0;i<40;i++) sim.Tick();
        if (sim.IsShamanCasting || sim.SpellShots(15)!=0 || field.GetHeight(0,3)!=altitude)
            throw new InvalidOperationException("Flatten did not release its shot, wrap terrain or finish the gesture.");
        Console.WriteLine($"Flatten: {matches}/{n} native vertex-turn samples matched exactly, max difference {worst} height units; three complete footprints and an earned wrapped cast passed.");
    }
}
