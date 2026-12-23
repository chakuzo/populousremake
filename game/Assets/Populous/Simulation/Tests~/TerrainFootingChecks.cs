using System;
using PopulousRemake;

internal static class TerrainFootingChecks
{
    internal static void Run()
    {
        foreach (int height in new[]{0,1,127,128,200,672,800,1056})
        {
            Drop(height,false);
            Drop(height,true);
        }
        MidairOrder(false);
        MidairOrder(true);
        MidairOrder(true,distance:4);
        MidairOrder(true,floor:0);
        Shelter(1);
        Shelter(4);
        Shelter(0);
        Console.WriteLine("Terrain falls preserved walking momentum, upright poses, dry landings, water entry and replacement orders; occupants stayed with their buildings and aircraft.");
    }

    private static IslandSimulation Start(out Program.Field field)
    {
        field=new Program.Field(32){CellNavigation=true};
        for (int z=0;z<32;z++)
        for (int x=0;x<32;x++) field.SetHeight(x,z,800);
        var sim=IslandSimulation.CreateFourTribeMatch(field,10,11,new[]{(10f,10f)},new[]{
            (Tribe.Dakini,UnitRole.Brave,25,25),(Tribe.Matak,UnitRole.Brave,22,24)},4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        for (int i=0;i<51;i++) sim.Tick();
        SetFloor(field,800);
        sim.Tick();
        return sim;
    }

    private static void SetFloor(IPlayfield world,int height)
    {
        for(int z=6;z<=19;z++)
        for(int x=4;x<=23;x++) world.SetHeight(x,z,height);
    }

    private static void Drop(int height,bool walking)
    {
        var sim=Start(out var world);
        var person=walking ? sim.Brave : sim.Shaman;
        if (walking)
        {
            Require(sim.OrderMove(person,20,10),"walking order");
            for(int i=0;i<3;i++) sim.Tick();
        }
        int life=person.Life,dx=person.GroundVelocityX,dz=person.GroundVelocityZ;
        SetFloor(world,height);
        for (int t=1;t<=9;t++)
        {
            float beforeX=person.X,beforeZ=person.Z;
            sim.Tick();
            int expected=Math.Max(0,800-16*t*(t+1)-height);
            Require(person.AirHeight==expected && person.IsAirborne==(expected>0),"upright drop at "+height+" on "+t);
            Require(person.AirDraw<0 && person.Life==life,"ordinary drop caused involuntary recoil or hard-landing damage");
            Require(person.IsDrowning==(height==0 && t>=7),"drowning turn at "+height);
            if (expected>0)
            {
                dx=Math.Sign(dx)*Math.Max(0,Math.Abs(dx)-2);
                dz=Math.Sign(dz)*Math.Max(0,Math.Abs(dz)-2);
                Require(Math.Round((person.X-beforeX)*512)==dx && Math.Round((person.Z-beforeZ)*512)==dz,
                    "carried stride while the ground opened");
            }
        }
    }

    private static void MidairOrder(bool board,int distance=2,int floor=1)
    {
        var sim=Start(out var world);
        var p=sim.Shaman;
        var deck=board ? sim.LaunchVehicle(Tribe.Blue,3,10+distance,11) : null;
        SetFloor(world,floor);
        sim.Tick();
        Require(p.FallingWithGround && (board ? sim.OrderBoard(p,deck) : sim.OrderMove(p,15,11)),
            "staged native replacement order was rejected in flight");
        if (floor==0)
        {
            for(int i=0;i<6;i++)sim.Tick();
            Require(p.IsDrowning && p.Boat==null && deck.Passengers.Count==0,"balloon took a falling passenger above open water");
            return;
        }
        if (board && distance==2)
        {
            sim.Tick();
            Require(p.Boat==deck,"nearby balloon missed an upright falling passenger");
        }
        for(int t=0;t<160 && (board ? p.Boat!=deck : p.HasDestination);t++)sim.Tick();
        Require(board ? p.Boat==deck && !p.FallingWithGround : Math.Abs(p.X-15)<.5f && Math.Abs(p.Z-11)<.5f,
            "replacement order did not complete after the drop");
    }

    private static void Shelter(int building)
    {
        var sim=Start(out var world);
        var person=sim.Shaman;
        SimBoat deck=null;
        if (building==0)
        {
            deck=sim.LaunchVehicle(Tribe.Blue,3,11,11);
            Require(sim.OrderBoard(person,deck),"ordinary boarding");
        }
        else
        {
            var house=sim.PlaceSettlementPlan(Tribe.Blue,building,16,16);
            var hut=house.Construction;
            hut.Wood=hut.RequiredWood;hut.Stage=4;
            world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,building);
            sim.Tick();
            person.X=hut.ApproachX;person.Z=hut.ApproachZ;
            Require(sim.OrderEnterDwelling(person,house),"ordinary house or tower entry");
        }
        for (int t=0;t<125 && (building==0 ? person.Boat==null : !person.IsInsideHut);t++) sim.Tick();
        Require(building==0 ? person.Boat==deck : person.IsInsideHut,"occupancy before the terrain changed");
        SetFloor(world,1);
        for(int i=0;i<8;i++)
        {
            sim.Tick();
            Require(!person.FallingWithGround && (building==0 ? person.Boat==deck : person.IsInsideHut),
                "ground fall detached an occupant");
        }
    }

    private static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException("Terrain footing: "+message);
    }
}
