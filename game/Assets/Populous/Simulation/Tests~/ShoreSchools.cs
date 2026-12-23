using System;
using System.Linq;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // These fixtures only exist in the offline runner. Use the real
        // census, construction plans and graduate events for decisions.
        internal void PlacePicket(UnitRole role,int offset,bool hidden,Tribe tribe=Tribe.Dakini)
        {
            var p=Shores.Map.Camp(Shores[tribe].Start,offset-2,5);
            var picket=new SimUnit(role,p.x,p.z,world.Size,tribe,this);
            picket.SetLife(RollFollowerLife(role));
            picket.IsInvisible=hidden;
            AddSettlementPerson(picket);
        }

        internal (int first,int second,int siege) ReviewOpening()
        {
            using var scope=As(Tribe.Blue);
            return stewards[0].ReviewOpening();
        }

        internal bool AvoidsAlliedArea(SimUnit unit)
        {
            using var scope=As(Tribe.Blue);
            return stewards[0].AvoidsAlliedArea(unit);
        }

        internal void ReturningFleet(int departed=4)=>stewards[(int)Tribe.Blue].Raids=departed;

        internal bool WantsAnotherShooter()
        {
            using var scope=As(Tribe.Blue);
            return stewards[0].WantsAnotherShooter();
        }

        internal void AfterSupport(int model,int clock)
        {
            using var scope=As(Tribe.Blue);
            int before=TickNumber;
            try
            {
                TickNumber=clock;
                stewards[0].AfterSupport(model);
            }
            finally { TickNumber=before; }
        }

        internal bool BlockadeBudget(int clock,int raids)
        {
            int original=TickNumber;
            using var scope=As(Tribe.Blue);
            try
            {
                TickNumber=clock;
                return stewards[0].BlockadeBudget(raids);
            }
            finally {TickNumber=original;}
        }

        internal void ReviewCharges()
        {
            using var scope=As(Tribe.Blue);
            stewards[0].ReviewCharges();
        }

        internal void TestFlight(SimBoat ship,int raids,int clock,int wait,bool defend)
        {
            int original=TickNumber;
            using var scope=As(Tribe.Blue);
            try
            {
                TickNumber=clock;
                ship.TravelStart=clock-wait;
                stewards[0].TestFlight(raids,defend);
            }
            finally { TickNumber=original; }
        }

        internal int TestSailing(SimBoat ship,int raids,int clock)
        {
            // Isolate the departure decision. Give an actual boarded
            // boat a late-game clock without fast-forwarding combat.
            int original=TickNumber;
            using var scope=As(Tribe.Blue);
            try
            {
                TickNumber=clock;
                return stewards[0].TestSailing(ship,raids);
            }
            finally { TickNumber=original; }
        }

        private sealed partial class ShoreSteward
        {
            internal (int first,int second,int siege) ReviewOpening()
            {
                sim.SetAllSpellCharging(false,false);
                ChooseSpecialty();
                return Plan;
            }

            internal bool AvoidsAlliedArea(SimUnit unit)=>UnsafeArea(unit.X,unit.Z,4);

            internal bool WantsAnotherShooter()
            {
                Census();
                Survey();
                opponent=Tribe.Dakini;
                return TrainingPriority(UnitRole.Firewarrior,roles[(int)UnitRole.Firewarrior])>0;
            }

            internal void AfterSupport(int model)
            {
                Census();
                lastTactic=model;
                ChooseRunes();
            }

            internal bool BlockadeBudget(int raids)
            {
                Raids=raids;
                Census();
                ChooseRunes();
                return BreakBlockade;
            }

            internal void ReviewCharges()
            {
                Census();
                ChargeForBattle(false);
            }

            internal void TestFlight(int departed,bool defend)
            {
                opponent=Tribe.Dakini;
                Raids=departed;
                if(defend)RecallDefenders();
                else if(AirFront)FlyPastFront();
            }

            internal int TestSailing(SimBoat boat,int departed)
            {
                home=(10,40);
                Raids=departed;
                flotilla.Add(boat);
                return SendFleet((35,40)) && Raids==departed+1 ? nextRaid-turn : -1;
            }
        }
    }
}

