using System;
using System.Linq;
using System.Reflection;
using PopulousRemake;

internal static class BalloonTravelChecks
{
    internal static void Run()
    {
        CheckTrip(2,0,5,0,expect:false);
        CheckTrip(2,0,6,0,expect:true);
        CheckTrip(2,0,5,2,expect:true);
        CheckTrip(2,0,4,3,expect:false);
        CheckTrip(2,0,5,1,expect:true);
        CheckTrip(2,3,14,0,expect:true);
        CheckTrip(3,3,14,0,expect:false);
        CheckTrip(-3,0,14,0,expect:true);
        CheckTrip(-4,0,14,0,expect:false);
        CheckTrip(10,0,20,0,expect:false);
        CheckTrip(2,0,14,0,expect:false,occupied:true);
        CheckTrip(2,0,14,0,expect:true,friendly:true);
        CancelPickup();
        RepeatWalk();
        ShareBalloon();
    }

    private static IslandSimulation Match()
    {
        var world=new Program.Field(64);
        for(int z=0;z<64;z++) for(int x=0;x<64;x++) world.SetHeight(x,z,256);
        return IslandSimulation.CreateFourTribeMatch(world,4,3,new[]{(20f,20f),(4f,4f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,46,45),(Tribe.Matak,UnitRole.Brave,44,46)},4752);
    }

    private static void CheckTrip(int bx,int bz,int gx,int gz,bool expect,bool occupied=false,bool friendly=false)
    {
        var sim=Match();
        var walker=sim.Brave;
        var hull=sim.LaunchVehicle(friendly ? Tribe.Blue : Tribe.Dakini,3,20+bx,20+bz);
        if (occupied)
            typeof(IslandSimulation).GetMethod("Board",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(sim,new object[]{sim.Enemies[0],hull});
        if (!sim.Orders.OrderMove(walker,20+gx,20+gz) || (walker.BoardingBoat==hull)!=expect)
            throw new Exception($"Wrong airship choice at offset {bx},{bz}, goal {gx},{gz}, occupied {occupied}.");
        bool rode=false;
        for(int i=0;i<400;i++)
        {
            sim.Tick();
            if (walker.Boat==hull) rode=true;
        }
        if (rode!=expect || expect && (hull.Tribe!=Tribe.Blue || walker.Boat!=hull ||
            hull.X!=20+gx || hull.Z!=20+gz) || !expect && occupied && hull.Tribe!=Tribe.Dakini)
            throw new Exception("A ground move took the wrong craft, destination or side.");
    }

    private static void CancelPickup()
    {
        var sim=Match();
        var p=sim.Brave;
        var balloon=sim.LaunchVehicle(Tribe.Dakini,3,22,20);
        sim.Orders.OrderMove(p,34,20);
        if (p.BoardingBoat!=balloon) throw new Exception("Missing pending airship pickup.");
        sim.Orders.OrderMove(p,19,20);
        for(int i=0;i<80;i++) sim.Tick();
        if (p.Boat!=null || p.BoardingBoat!=null || p.BalloonDestination.HasValue || balloon.Tribe!=Tribe.Dakini)
            throw new Exception("A replaced walk still captured the balloon.");
    }

    private static void RepeatWalk()
    {
        foreach (bool repeat in new[]{false,true})
        {
            var sim=Match();
            var person=sim.Brave;
            sim.Orders.OrderMove(person,34,20);
            for(int i=0;i<7;i++) sim.Tick();
            var balloon=sim.LaunchVehicle(Tribe.Matak,3,22,20);
            if (repeat) sim.Orders.OrderMove(person,34,20);
            for(int i=0;i<200;i++) sim.Tick();
            if ((person.Boat==balloon)!=repeat) throw new Exception("Late balloon was sought on the wrong order.");
        }
    }

    private static void ShareBalloon()
    {
        var sim=Match();
        var balloon=sim.LaunchVehicle(Tribe.Dakini,3,22,20);
        var people=new[]{sim.Brave,sim.AddSettlementBrave(Tribe.Blue,20,21),sim.AddSettlementBrave(Tribe.Blue,20,19)};
        if (!sim.TryOrderGroupMove(people,34,20,out int ordered,gather:true) || ordered!=3)
            throw new Exception("Ground group refused a shared destination.");
        for(int i=0;i<300;i++) sim.Tick();
        if (balloon.Passengers.Count!=2 || balloon.X!=34 || balloon.Z!=20 ||
            people.Any(p=>p.BoardingBoat!=null || Math.Abs(p.X-34)>1 || Math.Abs(p.Z-20)>1) ||
            people.Single(p=>p.Boat==null).BalloonDestination.HasValue)
            throw new Exception("Two riders should fly while the third walks to the same cell.");
        if (!sim.Orders.OrderReleaseCrew(balloon,true) || people.Any(p=>p.BalloonDestination.HasValue || p.Boat!=null))
            throw new Exception("Released crew retained their flight order.");
    }
}
