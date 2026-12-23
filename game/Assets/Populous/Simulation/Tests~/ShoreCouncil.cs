using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Council()
    {
        // The camps still look identical before the first decision. A
        // caretaker installed a turn late must already be detectable.
        var rules=new ShoreRules(Roster(2,2));
        var (early,_)=World(rules);
        var (late,_)=World(rules);
        early.SetSteward(Tribe.Dakini,ShorePlayer.Brutal);
        early.Tick();
        late.Tick();
        late.SetSteward(Tribe.Dakini,ShorePlayer.Brutal);
        Check(early.ShoreDigest()!=late.ShoreDigest(),"missed an AI timing mismatch");
        early.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        early.SetSteward(Tribe.Dakini,ShorePlayer.Brutal);
        Check(early.ShoreDigest()==late.ShoreDigest(),"equal AI decisions must match");

        // An order given on deck must use real spell stock and leave
        // the landing in progress, including for the first seat.
        foreach(var seat in new[]{Tribe.Blue,Tribe.Dakini})
        {
            var (game,field)=World(new ShoreRules(Roster(2,2)));
            for(int i=0;i<90;i++)game.Tick();
            for(int z=10;z<=30;z++)
            for(int x=6;x<=35;x++)field.SetHeight(x,z,x<16 || x>27?64:0);
            game.SetViewer(seat);
            var sailor=game.Leader;
            (sailor.X,sailor.Z)=(15,20);
            var ship=game.LaunchVehicle(seat,1,17,20);
            Check(game.Orders.OrderBoard(sailor,ship),"deck boarding");
            for(int t=0;t<80 && sailor.Boat==null;t++)game.Tick();
            Check(sailor.Boat==ship && game.OrderDisembark(ship,31,20),"crossing order");
            var enemy=seat==Tribe.Blue ? Tribe.Dakini : Tribe.Blue;
            var target=game.LeaderOf(enemy);
            (target.X,target.Z)=(14,21);
            game.GrantHeadShot(3);
            int impact=0;
            game.LightningStarted+=shot=>impact=shot.ImpactTurn;
            Check(game.SetSteward(seat,ShorePlayer.Brutal),"take the helm");
            game.SetViewer(enemy);
            for(int t=0;t<8 && impact==0;t++)game.Tick();
            Check(impact>0 && sailor.Boat==ship && ship.Landing.Count>0,$"{seat} failed to cast in transit");
            while(game.TickNumber<impact+3)game.Tick();
            game.SetViewer(seat);
            Check(!target.IsAlive && game.SpellShots(3)==0,"bolt impact and payment");
            for(int t=0;t<240 && (sailor.Boat!=null || sailor.IsAirborne || sailor.X<27);t++)game.Tick();
            Check(sailor.Boat==null && sailor.IsAlive && !sailor.IsAirborne && sailor.X>=27,$"{seat} lost the landing");
        }
        Console.WriteLine("Both Shamans used a paid Lightning strike on deck and completed the crossing.");

        var levels=new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal};
        foreach(var level in levels)
        {
            // An empty tower gets a temporary watch. A stationed Fire
            // Warrior should never be evicted just to give her a turn.
            foreach(bool occupied in new[]{false,true})
            {
                var (game,_)=World(new ShoreRules(Roster(2),training:true));
                var owner=Tribe.Dakini;
                game.SetSteward(owner,ShorePlayer.Human);
                game.SetViewer(owner);
                for(int t=0;t<96;t++)game.Tick();
                var tower=game.Dwellings.Single(site=>site.Tribe==owner && site.Model==4);
                var sentry=tower.Garrison;
                Check(sentry!=null,"practice tower not staffed");
                if(!occupied)Check(game.Orders.OrderExitTower(sentry),"clear the tower");
                var leader=game.LeaderOf(owner);
                float x=leader.X,z=leader.Z;
                game.SetSteward(owner,level);
                game.SetViewer(Tribe.Blue);
                int enter=-1,exit=-1;
                bool walked=false;
                for(int t=0;t<472;t++)
                {
                    game.Tick();
                    if(!leader.InGuardTower && leader.IsMoving &&
                       ((x-leader.X)*(x-leader.X)+(z-leader.Z)*(z-leader.Z)>1))walked=true;
                    if(leader.InGuardTower && enter<0)enter=t;
                    if(!leader.InGuardTower && enter>=0 && exit<0)exit=t;
                }
                Check(walked,$"{level} never left the centre");
                if(occupied)Check(tower.Garrison==sentry && enter<0,"unnecessary eviction");
                else Check(enter>=0 && exit>=enter+60,$"{level} watch {enter} to {exit}");
            }
        }
        // Seed a single visible straggler near the caster and a larger
        // gathering farther away. Neither policy is granted extra casts.
        foreach(var level in levels)
        {
            var (game,_)=World(new ShoreRules(Roster(2,2)));
            var camp=ShoreMap.Classic.Camp(0);
            game.StartWildmen(new (float,float)[]{(camp.x-3,camp.z),(camp.x+5,camp.z),
                (camp.x+8,camp.z),(camp.x+7,camp.z+1),(camp.x+7,camp.z-1)});
            game.SetSteward(Tribe.Blue,level);
            WildConversion first=null;
            game.ConvertStarted+=cast=>first??=cast;
            for(int t=0;t<50 && first==null;t++)game.Tick();
            Check(first!=null && (level==ShorePlayer.Easy ? first.X<camp.x : first.X>camp.x+4),
                $"{level} missed the expected first conversion");
            Check(game.SpellShots(17)==1,"opening conversion exceeded the initial balance");
        }
        Console.WriteLine("Four living camps, occupied and empty towers, first conversion and opening balances passed.");
        ReliefColumn();
    }

    private static void ReliefColumn()
    {
        var roster=Roster(3,3);
        roster[0]=roster[0].With(team:1);
        (roster[2],roster[4])=(roster[2].With(team:1,start:1),roster[4].With(start:2));
        var rules=new ShoreRules(roster);
        var town=rules.Map.Camp(roster[2].Start);
        // First discover the departure turn in an ordinary game, then
        // replay it with the same enemy force, hidden or in plain sight.
        int first=0;
        foreach(string visit in new[]{"none","hidden","scout","visible"})
        {
            var (game,_)=World(rules);
            game.SetSteward(Tribe.Blue,ShorePlayer.Brutal);
            if(visit=="none")
            {
                while(game.TickNumber<3600 && game.StrategyOf(Tribe.Blue).started==0)game.Tick();
                first=game.StrategyOf(Tribe.Blue).started;
                Check(first>0,"no land column");
            }
            else
            {
                while(game.TickNumber<first)game.Tick();
                var intruders=game.Enemies.Where(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Brave).Take(visit=="scout"?0:2)
                    .Append(game.LeaderOf(Tribe.Dakini)).ToArray();
                for(int i=0;i<intruders.Length;i++)
                {
                    (intruders[i].X,intruders[i].Z)=(town.x+6,town.z+i);
                    intruders[i].IsInvisible=visit=="hidden";
                }
                game.Tick();
            }
            Check(game.StrategyOf(Tribe.Blue).started==first,"unexpected delay to team raid");
            var orders=game.MyPeople.Where(p=>p.CommandList?.Current.Action==FollowerAction.Advance)
                .Select(p=>p.CommandList.Current).ToArray();
            // Troops already in the field keep their orders. Check the destination of the fresh column.
            Check(orders.Length>0 && orders.Any(p=>(p.X,p.Z)==town)==(visit=="visible"),
                $"team relief against {visit} force ({orders.Length} orders at {first})");
        }
        Console.WriteLine("Allied relief dispatched against a visible attack only.");
    }

    // Slow replay set. These openings led to stranded prayer parties,
    // a siege that stopped at a blocked crossing or two towns pinned
    // by a Priest. Use both live controllers and require a real verdict.
    private static void Endgames()
    {
        foreach(var (layout,scale,seed,rotation) in new[]{
            (ShoreLayout.Straits,ShoreScale.Compact,443,3),
            (ShoreLayout.Straits,ShoreScale.Compact,471242,4),
            (ShoreLayout.Straits,ShoreScale.Compact,112083,6),
            (ShoreLayout.Ring,ShoreScale.Compact,112083,1),
            (ShoreLayout.Straits,ShoreScale.Vast,443,5),
            (ShoreLayout.Heartland,ShoreScale.Vast,31278,6)})
            Finish(layout,scale,seed,rotation,ShorePlayer.Brutal,ShorePlayer.Brutal);

        // A displaced town, a survivor beyond a cliff and an empty plan
        // repeatedly distracting an army in the 154 trials.
        Finish(ShoreLayout.Straits,ShoreScale.Compact,374632,2,ShorePlayer.Brutal,ShorePlayer.Hard);
        Finish(ShoreLayout.Ocean,ShoreScale.Compact,374632,3,ShorePlayer.Hard,ShorePlayer.Brutal);
        Finish(ShoreLayout.Straits,ShoreScale.Compact,563000,6,ShorePlayer.Medium,ShorePlayer.Hard);
        Finish(ShoreLayout.Straits,ShoreScale.Compact,563000,6,ShorePlayer.Brutal,ShorePlayer.Hard);
        Finish(ShoreLayout.Straits,ShoreScale.Standard,225579,0,ShorePlayer.Medium,ShorePlayer.Easy,false);
        Finish(ShoreLayout.Archipelago,ShoreScale.Compact,479028,2,ShorePlayer.Easy,ShorePlayer.Medium);

        // Eight-player games with a lost Spy route and a contested
        // refuge. Preserve the original seats and time limit.
        FinishEight(ShoreLayout.Ring,ShoreScale.Compact,785040,5,
            ShorePlayer.Hard,ShorePlayer.Easy,ShorePlayer.Hard,ShorePlayer.Brutal,
            ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Brutal,ShorePlayer.Medium);
        FinishEight(ShoreLayout.Archipelago,ShoreScale.Epic,755566,2,
            ShorePlayer.Easy,ShorePlayer.Hard,ShorePlayer.Brutal,ShorePlayer.Easy,
            ShorePlayer.Medium,ShorePlayer.Brutal,ShorePlayer.Medium,ShorePlayer.Hard);

        static void FinishEight(ShoreLayout layout,ShoreScale scale,int seed,int rotation,params ShorePlayer[] levels)
        {
            var map=new ShoreMap(layout,scale,8,true);
            var lobby=new ShoreLobby("Host",false);
            lobby.SetMap(map,false);
            var seats=Roster();
            for(int i=0;i<8;i++)
                seats[i]=seats[i].With(start:(lobby.Seats[i].Start+rotation)%8,player:i==0?ShorePlayer.Human:levels[i]);
            var (sim,_)=World(new ShoreRules(seats,seed,map:map));
            Check(sim.SetSteward(Tribe.Blue,levels[0]),"eight controllers required");
            while(!sim.SkirmishEnded && sim.TickNumber<85000)sim.Tick();
            Check(sim.SkirmishEnded && Enumerable.Range(0,8).Count(i=>sim.Won((Tribe)i))==1,
                $"unfinished free-for-all on {layout} {scale}, seed {seed}, rotation {rotation}");
            Console.WriteLine($"{layout} {scale} {seed} eight tribes ended on turn {sim.TickNumber}.");
        }

        static void Finish(ShoreLayout layout,ShoreScale scale,int seed,int rotation,
            ShorePlayer host,ShorePlayer guest,bool totems=true)
        {
            var map=new ShoreMap(layout,scale,8,totems);
            var seats=Roster(2,1,guest);
            for(int i=0;i<8;i++)seats[i]=seats[i].With(start:(seats[i].Start+rotation)%8);
            var (sim,_)=World(new ShoreRules(seats,seed,map:map));
            Check(sim.SetSteward(Tribe.Blue,host),"duel takes two controllers");
            while(!sim.SkirmishEnded && sim.TickNumber<64000)sim.Tick();
            Check(sim.SkirmishEnded && sim.Won(Tribe.Blue)!=sim.Won(Tribe.Dakini),
                $"unfinished {layout} {scale}, seed {seed}, rotation {rotation}");
            Console.WriteLine($"{layout} {scale} {seed} {host}/{guest} ended on turn {sim.TickNumber}.");
        }
    }
}
