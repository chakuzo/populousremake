using System;
using System.Linq;
using PopulousRemake;

internal static class SkirmishChecks
{
    private static readonly (UnitRole role, int x, int z)[] Village =
    {
        (UnitRole.Shaman, 4, 14), (UnitRole.Warrior, 4, 9),
        (UnitRole.Warrior, 2, 10), (UnitRole.Brave, 7, 10)
    };

    internal static void Run(Func<Program.Field> world)
    {
        CheckSelfDefense();
        var sim = IslandSimulation.CreateSkirmish(world(), Village, 4752);
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("Dakini skirmish: " + message);
        }
        void Advance(int turns)
        {
            for (int i = 0; i < turns; i++) sim.Tick();
        }
        Advance(180);
        Check(sim.LivingEnemies == 4 && sim.Braves.Count(p => p.Role == UnitRole.Warrior) == 2, "starting roster");
        for (int i = 0; i < Village.Length; i++)
            Check(sim.Enemies[i].X == Village[i].x && sim.Enemies[i].Z == Village[i].z &&
                !sim.Enemies[i].InCombat && sim.Enemies[i].AttackTarget == null, "opponent issued an order");
        Check(!sim.OrderAttack(sim.Brave, sim.Shaman) && !sim.OrderAttack(sim.Enemies[0], sim.Brave),
            "accepted friendly fire or an order to a red unit");
        // The party can complete the match entirely on foot through the actual building plots and slopes.
        foreach (var enemy in sim.Enemies)
        {
            foreach (var ally in sim.Braves.Where(p => p.IsAlive)) Check(sim.OrderAttack(ally, enemy), "rejected group member");
            int deadline = sim.TickNumber + 480;
            while (enemy.IsAlive && sim.TickNumber < deadline) sim.Tick();
            Check(!enemy.IsAlive, $"party could not reach and defeat {enemy.Role} at ({enemy.X},{enemy.Z})");
            Check(sim.Braves.All(p => !p.HasAttackOrder && p.AttackTarget == null), "stale attack order");
        }
        Check(sim.SkirmishEnded && sim.LivingEnemies == 0, "last person did not end the battle");
        Check(!sim.CastLightning(4, 9) && !sim.CastLandBridge(4, 9), "cast after victory");

        sim = IslandSimulation.CreateSkirmish(world(), Village, 4752);
        var first = sim.Enemies[1];
        Check(sim.OrderAttack(sim.Brave, first), "initial melee order");
        for (int i = 0; i < 50 && !sim.Brave.InCombat; i++) sim.Tick();
        Check(sim.Brave.InCombat && !sim.OrderAttack(sim.Brave, sim.Enemies[0]), "left contact to attack a new target");
        Check(sim.Brave.InCombat && sim.Brave.AttackTarget == first, "lost the initial target in contact");
        Check(sim.CastLightning(first.X, first.Z), "initial Lightning rejected");
        Advance(36);
        Check(!first.IsAlive && sim.LightningCharges == 3 && sim.LivingEnemies == 3 && !sim.SkirmishEnded, "Lightning elimination");
        Check(sim.Enemies[2].Life < sim.Enemies[2].MaxLife, "neighbor missed Lightning blast");
        sim = IslandSimulation.CreateSkirmish(world(), Village, 4752);
        var shaman = sim.Enemies[0];
        Check(sim.CastLightning(shaman.X, shaman.Z), "could not aim at the Dakini Shaman");
        for (int i = 0; i < 30 && shaman.IsAlive; i++) sim.Tick();
        Check(!shaman.IsAlive && shaman.LightningDraw == 424, "initial Shaman strike pose");
        foreach (int pose in new[] { 616, 584, 488 })
        {
            sim.Tick();
            Check(shaman.IsDying && shaman.LightningDraw == pose, "missing airborne Shaman pose " + pose);
        }
        Advance(14);
        Check(shaman.IsDying && shaman.LightningDraw == 488, "Shaman retired early");
        sim.Tick();
        Check(!shaman.IsDying && shaman.LightningDraw == -1, "Shaman remained after the observed 18-turn flight");
        Console.WriteLine("Dakini skirmish passed idle, targeting, combat lock, two-Warrior group melee, four eliminations and Lightning on World 1 terrain.");
    }

    private static void CheckSelfDefense()
    {
        var field = new Program.Field(32);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++) field.SetHeight(x, z, 256);

        var sim = IslandSimulation.CreateSkirmish(field, new[] { (UnitRole.Shaman, 8, 8) }, 4752);
        var warrior = sim.Braves[0];
        var defender = sim.Enemies[0];
        if (!sim.OrderAttack(warrior, defender)) throw new Exception("Skirmish rejected the Warrior's attack order");
        int contact = -1;
        for (int turn = 1; turn <= 160; turn++)
        {
            int previousLife = warrior.Life;
            sim.Tick();
            float dx = warrior.X - defender.X, dz = warrior.Z - defender.Z;
            bool inReach = dx * dx + dz * dz <= (200f / 512) * (200f / 512);
            if (contact < 0 && !inReach)
            {
                if (warrior.InCombat || defender.InCombat || defender.AttackTarget != null ||
                    warrior.CombatAction != CombatAction.Idle || defender.CombatAction != CombatAction.Idle ||
                    warrior.Life != warrior.MaxLife || defender.Life != defender.MaxLife)
                    throw new Exception($"Melee began before the approaching Warrior reached the defender on turn {turn}");
                continue;
            }
            if (contact < 0) contact = turn;
            if (warrior.Life >= previousLife) continue;
            bool counterattack = defender.CombatAction == CombatAction.Punch || defender.CombatAction == CombatAction.Kick ||
                                 defender.CombatAction == CombatAction.Push;
            if (contact <= 1 || !inReach || !defender.InCombat || defender.AttackTarget != warrior ||
                !counterattack || defender.ContactTurn != turn || defender.StrikeDue!=turn ||
                defender.ContactDelay is <3 or >5)
                throw new Exception("Warrior lost health without a melee blow from the engaged defender");
            Console.WriteLine($"Dakini self-defense: contact on turn {contact}, defender's {defender.CombatAction} " +
                              $"on turn {turn} reduced Warrior life from {previousLife} to {warrior.Life}.");
            return;
        }
        throw new Exception("The defending Dakini Shaman never injured the attacking Warrior");
    }
}
