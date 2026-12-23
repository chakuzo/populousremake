using System;
using System.Linq;
using PopulousRemake;

internal static class BuildingAttackChecks
{
    internal static void Run(Func<Program.Field> field)
    {
        var world = field();
        var sites = new[] { (3, 2, 12), (7, 6, 12) };
        var sim = IslandSimulation.CreateSkirmish(world, new[] { (UnitRole.Warrior, 4, 9) }, 4752, sites);
        var home = sim.DakiniBuildings[0];
        var training = sim.DakiniBuildings[1];
        var warrior = sim.Braves[0];
        void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("Building attack: " + description);
        }
        void Until(Func<bool> complete, int budget)
        {
            while (budget-- > 0 && !complete()) sim.Tick();
            Check(complete(), "timed out at turn " + sim.TickNumber);
        }
        Check(!sim.OrderBuildingAttack(sim.Enemies[0],home),"friendly wall order");
        // EE's nine-turn Script4 rock pulse at turn 11, with the Training Hut initially at rest.
        training.Rock(9);
        var nativePoses = new[] { (2, 2), (2, -2), (-2, -2), (-2, 2), (2, 2), (2, -2), (-2, -2), (-2, 2), (0, 0) };
        for (int i = 0; i < nativePoses.Length; i++)
        {
            training.Advance(12 + i);
            Check((training.Roll, training.Tilt) == nativePoses[i] && training.RockTurns == 8 - i,
                "Training Hut rocking phase on native turn " + (12 + i));
        }
        Check(sim.OrderBuildingAttack(warrior, home), "initial order failed");
        Until(() => warrior.HittingBuilding, 140);
        Check(warrior.BuildingDraw == 88 && home.Damage == 12 && home.RockTurns == 6 && home.Roll == 0 && home.Tilt == 0,
            "first Warrior swing should arm the rocking timer");
        Check(sim.OrderStop(warrior) && warrior.BuildingDraw == -1 && warrior.BuildingTarget == null,
            "stop did not cancel wall work");
        int damage = home.Damage, tick = sim.TickNumber;
        for (int i = 1; i <= 12; i++)
        {
            sim.Tick();
            Check(home.RockTurns == Math.Max(6 - i, 0) && Math.Abs(home.Roll) == (i < 6 ? 2 : 0) &&
                Math.Abs(home.Tilt) == Math.Abs(home.Roll), "rocking after last contact, turn " + i);
        }
        Check(home.Damage == damage - ((sim.TickNumber / 4) - (tick / 4)), "passive repair after stopping");
        Check(sim.OrderBuildingAttack(warrior, training) && sim.OrderAttack(warrior, sim.Enemies[0]) &&
            warrior.BuildingTarget == null, "person attack did not replace building attack");
        foreach (var site in sim.DakiniBuildings)
        {
            foreach (var follower in sim.Braves) Check(sim.OrderBuildingAttack(follower, site), "group order");
            int previousWood = site.MaxWood, losses = 0;
            Until(() =>
            {
                if (site.Wood != previousWood)
                {
                    Check(previousWood - site.Wood == 100, "wood bundle loss");
                    previousWood = site.Wood;
                    losses++;
                }
                return site.Destroyed;
            }, 1200);
            Check(losses == site.MaxWood / 100 && !world.Buildings.Contains(site.X, site.Z) &&
                sim.Braves.All(p => p.BuildingTarget == null && p.BuildingDraw == -1 && !p.HasAttackOrder) &&
                !sim.OrderBuildingAttack(warrior, site), "destruction left a plot, order or attackable target");
        }
        Check(!sim.SkirmishEnded && sim.LivingEnemies == 1, "destroying both huts ended the match");
        var shamanAssault=IslandSimulation.CreateSkirmish(field(),new[]{(UnitRole.Brave,50,50)},4752,sites);
        foreach (var wall in shamanAssault.DakiniBuildings)
        {
            var shaman=shamanAssault.Shaman;
            shaman.X=wall.X;shaman.Z=wall.Z-2;
            int start=shamanAssault.TickNumber;
            Check(shamanAssault.Orders.OrderBuildingAttack(shaman,wall),"Shaman could not attack "+wall.Name);
            int limit=shamanAssault.TickNumber+170;
            while(!shaman.HittingBuilding && shamanAssault.TickNumber<limit) shamanAssault.Tick();
            Check(shaman.BuildingDraw==424 && wall.Damage==10 && wall.RockTurns==6,
                $"Shaman's first {wall.Name} strike on {shamanAssault.TickNumber} did {wall.Damage} with draw {shaman.BuildingDraw}");
            int firstStrike=shamanAssault.TickNumber,wood=wall.Wood;
            bool repositioned=false;
            while (wall.Wood==wood && shamanAssault.TickNumber<firstStrike+300)
            {
                shamanAssault.Tick();
                repositioned|=shaman.BuildingDraw==616;
            }
            int elapsed=shamanAssault.TickNumber-firstStrike;
            Check(repositioned && wall.Wood==wood-100 && elapsed>=215 && elapsed<=249,
                $"Shaman took {elapsed} turns between first contact and timber loss at {wall.Name}");
            Console.WriteLine($"Shaman against {wall.Name}: first contact +{firstStrike-start}, first timber loss +{shamanAssault.TickNumber-start}.");
            Check(shamanAssault.OrderStop(shaman) && shaman.BuildingTarget==null,"stop left Shaman attacking");
        }
        world = field();
        sim = IslandSimulation.CreateSkirmish(world, new[] { (UnitRole.Brave, 50, 50) }, 4752, sites);
        home = sim.DakiniBuildings[0];
        training = sim.DakiniBuildings[1];
        Check(sim.CastBlast(2, 12), "Blast rejected an in-range Dakini hut");
        Until(() => home.Damage > 0, 28);
        Check(home.Damage >= 399 && home.Damage <= 400 && home.Wood == 300 && training.Damage == 0,
            "centre Blast or far hut splash");
        Until(() => !sim.IsShamanCasting, 20);
        Check(sim.CastLightning(3, 12), "Lightning rejected the outer cell of a Dakini plot");
        Until(() => home.BurnStartTurn > 0, 28);
        int ignition = home.BurnStartTurn;
        Until(() => sim.TickNumber == ignition + 46, 50);
        Check(home.Wood == 300 && training.BurnStartTurn < 0 && training.Damage > 0, "fire spread or early timber loss");
        sim.Tick();
        Check(home.Wood == 200 && home.LastLossTurn == ignition + 47, "burn timber loss timing");
        Check(sim.CastLightning(2, 12), "repeat Lightning rejected during burn");
        Until(() => home.LastDirectStrikeTurn > ignition, 28);
        Check(home.BurnStartTurn == ignition, "repeat bolt restarted all roof fires");
        Until(() => sim.TickNumber == ignition + 130, 100);
        Check(home.Wood == 200, "a single strike kept consuming timber");
        Check(sim.CastLightning(2, 12), "partly dismantled hut could not catch fire again");
        Until(() => home.Wood == 100, 80);
        // A solo World 1 villager needs a navigable route to the hut. Preserve the buildings
        // and their authored entrance when the same session changes to the co-op crossing.
        world = field();
        sim = new IslandSimulation(world, 4, 7, new[] { (3f, 7f), (8f, 107f) });
        sim.StartWorship(8, 106);
        sim.StartVaultGuard(127, 125);
        var placement = new TrainingHutPlacement(world);
        placement.AddLevelObject(2, 3, 1, 2, 12);
        placement.AddLevelObject(2, 1, 0, 2, 17);
        sim.StartTrainingHuts(Array.Empty<(int, int, int)>(), placement);
        sim.StartBuildingAttacks(sites, 4752);
        sim.FaceBravesToward(4, 7);
        home = sim.DakiniBuildings[0];
        Check(sim.OrderBuildingAttack(sim.Braves[1], home), "World 1 cross-channel order");
        for (int i = 0; i < 70; i++) sim.Tick();
        Check(sim.Braves[1].IsWaitingForRoute && home.Durability == home.MaxDurability,
            "World 1 worker hit across the sea");
        Check(sim.OrderBuildingAttack(sim.Braves[0], home), "World 1 onshore order");
        Until(() => sim.Braves[0].HittingBuilding, 140);
        Check(!sim.IsIdleBrave(sim.Braves[0]), "working Brave offered as idle");
        Until(() => home.Destroyed, 2000);
        Check(!world.Buildings.Contains(home.X, home.Z) && sim.Braves[1].BuildingTarget == null,
            "World 1 demolition failed to clear pending order");
        Check((placement.Assess(2, 12, 0).Reasons & HutPlacementReason.Occupied) == 0,
            "World 1 demolition left reserved building ground");
        sim.SetCoopRoster(true);
        int doorX = home.X, doorZ = home.Z;
        Check(sim.DakiniBuildings.Count == 0 && world.Buildings.Redirect(ref doorX, ref doorZ) &&
            doorX == home.EntranceX && doorZ == home.EntranceZ && !sim.OrderBuildingAttack(sim.Braves[0], home),
            "co-op retained combat or lost original building entrance");
        Check((placement.Assess(2, 12, 0).Reasons & HutPlacementReason.Occupied) != 0,
            "co-op reset lost the original plan exclusion");
        Console.WriteLine("Dakini buildings passed approach, wall pose, damage, repair, retarget, group demolition and plot release.");
    }
}
