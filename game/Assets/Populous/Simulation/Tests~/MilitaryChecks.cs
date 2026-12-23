using System;
using System.Linq;
using PopulousRemake;

internal static class MilitaryChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Inferno training and combat: " + message);
    }

    private static Program.Field Flat(int size)
    {
        var land = new Program.Field(size);
        for (int z=0; z<size; z++)
        for (int x=0; x<size; x++) land.SetHeight(x,z,128);
        return land;
    }

    internal static void Run()
    {
        TimberOnTemplePlan();
        foreach (var owner in new[] { Tribe.Blue, Tribe.Dakini, Tribe.Chumara, Tribe.Matak })
        foreach (int model in new[]{5,6,7,8})
        {
            var workers = Enumerable.Range(0,7).Select(i=>((float)(9+i%3),(float)(10+i/3))).ToArray();
            var rivals = workers.Select(p=>(owner == Tribe.Blue ? Tribe.Dakini : owner,UnitRole.Brave,
                (int)p.Item1+(owner == Tribe.Blue ? 22 : 0), (int)p.Item2)).ToList();
            var sim = IslandSimulation.CreateFourTribeMatch(Flat(48),5,5,workers,rivals,4752);
            sim.AddLooseTimber(10,13,800);
            var school = sim.PlaceSettlementPlan(owner,model,15,11);
            var crew = owner == Tribe.Blue ? sim.Braves : sim.Enemies;
            Check(school != null && !sim.OrderTrain(crew[0],school),"unfinished school accepted a pupil");
            for(int i=0;i<7;i++) Check(sim.OrderBuild(crew[i],school),"cannot assign a builder");
            while (!school.Complete && sim.TickNumber<1400) sim.Tick();
            Check(school.Complete && school.Wood==800 && sim.WoodSources[0].Wood==0,"school completion/wood");
            var first=crew[0];
            if (owner==Tribe.Blue)
            {
                // Keep one expensive rune charging for the entire two-pupil queue.
                sim.SetSpellCharging(2,false);
                sim.SetSpellCharging(17,false);
                sim.SetSpellCharging(3,true);
            }
            Check(!sim.OrderTrain(owner==Tribe.Blue?sim.Enemies[0]:sim.Braves[0],school),"rival pupil admitted");
            Check(sim.OrderEnterDwelling(first,school) && sim.OrderTrain(crew[1],school),"queue rejected");
            int admitted=-1,graduated=-1, graduations=0;
            sim.SettlementTrained+=(before,after)=>
            {
                if (before==first) graduated=sim.TickNumber;
                Check(after.Tribe==owner && after.Role==school.TrainingRole && !before.IsAlive,"wrong graduate");
                graduations++;
            };
            while(graduations<2 && sim.TickNumber<3000)
            {
                sim.Tick();
                if (admitted<0 && school.Construction.Trainee==first) admitted=sim.TickNumber;
            }
            Check(graduations==2 && crew.Count==7 && admitted>=0 && graduated>admitted,"queue and roster");
            // Blue earns 72 with seven Braves plus the Shaman, and 28 for the two assigned Braves.
            // The seven CPU Braves earn 25 with two working, and the occupied school receives 12.
            int manaPerFour=owner==Tribe.Blue ? 50 : 12;
            int turns=4*((school.TrainingCost+manaPerFour-1)/manaPerFour);
            Check(Math.Abs(graduated-admitted-turns)<4,"training cadence");
            Check(model!=8 || crew[0].MaxLife>=525 && crew[0].MaxLife<=700,"Firewarrior life");
            Check(model!=5 || crew[0].Role==UnitRole.Preacher && crew[0].MaxLife>=825 && crew[0].MaxLife<1100 &&
                school.TrainingCost==(owner==Tribe.Blue ? 3500 : 1000),"Temple graduate and cost");
            Check(model!=6 || crew[0].Role==UnitRole.Spy && crew[0].MaxLife>=450 && crew[0].MaxLife<600 &&
                school.TrainingCost==(owner==Tribe.Blue ? 4000 : 1000),"Spy graduate and cost");
        }
        CheckVolley(UnitRole.Brave,200);
        CheckVolley(UnitRole.Warrior,104);
        CheckVolley(UnitRole.Preacher,200);
        CheckMelee();
        Console.WriteLine("Inferno military passed four schools for four tribes, finite timber, two queued graduates, ranged flight/damage/recoil, tribal pursuit and combat cleanup.");
    }

    internal static void TimberOnTemplePlan()
    {
        var workers=new[]{(17f,17f),(18f,17f),(17f,19f),(18f,19f)};
        var field=Flat(48);
        field.SetHeight(16,19,168);
        field.SetHeight(16,20,168);
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,workers,
            new[]{(Tribe.Dakini,UnitRole.Shaman,35,35)},4752);
        sim.StartDwellings(new[]{(15,15,400),(17,18,400),(30,20,400)});
        var temple=sim.PlaceSettlementPlan(Tribe.Blue,5,16,16,2);
        foreach (var worker in sim.Braves) Check(sim.OrderBuild(worker,temple),"wooded plot rejected a worker");
        int staged=0,carriers=0,foundation=-1;
        while (!temple.Complete && sim.TickNumber<1500)
        {
            sim.Tick();
            if (temple.Construction.Stage<0)
                staged=Math.Max(staged,sim.WoodSources.Where(s=>s.IsLoose && s.X==16 && s.Z==19).Sum(s=>s.Wood));
            else
            {
                if (foundation<0) foundation=sim.TickNumber;
                carriers=Math.Max(carriers,sim.Braves.Count(p=>p.Source?.IsLoose==true || p.WoodCarrying>0));
            }
        }
        Console.WriteLine($"Wooded Temple: {staged} timber staged, {carriers} simultaneous carriers, foundation {foundation}, roof {sim.TickNumber}.");
        Check(staged==700 && carriers>=2 && temple.Complete && temple.Wood==800 &&
            sim.WoodSources[0].Wood==0 && sim.WoodSources[1].Wood==0 && sim.WoodSources[2].Wood==400 &&
            sim.WoodSources.Where(s=>s.IsLoose).Sum(s=>s.Wood)==0,
            "the builders did not clear and reuse the two footprint trees before constructing the Temple");
        Check(temple.Construction.Graders.Length==20 && field.GetHeight(16,19)==128 && field.GetHeight(16,20)==168,
            "the Temple's fifth row of vertices or the slope beyond the foundation was graded incorrectly");
        temple.Walls.Hit(2100);
        sim.Tick();
        sim.Tick();
        var repairStart=sim.TickNumber;
        Check(!temple.Complete && temple.Wood==700,"a damaged school stayed operational");
        int assigned=0,leastTimber=400;
        while (!temple.Complete && sim.TickNumber-repairStart<2200)
        {
            sim.Tick();
            assigned=Math.Max(assigned,temple.WorkerCount);
            leastTimber=Math.Min(leastTimber,sim.WoodSources[2].Wood);
        }
        Console.WriteLine($"Temple repair: {assigned} volunteers replaced one load after {sim.TickNumber-repairStart} turns.");
        Check(assigned>0 && temple.Complete && temple.Wood==800 && leastTimber==300 &&
            sim.TickNumber-repairStart>=1100,"idle Braves did not repair the school with a real timber load after its damage delay");
    }

    private static void CheckVolley(UnitRole role,int damage)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(48),3,3,new[]{(4f,8f)},
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,14,10),(Tribe.Chumara,role,18,10)},4752);
        var shooter=sim.Enemies[0];
        var target=sim.Enemies[1];
        int released=-1,hit=-1,life=target.Life;
        sim.FirewarriorFired+=p=>released=sim.TickNumber;
        sim.FirewarriorHit+=p=>{ hit=sim.TickNumber; Check(life-p.Life==damage,"double or incorrect ranged hit"); };
        Check(!sim.OrderTribalAttack(shooter,shooter) && sim.OrderTribalAttack(shooter,target),"cross-tribe attack order");
        sim.Tick();
        Check(released==1 && shooter.FirewarriorDraw(1)==56 && sim.FirewarriorShots.Count==2,"release and pose");
        Check(sim.FirewarriorShots[0].Z!=sim.FirewarriorShots[1].Z,"coincident projectiles");
        while(hit<0 && sim.TickNumber<12) sim.Tick();
        bool thrown=role is not (UnitRole.Warrior or UnitRole.Preacher);
        Check(hit==5 && target.IsAirborne==thrown && sim.FirewarriorShots.Count==0,"impact timing/physics for "+role);
        sim.DamagePerson(shooter,shooter.Life);
        for(int i=0;i<20;i++) sim.Tick();
        Check(!target.IsAirborne && sim.FirewarriorShots.Count==0,"landing/dead shooter");
    }

    private static void CheckMelee()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(48),3,3,new[]{(4f,8f)},
            new[]{(Tribe.Matak,UnitRole.Warrior,12,15),(Tribe.Chumara,UnitRole.Brave,16,15)},4752);
        var attacker=sim.Enemies[0]; var victim=sim.Enemies[1];
        int life=attacker.Life;
        Check(sim.OrderTribalAttack(attacker,victim),"rivals cannot fight each other");
        bool pushed=false, exchanged=false;
        for(int t=0;t<500 && victim.IsAlive;t++)
        {
            sim.Tick();
            pushed |= victim.GroundShoved || victim.CombatAction==CombatAction.Pushed;
            exchanged |= victim.AttackTarget==attacker;
        }
        Check(pushed && exchanged && !victim.IsAlive && attacker.IsAlive && !attacker.HasAttackOrder &&
            attacker.AttackTarget==null && !attacker.InCombat && sim.LivingEnemies==1,"melee pursuit, defense or death cleanup");
    }
}
