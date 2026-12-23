using System;
using System.Linq;
using PopulousRemake;

internal static class SwarmChecks
{
    internal static void Run()
    {
        PanicOrderChecks.Run();
        var world = new Program.Field(32);
        for (int z = 0; z < world.Size; z++)
        for (int x = 0; x < world.Size; x++) world.SetHeight(x, z, 128);
        var village = new[] { (UnitRole.Brave, 8, 7), (UnitRole.Warrior, 9, 8),
            (UnitRole.Brave, 7, 7), (UnitRole.Shaman, 8, 7), (UnitRole.Brave, 10, 7) };
        IslandSimulation NewMatch() => IslandSimulation.CreateSkirmish(world, village, 4752);
        void Check(bool ok, string msg)
        {
            if (!ok) throw new InvalidOperationException("Swarm: " + msg);
        }
        void Until(IslandSimulation game, int turn)
        {
            while (game.TickNumber < turn) game.Tick();
        }

        var sim = NewMatch();
        var control = NewMatch();
        var visitor = sim.Braves[0];
        visitor.X = 8;
        visitor.Z = 7;
        var health = sim.Enemies.Select(u => u.Life).ToArray();
        Check(!sim.CastSwarm(float.NaN, 7) && !sim.CastSwarm(20, 7) && sim.SwarmCharges == 4, "invalid cast spent stock");
        Check(sim.SwarmRange == sim.LightningRange && sim.CheckSwarmTarget(4 + sim.SwarmRange, 7) ==
            IslandSimulation.CastTarget.Available, "elevation-based cast reach");
        SwarmCast cast = null;
        sim.SwarmStarted += c => cast = c;
        Check(sim.CastSwarm(40, 7) && control.CastSwarm(8, 7), "wrapped aim rejected");
        Check(cast.TargetX == 8 && cast.TargetZ == 7 && cast.ImpactTurn == 8 &&
            cast.EndTurn == 208 && sim.SwarmCharges == 4, "four-cell flight, 200-turn life or stock");
        Check(!sim.CastBlast(6, 7) && !sim.CastLightning(7, 7) && !sim.CastLandBridge(7, 7) &&
            !sim.CastSwarm(7, 7), "overlapping gesture");
        Until(sim, cast.ImpactTurn - 1);
        Check(sim.SwarmCharges == 4, "charge spent before effect release");
        sim.Tick();
        Check(sim.SwarmCharges == 3 && sim.Enemies[0].Life == health[0] && !sim.Enemies[0].IsPanicking,
            "release failed to spend a shot or stung a turn early");
        sim.Tick();
        Check(sim.Enemies[0].Life == health[0] - 100 && sim.Enemies[1].Life == health[1] - 100,
            "first sting missed Brave or Warrior");
        Check(sim.Enemies[2].Life == health[2] && sim.Enemies[3].Life == health[3] &&
            sim.Enemies[4].Life == health[4] && visitor.Life == visitor.MaxLife, "west cell, Shaman, far or friendly immunity");
        var fleeing = sim.Enemies[0];
        Check(fleeing.PanicDraw == 416 && fleeing.PanicUntil == 73 &&
            (fleeing.X != 8 || fleeing.Z != 7), "flee pose, motion or recovery deadline");
        Check(Math.Abs((cast.X - 8) * 512 - 56) < .01 && Math.Abs((cast.Z - 7) * 512 - 56) < .01,
            "first controller step on an eastward cast");
        sim.Tick();
        Check(!sim.IsSwarmCasting, "gesture longer than ten turns");
        Until(control, sim.TickNumber);
        Check(control.Enemies[0].X == fleeing.X && control.Enemies[0].Z == fleeing.Z &&
            control.ActiveSwarms[0].X == cast.X, "same seed diverged");
        fleeing.X = 24;
        fleeing.Z = 22;
        Until(sim, 72);
        Check(fleeing.IsPanicking, "early fear recovery");
        sim.Tick();
        Check(fleeing.PanicDraw == -1, "fleeing survived 64 turns without a sting");
        Until(sim, cast.EndTurn);
        Check(sim.ActiveSwarms.Count == 0, "expired cloud persisted");
        for (int i = 0; i < 3; i++)
        {
            Check(sim.CastSwarm(5, 7), "remaining shot rejected");
            Until(sim, sim.TickNumber + 10);
        }
        Check(sim.SwarmCharges == 0 && !sim.CastSwarm(4, 7) && sim.ActiveSwarms.Count == 3, "independent concurrent swarms or spent stock");
        sim.SetCoopRoster(true);
        Check(sim.ActiveSwarms.Count == 0 && sim.SwarmCharges == 0 && !sim.CastSwarm(5, 7), "skirmish state survived co-op switch");

        var lethal = NewMatch();
        lethal.DamagePerson(lethal.Enemies[0], lethal.Enemies[0].Life - 50);
        Check(lethal.CastSwarm(8, 7), "low-health case setup");
        Until(lethal, lethal.ActiveSwarms[0].ImpactTurn + 1);
        Check(!lethal.Enemies[0].IsAlive && lethal.LivingEnemies == village.Length - 1, "lethal sting did not count");

        var fought = NewMatch();
        var ally = fought.Braves[0];
        var opponent = fought.Enemies[0];
        ally.X = opponent.X;
        ally.Z = opponent.Z;
        Check(fought.OrderAttack(ally, opponent) && fought.CastSwarm(8, 7), "fight and cast setup");
        Until(fought, fought.ActiveSwarms[0].ImpactTurn + 1);
        Check(opponent.IsPanicking && !opponent.InCombat && !ally.InCombat && ally.AttackTarget == opponent,
            "sting failed to break melee while preserving the blue pursuit order");
        Console.WriteLine("Swarm passed flight, live cloud, directional sting cells, immunity, fleeing, death, cast lock and reset.");
    }
}
