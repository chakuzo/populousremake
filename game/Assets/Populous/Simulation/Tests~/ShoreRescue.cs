using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void RescueParty()
    {
        foreach(bool alarm in new[]{false,true})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8,false);
            var (game,_)=World(new ShoreRules(Roster(2,2),map:map));
            for(int i=0;i<1210;i++)game.Tick();
            var people=game.MyPeople.Where(p=>p.Role==UnitRole.Brave && p.IsAlive).ToArray();
            var home=map.Camp(0);
            var beach=map.Camp(1);
            foreach(var p in people)
            {
                game.Orders.OrderStop(p);
                (p.X,p.Z)=home;
            }
            for(int i=1;i<=2;i++)(people[i].X,people[i].Z)=beach;
            var berth=map.Camp(0,0,-14);
            var vessel=game.LaunchVehicle(Tribe.Blue,1,berth.x,berth.z);
            Check(game.Orders.OrderBoard(people[0],vessel),"assign a rescue pilot");
            for(int i=0;i<320 && people[0].Boat==null;i++)game.Tick();
            Check(people[0].Boat==vessel && game.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"start the rescue");
            game.ReturningFleet();
            game.SetViewer(Tribe.Dakini);
            bool crew=false,landed=false,raised=false;
            for(int i=0;i<3000 && !landed;i++)
            {
                game.Tick();
                if(alarm && !raised && vessel.Route!=null &&
                   Math.Abs(vessel.X-home.x)+Math.Abs(vessel.Z-home.z)>28)
                {
                    var enemy=game.Leader;
                    (enemy.X,enemy.Z)=map.Camp(0,7,0);
                    raised=true;
                }
                if(people[1].Boat==vessel && people[2].Boat==vessel)
                {
                    Check(people[0].Boat==vessel,"lost the outbound pilot");
                    crew=true;
                }
                landed=crew && people.Skip(1).Take(2).All(p=>p.IsAlive && p.Boat==null &&
                    !p.WadingAshore && Math.Abs(p.X-home.x)<9 && Math.Abs(p.Z-home.z)<9);
            }
            Check(landed && alarm==raised,$"party rescue failed during alarm {alarm}, boarded {crew}, " +
                $"ship at {vessel.X},{vessel.Z}, survivors at {people[1].X},{people[1].Z} and {people[2].X},{people[2].Z}");
        }
        Console.WriteLine("The returning fleet collected two survivors with and without a home alarm.");
    }

    private static void Rescue()
    {
        RescueParty();
        foreach(var craft in new[]{1,3})
        foreach(bool relocated in new[]{false,true})
        {
            // The boat has an actual pilot. The Shaman cannot use a
            // movement order through the channel or a vacant vehicle.
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8,false);
            var (game,_)=World(new ShoreRules(Roster(2,2),map:map));
            for(int i=0;i<1210;i++)game.Tick();
            var leader=game.Leader;
            var people=game.MyPeople.Where(p=>p.Role==UnitRole.Brave && p.IsAlive).ToArray();
            Check(people.Length>=6,"room for an evacuation");
            int colony=relocated ? 1 : 0;
            var home=map.Camp(colony);
            var island=map.Camp(1-colony);
            foreach(var p in people)
            {
                game.Orders.OrderStop(p);
                (p.X,p.Z)=home;
            }
            game.Orders.OrderStop(leader);
            (leader.X,leader.Z)=island;
            var launch=craft==1 ? map.Camp(colony,0,-14) : home;
            var vessel=game.LaunchVehicle(Tribe.Blue,craft,launch.x,launch.z);
            Check(game.Orders.OrderBoard(people[0],vessel),"board the rescue pilot");
            for(int i=0;i<320 && people[0].Boat==null;i++)game.Tick();
            Check(people[0].Boat==vessel,"no rescue pilot");
            Check(game.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"let the camp attempt a rescue");
            game.SetViewer(Tribe.Dakini);
            bool boarded=false,landed=false;
            for(int i=0;i<3000 && !landed;i++)
            {
                game.Tick();
                if(leader.Boat==vessel)
                {
                    Check(people[0].Boat==vessel,"abandoned the pilot");
                    boarded=true;
                }
                landed=boarded && leader.Boat==null && leader.IsAlive && !leader.IsAirborne &&
                    !leader.WadingAshore && Math.Abs(leader.X-home.x)<6 && Math.Abs(leader.Z-home.z)<6;
            }
            Check(landed,$"rescue failed craft {craft}, relocated {relocated}, boarded {boarded}, " +
                $"leader {leader.X},{leader.Z}, colony {home}, transport {vessel.X},{vessel.Z}");
        }
        Console.WriteLine("Boats and balloons collected a stranded Shaman, including after a change of home island.");
    }
}
