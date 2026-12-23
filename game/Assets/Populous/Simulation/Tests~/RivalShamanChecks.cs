using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using PopulousRemake;

internal static class RivalShamanChecks
{
    // Completed or under construction in the Matak village at turn 1392 of the original replay.
    private static readonly (int x,int z)[] matakRoofs={(78,85),(75,83),(75,87),(71,88),(70,92),(74,92)};

    internal static void Run(string map)
    {
        foreach (var (tribe,model,threshold) in new[]{(Tribe.Matak,3,180000),(Tribe.Matak,5,220000),
            (Tribe.Matak,11,300000),(Tribe.Dakini,4,180000),(Tribe.Dakini,7,235000)})
            foreach (int delta in new[]{-1000,1000}) DefensiveFunds(map,tribe,model,threshold+delta,delta>0);
        foreach (var tribe in new[]{Tribe.Dakini, Tribe.Matak, Tribe.Chumara})
            Contact(map, tribe, 8);
        Contact(map, Tribe.Dakini, 2);
        Contact(map, Tribe.Matak, 8, march:true);
        foreach (var second in new[]{(5,0),(9,4),(10,4),(9,5),(-9,-4)})
            ReportArea(map,second);
        ReportArea(map,(9,4),previous:(13,8));
        ReportArea(map,(13,8),previous:(9,4));
        TownDemolition(map);
        foreach (int x in new[]{60,64})
            foreach (bool baseSpell in new[]{false,true})
                foreach (var role in new[]{UnitRole.Brave,UnitRole.Warrior}) TownContact(map,x,baseSpell,role);
        foreach (var role in new[]{UnitRole.Preacher,UnitRole.Spy,UnitRole.Firewarrior,UnitRole.Shaman})
            TownContact(map,64,true,role);
        ReserveVolley(map,Tribe.Matak);
        ReserveVolley(map,Tribe.Dakini);
        SchoolAssault(map);
        SchoolAssault(map,threatenBase:true);
        WhirlwindAtHouse(map);
    }

    private static void ReportArea(string map,(int x,int z) second,(int x,int z)? previous=null)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var plan=plans.Single(p=>p.Owner==Tribe.Matak);
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var caster=sim.Enemies.Single(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Shaman);
        while (sim.TickNumber<1400)
        {
            if (sim.TickNumber>=1250) plan.Mana=850000;
            sim.Tick();
        }
        // At this turn EE had six actual Matak buildings. The remake has already
        // started additional buildings whose town boundary covers the test crowd.
        // Reproduce the recorded settlement before testing the separate report search.
        var recorded=new HashSet<(int,int)>(matakRoofs);
        var mark=typeof(IslandSimulation).GetMethod("MarkSpellTerritory",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        foreach (var site in sim.Dwellings.Where(p=>p.Tribe==Tribe.Matak && p.Construction.Stage>=0))
            if (!recorded.Contains((site.X,site.Z))) mark.Invoke(sim,new object[]{site,false});
        foreach (var site in sim.Dwellings.Where(p=>p.Tribe==Tribe.Matak && recorded.Contains((p.X,p.Z))))
            mark.Invoke(sim,new object[]{site,true});
        plan.SpellEntries.Clear();
        plan.SpellEntries.Add(new InfernoOpening.SpellEntry{Model=5,ManaReserve=100000,MinimumPeople=2,LowPopulationRate=64,HighPopulationRate=32});
        // The pre-funded original observer stayed here throughout the paired report trials.
        caster.Stop();
        caster.X=28313/512f-.5f;caster.Z=(65536-21211)/512f-.5f;
        int x=GridRoutes.Nearest(caster.X,128),z=GridRoutes.Nearest(caster.Z,128);
        int firstX=second.x<0 ? -5 : 5;
        var first=sim.AddSettlementBrave(Tribe.Blue,x+firstX,z);
        var other=sim.AddSettlementBrave(Tribe.Blue,x+second.x,z+second.z);
        int turn=-1;
        sim.RivalSpellCast+=(owner,model,tx,tz)=>{if (owner==Tribe.Matak && model==5 && turn<0) turn=sim.TickNumber;};
        while (sim.TickNumber<(previous.HasValue ? 1424 : 1472) && turn<0)
        {
            var position=previous.HasValue && sim.TickNumber<1423 ? previous.Value : second;
            first.X=x+firstX;first.Z=z;other.X=x+position.x;other.Z=z+position.z;
            plan.Mana=850000;
            sim.Tick();
        }
        bool inside=Math.Abs(second.x-firstX)<=4 && Math.Abs(second.z)<=4;
        Console.WriteLine($"Matak report offsets ({firstX},0) and {second}, previous {previous}, Plague {turn}.");
        if ((turn>=0)!=inside)
            throw new InvalidOperationException($"Incorrect report for {second} with the Matak Shaman at {caster.X},{caster.Z}.");
    }

