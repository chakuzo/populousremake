using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class SpellManaChecks
{
    private static IslandSimulation Opening()
    {
        var field = new Program.Field(32);
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++) field.SetHeight(x,z,128);
        (float,float)[] braves = { (7,7), (7,8), (7,9), (9,7), (9,8), (9,9) };
        return IslandSimulation.CreateFourTribeMatch(field,8,8,braves,
            new[] { (Tribe.Dakini,UnitRole.Shaman,20,24) },4752);
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Inferno mana: " + message);
    }

    private static void Advance(IslandSimulation game, int target)
    {
        while (game.TickNumber < target) game.Tick();
    }

    // Input turns and raw world targets from the original Blue Inferno replay.
    internal static void CompareBlueOrders(string map)
    {
        var sim=InfernoChecks.LoadMatch(map,out _,seed:-1127036879);
        var actions=new[]
        {
            (32,17,18209,14113,40), (62,2,17028,16384,71),
            (712,17,16626,12311,721), (822,2,17028,16384,831),
            (2042,17,15584,11700,2051), (2312,2,17028,16384,2321)
        };
        foreach(var (issued,model,rawX,rawZ,nativeSpend) in actions)
        {
            Advance(sim,issued);
            int before=sim.SpellShots(model);
            Check(before>0,"unearned Blue shot at turn "+issued);
            Check(sim.Orders.CastSpell(model,rawX/512f-.5f,rawZ/512f-.5f),"Blue order rejected at "+issued);
            while(sim.SpellShots(model)>=before && sim.TickNumber<issued+32)sim.Tick();
            Console.WriteLine($"Blue spell {model} at turn {issued} spent {before}→{sim.SpellShots(model)} on turn {sim.TickNumber}, native {nativeSpend}.");
            Check(sim.SpellShots(model)==before-1,"Blue cast did not consume exactly one shot at "+issued);
            Check(sim.TickNumber==nativeSpend,"Blue spell spent its shot on a different turn from the original");
        }
        InfernoCoastalChecks.Compare(map);
    }

    // Replay the stock original's early Dakini assault. Each living Blue fighter
    // chooses its nearest living Dakini; spell targets remain the original mouse coordinates.
    internal static void CompareEarlyAssault(string map, TextWriter trace=null)
    {
        var sim = InfernoChecks.LoadMatch(map, out var land, seed:543972087);
        float Distance(SimUnit a, SimUnit b)
        {
            float dx = GridRoutes.Delta(a.X, b.X, land.Size);
            float dz = GridRoutes.Delta(a.Z, b.Z, land.Size);
            return dx*dx + dz*dz;
        }
        var orders = new[] { (22,17,18208,14112), (922,17,17772,-15631), (1012,2,14943,-10409) };
        int acceptedSpells = 0, attacks = 0;
        trace?.WriteLine("turn,x,z,goal_x,goal_z,moving,combat,airborne,shoved,target_role,target_x,target_z,nearest_role,nearest_x,nearest_z,next_cell");
        while (!sim.SkirmishEnded && sim.TickNumber < 16000)
        {
            int turn = sim.TickNumber;
            foreach (var (issued, model, x, z) in orders)
            {
                if (issued != turn) continue;
                int before = sim.SpellShots(model);
                bool accepted = sim.Orders.CastSpell(model, x/512f-.5f, z/512f-.5f);
                if (accepted) acceptedSpells++;
                Console.WriteLine($"t{turn} spell {model} stock {before}, accepted {accepted}, Shaman ({sim.Shaman.X:F1},{sim.Shaman.Z:F1}) reach {sim.PlayerSpellRange(model):F2} combat {sim.Shaman.InCombat} airborne {sim.Shaman.IsAirborne} shoved {sim.Shaman.GroundShoved}");
            }
            if (turn >= 304 && (turn-304)%256 == 0)
            {
                var rivals = sim.Enemies.Where(p => p.IsAlive && p.Tribe == Tribe.Dakini).ToArray();
                if (rivals.Length == 0) rivals = sim.Enemies.Where(p => p.IsAlive).ToArray();
                var party = sim.Braves.Append(sim.Shaman).Where(p => p.IsAlive).ToArray();
                foreach (var person in party)
                {
                    var target = rivals.OrderBy(p => Distance(person,p)).FirstOrDefault();
                    if (target != null && sim.Orders.OrderAttack(person,target)) attacks++;
                }
                if (turn%512 == 304)
                    Console.WriteLine($"t{turn} assaulting with {party.Length} Blue, {rivals.Length} Dakini");
            }
            if (trace != null && turn >= 300 && turn <= 1640 && turn%4 == 0)
            {
                var sh = sim.Shaman;
                var target = sh.AttackTarget;
                var nearest = sim.Enemies.Where(p => p.IsAlive && p.Tribe == Tribe.Dakini)
                    .OrderBy(p => Distance(sh,p)).FirstOrDefault();
                int next = sh.PreviewStepCount==0 ? -1 : sh.PreviewStep(0);
                trace.WriteLine(FormattableString.Invariant($"{turn},{sh.X:F4},{sh.Z:F4},{sh.GoalX},{sh.GoalZ},{sh.IsMoving},{sh.InCombat},{sh.IsAirborne},{sh.GroundShoved},{target?.Role},{target?.X:F3},{target?.Z:F3},{nearest?.Role},{nearest?.X:F3},{nearest?.Z:F3},{next}"));
            }
            sim.Tick();
        }
        Console.WriteLine($"t{sim.TickNumber} result {sim.SkirmishEnded}, {sim.LivingBraveCount} Blue followers, "
            + $"Shaman alive {sim.Shaman.IsAlive}, rivals {sim.LivingEnemies}, {acceptedSpells} accepted casts, {attacks} attack orders");
        Check(acceptedSpells == orders.Length && attacks > 0, "the three recorded spell orders and the first assault must all be playable");
        Check(sim.SkirmishEnded && !sim.Shaman.IsAlive && sim.LivingBraveCount==0, "early assault did not end in Blue defeat");
    }

    private static void CompareInterruptedOrders()
    {
        foreach (bool pursuing in new[] { false, true })
        foreach (int model in new[] { 2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,19,20,21 })
        {
            var sim = Opening();
            var shaman = sim.Shaman;
            var enemy = sim.Enemies.Single();
            bool checkRestore = model==2 || model==17;
            if (checkRestore) sim.Orders.Journal = new InfernoJournal(4752,false,new string('A',64));
            Advance(sim, 8);
            Check(pursuing ? sim.Orders.OrderAttack(shaman,enemy) : sim.Orders.OrderMove(shaman,20,12),
                "opening movement order");
            Advance(sim, 12);
            float x = shaman.X, z = shaman.Z;
            // Isolate command retention here. The independent EE receipts exercise
            // the ordinary charging economy for all sixteen standard Inferno runes.
            if (sim.SpellShots(model)==0) sim.GrantHeadShot(model);
            Check(sim.Orders.CastSpell(model,x+3,z), $"cast {model} during a movement order");
            IslandSimulation restored = null;
            if (checkRestore)
            {
                Advance(sim,16);
                var saved = sim.Orders.Journal;
                saved.SavedTurn = sim.TickNumber;
                saved.SavedState = sim.InfernoStateFingerprint();
                restored = Opening();
                saved.Restore(restored,System.Threading.CancellationToken.None);
            }
            Advance(sim, 22);
            Check(shaman.X == x && shaman.Z == z, $"Shaman advanced during spell {model}");
            if (pursuing) Check(shaman.AttackTarget==enemy, "cast lost the original person target");
            else Check(shaman.GoalX==20 && shaman.GoalZ==12, "cast lost the original ground destination");
            sim.Tick();
            Check(shaman.X != x || shaman.Z != z, $"Shaman did not resume the original command after spell {model}");
            if (restored!=null)
            {
                Advance(restored,33);
                Advance(sim,33);
                Check(restored.InfernoStateFingerprint()==sim.InfernoStateFingerprint(),
                    $"restored spell {model} changed the continued movement order");
            }
        }
    }

    private static void CompareWorkingFollowers()
    {
        foreach (var role in new[]{UnitRole.Brave,UnitRole.Warrior,UnitRole.Firewarrior})
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++) for(int x=0;x<64;x++) field.SetHeight(x,z,256);
            var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,new[]{(6f,8f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,40,40)},4752);
            var person=new SimUnit(role,10,9,64,Tribe.Blue);
            person.SetLife(900);
            typeof(IslandSimulation).GetMethod("AddSettlementPerson",System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(sim,new object[]{person});
            Check(sim.SpellChargeRate().income==47,"idle follower income for "+role);
            Check(sim.Orders.OrderMove(person,17,12),"start follower income walk");
            Check(sim.SpellChargeRate().income==(role==UnitRole.Brave ? 61 : 48),"income during walk for "+role);
            for(int i=0;i<300 && person.HasDestination;i++) sim.Tick();
            Check(!person.HasDestination && sim.SpellChargeRate().income==47,"return to idle income for "+role);
            Check(sim.OrderGuardShaman(person,sim.Shaman),"start guarding the Shaman");
            Advance(sim,sim.TickNumber+120);
            Check(sim.SpellChargeRate().income==(role==UnitRole.Brave ? 61 : 48),"income while guarding for "+role);
        }
    }

    private static void CompareSchoolAllocation()
    {
        var field=new Program.Field(64);
        for (int z=0;z<field.Size;z++)
            for (int x=0;x<field.Size;x++) field.SetHeight(x,z,128);
        var people=Enumerable.Range(0,6).Select(i=>((float)(9+i%3),(float)(10+i/3))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,people,new[]{(Tribe.Dakini,UnitRole.Shaman,42,42)},4752);
        sim.SetSpellCharging(2,false);
        sim.SetSpellCharging(17,false);
        var schools=new DwellingSite[2];
        for (int i=0;i<schools.Length;i++)
        {
            int x=14+i*7;
            sim.AddLooseTimber(x-2,12,800);
            schools[i]=sim.PlaceSettlementPlan(Tribe.Blue,8,x,11);
            Check(schools[i]!=null,"school plan");
            foreach (var brave in sim.Braves) Check(sim.OrderBuild(brave,schools[i]),"school worker");
            int end=sim.TickNumber+1500;
            while (!schools[i].Complete && sim.TickNumber<end) sim.Tick();
            Check(schools[i].Complete,"finished school");
        }
        foreach (var brave in sim.Braves) sim.OrderMove(brave,12,15);
        int arrivalLimit=sim.TickNumber+400;
        while (sim.Braves.Any(b=>b.HasDestination) && sim.TickNumber<arrivalLimit) sim.Tick();
        Check(!sim.Braves.Any(b=>b.HasDestination),"idle workers arrived for the two-school control");
        sim.SetSpellCharging(2,true);
        for (int i=0;i<2;i++) Check(sim.OrderTrain(sim.Braves[i],schools[i]),"training order");
        int limit=sim.TickNumber+512;
        while ((schools.Any(s=>s.Construction.Trainee==null) || sim.TickNumber%4!=0) && sim.TickNumber<limit) sim.Tick();
        Check(sim.SpellChargeRate()==(95,1,158,49,23),"two schools and Blast");
        float before=sim.SpellRecharge(2);
        int left=schools[0].Construction.TrainingMana,right=schools[1].Construction.TrainingMana;
        Advance(sim,sim.TickNumber+4);
        Check(Math.Abs((sim.SpellRecharge(2)-before)*10000-49)<.01 &&
            schools[0].Construction.TrainingMana==left+23 && schools[1].Construction.TrainingMana==right+23,
            "four-turn split discarded the pupils' rounding remainder");
        sim.SetSpellCharging(2,false);
        left=schools[0].Construction.TrainingMana;
        Advance(sim,sim.TickNumber+4);
        Check(schools[0].Construction.TrainingMana==left+47,"schools did not receive the idle spell budget");
        sim.SetSpellCharging(2,true);
        sim.SetSpellCharging(17,true);
        Check(sim.SpellChargeRate()==(95,2,269,49,23),"two schools with both original runes");
    }

    private static void CompareTribalTreasury(string map)
    {
        foreach (int balance in new[]{499999,500000,500001})
        {
            var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(map));
            var green=plans.Single(p=>p.Owner==Tribe.Matak);
            var sim=InfernoChecks.LoadMatch(map,out _,plans);
            Advance(sim,252);
            green.Mana=balance;
            sim.Tick();
            int grant=balance<500000 ? 10000 : 0;
            Check(green.Mana==balance && green.PendingTreasuryGrant==grant,"Matak decision at the treasury boundary");
            Check(plans.All(p=>p==green || p.PendingTreasuryGrant==0),"Matak grant reached another tribe");
            sim.Tick();
            Check(green.Mana==balance+grant && green.PendingTreasuryGrant==0,"Matak following-turn allocation");
        }
    }

    internal static void CompareRivalAward(string map)
    {
        CompareTribalTreasury(map);
        var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(map));
        var red=plans.Single(plan=>plan.Owner==Tribe.Dakini);
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        Advance(sim,4);
        Check(red.Mana==30094,"CPU opening pool and first four-turn income");
        Advance(sim,100);
        sim.SetSpellCharging(2,false);
        sim.SetSpellCharging(17,false);
        sim.SetSpellCharging(3,true);
        var rival=sim.Enemies.Single(p=>p.Tribe==red.Owner && p.Role==UnitRole.Shaman);
        red.Mana=31168;
        sim.DamagePerson(rival,rival.Life,attacker:Tribe.Blue);
        Check(red.Mana==31168,"deducted before the soul appeared");
        sim.Tick();
        Check(red.Mana==23376,"native quarter of the rival pool");
        Check(sim.PendingShamanMana==(7792,112,324) && sim.LastShamanManaUse==-1,
            "the income bar should show a pending award without animating a payment");
        int progress()=>(int)Math.Round(sim.SpellRecharge(3)*80000);
        int start=progress();
        Advance(sim,111);
        Check(progress()==start+2*67 && sim.LastShamanManaUse==-1 && sim.PendingShamanMana.remaining==7792,
            "the award started before the soul arrived");
        for (int i=0;i<25;i++)
        {
            int before=progress();
            sim.Tick();
            int income=sim.TickNumber%4==0 ? 67 : 0;
            Check(progress()-before==income+(i<24 ? 324 : 16),"incorrect transfer installment on "+sim.TickNumber);
            Check(sim.LastShamanManaUse==sim.TickNumber && sim.PendingShamanMana.remaining==Math.Max(0,7792-324*(i+1)),
                "the bar disagrees with the transfer on "+sim.TickNumber);
        }
        sim.Tick();
        Check(progress()==start+9*67+7792,"the award did not finish at its original balance");
        Check(sim.LastShamanManaUse==136,"normal income restarted the transfer effect");
        foreach(var attacker in new[]{ Tribe.Blue,Tribe.Neutral,Tribe.Dakini })
        {
            var idlePlans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(map));
            var idle=InfernoChecks.LoadMatch(map,out _,idlePlans);
            Advance(idle,100);
            idle.SetSpellCharging(2,false);
            idle.SetSpellCharging(17,false);
            var enemy=idle.Enemies.Single(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Shaman);
            idle.DamagePerson(enemy,enemy.Life,attacker:attacker);
            idle.Tick();
            Check((idle.PendingShamanMana.remaining>0)==(attacker==Tribe.Blue),
                "an uncredited death appeared on the mana bar");
            Advance(idle,140);
            Check(idle.PendingShamanMana.remaining==0 && idle.LastShamanManaUse==-1,
                "an idle tribe displayed a transfer without a recipient");
        }
        Console.WriteLine("Inferno CPU mana, Shaman loss, rendered award timing and inactive mana bar passed.");
    }

    private static void CompareBlueLoss()
    {
        var sim=Opening();
        Advance(sim,136);
        int progress(int model)=>(int)Math.Round(sim.SpellRecharge(model)*10000);
        Check(progress(2)==6155 && progress(17)==6155,"unspent runes before death");
        sim.DamagePerson(sim.Shaman,sim.Shaman.Life,attacker:Tribe.Dakini);
        sim.Tick();
        Check(progress(2)==4617 && progress(17)==4617 && sim.SpellShots(2)==1 && sim.SpellShots(17)==1,
            "each partial rune loses its own rounded quarter");
        Check(sim.SpellChargeRate().income==30,"six idle followers with their Shaman dead");
    }

    internal static void Run()
    {
        CompareInterruptedOrders();
        CompareWorkingFollowers();
        CompareSchoolAllocation();
        CompareBlueLoss();
        var game = Opening();
        Check(game.SpellChargeRate()==(67,2,222,67,0),"opening charge rate");
        game.SetSpellCharging(17,false);
        Check(game.SpellChargeRate()==(67,1,111,67,0),"Blast meter");
        game.SetSpellCharging(3,true);
        Check(game.SpellChargeRate()==(67,2,296,67,0),"Blast and Lightning meter");
        game.SetSpellCharging(3,false);
        game.SetSpellCharging(17,true);
        Check(game.IsChargingSpell(2) && game.IsChargingSpell(17) && !game.IsChargingSpell(3), "initial switches");
        Check(game.SpellShots(2) == 0 && game.SpellShots(17) == 0 && !game.CastBlast(10,8), "turn zero shots");
        Advance(game,1);
        Check(game.SpellShots(2) == 1 && game.SpellShots(17) == 1 &&
            Math.Abs(game.SpellRecharge(2) - .5033f) < .00001f, "turn 1 opening allocation");
        Advance(game,604);
        Check(game.SpellShots(2) == 2 && game.SpellShots(17) == 2, "default second Blast and Convert");
        int impact = -1;
        game.BlastStarted += shot => impact = shot.ImpactTurn;
        Check(game.CastBlast(11,8) && impact > game.TickNumber, "charged Blast rejected");
        Check(game.SpellShots(2) == 2, "Blast spent at acceptance");
        Advance(game,impact - 1);
        Check(game.SpellShots(2) == 2, "Blast spent before arrival");
        game.Tick();
        Check(game.SpellShots(2) == 1, "Blast missed its impact accounting turn");
        Advance(game,624);
        Check(game.SpellShots(2) == 1, "Blast did not spend exactly one shot");

        foreach (var fixture in new[] { (3,2984), (5,596), (12,2388) })
        {
            game = Opening();
            game.SetSpellCharging(2,false);
            game.SetSpellCharging(17,false);
            game.SetSpellCharging(fixture.Item1,true);
            bool Cast() => fixture.Item1 switch
            {
                3 => game.CastLightning(10,8), 5 => game.CastSwarm(10,8), _ => game.CastLandBridge(10,8)
            };
            Advance(game,fixture.Item2 - 1);
            Check(game.SpellShots(fixture.Item1) == 0 && !Cast(), "cast before threshold " + fixture.Item1);
            game.Tick();
            Check(game.SpellShots(fixture.Item1) == 1 && Cast(), "usable charge at threshold " + fixture.Item1);
            Advance(game,fixture.Item2 + 24);
            Check(game.SpellShots(fixture.Item1) == 0, "released cast did not spend one shot " + fixture.Item1);
        }
        game = Opening();
        game.SetSpellCharging(2,false);
        game.SetSpellCharging(17,false);
        Advance(game,64);
        game.SetSpellCharging(3,true);
        Advance(game,68);
        Check(Math.Abs(game.SpellRecharge(3)*80000 - 67) < .01f, "unexpected bank while all switches were off");
        game.SetSpellCharging(3,false);
        Advance(game,128);
        Check(Math.Abs(game.SpellRecharge(3)*80000 - 67) < .01f, "partial charge changed while disabled");
        Console.WriteLine("Inferno renewable shots, allocation switches, charge thresholds and four ordinary casts passed.");
    }
}
