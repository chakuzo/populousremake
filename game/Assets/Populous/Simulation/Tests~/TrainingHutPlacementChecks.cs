using System;
using System.IO;
using PopulousRemake;

internal static class TrainingHutPlacementChecks
{
    internal static void Run(Func<IPlayfield> load, string levelPath)
    {
        CheckReasons();
        byte[] level = File.ReadAllBytes(levelPath);
        CheckMap(load(), level, 0, 11, 0xf8c9b15c, 9, 0xf48ec35c);
        CheckMap(load(), level, 1, 142, 0x908d5f2f, 137, 0xd9dd4188);
        CheckMap(load(), level, 2, 95, 0xc40d11e4, 88, 0x6a293453);
    }

    private static void CheckReasons()
    {
        var field = new Program.Field(32);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++)
            field.SetHeight(x, z, 96);
        var sites = new TrainingHutPlacement(field);
        sites.AddLevelObject(2, 1, 0, 26, 12);
        var sim = new IslandSimulation(field, 26, 10, 25, 10);
        sim.StartTrainingHuts(Array.Empty<(int, int, int)>(), sites);
        var locked = sim.AssessTrainingHut(31, 12, 0);
        Require(locked.Reasons == HutPlacementReason.Unavailable && locked.BlockedCells == TrainingHutPlacement.AllCells &&
                sim.PlaceTrainingHut(31, 12, 0) == null, "The campaign gate allowed a plan.");
        Check(31, 12, HutPlacementReason.Unavailable, TrainingHutPlacement.AllCells, -1);
        Check(10, 12, HutPlacementReason.OutsideTerritory, TrainingHutPlacement.AllCells);
        Check(26, 12, HutPlacementReason.Occupied, TrainingHutPlacement.AllCells);
        Check(-1, 12, HutPlacementReason.None, 0);
        // A reservation beside the seam clips the entire left column of the footprint.
        sites.AddPlan(28, 12);
        Check(31, 12, HutPlacementReason.Occupied, 0b001001001);
        sites.RemovePlan(28, 12);
        Check(31, 12, HutPlacementReason.None, 0);
        // Only the upper-right footprint cell borders the submerged quad across the seam.
        for (int z = 14; z <= 15; z++)
        for (int x = 1; x <= 2; x++)
            field.SetHeight(x, z, 0);
        Check(31, 12, HutPlacementReason.Water, 0b100000000);
        field.SetHeight(30, 11, 257);
        Check(-1, 12, HutPlacementReason.Steep | HutPlacementReason.Water, 0b100000001);
        sites.AddLevelObject(5, 9, 8, 1, 14);
        Check(31, 12, HutPlacementReason.Steep | HutPlacementReason.Water | HutPlacementReason.Scenery, 0b100000001);
        // Restoring live terrain leaves only the independent scenery blocker at the rim.
        field.SetHeight(30, 11, 96);
        for (int z = 14; z <= 15; z++)
        for (int x = 1; x <= 2; x++)
            field.SetHeight(x, z, 96);
        Check(-1, 12, HutPlacementReason.Scenery, 0b100000000);

        void Check(int x, int z, HutPlacementReason reason, int mask, int orientation = 0)
        {
            var result = sites.Assess(x, z, orientation);
            Require(result.Reasons == reason && result.BlockedCells == mask &&
                    sites.CanPlace(x, z, orientation) == (mask == 0),
                $"Hut site ({x},{z}) expected {reason}/{mask:x}, got {result.Reasons}/{result.BlockedCells:x}.");
        }
    }

    private static void CheckMap(IPlayfield field, byte[] level, int scenario, int openingCount,
        uint openingHash, int markerCount, uint markerHash)
    {
        if (scenario > 0)
        {
            // Private EE controls moved one blue home to an independent plateau with a 424-unit cliff.
            for (int z = 67; z < 91; z++)
            for (int x = 61; x < 94; x++)
                field.SetHeight(x, z, x < 85 ? 96 : 520);
        }
        if (scenario == 2)
        {
            field.SetHeight(70, 75, 256);
            field.SetHeight(76, 82, 257);
            for (int z = 80; z < 84; z++)
            for (int x = 63; x < 69; x++)
                field.SetHeight(x, z, 0);
        }

        var sites = new TrainingHutPlacement(field);
        bool movedHome = false, movedTree = false, movedHead = false;
        const int thingOffset = 128 * 128 * 5 + 4 * 16 + 3;
        for (int i = 0; i < 2000; i++)
        {
            int offset = thingOffset + i * 55;
            int model = level[offset], type = level[offset + 1], owner = level[offset + 2];
            int x = (level[offset + 3] | level[offset + 4] << 8) >> 9;
            int z = (level[offset + 5] | level[offset + 6] << 8) >> 9;
            if (scenario > 0 && type == 2 && model == 1 && owner == 0 && !movedHome)
            {
                x = 73; z = 79; movedHome = true;
            }
            if (scenario == 2 && type == 5 && model == 1 && !movedTree)
            {
                x = 68; z = 78; movedTree = true;
            }
            if (scenario == 2 && type == 5 && model == 9 && !movedHead)
            {
                x = 77; z = 75; movedHead = true;
            }
            sites.AddLevelObject(type, model, owner, x, z);
        }

        CheckGrid(sites, field.Size, openingCount, openingHash);
        sites.AddPlan(2, 107);
        sites.AddPlan(2, 107);
        CheckGrid(sites, field.Size, markerCount, markerHash);
        sites.RemovePlan(2, 107);
        CheckGrid(sites, field.Size, openingCount, openingHash);

        if (scenario == 1)
        {
            // Only the lower-left construction cell shares this vertex.
            field.SetHeight(66, 72, 256);
            Require(sites.CanPlace(67, 73, 0), "A difference of 160 should allow the plan.");
            field.SetHeight(66, 72, 257);
            Require(sites.BlockedCells(67, 73, 0) == 1, "A difference of 161 should block one cell.");
            field.SetHeight(66, 72, 96);
            Require(!sites.CanPlace(82, 75, 2), "Ground outside the blue settlement allowed construction.");
            sites.AddPlan(79, 79);
            Require(!sites.CanPlace(82, 75, 2), "An unfinished marker expanded building influence.");
            sites.FinishPlan(79, 79);
            Require(sites.CanPlace(82, 75, 2), "The completed hut did not expand building influence.");
            sites.ResetPlans();
            CheckGrid(sites, field.Size, openingCount, openingHash);
        }
        Console.WriteLine($"  Model 7 placement map {scenario}: {openingCount} native sites, {markerCount} with marker.");
    }

    private static void CheckGrid(TrainingHutPlacement sites, int size, int expectedCount, uint expectedHash)
    {
        uint hash = 2166136261;
        int count = 0;
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            uint orientations = 0;
            for (int rotation = 0; rotation < 4; rotation++)
                if (sites.CanPlace(x, z, rotation)) orientations |= 1u << rotation;
            if (orientations != 0) count++;
            hash = unchecked((hash ^ orientations) * 16777619);
        }
        Require(hash == expectedHash && count == expectedCount,
            $"EE site grid differs: got {count}/{hash:x8}, expected {expectedCount}/{expectedHash:x8}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
