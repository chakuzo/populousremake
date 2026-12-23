using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Check(bool result,string message)
    {
        if(!result)throw new InvalidOperationException("Skirmish, "+message);
    }

    internal static void Run(string[] args)
    {
        bool Test(string group)=>args.Length==1 || args.Skip(1).Contains(group);
        if(Test("atlas"))
        {
            int count=args.Contains("sweep")?12:1;
            int i=Array.IndexOf(args,"seeds");
            if(i>=0 && (i+1==args.Length || !int.TryParse(args[i+1],out count) || count<1 || count>1000))
                throw new ArgumentException("atlas seeds expects a count from 1 to 1000");
            Geography(count);
        }
        if(Test("map")){ Layout(); Opening(); }
        if(Test("network")){ RoomSetup(); Network(); }
        if(Test("session"))MixedSession();
        if(Test("observer")){WatchMatch(); LiveOrders();}
        if(args.Contains("loopback"))Loopback(args.Contains("hour"));
        if(Test("cadence"))Cadence();
        if(Test("save")){ SaveMatches(); ResumeDuel(); }
        if(Test("training"))Training();
        if(Test("events"))Events();
        if(Test("impacts")){ Impacts(); Rebirth(); }
        if(Test("dragons"))Dragons();
        if(Test("roles"))Callings();
        if(Test("visitors"))Visitors(args);
        if(Test("infiltrations"))Infiltrations(args);
        if(Test("rescue"))Rescue();
        if(Test("council"))Council();
        if(Test("scouting"))Scouting();
        if(Test("schools")){Openings();Schools();ShieldedLanding();}
        if(Test("economy"))EqualEconomy();
        if(Test("towers"))TowerCast();
        if(Test("watch"))BattleWatch();
        if(Test("town")){SchoolExitChecks.Run();IncomeScale();Household();GuardFlag();HouseExits();RaiderAtDoor();MendSchool();}
        if(Test("docks")){WorkshopTimber();PlotEdge();IsolatedPort();CapturedBalloon();WaterEdges();NextConvoy();}
        if(Test("crews")){ Builders();DuelPacing(); }
        if(Test("inputs"))Inputs();
        if(Test("handling")){ AdvanceRoutes(); ContinuousFlight();GuardCircuit();StayForSermon();Bodyguards(); }
        if(Test("strategy"))Strategy();
        if(Test("expeditions"))Crossings(args);
        if(args.Contains("battle"))Battle(args);
        if(args.Contains("difficulty"))Difficulty(args);
        if(args.Contains("trial"))Trials(args);
        if(args.Contains("endgames"))Endgames();
        if(Test("casts"))Casts();
        if(Test("rites")){ Rites();Ritual();RenewTotems(); }
        if(Test("pilgrims")){Pilgrims();LastBeach();ReadyToReturn();}
        if(Test("landings")){SafeArrivals();ChangingCoast();}
        if(Test("deck"))OrdersOnDeck();
        if(Test("escorts"))ActiveEscorts();
        if(Test("breach")){BreachTower();BrokenGround();}
        if(Test("returns"))ReturningRecruits();
        if(Test("tribes")){ Teams(); AlliedMagic(); Village(); }
        Console.WriteLine("Skirmish checks passed.");
    }

    private static void IncomeScale()
    {
        float Gauge(int working)=>IslandSimulation.IncomeGauge((30+working*15)*320/256);
        Check(Gauge(10)<.3f && Gauge(24)>.49f && Gauge(24)<.55f && Gauge(47)<1 &&
            Gauge(48)==1 && Gauge(80)==1 && IslandSimulation.IncomeGauge(0)==0,"income display scale");
    }

    private static float SquaredGap(float x,float z,float x2,float z2) =>
        (x-x2)*(x-x2)+(z-z2)*(z-z2);

    internal static ShoreSeat[] Roster(int total=8,int humans=1,ShorePlayer level=ShorePlayer.Medium)
    {
        var roster=new ShoreSeat[8];
        int[] order={0,4,2,6,1,5,3,7};
        for(int i=0;i<8;i++)
            roster[i]=new ShoreSeat(i<humans?ShorePlayer.Human:i<total?level:ShorePlayer.Closed,0,
                order[i],i,ShoreRules.Colour(i));
        return roster;
    }

    internal static (IslandSimulation sim, Program.Field field) World(ShoreRules rules)
    {
        var map=new EightShores(rules.Seed,rules.Map);
        var field=new Program.Field(map.Size){CellNavigation=true};
        map.Raise(field);
        return (IslandSimulation.CreateShores(field,map,rules),field);
    }

    private static void Opening()
    {
        foreach(int n in new[]{2,3,5,8})
        {
            var (sim,field)=World(new ShoreRules(Roster(n,n)));
            for(int i=0;i<n;i++)
            {
                var home=ShoreMap.Classic.Camp(sim.Shores[i].Start);
                sim.SetViewer((Tribe)i);
                var turns=new HashSet<int>();
                var places=new HashSet<(float,float)>();
                foreach(var person in sim.MyPeople)
                {
                    if(person.Role!=UnitRole.Brave)continue;
                    float dx=person.X-home.x,dz=person.Z-home.z;
                    Check(Math.Abs(dx*dx+dz*dz-3.69f)<.02f && turns.Add(person.FoundingTurn) &&
                        places.Add((person.X,person.Z)),"founding circle and staggered conversion");
                }
                Check(turns.Count==8 && turns.Min()>0 && turns.Max()<48,"founding party count");
            }
            sim.SetViewer(Tribe.Blue);
            for(int t=0;t<195;t++)sim.Tick();
            Check(!sim.SkirmishEnded && sim.Shores.ActiveCount==n,"early verdict");
            for(int i=0;i<n;i++)
            {
                var home=ShoreMap.Classic.Camp(sim.Shores[i].Start);
                var tribe=(Tribe)i;
                Check(sim.TribePopulation(tribe)==9 && sim.ReincarnationOwner(home.x,home.z)==tribe,
                    $"roster {n}, seat {i}");
                int plots=0,docks=0;
                for(int z=-15;z<=10;z++)
                for(int x=-10;x<=10;x++)
                {
                    var p=ShoreMap.Classic.Camp(sim.Shores[i].Start,x,z);
                    if(sim.AssessSettlementPlan(tribe,1,p.x,p.z,0).BlockedCells==0)plots++;
                    if(z<-8 && Math.Abs(x)<=4 && sim.AssessSettlementPlan(tribe,13,p.x,p.z,
                        ShoreMap.Classic.Seaward(sim.Shores[i].Start)).BlockedCells==0)docks++;
                }
                if(n==8)Console.WriteLine($"Seat {i+1} has {plots} home plots and {docks} starting dock plots.");
                Check(plots>=92 && docks>0,$"seat {i+1} has {plots} plots and {docks} docks");
            }
        }
    }

    private static void Layout()
    {
        var slots=Roster(8,8);
        slots[1]=slots[1].With(team:4);
        slots[3]=slots[3].With(team:4);
        slots[7]=slots[7].With(team:4);
        var rules=new ShoreRules(slots);
        slots[7]=slots[7].With(team:2);
        Check(rules.Humans==8 && rules.ActiveCount==8 && rules.StartMask==255 &&
            rules.Allies(Tribe.Dakini,Tribe.Ivory) && rules.Allies(Tribe.Matak,Tribe.Ivory) &&
            rules.Hostile(Tribe.Blue,Tribe.Teal) && !rules.Hostile(Tribe.Blue,Tribe.Neutral),"teams changed");
        void Rejected(ShoreSeat[] seats)
        {
            try{new ShoreRules(seats);}
            catch(ArgumentException){return;}
            throw new InvalidOperationException("Invalid match started.");
        }
        Rejected(Roster(1));
        Rejected(Roster().Select(s=>s.With(team:1)).ToArray());
        Rejected(Roster().Select(s=>s.With(start:1)).ToArray());
        for(int sample=0;sample<41;sample++)
        {
            int seed=sample==0?ShoreRules.StandardSeed:sample*24763;
            var map=new EightShores(seed);
            var field=new Program.Field(128){CellNavigation=true};
            map.Raise(field);
            var sim=IslandSimulation.CreateShores(field,map,new ShoreRules(Roster(8,8),seed));
            var trees=new HashSet<(int,int)>();
            foreach(var t in map.Groves)
                Check(trees.Add((t.x,t.z)) && field.WalkHeight(t.x,t.z)>22,$"tree {t} in seed {seed}");
            Check(map.Wanderers.Count==80 && map.Wanderers.Distinct().Count()==80,"wild population");
            foreach(var p in map.Wanderers)
                Check(!trees.Contains(p) && field.WalkHeight(p.x,p.z)>22,$"wild start {p} in seed {seed}");
            int low=int.MaxValue,high=0;
            for(int i=0;i<8;i++)
            {
                var home=ShoreMap.Classic.Camp(i);
                Check(field.WalkHeight(home.x,home.z)==EightShores.HomeAltitude,"uneven home platform");
                var next=ShoreMap.Classic.Camp((i+1)%8);
                int seat=Array.FindIndex(Roster(8,8),s=>s.Start==i);
                bool dock=false;
                for(int z=-11;z<=-10;z++)for(int x=-3;x<=3;x++)
                {
                    var p=ShoreMap.Classic.Camp(i,x,z);
                    dock|=sim.AssessSettlementPlan((Tribe)seat,13,p.x,p.z,ShoreMap.Classic.Seaward(i)).BlockedCells==0;
                }
                Check(dock,$"blocked port at {home} seed {seed}");
                foreach(var end in new[]{next,ShoreMap.Classic.Shrine(13),ShoreMap.Classic.Shrine(16)})
                {
                    var path=GridRoutes.Find(field,home.x,home.z,end.x,end.z);
                    Check(path!=null && path.Count>10 && path.Count<100 &&
                        path[path.Count-1]==end.x+128*end.z,$"unreachable {end} from {home} seed {seed}");
                    if(end==next)continue;
                    low=Math.Min(low,path.Count);high=Math.Max(high,path.Count);
                }
                Check(map.Groves.Count(t=>Math.Abs(t.x-home.x)<=11 && Math.Abs(t.z-home.z)<=11)==20,
                    $"unequal starting groves at {home}");
            }
            if(sample==0)Console.WriteLine($"Original island, {trees.Count} trees, {low}-{high} steps to the shrines.");
        }
    }
}