    private static void DefensiveFunds(string map,Tribe tribe,int model,int funds,bool expected)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var plan=plans.Single(p=>p.Owner==tribe);
        while (sim.TickNumber<1400)
        {
            if (sim.TickNumber>=1250) plan.Mana=funds;
            sim.Tick();
        }
        var shaman=sim.Enemies.Single(p=>p.Tribe==tribe && p.Role==UnitRole.Shaman);
        foreach (var entry in plan.SpellEntries)
            if (entry.Model!=model) {entry.Spent=entry.Model is 3 or 5 ? 4 : 3;entry.NextRefill=sim.TickNumber+4000;}
        // Use the living Shaman and the 28 held Braves from the two native treasury trials.
        var origin=tribe==Tribe.Matak ? (28313,-21211) : (15733,-10379);
        shaman.Stop();
        shaman.X=(origin.Item1&65535)/512f-.5f;
        shaman.Z=(origin.Item2&65535)/512f-.5f;
        var crowd=new List<(SimUnit unit,float x,float z)>();
        for (int i=1;i<=28;i++)
        {
            float x=shaman.X+4+(i%3)*48/512f,z=shaman.Z+(i/3)*48/512f;
            crowd.Add((sim.AddSettlementBrave(Tribe.Blue,x,z),x,z));
        }
        int first=-1;
        sim.RivalSpellCast+=(owner,spell,x,z)=>{if (owner==tribe && spell==model && first<0) first=sim.TickNumber;};
        while (sim.TickNumber<1460)
        {
            if ((sim.TickNumber&3)==0)
                foreach (var p in crowd)
                    if (p.unit.IsAlive && p.unit.DisplayTribe==Tribe.Blue)
                    {
                        p.unit.SetLife(12000);p.unit.X=p.x;p.unit.Z=p.z;
                    }
            plan.Mana=funds;
            sim.Tick();
        }
        Console.WriteLine($"{tribe} reserve and shot, model {model}, funds {funds}: {first}.");
        if ((first>=0)!=expected)
            throw new InvalidOperationException($"Wrong {tribe} affordability of spell {model} at {funds} mana.");
    }

    private static void TownDemolition(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        foreach (var plan in plans) plan.NextDecision=int.MaxValue;
        DwellingSite hut=null;
        foreach (var roof in matakRoofs)
        {
            int model=roof==(78,85) ? 4 : 1;
            var site=InfernoChecks.PlantTarget(sim,Tribe.Matak,model,roof.x,roof.z);
            site.Construction.Wood=site.Construction.RequiredWood;site.Construction.Stage=4;
            if (roof==(75,83)) hut=site;
        }
        int Territory()
        {
            int count=0;
            for (int z=72;z<=96;z++)
                for (int x=58;x<=87;x++)
                    if (sim.IsSpellTerritory(Tribe.Matak,x,z)) count++;
            return count;
        }
        while (sim.TickNumber<210) sim.Tick();
        if (Territory()!=335) throw new InvalidOperationException($"Expected 335 Matak town cells before demolition, found {Territory()}.");
        typeof(IslandSimulation).GetMethod("RemoveSettlement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .Invoke(sim,new object[]{hut});
        if (Territory()!=117) throw new InvalidOperationException($"Expected 117 Matak town cells at demolition, found {Territory()}.");
        while (sim.TickNumber<215) sim.Tick();
        if (Territory()!=321) throw new InvalidOperationException($"Expected 321 Matak town cells after the refresh, found {Territory()}.");
        Console.WriteLine("Matak town area went from 335 cells to 117 on demolition and 321 on the next survey.");
    }

    private static void TownContact(string map,int x,bool baseSpell,UnitRole role)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var plan=plans.Single(p=>p.Owner==Tribe.Matak);
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var house=InfernoChecks.PlantTarget(sim,Tribe.Matak,1,70,92);
        house.Construction.Wood=house.Construction.RequiredWood;house.Construction.Stage=4;
        while (sim.TickNumber<86) sim.Tick();
        if (sim.IsSpellTerritory(Tribe.Matak,64,86)) throw new InvalidOperationException("Premature Matak town defence.");
        sim.Tick();
        bool town=x==64;
        if (sim.IsSpellTerritory(Tribe.Matak,x,86)!=town) throw new InvalidOperationException("Incorrect Matak village edge.");
        plan.SpellEntries.Clear();
        plan.SpellEntries.Add(new InfernoOpening.SpellEntry{Model=5,ManaReserve=100000,MinimumPeople=2,
            LowPopulationRate=64,HighPopulationRate=32,InTown=baseSpell});
        var shaman=sim.Enemies.Single(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Shaman);
        shaman.Stop();
        shaman.X=28313/512f-.5f;shaman.Z=(65536-21211)/512f-.5f;
        var add=typeof(IslandSimulation).GetMethod("AddSettlementPerson",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        var intruders=new[]{new SimUnit(role,x,86,128,Tribe.Blue),new SimUnit(role,x,86,128,Tribe.Blue)};
        foreach (var person in intruders) { person.SetLife(12000);add.Invoke(sim,new object[]{person}); }
        int cast=-1;
        sim.RivalSpellCast+=(owner,model,tx,tz)=>{if (owner==Tribe.Matak && model==5 && cast<0) cast=sim.TickNumber;};
        while (sim.TickNumber<176 && cast<0)
        {
            plan.Mana=850000;
            foreach (var person in intruders) { person.X=x;person.Z=86; }
            sim.Tick();
        }
        bool expected=town==baseSpell && (!town || role is not (UnitRole.Brave or UnitRole.Spy));
        if ((cast>=0)!=expected) throw new InvalidOperationException($"Matak town spell {baseSpell} versus two {role} at {x},86: {cast}.");
    }

    private static void ReserveVolley(string map,Tribe tribe)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var plan=plans.Single(p=>p.Owner==tribe);
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var caster=sim.Enemies.Single(p=>p.Tribe==tribe && p.Role==UnitRole.Shaman);
        while (sim.TickNumber<1400) sim.Tick();
        if (tribe==Tribe.Matak)
        {
            // The native volley was outside the village. The six standing roofs
            // in its recording are the same ones used by the report-area probe.
            var remove=typeof(IslandSimulation).GetMethod("RemoveSettlement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            foreach (var site in sim.Dwellings.Where(s=>s.Tribe==tribe && !matakRoofs.Contains((s.X,s.Z))).ToArray())
                remove.Invoke(sim,new object[]{site});
        }
        var origin=tribe==Tribe.Matak ? (28313,-21211) : (15733,-10379);
        caster.Stop();
        caster.X=(origin.Item1&65535)/512f-.5f;caster.Z=(origin.Item2&65535)/512f-.5f;
        // Matak's next Convert was on 1628. In the matched Dakini recording
        // the last Convert was on 1402, before seven defensive shots, and
        // there was no other recruitment cast through the end on 1630.
        plan.NextConvert=tribe==Tribe.Matak ? 1628 : 1631;
        plan.WildWalkUntil=-1;
        var lightning=plan.SpellEntries[0];
        if (plan.BucketPopulation!=73 || lightning.LowPopulationRate!=64 || lightning.HighPopulationRate!=32)
            throw new InvalidOperationException("Incorrect original Lightning reserve rates.");
        var events=new List<(int turn,int model)>();
        sim.RivalSpellCast+=(owner,model,x,z)=>
        {
            if (owner==tribe && plan.SpellEntries.Exists(e=>e.Model==model)) events.Add((sim.TickNumber,model));
        };
        // Maintain the concentration during the volley so deaths and conversions
        // do not remove the next qualifying target from this reserve measurement.
        float tx=GridRoutes.Nearest(caster.X+4,128),tz=GridRoutes.Nearest(caster.Z,128);
        var crowd=new SimUnit[18];
        while(sim.TickNumber<1552)
        {
            for(int i=0;i<crowd.Length;i++)
            {
                var brave=crowd[i];
                if (brave==null || !brave.IsAlive || brave.DisplayTribe!=Tribe.Blue)
                    crowd[i]=brave=sim.AddSettlementBrave(Tribe.Blue,tx,tz);
                brave.X=tx;brave.Z=tz;brave.IsShielded=true;
            }
            plan.Mana=500000;
            sim.Tick();
        }
        var expected=tribe==Tribe.Matak ? new[]{3,3,3,3,5,5,5,5,11} : new[]{3,3,3,3,7,7,7};
        Console.WriteLine($"{tribe} maintained concentration: {string.Join(", ",events)}.");
        for (int i=0;i<expected.Length;i++)
            if (i>=events.Count || events[i]!=(1424+16*i,expected[i]))
                throw new InvalidOperationException($"{tribe} exhausted the wrong reserve on defensive cast {i+1}.");
        if (lightning.Spent!=4 || lightning.NextRefill!=5520)
            throw new InvalidOperationException("A repeated Lightning reset its partially spent reserve timer.");
        if (tribe!=Tribe.Matak) return;
        foreach(var person in crowd) person.IsInvisible=true;
        while(sim.TickNumber<5520 && !sim.SkirmishEnded)
        {
            plan.Mana=0;
            sim.Tick();
            if (sim.TickNumber<5520 && lightning.Spent!=4)
                throw new InvalidOperationException("The stock defensive Lightning refilled early.");
        }
        if (sim.TickNumber!=5520 || lightning.Spent!=3)
            throw new InvalidOperationException("The stock defensive Lightning missed its recorded first refill.");

    }

    private static void WhirlwindAtHouse(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        // Recorded by the original single-house control in native-wind-lone-house.
        var sim=InfernoChecks.LoadMatch(map,out _,plans,seed:216518435);
        var red=plans.Single(plan=>plan.Owner==Tribe.Dakini);
        int first=-1,shots=0;
        sim.HazardStarted+=shot=>
        {
            if (shot.Owner!=Tribe.Dakini || shot.Model!=4) return;
            if (shot.X!=26 || shot.Z!=35) throw new InvalidOperationException("First raid missed the lone Blue house.");
            if (first<0) first=sim.TickNumber;
            shots++;
        };
        while (sim.TickNumber<10000 && !sim.SkirmishEnded && (first<0 || sim.TickNumber<first+40))
        {
            sim.Tick();
            if (sim.TickNumber==40)
            {
                var house=InfernoChecks.PlantTarget(sim,Tribe.Blue,1,26,35);
                house.Construction.Wood=house.Construction.RequiredWood;
                house.Construction.Stage=4;
            }
            if (sim.TickNumber==3850)
            {
                var reinforce=typeof(IslandSimulation).GetMethod("AddSettlementPerson",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                for (int i=0;i<7;i++)
                    foreach (var role in new[]{UnitRole.Preacher,UnitRole.Firewarrior})
                        reinforce.Invoke(sim,new object[]{new SimUnit(role,33+i%2,124+i%2,128,Tribe.Dakini)});
                red.Mana=230000;
            }
            if (sim.TickNumber==first) red.Mana=4000;
        }
        if (shots!=1 || sim.TickNumber<first+40)
            throw new InvalidOperationException($"Dakini house assault fired {shots} Whirlwinds with mana for one.");
        Console.WriteLine($"Dakini first raid hit the lone house at (26,35) on {first} and respected the remaining mana.");
    }

    private static void SchoolAssault(string map,bool threatenBase=false)
    {
        var plans = InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim = InfernoChecks.LoadMatch(map,out _,plans,seed:-1774023676);
        var red = plans.Single(p=>p.Owner==Tribe.Dakini);
        var leader = sim.Enemies.Single(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Shaman);
        var winds = new List<(int turn,float x,float z)>();
        var veil = -1;
        sim.HazardStarted += shot => { if(shot.Owner==Tribe.Dakini && shot.Model==4) winds.Add((sim.TickNumber,shot.X,shot.Z)); };
        sim.EnchantmentStarted += shot => { if(shot.Owner==Tribe.Dakini && shot.Model==6) veil=sim.TickNumber; };
        DwellingSite school=null;
        SimUnit intruder=null;
        bool casterReturned=false;
        while(sim.TickNumber<12500 && !sim.SkirmishEnded)
        {
            // One protected, stationary observer Brave keeps the match alive to measure the return.
            // This controlled school fixture is separate from the stock victory/defeat replays.
            if(sim.TickNumber>50){sim.Brave.IsInvisible=true;sim.Brave.X=83;sim.Brave.Z=118;sim.Brave.SetLife(12000);}
            sim.Tick();
            if (threatenBase && sim.TickNumber==6500)
            {
                intruder=new SimUnit(UnitRole.Brave,31,126,128,Tribe.Blue);
                var add=typeof(IslandSimulation).GetMethod("AddSettlementPerson",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                add.Invoke(sim,new object[]{intruder});
            }
            if (intruder!=null)
            {
                intruder.X=31;intruder.Z=126;intruder.SetLife(12000);
                if (sim.DakiniRaidWithdrawals>0 && sim.DakiniRaid.Count==0) break;
            }
            if (winds.Count==2 && sim.TickNumber-winds[1].turn<=40 && !sim.DakiniRaid.Contains(leader) &&
                leader.GoalX==red.TowerX && leader.GoalZ==red.TowerZ) casterReturned=true;
            if(sim.TickNumber==50)
            {
                foreach(var site in new[]{(1,32,25),(5,34,27),(7,34,33),(8,31,35),(4,32,29)})
                {
                    var b=InfernoChecks.PlantTarget(sim,Tribe.Blue,site.Item1,site.Item2,site.Item3);
                    if(b==null) continue;
                    b.Construction.Wood=b.Construction.RequiredWood;b.Construction.Stage=4;
                    if(site.Item1==8)school=b;
                }
                if(school==null) throw new InvalidOperationException("Missing target school in native assault control.");
            }
            // The recorded school raid had 84,016 mana on 3968 and 167,453 on 6016.
            // Match the bank before the two strategy polls to isolate the march and casts.
            if(sim.TickNumber==3968) red.Mana=84016;
            if(sim.TickNumber==6016) red.Mana=167453;
            if(veil>=0 && sim.TickNumber>veil+1000)break;
        }
        if (threatenBase)
        {
            if (!red.RetreatWhenBaseAttacked || sim.DakiniRaidDepartures==0 || sim.DakiniRaidWithdrawals==0 ||
                sim.DakiniRaid.Count!=0 || winds.Count!=0)
                throw new InvalidOperationException("The Dakini did not bring their unspent school raid home for a Blue intruder.");
            Console.WriteLine($"Dakini withdrew the school party with both spells unspent. Last escort home at {sim.TickNumber}.");
            return;
        }
        if (!casterReturned) throw new InvalidOperationException("The Dakini Shaman stayed with the escorts after her last Whirlwind.");
        Console.WriteLine($"School {school.X},{school.Z}; Red Whirlwinds {string.Join(", ",winds)}; " +
            $"Red Invisibility {veil}; ends {sim.TickNumber} at {leader.X:F2},{leader.Z:F2}.");
        if(winds.Count<2 || !winds.Any(s=>s.x==school.X && s.z==school.Z))
            throw new InvalidOperationException("Red Shaman did not make the two-spell attack on the Blue school.");
        if(veil<0) throw new InvalidOperationException("Red did not cast the subsequent raid's Invisibility.");
    }

    private static void Contact(string map, Tribe tribe, int count, bool march=false)
    {
        var openings = InfernoOpening.Load(Path.GetDirectoryName(map));
        var plan = openings.Single(p => p.Owner == tribe);
        var expected = tribe switch
        {
            Tribe.Dakini => new[]{3,7,4},
            Tribe.Matak => new[]{3,5,11},
            _ => Array.Empty<int>()
        };
        if (!plan.SpellEntries.Select(e => e.Model).SequenceEqual(expected) || plan.BlastInterval != 64)
            throw new InvalidDataException($"Unexpected {tribe} spell order.");
        var sim = InfernoChecks.LoadMatch(map, out _, openings);
        var leader = sim.Enemies.Single(p => p.Tribe == tribe && p.Role == UnitRole.Shaman);
        float startX = leader.X, startZ = leader.Z;
        while (sim.TickNumber < 1400) sim.Tick();
        if (plan.SpellDefence.HasValue && Math.Abs(startX-leader.X)+Math.Abs(startZ-leader.Z) < 6)
            throw new InvalidOperationException($"{tribe} never walked to its spell defence site.");
        var events = new List<(int model,int tick)>();
        var aims = new List<(int model,float x,float z)>();
        sim.RivalSpellCast+=(owner,model,x,z)=>{if (owner==tribe) aims.Add((model,x,z));};
        void Record(Tribe owner,int model)
        {
            if(owner == tribe) events.Add((model,sim.TickNumber));
        }
        sim.LightningStarted += shot => Record(shot.Owner,3);
        sim.BlastStarted += shot => Record(shot.Owner,2);
        sim.SwarmStarted += shot => Record(shot.Owner,5);
        sim.HypnotismStarted += shot => Record(shot.Owner,7);
        sim.HazardStarted += shot => Record(shot.Owner,shot.Model);
        for (int i=2; i<=21; i++) sim.SetSpellCharging(i,false);
        var blueShots = Enumerable.Range(2,20).Select(sim.SpellShots).ToArray();

        // The EE control introduced healthy, tightly grouped Blue Braves four cells from
        // the observer tribe. As in the Lua control their positions are held during contact.
        // Keep the crowd at full strength, replacing casualties of the
        // circular strike so later defensive choices still have a target.
        var native=tribe switch
        {
            Tribe.Matak => march ? (27466,-21315) : (27527,-21368),
            Tribe.Chumara => (-16930,20963),
            _ => count==2 ? (15777,-10335) : (15832,-10497)
        };
        leader.Stop();
        leader.X=(native.Item1&65535)/512f-.5f;
        leader.Z=(native.Item2&65535)/512f-.5f;
        float x=leader.X+(count==2 ? 6 : 4),z=leader.Z;
        (float x,float z) Invader(int index) =>
            (x+((index+1)%3)*48/512f,z+((index+1)/3)*48/512f);
        var crowd = new List<SimUnit>();
        for (int i=0; i<count; i++)
            crowd.Add(sim.AddSettlementBrave(Tribe.Blue,Invader(i).x,Invader(i).z));
        if (march)
            typeof(IslandSimulation).GetMethod("SetMoveGoal",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                .Invoke(sim,new object[]{leader,70,84});
        int gesture=-1, resumed=0;
        float castX=0,castZ=0;
        while (sim.TickNumber < 1488)
        {
            if (sim.TickNumber % 4 == 0)
                for (int i=0; i<crowd.Count; i++)
                {
                    var brave = crowd[i];
                    if (!brave.IsAlive || brave.Tribe!=Tribe.Blue)
                        crowd[i]=brave=sim.AddSettlementBrave(Tribe.Blue,Invader(i).x,Invader(i).z);
                    brave.SetLife(12000);
                    (brave.X,brave.Z)=Invader(i);
                }
            plan.Mana=500000;
            sim.Tick();
            if (!march) continue;
            if (events.Count>0 && events[events.Count-1].tick==sim.TickNumber)
            {
                gesture=sim.TickNumber;
                castX=leader.X;
                castZ=leader.Z;
            }
            if (gesture<0 || sim.TickNumber>gesture+11) continue;
            if (!leader.KeepsDestination(70,84))
                throw new InvalidOperationException($"Matak lost her march at {sim.TickNumber} after casting on {gesture}.");
            bool moved=leader.X!=castX || leader.Z!=castZ;
            if (moved!=(sim.TickNumber==gesture+11))
                throw new InvalidOperationException($"Matak moved={moved} at cast age {sim.TickNumber-gesture}.");
            if (moved) resumed++;
        }
        Console.WriteLine($"{tribe} {count} Braves at {x:F2},{z:F2}: {string.Join(", ",events.Select(e=>$"{e.model}@{e.tick}"))}");
        if (!Enumerable.Range(2,20).Select(sim.SpellShots).SequenceEqual(blueShots))
            throw new InvalidOperationException("An enemy cast spent a Blue shot.");
        if (march && resumed<2) throw new InvalidOperationException("Too few observed cast-and-march recoveries.");
        if (count==2)
        {
            if (events.Any(e=>e.model!=2)) throw new InvalidOperationException("A pair triggered a group spell.");
            return;
        }
        if (expected.Length==0)
        {
            if (!events.Any() || events.Any(e=>e.model!=2)) throw new InvalidOperationException("Unexpected Yellow group defence.");
        }
        else if (!events.Any(e=>e.model==3) || !events.Any(e=>e.model==expected[1]))
            throw new InvalidOperationException($"{tribe} did not follow its measured spell choices.");
        if (tribe==Tribe.Dakini && (!aims.Contains((3,34,107)) || !aims.Any(a=>a.Item1==7 && Math.Abs(a.Item2-x)<=2 && Math.Abs(a.Item3-z)<=2)))
            throw new InvalidOperationException($"Dakini cast at the wrong cells in the eight-Brave encounter: {string.Join(", ",aims)}.");
    }
}
