using System;
using PopulousRemake;

internal static class VaultGuardChecks
{
    static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    static void Through(IslandSimulation sim, int turn)
    {
        while (sim.TickNumber < turn) sim.Tick();
    }

    static IslandSimulation Campaign(IPlayfield field, int seed)
    {
        var sim = new IslandSimulation(field, 8, 107, new[] { (7f, 107f), (9f, 107f) });
        sim.StartWorship(1, 111);
        sim.StartCentralWorship(9, 123, 1, 125);
        sim.StartVaultGuard(127, 125, seed);
        Through(sim, 159);
        return sim;
    }

    static int CheckVisitor(IPlayfield field, int sx, int sz, int seed)
    {
        var sim = Campaign(field, seed);
        var shaman = sim.Shaman;
        var guard = sim.VaultGuard;
        shaman.X = sx; shaman.Z = sz;
        sim.Tick();
        Require(sim.OrderWorship(shaman, WorshipSite.Vault), "Vault order rejected with guard present");
        int contact = -1, death = -1, grant = -1, deaths = 0, completedPoses = 0;
        sim.UnitDied += unit => { Require(unit == guard, "Unexpected death in Shaman scenario"); deaths++; };
        sim.CombatActionFinished += (unit, action) => completedPoses++;
        for (int t = 161; t <= 850; t++)
        {
            sim.Tick();
            if (shaman.InCombat)
            {
                if (contact < 0) contact = t;
                Require(guard.InCombat && shaman.AttackTarget == guard && guard.AttackTarget == shaman,
                    "Native paired melee states diverged");
                Require(sim.Vault.HasOrder(shaman) && !sim.Vault.IsPraying(shaman) && sim.Vault.Progress == 0,
                    "Guard erased or advanced the Shaman's retained Vault order");
            }
            if (guard.IsDying && death < 0) death = t;
            if (sim.Vault.PlanUnlocked && grant < 0) grant = t;
        }
        Require(contact > 160 && contact < 235 && death > contact + 80 && death < contact + 390 &&
            grant > death + 200 && grant <= 850 && !guard.IsAlive && !guard.IsDying && deaths == 1 &&
            completedPoses > 5 && shaman.IsAlive && shaman.AttackTarget == null && !sim.Vault.HasOrder(shaman),
            $"Vault encounter failed ({sx},{sz}), contact={contact}, death={death}, plan={grant}");
        Console.WriteLine($"Guarded Vault from ({sx},{sz}): contact {contact}, guard died {death}, plan {grant}.");
        return contact;
    }

    private static void CheckWarriorDamage()
    {
        var warrior = new SimUnit(UnitRole.Warrior, 3, 2, 128);
        Require(warrior.LifeRecovery == 6, "Warrior recovery differs from the native eighth-turn increment");
        // Each row is an unclipped hit by a blue Warrior trained in EE 4752.
        (int life, int maximum, int damage)[] strikes = {
            (1750, 1750, 360), (1707, 1750, 351), (629, 1453, 155),
            (295, 1453, 73), (112, 1400, 32), (15, 1400, 32)
        };
        foreach (var strike in strikes)
        {
            warrior.SetLife(strike.maximum);
            warrior.Life = strike.life;
            Require(warrior.MeleeDamage == strike.damage,
                $"Warrior at {strike.life}/{strike.maximum} life should deal {strike.damage} damage");
        }
    }

    private static void CheckWarriorLifeRolls(Func<IPlayfield> load)
    {
        var control = Campaign(load(), 978);
        var trained = Campaign(load(), 978);
        int smallest = 1800, largest = 0;
        for (int i = 0; i < 10000; i++)
        {
            int life = trained.RollWarriorLife();
            smallest = Math.Min(smallest, life);
            largest = Math.Max(largest, life);
        }
        Require(smallest == 1350 && largest == 1799, "native Warrior health endpoints changed");

        // Both Shamans approach the same guard. Sampling graduate life in one campaign
        // must leave both the contact timing and the RNG-driven fight identical.
        foreach (var sim in new[] { control, trained })
        {
            sim.Shaman.X = 127;
            sim.Shaman.Z = 123;
            sim.OrderAttack(sim.Shaman, sim.VaultGuard);
        }
        bool fought = false;
        for (int i = 0; i < 360; i++)
        {
            control.Tick();
            trained.Tick();
            fought |= control.Shaman.InCombat;
            Require(control.Shaman.Life == trained.Shaman.Life && control.VaultGuard.Life == trained.VaultGuard.Life &&
                control.Shaman.CombatAction == trained.Shaman.CombatAction &&
                control.VaultGuard.CombatAction == trained.VaultGuard.CombatAction,
                $"Graduate health roll changed guard combat on turn {control.TickNumber}");
        }
        Require(fought, "Warrior health RNG control never entered combat");
    }

