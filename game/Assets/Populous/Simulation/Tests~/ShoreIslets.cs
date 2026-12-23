using System;
using System.Linq;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal (int x,int z) ReviewLanding(Tribe attacker,Tribe defender)
        {
            using var scope=As(attacker);
            return stewards[(int)attacker].ReviewLanding(defender);
        }

        internal int LoadNextCrossing(ShorePlayer level,SimBoat first,SimBoat second)
        {
            var planner=new ShoreSteward(this,Tribe.Blue,level);
            return planner.LoadNextCrossing(first,second);
        }

        private sealed partial class ShoreSteward
        {
            internal int LoadNextCrossing(SimBoat first,SimBoat second)
            {
                // The first boat leaves after a long wait. The second pilot
                // has only just reached the dock when this happens.
                var shore=design.Camp(sim.Shores[Tribe.Dakini].Start);
                opponent=Tribe.Dakini;
                Census();
                flotilla.Add(first);
                firstShip=turn-750;
                transport=second;
                muster=turn-42;
                if(!SendFleet(shore) || Raids!=1 || first.Landing.Count==0)
                    throw new InvalidOperationException("first crew never departed");
                // Advance the real boats. The next crossing must respect the
                // same interval as an ordinary attack of this difficulty.
                if(nextRaid-turn<=450)throw new InvalidOperationException("test requires a break longer than loading");
                int departure=nextRaid;
                while(turn<departure && !sim.SkirmishEnded)sim.Tick();
                if(sim.SkirmishEnded || second.Passengers.Count!=1 || second.Route!=null)
                    throw new InvalidOperationException("second vessel not ready after the first sailing");
                Census();
                Ferry(shore);
                int queued=ours.Count(p=>p.BoardingBoat==second)+(leader.BoardingBoat==second?1:0);
                if(queued==0 || Raids!=1 || second.Landing.Count!=0)return 0;
                for(int t=0;t<250 && second.Passengers.Count<2;t++)sim.Tick();
                return second.Passengers.Count;
            }

            internal (int x,int z) ReviewLanding(Tribe defender)
            {
                int before=Raids;
                Raids=1;
                try{return RaidGoal(defender);}
                finally{Raids=before;}
            }
        }
    }
}

