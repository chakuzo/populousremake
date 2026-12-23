using System;
using PopulousRemake;

internal static class WalkPreviewChecks
{
    private static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static uint Fold(uint hash, int value) => unchecked((hash ^ (uint)value) * 16777619u);

    private static void CheckSearchOrder()
    {
        const int n = 17;
        var field = new Program.Field(n);
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            int band = (x * 19 + z * 23 + x * z * 3) % 37;
            field.SetHeight(x, z, band < 4 ? 0 : band < 8 ? 1 : band < 12 ? 224 : 80);
        }
        field.Buildings.SetOccupied(0, 0, 0, 2, true);
        field.Buildings.SetOccupied(9, 8, 11, 8, true);
        uint hash = 2166136261;
        for (int i = 0; i < 128; i++)
        {
            int a = (i * 43 + 7) % (n * n), b = (i * 97 + 75) % (n * n);
            var route = GridRoutes.Find(field, a % n, a / n, b % n, b / n);
            hash = Fold(hash, route?.Count ?? 0);
            if (route != null) foreach (int cell in route) hash = Fold(hash, cell + 1);
        }
        // The previous sorted-tuple planner produced 66 paths and 743 ordered waypoints.
        Require(hash == 0x180763d1u, "A* changed reachability or equal-cost waypoint order.");
    }

    private static void CheckReusedSearch()
    {
        // Abandoned preview searches leave old goals on the heap. Reuse
        // the same cells on both sides of the visit-generation rollover.
        var field = new Program.Field(16);
        for (int z=0; z<16; z++)
        for (int x=0; x<16; x++) field.SetHeight(x,z,80);
        var search = new GridRoutes.Search(field.Size);
        for (int i=0; i<ushort.MaxValue+2; i++)
        {
            search.Begin(0,15);
            search.Advance(field,1);
            if (i != ushort.MaxValue) continue;
            Require(!search.Finished, "A preview exhausted after a single expansion.");
            search.Advance(field,1);
            Require(search.Found && search.RouteCost==10, "Stale cost blocked a wrapped move after long play.");
        }
        field.SetHeight(15,0,0);
        search.Begin(0,15);
        search.Advance(field,int.MaxValue);
        Require(search.Finished && !search.Found, "An old preview survived a flooded destination.");
    }

    internal static void Run()
    {
        CheckSearchOrder();
        CheckReusedSearch();
        var field = new Program.Field(32);
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++) field.SetHeight(x, z, 80);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (dx != 0 || dz != 0) field.SetHeight(15 + dx, 15 + dz, 0);
        var sim = new IslandSimulation(field, 2, 2, 3, 2);
        var preview = new WalkPreview(field);
        var unit = sim.Brave;
        void Hover(int x, int z, double now) => preview.Update(sim, unit, x, z, (uint)field.Edits, now);
        void Finish(int x, int z, double now)
        {
            for (int i = 0; i < 32; i++)
            {
                Hover(x, z, now);
                if (preview.State != RoutePreviewState.None) return;
            }
            throw new InvalidOperationException("Hover search never yielded a result.");
        }

        Hover(15, 15, 0);
        Require(preview.State == RoutePreviewState.None && !unit.HasDestination, "Expensive hover blocked or issued an order.");
        Finish(15, 15, 0);
        Require(preview.State == RoutePreviewState.Waiting && preview.SearchesStarted == 1 && preview.StepCount == 0,
            "Unreachable goal lost its cached waiting state.");
        Hover(-1, 2, .01);
        Require(preview.State == RoutePreviewState.None && preview.SearchesStarted == 1, "Stale steps shown while throttled.");
        Finish(-1, 2, .1);
        Require(preview.State == RoutePreviewState.Reachable && preview.Destination == 95 &&
            preview.StepCount == 4 && preview.Step(3) == 95 && !unit.HasDestination, "Wrapped preview failed.");
        Finish(31, 2, .2);
        Require(preview.SearchesStarted == 2, "Equivalent wrapped hover triggered another search.");
        Hover(14, 15, .2);
        Require(preview.State == RoutePreviewState.Water && preview.StepCount == 0, "Water showed a feasible route.");
        Hover(3, 2, .2);
        Require(preview.State == RoutePreviewState.AlreadyThere, "Occupied cell showed a move.");

        Require(sim.OrderMove(unit, 15, 15) && unit.IsWaitingForRoute, "Could not stage held commitment.");
        field.SetHeight(14, 15, 80);
        Hover(15, 15, .3);
        Require(preview.State == RoutePreviewState.Waiting && preview.SearchesStarted == 2,
            "Repeated move to the same goal bypassed the unit's retry delay.");
        Require(sim.OrderStop(unit), "Could not stop held commitment.");
        Finish(15, 15, .4);
        Require(preview.State == RoutePreviewState.Reachable, "Opening the terrain retained a stale failure.");
        field.Buildings.SetOccupied(15, 15, 13, 15, true);
        Finish(15, 15, .5);
        Require(preview.Destination == 15 * 32 + 13 && preview.State == RoutePreviewState.Reachable,
            "Building footprint revision did not redirect the endpoint.");
        Require(sim.OrderMove(unit, 15, 15) && unit.PreviewStepCount == preview.StepCount,
            "Confirmed move did not match preview length.");
        for (int i = 0; i < preview.StepCount; i++)
            Require(unit.PreviewStep(i) == preview.Step(i), "Confirmed move did not match prospective waypoint.");
        Require(sim.TickNumber == 0, "Preview advanced the simulation.");
    }
}