    internal static void Run(Func<IPlayfield> load)
    {
        int entranceContact = CheckVisitor(load(), 127, 123, 4752);
        int shoreContact = CheckVisitor(load(), 4, 122, 1107);
        Require(shoreContact > entranceContact, "Approaching from the shore did not delay guard contact");
        CheckWarriorDamage();
        CheckWarriorLifeRolls(load);
        CheckGuardAwareness();
        CheckReincarnation(load());
        CheckCampaignCrossing(load());

        var sim = Campaign(load(), 470);
        var guard = sim.VaultGuard;
        var brave = sim.Brave;
        // Real EE 4752 attack values, including the injured guard and the Shaman's overheal.
        guard.SetLife(945); guard.Life = 891;
        Require(guard.MeleeDamage == 56, "Injured guard damage differs from native turn 185");
        guard.Life = 100;
        Require(guard.MeleeDamage == 32, "Injured guard lost his native minimum damage");
        sim.Shaman.SetLife(1550); sim.Shaman.Life = 1581;
        Require(sim.Shaman.MeleeDamage == 61, "Overhealed Shaman lost her native attack damage");
        guard.SetLife(945);
        guard.Life -= 2;
        sim.Tick();
        Require(guard.Life == 947, "Brave recovery must allow overshoot on the eighth turn");
        Require(!sim.OrderAttack(guard, brave) && !sim.OrderAttack(brave, sim.Shaman),
            "Player could order an enemy or attack an ally");
        Require(sim.OrderAttack(brave, guard) && brave.IsWaitingForRoute, "Attack across open water was lost");
        Require(!sim.IsIdleBrave(brave) && !sim.IsIdleBrave(guard), "an attacker or the enemy guard was counted as idle");
        Through(sim, 250);
        Require(!brave.InCombat && guard.AttackTarget == null && brave.AttackTarget == guard,
            "Guard fought across the channel");
        Require(!sim.CanStopOrder(guard) && sim.OrderStop(brave) && brave.AttackTarget == null && !brave.HasDestination,
            "Stop failed to cancel the pending attack or accepted an enemy");
        // Command two distinct Braves to attack the same guard.
        for (int i = 0; i < sim.Braves.Count; i++)
        {
            var unit = sim.Braves[i];
            unit.Stop();
            unit.X = 127 - i*.3f; unit.Z = 123;
            Require(sim.OrderMove(unit, 127, 124) && sim.OrderAttack(unit, guard), "Explicit attack failed");
        }
        bool pair = false;
        for (int i = 0; i < 500 && guard.IsAlive; i++)
        {
            sim.Tick();
            if (sim.Braves[0].InCombat) Require(!sim.OrderStop(sim.Braves[0]), "Stop interrupted a melee strike");
            pair |= sim.Braves[0].InCombat && sim.Braves[1].InCombat;
        }
        Require(pair && !guard.IsAlive && sim.LivingBraveCount > 0 &&
            sim.Braves[0].AttackTarget == null && sim.Braves[1].AttackTarget == null,
            "Several commanded attackers did not resolve and release their targets");
        Require(!sim.OrderAttack(sim.Shaman, guard), "Dead guard still accepted attacks");

        var lost = Campaign(load(), 87);
        var fallen = lost.Brave;
        fallen.X = 127; fallen.Z = 123; fallen.Life = 1;
        lost.OrderAttack(fallen, lost.VaultGuard);
        for (int i = 0; i < 80 && fallen.IsAlive; i++) lost.Tick();
        Require(!fallen.IsAlive && fallen.IsDying && !fallen.HasDestination &&
            !lost.OrderWorship(fallen) && !lost.OrderAttack(fallen, lost.VaultGuard) && !lost.OrderMove(fallen, 127, 125),
            "A dying Brave retained orders or accepted a new one");
        Require(!lost.IsIdleBrave(fallen), "a dead roster member was counted as idle");
        lost.Tick();
        Require(!fallen.IsDying && lost.LivingBraveCount == 1, "Melee death did not retire the roster slot");
        Through(lost, 350);
        Require(Math.Abs(GridRoutes.Delta(lost.VaultGuard.X, 127, 128)) < .2f &&
            Math.Abs(GridRoutes.Delta(lost.VaultGuard.Z, 125, 128)) < .2f, "Victorious guard failed to return to his post");
        lost.DamagePerson(lost.Shaman, 99999, 20);
        Require(!lost.Shaman.IsAlive && !lost.OrderMove(lost.Shaman, 127, 122) &&
            lost.CheckLandBridgeTarget(127, 125) == IslandSimulation.CastTarget.Blocked, "Retired Shaman accepted input");
        lost.SetCoopRoster(true);
        Require(lost.VaultGuard == null && lost.Shaman.IsAlive && lost.Brave.IsAlive && !lost.Shaman.IsDying &&
            lost.LivingBraveCount == 1 && lost.ActiveBraveCount == 1 && lost.Brave.AttackTarget == null,
            "Campaign deaths or guard orders leaked into co-op");
        Console.WriteLine("Vault guard: suspended worship, multi-unit attacks, damage and recovery, deaths, return and LAN passed.");
    }

