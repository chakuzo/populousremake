using System;
using PopulousRemake;

internal static class WorshipChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void Through(IslandSimulation sim, int turn)
    {
        while (sim.TickNumber < turn) sim.Tick();
    }

    private static IslandSimulation Campaign()
    {
        var field = new Program.Field(16);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++) field.SetHeight(x, z, 80);
        var sim = new IslandSimulation(field, 5, 6, new[] { (4f, 6f), (6f, 6f) });
        sim.StartWorship(5, 8);
        return sim;
    }

    internal static void Run()
    {
        foreach (int count in new[] { 1, 2 })
        {
            var sim = Campaign();
            Require(!sim.CanCastLandBridge(5, 9), "Campaign began with a charge");
            for (int i = 0; i < count; i++) Require(sim.OrderWorship(sim.Braves[i]), "Head order rejected");
            while (sim.Head.Progress == 0 && sim.TickNumber < 200) sim.Tick();
            Require(sim.Head.Progress == 1, "Follower did not reach a prayer slot");
            int first = sim.TickNumber;
            Require(sim.OrderWorship(sim.Brave), "Repeated worship command rejected");
            Through(sim, first + 107);
            Require(sim.Head.Worshippers == count && sim.Head.Progress == 27, "Incorrect worship rate or count");
            if (count == 2)
                Require(sim.Braves[0].X != sim.Braves[1].X, "Two worshippers occupied one slot");
            Through(sim, first + 108);
            Require(sim.Head.Progress == 0 && sim.Head.RewardPending, "Threshold did not schedule discovery");
            Through(sim, first + 189);
            Require(sim.LandBridgeCharges == 0, "Discovery was usable too soon");
            sim.Tick();
            Require(sim.LandBridgeCharges == 1 && sim.CanCastLandBridge(5, 9), "First earned charge unavailable");
            Through(sim, first + 190 + 5 * 112);
            Require(sim.LandBridgeCharges == 4, "Continuous prayer did not respect the four-charge limit");
            Require(sim.CastLandBridge(5, 9) && sim.LandBridgeCharges == 4, "Could not reserve a worship reward");
            Through(sim, sim.TickNumber + sim.WindupTicks);
            Require(sim.LandBridgeCharges == 3, "Worship reward did not debit on spell release");
        }

        var interrupted = Campaign();
        Require(interrupted.OrderWorship(interrupted.Shaman), "Shaman cannot worship");
        while (interrupted.Head.Progress < 12 && interrupted.TickNumber < 180) interrupted.Tick();
        Require(interrupted.Head.Progress == 12 && interrupted.Head.IsPraying(interrupted.Shaman), "Shaman did not worship");
        int leave = interrupted.TickNumber;
        Require(interrupted.OrderMove(interrupted.Shaman, 3, 3), "Move out of worship failed");
        Through(interrupted, leave + 4);
        Require(interrupted.Head.Progress == 11 && interrupted.Head.Worshippers == 0, "Prayer did not decay");
        Through(interrupted, leave + 48);
        Require(interrupted.Head.Progress == 0 && !interrupted.Head.RewardPending, "Interrupted prayer granted a reward");
        Require(interrupted.OrderWorship(interrupted.Brave), "Second worship order failed");
        interrupted.SetCoopRoster(true);
        Require(interrupted.Head == null && interrupted.LandBridgeCharges == 1 && !interrupted.Brave.HasDestination,
            "Solo prayer leaked into co-op crossing practice");

        var prayer = Campaign();
        foreach (var brave in prayer.Braves) Require(prayer.OrderWorship(brave), "Could not assign worshipper");
        Through(prayer, 100);
        Require(prayer.Head.Worshippers == 2 && prayer.OrderStop(prayer.Brave), "Praying Brave could not stop");
        var stopped = (prayer.Brave.X, prayer.Brave.Z);
        Through(prayer, 250);
        Require(stopped == (prayer.Brave.X, prayer.Brave.Z) && prayer.IsIdleBrave(prayer.Brave) &&
            prayer.Head.Worshippers == 1 && prayer.Head.IsPraying(prayer.Braves[1]) && prayer.LandBridgeCharges > 0,
            "Stopping one prayer disturbed its neighbour or prevented an earned charge");
    }
}
