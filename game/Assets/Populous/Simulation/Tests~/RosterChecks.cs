using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class RosterChecks
{
    internal static void Run(IPlayfield field, string level)
    {
        CheckSelectedGroupOrders();
        var spawns = new List<(float x, float z)>();
        using var reader = new BinaryReader(File.OpenRead(level));
        for (int i = 0; i < 2000; i++)
        {
            reader.BaseStream.Position = 128 * 128 * 5 + 4 * 16 + 3 + 55 * i;
            if (reader.ReadByte() == 2 && reader.ReadByte() == 1 && reader.ReadByte() == 0)
                spawns.Add((reader.ReadUInt16() >> 9, reader.ReadUInt16() >> 9));
        }
        var authored = new (float, float)[] { (7,107), (9,107), (7,106), (9,108), (9,106), (7,108) };
        var sim = new IslandSimulation(field, 8, 107, spawns);
        sim.FaceBravesToward(8, 107);
        int[] headings = sim.Braves.Select(b => ((int)Math.Round(Math.Atan2(b.FacingX, b.FacingZ) *
                                          (2048 / (2 * Math.PI))) + 2048) % 2048).ToArray();
        if (!headings.SequenceEqual(new[] { 512, 1536, 256, 1280, 1792, 768 }))
            throw new InvalidOperationException("Opening Braves differ from native turn 159 headings.");
        CheckIdlePose(sim, 4, 104, true, false, true, false, false, true);
        CheckIdlePose(sim, 0, 107, false, false, false, false, false, false);
        CheckIdlePose(sim, 7.49f, 107, true, false, true, false, false, true);
        CheckIdlePose(sim, 7.51f, 107, true, true, true, true, true, true);
        sim.Shaman.X = 8;
        if (!spawns.SequenceEqual(authored) || !sim.Braves.Select(b => (b.X, b.Z)).SequenceEqual(authored) ||
            !ReferenceEquals(sim.Brave, sim.Braves[0]) || sim.ActiveBraveCount != 6)
            throw new InvalidOperationException("Starting blue tribe differs from authored World 1.");
        if (!sim.Braves.All(sim.IsIdleBrave) || sim.IsIdleBrave(sim.Shaman))
            throw new InvalidOperationException("All six opening Braves must be available while facing the Shaman.");
        if (!sim.OrderMove(sim.Brave, 4, 120) || !sim.Brave.IsWaitingForRoute || sim.IsIdleBrave(sim.Brave))
            throw new InvalidOperationException("A Brave holding a crossing order was counted as idle.");
        for (int i = 0; i < sim.Braves.Count; i++)
            if (!sim.OrderMove(sim.Braves[i], 5 + i, 109) || sim.Braves.Skip(i + 1).Any(b => b.HasDestination))
                throw new InvalidOperationException("A ground order affected a different Brave.");
        for (int i = 0; i < 5; i++) sim.Tick();
        var paused = sim.Braves.Skip(1).Select(b => (b.X, b.Z)).ToArray();
        sim.SetCoopRoster(true);
        if (sim.ActiveBraveCount != 1 || sim.OrderMove(sim.Braves[5], 4, 115))
            throw new InvalidOperationException("A solo-only follower is active in co-op.");
        for (int i = 0; i < 128; i++) sim.Tick();
        if (sim.Brave.X != 5 || sim.Brave.Z != 109 ||
            !sim.Braves.Skip(1).Select(b => (b.X, b.Z)).SequenceEqual(paused))
            throw new InvalidOperationException("Co-op did not isolate the network-controlled Brave.");
        sim.SetCoopRoster(false);
        for (int i = 0; i < 180; i++) sim.Tick();
        for (int i = 0; i < sim.Braves.Count; i++)
            if (sim.Braves[i].HasDestination || sim.Braves[i].X != 5 + i || sim.Braves[i].Z != 109)
                throw new InvalidOperationException($"Brave {i + 1} did not finish its own order.");
        if (!sim.Braves.All(sim.IsIdleBrave))
            throw new InvalidOperationException("A Brave stayed busy after reaching his destination.");
        sim.SetCoopRoster(true);
        if (sim.Braves.Count(sim.IsIdleBrave) != 1 || !sim.IsIdleBrave(sim.Brave))
            throw new InvalidOperationException("Co-op counted an inactive roster slot as idle.");
        Console.WriteLine($"World 1 roster: {string.Join(", ", authored)}. Six independent orders, idle selection and co-op pause/resume passed.");
    }

    private static void CheckSelectedGroupOrders()
    {
        var field = new Program.Field(16);
        for (int x = 0; x < field.Size; x++) field.SetHeight(x, 4, 80);
        var sim = new IslandSimulation(field, 7, 4, new[] { (6f, 4f), (5f, 4f), (4f, 4f) });
        var group = new[] { sim.Shaman, sim.Braves[2] };
        var unselected = sim.Braves[1];
        sim.OrderMove(unselected, 9, 4);
        sim.OrderMove(sim.Braves[2], 3, 4);
        if (sim.TryOrderGroupMove(group, 0, 3, out int ordered) || ordered != 0 || sim.Braves[2].GoalX != 3)
            throw new InvalidOperationException("A group click on water replaced an existing order.");
        if (!sim.TryOrderGroupMove(group, 15, 4, out ordered) || ordered != 2 || sim.Shaman.GoalX != 15 || sim.Braves[2].GoalX != 0 ||
            sim.Brave.HasDestination || unselected.GoalX != 9)
            throw new InvalidOperationException("The selected group did not receive exactly its two wrapped destinations.");
        for (int i = 0; i < 200; i++) sim.Tick();
        if (sim.Shaman.X != 15 || sim.Braves[2].X != 0 || sim.Brave.X != 6 || unselected.X != 9)
            throw new InvalidOperationException("A selected or unselected follower finished at the wrong point.");
    }

    private static void CheckIdlePose(IslandSimulation sim, float x, float z, params bool[] expected)
    {
        sim.Shaman.X = x;
        sim.Shaman.Z = z;
        for (int t = 0; t < 80; t++) sim.Tick();
        if (!sim.Braves.Select(b => b.IsPrayingToShaman).SequenceEqual(expected))
            throw new InvalidOperationException($"Follower idle poses differ with the Shaman at ({x},{z}).");
    }
}
