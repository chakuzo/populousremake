using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static class TrainingHutChecks
{
    private static readonly (int x, int z, int wood)[] HomeTrees = {
        (5, 112, 400), (5, 111, 400), (4, 111, 400), (125, 110, 400), (126, 111, 400),
        (5, 102, 400), (123, 103, 400), (123, 101, 400), (125, 100, 400)
    };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Training hut: " + message);
    }

    private static void Until(IslandSimulation sim, Func<bool> reached, int turns, string reason)
    {
        for (int i = 0; !reached() && i < turns; i++) sim.Tick();
        Require(reached(), reason + " at turn " + sim.TickNumber);
    }

    private static IslandSimulation Campaign(IPlayfield world, bool emptyForest = false)
    {
        var homes = new[] { (9f, 107f), (7f, 106f), (9f, 108f), (9f, 106f), (8f, 105f), (8f, 123f) };
        var sim = new IslandSimulation(world, 127, 125, homes);
        var placement = new TrainingHutPlacement(world);
        placement.AddLevelObject(2, 1, 0, 2, 103);
        placement.AddLevelObject(2, 1, 0, 126, 107);
        placement.AddLevelObject(1, 7, 0, 8, 107);
        sim.StartTrainingHuts(emptyForest ? Array.Empty<(int, int, int)>() : HomeTrees, placement);
        sim.StartCentralWorship(9, 123, 1, 125);
        Require(!sim.CanPlaceTrainingHut(2, 107, 0), "Vault gate is missing");
        while (sim.TickNumber < 160) sim.Tick();
        sim.OrderWorship(sim.Shaman, WorshipSite.Vault);
        sim.OrderWorship(sim.Braves[5], WorshipSite.Lightning);
        Until(sim, () => sim.Vault.PlanUnlocked, 400, "Vault did not grant plan");
        while (sim.TickNumber < 465) sim.Tick();
        return sim;
    }

    private static void Construction(IPlayfield world, int x, int z, int orientation, int ordered)
    {
        var sim = Campaign(world);
        var hut = sim.PlaceTrainingHut(x, z, orientation);
        Require(hut != null && hut.Stage == -1, "marker was not created");
        Require(!sim.CanPlaceTrainingHut(x, z, orientation), "marker did not reserve the site");
        Require(!sim.OrderBuild(sim.Shaman, hut), "Shaman accepted a build order");
        Require(!sim.OrderTrain(sim.Brave, hut), "unfinished hut accepted a trainee");
        for (int i = 0; i < ordered; i++) sim.OrderBuild(sim.Braves[i], hut);

        int wood = 0, stage = -1, deliveries = 0;
        int chops = 0, stamps = 0, hammers = 0;
        sim.HutWorkSound += (unit, action) =>
        {
            switch (action)
            {
                case HutWorkAction.Chop: chops++; break;
                case HutWorkAction.Stomp: stamps++; break;
                case HutWorkAction.Build: hammers++; break;
            }
        };
        int[] heights = new int[16];
        for (int i = 0; i < heights.Length; i++)
            heights[i] = world.GetHeight(hut.PointX(i, world.Size), hut.PointZ(i, world.Size));

        bool carried = false;
        while (!hut.Complete && sim.TickNumber < 3100)
        {
            sim.Tick();
            if (sim.TickNumber == 513)
                Require(hut.WorkerCount == ordered, "premature automatic recruitment");
            if (sim.TickNumber == 514)
            {
                Require(hut.WorkerCount == 5, "idle worker scan missed a builder");
                Require(sim.HasWorshipOrder(sim.Braves[5]), "idle worker scan stole a worship order");
                Require(!sim.Braves.Any(sim.IsIdleBrave), "an assigned builder or worshipper was counted as idle");
            }
            for (int i = 0; i < heights.Length; i++)
            {
                int height = world.GetHeight(hut.PointX(i, world.Size), hut.PointZ(i, world.Size));
                int previous = heights[i];
                if (height != previous)
                {
                    Require(Math.Abs(height - previous) <= 24, "terrain grading exceeded one step");
                    Require(Math.Abs(64 - height) < Math.Abs(64 - previous), "grading moved away from foundation height");
                }
                heights[i] = height;
            }
            carried |= sim.Braves.Any(brave => brave.WoodCarrying == 100 && brave.WorkAction == HutWorkAction.Carry);
            if (hut.Wood != wood)
            {
                Require(hut.Wood == wood + 100, "delivery had wrong size");
                wood = hut.Wood;
                deliveries++;
            }
            if (stage == hut.Stage) continue;

            Require(hut.Stage == stage + 1, "building skipped a stage");
            stage = hut.Stage;
            int requiredWood = stage == 0 ? 100 : stage * 200;
            Require(hut.Wood >= requiredWood, "building stage advanced before enough wood arrived");
            if (stage == 0)
            {
                Require(heights.All(height => height == 64), "foundation arrived before grading");
                Require(!sim.CancelTrainingHut(hut), "foundation allowed plan deletion");
            }
        }
        Require(hut.Complete && carried && deliveries == 8 && chops >= 8 && stamps > 0 && hammers > 0,
            $"Construction incomplete on turn {sim.TickNumber}, stage {stage}, wood {wood}, " +
            $"{deliveries} deliveries, {chops} chops, {stamps} stamps and {hammers} hammer cues");
        int completed = sim.TickNumber;

        var firstBrave = sim.Braves[0];
        var secondBrave = sim.Braves[1];
        Require(sim.IsIdleBrave(firstBrave) && sim.IsIdleBrave(secondBrave), "completed construction left builders busy");
        Require(sim.OrderTrain(firstBrave, hut), "first training order was rejected");
        Require(sim.OrderTrain(secondBrave, hut), "second training order was rejected");
        Require(sim.OrderTrain(firstBrave, hut) && hut.QueuedCount == 2, "duplicate order changed the queue");

        var graduates = new List<SimUnit>();
        sim.WarriorTrained += (brave, warrior) =>
        {
            Require(!brave.IsAlive && warrior.IsAlive && warrior.Role == UnitRole.Warrior,
                "identity did not change on training");
            Require(!warrior.HasDestination && warrior.X == hut.ExitX && warrior.Z == hut.ExitZ,
                "unset rally sent a Warrior away from the door");
            Require(warrior.Life == warrior.MaxLife && warrior.MaxLife >= 1350 && warrior.MaxLife <= 1799,
                "graduating Warrior did not receive native full starting health");
            graduates.Add(warrior);
        };
        Until(sim, () => hut.Trainee == firstBrave, 300, "first Brave failed to enter");
        Require(firstBrave.IsInsideHut && !secondBrave.IsInsideHut && hut.QueuedCount == 1, "more than one occupant");
        Require(!sim.IsIdleBrave(firstBrave) && !sim.IsIdleBrave(secondBrave), "a training or queued Brave was counted as idle");
        Require(!sim.OrderStop(firstBrave) && sim.OrderStop(secondBrave) && hut.Trainee == firstBrave &&
            hut.QueuedCount == 0 && sim.IsIdleBrave(secondBrave), "Stop interrupted indoor training or retained a queued trainee");
        Require(sim.OrderTrain(secondBrave, hut), "Stopped trainee could not rejoin the queue");
        Until(sim, () => graduates.Count == 2, 700, "waiting trainee did not complete");
        Require(sim.Braves[0] == graduates[0] && sim.Braves[1] == graduates[1], "graduates lost their roster slots");
        Require(!graduates.Any(sim.IsIdleBrave) && !sim.IsIdleBrave(firstBrave), "a Warrior or retired Brave was counted as idle");
        Require(sim.OrderMove(graduates[0], 7, 107), "new Warrior rejected a movement order");
        Require(!sim.OrderMove(firstBrave, 7, 107), "retired Brave accepted a movement order");
        Require(!sim.OrderTrain(graduates[0], hut), "Warrior could retrain");

        sim.SetCoopRoster(true);
        Require(sim.TrainingHuts.Count == 0 && sim.WoodSources.Count == 0, "campaign sites leaked into LAN");
        Require(sim.ActiveBraveCount == 1 && sim.Brave.IsAlive && sim.Brave.Role == UnitRole.Brave,
            "campaign roster leaked into LAN");
        Require(!sim.CanPlaceTrainingHut(x, z, orientation), "campaign building permission leaked into LAN");
        Console.WriteLine($"Training hut ({x},{z}) orientation {orientation}: placed 465, " +
            $"completed {completed} with 8 deliveries, two Warriors on {sim.TickNumber}.");
    }

    private static void Interrupted(Func<IPlayfield> load)
    {
        var sim = Campaign(load());
        var hut = sim.PlaceTrainingHut(2, 107, 0);
        sim.OrderBuild(sim.Brave, hut);
        Until(sim, () => sim.Braves.Any(unit => unit.WoodCarrying == 100), 500, "no physical wood to interrupt");

        var carrier = sim.Braves.First(unit => unit.WoodCarrying == 100);
        sim.DamagePerson(carrier, carrier.Life);
        Require(!carrier.IsAlive && carrier.HutOrder == null && carrier.WoodCarrying == 0,
            "dead worker retained a build order or carried wood");
        Require(sim.WoodSources.Any(source => source.IsLoose && source.Wood == 100), "fallen worker lost carried wood");

        Require(sim.CancelTrainingHut(hut), "marker cancellation failed");
        Require(!sim.CancelTrainingHut(hut), "deleted marker could be canceled again");
        Require(sim.Braves.All(unit => unit.HutOrder == null), "marker cancellation retained a worker");
        Require(sim.CanPlaceTrainingHut(2, 107, 0), "marker cancellation retained a reservation");

        var dry = Campaign(load(), emptyForest: true);
        var stalled = dry.PlaceTrainingHut(2, 107, 0);
        for (int i = 0; i < 900; i++) dry.Tick();
        Require(stalled.WorkerCount > 0, "empty forest prevented recruitment");
        Require(stalled.Wood == 0 && stalled.Stage == -1, "wood appeared from an empty forest");
    }

    private static void CancelMarker(Func<IPlayfield> load)
    {
        var sim = Campaign(load());
        var hut = sim.PlaceTrainingHut(2, 107, 0);
        sim.OrderBuild(sim.Brave, hut);
        Until(sim, () => sim.Brave.WoodCarrying == 100, 500, "carrier failed to leave the tree");
        Require(sim.CancelTrainingHut(hut), "could not cancel a marker with a carrier");
        for (int i = 0; i < 36; i++) sim.Tick();
        Require(sim.Brave.WoodCarrying == 100 && sim.WoodSources.All(source => !source.IsLoose), "carrier discarded wood before the observed release");
        sim.Tick();
        Require(sim.Brave.WoodCarrying == 0 && sim.WoodSources.Count(source => source.IsLoose && source.Wood == 100) == 1,
            "marker cancellation failed to produce the single delayed wood pile");

        hut = sim.PlaceTrainingHut(2, 107, 0);
        sim.OrderBuild(sim.Brave, hut);
        Until(sim, () => hut.Wood == 100, 500, "could not deliver wood to the replacement marker");
        int looseWood = sim.WoodSources.Where(source => source.IsLoose).Sum(source => source.Wood);
        Require(sim.CancelTrainingHut(hut), "could not cancel after first deposit");
        Require(sim.WoodSources.Where(source => source.IsLoose).Sum(source => source.Wood) == looseWood,
            "wood already delivered was refunded on cancellation");
    }

    private static void TwoHuts(Func<IPlayfield> load)
    {
        var sim = Campaign(load());
        var east = sim.PlaceTrainingHut(2, 107, 0);
        var west = sim.PlaceTrainingHut(122, 105, 2);
        Require(east != null && west != null, "second independent marker was blocked");
        Require(!sim.SetRallyPoint(east, (4, 120)) && !east.RallyPoint.HasValue, "unfinished hut accepted a rally point");
        for (int i = 0; i < 5; i++) sim.OrderBuild(sim.Braves[i], i < 3 ? east : west);
        Until(sim, () => east.Complete && west.Complete, 3800, "parallel workers or wood reservations blocked a site");
        Require(sim.SetRallyPoint(west, (-5, 107)) && west.RallyPoint == (123, 107), "wrapped rally cell was lost");
        Require(!sim.SetRallyPoint(west, (4, 117)) && west.RallyPoint == (123, 107), "water replaced a dry rally point");
        sim.OrderTrain(sim.Braves[0], east);
        sim.OrderTrain(sim.Braves[1], east);
        sim.OrderTrain(sim.Braves[2], west);
        Until(sim, () => east.Trainee != null && west.Trainee != null, 400, "independent huts could not train concurrently");
        var first = east.Trainee;
        Require(sim.OrderMove(first, 8, 108) && east.Trainee == null && east.TrainingMana == 0, "canceled trainee stayed indoors");
        Require(sim.SetRallyPoint(east, (4, 120)), "a dry rally across an unbuilt bridge was rejected");
        Until(sim, () => sim.Braves[1].Role == UnitRole.Warrior && sim.Braves[2].Role == UnitRole.Warrior,
            650, "queues failed to recover when a trainee left");
        Require(first.IsAlive && first.Role == UnitRole.Brave, "withdrawn trainee still converted");
        var waiting = sim.Braves[1];
        var westWarrior = sim.Braves[2];
        Require(waiting.IsWaitingForRoute && (waiting.GoalX, waiting.GoalZ) == (4, 120), "graduate lost the held rally order");
        Until(sim, () => !westWarrior.HasDestination, 300, "west Warrior failed to arrive");
        Require((westWarrior.X, westWarrior.Z) == (123, 107), "west Warrior followed the other school's rally");

        Require(sim.OrderTrain(sim.Braves[3], east) && sim.OrderTrain(sim.Braves[4], east), "rally orders interrupted the queue");
        Until(sim, () => east.Trainee == sim.Braves[3], 300, "next trainee did not enter");
        Require(sim.SetRallyPoint(east, (7, 107)), "could not change rally during training");
        Until(sim, () => sim.Braves[3].Role == UnitRole.Warrior, 350, "next Warrior failed to graduate");
        var walking = sim.Braves[3];
        Require(walking.IsMoving && (walking.GoalX, walking.GoalZ) == (7, 107) && waiting.IsWaitingForRoute &&
                (waiting.GoalX, waiting.GoalZ) == (4, 120), "changing rally altered an earlier graduate");
        Require(sim.SetRallyPoint(east, null) && !east.RallyPoint.HasValue && west.RallyPoint == (123, 107),
            "clearing one school affected another");
        Require(sim.OrderMove(waiting, 8, 107) && sim.OrderStop(walking), "graduate did not accept a manual override");
        Until(sim, () => sim.Braves[4].Role == UnitRole.Warrior && !waiting.HasDestination, 700, "cleared rally failed");
        var standing = sim.Braves[4];
        Require(!standing.HasDestination && (standing.X, standing.Z) == (east.ExitX, east.ExitZ) &&
                (waiting.X, waiting.Z) == (8, 107) && !walking.HasDestination, "clear or redirect changed the wrong graduate");
        sim.SetCoopRoster(true);
        Require(!sim.SetRallyPoint(west, (4, 120)), "retired campaign hut accepted a new rally");
        Console.WriteLine("Rally points: two schools, wrapped and held routes, in-training change, clear, redirect and Stop passed.");
    }

    private static void StopBuilder(IPlayfield world)
    {
        var sim = Campaign(world);
        var hut = sim.PlaceTrainingHut(2, 107, 0);
        var worker = sim.Brave;
        Require(sim.OrderBuild(worker, hut), "could not assign builder");
        Until(sim, () => worker.WoodCarrying > 0, 500, "builder never picked up wood");
        var position = (worker.X, worker.Z);
        Require(sim.OrderStop(worker) && sim.IsIdleBrave(worker) && worker.WoodCarrying == 0 &&
            sim.WoodSources.Any(source => source.IsLoose && source.Wood == 100), "Stop failed to release a wood carrier");
        int waitUntil = sim.TickNumber + 256;
        while (sim.TickNumber < waitUntil) sim.Tick();
        Require(worker.HutOrder == null && (worker.X, worker.Z) == position && hut.WorkerCount > 0,
            "Stopped builder volunteered again or stopped the work crew");
        Require(sim.OrderMove(worker, 7, 107), "stopped builder rejected a new move");
        Until(sim, () => worker.HutOrder == hut, 320, "new command did not restore automatic recruitment");
        Console.WriteLine("Stop: carrier dropped wood, held position through two recruitment cycles and resumed work after a new move.");
    }

    private static void RallyCrossing(IPlayfield world)
    {
        var sim = Campaign(world);
        var hut = sim.PlaceTrainingHut(2, 107, 0);
        Require(sim.OrderMove(sim.Shaman, 4, 120), "could not send Shaman to the far bank");
        Until(sim, () => hut.Complete && !sim.Shaman.HasDestination, 2700, "hut or bridge caster never ready");
        Require(sim.SetRallyPoint(hut, (4, 120)) && sim.OrderTrain(sim.Brave, hut), "could not set cross-channel rally");
        Until(sim, () => sim.Brave.Role == UnitRole.Warrior, 350, "cross-channel trainee did not graduate");
        var warrior = sim.Brave;
        int graduation = sim.TickNumber;
        Require(warrior.IsWaitingForRoute && (warrior.X, warrior.Z) == (hut.ExitX, hut.ExitZ),
            "Warrior left the doorway before the bridge existed");
        Require(sim.CastLandBridge(4, 115), "could not cast a bridge from the far bank");
        Until(sim, () => warrior.IsMoving, 200, "opening the crossing failed to wake the rally order");
        int walking = sim.TickNumber;
        Until(sim, () => !warrior.HasDestination, 300, "graduate never reached the far bank");
        Require((warrior.X, warrior.Z) == (4, 120), "crossing did not end at the assigned rally");
        Console.WriteLine($"Rally crossing: graduated waiting on turn {graduation}, resumed on {walking}, arrived (4,120) on {sim.TickNumber}.");

        Require(sim.TryResolveRallyCell(-3, 106, out var approach) && approach == (126, 105) &&
                sim.SetRallyPoint(hut, (125, 106)) && hut.RallyPoint == approach,
            "authored building footprint did not resolve to its entrance");
        Require(sim.SetRallyPoint(hut, (122, 105)) && hut.RallyPoint == (122, 105), "open rally cell was redirected");
        var west = sim.PlaceTrainingHut(122, 105, 2);
        Require(west != null && hut.RallyPoint == (122, 105), "placing a plan moved the rally too soon");
        Until(sim, () => west.Stage >= 0, 1600, "new hut never acquired a footprint");
        Require(hut.RallyPoint == (west.ApproachX, west.ApproachZ), "new footprint covered an existing rally");
        Require(sim.OrderTrain(sim.Braves[3], hut), "could not train toward new foundation");
        Until(sim, () => sim.Braves[3].Role == UnitRole.Warrior && !sim.Braves[3].HasDestination, 600, "relocated rally never settled");
        Require((sim.Braves[3].X, sim.Braves[3].Z) == (west.ApproachX, west.ApproachZ), "Warrior missed relocated flag");
        Console.WriteLine($"Rally plots: (125,106) resolved to (126,105). The second foundation moved (122,105) to ({west.ApproachX},{west.ApproachZ}) and a graduate arrived there.");

        // A click at the doorway rounds into the building's plot. A regular move there
        // ends at its outside approach, leaving the next trainee free to enter.
        var door = (GridRoutes.Nearest(hut.ExitX, world.Size), GridRoutes.Nearest(hut.ExitZ, world.Size));
        Require(sim.SetRallyPoint(hut, door) && hut.RallyPoint == (hut.ApproachX, hut.ApproachZ) &&
                sim.OrderTrain(sim.Braves[1], hut), "door rally missed its outside approach");
        Until(sim, () => sim.Braves[1].Role == UnitRole.Warrior && !sim.Braves[1].HasDestination, 450, "door rally never settled");
        Require((sim.Braves[1].X, sim.Braves[1].Z) == (hut.ApproachX, hut.ApproachZ), "door rally left a Warrior inside the plot");

        var queued = sim.Braves[2];
        sim.WarriorTrained += (retired, graduate) =>
        {
            Require(retired == queued && graduate.HasDestination && (graduate.GoalX, graduate.GoalZ) == hut.RallyPoint,
                "graduation event fired before assigning the rally");
            Require(sim.OrderMove(graduate, 7, 107), "manual order at graduation was rejected");
        };
        Require(sim.OrderTrain(queued, hut), "door rally blocked next trainee");
        Until(sim, () => sim.Braves[2].Role == UnitRole.Warrior && !sim.Braves[2].HasDestination, 450, "manual override never settled");
        Require((sim.Braves[2].X, sim.Braves[2].Z) == (7, 107), "rally overrode the manual graduation-turn command");
    }

    internal static void Run(Func<IPlayfield> load)
    {
        Construction(load(), 2, 107, orientation: 0, ordered: 0);
        Construction(load(), 122, 105, orientation: 2, ordered: 3);
        Interrupted(load);
        CancelMarker(load);
        TwoHuts(load);
        RallyCrossing(load());
        StopBuilder(load());
    }
}
