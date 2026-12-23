using System;
using System.Collections.Generic;
using PopulousRemake;

internal static class LightningChecks
{
    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Lightning: " + message);
    }

    private static Program.Field Flat(int altitude)
    {
        var field = new Program.Field(128);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++)
            field.SetHeight(x, z, altitude);
        return field;
    }

    private static void NativeTrace(int x, int z, int targetX, int targetZ, int ground,
                                    int cloudX, int cloudZ, int particles, int impact,
                                    int lightningRadius, int bridgeRadius, int aimAltitude = 0)
    {
        var world = Flat(ground);
        // The typed reference casts used Y=0. Ordinary inputs supply their terrain Y.
        int ix = (int)Math.Floor(targetX / 512f), iz = (int)Math.Floor(targetZ / 512f);
        for (int zOffset = 0; zOffset < 2; zOffset++)
        for (int xOffset = 0; xOffset < 2; xOffset++)
            world.SetHeight(GridRoutes.Wrap(ix + xOffset, world.Size),
                GridRoutes.Wrap(iz + zOffset, world.Size), aimAltitude);
        float sx = x / 512f - .5f, sz = z / 512f - .5f;
        var strike = new LightningStrike(world, 0, sx, sz, (targetX - x) / 512f, (targetZ - z) / 512f);
        int count = 0;
        for (int age = 0; age <= impact; age++) strike.Flight.Emit(age, (_, _, _) => count++);
        Require((strike.CloudX + .5f) * 512 == cloudX && (strike.CloudZ + .5f) * 512 == cloudZ, "airborne origin");
        Require(count == particles && strike.ImpactTurn == impact, "shot count or impact turn");
        var sim = new IslandSimulation(world, sx, sz, sx, sz);
        Require(sim.CurrentSpellRange(24) * 512 == lightningRadius && sim.CurrentSpellRange(20) * 512 == bridgeRadius,
                "elevation-dependent spell radius");
        Require(sim.CheckLandBridgeTarget(sx + bridgeRadius / 512f, sz) == IslandSimulation.CastTarget.Available &&
                sim.CheckLandBridgeTarget(sx + (bridgeRadius + 1) / 512f, sz) == IslandSimulation.CastTarget.OutOfRange,
                "Land Bridge radius boundary");
    }

    internal static void Run()
    {
        LightningPeopleChecks.Run();
        NativeTrace(4864, -2304, 6656, -1792, 203, 5178, -2211, 20, 9, 5880, 4900);
        NativeTrace(4352, -10496, 2884, -6410, 128, 3397, -7858, 47, 11, 5520, 4600);
        NativeTrace(3328, 6912, 7220, 6702, 394, 5685, 6777, 38, 10, 6792, 5660);
        NativeTrace(768, -8704, -660, -7442, 65, 493, -8456, 24, 10, 5208, 4340);
        NativeTrace(2304, -6400, 2304, -3840, 0, 2304, -5376, 29, 10, 4896, 4080);
        NativeTrace(2304, -6400, 2304, -6400, 0, 2304, -4864, 34, 10, 4896, 4080);
        NativeTrace(2304, -3840, -256, -1280, 1, 830, -2367, 42, 11, 4896, 4080, 75);
        NativeTrace(4864, -2304, 4864, -2304, 203, 4864, -768, 34, 10, 5880, 4900, 203);
        foreach (var row in new[] { (4, 204), (5, 205), (96, 223), (257, 256), (302, 264),
                                    (511, 306), (650, 334), (896, 384), (1200, 384) })
        {
            var elevated = new IslandSimulation(Flat(row.Item1), 4, 8, 4, 8);
            Require(elevated.CurrentSpellRange(24) * 512 == 24 * row.Item2 &&
                    elevated.CurrentSpellRange(20) * 512 == 20 * row.Item2, "range interpolation and cap");
        }

        var field = Flat(128);
        field.Buildings.Add(10, 10, 512);
        var sim = new IslandSimulation(field, 0, 10, 2, 9);
        Require(!sim.CastLightning(0, 10), "unearned shot accepted");
        sim.StartCentralWorship(2, 10, 10, 10, lightningOccurrences: 2);
        Require(sim.OrderWorship(sim.Brave, WorshipSite.Lightning), "could not worship for incoming charges");
        for (int i = 0; i < 500 && sim.LightningCharges < 2; i++) sim.Tick();
        Require(sim.LightningCharges == 2, "two one-shots were not earned");
        Require(!sim.CastLightning(5521 / 512f, 10) && !sim.CastLightning(float.NaN, 10) && sim.LightningCharges == 2,
                "failed cast consumed charge");
        Require(sim.CheckLightningTarget(5520 / 512f, 10) == IslandSimulation.CastTarget.Available, "edge of radius");
        var hits = new List<(int turn, float x, float z)>();
        var casts = new List<LightningStrike>();
        sim.LightningImpact += (x, z) => hits.Add((sim.TickNumber, x, z));
        sim.LightningStarted += casts.Add;
        Require(sim.CastLightning(118, 10), "wrapped long shot");
        int start = sim.TickNumber;
        for (int i = 0; i < 10; i++)
        {
            Require(sim.IsShamanCasting && !sim.CastLightning(0, 10) && !sim.OrderMove(sim.Shaman, 1, 10),
                    "cast interrupted or charged twice during gesture");
            Require(sim.LightningCharges == (sim.TickNumber < casts[0].CloudTurn - 1 ? 2 : 1), "inventory debit turn");
            sim.Tick();
        }
        Require(!sim.IsShamanCasting && sim.CastLightning(2, 10) && hits.Count == 0,
                "second shot should be available before first distant impact");
        for (int i = 0; i < 25; i++) sim.Tick();
        Require(casts.Count == 2 && hits.Count == 2 && hits[0] == (casts[0].ImpactTurn, 118f, 10f) &&
                hits[1] == (casts[1].ImpactTurn, 2f, 10f) && casts[0].ImpactTurn > start + 10 &&
                sim.LightningCharges == 0 && !sim.CastLightning(0, 10), "impact position, turn or inventory");
        Require(sim.RecentStrikes.Count == 2 && sim.RecentStrikes[0] == casts[0] && sim.RecentStrikes[1] == casts[1],
                "lightning ground fires must survive the last airborne frame");
        while (sim.TickNumber < casts[0].ImpactTurn + 30) sim.Tick();
        Require(sim.RecentStrikes.Count == 2, "the final puff vanished early");
        sim.Tick();
        Require(sim.RecentStrikes.Count == 1 && sim.RecentStrikes[0] == casts[1], "the expired strike remained visible");
        sim.StartCentralWorship(2, 10, 10, 10, lightningOccurrences: 1);
        Require(sim.OrderWorship(sim.Brave, WorshipSite.Lightning), "repeat campaign worship");
        for (int i = 0; i < 500 && sim.LightningCharges == 0; i++) sim.Tick();
        Require(sim.CastLightning(118, 10), "pre-co-op shot");
        sim.Tick();
        sim.SetCoopRoster(true);
        for (int i = 0; i < 25; i++) sim.Tick();
        Require(!sim.IsLightningCasting && hits.Count == 2 && sim.LightningCharges == 0 && sim.RecentStrikes.Count == 0, "cast survived co-op reset");
        Console.WriteLine("Lightning: eight native trajectories and radii, two earned overlapping casts and impacts passed.");
    }
}
