using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static class MiddleIslandChecks
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Through(IslandSimulation sim, int turn)
    {
        while (sim.TickNumber < turn) sim.Tick();
    }

    static void Until(IslandSimulation sim, Func<bool> ready, int limit, string milestone)
    {
        for (int ticks = 0; ticks < limit && !ready(); ticks++) sim.Tick();
        Require(ready(), $"World 1 did not reach {milestone} by turn {sim.TickNumber}");
    }

    static IslandSimulation Campaign(IPlayfield field)
    {
        var sim = new IslandSimulation(field, 127, 125, new[] { (8f, 123f), (7f, 123f) });
        sim.StartWorship(1, 111);
        sim.StartCentralWorship(9, 123, 1, 125);
        Through(sim, 160);
        return sim;
    }

    internal static void Run(Func<IPlayfield> loadField)
    {
        var field = loadField();
        var sim = Campaign(field);
        Require(!sim.OrderWorship(sim.Brave, WorshipSite.Vault), "Brave received Shaman-only Vault command");
        Require(sim.OrderWorship(sim.Shaman, WorshipSite.Vault) && sim.OrderWorship(sim.Brave, WorshipSite.Lightning),
            "Shaman/Vault or Brave/Lightning order rejected");
        var activations = new List<int>();
        var rewards = new List<int>();
        var revealSounds = new List<int>();
        var riseSounds = new List<int>();
        var doorOpening = new List<int>();
        var doorClosing = new List<int>();
        sim.DiscoverySoundDue += cue => (cue == DiscoveryCue.Reveal ? revealSounds : riseSounds).Add(sim.TickNumber);
        int unlock = -1, finished = -1;
        while (sim.TickNumber < 800)
        {
            int? remaining = sim.LightningHead.RemainingActivations;
            int charges = sim.LightningCharges;
            bool hadOrder = sim.Vault.HasOrder(sim.Shaman);
            sim.Tick();
            if (sim.Vault.DrawNumber == 152)
                (sim.Vault.ClosingDoor ? doorClosing : doorOpening).Add(sim.Vault.DoorAge);
            if (sim.LightningHead.RemainingActivations != remaining) activations.Add(sim.TickNumber);
            if (sim.LightningCharges != charges) rewards.Add(sim.TickNumber);
            if (sim.Vault.PlanUnlocked && unlock < 0) unlock = sim.TickNumber;
            if (hadOrder && !sim.Vault.HasOrder(sim.Shaman)) finished = sim.TickNumber;
            if (sim.TickNumber == 210)
                Require(sim.OrderWorship(sim.Shaman, WorshipSite.Vault) && sim.OrderWorship(sim.Brave, WorshipSite.Lightning),
                    "Identical worship orders interrupted a command");
            if (activations.Count == 4 && sim.TickNumber == activations[3] + 1)
                Require(!sim.LightningHead.HasOrder(sim.Brave) && !sim.OrderWorship(sim.Brave, WorshipSite.Lightning) &&
                    sim.LightningHead.RewardPending && sim.LightningCharges == 3,
                    "The last worshipper or the delayed fourth charge did not survive trigger depletion correctly");
        }
        int[] nativeActivations = { 297, 425, 553, 681 };
        Require(doorOpening.SequenceEqual(Enumerable.Range(1, 39)) &&
            doorClosing.SequenceEqual(Enumerable.Range(1, 39)), "Vault lost a turn of its opening or closing motion");
        Require(activations.SequenceEqual(nativeActivations), $"Lightning activation turns: {string.Join(",", activations)}");
        Require(rewards.SequenceEqual(nativeActivations.Select(t => t + 82)),
            $"Lightning usable turns: {string.Join(",", rewards)}");
        Require(revealSounds.SequenceEqual(nativeActivations.Append(unlock - 82).OrderBy(t => t)) &&
            riseSounds.SequenceEqual(nativeActivations.Select(t => t + 6)),
            "Discovery sounds differed from the native reveal and spell-rise callbacks");
        Require(unlock >= 451 && unlock <= 452 && finished >= 463 && finished <= 467 &&
            Math.Abs(sim.Shaman.X - 125) < .1f && Math.Abs(sim.Shaman.Z - 125) < .1f,
            $"Vault grant {unlock}, departure {finished}, final position ({sim.Shaman.X},{sim.Shaman.Z})");
        Require(sim.Vault.Removed && sim.Vault.DrawNumber == 155 && !field.Buildings.Contains(1, 125) &&
            !sim.LightningHead.Removed && sim.LightningHead.SinkDepth == (800 - 681 + 1) * 3,
            "Physical monuments or Vault footprint did not follow their native sinking states");
        Require(!sim.OrderWorship(sim.Shaman, WorshipSite.Vault) && sim.TrySpendLightning() &&
            sim.LightningCharges == 3 && sim.LandBridgeCharges == 0, "Plan repeated or inventories coupled");
        Through(sim, 1200);
        Require(sim.LightningCharges == 3 && !sim.LightningHead.RewardPending &&
            sim.LightningHead.Worshippers == 0 && sim.LightningHead.Removed,
            "Depleted head granted a fifth shot");

        var early = Campaign(loadField());
        early.OrderWorship(early.Shaman, WorshipSite.Vault);
        Through(early, 235);
        Require(early.Vault.Progress == 18 && early.OrderMove(early.Shaman, 127, 123), "Early cancellation failed");
        Through(early, 279);
        Require(early.Vault.Progress == 7 && !early.Vault.PlanUnlocked, "Partial Vault prayer did not decay");
        Require(early.OrderWorship(early.Shaman, WorshipSite.Vault), "Returning to the Vault failed");
        Through(early, 600);
        Require(early.Vault.PlanUnlocked && !early.Vault.HasOrder(early.Shaman), "Resumed Vault prayer failed");

        foreach (int leave in new[] { 310, 350, 380, 425 })
        {
            var interrupted = Campaign(loadField());
            interrupted.OrderWorship(interrupted.Shaman, WorshipSite.Vault);
            Through(interrupted, leave);
            if (interrupted.Vault.IsInside(interrupted.Shaman))
                Require(!interrupted.OrderStop(interrupted.Shaman), "Stop stranded the Shaman inside the Vault");
            Require(interrupted.OrderMove(interrupted.Shaman, 127, 123), $"Vault move at {leave} failed");
            Through(interrupted, 452);
            Require(!interrupted.Vault.HasOrder(interrupted.Shaman) && interrupted.Vault.PlanUnlocked == (leave >= 380),
                $"Vault permission after leaving at {leave} differs from EE");
            Through(interrupted, 800);
            int nativeDraw = leave == 310 ? 152 : leave == 425 ? 155 : 153;
            Require(interrupted.Vault.Removed == (leave == 425) && interrupted.Vault.DrawNumber == nativeDraw,
                $"Abandoned Vault did not retain its native draw after departure at {leave}");
        }

        var coop = Campaign(loadField());
        coop.OrderWorship(coop.Brave, WorshipSite.Lightning);
        coop.OrderWorship(coop.Shaman, WorshipSite.Vault);
        Through(coop, 430);
        coop.SetCoopRoster(true);
        Require(coop.Head == null && coop.Vault == null && coop.LightningHead == null && coop.LightningCharges == 0 &&
            coop.LandBridgeCharges == 1 && !coop.Shaman.HasDestination && !coop.Brave.HasDestination,
            "Campaign rewards leaked into LAN practice");

        var pair = new IslandSimulation(loadField(), 127, 125, new[] { (8f, 123f), (10f, 123f) });
        pair.StartCentralWorship(9, 123, 1, 125);
        Through(pair, 160);
        foreach (var brave in pair.Braves) Require(pair.OrderWorship(brave, WorshipSite.Lightning), "Pair worship failed");
        Through(pair, 200);
        Require(pair.LightningHead.Worshippers == 2 && pair.Braves[1].X == 9 + 189 / 512f &&
            pair.Braves[1].Z == 123 - 407 / 512f, "Two-Brave Lightning Head slots differ from EE");
        Through(pair, 430);
        Require(pair.LightningHead.RemainingActivations == 2 && pair.LightningCharges == 1,
            "A second worshipper unexpectedly accelerated Lightning rewards");
        Console.WriteLine($"World 1 middle island: activations {string.Join(",", activations)}, usable {string.Join(",", rewards)}, " +
            $"Vault plan {unlock}, command finished {finished}. Four interrupted Vault scenarios and LAN reset passed.");
    }

    internal static void CheckFromStartingIsland(IPlayfield field)
    {
        var sim = new IslandSimulation(field, 8, 107, new[] { (7f, 107f), (9f, 107f) });
        sim.StartWorship(1, 111);
        sim.StartCentralWorship(9, 123, 1, 125);
        Require(sim.OrderWorship(sim.Brave) && sim.OrderMove(sim.Shaman, 4, 115),
            "Opening worship and shore orders failed");
        Until(sim, () => sim.LandBridgeCharges > 0 && !sim.Shaman.HasDestination, 750, "the first Land Bridge");
        int firstCharge = sim.TickNumber;
        Require(sim.CastLandBridge(4, 120), "Earned Land Bridge rejected at the starting shore");
        Until(sim, () => !sim.IsShamanCasting, 30, "the end of the Shaman's casting gesture");
        Require(sim.OrderWorship(sim.Shaman, WorshipSite.Vault) && sim.OrderWorship(sim.Braves[1], WorshipSite.Lightning),
            "Cross-island worship orders failed");
        Until(sim, () => sim.Vault.PlanUnlocked && sim.LightningCharges > 0, 1200, "both middle-island rewards");
        Require(sim.Head.IsPraying(sim.Brave) && sim.LandBridgeCharges > 0 && sim.LightningHead.IsPraying(sim.Braves[1]),
            "The starting island or the middle island lost its independent worship order");
        Console.WriteLine($"Playable simulation from spawn: earned Land Bridge at {firstCharge}, " +
            $"crossed to both sites and obtained the plan and Lightning by {sim.TickNumber}.");
    }
}
