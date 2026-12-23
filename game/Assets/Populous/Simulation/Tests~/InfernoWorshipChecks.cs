using System;
using System.Linq;
using PopulousRemake;

internal static class InfernoWorshipChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Inferno prayer: " + message);
    }

    private static void Advance(IslandSimulation sim, int turns)
    {
        for (int i = 0; i < turns; i++) sim.Tick();
    }

    internal static void Tribal(string level)
    {
        Run();
        Mixed(2,Tribe.Dakini,4,Tribe.Dakini,true);
        Mixed(4,Tribe.Dakini,2,Tribe.Blue,false);
        Mixed(3,Tribe.Matak,3,Tribe.Blue,false);
        Mixed(0,Tribe.Chumara,6,Tribe.Chumara,false);
        Mixed(0,Tribe.Matak,6,Tribe.Matak,false);
        Crowd();
        Contest();
        var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        var head=sim.FirestormHead;
        int firstOrder=-1,sixSeated=-1,firstAward=-1;
        for (int t=1;t<=8500 && !sim.SkirmishEnded;t++)
        {
            sim.Tick();
            if (firstOrder<0 && sim.Enemies.Any(p=>p.Tribe==Tribe.Dakini && head.HasOrder(p))) firstOrder=t;
            if (sixSeated<0 && sim.Enemies.Count(p=>p.Tribe==Tribe.Dakini && head.IsPraying(p))==6) sixSeated=t;
            if (firstAward<0 && sim.FirestormHeadShots(Tribe.Dakini)>0) firstAward=t;
            if(t==4096 || t==6144) Console.WriteLine($"Inferno turn {t} shrine progress {head.Progress}.");
        }
        Console.WriteLine($"First Red orders {firstOrder}, six praying {sixSeated}, first usable Red Firestorm {firstAward}, Blue shots {sim.HeadShots(8)}.");
        Check(firstOrder==1988 && sixSeated>firstOrder && firstAward>sixSeated && sim.HeadShots(8)==0,"autonomous rival prayer and reward");
    }

    internal static void Raid(string level)
    {
        DefendShrine(level,7,false);
        DefendShrine(level,8,true);
        CheckAttack(false);
        CheckAttack(true);
        void CheckAttack(bool house)
        {
            var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(level));
            var sim=InfernoChecks.LoadMatch(level,out _,plans);
            var red=plans[0];
            FireDisasterCast shot=null;
            sim.FireDisasterStarted+=spell=> { if (spell.Fire.Owner==Tribe.Dakini) shot=spell; };
            int members=0,order=-1,spent=-1,stock=0;
            while (sim.TickNumber<11500 && !sim.SkirmishEnded)
            {
                // Isolate the Red policy. An independent Matak raid can otherwise
                // destroy the test houses before the Dakini Shaman reaches them.
                if ((sim.TickNumber&2047)==1404) InfernoStrategyChecks.Stage(sim,"GreenStrategyStage",99);
                if ((sim.TickNumber&2047)==1982) InfernoStrategyChecks.Stage(sim,"YellowStrategyStage",99);
                sim.Tick();
                int t=sim.TickNumber;
                if (t==2010)
                {
                    red.AttackStage=(DakiniAttackStage)99; // Dormant user variable in the matching native fixture.
                }
                if (t==7000)
                {
                    Place(7,31,35);
                    if (house) Place(1,31,30);
                }
                if (t==8000)
                {
                    red.AttackStage=DakiniAttackStage.Shrine;
                    stock=sim.FirestormHeadShots(Tribe.Dakini);
                }
                if (t>8000 && order<0 && red.AttackStage==DakiniAttackStage.MarkerOrPreachers)
                {
                    order=t;
                    members=sim.DakiniShrineRaid.Count;
                    Console.WriteLine($"Turn {t}, Red shrine raid, {members} marchers, owner stock {stock}, objective {red.AssaultColumn?.School?.Model}.");
                }
                if (shot!=null && spent<0 && sim.FirestormHeadShots(Tribe.Dakini)<stock) spent=t;
                if (spent>=0 && t>spent+224) break;
            }
            Console.WriteLine($"Blue school with {Convert.ToInt32(house)} adjacent dwelling, Firestorm {shot?.StartTurn}, debit {spent}, target {shot?.X},{shot?.Z}; finished at {sim.TickNumber}.");
            Check(stock==1 && order==8128 && members>8,"controlled CP stage two did not dispatch a party");
            Check(house ? shot!=null && spent==shot.ImpactTurn && shot.Meteors.Count>0 : shot==null,
                "Firestorm expenditure differed for a lone school and a settled school");
            Check(sim.FirestormHeadShots(Tribe.Blue)==0,"a rival cast touched Blue's inventory");

            void Place(int model,int x,int z)
            {
                var site=InfernoChecks.PlantTarget(sim,Tribe.Blue,model,x,z);
                Check(site!=null,$"fixture could not place model {model} at {x},{z}");
                site.Construction.Wood=site.Construction.RequiredWood;
                site.Construction.Stage=4;
            }
        }
    }

    private static void DefendShrine(string level,int warriors,bool expected)
    {
        var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(level));
        var red=plans[0];
        var field=new Program.Field(128);
        for (int z=0;z<field.Size;z++) for (int x=0;x<field.Size;x++) field.SetHeight(x,z,160);
        var shrine=red.Marker(13);
        var locals=Enumerable.Repeat(((float)shrine.x,(float)shrine.z),6).ToArray();
        var troops=new System.Collections.Generic.List<(Tribe,UnitRole,int,int)>();
        foreach (var group in new[]{(UnitRole.Warrior,warriors),(UnitRole.Firewarrior,8),(UnitRole.Preacher,3),(UnitRole.Brave,10),(UnitRole.Shaman,1)})
            for(int i=0;i<group.Item2;i++) troops.Add((Tribe.Dakini,group.Item1,33+i%3,122+i/3));
        var sim=IslandSimulation.CreateFourTribeMatch(field,60,30,locals,troops,4752);
        sim.StartFirestormHead(shrine.x,shrine.z,1000,3,6,768);
        foreach(var person in sim.Braves) sim.OrderWorship(person,WorshipSite.Firestorm);
        while (sim.TickNumber<1984) sim.Tick();
        sim.StartInfernoOpponents(plans);
        red.Mana=200000;
        sim.AdvanceInfernoRaids();
        var column=red.AssaultColumn;
        Check((column!=null)==expected && red.AttackStage==DakiniAttackStage.School,"shrine defence changed the school stage or ignored the Warrior threshold");
        if (!expected) return;
        Check(column.Marker==shrine && column.Members.Count==7,"contest party skipped the Shaman or counted the wrong people");
        int wind=-1,lightning=-1;
        sim.HazardStarted+=spell=> { if (spell.Owner==Tribe.Dakini && spell.Model==4 && wind<0)wind=sim.TickNumber; };
        sim.LightningStarted+=spell=> { if (spell.Owner==Tribe.Dakini && wind>=0 && lightning<0)lightning=sim.TickNumber; };
        while(sim.TickNumber<3850 && lightning<0 && !sim.SkirmishEnded) sim.Tick();
        Console.WriteLine($"Six contested worshippers, first Dakini Whirlwind {wind}, Lightning {lightning}.");
        Check(wind>1984 && lightning>wind,"the Dakini Shaman failed to use both shrine defence spells");
    }

    private static Program.Field Flat()
    {
        var field=new Program.Field(48);
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++) field.SetHeight(x,z,160);
        return field;
    }

    private static void Mixed(int blue,Tribe other,int rivals,Tribe expected,bool leaveAfterActivation)
    {
        var army=Enumerable.Repeat((other,UnitRole.Brave,10,13),rivals).ToArray();
        var locals=Enumerable.Repeat((10f,12f),Math.Max(1,blue)).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(),4,4,locals,army,4752);
        sim.StartFirestormHead(12,12,16,3,6,768);
        var head=sim.FirestormHead;
        foreach (var rival in sim.Enemies) Check(head.Order(sim,rival),"rival worship order");
        foreach (var person in sim.Braves.Take(blue)) Check(sim.OrderWorship(person,WorshipSite.Firestorm),"Blue worship order");
        while (!head.RewardPending && sim.TickNumber<5000)sim.Tick();
        Check(head.RewardPending && head.RewardOwner==expected,"majority or lower tribe identifier did not win");
        var displayed=new System.Collections.Generic.List<SimUnit>();
        head.GetLocalWorshippers(displayed);
        Check(displayed.Count==blue && displayed.All(p=>p.Tribe==Tribe.Blue && head.IsPraying(p)),
            "mixed tribes appeared in the local prayer strip");
        if (leaveAfterActivation) foreach (var person in sim.Enemies)head.Cancel(person);
        int delay=expected==Tribe.Blue ? StoneHead.VisibleSpellRewardDelay : StoneHead.RewardDelay;
        Advance(sim,delay-1);
        Check(sim.FirestormHeadShots(expected)==0,"prayer awarded before its original display or fallback interval");
        sim.Tick();
        foreach (var tribe in new[]{Tribe.Blue,Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
            Check(sim.FirestormHeadShots(tribe)==(tribe==expected ? 1 : 0),"reward recipient changed while the discovery was travelling");
    }

    private static void Contest()
    {
        var rivals=Enumerable.Repeat((Tribe.Dakini,UnitRole.Brave,10,13),3).ToArray();
        var locals=Enumerable.Repeat((10f,12f),3).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(),32,33,locals,rivals,4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        sim.StartFirestormHead(12,12,1000,3,6,768);
        foreach (var p in sim.Enemies) Check(sim.FirestormHead.Order(sim,p),"rival contest order");
        foreach (var p in sim.Braves) Check(sim.OrderWorship(p,WorshipSite.Firestorm),"Blue contest order");
        bool fought=false;
        for (int t=0;t<64;t++)
        {
            sim.Tick();
            if (sim.Braves.Any(p=>p.InCombat || p.HasAttackOrder) && sim.Enemies.Any(p=>p.InCombat || p.HasAttackOrder)) fought=true;
        }
        Check(fought && sim.FirestormHead.Worshippers<6,"hostile congregations never interrupted one another");
    }

    private static void Crowd()
    {
        var people=Enumerable.Repeat((10f,12f),20).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(),3,3,people,new[]{(Tribe.Dakini,UnitRole.Shaman,35,35)},4752);
        sim.StartFirestormHead(12,12,1000,3,6,768);
        foreach (var person in sim.Braves) Check(sim.OrderWorship(person,WorshipSite.Firestorm),"twenty prayer orders");
        Advance(sim,110);
        var displayed=new System.Collections.Generic.List<SimUnit>();
        sim.FirestormHead.GetLocalWorshippers(displayed);
        Check(displayed.SequenceEqual(sim.Braves.Take(6)),"a crowd exceeded the head's six display places");
        var exterior=sim.Braves[19];
        Check(sim.FirestormHead.Worshippers==20 && Math.Abs(exterior.X-(12-1189/512f))<.001f &&
            Math.Abs(exterior.Z-(12+260/512f))<.001f,"twentieth native prayer position");
    }

    internal static void Run()
    {
        var land = new Program.Field(48);
        for (int z = 0; z < land.Size; z++)
        for (int x = 0; x < land.Size; x++) land.SetHeight(x, z, 128);
        int[] rates = { 1, 1, 2, 4, 9, 36 };
        for (int count = 1; count <= 6; count++)
        {
            var group = Enumerable.Range(0, count).Select(i => (10f + i * .15f, 12f)).ToArray();
            var sim = IslandSimulation.CreateFourTribeMatch(land, 5, 5, group,
                new[] { (Tribe.Dakini, UnitRole.Shaman, 35, 35) }, 4752);
            sim.StartFirestormHead(12, 12, 1000, 3, 6, 768);
            var head = sim.FirestormHead;
            foreach (var person in sim.Braves)
                Check(sim.OrderWorship(person, WorshipSite.Firestorm), "failed to issue prayer");
            Advance(sim, 76);
            Check(head.Worshippers == count && head.Threshold == 36000, "initial threshold or congregation size");
            Check(sim.Braves.All(p => p.X < head.X && p.FacingX > 0) &&
                sim.Braves.Select(p => (p.X, p.Z)).Distinct().Count() == count, "wrong slots or facing");
            int progress = head.Progress;
            Advance(sim, 4);
            Check(head.Progress - progress == rates[count - 1], $"advancement with {count} praying");
            if (count < 6) continue;

            foreach (var person in sim.Braves) Check(sim.OrderStop(person), "stop prayer");
            progress = head.Progress;
            Advance(sim, 4);
            Check(head.Progress == progress - 36 && head.Worshippers == 0, "empty head did not lose 36");
            foreach (var person in sim.Braves) sim.OrderWorship(person, WorshipSite.Firestorm);

            for (int reward = 1; reward <= 3; reward++)
            {
                int start = sim.TickNumber;
                while (!head.RewardPending && sim.TickNumber < start + 4800) sim.Tick();
                Check(head.DiscoveryTurn == sim.TickNumber && head.RemainingActivations == 3 - reward,
                    "activation or occurrence count");
                if (reward > 1) Check(sim.TickNumber - start == 4768 - StoneHead.VisibleSpellRewardDelay, "repeat prayer interval");
                Check(head.Threshold == 42912, "repeat threshold");
                Advance(sim, StoneHead.VisibleSpellRewardDelay-1);
                Check(sim.FirestormsDiscovered == reward - 1, "one-off granted before the glyph arrived");
                sim.Tick();
                Check(sim.FirestormsDiscovered == reward && sim.SpellShots(8) == Math.Min(2, reward),
                    "earned Firestorm count or cap");
            }
            Advance(sim, 200);
            Check(head.Removed && head.Worshippers == 0 && !sim.OrderWorship(sim.Brave, WorshipSite.Firestorm),
                "third activation did not sink the head and release the congregation");
            Check(sim.SpendSpellShot(8) && sim.SpendSpellShot(8) && !sim.SpendSpellShot(8),
                "spending usable one-offs restored the over-cap award");
        }
        Console.WriteLine("Inferno Stone Head passed six prayer rates, rotated slots, decay, three activations and the Firestorm cap.");
    }
}