internal static partial class ShoreChecks
{
    private static void NextConvoy()
    {
        foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8,false);
            var (sim,_)=World(new ShoreRules(Roster(2,2),map:map));
            for(int t=0;t<70;t++)sim.Tick();
            var shore=map.Camp(0,0,-14);
            var first=sim.LaunchVehicle(Tribe.Blue,1,shore.x,shore.z);
            var second=sim.LaunchVehicle(Tribe.Blue,1,shore.x,shore.z);
            var sailors=sim.MyPeople.Take(3).ToArray();
            for(int i=0;i<sailors.Length;i++)
                Check(sim.Orders.OrderBoard(sailors[i],i==2?second:first),"embark convoy crew");
            for(int t=0;t<360 && first.Passengers.Count+second.Passengers.Count<3;t++)sim.Tick();
            Check(first.Passengers.Count==2 && second.Passengers.Count==1,"convoy pilots");
            int embarked=sim.LoadNextCrossing(level,first,second);
            Check(embarked>=2,level+" sent the next pilot alone after the raid cooldown");
        }
        Console.WriteLine("Second boats waited at the dock for reinforcements on all four difficulties.");
    }

    private static void Pilgrims()
    {
        foreach(var layout in new[]{ShoreLayout.Archipelago,ShoreLayout.Ocean})
        foreach(int model in new[]{EightShores.Angel,EightShores.Volcano})
        {
            var map=new ShoreMap(layout,ShoreScale.Grand,8);
            var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
            var altar=map.Shrine(model);
            var port=map.Camp(0,0,-14);
            for(int i=0;i<64;i++)sim.Tick();
            var folk=sim.MyPeople.Take(4).ToArray();
            var balloon=sim.LaunchVehicle(Tribe.Blue,3,map.Camp(0).x,map.Camp(0).z);
            Check(sim.Orders.OrderBoard(folk[0],balloon),"pilot did not board");
            for(int i=0;i<70 && folk[0].Boat==null;i++)sim.Tick();
            Check(folk[0].Boat==balloon && sim.Orders.OrderBoatMove(balloon,altar.x,altar.z),"flight");
            var ship=sim.LaunchVehicle(Tribe.Blue,1,port.x,port.z);
            for(int i=1;i<4;i++)Check(sim.Orders.OrderBoard(folk[i],ship),"embark at "+port);
            for(int i=0;i<360 && ship.Passengers.Count<3;i++)sim.Tick();
            Check(ship.Passengers.Count==3 && sim.Orders.OrderDisembark(ship,altar.x,altar.z),"no sea passage");
            for(int i=0;i<3000 && (ship.Passengers.Count!=0 || balloon.Route!=null);i++)sim.Tick();
            Check(balloon.Route==null && Math.Abs(balloon.X-altar.x)<.2f,"could not overfly");
            Check(sim.CanReleaseCrew(balloon),"balloon unload control");
            Check(model==EightShores.Angel ? sim.Orders.OrderReleaseCrew(balloon,true) :
                sim.Orders.OrderDisembark(balloon,altar.x,altar.z),"balloon landing on a shrine island");
            for(int i=0;i<60 && (folk[0].Boat!=null || folk[0].IsAirborne);i++)sim.Tick();
            Check(folk[0].Boat==null && !folk[0].IsDrowning && folk[0].IsAlive && !folk[0].IsAirborne &&
                Math.Abs(folk[0].X-altar.x)<2 && Math.Abs(folk[0].Z-altar.z)<2,"pilot landed safely at the shrine");
            // Clear the second transport and fourth follower off the island
            // before checking whether a lone ferry waits for its pilgrims.
            Check(sim.Orders.OrderBoard(folk[0],balloon),"return to shrine balloon");
            for(int i=0;i<90 && folk[0].Boat==null;i++)sim.Tick();
            var home=map.Camp(0);
            Check(folk[0].Boat==balloon && sim.Orders.OrderBoatMove(balloon,home.x,home.z),"fly home after landing");
            for(int i=0;i<420 && folk.Skip(1).Any(p=>p.IsAirborne || p.HasDestination || p.WadingAshore);i++)sim.Tick();
            foreach(var person in folk.Skip(1))
            {
                Check(person.IsAlive && person.Boat==null && Math.Abs(person.X-altar.x)<3 && Math.Abs(person.Z-altar.z)<3,
                    $"dropped at wrong island {layout} {model}, {person.X},{person.Z} expected {altar}");
                Check(sim.Orders.OrderWorship(person,model==13?WorshipSite.Angel:WorshipSite.Volcano),"reach altar from beach");
            }
            for(int i=0;i<120;i++)sim.Tick();
            Check(sim.Shrine(model).Progress>0 && sim.Shrine(model).Worshippers==3,"shore party did not pray");
            if(map.BoatTotems)
            {
                sim.Leader.X=altar.x;sim.Leader.Z=altar.z+(float)map.ReefRadius-3;
                sim.GrantHeadShot(12);
                Check(sim.CheckLandBridgeTarget(sim.Leader.X,sim.Leader.Z+6)==IslandSimulation.CastTarget.Blocked,"deep channel bridge");
                var reef=new OceanFloor(field,map);
                int z=altar.z+(int)map.ReefRadius+2;
                reef.SetHeight(altar.x,z,800);
                Check(field.GetHeight(altar.x,z)==0,"sea floor rose");
                if(model==EightShores.Angel)
                {
                    // Keep the full crew praying before testing a casualty.
                    Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Medium),"hand the island to a steward");
                    for(int i=0;i<480;i++)sim.Tick();
                    var head=sim.Shrine(model);
                    Check(ship.Route==null && sim.Leader.Boat==ship,"early passenger sailed without the crew");
                    Check(head.Worshippers==3 && head.Progress>0,"sent a complete prayer party away");
                    sim.DamagePerson(folk[3],folk[3].Life,attacker:Tribe.Dakini);
                    for(int i=0;i<170;i++)sim.Tick();
                    Check(head.Worshippers==2,"did not wait for reinforcements");
                    for(int i=0;i<720 && (folk[1].Boat!=ship || folk[2].Boat!=ship);i++)sim.Tick();
                    Check(folk[1].Boat==ship && folk[2].Boat==ship && !head.Depleted,
                        $"two survivors never reclaimed the ferry, {ship.Passengers.Count}, {head.Worshippers}");
                    for(int t=0;t<160 && ship.Route==null;t++)sim.Tick();
                    Check(ship.Route!=null && ship.Passengers.Count==3,"reunited crew failed to sail");
                }
            }
            Console.WriteLine($"{map.Name} shrine {model}, balloon landed and three boat passengers prayed.");
        }
        CutOffFerry(false);
        CutOffFerry(true);
    }

    private static void CutOffFerry(bool offshore)
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Grand,8);
        var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
        for(int i=0;i<64;i++)sim.Tick();
        // An inland pool on an otherwise unoccupied island. The home
        // port is across open sea, beyond the solid rim of the pool.
        var (cx,cz)=map.Camp(2);
        for(int dz=-10;dz<=10;dz++)
        for(int dx=-10;dx<=10;dx++)
            field.SetHeight(cx+dx,cz+dz,Math.Max(Math.Abs(dx),Math.Abs(dz))<=5 ? 0 : 192);
        var rider=sim.MyPeople[0];
        (rider.X,rider.Z)=(cx+6,cz);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,cx+4,cz);
        Check(sim.Orders.OrderBoard(rider,boat),"embark in the pool");
        for(int i=0;i<90 && rider.Boat==null;i++)sim.Tick();
        Check(rider.Boat==boat,"pool boarding");
        if(offshore)
        {
            Check(sim.Orders.OrderBoatMove(boat,cx,cz),"sail to the centre of the lake");
            for(int i=0;i<120 && boat.Route!=null;i++)sim.Tick();
        }
        var port=map.Camp(0);
        Check(sim.CanReleaseCrew(boat) && !sim.Orders.OrderDisembark(boat,port.x,port.z),
            $"expected a cut-off ferry, offshore {offshore} at {boat.X},{boat.Z}, can release {sim.CanReleaseCrew(boat)}");
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Hard),"take over a trapped crew");
        for(int i=0;i<450;i++)sim.Tick();
        Check(rider.IsAlive && !rider.IsAirborne && !rider.IsDrowning && rider.Boat==null && rider.BoardingBoat==null &&
            boat.Passengers.Count==0 && Math.Abs(rider.X-cx)<16 && Math.Abs(rider.Z-cz)<16,
            $"trapped crew, offshore {offshore}, alive {rider.IsAlive} aboard {rider.Boat!=null} at {rider.X},{rider.Z}");
        Console.WriteLine($"A ferry cut off from the sea got its passenger ashore. Offshore start {offshore}.");
    }

    // The only surviving workers live on a different island from
    // their Shaman. Both capitals share a beach. Attacking the closer
    // reincarnation site forever cannot win this match.
    private static void LastBeach()
    {
        var map=new ShoreMap(ShoreLayout.Archipelago,ShoreScale.Standard,8);
        foreach(int rock in new[]{EightShores.Angel,EightShores.Volcano})
        foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var seats=Roster(2,2);
            int index=Array.FindIndex(seats,p=>p.Start==1);
            seats[index]=seats[index].With(start:seats[1].Start);
            seats[1]=seats[1].With(start:1);
            var (sim,_)=World(new ShoreRules(seats,543439,map:map,openingOffset:4));
            for(int i=0;i<70;i++)sim.Tick();
            var island=map.Shrine(rock);
            var people=sim.MyPeople.Where(p=>p.IsAlive).ToArray();
            Check(people.Length==8,"missing island party");
            for(int j=0;j<people.Length;j++)
            {
                double theta=j*Math.PI*2/people.Length;
                var p=people[j];
                p.Stop();
                p.X=island.x+(float)Math.Cos(theta)*2;
                p.Z=island.z+(float)Math.Sin(theta)*2;
            }
            Check(sim.SetSteward(Tribe.Dakini,level),"give the neighbour its camp");
            // A real survivor can draw the next boat. Hidden followers and
            // decoys must not reveal a remote beach to any difficulty.
            bool TargetsRock()
            {
                var goal=sim.ReviewLanding(Tribe.Dakini,Tribe.Blue);
                return SquaredGap(goal.x,goal.z,island.x,island.z)<25;
            }
            foreach(var person in people)person.IsInvisible=true;
            Check(!TargetsRock(),level+" spotted an invisible party");
            foreach(var person in people){person.IsInvisible=false;person.IsGhost=true;}
            Check(!TargetsRock(),level+" chased a decoy to another island");
            foreach(var person in people)person.IsGhost=false;
            Check(TargetsRock(),level+" ignored a visible party after one raid");
            bool reached=false;
            for(int t=0;t<14000 && !sim.SkirmishEnded;t++)
            {
                sim.Tick();
                if(!reached && t%8==0)
                    foreach(var e in sim.Enemies)
                        if(e.IsAlive && e.Tribe==Tribe.Dakini &&
                            SquaredGap(e.X,e.Z,island.x,island.z)<25){reached=true;break;}
            }
            Check(reached && sim.SkirmishEnded && sim.Won(Tribe.Dakini),
                $"{level} kept raiding the circle with the last followers at {rock}, visit {reached}, turn {sim.TickNumber}");
        }
    }

    // The shrine has risen, but its first gift is still unused. A crew
    // cannot earn a duplicate. Let them board a relief boat.
    private static void ReadyToReturn()
    {
        var map=new ShoreMap(ShoreLayout.Archipelago,ShoreScale.Standard,8);
        var (sim,_)=World(new ShoreRules(Roster(2,2),map:map));
        for(int i=0;i<70;i++)sim.Tick();
        var shore=map.Camp(0,0,-14);
        var vessel=sim.LaunchVehicle(Tribe.Blue,1,shore.x,shore.z);
        var party=sim.MyPeople.Take(4).ToArray();
        foreach(var p in party)Check(sim.Orders.OrderBoard(p,vessel),"embark pilgrims");
        for(int t=0;t<420 && vessel.Passengers.Count<party.Length;t++)sim.Tick();
        var head=sim.VolcanoHead;
        Check(vessel.Passengers.Count==party.Length && sim.Orders.OrderDisembark(vessel,head.X,head.Z),
            "sail for Volcano");
        for(int i=0;i<2600 && vessel.Passengers.Count>0;i++)sim.Tick();
        for(int i=0;i<420 && party.Any(p=>p.IsAirborne || p.HasDestination || p.WadingAshore);i++)sim.Tick();
        foreach(var p in party)Check(sim.Orders.OrderWorship(p,WorshipSite.Volcano),"land and pray");
        for(int i=0;i<2000 && head.ReturnTurn<0;i++)sim.Tick();
        int wake=head.ReturnTurn;
        Check(wake>0 && sim.HoldsReward(Tribe.Blue,head),"Volcano award");
        while(sim.TickNumber<=wake)sim.Tick();
        Check(!head.Depleted && sim.HoldsReward(Tribe.Blue,head),"renewed totem with held gift");
        // The first boat may already have decayed after the prayer and cooldown.
        vessel=sim.LaunchVehicle(Tribe.Blue,1,GridRoutes.Nearest(vessel.X,map.Size),GridRoutes.Nearest(vessel.Z,map.Size));
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Medium),"computer takes over a party on shore");
        for(int t=0;t<800 && vessel.Passengers.Count<party.Length;t++)sim.Tick();
        Check(party.All(p=>p.Boat==vessel) && head.Attending(Tribe.Blue)==0,
            $"party waiting for a second gift, {vessel.Passengers.Count} aboard");
    }
}
