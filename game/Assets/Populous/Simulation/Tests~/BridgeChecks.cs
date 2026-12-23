using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using PopulousRemake;

internal static class BridgeChecks
{
    public static void Run(Func<Program.Field> loadLevel)
    {
        CheckWrappedPreview();
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "bridges-4752.csv");
        int passed = 0;
        var preview = new List<(int x, int z)>();
        foreach (string row in File.ReadLines(fixture))
        {
            if (row.StartsWith("case,")) continue;
            string[] fields = row.Split(',');
            var map = loadLevel();
            int sx = int.Parse(fields[1]), sz = int.Parse(fields[2]);
            int ex = int.Parse(fields[3]), ez = int.Parse(fields[4]);
            foreach (string correction in fields[7].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] entry = correction.Split('=');
                int index = int.Parse(entry[0]);
                map.SetHeight(index % map.Size, index / map.Size, int.Parse(entry[1]));
            }

            var bridge = new RisingBridge(map, sx / 512f - 0.5f, sz / 512f - 0.5f,
                (ex - sx) / 512f, (ez - sz) / 512f);
            float startX = sx / 512f - 0.5f, startZ = sz / 512f - 0.5f;
            RisingBridge.FillFootprint(map.Size, startX, startZ, ex / 512f - 0.5f, ez / 512f - 0.5f, preview);
            var flight = new LandBridgeFlight(startX, startZ, (ex - sx) / 512f, (ez - sz) / 512f,
                TerrainSurface.SpellAltitude(map, startX, startZ));
            if (flight.ReleaseTurn != int.Parse(fields[5]))
                throw new InvalidDataException($"{fields[0]} release at {flight.ReleaseTurn}, original at {fields[5]}");
            int x0 = (Math.Min(sx, ex) >> 9) - 5, z0 = (Math.Min(sz, ez) >> 9) - 5;
            int x1 = (Math.Max(sx, ex) >> 9) + 5, z1 = (Math.Max(sz, ez) >> 9) + 5;
            using var samples = new MemoryStream();
            using var writer = new BinaryWriter(samples);
            int rowCount = Math.Max(Math.Abs((ex >> 9) - (sx >> 9)), Math.Abs((ez >> 9) - (sz >> 9)));
            for (int age = 0; age <= IslandSimulation.RiseTicks; age++)
            {
                int smoke = 0;
                bridge.Advance(map, age, (x, z) =>
                {
                    if (smoke >= preview.Count || x != preview[smoke].x + TerrainSurface.VertexOffset ||
                        z != preview[smoke].z + TerrainSurface.VertexOffset)
                        throw new InvalidDataException($"{fields[0]} preview differs at vertex {smoke} on turn {age}");
                    smoke++;
                });
                if (age == 2 && preview.Count != smoke)
                    throw new InvalidDataException($"{fields[0]} preview contains {preview.Count - smoke} extra vertices");
                if (smoke != (age >= 2 && age < IslandSimulation.RiseTicks ? Math.Max(1, 4 * rowCount) : 0))
                    throw new InvalidDataException($"{fields[0]} smoke count differs at effect age {age}");
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    writer.Write((ushort)map.GetHeight(GridRoutes.Wrap(x, map.Size), GridRoutes.Wrap(z, map.Size)));
            }
            string hash = Convert.ToHexString(SHA256.HashData(samples.ToArray()));
            if (!hash.Equals(fields[6], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{fields[0]} terrain differs from EE 4752: {hash}");
            passed++;
        }
        Console.WriteLine($"All {passed} native Land Bridge footprints matched on every effect turn.");
        CheckHillsideShot();
    }

    private static void CheckWrappedPreview()
    {
        var vertices = new List<(int x, int z)>();
        RisingBridge.FillFootprint(16, 14.25f, 15.25f, 1.25f, 0.25f, vertices);
        if (!vertices.SequenceEqual(new[] { (15, 14), (15, 15), (15, 0), (15, 1),
                (0, 14), (0, 15), (0, 0), (0, 1), (1, 15), (1, 0), (1, 1), (1, 2) }))
            throw new InvalidDataException("Diagonal preview missed the east or north map seam.");

        RisingBridge.FillFootprint(16, 1.25f, 0.25f, 14.25f, 15.25f, vertices);
        if (!vertices.SequenceEqual(new[] { (1, 15), (1, 0), (1, 1), (1, 2),
                (0, 15), (0, 0), (0, 1), (0, 2), (15, 14), (15, 15), (15, 0), (15, 1) }))
            throw new InvalidDataException("Reversing the diagonal did not replace the wrapped preview.");
    }

    private static void CheckHillsideShot()
    {
        // The first emission in a new turn starts where the previous turn's native shot stopped.
        var flight = new LandBridgeFlight(9, 12, 8, -1, 392);
        var expected = new[] { (4864, 488, 6400), (6204, 327, 6221), (7544, 167, 6059), (8884, 7, 5897) };
        for (int i = 0; i < expected.Length; i++)
        {
            int count = 0;
            flight.Emit(7 + i, (x, z, altitude) =>
            {
                var raw = ((int)((x + 0.5f) * 512), altitude, (int)((z + 0.5f) * 512));
                if (count++ == 0 && raw != expected[i])
                    throw new InvalidDataException($"Hillside shot differs on turn {7 + i}: {raw}");
            });
            if (count == 0 || (i < expected.Length - 1 && count != 20))
                throw new InvalidDataException("Incorrect native shot particle count");
        }
    }
}
