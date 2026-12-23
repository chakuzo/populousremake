using System;
using System.Linq;
using PopulousRemake;

internal static class TribalMeleeChecks
{
    internal static void CheckCliffDuels(string map)
    {
        foreach (var (x,z,dx,dz,cliff) in new[]{(31,30,1,0,false),(29,56,1,0,true),(14,51,0,-1,true)})
        {
            InfernoChecks.LoadMatch(map,out var land);
            var sim=IslandSimulation.CreateFourTribeMatch(land,8,8,new[]{(8f,9f)},new[]{
                (Tribe.Dakini,UnitRole.Warrior,x,z),(Tribe.Matak,UnitRole.Shaman,x,z)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var attacker=sim.Enemies[0];
            var shaman=sim.Enemies[1];
            shaman.X+=dx*192/512f;
            shaman.Z+=dz*192/512f;
            float startX=shaman.X,startZ=shaman.Z;
            int life=shaman.Life;
            Check(sim.OrderTribalAttack(attacker,shaman),"cliff attack order rejected");
            int released=-1,landed=-1,slide=0;
            for (int i=0;i<40;i++)
            {
                sim.Tick();
                if (released<0 && (shaman.IsAirborne || shaman.GroundShoved))
                {
                    released=sim.TickNumber;
                    Check(shaman.AirDraw==424 && shaman.IsAirborne==cliff,"first recoil pose or grounded state");
                    if (!cliff)
                    {
                        float travelX=shaman.X-startX,travelZ=shaman.Z-startZ;
                        float distance=MathF.Sqrt(travelX*travelX+travelZ*travelZ);
                        Check(travelX*shaman.FacingX+travelZ*shaman.FacingZ<-.75f*distance &&
                        attacker.ContactTurn==released,
                            "grounded Shaman did not recoil facing the Warrior on the contact turn");
                    }
                    continue;
                }
                if (released<0) continue;
                if (shaman.IsAirborne) Check(shaman.AirDraw==488,"falling Shaman draw");
                if (shaman.GroundContactTurn==sim.TickNumber && landed<0)
                {
                    landed=sim.TickNumber;
                    Check(shaman.AirDraw==488 && shaman.Life==life && shaman.LandingDamage==700,
                        "cliff touchdown pose or premature fall damage");
                    continue;
                }
                if (shaman.GroundShoved)
                {
                    if (shaman.AirDraw==584) slide++;
                    if (landed>=0) Check(shaman.Life==life-700,"life changed while sliding after the hard landing");
                }
                else if (!shaman.IsAirborne) break;
            }
            Check(released>=0 && (!cliff || slide>0) && (landed>=0)==cliff,"incomplete ordered shove on authored terrain");
        }
        // A longer interval changes which fighter shoves next. Sample the
        // same seed range as the exchange tests without fixing the winner.
        // The opening platform of the previous Shaman changes the slope.
        // Run every seed on an untouched copy of the original cliff.
        int falls=Enumerable.Range(4752,12).Count(seed=>
        {
            InfernoChecks.LoadMatch(map,out var fresh);
            return CheckLaterCliff(fresh,seed);
        });
        Console.WriteLine($"Sustained duels with a hard landing at (29,56): {falls} of 12.");
        Check(falls>0,"no later shove over the authored Inferno cliff at (29,56)");
        InfernoChecks.LoadMatch(map,out var slopes);
        CheckFailedSlopeOrders(slopes);
        Console.WriteLine("Warrior shoves on the Inferno plain and two cliffs passed release, falling, landing, slide and life checks.");
    }

    private static void CheckFailedSlopeOrders(IPlayfield land)
    {
        foreach (var (x,z,gx,gz,attack) in new[]{
            (34,87,33,87,false),(18,89,19,88,false),(34,87,33,87,true),(18,89,19,88,true),
            (51,121,50,121,false),(28,104,28,103,false),(126,58,125,58,false),(31,35,32,35,false)})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(land,31,30,new[]{(31f,31f)},new[]{
                (Tribe.Dakini,UnitRole.Warrior,47,9),(Tribe.Chumara,UnitRole.Shaman,64,99),
                (Tribe.Dakini,UnitRole.Brave,12,50),(Tribe.Chumara,UnitRole.Brave,13,51)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            for (int i=0;i<61;i++) sim.Tick();
            var walker=attack ? sim.Enemies[0] : sim.Braves[0];
            var opponent=sim.Enemies[1];
            walker.Stop();
            walker.X=x;walker.Z=z;walker.FacingX=0;walker.FacingZ=1;
            if (attack) { opponent.X=gx;opponent.Z=gz; }
            Check((GridRoutes.Find(land,x,z,gx,gz)==null)==(x!=31),$"original root navigation query at {x},{z}");
            Check(attack ? sim.OrderTribalAttack(walker,opponent) : sim.OrderMove(walker,gx,gz),$"order at {x},{z}");
            int startLife=walker.Life, lifeOnDrowning=0;
            int firstSlip=-1,firstTumble=-1,drowned=-1,arrived=-1,firstFight=-1,waterSkid=0;
            for (int t=1;t<=65;t++)
            {
                sim.Tick();
                if (walker.GroundShoved && firstSlip<0) firstSlip=t;
                if (walker.IsAirborne && walker.AirDraw==152 && firstTumble<0) firstTumble=t;
                if (walker.IsDrowning && drowned<0) { drowned=t;lifeOnDrowning=walker.Life; }
                if (walker.GroundShoved && TerrainSurface.SpellAltitude(land,walker.X,walker.Z)==land.WaterHeight) waterSkid++;
                if (!walker.HasDestination && Math.Abs(walker.X-gx)<.05f && Math.Abs(walker.Z-gz)<.05f && arrived<0) arrived=t;
                if (walker.TribalFight?.Formed==true && firstFight<0) firstFight=t;
            }
            if (x==31) Check(firstSlip<0 && arrived>0,"ordinary dry order did not remain on the ground");
            else if (attack) Check(firstFight>0 && firstFight<60,$"Warrior could not close on the Shaman at {x},{z}");
            else
            {
                Check(firstSlip==3 && firstTumble==5,$"failed route footing and tumble at {x},{z}: {firstSlip}/{firstTumble}");
                if (x==28) Check(drowned==10 && waterSkid==2,$"open-water landing {drowned}, {waterSkid} skids");
                else if (x==126) Check(drowned==12 && lifeOnDrowning==startLife-700,$"hard water landing {drowned}, life {startLife} to {lifeOnDrowning}");
                else if (x==51) Check(drowned<0 && waterSkid>=2 && walker.IsAlive && walker.X<x-2,"wet shore skid lost its surviving walker");
                else Check(arrived>=15 && arrived<42 && drowned<0,$"failed order did not reach {gx},{gz} after sliding: {arrived}");
            }
        }
    }

    private static bool CheckLaterCliff(IPlayfield land,int seed)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(land,8,8,new[]{(8f,9f)},new[]{
            (Tribe.Dakini,UnitRole.Warrior,29,56),(Tribe.Chumara,UnitRole.Warrior,29,56)},seed);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var first=sim.Enemies[0];var second=sim.Enemies[1];
        first.X-=.125f;
        second.X+=.25f;
        sim.OrderTribalAttack(first,second);
        // Start in a regular exchange at the lip. The opening shove on
        // its own would already take the first defender over this edge.
        first.OpeningPush=false;
        SimUnit thrown=null;
        int touchdown=-1;
        // Sample the same number of attack cycles on the slower clock.
        while (sim.TickNumber<240)
        {
            first.Life=first.MaxLife;second.Life=second.MaxLife;
            sim.Tick();
            if (thrown==null)
            {
                if (first.IsAirborne && first.AirDraw==112) thrown=first;
                else if (second.IsAirborne && second.AirDraw==112) thrown=second;
            }
            if (thrown==null) continue;
            if (thrown.GroundContactTurn==sim.TickNumber && thrown.LandingDamage==700)
            {
                Check(thrown.AirDraw==152,"later airborne shove lost the original falling draw");
                touchdown=sim.TickNumber;
            }
            else if (touchdown>=0 && sim.TickNumber==touchdown+1)
            {
                Check(thrown.Life==thrown.MaxLife-700,"later shove failed to apply hard landing");
                return true;
            }
            else if (!thrown.IsAirborne && touchdown<0) thrown=null;
        }
        return false;
    }

    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException("Tribal melee: " + message);
    }
    private static Program.Field Field(int grade=0)
    {
        var field = new Program.Field(48);
        for (int z=0; z<48; z++)
        for (int x=0; x<48; x++) field.SetHeight(x,z,Math.Max(200,Math.Min(1650,1000-grade*(x-16))));
        return field;
    }
    internal static void Run()
    {
        CrossingOpeningShoves();
        CheckExchangedBlows();
        CheckSustainedShoves();
        CheckGroupFightLoss();
        CancelledOpening();
        ExistingPairKeepsOpponent();
        CheckIdleShamans();
        AttackedBesideRoof();
        foreach (var (first,second) in new[]{(Tribe.Blue,Tribe.Dakini),(Tribe.Dakini,Tribe.Chumara),
            (Tribe.Chumara,Tribe.Matak),(Tribe.Matak,Tribe.Blue)})
        {
            var rivals=new System.Collections.Generic.List<(Tribe,UnitRole,int,int)>();
            // Every test has an independent, distant real Shaman and tribe.
            rivals.Add((Tribe.Dakini,UnitRole.Shaman,37,37));
            if (first!=Tribe.Blue) rivals.Add((first,UnitRole.Warrior,15,16));
            if (second!=Tribe.Blue) rivals.Add((second,UnitRole.Brave,17,16));
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),4,4,new[]{(4f,5f)},rivals,4752);
            var attacker=first==Tribe.Blue ? sim.AddSettlementBrave(first,15,16) : sim.Enemies.Single(u=>u.Role==UnitRole.Warrior);
            var defender=second==Tribe.Blue ? sim.AddSettlementBrave(second,17,16) : sim.Enemies.Single(u=>u.Role==UnitRole.Brave);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            int contact=-1,firstDamage=-1,completedBlows=0;
            sim.CombatActionFinished+=(person,action)=>
            {
                Check(person.DrawnAction(sim.TickNumber)==action,"completed blow lost its last drawing");
                completedBlows++;
            };
            for(int turn=1;turn<=60;turn++)
            {
                sim.Tick();
                if (contact<0 && (attacker.InCombat || defender.InCombat)) contact=turn;
                if (firstDamage<0 && (attacker.Life<attacker.MaxLife || defender.Life<defender.MaxLife)) firstDamage=turn;
            }
            Check(contact>=2 && contact<20 && firstDamage>contact,"idle opposing tribes failed to meet and exchange blows");
            Check(completedBlows>0,"no completed attack to measure");
        }
        var covert=IslandSimulation.CreateFourTribeMatch(Field(),4,4,new[]{(16f,16f)},
            new[]{(Tribe.Dakini,UnitRole.Spy,16,16),(Tribe.Chumara,UnitRole.Warrior,17,16)},4752);
        covert.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        covert.Enemies[0].DisguiseTribe=Tribe.Blue;
        covert.Enemies[1].IsInvisible=true;
        for(int i=0;i<24;i++)covert.Tick();
        Check(!covert.Brave.HasAttackOrder && covert.Brave.Life==covert.Brave.MaxLife,"bystander detected hidden or disguised targets");

