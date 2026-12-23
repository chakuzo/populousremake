using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    [Flags]
    internal enum HutPlacementReason
    {
        None = 0, Unavailable = 1, OutsideTerritory = 2, Occupied = 4,
        Scenery = 8, Steep = 16, Water = 32, Scorched = 64
    }

    internal readonly struct HutPlacementAssessment
    {
        public readonly int BlockedCells;
        public readonly HutPlacementReason Reasons;

        public HutPlacementAssessment(int blockedCells, HutPlacementReason reasons)
        {
            BlockedCells = blockedCells;
            Reasons = reasons;
        }
    }

    // World 1 blue player, Warrior Training Hut (model 7), EE 4752.
    internal sealed class TrainingHutPlacement
    {
        public const int AllCells = 0x1ff;
        private readonly IPlayfield world;
        private readonly int size;
        private readonly bool[] scenery, excluded, territory;
        private readonly int[] reserved, expanded, levelBuildings;
        private readonly HashSet<int> plans = new HashSet<int>();
        private readonly HashSet<int> completed = new HashSet<int>();

        public TrainingHutPlacement(IPlayfield world)
        {
            this.world = world;
            size = world.Size;
            int count = size * size;
            scenery = new bool[count];
            excluded = new bool[count];
            territory = new bool[count];
            levelBuildings = new int[count];
            reserved = new int[count];
            expanded = new int[count];
        }

        private int Index(int x, int z) => GridRoutes.Wrap(z, size) * size + GridRoutes.Wrap(x, size);

        public void AddLevelObject(int type, int model, int owner, int x, int z)
        {
            if (type == 2)
            {
                // A 3 × 3 building also prevents marking the immediately adjoining cells.
                ChangeLevelBuilding(x, z, 1);
                // Any construction cell may lie within four cells of an owned building cell.
                if (owner == 0) Stamp(territory, size, x, z, 6);
            }
            else if (type == 1 && model == 7 && owner == 0)
            {
                // The reincarnation site occupies 77 cells: a 9 × 9 square minus its corners.
                Stamp(excluded, size, x, z, 4, true);
                Stamp(territory, size, x, z, 9, true);
            }
            else if (type == 5 && IsSceneryObstacle(model))
                scenery[Index(x, z)] = true;
        }

        private static bool IsSceneryObstacle(int model)
        {
            // The shape-obstacle bit is clear on World 1's harvestable trees.
            switch (model)
            {
                case 9: case 12: case 14: case 15: case 16:
                case 18: case 19: case 20: case 24:
                    return true;
                default:
                    return false;
            }
        }

        internal static void Stamp(bool[] cells, int size, int x, int z, int radius, bool omitCorners = false)
        {
            for (int dz = -radius; dz <= radius; dz++)
            for (int dx = -radius; dx <= radius; dx++)
                if (!omitCorners || Math.Abs(dx) + Math.Abs(dz) != 2 * radius)
                    cells[GridRoutes.Wrap(z+dz,size)*size+GridRoutes.Wrap(x+dx,size)] = true;
        }

        private void ChangeArea(int[] cells, int x, int z, int radius, int amount)
        {
            for (int dz = -radius; dz <= radius; dz++)
            for (int dx = -radius; dx <= radius; dx++)
                cells[Index(x + dx, z + dz)] += amount;
        }

        internal void ChangeLevelBuilding(int x, int z, int delta) => ChangeArea(levelBuildings, x, z, 2, delta);

        public void AddPlan(int x, int z)
        {
            int index = Index(x, z);
            if (!completed.Contains(index) && plans.Add(index)) ChangeArea(reserved, x, z, 2, 1);
        }

        public void RemovePlan(int x, int z)
        {
            if (plans.Remove(Index(x, z))) ChangeArea(reserved, x, z, 2, -1);
        }

        public void FinishPlan(int x, int z)
        {
            int index = Index(x, z);
            if (!completed.Add(index)) return;
            if (!plans.Remove(index)) ChangeArea(reserved, x, z, 2, 1);
            ChangeArea(expanded, x, z, 6, 1);
        }

        public void ResetPlans()
        {
            Array.Clear(reserved, 0, reserved.Length);
            Array.Clear(expanded, 0, expanded.Length);
            plans.Clear();
            completed.Clear();
        }

        public bool CanPlace(int x, int z, int orientation) => BlockedCells(x, z, orientation) == 0;

        // Bits run left to right, then near to far across the nine construction cells.
        public int BlockedCells(int x, int z, int orientation) => Assess(x, z, orientation).BlockedCells;

        internal HutPlacementAssessment Assess(int x, int z, int orientation)
        {
            if ((uint)orientation > 3) return new HutPlacementAssessment(AllCells, HutPlacementReason.Unavailable);
            x = GridRoutes.Wrap(x, size);
            z = GridRoutes.Wrap(z, size);
            int center = Index(x, z);
            if (!territory[center] && expanded[center] == 0)
                return new HutPlacementAssessment(AllCells, HutPlacementReason.OutsideTerritory);
            int mask = 0;
            var reasons = HutPlacementReason.None;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = x + dx, cz = z + dz, index = Index(cx, cz);
                var cellReasons = GroundReasons(cx, cz);
                if (excluded[index] || levelBuildings[index] > 0 || reserved[index] > 0) cellReasons |= HutPlacementReason.Occupied;
                if (cellReasons == HutPlacementReason.None) continue;
                mask |= FootprintBit(dx, dz);
                reasons |= cellReasons;
            }
            // All four orientation records have the same 5 × 5 scenery-clearance mask.
            // A blocked outer margin is shown on the adjoining edge of the 3 × 3 plan.
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                if (scenery[Index(x + dx, z + dz)])
                {
                    mask |= FootprintBit(Math.Sign(dx), Math.Sign(dz));
                    reasons |= HutPlacementReason.Scenery;
                }
            return new HutPlacementAssessment(mask, reasons);
        }

        private static int FootprintBit(int dx, int dz) => 1 << ((dz + 1) * 3 + dx + 1);

        private HutPlacementReason GroundReasons(int x, int z)
        {
            int a = Height(x, z), b = Height(x + 1, z), c = Height(x, z + 1), d = Height(x + 1, z + 1);
            int highest = Math.Max(Math.Max(a, b), Math.Max(c, d));
            int lowest = Math.Min(Math.Min(a, b), Math.Min(c, d));
            var reasons = highest - lowest > 160 ? HutPlacementReason.Steep : HutPlacementReason.None;
            if (NextToOpenWater(world,x,z)) reasons|=HutPlacementReason.Water;
            return reasons;
        }

        // The original construction cell includes the shore on its eight neighbours.
        // A slipway needs a dry rear and open water within reach of the bow.
        // Both the Tab search and the computer's harbour search start here.
        internal static bool NearBeach(IPlayfield world,int x,int z) =>
            !NextToOpenWater(world,x,z) && NextToOpenWater(world,x,z,3);

        internal static bool NextToOpenWater(IPlayfield world,int x,int z,int radius=1)
        {
            int size=world.Size;
            for (int dz = -radius; dz <= radius; dz++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int cx=GridRoutes.Wrap(x+dx,size),cz=GridRoutes.Wrap(z+dz,size);
                int nx=GridRoutes.Wrap(cx+1,size),nz=GridRoutes.Wrap(cz+1,size);
                if (world.GetHeight(cx,cz)<=world.WaterHeight && world.GetHeight(nx,cz)<=world.WaterHeight &&
                    world.GetHeight(cx,nz)<=world.WaterHeight && world.GetHeight(nx,nz)<=world.WaterHeight) return true;
            }
            return false;
        }

        private int Height(int x, int z) => world.GetHeight(GridRoutes.Wrap(x, size), GridRoutes.Wrap(z, size));
    }
}
