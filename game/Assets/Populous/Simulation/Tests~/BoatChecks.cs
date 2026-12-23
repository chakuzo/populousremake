using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using PopulousRemake;

internal static class BoatChecks
{
    private static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException("Boatyard/boats: "+message);
    }

    internal static void Run(string level)
    {
        BalloonTravelChecks.Run();
        BalloonClearance();
        VehicleImpactChecks.Run();
        GroupedVehicles();
        PhysicalSeats();
        CheckBoatTraffic();
        HarbourChecks.Launches();
        WadingShore();
        foreach(int model in new[]{13,14}) Exercise(model);
        foreach(int model in new[]{15,16}) ExerciseBalloon(model);
        if (level!=null)
        {
            InfernoCoast(level);
            HarbourChecks.Pilots(level);
            FleetRoofOrders(level);
            RefloatOnInferno(level);
            DriftingOnInferno(level);
            DriftingBalloonsOnInferno(level);
            foreach(int spell in new[]{5,7})
                foreach(int model in new[]{1,3,4}) AbandonBoatOnInferno(level,spell,model);
            SailInland(level);
            ReleaseAtShore(level,1);
            ReleaseAtShore(level,3);
            foreach (int model in new[]{13,15}) BlueWorkshop(level,model);
        }
        Console.WriteLine("Boat huts passed coastal placement, construction and launch timber, boarding up to five, sea orders, individual and collective landing, and dry walking after disembarking.");
    }

    private static void BalloonClearance()
    {
        float Pass(bool roof,bool standingTree,int row)
        {
            var field=new Program.Field(64);
            for(int z=0;z<field.Size;z++) for(int x=0;x<field.Size;x++) field.SetHeight(x,z,384);
            var sim=IslandSimulation.CreateFourTribeMatch(field,6,4,new[]{(10f,(float)row)},
                new[]{(Tribe.Matak,UnitRole.Brave,56,55)},4752);
            sim.StartDwellings(standingTree ? new[]{(20,30,400)} : Array.Empty<(int,int,int)>());
            if (roof) field.Buildings.SetOccupied(20,30,20,28,true,7,0);
            var hull=sim.LaunchVehicle(Tribe.Blue,3,10,row);
            Check(sim.Orders.OrderBoard(sim.Brave,hull),"pilot boarding for altitude check");
            for(int i=0;i<80;i++) sim.Tick();
            Check(sim.Brave.Boat==hull && sim.Orders.OrderBoatMove(hull,30,row),"pilot accepted eastward pass");
            float peak=0;
            for(int i=0;i<180;i++)
            {
                sim.Tick();
                if (hull.X>=17 && hull.X<=23) peak=Math.Max(peak,hull.AirHeight);
            }
            Check(hull.X==30 && hull.Z==row && hull.AirHeight>=180 && hull.AirHeight<=220,"parked balloon height");
            return peak;
        }
        float clear=Pass(false,false,30), tree=Pass(false,true,30), besideTree=Pass(false,true,29);
        float roof=Pass(true,false,29), besideRoof=Pass(true,false,28);
        Check(clear<215 && besideTree<215 && besideRoof<215 && tree>520 && tree<=575 && roof>540 && roof<=575,
            $"balloon clearance over flat ground, tree, adjacent tree, roof and adjacent roof: {clear}, {tree}, {besideTree}, {roof}, {besideRoof}");
    }

    private static void FleetRoofOrders(string level)
    {
        foreach (int model in new[]{1,3})
        foreach (bool coastal in new[]{false,true})
        {
            var map=ReadCoast(level);
            var sim=IslandSimulation.CreateFourTribeMatch(map,36,30,new[]{(36f,32f)},
                new[]{(Tribe.Dakini,UnitRole.Brave,33,104)},4752);
            sim.StartDwellings(Array.Empty<(int,int,int)>());
            int x=coastal ? 84 : 88,z=coastal ? 29 : 30;
            var school=InfernoChecks.PlantTarget(sim,Tribe.Dakini,7,x,z);
            school.Construction.Stage=4;
            school.Construction.Wood=school.Construction.RequiredWood;
            map.Buildings.SetOccupied(x,z,school.Construction.ApproachX,school.Construction.ApproachZ,true,7,0);
            var hull=sim.LaunchVehicle(Tribe.Blue,model,model==1 ? 80 : 84,29);
            var gunner=new SimUnit(UnitRole.Firewarrior,84,30,128);
            var warrior=new SimUnit(UnitRole.Warrior,84,30,128);
            foreach(var person in new[]{gunner,warrior})
            {
                typeof(IslandSimulation).GetMethod("AddSettlementPerson",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(sim,new object[]{person});
                Check(sim.Orders.OrderBoard(person,hull),"embarked school assault boarding order");
            }
            while(sim.TickNumber<225 && hull.Passengers.Count<2)sim.Tick();
            Check(hull.Passengers.Count==2 && school.Walls!=null,"crew and occupied plot initialized");
            var wall=school.Walls;
            Check(sim.Orders.OrderBuildingAttack(gunner,wall) && gunner.VoyageBuilding==wall && warrior.VoyageBuilding==wall,
                "one selected embarked gunner gave the roof order to both seats");
            var releases=new List<int>();
            bool groundAssault=false;
            float minPassX=float.MaxValue,maxPassX=float.MinValue,minPassZ=float.MaxValue,maxPassZ=float.MinValue;
            bool banked=false,slowed=false;
            for(int i=0;i<470;i++)
            {
                sim.Tick();
                if(sim.FirewarriorShots.Any(s=>s.Shooter==gunner && s.Wall==wall && s.ReleaseTurn==sim.TickNumber))
                    releases.Add(sim.TickNumber);
                if (model==3 && i>110 && gunner.VoyageBuilding==wall && !wall.Destroyed)
                {
                    minPassX=Math.Min(minPassX,hull.X); maxPassX=Math.Max(maxPassX,hull.X);
                    minPassZ=Math.Min(minPassZ,hull.Z); maxPassZ=Math.Max(maxPassZ,hull.Z);
                    banked|=hull.Speed==27;
                    slowed|=hull.Speed<12 && sim.TickNumber-gunner.FirewarriorReleaseTurn==6;
                }
                groundAssault|=warrior.FirstRoofStrike>=0 && warrior.Boat==null && warrior.BuildingTarget==wall;
            }
            if (model==3)
            {
                Check(gunner.Boat==hull && warrior.Boat==null && groundAssault,"balloon split gunner and assault party");
                Check(releases.Count>=3 && releases[2]-releases[1]==28 && wall.Durability<wall.MaxDurability,
                    "airborne paired school volleys hit the wall every 28 turns");
                Check(Math.Max(maxPassX-minPassX,maxPassZ-minPassZ)>.75f && banked && slowed,
                    $"gunner parked or failed to brake after firing: {minPassX},{minPassZ} to {maxPassX},{maxPassZ}, banked {banked}, slowed {slowed}");
                Check(sim.Orders.OrderBoatMove(hull,75,30) && gunner.VoyageBuilding==null,
                    "new helm order cancelled the old firing target");
            }
            else if (!coastal)
                Check(gunner.Boat==hull && warrior.Boat==hull && releases.Count==0,"distant inland roof kept boat crew aboard");
            else Check(gunner.Boat==null && warrior.Boat==hull && releases.Count>=3 && releases[2]-releases[1]==32,
                "close boat gunner fired normal lookout volleys after landing: "+string.Join(",",releases));
        }
    }

    private static void GroupedVehicles()
    {
        var world=new Program.Field(48){CellNavigation=true};
        for (int z=0; z<48; z++)
        for (int x=0; x<48; x++) if(x<14 || x>=25) world.SetHeight(x,z,64);
        var people=Enumerable.Range(0,10).Select(i=>(12f,10f+i)).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,8,10,people,new[]{(Tribe.Matak,UnitRole.Brave,32,20)},4752);
        var first=sim.LaunchVehicle(Tribe.Blue,1,14,11);var second=sim.LaunchVehicle(Tribe.Blue,2,14,14);
        var balloon=sim.LaunchVehicle(Tribe.Blue,3,12,16);var idle=sim.LaunchVehicle(Tribe.Blue,1,14,18);
        var vessels=new[]{first,first,first,second,second,second,balloon,balloon,idle};
        for(int i=0;i<vessels.Length;i++)Check(sim.OrderBoard(sim.Braves[i],vessels[i]),"crew assignment "+i);
        void Until(Func<bool> test,int turns,string label)
        {
            for(int i=0;i<turns && !test();i++)sim.Tick();
            Check(test(),label);
        }
        Until(()=>sim.Boats.Sum(v=>v.Passengers.Count)==9,140,"nine riders boarded four vessels");
        var group=new[]{sim.Braves[0],sim.Braves[1],sim.Braves[4],sim.Braves[7],sim.Braves[9]};
        Check(sim.TryOrderGroupMove(group,19,18,out int ordered) && ordered==4,"mixed group rejected a water click");
        Until(()=>first.Route==null && second.Route==null && balloon.Route==null,240,"three vessels reached the water destination");
        Check(new[]{first,second,balloon}.Select(v=>(v.X,v.Z)).Distinct().Count()==3 &&
            new[]{first,second,balloon}.All(v=>Math.Abs(v.X-19)<=1 && Math.Abs(v.Z-18)<=1),"multiple vessels stacked or missed their destination");
        Check(idle.X==14 && idle.Z==18 && idle.Passengers.Count==1 && sim.Braves[9].Boat==null && sim.Braves[9].IsWaitingForRoute,
            "unselected vessel moved or land follower did not report the unreachable water order");
        Check(sim.TryOrderGroupMove(group,28,18,out ordered) && ordered==5,"mixed shore order");
        Until(()=>first.Route==null && second.Route==null && balloon.Route==null && sim.Braves[0].Boat==null,300,"group arrived at shore");
        Check(first.Passengers.SequenceEqual(new[]{sim.Braves[2]}) && second.Passengers.Count==2 && !second.Passengers.Contains(sim.Braves[4]),
            "land click disembarked the wrong people");
        Check((first.X,first.Z)!=(second.X,second.Z) && balloon.X==28 && balloon.Z==18 && balloon.Passengers.Count==2 && idle.X==14,
            "shore berths overlapped or balloon unloaded on an ordinary flight");
        Check(sim.OrderDisembark(balloon,28,18),"explicit balloon landing");
        Until(()=>balloon.Passengers.Count==0,15,"balloon disembark preserved");
        Console.WriteLine("Grouped transport passed three selected vessels, one independent boat, selected passengers ashore, balloon hover and ground navigation failure.");
    }

    private static void WadingShore()
    {
        foreach (bool floodBeach in new[]{false,true})
        {
            var world=new Program.Field(48){CellNavigation=true};
            for (int z=20;z<42;z++)
                for (int x=0;x<48;x++) world.SetHeight(x,z,90);
            // Three low vertices leave a walkable cell with a water-level centre.
            world.SetHeight(12,25,0);
            world.SetHeight(13,25,0);
            world.SetHeight(13,26,0);
            var sim=IslandSimulation.CreateFourTribeMatch(world,12,30,new[]{(10f,21f)},
                new[]{(Tribe.Matak,UnitRole.Brave,35,35)},4752);
            var rider=sim.Brave;
            var boat=sim.LaunchVehicle(Tribe.Blue,1,10,18);
            Check(sim.OrderBoard(rider,boat),"boarding at shallow beach");
            for (int i=0;i<140 && rider.Boat==null;i++) sim.Tick();
            Check(rider.Boat==boat && sim.OrderMove(rider,10,13),"sail away from beach");
            for (int i=0;i<140 && boat.Route!=null;i++) sim.Tick();
            Check(GridRoutes.WalkHeight(world,12,25)>1 && TerrainSurface.SpellAltitude(world,12,25)<=1 &&
                sim.OrderMove(rider,12,25),"land order to walkable low-centre cell");
            for (int i=0;i<140 && rider.Boat!=null;i++) sim.Tick();
            Check(rider.IsAirborne,"passenger jumped from the boat");
            if (floodBeach)
            {
                for (int z=boat.BeachZ-1;z<=boat.BeachZ+2;z++)
                    for (int x=boat.BeachX-1;x<=boat.BeachX+2;x++) world.SetHeight(x,z,0);
            }
            bool waded=false;
            for (int i=0;i<180;i++)
            {
                sim.Tick();
                waded|=rider.WadingAshore && !rider.IsDrowning;
            }
            if (floodBeach) Check(!rider.IsAlive,"a passenger survived the loss of the actual beach");
            else Check(waded && rider.IsAlive && Math.Abs(rider.X-12)<.5 && Math.Abs(rider.Z-25)<.5,
                $"a low inland goal drowned or stranded a passenger at ({rider.X:F2},{rider.Z:F2})");
        }
    }

    private static void CheckBoatTraffic()
    {
        foreach (int gap in new[]{0,1,2})
        {
            var world=new Program.Field(64){CellNavigation=true};
            for (int z=0;z<64;z++)
                for (int x=0;x<15;x++) world.SetHeight(x,z,64);
            var sim=IslandSimulation.CreateFourTribeMatch(world,10,20,new[]{(13f,20f),(13f,21f)},
                new[]{(Tribe.Matak,UnitRole.Brave,8,38)},4752);
            var leader=sim.LaunchVehicle(Tribe.Blue,1,15,20);
            var follower=sim.LaunchVehicle(Tribe.Blue,1,15,gap==1?21:20);
            var first=sim.Braves[0];var second=sim.Braves[1];
            Check(sim.OrderBoard(first,leader) && sim.OrderBoard(second,follower),"both crews accepted boarding");
            for (int i=0;i<200 && (first.Boat==null || second.Boat==null);i++) sim.Tick();
            Check(first.Boat==leader && second.Boat==follower,"both crews boarded their intended boats");
            bool moored=gap==2;
            if (!moored) Check(sim.OrderMove(first,32,20),"first sea order");
            Check(sim.OrderMove(second,32,gap==1?21:20),"second sea order");
            var waits=new List<int>();
            for (int i=0;i<220;i++)
            {
                sim.Tick();
                if (follower.CollisionWait>0 && waits.Count<4) waits.Add(follower.CollisionWait);
            }
            if (gap==0)
                Check(waits.Count==4 && waits[0]>=12 && waits[0]<=27 &&
                    waits[1]==waits[0]-1 && waits[2]==waits[1]-1 && waits[3]==waits[2]-1,
                    "the moving hull did not trigger a collision countdown");
            else Check(waits.Count==0,"a parallel or moored vessel slowed the other hull");
            Check(first.Boat==leader && second.Boat==follower && leader.X==(moored?15:32) &&
                follower.X==32 && follower.Z==(gap==1?21:20),"crew and sea destinations after passing");
        }
    }

    private static void PhysicalSeats()
    {
        var world=new Program.Field(48){CellNavigation=true};
        for(int z=0;z<48;z++)
        for(int x=0;x<14;x++) world.SetHeight(x,z,64);
        var workers=Enumerable.Range(0,6).Select(i=>(12f,10f+i%2)).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,7,10,workers,new[]{(Tribe.Matak,UnitRole.Brave,6,32)},4752);
        var vessel=sim.LaunchVehicle(Tribe.Blue,1,14,12);
        var people=sim.Braves.Take(6).ToArray();
        void Board(int index)
        {
            Check(sim.Orders.OrderBoard(people[index],vessel),"seat boarding order");
            for(int t=0;t<160 && people[index].Boat==null;t++) sim.Tick();
            Check(people[index].Boat==vessel,"seat reached");
        }
        for(int i=0;i<5;i++) Board(i);
        Check(sim.Orders.OrderMove(people[3],15,12),"fourth seat gives the travel order");
        Check(vessel.Passengers.SequenceEqual(new[]{people[3],people[1],people[2],people[0],people[4]}),"driver swaps with the pilot");
        for(int i=0;i<32 && vessel.Route!=null;i++) sim.Tick();
        for(int i=0;i<2;i++)
        {
            Check(sim.Orders.OrderReleaseCrew(vessel,false),"release the current pilot at shore");
            sim.Tick();
        }
        Check(vessel.Passengers.SequenceEqual(new[]{people[2],people[0],people[4]}) &&
              vessel.Passengers.Select(person=>person.VehicleSeat).SequenceEqual(new[]{0,3,4}),
              "only the next pilot moves into the vacated seat");
        Board(5);
        Check(people[5].VehicleSeat==1 && people[0].VehicleSeat==3 && people[4].VehicleSeat==4,
              "new rider fills first vacant seat while other passengers hold their places");
    }

    private static Program.Field ReadCoast(string level)
    {
        var world=new Program.Field(128){CellNavigation=true};
        using(var input=new BinaryReader(File.OpenRead(level)))
            for(int z=0;z<128;z++)
            for(int x=0;x<128;x++) world.SetHeight(x,z,input.ReadUInt16());
        TerrainSurface.PrepareCoast(world);
        return world;
    }

    private static void InfernoCoast(string level)
    {
        var world=ReadCoast(level);
        var workers=Enumerable.Range(0,8).Select(i=>((float)(84+i%2),(float)(28+i/4))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,84,29,workers,new[]{(Tribe.Matak,UnitRole.Brave,66,83)},4752);
        sim.AddLooseTimber(86,29,900);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,13,82,29,3);
        Check(site!=null,"native Chumara boathouse footprint rejected");
        foreach (var unit in sim.Braves) sim.OrderBuild(unit,site);
        while(!site.Complete && sim.TickNumber<1300) sim.Tick();
        Check(site.Complete,"Inferno coastal construction");
        foreach(var unit in sim.Braves.Take(4)) sim.OrderEnterDwelling(unit,site);
        while(sim.Boats.Count==0 && sim.TickNumber<2400) sim.Tick();
        Check(sim.Boats.Count==1,"Inferno boat launch");
        var boat=sim.Boats[0];
        var rider=boat.Passengers[0];
        Check(boat.X==80 && boat.Z==29 && sim.OrderMove(rider,75,31),"launch cell / ordinary water order");
        int launch=sim.TickNumber;
        while(boat.Route!=null && sim.TickNumber<launch+100) sim.Tick();
        Check(boat.X==75 && boat.Z==31,$"native sea destination {boat.X},{boat.Z} expected 75,31 route {boat.Route?.Count}, crew {boat.Passengers.Count}, target floor {world.WalkHeight(75,31)}");
        Check(sim.OrderMove(rider,84,32),$"land order from {boat.X},{boat.Z} toward {world.WalkHeight(84,32)}");
        while((rider.Boat!=null || rider.IsAirborne || rider.HasDestination) && sim.TickNumber<launch+400) sim.Tick();
        Check(rider.Boat==null && rider.X==84 && rider.Z==32,"native coastal landing");
        Console.WriteLine($"Inferno coastal fixture passed at the original Chumara pier. Launch {launch}, return to land {sim.TickNumber}.");
    }

    private static void SailInland(string level)
    {
        var world=new Program.Field(128){CellNavigation=true};
        using(var input=new BinaryReader(File.OpenRead(level)))
            for(int z=0;z<128;z++)for(int x=0;x<128;x++)world.SetHeight(x,z,input.ReadUInt16());
        foreach(var (sx,sz,tx,tz,nativeX,nativeZ,tolerance) in new[]{(62,34,31,35,42,35,0f),(62,34,32,30,43,30,0f),
            (53,24,31,25,42,25,1f),(55,21,31,35,42,34,0f),(55,49,31,35,41,37,1.5f),(62,34,26,28,43,28,1f),
            (62,34,31,29,43,29,0f),(74,32,87,35,79,32,3.7f),(80,29,87,35,80,29,0f),
            (62,34,20,38,41,38,1f),(55,48,28,28,41,37,2.3f),
            (56,112,36,36,43,29,1f),(58,107,30,40,42,26,1.5f),(56,112,26,33,38,21,1.5f),
            (60,110,35,39,43,31,1.5f),(53,48,29,37,41,37,1.5f),(57,44,25,31,43,31,1f)})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(world,31,29,new[]{(84f,31f)},new[]{(Tribe.Dakini,UnitRole.Brave,13,125)},4752);
            var boat=sim.LaunchVehicle(Tribe.Blue,1,80,29);
            var rider=sx is 80 or 56 or 58 ? sim.Shaman : sim.Brave;
            if (rider==sim.Shaman) { rider.X=84; rider.Z=31; }
            int jump=rider.Role==UnitRole.Shaman ? 424 : 96;
            Check(sim.OrderBoard(rider,boat),"inland voyage boarding order");
            for(int i=0;i<150 && rider.Boat==null;i++)sim.Tick();
            Check(rider.Boat==boat && sim.OrderMove(rider,sx,sz),$"sail from ({sx},{sz}): rider at ({rider.X},{rider.Z}) with {boat.Passengers.Count} occupants, alive {rider.IsAlive}, boarding {rider.BoardingBoat!=null}");
            for(int i=0;i<450 && boat.Route!=null;i++)sim.Tick();
            Check(boat.X==sx && boat.Z==sz && sim.OrderMove(rider,tx,tz),"sea waypoint or inland order");
            for(int i=0;i<350 && rider.Boat!=null;i++)sim.Tick();
            Check(rider.Boat==null && rider.IsAirborne && rider.AirDraw==jump && Math.Abs(rider.AirHeight-76)<2,
                $"missing shoreline jump from ({sx},{sz}) to ({tx},{tz}): draw {rider.AirDraw}, height {rider.AirHeight}");
            float error=(float)Math.Sqrt(Math.Pow(boat.X-nativeX,2)+Math.Pow(boat.Z-nativeZ,2));
            Console.WriteLine($"Inland voyage ({sx},{sz}) to ({tx},{tz}): hull at ({boat.X:F1},{boat.Z:F1}), original ({nativeX},{nativeZ}), error {error:F1} cells.");
            Check(error<=tolerance,"sailed around the destination island");
            sim.Tick();
            Check(rider.AirDraw==jump && rider.AirHeight<=72 && rider.AirHeight>=66,"second jump turn");
            sim.Tick();
            Check(rider.AirDraw==jump && rider.AirHeight<=36 && rider.AirHeight>=25,"third jump turn");
            sim.Tick();
            Check(rider.AirDraw==jump && rider.AirHeight==0,"jump pose at the surface");
            for(int i=0;i<600 && (rider.IsAirborne || rider.HasDestination);i++)sim.Tick();
            Check(rider.IsAlive && !rider.IsDrowning && Math.Abs(rider.X-tx)<.5 && Math.Abs(rider.Z-tz)<.5,
                $"no inland arrival from ({sx},{sz}): {rider.X:F1},{rider.Z:F1}");
        }
    }

    private static void RefloatOnInferno(string level)
    {
        var world=ReadCoast(level);
        var sim=IslandSimulation.CreateFourTribeMatch(world,84,29,new[]{(84f,30f),(84f,31f)},
            new[]{(Tribe.Matak,UnitRole.Brave,66,83)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,80,29);
        foreach(var p in sim.Braves) Check(sim.OrderBoard(p,boat),"Inferno boat crew on the Chumara coast");
        while(sim.TickNumber<235) sim.Tick();
        sim.GrantHeadShot(12);
        Check(boat.Passengers.Count==2 && sim.CastLandBridge(80,29),"Inferno ground under the occupied hull");
        while(!boat.Stranded && sim.TickNumber<340) sim.Tick();
        int grounded=sim.TickNumber;
        Check(boat.Stranded && boat.Passengers.Count==0,"crew ejected on the Inferno bridge");
        while(sim.TickNumber<grounded+60) sim.Tick();
        sim.GrantHeadShot(10);
        Check(sim.CastGroundSpell(10,80,29),"Erosion at the newly stranded boat");
        while(boat.Stranded && boat.Life>0) sim.Tick();
        Check(!boat.Stranded && boat.Life>0 && boat.CanEmbark(Tribe.Blue),
            $"Inferno Erosion must refloat the boat on time: t{sim.TickNumber}, life {boat.Life}, level {TerrainSurface.SpellAltitude(world,80,29)}");
        Console.WriteLine($"Inferno Land Bridge grounded the boat on {grounded}, Erosion refloated it at {sim.TickNumber} with {boat.Life} life.");
    }

    private static void DriftingOnInferno(string level)
    {
        var field=ReadCoast(level);
        foreach(var (x,z,tx,tz,stepX,stepZ,age,endX,endZ) in new[]{
            (62,34,70,30,7,-4,522,35193,15420),(72,32,70,30,-6,-6,163,35916,15436),
            (75,31,78,34,5,5,301,39860,17332),(78,29,79,28,5,-6,67,40276,14482),
            (79,29,80,30,5,5,67,40763,15171)})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(field,31,29,new[]{(31f,28f)},
                new[]{(Tribe.Matak,UnitRole.Brave,67,83)},4752);
            var boat=sim.LaunchVehicle(Tribe.Blue,1,x,z);
            boat.Life=4910;
            sim.Tick();
            int start=sim.TickNumber;
            Check(boat.DriftSince==start && boat.Life==4909,"unmanned boat began returning from open sea");
            sim.Tick();
            Check(boat.DriftX==tx && boat.DriftZ==tz && boat.Life==4908,
                $"initial coastal landing from ({x},{z}): {boat.DriftX},{boat.DriftZ}");
            sim.Tick();
            Check(boat.Life==5000 && boat.X==x+stepX/512f && boat.Z==z+stepZ/512f,"drift moved by original velocity");
            while(boat.DriftSince>=0 && sim.TickNumber<start+1100) sim.Tick();
            int elapsed=sim.TickNumber-start;
            Console.WriteLine($"Empty Inferno boat from ({x},{z}) reached ({boat.X:F2},{boat.Z:F2}) after {elapsed} turns (original {age}).");
            Check(!boat.Stranded && boat.DriftSince<0 && elapsed==age && boat.Life==4999 &&
                boat.X==endX/512f && boat.Z==endZ/512f,
                "returned to shallow water and resumed normal decay");
        }
        var open=IslandSimulation.CreateFourTribeMatch(field,31,29,new[]{(31f,28f)},
            new[]{(Tribe.Matak,UnitRole.Brave,67,83)},4752);
        var lost=open.LaunchVehicle(Tribe.Blue,1,95,57);
        open.Tick();open.Tick();
        float dx=GridRoutes.Delta(lost.X,lost.DriftX,128),dz=GridRoutes.Delta(lost.Z,lost.DriftZ,128);
        Check(Math.Abs(dx*dx+dz*dz-64)<.1f && lost.DriftNextSearch==open.TickNumber+33,"deep-sea fallback course");
    }

    private static void DriftingBalloonsOnInferno(string level)
    {
        var field=ReadCoast(level);
        var locations=new[]{(48,32),(62,34),(75,31),(78,29),(42,32),(38,32),(56,112),
            (50,20),(80,29),(88,32),(96,12),(0,32),(40,21)};
        var destinations=new[]{(42,29),(64,37),(73,28),(79,28),(-1,-1),(-1,-1),(-1,-1),
            (47,13),(-1,-1),(-1,-1),(96,18),(2,43),(39,22)};
        foreach (int model in new[]{3,4})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(field,31,29,new[]{(31f,28f)},
                new[]{(Tribe.Matak,UnitRole.Brave,67,83)},4752);
            var balloons=locations.Select(c=>sim.LaunchVehicle(Tribe.Blue,model,c.Item1,c.Item2)).ToArray();
            var first=new int[balloons.Length];
            var moored=new int[balloons.Length];
            for (int turn=1;turn<=670;turn++)
            {
                sim.Tick();
                for (int i=0;i<balloons.Length;i++)
                {
                    var b=balloons[i];var coast=destinations[i];
                    if (coast.Item1<0)
                    {
                        Check(b.DriftSince<0 && b.X==locations[i].Item1 && b.Z==locations[i].Item2,
                            "an empty balloon left its coastal berth");
                        continue;
                    }
                    if (b.DriftSince>=0 && first[i]==0)
                    {
                        first[i]=turn;
                        Check(turn==64-i,"initially empty balloon started drifting on the wrong turn");
                    }
                    if (turn==first[i]+1 && first[i]>0)
                        Check(b.DriftX==coast.Item1 && b.DriftZ==coast.Item2,
                            $"balloon at {locations[i]} chose ({b.DriftX},{b.DriftZ}) instead of {coast}");
                    if (first[i]>0 && b.DriftSince<0 && moored[i]==0)
                    {
                        moored[i]=turn;
                        if (i is 1 or 7 or 10)
                        {
                            var end=i==1 ? (310,32716,18866) : i==7 ? (506,24093,6728) : (437,49152,9144);
                            Check(turn==end.Item1 && b.X==end.Item2/512f && b.Z==end.Item3/512f && b.Life==4999,
                                $"balloon {model} at {locations[i]} moored on {turn} at ({b.X*512},{b.Z*512})");
                        }
                    }
                }
            }
        }
        Console.WriteLine("Both empty balloon models passed eight open-sea departures, five parked controls and three measured moorings.");
    }

    private static void AbandonBoatOnInferno(string level,int spell,int model)
    {
        var world=ReadCoast(level);
        var sim=IslandSimulation.CreateFourTribeMatch(world,71,27,new[]{(31f,28f)},new[]{
            (Tribe.Dakini,UnitRole.Brave,84,30),(Tribe.Dakini,UnitRole.Brave,84,31),
            (Tribe.Matak,UnitRole.Brave,67,83)},4752);
        var boat=sim.LaunchVehicle(Tribe.Dakini,model,80,29);
        var crew=sim.Enemies.Where(p=>p.Tribe==Tribe.Dakini).ToArray();
        foreach(var person in crew) Check(sim.OrderBoard(person,boat),"rival crew boarding");
        for(int i=0;i<180 && boat.Passengers.Count!=2;i++) sim.Tick();
        Check(boat.Passengers.Count==2 && sim.OrderBoatMove(boat,75,31),"rival captain sailed to open sea");
        for(int i=0;i<140 && boat.Route!=null;i++) sim.Tick();
        Check(boat.X==75 && boat.Z==31 && boat.DriftSince<0,"manned hull at sea");
        sim.GrantHeadShot(spell);
        Check(spell==7 ? sim.CastHypnotism(75,31) : sim.CastSwarm(75,31),"cast at rival vessel");
        for(int i=0;i<120 && boat.DriftSince<0;i++) sim.Tick();
        int start=boat.DriftSince;
        Check(start>=0 && boat.Passengers.Count==0 && boat.Tribe==Tribe.Dakini,"abandoned rival hull");
        sim.Tick();
        Check(boat.DriftX==(boat.IsBalloon ? 73 : 78) && boat.DriftZ==(boat.IsBalloon ? 28 : 34),
            "abandoned vessel chose its native shore");
        if (boat.IsBalloon)
        {
            while (sim.TickNumber<start+128) sim.Tick();
            Check(boat.DriftSince==start && boat.Life==5000 && boat.X<75 && boat.Z<31,
                "expelled balloon crew left an empty hull flying toward its coastal cell");
            return;
        }
        while(boat.DriftSince>=0 && sim.TickNumber<start+450) sim.Tick();
        Check(sim.TickNumber-start==301 && boat.X==39860/512f && boat.Z==17332/512f && boat.Life==4999,
            "spell-emptied boat returned to the original berth");
        Console.WriteLine($"Inferno spell {spell} emptied an enemy boat. It returned to ({boat.X:F2},{boat.Z:F2}) after {sim.TickNumber-start} turns.");
    }

    private static void ReleaseAtShore(string level,int model)
    {
        var world=ReadCoast(level);
        var sim=IslandSimulation.CreateFourTribeMatch(world,84,28,new[]{(84f,29f),(84f,30f),(85f,29f)},
            new[]{(Tribe.Matak,UnitRole.Brave,66,83)},4752);
        var craft=sim.LaunchVehicle(Tribe.Blue,model,model==1 ? 80 : 83,29);
        var crew=sim.Braves.Take(craft.IsBalloon ? 2 : 3).ToArray();
        foreach (var p in crew) Check(sim.Orders.OrderBoard(p,craft),"accepted ordinary boarding");
        void Until(Func<bool> ready,string label)
        {
            int limit=sim.TickNumber+360;
            while (!ready() && sim.TickNumber<limit) sim.Tick();
            Check(ready(),label+" at "+sim.TickNumber);
        }
        Until(()=>craft.Passengers.Count==crew.Length,"crew boarded");
        void Sail(int x,int z)
        {
            Check(sim.Orders.OrderBoatMove(craft,x,z),"commanded whole craft");
            Until(()=>craft.Route==null,"destination reached");
        }
        Sail(78,32);
        Check(!sim.CanReleaseCrew(craft) && !sim.Orders.OrderReleaseCrew(craft,false) &&
            !sim.Orders.OrderReleaseCrew(craft,true) && craft.Passengers.Count==crew.Length,"open sea accepted exit");
        Sail(79,32);
        Check(sim.CanReleaseCrew(craft),"original two-cell beach rejected");
        var first=craft.Passengers[0];
        float height=craft.PassengerHeight;
        Check(sim.Orders.OrderReleaseCrew(craft,false) && first.Boat==null && first.IsAirborne &&
            first.AirDraw==96 && Math.Abs(first.AirHeight-height)<1 && craft.Passengers.Count==crew.Length-1,
            "single release removes first occupant at deck height");
        sim.Tick();
        Check(first.AirDraw==40 && Math.Abs(first.AirHeight-height-28)<3,"first leap frame");
        Until(()=>!first.IsAirborne && !first.HasDestination,"released passenger went ashore");
        Check(first.IsAlive && !first.IsDrowning && GridRoutes.WalkHeight(world,(int)first.X,(int)first.Z)>1,
            $"premature drowning at {first.X},{first.Z}");
        Sail(84,32);
        Check(craft.Passengers.Count==crew.Length-1 && (craft.IsBalloon ? craft.X==84 && craft.Z==32 :
            TerrainSurface.CellMean(world,(int)craft.X,(int)craft.Z)<=1),"whole-craft shore click must retain the crew");
        Check(sim.Orders.OrderReleaseCrew(craft,true) && craft.Passengers.Count==0 && !sim.CanReleaseCrew(craft) &&
            !sim.Orders.OrderReleaseCrew(craft,false),"release remaining occupants exactly once");
        Until(()=>crew.All(p=>!p.IsAirborne && !p.HasDestination),"all ashore");
        Check(crew.All(p=>p.IsAlive && !p.IsDrowning && p.Boat==null),"surviving released crew");
        Console.WriteLine($"Inferno vessel {model} retained its crew on a whole-hull shore order, rejected both releases at (78,32), and disembarked one then all at the coast.");
    }

    private static void ExerciseBalloon(int model)
    {
        var world=new Program.Field(48){CellNavigation=true};
        for (int z=4;z<38;z++)
        for (int x=4;x<38;x++)
            if (x<15 || x>21) world.SetHeight(x,z,64);
        int buildingCost=model==15 ? 1100 : 800;
        int envelopeCost=model==15 ? 300 : 1000;
        var workers=Enumerable.Range(0,8).Select(i=>((float)(7+i%2),(float)(14+i/2))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,8,15,workers,new[]{(Tribe.Matak,UnitRole.Brave,30,30)},4752);
        sim.AddLooseTimber(8,18,buildingCost+envelopeCost);
        var yard=sim.PlaceSettlementPlan(Tribe.Blue,model,10,13,0);
        Check(yard!=null && !yard.IsBoatyard && yard.Beds==6,"balloon workshop on land");
        void Until(Func<bool> condition,int turns,string description)
        {
            int end=sim.TickNumber+turns;
            while (!condition() && sim.TickNumber<end) sim.Tick();
            Check(condition(),description+$" at {sim.TickNumber}, model {model}, construction wood {yard.Wood}, envelope {yard.HullWood}");
        }
        foreach (var worker in sim.Braves) Check(sim.OrderBuild(worker,yard),"balloon workshop construction order");
        Until(()=>yard.Complete,2000,"workshop construction");
        Check(yard.Wood==buildingCost,"balloon workshop material");
        foreach (var person in sim.Braves.Take(6)) Check(sim.OrderEnterDwelling(person,yard),"envelope worker assignment");
        Check(!sim.OrderEnterDwelling(sim.Braves[6],yard),"workshop admitted seventh worker");
        Until(()=>sim.Boats.Count>0,2000,"balloon launch");
        var balloon=sim.Boats.Single();
        var captain=balloon.Passengers.Single();
        Check(balloon.IsBalloon && balloon.Model==model-12 && balloon.Capacity==2 &&
              sim.WoodSources[0].Wood==0 && captain.Boat==balloon,"envelope material or initial pilot");
        Check(sim.OrderBoatMove(balloon,8,15),"return balloon to launch field");
        Until(()=>balloon.Route==null,180,"balloon return");
        Check(sim.OrderBoard(sim.Braves[6],balloon) && sim.OrderBoard(sim.Braves[7],balloon),"balloon boarding");
        Until(()=>balloon.Passengers.Count==2,200,"balloon full");
        sim.Tick();
        Check(sim.Braves[6].BoardingBoat==null && sim.Braves[7].BoardingBoat==null,"balloon capacity release");
        Check(sim.OrderMove(captain,18,20),"pilot crossing to open water");
        Until(()=>balloon.Route==null,220,"arrival over sea");
        Check(balloon.X==18 && balloon.Z==20 && balloon.AirHeight>=170 && balloon.AirHeight<=230 &&
              !sim.OrderDisembark(balloon,18,20),"water hover or invalid disembark");
        Check(sim.OrderMove(captain,25,20),"flight over land");
        Until(()=>balloon.Route==null,160,"ordinary flight to land");
        var crew=balloon.Passengers.ToArray();
        Check(crew.Length==2 && balloon.X==25 && balloon.Z==20 && sim.OrderDisembark(balloon,26,21),
            "ordinary land movement ejected a rider");
        Until(()=>balloon.Passengers.Count==0,80,"explicit jump");
        Check(crew.All(p=>p.IsAirborne && p.AirHeight>=240 && p.AirDraw==40),"jump from the basket");
        float altitude=crew[0].AirHeight;
        sim.Tick(); Check(crew[0].AirHeight==altitude+28,"first exit gravity step");
        sim.Tick(); Check(crew[0].AirHeight==altitude+24,"second exit gravity step");
        Until(()=>crew.All(p=>!p.IsAirborne && !p.HasDestination),180,"crew returning to landing site");
        Check(crew.All(p=>p.IsAlive && p.X==26 && p.Z==21) && !sim.OrderBoatMove(balloon,18,20),
            "passenger landing / unpiloted balloon order");
        Console.WriteLine($"Balloon workshop {model} built and launched vehicle {balloon.Model}. Both passengers crossed open water, hovered and jumped ashore.");
    }

    private static void BlueWorkshop(string level,int model)
    {
        var sim=InfernoChecks.LoadMatch(level,out var land);
        for (int tick=0;tick<40;tick++) sim.Tick();
        int bx=(int)sim.Shaman.X,bz=(int)sim.Shaman.Z;
        var candidates=from dz in Enumerable.Range(-14,29)
                       from dx in Enumerable.Range(-14,29)
                       let distance=dx*dx+dz*dz
                       where distance>=9
                       orderby distance
                       select (x:GridRoutes.Wrap(bx+dx,128), z:GridRoutes.Wrap(bz+dz,128));
        DwellingSite yard=null;
        foreach (var cell in candidates)
        {
            for (int orientation=0;orientation<4;orientation++)
            {
                if (sim.AssessSettlementPlan(Tribe.Blue,model,cell.x,cell.z,orientation).BlockedCells!=0) continue;
                int dx=orientation==1 ? 2 : orientation==3 ? -2 : 0;
                int dz=orientation==0 ? 2 : orientation==2 ? -2 : 0;
                if (model==13) { dx=-dx;dz=-dz; }
                if (GridRoutes.Find(land,bx,bz,GridRoutes.Wrap(cell.x+dx,128),GridRoutes.Wrap(cell.z+dz,128))==null) continue;
                yard=sim.PlaceSettlementPlan(Tribe.Blue,model,cell.x,cell.z,orientation);
                break;
            }
            if (yard!=null) break;
        }
        Check(yard!=null,"no reachable workshop by Blue's original starting settlement");
        foreach (var person in sim.Braves) sim.OrderBuild(person,yard);
        while (!yard.Complete && sim.TickNumber<2500) sim.Tick();
        Check(yard.Complete,$"Blue real opening failed to construct {model} at {yard.X},{yard.Z} facing {yard.Orientation}");
        foreach (var person in sim.Braves.Take(yard.Beds)) sim.OrderEnterDwelling(person,yard);
        while (!sim.Boats.Any(v=>v.Tribe==Tribe.Blue) && sim.TickNumber<3800) sim.Tick();
        Check(sim.Boats.Any(v=>v.Tribe==Tribe.Blue),"Blue real opening failed to launch "+model);
        Console.WriteLine($"Inferno Blue workshop {model} at ({yard.X},{yard.Z}), orientation {yard.Orientation}, finished {yard.CompletedTurn}; original six Braves and trees launched at {sim.TickNumber}.");
    }

    private static void Exercise(int model)
    {
        var world=new Program.Field(48){CellNavigation=true};
        for(int z=4;z<30;z++)
        for(int x=4;x<30;x++)
            if(x<=12 || x>=22) world.SetHeight(x,z,64);

        var blue=Enumerable.Range(0,10).Select(i=>((float)(6+i%4),(float)(8+i/4))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,6,8,blue,new[]{(Tribe.Dakini,UnitRole.Brave,26,20)},4752);
        int buildingCost=model==13?500:1100;
        int hullCost=model==13?400:600;
        sim.AddLooseTimber(7,12,buildingCost+hullCost);
        Check(sim.PlaceSettlementPlan(Tribe.Blue,model,8,18,1)==null,"inland boatyard accepted");
        Check(sim.PlaceSettlementPlan(Tribe.Blue,model,18,18,1)==null,"ocean boathouse accepted");
        var yard=sim.PlaceSettlementPlan(Tribe.Blue,model,11,15,1);
        Check(yard!=null && yard.Construction.ApproachX==9,"shoreline facing or land door");
        void Until(Func<bool> condition,int bound,string why)
        {
            int end=sim.TickNumber+bound;
            while(!condition() && sim.TickNumber<end) sim.Tick();
            Check(condition(),why+$" at {sim.TickNumber}, yard {yard.Stage}/{yard.Wood}, hull wood {yard.HullWood}, workers {yard.WorkerCount}, inside {yard.ResidentCount}");
        }

        foreach(var person in sim.Braves) Check(sim.OrderBuild(person,yard),"construction order");
        Until(()=>yard.Complete,2700,"construction");
        Check(yard.Wood==buildingCost && world.GetHeight(14,15)==0,"yard cost or filling sea");
        for(int i=0;i<4;i++) Check(sim.OrderEnterDwelling(sim.Braves[i],yard),"shipwright order");
        Until(()=>sim.Boats.Count>0,2000,"launch");
        var boat=sim.Boats[0];
        Check(boat.Model==model-12 && boat.Tribe==Tribe.Blue && boat.Passengers.Count==1 &&
            boat.Passengers[0].Boat==boat && sim.WoodSources[0].Wood==0,"captain, hull model or timber");
        Check(sim.OrderBoatMove(boat,13,15),"return to pier");
        Until(()=>boat.Route==null,120,"return");
        var crew=sim.Braves.Skip(4).Take(5).ToArray();
        Check(!sim.OrderBoard(sim.Enemies[0],boat),"enemy boarded");
        foreach(var person in crew) Check(sim.OrderBoard(person,boat),"boarding order");
        Until(()=>boat.Passengers.Count==5,300,"boarding");
        for(int i=0;i<3;i++) sim.Tick();
        Check(crew.Count(p=>p.Boat==boat)==4 && crew.All(p=>p.BoardingBoat==null),"capacity/queue release");
        var first=boat.Passengers[0];
        Check(sim.OrderMove(first,18,19),"water order to rower");
        Until(()=>boat.Route==null,128,"sailing");
        Check(boat.X==18 && boat.Z==19 && boat.Passengers.Count==5,"water arrival");
        Check(sim.OrderMove(first,25,17),"individual shore order");
        Until(()=>first.Boat==null && !first.IsAirborne && !first.HasDestination,350,"individual landing");
        Check(boat.Passengers.Count==4 && first.X==25 && first.Z==17,"unexpected landing passengers");
        Check(sim.OrderDisembark(boat,25,19),"full crew landing");
        Until(()=>boat.Passengers.Count==0,300,"crew landing");
        Check(!sim.OrderBoatMove(boat,19,22),"empty boat sailed");
        Until(()=>crew.Where(p=>p.X>20).Count()==4,180,"disembarked people did not walk on the far shore");
    }
}
