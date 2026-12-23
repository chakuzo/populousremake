using System;
using System.Diagnostics;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void BlockedAssault()
    {
        var (sim,field)=World(new ShoreRules(Roster(2,2)));
        for(int t=0;t<480;t++)sim.Tick();
        var hill=ShoreMap.Classic.Camp(0,-6,2);
        var plain=ShoreMap.Classic.Camp(0,7,2);
        var tower=sim.PlaceSettlementPlan(Tribe.Blue,4,hill.x,hill.z);
        var other=sim.PlaceSettlementPlan(Tribe.Blue,4,plain.x,plain.z);
        Check(tower!=null && other!=null,"two tower plans");
        sim.SetViewer(Tribe.Dakini);
        var guard=sim.MyPeople[0];
        var raiders=new[]{sim.Leader,sim.MyPeople[1]};
        Check(sim.OrderBuildingAttack(guard,other.AssaultTarget),"ordinary approach");
        foreach(var p in raiders)
            Check(sim.OrderBuildingAttack(p,tower.AssaultTarget) && p.IsMoving,"initial assault path");

        // A Volcano left a marked tower plan on top of a cliff in seed
        // 75131. Replan after the terrain change, as a spell would.
        for(int z=hill.z-3;z<=hill.z+3;z++)
        for(int x=hill.x-3;x<=hill.x+3;x++)field.SetHeight(x,z,980);
        foreach(var p in raiders)
        {
            p.Plan(field,sim.TickNumber);
            Check(p.IsWaitingForRoute,"peak isolated from camp");
        }
        Check(sim.SetSteward(Tribe.Dakini,ShorePlayer.Medium),"take over assault");
        for(int t=0;t<8;t++)sim.Tick();
        foreach(var p in raiders)
            Check(p.BuildingTarget==null && p.AttackTarget?.Tribe==Tribe.Blue && p.IsMoving,
                $"abandon unreachable tower, {p.Role}");
        Check(guard.BuildingTarget==other.AssaultTarget && guard.IsMoving,"reachable assault cancelled");
        Console.WriteLine("Army left a blocked tower to hunt a survivor while another assault continued.");
    }

    private static void Strategy()
    {
        BlockedAssault();
        int earlierThan=int.MaxValue;
        foreach(var skill in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var (sim,field)=World(new ShoreRules(Roster(2,1,skill)));
            for(int i=0;i<14000 && !sim.SkirmishEnded;i++)sim.Tick();
            var stats=sim.StrategyOf(Tribe.Dakini);
            Console.WriteLine($"{skill}: first raid {stats.started}, result {sim.TickNumber}, casts {stats.casts}, trained {stats.pupils}.");
            Check(sim.SkirmishEnded && sim.Won(Tribe.Dakini) && !sim.Won(Tribe.Blue) &&
                stats.casts>0 && stats.started>0 && stats.started<earlierThan && stats.pupils>0,
                $"idle opponent vs {skill} at {sim.TickNumber} {stats}");
            // Both advanced planners should put pressure on an idle town
            // before Medium. A larger, later wave can win the faster game.
            if(skill<=ShorePlayer.Medium)earlierThan=stats.started;
        }
        var slots=Roster(8,8);
        for(int i=0;i<8;i++)slots[i]=slots[i].With(team:i==4 ? 0 : (i+1)%3+1);
        var (match,terrain)=World(new ShoreRules(slots));
        match.SetViewer(Tribe.Ivory);
        for(int i=0;i<80;i++)match.Tick();
        Check(match.SetSteward(Tribe.Ivory,ShorePlayer.Medium),"takeover");
        for(int i=0;i<500;i++)match.Tick();
        Check(match.SetSteward(Tribe.Ivory,ShorePlayer.Human) && match.Dwellings.Any(s=>s.Tribe==Tribe.Ivory),"hand back");
        Check(match.Surrender(Tribe.Blue) && !match.Surrender(Tribe.Blue),"surrender once");
        foreach(int slot in new[]{1,2,4,5,7})
        {
            Check(!match.SkirmishEnded && match.Surrender((Tribe)slot),"early team victory");
            for(int i=0;i<30;i++)match.Tick();
        }
        Check(match.SkirmishEnded && match.Won(Tribe.Blue) && match.Won(Tribe.Matak) &&
            match.Won(Tribe.Teal) && !match.Won(Tribe.Ivory) && !match.SkirmishWon,"team result");
        Console.WriteLine("Four difficulty levels, seat takeover and restoration, surrender and allied victory.");
    }

    // The drive option gives the host seat a deterministic computer while
    // testing so that a match can run through to a verdict unattended.
    private static void Battle(string[] args)
    {
        int Option(string key,int fallback)
        {
            int i=Array.IndexOf(args,key);
            return i>=0 ? int.Parse(args[i+1]) : fallback;
        }
        int seats=Option("seats",8),limit=Option("turns",7200);
        int teams=Option("teams",0),seed=Option("seed",7319),every=Option("every",900);
        int difficulty=Option("skill",-1);
        var map=new ShoreMap((ShoreLayout)Option("layout",0),(ShoreScale)Option("scale",0),Option("camps",8),!args.Contains("plain"));
        var lobby=new ShoreLobby("Host",false);
        lobby.SetMap(map,false);
        var roster=Roster(seats);
        for(int i=0;i<8;i++)roster[i]=roster[i].With(start:lobby.Seats[i].Start);
        ShorePlayer Level(int i)=>(ShorePlayer)((int)ShorePlayer.Easy+(difficulty<0 ? i%4 : difficulty));
        for(int i=0;i<seats;i++)
            roster[i]=roster[i].With(player:i==0?ShorePlayer.Human:Level(i),team:teams>0 ? i%teams+1 : 0);
        var (sim,field)=World(new ShoreRules(roster,seed,map:map));
        var clock=Stopwatch.StartNew();
        if(args.Contains("drive"))sim.SetSteward(Tribe.Blue,Level(0));
        sim.SetViewer((Tribe)Option("view",0));
        sim.ShrineClaimed+=(t,id)=>Console.WriteLine($"{sim.TickNumber} {t} took {id}");
        int deaths=0,births=0,graduates=0;
        sim.UnitDied+=p=>deaths++;
        sim.PersonAdded+=p=>births++;
        sim.SettlementTrained+=(p,q)=>graduates++;
        for(int t=0;t<limit && !sim.SkirmishEnded;t++)
        {
            sim.Tick();
            if(t%every==every-1 || t==limit-1 || sim.SkirmishEnded)
            {
                Console.Write($"{sim.TickNumber,6}t {clock.ElapsedMilliseconds,6}ms ");
                for(int i=0;i<seats;i++)
                {
                    var tribe=(Tribe)i;
                    var stats=sim.StrategyOf(tribe);
                    int roofs=sim.Dwellings.Count(p=>p.Tribe==tribe && p.Complete);
                    Console.Write($" {sim.TribePopulation(tribe)}/{roofs}/{stats.attacks}/{stats.casts}");
                }
                Console.WriteLine($" +{births} -{deaths} trained {graduates}");
            }
        }
        if(args.Contains("detail"))
        {
            for(int i=0;i<seats;i++)
            {
                var tribe=(Tribe)i;
                if(sim.TribeDefeated(tribe))continue;
                sim.SetViewer(tribe);
                Console.WriteLine($"{tribe} camp {map.Camp(roster[i].Start)}");
                foreach(var p in sim.MyPeople.Prepend(sim.Leader).Where(p=>p.IsAlive && !p.IsGhost))
                    Console.WriteLine($"  {p.Role} {p.X:0},{p.Z:0} to {(p.HasDestination?$"{p.GoalX},{p.GoalZ}":"-")} {(p.IsInvisible?"invisible":p.IsDisguised?"masked":p.Boat!=null?"sailing":p.BoardingBoat!=null?"boarding":p.IsInsideHut?"inside":p.InCombat?"fight":p.IsMoving?"walking":p.IsWaitingForRoute?"waiting":"idle")} {p.AttackTarget?.Tribe}");
                foreach(var b in sim.Boats.Where(b=>b.Tribe==tribe && b.Passengers.Count>0))
                    Console.WriteLine($"  Boat {b.X:0},{b.Z:0} life {b.Life} stranded {b.Stranded} {b.Passengers.Count} passengers landing {b.Landing.Count} {(b.Route!=null?$"{b.NextCell}/{b.Route.Count}":"-")}");
            }
        }
        Console.WriteLine($"Verdict {sim.WinningSide}. First raids "+
            string.Join(" ",Enumerable.Range(0,seats).Select(i=>sim.StrategyOf((Tribe)i).started)));
        if(args.Contains("verdict"))Check(sim.SkirmishEnded,"did not finish");
        if(sim.SkirmishEnded)
            for(int i=0;i<seats;i++)
                Check(sim.TribeDefeated((Tribe)i) || sim.Won((Tribe)i),"ended with a surviving enemy");
    }
}
