using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class BridgeShoreWash
    {
        internal const int Period = 255;
        private const int Radius = 3;
        private const int Lifetime = 8;
        private readonly WorldMap map;
        private readonly Action<int, byte> setTag;
        private readonly List<int> active = new List<int>();
        // Zero is inactive. An absolute arrival turn also prevents an old byte tag
        // from becoming a new wave when the shader clock wraps.
        private int[] arrivals;
        private int lastObservedTurn = -1;
        private int lastExpiryTurn = -1;

        internal BridgeShoreWash(WorldMap map, Action<int, byte> setTag)
        {
            this.map = map;
            this.setTag = setTag;
        }

        internal void Observe(int turn, IReadOnlyList<(int vertex, int altitude)> emissions)
        {
            if (emissions == null || turn <= lastObservedTurn) return;
            lastObservedTurn = turn;
            int shoreline = map.WaterHeight + 1;
            for (int i = 0; i < emissions.Count; i++)
            {
                var sample = emissions[i];
                int x = sample.vertex % map.Size, z = sample.vertex / map.Size;
                // Each puff carries the height immediately before this bridge vertex was
                // edited, including on a guest. Ignore dry ground and 0-to-1 coast smoothing.
                if (sample.altitude > shoreline || map.GetHeight(x, z) <= shoreline) continue;
                for (int dz = -Radius; dz <= Radius; dz++)
                for (int dx = -Radius; dx <= Radius; dx++)
                {
                    int squared = dx * dx + dz * dz;
                    if (squared > Radius * Radius || !OverWater(x, z, dx, dz, shoreline)) continue;
                    int index = GridRoutes.Wrap(z + dz, map.Size) * map.Size + GridRoutes.Wrap(x + dx, map.Size);
                    Schedule(index, turn, turn + Mathf.RoundToInt(3 * Mathf.Sqrt(squared)));
                }
            }
        }

        private bool OverWater(int x, int z, int dx, int dz, int shoreline)
        {
            // The source itself may just have emerged. Beyond it, a dry bank must
            // interrupt the disturbance before it can reach a separate pool.
            int length = Math.Max(Math.Abs(dx), Math.Abs(dz));
            for (int i = 1; i <= length; i++)
            {
                int sx = x + Mathf.RoundToInt((float)(dx * i) / length);
                int sz = z + Mathf.RoundToInt((float)(dz * i) / length);
                if (map.GetHeight(sx, sz) > shoreline) return false;
            }
            return true;
        }

        private void Schedule(int index, int now, int arrival)
        {
            arrivals ??= new int[map.Size * map.Size];
            int recorded = arrivals[index] - 1;
            if (recorded >= 0 && now < recorded + Lifetime && recorded <= arrival) return;
            if (recorded < 0) active.Add(index);
            arrivals[index] = arrival + 1;
            setTag(index, (byte)(1 + arrival % Period));
        }

        internal float TimeAt(int turn, float fraction)
        {
            if (active.Count == 0) return -1;
            if (lastExpiryTurn != turn)
            {
                lastExpiryTurn = turn;
                int remaining = 0;
                for (int i = 0; i < active.Count; i++)
                {
                    int index = active[i];
                    if (turn < arrivals[index] - 1 + Lifetime)
                        active[remaining++] = index;
                    else Retire(index);
                }
                if (remaining < active.Count) active.RemoveRange(remaining, active.Count - remaining);
            }
            return active.Count > 0 ? turn % Period + fraction : -1;
        }

        private void Retire(int index)
        {
            arrivals[index] = 0;
            setTag(index, 0);
        }

        internal void Clear()
        {
            foreach (int index in active) Retire(index);
            active.Clear();
            lastObservedTurn = lastExpiryTurn = -1;
        }
    }
}