        foreach(int grade in new[]{0,40,80,120,160,200})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(grade),4,4,new[]{(5f,4f)},new[]{
                (Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Chumara,UnitRole.Shaman,16,16)},4752);
            var fighter=sim.Enemies[0];var target=sim.Enemies[1];
            target.X+=.375f;Check(sim.OrderTribalAttack(fighter,target),"slope encounter order");
            int groundSamples=0;float lastX=target.X,previousStep=0,maxX=target.X;
            bool acceleration=false,travelled=false;
            for(int t=0;t<26;t++)
            {
                sim.Tick();
                float step=(target.X-lastX)*512;lastX=target.X;maxX=Math.Max(maxX,target.X);
                if(target.GroundShoved && step>0)
                {
                    if(groundSamples>0 && previousStep<191 && step<191 &&
                        Math.Abs(step-previousStep-(grade*3/8-28))<1) acceleration=true;
                    if(step>=191 && step<=193)travelled=true;
                    previousStep=step;groundSamples++;
                }
            }
            Check(groundSamples>=1 && (grade<80 || acceleration || travelled),"slope failed to produce native ground acceleration");
            if(grade==0) Check(maxX<18,"level ground slipped too far");
            if(grade>=120) Check(maxX>19,"sustained downhill recoil missing for grade "+grade);
        }
        CheckOutnumbered();
        CheckReinforcedDefenders();
        CheckIndependentDuels();
        CheckMarchEncounters();
        CheckMarchingFirewarrior();
        CheckSpecialists();
        CheckMixedAttackers();
        CheckInterruptedSlide();
        Console.WriteLine("Four-tribe melee passed spontaneous contact, covert bystanders, six terrain gradients, three-on-one spacing, specialist exchanges and independent mixed-tribe duels.");
    }

    private static void CheckExchangedBlows()
    {
        var observed=new System.Collections.Generic.HashSet<CombatAction>();
        int resolved=0,returns=0,unanswered=0;
        for (int seed=4752;seed<4764;seed++)
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),4,4,new[]{(4f,5f)},new[]{
                (Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Chumara,UnitRole.Brave,16,16)},seed);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var first=sim.Enemies[0];var second=sim.Enemies[1];
            second.X+=.375f;
            Check(sim.OrderTribalAttack(first,second),"reciprocal damage approach");
            int firstTook=0,secondTook=0;
            sim.MeleeStrike+=(striker,victim,amount,counter)=>
            {
                Check(counter==0 && striker.ContactTurn==sim.TickNumber && striker.StrikeDue==sim.TickNumber &&
                    striker.ContactDelay is >=3 and <=5,"damage outside a committed contact");
                if (striker.OpeningSwing)
                {
                    Check(amount==0 && striker.CombatAction==CombatAction.Push,"opening shove caused instant damage");
                    return;
                }
                Check(amount>0 && striker.AttackTarget==victim,"unearned damage");
                observed.Add(striker.CombatAction);
                if (victim==first) firstTook+=amount;
                else secondTook+=amount;
            };
            for (int t=1;t<=180;t++)
            {
                bool fatal=t>=116 && first.TribalFight?.Formed==true;
                first.Life=fatal ? 12 : first.MaxLife*2/3;
                second.Life=fatal ? 12 : second.MaxLife/2;
                int firstLife=first.Life,secondLife=second.Life;
                firstTook=secondTook=0;
                sim.Tick();
                if (!first.IsAlive || !second.IsAlive)
                {
                    Check(fatal && first.IsAlive!=second.IsAlive,"a defeated fighter still hit back");
                    foreach (var p in new[]{first,second})
                        Check(sim.LevelCount(p.Tribe,LevelStat.FightsWon)==(p.IsAlive ? 1 : 0) &&
                            sim.LevelCount(p.Tribe,LevelStat.FightsLost)==(p.IsAlive ? 0 : 1),
                            "fatal exchange reported the wrong winner or loss");
                    resolved++;
                    break;
                }
                if ((t&7)==0 && first.TribalFight==null) continue;
                Check(firstLife-first.Life==firstTook && secondLife-second.Life==secondTook,
                    $"life changed without a corresponding hit at turn {t}");
                if(firstTook>0) returns++;
                if((firstTook>0)!=(secondTook>0)) unanswered++;
            }
        }
        Check(observed.Count==3 && returns>0 && unanswered>0 && resolved==12,
            $"exchanges missed a move, an independent counter or a result ({observed.Count}, {returns}, {unanswered}, {resolved})");
    }

    private static void CheckSustainedShoves()
    {
        bool shaman=false,warrior=false,lateral=false,leads=false,replies=false;
        for (int seed=4752;seed<4762;seed++)
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),4,4,new[]{(4f,5f)},new[]{
                (Tribe.Matak,UnitRole.Warrior,16,16),
                (Tribe.Chumara,seed%2==0 ? UnitRole.Shaman : UnitRole.Warrior,16,16)},seed);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var first=sim.Enemies[0];var second=sim.Enemies[1];second.X+=.375f;
            sim.OrderTribalAttack(first,second);
            for (int i=0;i<240;i++)
            {
                foreach(var p in sim.Enemies) p.Life=p.MaxLife;
                float ax=first.X,az=first.Z,bx=second.X,bz=second.Z;
                sim.Tick();
                foreach (var striker in sim.Enemies)
                {
                    var victim=striker==first ? second : first;
                    if (victim.CombatAction==CombatAction.Pushed && victim.CombatActionTurn==sim.TickNumber)
                        Check(striker.ContactTurn==sim.TickNumber && striker.LastSwing==CombatAction.Push,
                            "fighter recoiled without contact");
                    if(striker.ContactTurn!=sim.TickNumber || striker.OpeningSwing || striker.LastSwing!=CombatAction.Push) continue;
                    float dx=(victim.X-(victim==first ? ax : bx))*512;
                    float dz=(victim.Z-(victim==first ? az : bz))*512;
                    float forward=dx*striker.FacingX+dz*striker.FacingZ;
                    float across=Math.Abs(dx*striker.FacingZ-dz*striker.FacingX);
                    Check(victim.GroundShoved && !victim.IsAirborne && forward>40 && forward<=116 && across<32,
                        $"invalid recoil of {victim.Role} at {sim.TickNumber}, forward {forward}, lateral {across}");
                    shaman|=victim.Role==UnitRole.Shaman;
                    warrior|=victim.Role==UnitRole.Warrior;
                    leads|=striker==first;
                    replies|=striker==second;
                    lateral|=across>5;
                }
            }
        }
        Check(shaman && warrior && lateral && leads && replies,"missed a role, return shove or lateral recoil");
    }

    private static void CheckGroupFightLoss()
    {
        bool single=false,mutual=false,ongoing=false;
        for (int seed=0;seed<24 && !(single && mutual && ongoing);seed++)
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),4,4,new[]{(4f,5f)},new[]{
                (Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Chumara,UnitRole.Warrior,16,16),
                (Tribe.Dakini,UnitRole.Warrior,16,16)},seed);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var first=sim.Enemies[0];var center=sim.Enemies[1];var third=sim.Enemies[2];
            first.X-=.375f;third.X+=.375f;
            sim.OrderTribalAttack(first,center);sim.OrderTribalAttack(third,center);
            for (int t=0;t<130;t++)
            {
                bool grouped=center.TribalFight?.Formed==true && center.TribalFight==first.TribalFight &&
                    center.TribalFight==third.TribalFight && sim.Enemies.All(p=>p.InCombat);
                foreach (var p in sim.Enemies) p.Life=grouped ? 12 : p.MaxLife;
                sim.Tick();
                int fallen=(first.IsAlive ? 0 : 1)+(third.IsAlive ? 0 : 1);
                if (center.IsAlive && fallen==0) continue;
                Check(sim.LevelCount(Tribe.Dakini,LevelStat.FightsWon)==(center.IsAlive ? 0 : 1) &&
                    sim.LevelCount(Tribe.Chumara,LevelStat.FightsWon)==(fallen==2 && center.IsAlive ? 1 : 0) &&
                    sim.LevelCount(Tribe.Dakini,LevelStat.FightsLost)==fallen &&
                    sim.LevelCount(Tribe.Chumara,LevelStat.FightsLost)==(center.IsAlive ? 0 : 1),
                    $"group {seed}/{t}, centre {center.IsAlive}, attackers lost {fallen}, wins " +
                    $"{sim.LevelCount(Tribe.Dakini,LevelStat.FightsWon)}/{sim.LevelCount(Tribe.Chumara,LevelStat.FightsWon)}, " +
                    $"losses {sim.LevelCount(Tribe.Dakini,LevelStat.FightsLost)}/{sim.LevelCount(Tribe.Chumara,LevelStat.FightsLost)}");
                single|=!center.IsAlive && fallen==0;
                mutual|=!center.IsAlive && fallen==1;
                ongoing|=center.IsAlive && fallen==1;
                break;
            }
        }
        Check(single && mutual && ongoing,"three-person encounters missed a measured fight result");
    }

    private static void CrossingOpeningShoves()
    {
        foreach (var defenderRole in new[]{UnitRole.Warrior,UnitRole.Brave,UnitRole.Spy})
        for(int seed=4752;seed<4760;seed++)
        {
            var world=Field();
            var sim=IslandSimulation.CreateFourTribeMatch(world,5,5,new[]{(5f,6f)},new[]{
                (Tribe.Dakini,defenderRole,16,16),(Tribe.Dakini,UnitRole.Shaman,34,35),
                (Tribe.Chumara,UnitRole.Warrior,15,16),(Tribe.Chumara,UnitRole.Warrior,17,16)},seed);
            var center=sim.Enemies[0];
            var attackers=sim.Enemies.Where(p=>p.Tribe==Tribe.Chumara).ToArray();
            var first=sim.ChangeFollowerTribe(attackers[0],Tribe.Blue);
            var second=sim.ChangeFollowerTribe(attackers[1],Tribe.Blue);
            first.X=center.X-.375f;
            second.X=center.X+.375f;
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            Check(sim.Orders.OrderAttack(first,center) && sim.Orders.OrderAttack(second,center),"two ordinary attack orders");
            int firstPush=-1,recoil=-1,releaseFrames=0,shoveFrames=0;
            bool flanked=false;
            for (int t=1;t<=100;t++)
            {
                foreach(var unit in new[]{first,second,center}) unit.Life=unit.MaxLife;
                sim.Tick();
                if (t<=6) Check(center.Life==center.MaxLife && first.Life==first.MaxLife && second.Life==second.MaxLife,
                    "ordinary attack damage during the opening shove");
                if (firstPush<0 && first.CombatAction==CombatAction.Push) firstPush=t;
                if (first.ShowingOpeningShove(t)) shoveFrames++;
                if (recoil<0 && center.GroundShoved) recoil=t;
                if (center.GroundShoved && center.AirDraw==128) releaseFrames++;
                Check(!second.ShowingOpeningShove(t),"second arrival duplicated the opening launch");
                if (second.ContactTurn==t) flanked=true;
            }
            Check(firstPush>=0 && recoil==firstPush+4 && releaseFrames==1,"opening contact did not launch exactly once");
            Check(shoveFrames==10 && flanked,$"{defenderRole} lost the shove or the second fighter {shoveFrames}/{flanked}");
        }
    }

    private static void CancelledOpening()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Field(),5,5,new[]{(5f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Chumara,UnitRole.Warrior,15,16)},4752);
        var defender=sim.Enemies[0];
        var attacker=sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue);
        attacker.X=defender.X-.375f;
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        Check(sim.Orders.OrderAttack(attacker,defender),"axial Warrior order");
        while (attacker.SwingTarget==null && sim.TickNumber<10) sim.Tick();
        Check(attacker.SwingTarget==defender && attacker.ShowingOpeningShove(sim.TickNumber),"opening never started");
        sim.DamagePerson(attacker,attacker.Life);
        for(int i=0;i<12;i++)
        {
            sim.Tick();
            Check(!defender.GroundShoved && !defender.IsAirborne && attacker.ContactTurn<0 &&
                defender.Life==defender.MaxLife,"interrupted windup still hit");
        }
    }

    private static void ExistingPairKeepsOpponent()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Field(),5,5,new[]{(5f,6f)},new[]{
            (Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Chumara,UnitRole.Warrior,15,16),
            (Tribe.Chumara,UnitRole.Warrior,17,16)},4752);
        var opposing=sim.Enemies.Where(p=>p.Tribe==Tribe.Chumara).ToArray();
        var third=sim.ChangeFollowerTribe(opposing[0],Tribe.Blue);
        var chosen=sim.ChangeFollowerTribe(opposing[1],Tribe.Blue);
        var center=sim.Enemies[0];
        third.X=center.X-.375f;
        chosen.X=center.X+.375f;
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        Check(sim.OrderTribalAttack(center,chosen) && sim.Orders.OrderAttack(chosen,center) &&
              sim.Orders.OrderAttack(third,center),"mutually ordered pair with third attacker");
        for (int i=0;i<6;i++)
        {
            sim.Tick();
            Check(center.AttackTarget==chosen && chosen.AttackTarget==center && !third.GroundShoved,
                "third person redirected the opening of an already ordered duel");
        }
    }

    private static void CheckIdleShamans()
    {
        foreach (var role in new[]{UnitRole.Shaman,UnitRole.Spy})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),16,16,new[]{(4f,6f)},
                new[]{(Tribe.Dakini,role,16,16)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var other=sim.Enemies[0];
            other.X+=160f/512;
            for (int i=0;i<64;i++) sim.Tick();
            Check(!sim.Shaman.HasAttackOrder && !other.HasAttackOrder && other.Life==other.MaxLife &&
                sim.Shaman.Life==sim.Shaman.MaxLife,"a Shaman or Spy began an unordered duel");
        }
        var approach=IslandSimulation.CreateFourTribeMatch(Field(),16,16,new[]{(4f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,19,16)},4752);
        approach.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var shaman=approach.Shaman;var attacker=approach.Enemies[0];
        Check(approach.OrderTribalAttack(attacker,shaman),"incoming Brave refused a melee order");
        bool engaged=false;
        for (int i=0;i<45;i++)
        {
            approach.Tick();
            if (shaman.TribalFight!=null || shaman.GroundShoved || shaman.IsAirborne) {engaged=true;break;}
            Check(shaman.X==16 && shaman.Z==16,"idle Shaman marched out to meet the Brave");
        }
        Check(engaged,"the arriving Brave failed to engage the stationary Shaman");
    }

    private static void AttackedBesideRoof()
    {
        for (int seed=4752;seed<4760;seed++)
        {
            var world=Field();
            var sim=IslandSimulation.CreateFourTribeMatch(world,5,5,new[]{(5f,6f)},new[]{
                (Tribe.Chumara,UnitRole.Warrior,20,17),(Tribe.Dakini,UnitRole.Warrior,39,40),
                (Tribe.Dakini,UnitRole.Warrior,40,40),(Tribe.Dakini,UnitRole.Shaman,38,39)},seed);
            var raider=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var defenders=sim.Enemies.Where(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior).ToArray();
            var site=sim.PlaceSettlementPlan(Tribe.Dakini,1,20,20,0);
            // Keep the test house vacant until these two defenders are introduced.
            // A below-capacity village can give birth and intercept the attacker earlier.
            for (int i=0;i<6;i++) sim.AddSettlementBrave(Tribe.Dakini,40+i,38);
            var hut=site.Construction;
            hut.Stage=4; hut.Wood=hut.RequiredWood;
            world.Buildings.SetOccupied(20,20,hut.ApproachX,hut.ApproachZ,true,1,0);
            sim.Tick();
            Check(sim.OrderBuildingAttack(raider,site.Walls),"ordinary attack on an empty house");
            for (int i=0;i<100 && !raider.HittingBuilding;i++) sim.Tick();
            Check(raider.HittingBuilding && raider.BuildingTarget==site.Walls,$"raider did not reach roof at seed {seed}, position {raider.X},{raider.Z}, goal {raider.GoalX},{raider.GoalZ}, walking {raider.IsMoving}, attack order {raider.BuildingTarget==site.Walls}");
            defenders[0].X=raider.X-.375f; defenders[1].X=raider.X+.375f;
            foreach(var p in defenders) p.Z=raider.Z;
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            Check(defenders.All(p=>sim.OrderTribalAttack(p,raider)),"two people defending their house");
            for (int i=0;i<60;i++) sim.Tick();
            Check(raider.Life<raider.MaxLife || defenders.Any(p=>p.Life<p.MaxLife),"roof encounter never progressed to combat");
        }
    }

    private static void CheckInterruptedSlide()
    {
        var sim = IslandSimulation.CreateFourTribeMatch(Field(), 16, 16, new[] { (4f, 4f) },
            new[] { (Tribe.Dakini, UnitRole.Warrior, 16, 16), (Tribe.Dakini, UnitRole.Firewarrior, 16, 17) }, 4752);
        var shaman = sim.Shaman;
        shaman.X += .375f;
        sim.OrderTribalAttack(sim.Enemies[0], shaman);
        // Release the shot one turn before the committed shove connects.
        // The projectile then arrives during the actual slide.
        while (sim.TickNumber<30 && (sim.Enemies[0].SwingTarget==null ||
            sim.Enemies[0].StrikeDue!=sim.TickNumber+1)) sim.Tick();
        Check(!shaman.GroundShoved && !shaman.IsAirborne && sim.Enemies[0].SwingTarget==shaman,
            "Warrior released the Shaman before contact");
        Check(sim.OrderFirewarriorAttack(sim.Enemies[1], shaman), "Firewarrior refused the sliding Shaman");
        int interruptTurn = -1;
        sim.FirewarriorHit += person =>
        {
            if (person == shaman && shaman.GroundShoved && interruptTurn < 0) interruptTurn = sim.TickNumber;
        };
        // A volley can carry the previous shove into a short skid after touchdown.
        while (sim.TickNumber < 90 && (interruptTurn < 0 || shaman.IsAirborne || shaman.GroundShoved)) sim.Tick();
        Check(interruptTurn > 0 && shaman.IsAlive && !shaman.GroundShoved && !shaman.IsAirborne,
            "Firewarrior hit during a Warrior's shove left the Shaman stuck after landing");
        float x = shaman.X, z = shaman.Z;
        Check(sim.Orders.OrderMove(shaman, 24, 16), "surviving Shaman refused a ground order");
        for (int i = 0; i < 7; i++) sim.Tick();
        Check(Math.Abs(shaman.X - x) + Math.Abs(shaman.Z - z) > .5f, "Shaman did not walk after the interrupted slide");
    }

    private static void CheckSpecialists()
    {
        IslandSimulation Pair(UnitRole specialist,float distance)
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Field(),3,3,new[]{(4f,3f)},
                new[]{(Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Matak,specialist,16,16)},4752);
            sim.Enemies[1].X+=distance;
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            return sim;
        }
        foreach (var role in new[]{UnitRole.Preacher,UnitRole.Firewarrior,UnitRole.Spy})
        {
            var sim=Pair(role,.375f);var warrior=sim.Enemies[0];var defender=sim.Enemies[1];
            Check(sim.OrderTribalAttack(warrior,defender),"specialist contact order");
            int shots=0;bool engaged=false,hitBack=false;
            sim.FirewarriorFired+=unit=>shots++;
            for(int turn=1;turn<=80;turn++)
            {
                sim.Tick();
                engaged |= defender.TribalFight!=null && defender.TribalFight==warrior.TribalFight;
                hitBack |= warrior.Life<warrior.MaxLife;
                warrior.Life=warrior.MaxLife; defender.Life=defender.MaxLife;
            }
            if(role==UnitRole.Preacher)
            {
                Check(warrior.ListeningTo==defender && !engaged && !hitBack && shots==0,
                    "ordered attacker broke through a close sermon");
                continue;
            }
            Check(engaged && hitBack && shots==0,"close "+role+" failed to exchange melee hits");
            Check(warrior.ListeningTo==null,"ordered touch assault turned into a sermon");
        }
        var near=Pair(UnitRole.Preacher,.375f);
        for(int t=0;t<20;t++) near.Tick();
        Check(near.Enemies[0].ListeningTo==near.Enemies[1] && near.Enemies[0].TribalFight==null,
            "idle Warrior attacked instead of listening to the neighboring Preacher");
        var mid=Pair(UnitRole.Firewarrior,5.8f);
        Check(mid.OrderTribalAttack(mid.Enemies[0],mid.Enemies[1]),"ordered advance into volley range");
        int firstShot=0,firstFight=0,lastShot=0;
        mid.FirewarriorFired+=p=>{if(firstShot==0)firstShot=mid.TickNumber;lastShot=mid.TickNumber;};
        for (int t=0;t<85;t++)
        {
            mid.Tick(); if(firstFight==0 && mid.Enemies[1].DefendingMelee) firstFight=mid.TickNumber;
            foreach(var p in mid.Enemies)p.Life=p.MaxLife;
        }
        Check(firstShot>0 && firstFight>firstShot && lastShot<firstFight,
            "Firewarrior volley/contact/last volley "+firstShot+"/"+firstFight+"/"+lastShot);
        var far=Pair(UnitRole.Firewarrior,4);int fired=0;far.FirewarriorFired+=p=>fired++;
        for (int t=0;t<12;t++) far.Tick();
        Check(fired>0,"idle Firewarrior failed to see a four-cell target");
    }

    private static void CheckOutnumbered()
    {
        var actors=Enumerable.Repeat((Tribe.Dakini,UnitRole.Warrior,16,16),6)
            .Append((Tribe.Matak,UnitRole.Shaman,16,16)).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(Field(),3,3,new[]{(4f,3f)},actors,4752);
        var target=sim.Enemies[6];
        var raw=new[]{(-192,0),(192,0),(0,192),(0,-192),(-228,186),(228,-186)};
        for(int i=0;i<6;i++)
        {
            sim.Enemies[i].X+=raw[i].Item1/512f;sim.Enemies[i].Z+=raw[i].Item2/512f;
            Check(sim.OrderTribalAttack(sim.Enemies[i],target),"crowd order");
        }
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        int largest=0,fullBefore=-1; bool triangle=false,flung=false,rejoined=false;
        SimUnit pushed=null;
        for(int turn=1;turn<=320;turn++)
        {
            sim.Tick(); foreach(var actor in sim.Enemies)actor.Life=actor.MaxLife;
            var fight=target.TribalFight;
            if(fight==null)continue;
            int count=fight.Attackers.Count+fight.Defenders.Count;
            largest=Math.Max(largest,count);
            if(count>2 && fullBefore<0)fullBefore=turn;
            if(fight.Attackers.Count!=3)continue;
            var members=fight.Attackers;
            static float Distance(SimUnit a,SimUnit b)=>MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z))*512;
            foreach(var member in members)
                if (member.GroundShoved && Distance(member,target)>200) { pushed=member;flung=true; }
            if (pushed!=null && !pushed.GroundShoved && !pushed.IsAirborne && Math.Abs(Distance(pushed,target)-180)<5) rejoined=true;
            if (members.All(p=>Math.Abs(Distance(p,target)-180)<5) &&
                Distance(members[0],members[1])>300 && Distance(members[1],members[2])>300 &&
                Distance(members[0],members[2])>300) triangle=true;
        }
        Check(flung && rejoined,"outnumbered Shaman did not shove a Warrior out of his slot and regain contact");
        Check(largest==4 && fullBefore>=7 && triangle,"six ordered Warriors did not wait and occupy the three 180-unit slots");
        Check(sim.Enemies.Take(6).Count(p=>p.TribalFight!=null)==3,"surplus Warriors joined the fight");
        target.TribalFight.Leave(target);
        Check(sim.Enemies.Take(6).All(p=>!p.InCombat),"detached fighters retained an active strike after the defender left");
        sim.DamagePerson(target,target.Life);
        Check(sim.Enemies.Take(6).All(p=>p.TribalFight==null && p.AttackTarget!=target),"dead fight retained a member");
    }

    private static void CheckMixedAttackers()
    {
        var actors = new[]{Tribe.Dakini,Tribe.Dakini,Tribe.Chumara,Tribe.Chumara,Tribe.Matak};
        var sim=IslandSimulation.CreateFourTribeMatch(Field(),16,16,new[]{(3f,3f)},
            actors.Select(t=>(t,UnitRole.Warrior,16,16)).ToArray(),4752);
        var offsets=new[]{(-192,0),(-310,160),(200,0),(253,180),(-40,190)};
        for(int i=0;i<offsets.Length;i++)
        {
            var p=sim.Enemies[i];p.X+=offsets[i].Item1/512f;p.Z+=offsets[i].Item2/512f;
            Check(sim.OrderTribalAttack(p,sim.Shaman),"mixed orders");
        }
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        bool split=false;
        for(int turn=0;turn<110;turn++)
        {
            sim.Tick();sim.Shaman.Life=sim.Shaman.MaxLife;
            foreach(var p in sim.Enemies)p.Life=p.MaxLife;
            var fights=sim.Enemies.Select(p=>p.TribalFight).Where(g=>g!=null).Distinct().ToArray();
            if(fights.Length==3 && fights.All(g=>g.Attackers.Count==1 && g.Defenders.Count==1))split=true;
        }
        Check(split,"three rival tribes queued indefinitely behind a single fight");
    }

    private static void CheckReinforcedDefenders()
    {
        foreach (bool reinforcedAttackers in new[] { false, true })
        {
            var sim = IslandSimulation.CreateFourTribeMatch(Field(),16,16,new[] { (16f,15.8f) },
                Enumerable.Repeat((Tribe.Dakini,UnitRole.Brave,17,16),4).ToArray(),4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var shaman = sim.Shaman;
            var rivals = sim.Enemies;
            var fight = new TribalFight(shaman,rivals[0]) { Formed=true, Angle=-Math.PI/2 };
            // Reproduce the occupied seats after the first melee and its shove have ended.
            shaman.AttackTarget=rivals[0]; shaman.HasAttackOrder=true;
            for (int i=0; i<rivals.Count; i++)
            {
                var rival=rivals[i];
                rival.X=16.75f; rival.Z=16+(i-1)*.14f;
                rival.AttackTarget=shaman; rival.HasAttackOrder=true;
                if (i==1 || i==2) { fight.Defenders.Add(rival); rival.TribalFight=fight; }
            }
            if (reinforcedAttackers)
            {
                fight.Attackers.Add(sim.Brave); sim.Brave.TribalFight=fight;
                sim.Brave.AttackTarget=rivals[1]; sim.Brave.HasAttackOrder=true;
            }
            else sim.Brave.X=sim.Brave.Z=3;
            bool hit=false, wounded=false, waiting=false;
            for (int t=0;t<48;t++)
            {
                sim.Tick();
                hit |= shaman.Life < shaman.MaxLife;
                wounded |= rivals.Take(3).Any(p=>p.Life < p.MaxLife);
                waiting |= rivals[3].TribalFight==null && rivals[3].HasAttackOrder;
            }
            Check(hit && wounded && waiting, "reinforced defenders or their opponents stalled outside striking distance");
        }
    }

    private static void CheckMarchingFirewarrior()
    {
        foreach (var (height,offset,expectShot) in new[]{(127,1,true),(127,2,false),(128,2,true),(639,2,true),(639,3,false),(640,3,true),(640,4,false),(1600,4,false)})
        {
            var field=Field();
            for(int z=0;z<field.Size;z++)
            for(int x=0;x<field.Size;x++) field.SetHeight(x,z,height);
            var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(4f,5f)},
                new[]{(Tribe.Dakini,UnitRole.Firewarrior,10,16),(Tribe.Matak,UnitRole.Spy,10,16+offset)},4752);
            var gunner=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var other=sim.Enemies.First(p=>p.Tribe==Tribe.Matak);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            Check(sim.Orders.OrderGroundMove(gunner,30,16),"gunner march");
            other.GoalX=30;other.GoalZ=16+offset;other.HasDestination=true;other.Plan(field,0);
            int first=-1,second=-1;
            float releaseX=0;
            for(int i=0;i<50;i++)
            {
                other.X=gunner.X;
                other.Z=16+offset;
                other.Life=other.MaxLife;
                sim.Tick();
                int t=sim.TickNumber;
                if (gunner.FirewarriorReleaseTurn==t)
                {
                    Check(gunner.GoalX==30 && gunner.HasDestination && !gunner.HasAttackOrder,
                        "automatic volley replaced the foot march");
                    if (first<0) {first=t;releaseX=gunner.X;}
                    else second=t;
                }
                if (first<0 || t<=first || t>first+6) continue;
                Check(t<=first+5 ? gunner.X==releaseX : gunner.X>releaseX,
                    $"march volley on {first}, ground step on {t} at {gunner.X}");
            }
            Check(expectShot ? first>=0 && second==first+32 : first<0,
                $"marching gunner at {height}, transverse gap {offset}, releases {first}/{second}");
            // Remove the shooter after the observed releases. The wounded Spy
            // has to complete the rest of the route without any positioning aid.
            sim.DamagePerson(gunner,gunner.Life);
            for(int i=0;i<230;i++) sim.Tick();
            Check(Math.Abs(other.X-30)<.3f && Math.Abs(other.Z-(16+offset))<.3f && !other.HasDestination,
                $"volley survivor stopped at {other.X}/{other.Z}, destination {30}/{16+offset}");
        }
    }

    private static void CheckMarchEncounters()
    {
        foreach (var (role,otherRole,offset,interrupt) in new[]{
            (UnitRole.Warrior,UnitRole.Warrior,0,false), (UnitRole.Warrior,UnitRole.Spy,0,false),
            (UnitRole.Warrior,UnitRole.Brave,0,true), (UnitRole.Warrior,UnitRole.Warrior,1,false),
            (UnitRole.Spy,UnitRole.Spy,0,false), (UnitRole.Brave,UnitRole.Preacher,0,false)})
        {
            var field=Field();
            var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(4f,5f)},
                new[]{(Tribe.Dakini,role,11,16),(Tribe.Matak,otherRole,17,16+offset)},4752);
            var walker=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var other=sim.Enemies.First(p=>p.Tribe==Tribe.Matak);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            Check(sim.Orders.OrderGroundMove(walker,21,16),"regular ground order");
            other.GoalX=7;other.GoalZ=16+offset;other.HasDestination=true;other.Plan(field,sim.TickNumber);
            bool sermon=otherRole==UnitRole.Preacher;
            bool shouldMeet=offset==0 && role!=UnitRole.Spy;
            bool met=false;
            for(int turn=0;turn<230;turn++)
            {
                sim.Tick();
                bool together=sermon ? walker.ListeningTo==other : walker.TribalFight?.Formed==true && walker.TribalFight==other.TribalFight;
                if (met || !together) continue;
                met=true;
                Check(walker.InterruptedMarch.HasValue && other.InterruptedMarch.HasValue,$"{role}/{otherRole} at {turn}: blank ground orders {walker.InterruptedMarch}/{other.InterruptedMarch}");
                if (interrupt) Check(!sim.Orders.OrderMove(walker,14,23),"broke away during the encounter");
                sim.DamagePerson(other,other.Life);
                if (interrupt) Check(sim.Orders.OrderMove(walker,14,23),"replace interrupted march after combat");
            }
            Check(met==shouldMeet,$"march participants {role}/{otherRole}, spacing {offset}, encounter {met}");
            int x=interrupt ? 14 : 21,z=interrupt ? 23 : 16;
            Check(Math.Abs(walker.X-x)<.3f && Math.Abs(walker.Z-z)<.3f &&
                !walker.HasDestination && !walker.InterruptedMarch.HasValue,
                $"{role}/{otherRole} final ground order at {walker.X}/{walker.Z}, expected {x}/{z}");
        }
    }

    private static void CheckIndependentDuels()
    {
        var actors=Enumerable.Range(0,3).Select(i=>(Tribe.Dakini,UnitRole.Warrior,16,16+i))
            .Concat(Enumerable.Range(0,3).Select(i=>(Tribe.Matak,UnitRole.Warrior,17,16+i))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(Field(),3,3,new[]{(4f,3f)},actors,4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        for(int turn=0;turn<36;turn++)
        {
            sim.Tick();
            foreach(var p in sim.Enemies) p.Life=p.MaxLife;
        }
        var groups=sim.Enemies.Select(p=>p.TribalFight).Distinct().ToList();
        Check(groups.Count==3 && groups.All(g=>g!=null && g.Attackers.Count==1 && g.Defenders.Count==1),
            "three approaching pairs collapsed onto the first target");
    }
}
