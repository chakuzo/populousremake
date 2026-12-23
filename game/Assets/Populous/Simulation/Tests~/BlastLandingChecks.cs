using System;
using PopulousRemake;

internal static class BlastLandingChecks
{
    // Ground casts on the installed Inferno terrain. Coordinates are unsigned
    // 16-bit native positions. Height is measured above the local triangle.
    internal static void Run(string map)
    {
        InfernoChecks.LoadMatch(map,out var land);
        Check(land,27,61,-170,150,new[]{
            (9,13528,32020,377,3900,true), (11,12768,32780,742,3800,true),
            (16,11858,33690,0,3800,true), (17,11809,33825,0,3800,false),
            (19,11996,33977,0,3800,false), (23,12762,34022,0,3800,false), (27,13229,34020,0,3800,false)
        });
        Check(land,22,56,120,110,new[]{
            (19,12806,30092,0,3800,true), (22,12558,30520,95,3800,false),
            (23,12376,30710,13,3800,true), (24,12196,30898,0,3800,true),
            (25,12050,31052,0,3100,false), (29,11690,31390,0,3100,false)
        });
        Check(land,31,35,181,-129,new[]{
            (16,18319,16354,386,3800,true), (20,19015,15771,0,3100,false), (25,19753,15567,0,3100,false)
        });
        LightningPeopleChecks.CheckRidge(land);
        Console.WriteLine("Three original Inferno Blasts matched airborne and grounded positions, ledge falls and life.");
    }

    private static void Check(Program.Field land,int x,int z,int offsetX,int offsetZ,
        (int age,int x,int z,int height,int life,bool airborne)[] samples)
    {
        var sim=IslandSimulation.CreateSkirmish(land,new[]{(UnitRole.Brave,x,z)},4752);
        // The reference casts on turn 12. Keep the same phase for regeneration.
        for (int i=0;i<12;i++) sim.Tick();
        sim.Shaman.X=x-3;
        sim.Shaman.Z=z;
        var victim=sim.Enemies[0];
        victim.X=x+offsetX/512f;
        victim.Z=z+offsetZ/512f;
        victim.SetLife(4000);
        if (!sim.CastBlast(x,z)) throw new Exception($"Blast at ({x},{z}) was rejected.");
        foreach (var s in samples)
        {
            while (sim.TickNumber<12+s.age) sim.Tick();
            if (x==27 && z==61 && s.age==9)
            {
                bool hasStart=sim.TryBlastFlightPose(victim,0,out var start);
                bool hasEnd=sim.TryBlastFlightPose(victim,1,out var end);
                // Native turn nine moves twice: first by the blast wave, then by the body.
                // Rendering starts after the first push and finishes at its recorded D3 position.
                if (!hasStart || !hasEnd || (start.x+.5f)*512!=13718 || (start.z+.5f)*512!=31830 ||
                    start.altitude!=483 || (end.x+.5f)*512!=13528 || (end.z+.5f)*512!=32020 || end.altitude!=579)
                    throw new Exception($"Ridge Blast draw endpoints {start} to {end}");
            }
            int rx=(int)Math.Round((victim.X+.5f)*512), rz=(int)Math.Round((victim.Z+.5f)*512);
            if (rx!=s.x || rz!=s.z || victim.AirHeight!=s.height || victim.Life!=s.life || victim.IsAirborne!=s.airborne)
                throw new Exception($"Blast at ({x},{z}) +{s.age}: person ({rx},{rz}), height {victim.AirHeight}, life {victim.Life}, airborne {victim.IsAirborne}; expected {s}.");
        }
    }
}