    static void CheckGuardAwareness()
    {
        var flat = new Program.Field(32);
        for (int z = 0; z < flat.Size; z++)
        for (int x = 0; x < flat.Size; x++) flat.SetHeight(x, z, 100);
        foreach (var point in new[] {
            (2.498f, -2.498f, true), (2.25f, 2.25f, true), (2.5f, 2.5f, false),
            (2.501f,-2.501f,false), (0f,2.5f,false), (3f,-2f,false) })
        {
            var sim = new IslandSimulation(flat, 8, 7, 8, 8);
            sim.StartVaultGuard(31, 16);
            Through(sim, 159);
            sim.Shaman.X = GridRoutes.Wrap(31 + point.Item1, 32);
            sim.Shaman.Z = 16 + point.Item2;
            Through(sim, 161);
            Require(sim.VaultGuard.AttackTarget == null, "Guard acquired between native scan turns");
            sim.Tick();
            Require((sim.VaultGuard.AttackTarget == sim.Shaman) == point.Item3,
                $"Native guard awareness boundary differs at ({point.Item1},{point.Item2})");
            if (!point.Item3)
            {
                Through(sim, 257);
                Require(sim.VaultGuard.AttackTarget == null, "Guard later acquired an out-of-area unit");
            }
        }
    }

    static void CheckReincarnation(IPlayfield field)
    {
        var sim = new IslandSimulation(field, 127, 123, 8, 107);
        sim.StartCentralWorship(9, 123, 1, 125);
        sim.StartVaultGuard(127, 125, 4752, 8, 107);
        int notifications = 0;
        sim.ShamanReincarnated += () => notifications++;
        Require(sim.OrderWorship(sim.Shaman, WorshipSite.Vault), "Could not assign Vault order before death");
        sim.Shaman.Life = 1;
        for (int t = 0; t < 130 && sim.Shaman.IsAlive; t++) sim.Tick();
        Require(!sim.Shaman.IsAlive && sim.Shaman.IsDying && !sim.Vault.HasOrder(sim.Shaman),
            "Fatally wounded Shaman kept a Vault command");
        int fatal = sim.TickNumber;
        Through(sim, fatal + 467);
        Require(!sim.Shaman.IsAlive && !sim.Shaman.IsDying && notifications == 0,
            "Shaman reincarnated early");
        sim.Tick();
        Require(sim.Shaman.IsAlive && sim.Shaman.Life == sim.Shaman.MaxLife && sim.Shaman.X == 8 && sim.Shaman.Z == 107 &&
            !sim.Shaman.HasDestination && !sim.HasWorshipOrder(sim.Shaman) && !sim.Shaman.InCombat &&
            sim.Shaman.AttackTarget == null && notifications == 1,
            "Shaman failed to return to the authored site after 468 turns");
        Console.WriteLine($"Shaman reincarnation with a living tribe: death {fatal}, returned at {sim.TickNumber}.");
    }

    static void CheckCampaignCrossing(IPlayfield field)
    {
        var sim = new IslandSimulation(field, 8, 107, new[] { (7f, 107f), (9f,107f) });
        sim.StartWorship(1, 111);
        sim.StartCentralWorship(9, 123, 1, 125);
        sim.StartVaultGuard(127, 125);
        sim.OrderWorship(sim.Brave);
        sim.OrderMove(sim.Shaman, 4, 115);
        while (sim.TickNumber < 700 && (sim.LandBridgeCharges == 0 || sim.Shaman.HasDestination)) sim.Tick();
        Require(sim.CastLandBridge(4, 120), "Guarded campaign could not cast its first earned crossing");
        while (sim.IsShamanCasting) sim.Tick();
        Require(sim.OrderWorship(sim.Shaman, WorshipSite.Vault) && sim.OrderWorship(sim.Braves[1], WorshipSite.Lightning),
            "Guarded campaign failed to accept worship commands across the channel");
        bool fought = false;
        while (sim.TickNumber < 1500 && (!sim.Vault.PlanUnlocked || sim.LightningCharges == 0))
        {
            sim.Tick();
            fought |= sim.Shaman.InCombat;
        }
        Require(fought && !sim.VaultGuard.IsAlive && sim.Shaman.IsAlive && sim.Vault.PlanUnlocked && sim.LightningCharges > 0,
            "Fresh guarded campaign failed to finish its two independent middle-island objectives");
        Console.WriteLine($"Guarded campaign from spawn: first crossing, fight, plan and Lightning by {sim.TickNumber}.");
    }
}