internal static partial class ShoreChecks
{
    private static void Openings()
    {
        foreach(var skill in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard})
        {
            var plans=new System.Collections.Generic.HashSet<(int,int,int)>();
            var options=new System.Collections.Generic.HashSet<int>();
            for(int n=0;n<ShoreRules.OpeningCount;n++)
            {
                var roster=Roster(3,3);
                roster[0]=roster[0].With(team:1);
                roster[1]=roster[1].With(team:1);
                var (sim,_)=World(new ShoreRules(roster,openingOffset:n));
                Check(sim.SetSteward(Tribe.Blue,skill),"choose opening");
                var trio=sim.ReviewOpening();
                Check(plans.Add(trio) && trio.first!=trio.second && trio.siege is 4 or 8 or 10 or 14,
                    $"{skill} repeated or invalid plan {trio}");
                Check(sim.IsChargingSpell(trio.first) && sim.SpellShots(trio.first)==0 &&
                    !sim.IsChargingSpell(trio.second),"first charge must come from normal income");
                Check(sim.AvoidsAlliedArea(sim.LeaderOf(Tribe.Dakini)) &&
                    !sim.AvoidsAlliedArea(sim.LeaderOf((Tribe)2)),"siege safety for allies");
                options.Add(trio.first);
            }
            Check(options.Count>=6,"insufficient variety on the same map");
        }
        Console.WriteLine("Eight distinct openings for each lower difficulty on fixed terrain. Allied positions protected.");
    }

    private static void Schools()
    {
        foreach(var (level,layout,opening) in new[]{
            (ShorePlayer.Easy,ShoreLayout.Crown,"1,1,7"),
            (ShorePlayer.Medium,ShoreLayout.Crown,"1,1,7"),
            (ShorePlayer.Hard,ShoreLayout.Crown,"1,1,5,7"),
            (ShorePlayer.Brutal,ShoreLayout.Crown,"1,1,1,1,5,8"),
            (ShorePlayer.Brutal,ShoreLayout.Ocean,"5,8,1,1,13")})
        {
            var map=new ShoreMap(layout,ShoreScale.Compact,8,true);
            // A single idle opponent may fall to the first landing
            // before the 3,000-turn school observation is over.
            var (sim,_)=World(new ShoreRules(Roster(4,4),7319,map:map));
            var graduates=new int[6];
            sim.SettlementTrained+=(_,p)=>{if(p.Tribe==Tribe.Blue)graduates[(int)p.Role]++;};
            Check(sim.SetSteward(Tribe.Blue,level),"opening controller");
            int maxProjects=0;
            for(int t=0;t<3000;t++)
            {
                sim.Tick();
                int active=sim.Dwellings.Count(d=>d.Tribe==Tribe.Blue && !d.Complete && !d.Dismantling);
                maxProjects=Math.Max(maxProjects,active);
            }
            Check(!sim.SkirmishEnded,"training window ended after victory");
            int expected=level==ShorePlayer.Easy ? 1 : level==ShorePlayer.Brutal ? 6 : 2;
            Check(maxProjects==expected,$"{level} {layout} had {maxProjects} projects, expected {expected}");
            var plans=string.Join(",",sim.Dwellings.Where(d=>d.Tribe==Tribe.Blue).Select(d=>d.IsHouse?1:d.Model));
            Check((plans+",").StartsWith(opening+",",StringComparison.Ordinal),$"{level} {layout} planned {plans}");
            int graduatesOfFirstType=graduates[(int)(level>=ShorePlayer.Hard?UnitRole.Preacher:UnitRole.Warrior)];
            Check(graduatesOfFirstType>0,$"{level} {layout} did not train a follower");
            if(level==ShorePlayer.Easy)
            {
                Check(sim.Dwellings.Any(d=>d.Tribe==Tribe.Blue && d.Model==5) &&
                    sim.Dwellings.Any(d=>d.Tribe==Tribe.Blue && d.Model==8) &&
                    graduates[(int)UnitRole.Preacher]+graduates[(int)UnitRole.Firewarrior]>0,
                    $"Easy stayed on a Warrior-only plan {plans}, trained {string.Join(",",graduates)}");
            }
            if(level==ShorePlayer.Brutal)
                Check(graduatesOfFirstType>=2 && graduates[(int)UnitRole.Firewarrior]>0 && graduates[(int)UnitRole.Warrior]==0,
                    $"{layout} {string.Join(",",graduates)} unexpected graduates");
            Console.WriteLine($"{level} {layout} planned {plans}, peak {maxProjects}, trained {string.Join(",",graduates)}.");
        }

        foreach(var (visible,priest,expect) in new[]{(4,false,true),(4,true,false),(3,false,false)})
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2)));
            for(int i=0;i<4;i++)sim.PlacePicket(UnitRole.Firewarrior,i,i>=visible);
            sim.PlacePicket(UnitRole.Preacher,4,!priest);
            sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal);
            for(int t=0;t<1500;t++)sim.Tick();
            bool counter=sim.Dwellings.Any(site=>site.Model==7 && site.Tribe==Tribe.Blue);
            Check(counter==expect,$"Warrior school against {visible} visible Fire Warriors, Priest visible {priest}");
        }
        foreach(bool hidden in new[]{false,true})
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2)));
            for(int i=0;i<90;i++)sim.Tick();
            // With at least 15 people the ordinary population target
            // would train a third even if the Priest were hidden.
            for(int i=0;i<10;i++)
                sim.PlacePicket(i<2 ? UnitRole.Firewarrior : UnitRole.Brave,i,false,Tribe.Blue);
            sim.PlacePicket(UnitRole.Preacher,1,hidden);
            Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"reserve controller");
            Check(sim.WantsAnotherShooter()==!hidden,$"third Fire Warrior against a hidden Priest {hidden}");
        }
        Console.WriteLine("Brutal reads the exposed line and ignores hidden troops.");
    }

    private static void WatchTheChannel()
    {
        foreach(bool visible in new[]{false,true})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Compact,8,true);
            var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
            for(int i=0;i<90;i++)sim.Tick();
            for(int z=10;z<=30;z++)
            for(int x=6;x<=35;x++)field.SetHeight(x,z,x<16 || x>27?64:0);
            var riders=new[]{sim.Leader,sim.Braves[0],sim.Braves[1]};
            var ship=sim.LaunchVehicle(Tribe.Blue,1,17,20);
            foreach(var person in riders)
            {
                (person.X,person.Z)=(15,20);
                Check(sim.Orders.OrderBoard(person,ship),"board the crossing");
            }
            for(int i=0;i<80 && ship.Passengers.Count<3;i++)sim.Tick();
            Check(ship.Passengers.Count==3 && sim.OrderDisembark(ship,31,20),"send the landing party");
            for(int i=0;i<60 && ship.X<19;i++)sim.Tick();
            Check(ship.X>=19 && ship.X<25 && ship.X>ship.PreviousX,"test boat must be moving");
            foreach(var person in riders)person.IsInvisible=!visible;
            sim.SetViewer(Tribe.Dakini);
            (sim.Leader.X,sim.Leader.Z)=(28,20);
            sim.GrantHeadShot(3);
            bool fired=false;
            float lead=0;
            sim.LightningStarted+=bolt=>
            {
                if(bolt.Owner!=Tribe.Dakini)return;
                fired=true;
                lead=bolt.TargetX-ship.X;
            };
            Check(sim.SetSteward(Tribe.Dakini,ShorePlayer.Brutal),"defend the far shore");
            for(int i=0;i<10 && !fired;i++)sim.Tick();
            Check(fired==visible && (!fired || lead>0 && lead<3),
                $"crossing visible {visible}, fired {fired}, lead {lead}, hull {ship.X},{ship.Z}");
            if(visible)
            {
                for(int i=0;i<50;i++)sim.Tick();
                Check(sim.SpellShots(3)==0,"the shore used a real Lightning charge");
                Console.WriteLine($"Brutal led the moving crew by {lead:F2} cells and spent one Lightning.");
            }
        }
    }

    private static void LandingRoutes()
    {
        const int minute=60*IslandSimulation.TicksPerSecond;
        const int late=20*minute;
        foreach(var (level,raids,clock,cut,expected,interval) in new[]{
            (ShorePlayer.Easy,8,40*minute,false,40,1880),
            (ShorePlayer.Medium,1,8*minute,false,40,1385),
            (ShorePlayer.Medium,2,8*minute,false,40,440),
            (ShorePlayer.Medium,8,35*minute-1,false,40,440),
            (ShorePlayer.Medium,8,35*minute,false,52,440),
            (ShorePlayer.Medium,10,35*minute,true,40,440),
            (ShorePlayer.Hard,1,8*minute,false,40,890),
            (ShorePlayer.Hard,2,8*minute,false,40,250),
            (ShorePlayer.Hard,7,25*minute,false,40,250),
            (ShorePlayer.Hard,8,25*minute-1,false,40,250),
            (ShorePlayer.Hard,8,25*minute,false,52,250),
            (ShorePlayer.Brutal,1,late,false,40,890),
            (ShorePlayer.Brutal,7,late-1,false,40,890),
            (ShorePlayer.Brutal,6,late,false,40,24),
            (ShorePlayer.Brutal,7,late,false,28,24),
            (ShorePlayer.Brutal,8,late,false,52,24),
            (ShorePlayer.Brutal,7,late,true,40,24)})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Compact,8,true);
            var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
            for(int t=0;t<90;t++)sim.Tick();
            // The north beach may be a small island. Troops
            // must be able to reach the town after landing.
            for(int z=17;z<=62;z++)
            for(int x=6;x<=55;x++)
            {
                bool land=x<16 || x>27;
                if(cut && x>27 && z<36)land=x<46 && z>21 && z<33;
                field.SetHeight(x,z,land ? 64 : 0);
            }
            var ship=sim.LaunchVehicle(Tribe.Blue,1,17,40);
            var sailor=sim.Braves[0];
            (sailor.X,sailor.Z)=(15,40);
            Check(sim.Orders.OrderBoard(sailor,ship),"launch a crew");
            for(int i=0;i<80 && ship.Passengers.Count==0;i++)sim.Tick();
            Check(ship.Passengers.Count==1 && sim.SetSteward(Tribe.Blue,level),"crew aboard");
            int delay=sim.TestSailing(ship,raids,clock);
            Check(delay==interval && ship.InlandX==35 && ship.InlandZ==expected && ship.Landing.Contains(sailor),
                $"{level}, {raids}, {clock}, cut {cut}, target {ship.InlandX},{ship.InlandZ}, next {delay}");
        }
        Console.WriteLine("Verified landing times, reachable beaches and reinforcement intervals for all four levels.");
    }

    private static void ReinforceByAir()
    {
        const int late=20*60*IslandSimulation.TicksPerSecond;
        foreach(var (level,raids,clock,mission) in new[]{
            (ShorePlayer.Hard,7,late,"wait"),
            (ShorePlayer.Brutal,6,late,"wait"),
            (ShorePlayer.Brutal,7,late-1,"wait"),
            (ShorePlayer.Brutal,7,late,"collect"),
            (ShorePlayer.Brutal,7,late,"return"),
            (ShorePlayer.Brutal,7,late,"divert"),
            (ShorePlayer.Brutal,7,late,"recall"),
            (ShorePlayer.Brutal,7,late,"flank"),
            (ShorePlayer.Brutal,7,late,"flood")})
        {
            var map=new ShoreMap(ShoreLayout.Crown,ShoreScale.Compact,8,true);
            var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
            for(int t=0;t<90;t++)sim.Tick();
            var home=map.Camp(sim.Shores[Tribe.Blue].Start);
            int rival=sim.Shores[Tribe.Dakini].Start;
            var target=map.Camp(rival);
            var flank=map.Camp(rival,6,-6);
            for(int z=-7;z<=7;z++)
            for(int x=-7;x<=7;x++)field.SetHeight(target.x+x,target.z+z,64);
            if(mission=="flood")
            {
                for(int z=-2;z<=2;z++)
                for(int x=-2;x<=2;x++)field.SetHeight(flank.x+x,flank.z+z,0);
                Check(field.WalkHeight(flank.x,flank.z)<=field.WaterHeight,"submerged landing cell");
            }

            var ship=sim.LaunchVehicle(Tribe.Blue,3,home.x,home.z);
            bool escort=mission is "flank" or "flood";
            bool away=mission is "divert" or "recall";
            var pilot=away ? sim.Leader : sim.Braves[0];
            Check(sim.Orders.OrderBoard(pilot,ship),"pilot boarding");
            if(escort)Check(sim.Orders.OrderBoard(sim.Leader,ship),"Shaman boarding");
            for(int t=0;t<120 && ship.Passengers.Count<(escort?2:1);t++)sim.Tick();
            Check(ship.Passengers.Contains(pilot) && ship.Passengers.Count==(escort?2:1),"air crew aboard");
            if(away)
            {
                Check(sim.OrderBoatMove(ship,map.Centre,map.Centre),"fly to mid-channel");
                for(int t=0;t<900 && ship.Route!=null;t++)sim.Tick();
                Check(ship.Route==null && ship.Landing.Count==0 && sim.Leader.Boat==ship,"idle Shaman in flight");
            }
            Check(sim.SetSteward(Tribe.Blue,level),"ground commander");
            sim.TestFlight(ship,raids,clock,away || mission=="return"?720:110,mission=="recall");
            if(mission is "wait" or "collect")
            {
                Check(ship.Landing.Count==0 && (sim.Leader.BoardingBoat==ship)==(mission=="collect"),
                    $"{level} {raids} {clock} {mission} passenger order");
                continue;
            }
            // No one has built yet. A fallback follows a visible survivor
            // near the opposing camp instead of targeting an empty plot.
            var dest=(ship.InlandX,ship.InlandZ);
            bool safe=mission is "flood" or "divert" ? dest!=flank && field.WalkHeight(dest.InlandX,dest.InlandZ)>field.WaterHeight &&
                Math.Abs(dest.InlandX-target.x)<=4 && Math.Abs(dest.InlandZ-target.z)<=4 : dest==(escort?flank:home);
            Check(safe && ship.Landing.Contains(pilot) && (!escort || ship.Landing.Contains(sim.Leader)),
                $"{mission} landing at {dest}, home {home}, flank {flank}, opponent {target}");
        }
        Console.WriteLine("Brutal collected a second rider, recovered interrupted flights and avoided a flooded flank.");
    }

    private static void SiegeBudget()
    {
        // A healthy town can commit to the more expensive cast once an
        // opening spell has seen play. It must still earn the whole shot.
        foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        for(int draw=0;draw<ShoreRules.OpeningCount;draw++)
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2),openingOffset:draw));
            for(int t=0;t<70;t++)sim.Tick();
            Check(sim.SetSteward(Tribe.Blue,level),"select siege controller");
            var plan=sim.ReviewOpening();
            sim.GrantHeadShot(2);
            var home=sim.Shores.Map.Camp(0);
            bool Focused(int last,int turn)
            {
                sim.AfterSupport(last,turn);
                return sim.IsChargingSpell(plan.siege) && !sim.IsChargingSpell(3) &&
                    !sim.IsChargingSpell(plan.first) && !sim.IsChargingSpell(plan.second);
            }
            bool lower=level!=ShorePlayer.Brutal;
            int ready=plan.first;
            Check(!Focused(ready,1600),"small town tied up all its income");
            for(int i=0;i<8;i++)sim.LandGuard(UnitRole.Warrior,(home.x+i%4,home.z+3+i/4));
            Check(!Focused(-1,1600),"skipped opening support");
            Check(Focused(ready,1600)==lower,$"{level} follow-up after support in plan {draw}");
            Check(sim.SpellShots(plan.siege)==0,"follow-up granted an unpaid shot");
            var rival=sim.LeaderOf(Tribe.Dakini);
            var away=(rival.X,rival.Z);
            (rival.X,rival.Z)=(sim.Leader.X+2,sim.Leader.Z);
            Check(!Focused(ready,1600),"an immediate threat did not interrupt saving");
            (rival.X,rival.Z)=away;
            sim.GrantHeadShot(plan.siege);
            Check(!Focused(ready,1600) && sim.SpellShots(plan.siege)==1,"saved for a second siege shot");
        }
        Console.WriteLine("Follow-up spells respected the opening, income, reserve and nearby threats in all eight draws.");
    }

    private static void BudgetForShield()
    {
        // Use the ordinary starting book. Check the AI moves the
        // income stream without handing itself the missing charge.
        foreach(var level in new[]{ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2)));
            Check(sim.SetSteward(Tribe.Blue,level),"budget controller");
            sim.ReviewCharges();
            Check(sim.SpellShots(3)==0 && sim.IsChargingSpell(3),"first fund Lightning");
            sim.GrantHeadShot(3);
            sim.ReviewCharges();
            Check(sim.SpellShots(3)==1 && sim.SpellShots(19)==0 &&
                sim.IsChargingSpell(19)==(level==ShorePlayer.Brutal) && !sim.IsChargingSpell(3),
                $"{level} budget after the first Lightning");
        }
        Console.WriteLine("Brutal banked Lightning before starting Shield on land.");
    }

    private static void ShieldedLanding()
    {
        SiegeBudget();
        BudgetForShield();
        const int start=40*60*ShoreRules.NormalTurnsPerSecond;
        foreach(var coast in new[]{ShoreLayout.Ocean,ShoreLayout.Heartland})
        foreach(var tier in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2),map:new ShoreMap(coast,ShoreScale.Standard,8)));
            Check(sim.SetSteward(Tribe.Blue,tier),"blockade controller");
            bool expects=coast==ShoreLayout.Ocean && (tier==ShorePlayer.Hard || tier==ShorePlayer.Medium);
            Check(!sim.BlockadeBudget(start-1,8) && !sim.BlockadeBudget(start,7) &&
                sim.BlockadeBudget(start,8)==expects,"forty minutes, eight raids and a sea front");
            if(tier==ShorePlayer.Medium && expects)
                Check(sim.IsChargingSpell(19) && sim.IsChargingSpell(14) &&
                    sim.SpellShots(14)==0 && sim.SpellShots(19)==0,"fund crew and siege with ordinary income");
        }
        WatchTheChannel();
        LandingRoutes();
        ReinforceByAir();
        TestShieldedLanding(ShorePlayer.Brutal,0);
        TestShieldedLanding(ShorePlayer.Medium,8);
        TestShieldedLanding(ShorePlayer.Hard,8);
        Console.WriteLine("Brutal protected its first crew. Medium and Hard protected a late landing.");
    }

    private static void TestShieldedLanding(ShorePlayer level,int raids)
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Compact,8,true);
        var (game,field)=World(new ShoreRules(Roster(2,2),map:map));
        for(int t=0;t<90;t++)game.Tick();
        for(int z=10;z<=30;z++)
        for(int x=6;x<=35;x++)field.SetHeight(x,z,x<16 || x>27?64:0);
        var sailors=new[]{game.Leader,game.Braves[0],game.Braves[1]};
        var ship=game.LaunchVehicle(Tribe.Blue,1,17,20);
        foreach(var passenger in sailors)
        {
            (passenger.X,passenger.Z)=(15,20);
            Check(game.Orders.OrderBoard(passenger,ship),"escort boarding");
        }
        for(int t=0;t<80 && ship.Passengers.Count<3;t++)game.Tick();
        Check(ship.Passengers.Count==3 && game.OrderDisembark(ship,31,20),"sail with the escort");
        game.GrantHeadShot(19);
        game.SetSteward(Tribe.Blue,level);
        game.ReturningFleet(raids);
        for(int t=0;t<32;t++)game.Tick();
        Check(game.SpellShots(19)==0 && !sailors[0].IsShielded && sailors[1].IsShielded && sailors[2].IsShielded,
            $"{level} should spend one Shield on both passengers");
        for(int t=0;t<240 && sailors.Any(p=>p.Boat!=null || p.IsAirborne || p.X<27);t++)game.Tick();
        Check(sailors.All(p=>p.Boat==null && p.IsAlive && !p.IsAirborne && p.X>=27),"shielded crew failed to reach the opposite shore");
    }
}
