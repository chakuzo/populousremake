using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class NavigationChecks
{
    internal static void Run(IPlayfield field, string file, int expectedCases, double meanLimit, double worstLimit)
    {
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", file);
        var orders = File.ReadLines(fixture).Skip(1).Select(line => line.Split(','))
            .GroupBy(row => (Role: row[0], Case: row[1]));
        var cases = new List<double>();
        foreach (var order in orders)
        {
            string[] first = order.First();
            int sx = int.Parse(first[2]), sz = int.Parse(first[3]);
            int tx = int.Parse(first[4]), tz = int.Parse(first[5]);
            bool reachable = first[6] == "1";
            bool shaman = order.Key.Role == "shaman";
            var simulation = new IslandSimulation(field, sx, sz, sx, sz);
            var unit = shaman ? simulation.Shaman : simulation.Brave;
            double initialAngle = int.Parse(first[7]) * (2 * Math.PI / 2048);
            unit.FacingX = (float)Math.Sin(initialAngle);
            unit.FacingZ = (float)Math.Cos(initialAngle);
            if (!simulation.OrderMove(shaman ? UnitRole.Shaman : UnitRole.Brave, tx, tz) ||
                unit.IsWaitingForRoute == reachable)
                throw new InvalidOperationException($"World 1 order acceptance or reachability differs for {order.Key}.");
            double squaredError = 0;
            foreach (var row in order)
            {
                int turn = int.Parse(row[8]);
                while (simulation.TickNumber < turn)
                    simulation.Tick();
                float dx = GridRoutes.Delta(unit.X, int.Parse(row[9]) / 512f - 0.5f, field.Size);
                float dz = GridRoutes.Delta(unit.Z, int.Parse(row[10]) / 512f - 0.5f, field.Size);
                squaredError += dx * dx + dz * dz;
            }
            double rms = Math.Sqrt(squaredError / order.Count());
            cases.Add(rms);
            Console.WriteLine($"  {order.Key.Role} / {order.Key.Case}: {rms:F3} cells RMS");
        }
        Console.WriteLine($"EE 4752 navigation: {cases.Count} cases, {cases.Average():F3} cells mean case RMS.");
        if (cases.Count != expectedCases || cases.Average() > meanLimit || cases.Max() > worstLimit)
            throw new InvalidOperationException("World 1 movement departed from the measured EE 4752 trajectories.");
    }

    internal static void CheckWaitingOrders(Func<IPlayfield> load)
    {
        // Every row was an independent original-game run. Some orders are issued
        // while a bridge is already rising to exercise the native navigation update phase.
        var runs = new[] { (161, 179, 192, 256, 341), (174, 182, 192, 195, 280),
                           (193, 257, 272, 384, 474), (161, 310, 320, 384, 475),
                           (174, 161, 176, 175, 264), (181, 171, 184, 182, 265),
                           (174, 240, 256, 384, 471), (161, 162, 176, 182, 273),
                           (161, 169, 184, 256, 350), (161, 175, 192, 256, 346) };
        foreach (var (order, cast, nativeOpen, nativeMove, nativeArrival) in runs)
        {
            var field = load();
            var sim = new IslandSimulation(field, 4, 115, 7, 107);
            int opened = 0, started = 0, arrived = 0;
            while (sim.TickNumber < nativeArrival + 20 && arrived == 0)
            {
                if (sim.TickNumber == order && !sim.OrderMove(UnitRole.Brave, 4, 120))
                    throw new InvalidOperationException("Dry far-shore order rejected.");
                if (sim.TickNumber == cast && !sim.CastLandBridge(4, 120))
                    throw new InvalidOperationException("Near-shore reference spell rejected.");
                sim.Tick();
                if (sim.TickNumber > cast && opened == 0 && GridRoutes.Find(field, 4, 115, 4, 120) != null)
                    opened = sim.TickNumber;
                if (sim.Brave.IsMoving && started == 0)
                    started = sim.TickNumber;
                if (started != 0 && !sim.Brave.HasDestination)
                    arrived = sim.TickNumber;
            }
            Console.WriteLine($"  Order {order}, cast {cast}: dry route {opened}/EE zone {nativeOpen}, " +
                              $"walking {started}/{nativeMove}, arrived {arrived}/{nativeArrival} (remake/EE).");
            if (Math.Abs(opened - nativeOpen) > 7 || started != nativeMove ||
                Math.Abs(arrived - nativeArrival) > 12)
                throw new InvalidOperationException("Pending move differs from the native World 1 bridge trace.");
        }
    }
}
