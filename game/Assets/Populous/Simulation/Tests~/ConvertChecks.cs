using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static class ConvertChecks
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException("Convert Wildmen: "+message);
    }

    internal static void VillageSearch(string file)
    {
        // Two and four candidates in adjacent sectors. A west-facing tower found
        // its first sector at 11 half-cells and the other sector at 22. Turning
        // the tower north moved those boundaries to 12 and 20 in the original.
        foreach (var trial in new[]{(1,10,0),(1,11,1),(1,21,1),(1,22,0),(2,11,0),(2,12,1),(2,20,0),(1,20,2)})
        {
            int seed=Enumerable.Range(1,32).First(s=>new Random(s+6).Next(4)==trial.Item1);
            var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(file));
            var sim=InfernoChecks.LoadMatch(file,out _,plans,seed);
            while(sim.TickNumber<70) sim.Tick();
            var matak=plans[2];
            if(matak.HomeTower?.Orientation!=trial.Item1) throw new InvalidOperationException("Missing native tower facing.");
            matak.WildExpansion=trial.Item2;
            var points=trial.Item3==2
                ? new[]{(70f,85f),(70f,86f),(71f,85f),(77f,89f),(78f,89f),(79f,90f),(81f,85f),(81f,86f),(82f,86f)}
                : new[]{(73f,86f),(73f,87f),(81f,85f),(81f,86f),(82f,86f),(83f,86f)};
            sim.StartWildmen(points);
            foreach(var wild in sim.Wildmen) { wild.Activity=WildActivity.Watch; wild.ChangesAt=int.MaxValue; }
            (int turn,float x,float z)? cast=null;
            sim.ConvertStarted+=spell=>{if(spell.Owner==Tribe.Matak)cast=(sim.TickNumber,spell.X,spell.Z);};
            while(sim.TickNumber<75) sim.Tick();
            (int,float,float)? expected=trial.Item3 switch {1=>(74,73f,86f),2=>(74,74f,87f),_=>null};
            if(cast!=expected) throw new InvalidOperationException($"Matak facing {trial.Item1} extent {trial.Item2}: {cast} vs {expected}.");
        }
        Console.WriteLine("Eight controlled Matak groves reproduced the original cast, withheld cast and sector mean.");
    }

    internal static void CoastalSearch(string file)
    {
        // Native first casts for a single held Wildman on each shoreline tile.
        // The three flooded means sent the Shaman to nearby dry cells instead.
        foreach(var trial in new[]{(78,94,77,92,499),(78,95,76,93,495),(76,94,76,94,487),
            (76,95,76,95,487),(79,93,77,91,495)})
        {
            var (x,z,landX,landZ,nativeTurn)=trial;
            var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(file));
            var sim=InfernoChecks.LoadMatch(file,out _,plans,403679499);
            var shaman=sim.Enemies.Single(u=>u.Tribe==Tribe.Matak && u.Role==UnitRole.Shaman);
            while(sim.TickNumber<70) sim.Tick();
            sim.StartWildmen(new[]{((float)x,(float)z)});
            var held=sim.Wildmen[0];
            held.Activity=WildActivity.Watch;
            held.ChangesAt=int.MaxValue;
            (int turn,float x,float z)? first=null;
            sim.ConvertStarted+=spell=>{
                if(spell.Owner==Tribe.Matak && first==null) first=(sim.TickNumber,spell.X,spell.Z);
            };
            while(sim.TickNumber<nativeTurn+24 && first==null)
            {
                // The original control moved its Wildman back to this cell every
                // turn. On open water that kept the drowning body from departing.
                if(held.Body.IsDrowning)
                {
                    held.Body.DrownStart=sim.TickNumber;
                    held.Body.DrownX=x;
                    held.Body.DrownZ=z;
                    held.Body.DrownStepX=held.Body.DrownStepZ=0;
                }
                sim.Tick();
                if(sim.TickNumber==180 && (!shaman.HasDestination || shaman.GoalX!=53 || shaman.GoalZ!=86))
                    throw new InvalidOperationException("Matak interrupted her order to the defence post.");
            }
            if(first==null || first.Value.x!=landX || first.Value.z!=landZ || Math.Abs(first.Value.turn-nativeTurn)>24)
                throw new InvalidOperationException($"Matak coast ({x},{z}) cast {first}, expected ({landX},{landZ}) near {nativeTurn}.");
        }
        Console.WriteLine("Matak finished her guard order and reached all five original coastal Convert targets.");
    }

    internal static void OpeningCircles(string map)
    {
        // Cast ages from 121 stationary native Wildmen, with one per tile around the Shaman.
        // The four corners and the entire one-cell outer ring stayed neutral.
        int[,] ages={
            {0,14,13,12,12,13,0},{14,12,10,9,9,10,12},{13,10,7,6,6,7,10},
            {12,9,6,3,3,6,9},{12,9,6,3,3,6,9},{13,10,7,6,6,7,10},{0,12,10,9,9,10,0}
        };
        foreach (var fixture in new[]{(Tribe.Blue,2),(Tribe.Matak,2),(Tribe.Blue,34),(Tribe.Blue,35),(Tribe.Blue,525)})
        {
            var (owner,placed)=fixture;
            var plans=InfernoOpening.Load(System.IO.Path.GetDirectoryName(map));
            foreach(var plan in plans) plan.NextConvert=int.MaxValue;
            var sim=InfernoChecks.LoadMatch(map,out _,plans);
            var shaman=owner==Tribe.Blue ? sim.Shaman : sim.Enemies.Single(u=>u.Tribe==owner && u.Role==UnitRole.Shaman);
            int cx=(int)shaman.X,cz=(int)shaman.Z;
            var points=new List<(float x,float z)>();
            for (int z=-5;z<=5;z++) for(int x=-5;x<=5;x++) points.Add((cx+x,cz+z));
            int openingWaves=0,returnWaves=0;
            sim.ReincarnationStarted+=(tribe,x,z)=>{
                if(sim.TickNumber==14) openingWaves++;
                else if(tribe==owner) returnWaves++;
            };
            while(sim.TickNumber<placed)
            {
                sim.Tick();
                if(placed==525 && sim.TickNumber==96) sim.DamagePerson(shaman,shaman.Life,attacker:Tribe.Chumara);
            }
            sim.StartWildmen(points);
            foreach(var wild in sim.Wildmen) { wild.Activity=WildActivity.Watch; wild.ChangesAt=int.MaxValue; }
            var joined=new Dictionary<(int x,int z),int>();
            sim.WildmanConverted+=(wild,tribe)=>{
                if(tribe==owner) joined.Add(((int)wild.X-cx,(int)wild.Z-cz),sim.TickNumber);
            };
            while(sim.TickNumber<(placed==525 ? 600 : 40))
            {
                sim.Tick();
                if(sim.TickNumber==23 && sim.ReincarnationsSince(0).Count(w=>w.start==14)!=4)
                    throw new InvalidOperationException("A saved opening lost its active circle effects.");
            }
            if(openingWaves!=4 || placed==525 && returnWaves!=1)
                throw new InvalidOperationException("Circles did not appear on the opening and ordinary return.");
            for (int z=-5;z<=5;z++) for(int x=-5;x<=5;x++)
            {
                int age=Math.Abs(x)<=3 && Math.Abs(z)<=3 ? ages[z+3,x+3] : 0;
                int expected=age==0 || placed>=35 ? 0 : Math.Max(placed+1,14+age);
                joined.TryGetValue((x,z),out int turn);
                if(turn!=expected) throw new InvalidOperationException(
                    $"{owner} opening wildman at ({x},{z}), planted {placed}, joined on {turn} instead of {expected}.");
            }
        }
        Console.WriteLine("Blue and Matak opening circles reproduced the 45 recruits, their joining turns, the last accepting turn and the return control.");
    }

    internal static void WildOpening(string level)
    {
        var sim=InfernoChecks.LoadMatch(level,out var world);
        var starts=sim.Wildmen.Select(p=>(p.X,p.Z)).ToArray();
        var poses=new HashSet<int>();
        for (int turn=1;turn<=1200;turn++)
        {
            sim.Tick();
            foreach (var person in sim.Wildmen)
                if (person.IsWild) poses.Add(person.Draw);
            if (turn!=64 && turn!=128 && turn!=256 && turn!=512 && turn!=1024 && turn!=1200) continue;
            var distances=sim.Wildmen.Select((person,i)=>
            {
                float dx=GridRoutes.Delta(starts[i].X,person.X,world.Size);
                float dz=GridRoutes.Delta(starts[i].Z,person.Z,world.Size);
                return person.IsWild ? (float)Math.Sqrt(dx*dx+dz*dz) : -1;
            }).Where(d=>d>=0).OrderBy(d=>d).ToArray();
            float median=distances[distances.Length/2];
            if (turn==64) Check(median>=.04f && median<=.16f,"opening step before roaming");
            if (turn==256) Check(median>=2.8f && median<=5.6f,"natural early travel");
            if (turn==1024) Check(median>=4.5f && median<=10.0f,"sustained travel between food and water");
            Console.WriteLine($"Wildmen turn {turn}, remaining {distances.Length}, median travel {median:F2}, farthest {distances.Last():F2}, poses {string.Join(",",poses.OrderBy(p=>p))}.");
        }
        Check(new[]{0,8,16,24,32}.All(poses.Contains),"walking, standing, eating, drinking and kneeling on Inferno");
    }

    private static void ParallelRecruitment(Program.Field land)
    {
        int[] Wave(int seed, bool reverse)
        {
            var trial=IslandSimulation.CreateFourTribeMatch(land,4,8,new[]{(4f,9f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,20,8),(Tribe.Chumara,UnitRole.Shaman,36,8),
                      (Tribe.Matak,UnitRole.Shaman,52,8)},seed);
            trial.StartWildmen(new[]{(6f,8f),(22f,8f),(38f,8f),(54f,8f)});
            foreach(var person in trial.Wildmen) { person.Activity=WildActivity.Watch; person.ChangesAt=int.MaxValue; }
            var waits=new int[4];
            var effects=new WildConversion[4];
            trial.ConvertStarted+=spell=>effects[(int)spell.Owner]=spell;
            trial.WildmanConverted+=(person,tribe)=>{
                var i=(int)tribe;
                Check(waits[i]==0 && !person.IsWild,"same recruit transferred twice");
                waits[i]=trial.TickNumber-effects[i].ImpactTurn;
                var members=tribe==Tribe.Blue ? trial.Braves : trial.Enemies;
                Check(members.Count(p=>p.Tribe==tribe && p.ConversionFlashTurn==trial.TickNumber)==1,"one visible arrival per pulse");
            };
            trial.Tick();
            for(int n=0;n<4;n++)
            {
                int i=reverse ? 3-n : n;
                Check(trial.CastConvert((Tribe)i,6+16*i,8),"concurrent recruitment");
            }
            for(int i=0;i<48;i++)trial.Tick();
            Check(waits.All(t=>t>=1 && t<=8) && waits.Distinct().Count()==4,"independent pulse windows");
            return waits;
        }
        var waits=Wave(4752,false);
        Check(waits.SequenceEqual(Wave(4752,true)),"unrelated launch order changed pulse clocks");
        Check(!waits.SequenceEqual(Wave(4753,false)),"initiative was fixed by faction");

        foreach(bool finalTurn in new[]{true,false})
        {
            var match=IslandSimulation.CreateFourTribeMatch(land,10,8,new[]{(10f,9f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,40,40)},4752);
            match.StartWildmen(new[]{(26f,8f)});
            var wild=match.Wildmen[0]; wild.Activity=WildActivity.Watch; wild.ChangesAt=int.MaxValue;
            WildConversion effect=null;
            match.ConvertStarted+=cast=>effect=cast;
            match.Tick();
            Check(match.CastConvert(12,8),"final turn cast");
            while(match.TickNumber<effect.ImpactTurn)match.Tick();
            int end=effect.ExpiresAt;
            Check(effect.NextPulse+16==end,"final turn setup");
            while(match.TickNumber<end-(finalTurn?1:0))match.Tick();
            wild.X=12;
            match.Tick();
            Check(finalTurn==!wild.IsWild && effect.ExpiresAt==end+(finalTurn?18:0),"expiry pickup or renewal");
            for(int i=0;i<24;i++)match.Tick();
            Check(match.Braves.Count==(finalTurn?2:1),"expired area recruited again");
        }
        Console.WriteLine("Four simultaneous casts passed distinct clocks, seed rotation, final-turn renewal and expiry.");
    }

    internal static void Run()
    {
        var land=new Program.Field(64);
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) land.SetHeight(x,z,256);
        ParallelRecruitment(land);
        var sim=IslandSimulation.CreateFourTribeMatch(land,58,10,new[] { (58f,9f) },
            new[] { (Tribe.Chumara,UnitRole.Shaman,14,10), (Tribe.Dakini,UnitRole.Brave,62,10) },4752);
        // One diagonal is beyond the circle. Include an exact boundary and
        // reject a single raw step beyond it across the map seam.
        sim.StartWildmen(new[] { (62f,10f),(64f,11.75f),(62+1408/512f,10f),(62+1409/512f,10f),(64f,12f) });
        foreach (var p in sim.Wildmen) {p.Activity=WildActivity.Watch; p.ChangesAt=int.MaxValue;}
        Check(!sim.CastConvert(62,10), "accepted turn-zero empty slot");
        sim.Tick();
        var pulses=new List<int>();
        sim.WildmanConverted += (p,owner)=> { Check(owner==Tribe.Blue,"conversion owner");pulses.Add(sim.TickNumber); };
        Check(sim.CheckConvertTarget(float.NaN,10)==IslandSimulation.CastTarget.Blocked &&
            sim.CheckConvertTarget(26,10)==IslandSimulation.CastTarget.OutOfRange,"invalid or far aim");
        int oldCount=sim.Braves.Count, enemies=sim.LivingEnemies;
        Check(sim.CastConvert(62,10) && !sim.CastConvert(62,10) && !sim.CastBlast(62,10), "cast exclusivity");
        for (int i=0;i<7;i++) sim.Tick();
        Check(sim.SpellShots(17)==1 && sim.Braves.Count==oldCount,"early charge or conversion");
        sim.Tick();
        Check(sim.SpellShots(17)==0, "charge at four-cell impact");
        for (int i=0;i<64;i++) sim.Tick();
        Check(pulses.Count==3 && pulses[1]-pulses[0]==8 && pulses[2]-pulses[1]==8,"eight-turn conversion steps");
        Check(sim.Braves.Count==oldCount+3 && sim.LivingEnemies==enemies && sim.Wildmen[3].IsWild && sim.Wildmen[4].IsWild,
            "neutral lookup, wrap, friend and foe");

        var computer=IslandSimulation.CreateFourTribeMatch(land,40,28,new[]{(40f,29f)},
            new[]{(Tribe.Chumara,UnitRole.Shaman,10,10),(Tribe.Matak,UnitRole.Shaman,14,10)},4752);
        computer.StartWildmen(new[] { (12f,10f) }); computer.Wildmen[0].Activity=WildActivity.Watch; computer.Wildmen[0].ChangesAt=int.MaxValue;
        computer.Tick(); int baselineShots=computer.SpellShots(17);
        Check(computer.TryCastNearestConvert(Tribe.Chumara) && !computer.TryCastNearestConvert(Tribe.Chumara) &&
            computer.TryCastNearestConvert(Tribe.Matak),"independent and competing computer casters");
        for (int i=0;i<48;i++) computer.Tick();
        Check(!computer.Wildmen[0].IsWild && computer.LivingEnemies==3 &&
            computer.SpellShots(17)==baselineShots && !computer.TryCastNearestConvert(Tribe.Matak),
            "duplicate recruitment or expenditure from the wrong tribe");
        foreach (var tribe in new[]{Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
        {
            var rival=IslandSimulation.CreateFourTribeMatch(land,40,28,new[]{(40f,29f)},
                new[]{(tribe,UnitRole.Shaman,60,10)},4752);
            rival.StartWildmen(new[]{
                (62+1408/512f,10f),(62-1.75f,10-2f),
                (62+1409/512f,10f),(62f-2f,10f-2f)
            });
            foreach (var person in rival.Wildmen) { person.Activity=WildActivity.Watch; person.ChangesAt=int.MaxValue; }
            rival.Tick();
            Check(rival.CastConvert(tribe,62,10),"rival boundary cast");
            for (int i=0;i<64;i++) rival.Tick();
            Check(rival.Wildmen.Select(p=>p.IsWild).SequenceEqual(new[]{false,false,true,true}),
                "rival disc at the seam");
        }
        Console.WriteLine("Convert passed target range, charge release, human and computer edges, eight-turn succession and rival tribes.");
    }
}
