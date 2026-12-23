using System;

namespace PopulousRemake
{
    internal enum RoutePreviewState { None, Reachable, Waiting, Water, AlreadyThere }

    internal sealed class WalkPreview
    {
        private const int NodesPerFrame = 96;
        private const double SearchInterval = .075;
        private readonly IPlayfield world;
        private readonly int[] steps = new int[SimUnit.MaxPreviewSteps];
        private GridRoutes.Search search;
        private SimUnit cachedUnit, retainedRoute;
        private int cachedStart, cachedEnd, cachedStepCount;
        private bool cachedLeavingPlot;
        private uint cachedHeights, cachedBuildings;
        private double nextSearchTime;

        internal RoutePreviewState State { get; private set; }
        internal bool SearchPending { get; private set; }
        internal int Destination { get; private set; }
        internal int StepCount { get; private set; }
        internal int SearchesStarted { get; private set; }
        internal WalkPreview(IPlayfield world) => this.world = world;

        internal int Step(int index)
        {
            if ((uint)index >= StepCount) throw new ArgumentOutOfRangeException(nameof(index));
            return retainedRoute != null ? retainedRoute.PreviewStep(index) : steps[index];
        }

        internal void Update(IslandSimulation sim, SimUnit unit, int x, int z, uint heightRevision, double now,
            bool fromSnapshot = false)
        {
            retainedRoute = null;
            StepCount = 0;
            State = RoutePreviewState.None;
            SearchPending = false;
            if (!sim.CanPreviewWalk(unit)) return;

            bool dry = sim.TryMoveCell(ref x, ref z);
            Destination = z * world.Size + x;
            if (!dry)
            {
                State = RoutePreviewState.Water;
                return;
            }

            bool leavingPlot = unit.ResolveRoute(world, x, z, out int start, out int end);
            Destination = end;
            // Reissuing the active destination retains its next waypoint, including a
            // failed order's actual retry delay. The same rule applies to replica paths.
            if (unit.KeepsDestination(x, z))
            {
                Destination = unit.ActiveRouteEnd(end);
                retainedRoute = unit;
                StepCount = unit.PreviewStepCount;
                if (StepCount > 0) State = RoutePreviewState.Reachable;
                else if (unit.IsWaitingForRoute) State = RoutePreviewState.Waiting;
                return;
            }
            if (unit.AlreadyAtGoal(x, z) || (unit.X == x && unit.Z == z))
            {
                Destination = GridRoutes.Nearest(unit.Z, world.Size) * world.Size + GridRoutes.Nearest(unit.X, world.Size);
                State = RoutePreviewState.AlreadyThere;
                return;
            }
            // An idle LAN snapshot omits the last completed raw building order.
            // At its redirected door, only the host knows if reissuing it is a no-op.
            if (fromSnapshot && !unit.HasDestination && end != z * world.Size + x &&
                unit.X == end % world.Size && unit.Z == end / world.Size) return;

            SearchPending = true;
            uint buildings = world.Buildings.Revision;
            if (unit != cachedUnit || start != cachedStart || end != cachedEnd || leavingPlot != cachedLeavingPlot ||
                heightRevision != cachedHeights || buildings != cachedBuildings)
            {
                // Hide the old result immediately. A sweeping pointer can start at most
                // one search per interval, however many cells it crosses in between.
                if (now < nextSearchTime) return;
                search ??= new GridRoutes.Search(world.Size);
                search.Begin(start, end);
                SearchesStarted++;
                nextSearchTime = now + SearchInterval;
                cachedUnit = unit;
                cachedStart = start;
                cachedEnd = end;
                cachedLeavingPlot = leavingPlot;
                cachedHeights = heightRevision;
                cachedBuildings = buildings;
            }
            if (!search.Finished)
            {
                search.Advance(world, NodesPerFrame);
                if (!search.Finished) return;
                cachedStepCount = search.CopyPrefix(leavingPlot, steps);
            }
            State = search.Found ? RoutePreviewState.Reachable : RoutePreviewState.Waiting;
            StepCount = cachedStepCount;
            SearchPending = false;
        }
    }
}
