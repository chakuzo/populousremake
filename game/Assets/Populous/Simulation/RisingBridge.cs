using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class RisingBridge
    {
        private const int Width = 4;
        private const int MinimumAltitude = 90;
        private const int MaxAltitudeChange = 256;
        private const int UnitsPerCell = 512;
        private readonly List<(int x, int z)> vertices = new List<(int, int)>();
        private readonly HashSet<(int x, int z)> coast = new HashSet<(int, int)>();
        private readonly int rows;
        private readonly (int x, int z) startAnchor, endAnchor;
        private readonly float startX, startZ, endX, endZ;
        private int startAltitude, endAltitude, startOffset, endOffset;

        public RisingBridge(IPlayfield world, float startX, float startZ, float dx, float dz)
        {
            this.startX = startX;
            this.startZ = startZ;
            endX = startX + dx;
            endZ = startZ + dz;
            rows = CollectVertices(world.Size, startX, startZ, endX, endZ, vertices, out startAnchor, out endAnchor);
        }

        internal static void FillFootprint(int size, float startX, float startZ, float targetX, float targetZ,
            List<(int x, int z)> vertices)
        {
            float endX = startX + GridRoutes.Delta(startX, targetX, size);
            float endZ = startZ + GridRoutes.Delta(startZ, targetZ, size);
            CollectVertices(size, startX, startZ, endX, endZ, vertices, out _, out _);
        }

        private static int CollectVertices(int size, float startX, float startZ, float endX, float endZ,
            List<(int x, int z)> vertices, out (int x, int z) startAnchor, out (int x, int z) endAnchor)
        {
            vertices.Clear();
            int sx = (int)Math.Floor(startX + 0.5f), sz = (int)Math.Floor(startZ + 0.5f);
            int ex = (int)Math.Floor(endX + 0.5f), ez = (int)Math.Floor(endZ + 0.5f);
            bool alongX = Math.Abs(ex - sx) > Math.Abs(ez - sz);
            int major = alongX ? ex - sx : ez - sz;
            int minor = alongX ? ez - sz : ex - sx;
            int direction = Math.Sign(major);
            int rows = Math.Abs(major);
            // The two external anchor vertices bracket the strip even when casting backwards.
            int stepX = alongX ? 1 : 0, stepZ = alongX ? 0 : 1;
            startAnchor = Wrap(sx + (major < 0 ? stepX : 0), sz + (major < 0 ? stepZ : 0), size);
            endAnchor = Wrap(ex + (major > 0 ? stepX : 0), ez + (major > 0 ? stepZ : 0), size);
            if (rows == 0)
            {
                vertices.Add(startAnchor);
                return 0;
            }

            int minorStep = minor * UnitsPerCell / rows;
            int origin = alongX ? sx : sz;
            int secondary = alongX ? sz : sx;
            for (int row = 0; row < rows; row++)
            {
                int centreMajor = origin + (major > 0 ? 1 : 0) + row * direction;
                int centreMinor = secondary + ((row * minorStep + UnitsPerCell / 2) >> 9);
                for (int lane = 0; lane < Width; lane++)
                {
                    int across = centreMinor + lane - (Width - 1) / 2;
                    vertices.Add(alongX ? Wrap(centreMajor, across, size) : Wrap(across, centreMajor, size));
                }
            }
            return rows;
        }

        private static (int x, int z) Wrap(int x, int z, int size) =>
            (GridRoutes.Wrap(x, size), GridRoutes.Wrap(z, size));

        private static int UpdateOffset(int previous, int difference) =>
            previous > 0 ? Math.Max(0, Math.Min(previous, difference)) : Math.Min(0, Math.Max(previous, difference));

        public bool Advance(IPlayfield world, int elapsed, Action<float, float> smoke = null, HashSet<int> disturbed = null)
        {
            if (elapsed == 1)
            {
                startAltitude = TerrainSurface.SpellAltitude(world, startX, startZ);
                endAltitude = TerrainSurface.SpellAltitude(world, endX, endZ);
                if (rows != 0)
                {
                    startOffset = world.GetHeight(startAnchor.x, startAnchor.z) - startAltitude;
                    endOffset = world.GetHeight(endAnchor.x, endAnchor.z) - endAltitude;
                }
            }
            if (elapsed < 2 || elapsed >= IslandSimulation.RiseTicks)
                return false;

            int start = world.GetHeight(startAnchor.x, startAnchor.z);
            int end = world.GetHeight(endAnchor.x, endAnchor.z);
            if (rows > 1)
            {
                startOffset = UpdateOffset(startOffset, start - startAltitude);
                endOffset = UpdateOffset(endOffset, end - endAltitude);
            }
            int heightStep = rows > 1 ? (end - endOffset - start + startOffset) / (rows - 1) : 0;
            int turnsLeft = IslandSimulation.RiseTicks - elapsed;
            bool changed = false;
            for (int i = 0; i < vertices.Count; i++)
            {
                var point = vertices[i];
                smoke?.Invoke(point.x + TerrainSurface.VertexOffset, point.z + TerrainSurface.VertexOffset);
                disturbed?.Add(point.z*world.Size+point.x);
                int current = world.GetHeight(point.x, point.z);
                int target = Math.Max(world.WaterHeight + MinimumAltitude, start - startOffset + i / Width * heightStep);
                int remaining = Math.Max(-MaxAltitudeChange, Math.Min(MaxAltitudeChange, target - current));
                if (remaining == 0) continue;
                int step = remaining / turnsLeft;
                if (step == 0) step = Math.Sign(remaining);
                world.SetHeight(point.x, point.z, Math.Max(0, Math.Min(1024, current + step)));
                if (current == world.WaterHeight)
                    for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                        coast.Add(Wrap(point.x + dx, point.z + dz, world.Size));
                changed = true;
            }
            foreach (var point in coast)
                TerrainSurface.RefreshCoast(world, point.x, point.z);
            coast.Clear();
            return changed;
        }
    }
}
