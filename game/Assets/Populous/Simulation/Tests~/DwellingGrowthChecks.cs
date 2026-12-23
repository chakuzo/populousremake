using System;
using System.Linq;
using PopulousRemake;

internal static class DwellingGrowthChecks
{
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Housing life cycle: " + message);
    }

    internal static void Run()
    {
        CheckDoorRecruitment();
        CheckDoorIdleAge();
        CheckBirthWalk();
        CheckHouseReentry();
        CheckCrewVacatesPlot();
        CheckHouseHammeringAndExit();
        CheckFriendlyPlotVisitors();
        CheckVillageEntrances();
        CheckFoundationFootprints();
        foreach (var sample in new[]{(7,1187,890,593),(17,1390,1042,695),(27,1593,1195,796),
            (40,2390,1792,1195),(82,4000,3000,2000),(119,5187,3890,2593),(197,8000,6000,4000)})
            Check(DwellingSite.BirthCounterLimit(1,sample.Item1)==sample.Item2 &&
                DwellingSite.BirthCounterLimit(2,sample.Item1)==sample.Item3 &&
                DwellingSite.BirthCounterLimit(3,sample.Item1)==sample.Item4,"native population-dependent birth counter");
        var world = new Program.Field(48);
        for(int z=0;z<48;z++)
        for(int x=0;x<48;x++) world.SetHeight(x,z,128);
        var crew = Enumerable.Range(0,6).Select(i=>((float)(5+i%3),(float)(5+i/3))).ToArray();
        var sim = IslandSimulation.CreateFourTribeMatch(world,5,4,crew,
            new[]{(Tribe.Chumara,UnitRole.Warrior,32,30)},4752);
        sim.AddLooseTimber(6,8,1100);
        var home=sim.PlaceDwelling(sim.Braves[0],10,8);
        for(int i=1;i<6;i++) sim.OrderBuild(sim.Braves[i],home);
        int second=-1,third=-1,mediumDone=-1,largeDone=-1;
        int lastModel=1, fullBeds=0;
        while(sim.TickNumber<16000 && !(home.Model==3 && home.ResidentCount==5 && sim.Braves.Count>=12))
        {
            sim.Tick();
            if(home.Model!=lastModel)
            {
                Check(home.Model==lastModel+1 && home.Walls.Wood==100 && !home.Complete && home.ResidentCount==0,
                    "tier change skipped rebuilding or kept occupants inside");
                Check(home.Renewing(sim.TickNumber) && home.RenewalTurn==sim.TickNumber &&
                    home.UpperTurn<0 && home.ThatchTurn<0 && home.TrimTurn<0,"new frame inherited a previous roof");
                if(home.Model==2) second=sim.TickNumber; else third=sim.TickNumber;
                lastModel=home.Model;
            }
            if (home.Model>=2 && home.Complete)
                Check(home.UpperTurn>=home.RenewalTurn && home.ThatchTurn>=home.UpperTurn &&
                    home.TrimTurn>=home.ThatchTurn && home.TrimTurn<=sim.TickNumber &&
                    home.Renewing(sim.TickNumber)==(sim.TickNumber-home.TrimTurn<20),"roof did not follow timber deliveries");
            if (home.Model==2 && home.Complete)
            {
                if (mediumDone<0) mediumDone=sim.TickNumber;
                fullBeds=Math.Max(fullBeds,home.ResidentCount);
            }
            if (home.Model==3 && home.Complete && largeDone<0) largeDone=sim.TickNumber;
        }
        Check(second>0 && mediumDone>second && fullBeds==4 && third>mediumDone && largeDone>third &&
            home.ResidentCount==5 && sim.Braves.Count==12,"missing tier, housing capacity or completed roof");
        Check(home.Walls.Wood==300 && home.Walls.MaxDurability==6000 && home.Construction.DoorWood.Wood==100 &&
            sim.WoodSources[0].Wood==300,"upgrades consumed incorrect timber or changed maximum wall health");
        var walls=home.Walls;
        walls.Hit(4010);
        sim.Tick();sim.Tick();sim.Tick();
        Check(!home.Renewing(sim.TickNumber),"damage played a house promotion");
        Check(walls.Wood==100 && !home.Complete && home.ResidentCount==0 && home.Occupants.Count==0,
            "lost timber did not eject the household");
        Check(sim.OrderBuild(sim.Braves[0],home),"damaged house refused its repairer");
        int repairStart=sim.TickNumber;
        for (int i=0; i<1050; i++) sim.Tick();
        Check(home.Walls.Wood==100 && home.RepairDelay>0,"wood loss skipped the native damage delay");
        while(sim.TickNumber<repairStart+1800 && !home.Complete) sim.Tick();
        Check(home.Complete && home.Walls==walls && home.Model==3 && walls.Wood==300 &&
            home.Construction.DoorWood.Wood==0 && sim.WoodSources[0].Wood==200,"repair failed to consume two real loads");
        Console.WriteLine($"Housing upgrades/repair passed. Small to medium {second}–{mediumDone}, medium to large {third}–{largeDone}, repair {sim.TickNumber-repairStart} turns.");
    }

    private static void CheckVillageEntrances()
    {
        var land=new Program.Field(48);
        for (int z=0;z<48;z++) for (int x=0;x<48;x++) land.SetHeight(x,z,128);
        var tribe=Tribe.Dakini;
        var sim=IslandSimulation.CreateFourTribeMatch(land,4,5,new[]{(4f,6f)},
            new[]{(tribe,UnitRole.Shaman,26,31)},4752);
        Check(sim.PlaceSettlementPlan(tribe,4,28,31,1)!=null,"could not stage the village tower");
        // A cliff three cells west of the new house allows its foundation but
        // closes the last way into the west door once its walls go up.
        for(int dz=-1;dz<=1;dz++) land.SetHeight(34,30+dz,260);
        land.SetHeight(35,29,260);
        land.SetHeight(35,31,260);
        Check(sim.AssessSettlementPlan(tribe,1,37,30,1).BlockedCells==0 &&
            sim.PlaceSettlementPlan(tribe,1,37,30,1,preserveVillageAccess:true)==null,
            "the computer accepted a doorway sealed inside two cells");
        Check(sim.PlaceSettlementPlan(tribe,1,37,30,3,preserveVillageAccess:true)!=null,
            "the same site with an accessible door was rejected");
    }

    private static void CheckFoundationFootprints()
    {
        const int size=32;
        var plots=new BuildingPlots(size);
        foreach(var (model,angle,left,top,mask) in new[]{
            (1,0,-1,-1,"###/###/###"), (4,0,0,0,"#"), (5,2,-1,-1,"###/###/###/###"),
            (6,0,0,0,"##/##"), (7,1,-1,-1,"###/###/###"), (8,2,-2,-1,"####/####/####/####"),
            (13,0,-1,-1,".#./###/###"), (13,3,-1,-1,"##./###/##."),
            (15,0,-2,-3,".#.../.#.../#####/#####/#####"), (15,1,-3,-2,"..###/..###/..###/#####/..###"),
            (15,2,-2,-1,"#####/#####/#####/...#./...#."), (15,3,-1,-2,"###../#####/###../###../###..")})
        {
            var rows=mask.Split('/');
            plots.SetOccupied(0,0,10,12,true,model,angle);
            for (int z=-4;z<=4;z++) for(int x=-4;x<=4;x++)
            {
                bool expected=z>=top && z<top+rows.Length && x>=left && x<left+rows[0].Length &&
                    rows[z-top][x-left]=='#';
                int cx=GridRoutes.Wrap(x,size),cz=GridRoutes.Wrap(z,size);
                bool redirected=plots.Redirect(ref cx,ref cz);
                Check(redirected==expected && (!redirected || (cx,cz)==(10,12)),
                    $"unexpected solid cell on model {model}, rotation {angle}, offset {x},{z}");
            }
            plots.SetOccupied(0,0,0,0,false);
            Check(!plots.Contains(0,0),"removed foundation remained solid");
        }
        var land=new Program.Field(size);
        for(int z=0;z<size;z++) for(int x=0;x<size;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,3,4,new[]{(3f,5f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,23,24)},4752);
        var marked=sim.PlaceSettlementPlan(Tribe.Blue,5,13,13,2);
        bool Blocked(int x,int z) => (sim.AssessSettlementPlan(Tribe.Blue,4,x,z,0).Reasons & HutPlacementReason.Occupied)!=0;
        Check(marked!=null && !land.Buildings.Contains(13,13) && Blocked(11,12) && Blocked(15,16) &&
            !Blocked(16,13) && !Blocked(13,17),"native one-cell clearance around the marked Temple");
        Check(sim.CancelSettlementPlan(marked) && !Blocked(13,13),"cancelled Temple still reserves a plot");
        bool Steep(int model) => (sim.AssessSettlementPlan(Tribe.Blue,model,13,13,0).Reasons & HutPlacementReason.Steep)!=0;
        land.SetHeight(13,11,288);
        Check(!Steep(5),"Temple refused a 160-unit foundation slope");
        land.SetHeight(13,11,289);
        Check(Steep(5) && !Steep(4),"unexpected native slope boundary or Temple footprint");
        land.SetHeight(13,11,128);
        land.SetHeight(13,13,289);
        Check(Steep(4) && Steep(17),"tower or Guard Post ignored its 161-unit slope");
        land.SetHeight(13,13,128);
        land.SetHeight(12,12,243);
        land.SetHeight(15,15,22);
        Check(!Steep(1),"small house combined two shallow slopes on separate squares");
        land.SetHeight(12,12,128);
        land.SetHeight(15,15,128);
        foreach (var (model,angle,expected) in new[]{(1,0,36),(5,3,42),(6,0,25),(7,1,36),(8,3,49),(15,0,56)})
        {
            int blocked=0;
            for (int dz=-5;dz<=5;dz++) for (int dx=-5;dx<=5;dx++)
            {
                land.SetHeight(13+dx,13+dz,288);
                bool SteepForComputer() => (sim.AssessSettlementPlan(Tribe.Dakini,model,13,13,angle).Reasons &
                    HutPlacementReason.Steep)!=0;
                Check(!SteepForComputer(),$"CPU model {model} refused a 160-unit rise at {dx},{dz}");
                land.SetHeight(13+dx,13+dz,289);
                if (SteepForComputer()) blocked++;
                land.SetHeight(13+dx,13+dz,128);
            }
            Check(blocked==expected,$"CPU model {model} rejected {blocked} raised vertices, original rejected {expected}");
        }
        foreach(var (model,expected) in new[]{(1,16),(4,4),(5,20),(6,9),(7,16),(8,25),(13,14),(15,28)})
        for (int angle=0;angle<4;angle++)
        {
            var ground=TrainingHut.GradingArea(model,angle);
            int vertices=Enumerable.Range(0,ground.width*ground.depth).Count(i=>(ground.points&(1UL<<i))!=0);
            Check(vertices==expected,$"model {model}/{angle} grades {vertices} terrain vertices");
        }
    }

    internal static void NativeDockGround(string level)
    {
        var survey=InfernoChecks.LoadMatch(level,out _);
        while(survey.TickNumber<15) survey.Tick();
        uint[] expectedPermissions={0x824df92c,0xd2c6da6b,0xc5d41e8d,0x1a280e72};
        for (int owner=0;owner<4;owner++)
        {
            uint signature=2166136261;
            for (int z=0;z<128;z++)
            for (int x=0;x<128;x++)
            {
                uint mask=0;
                for(int angle=0;angle<4;angle++)
                    if(survey.AssessSettlementPlan((Tribe)owner,13,x,z,angle).BlockedCells==0) mask|=1u<<angle;
                signature=unchecked((signature^mask)*16777619);
            }
            Check(signature==expectedPermissions[owner],$"dock permission differs for {(Tribe)owner}, signature {signature:x8}");
        }
        foreach(var (x,z,angle,edge) in new[]{(36,38,0,"1100"),(37,25,1,"0001"),(26,25,2,"0000"),
            (22,39,3,"1111"),(34,40,0,"1100"),(37,36,1,"1000"),(36,25,2,"0000"),(21,38,3,"1100")})
        {
            var sim=InfernoChecks.LoadMatch(level,out var world);
            while(sim.TickNumber<15) sim.Tick();
            var site=sim.Orders.PlaceSettlementPlan(Tribe.Blue,13,x,z,angle);
            Check(site!=null,$"native dock refused at {x},{z}/{angle}");
            foreach(var worker in sim.Braves.Take(4)) Check(sim.Orders.OrderBuild(worker,site),"assign dock builder");
            while(!site.Complete && sim.TickNumber<2500) sim.Tick();
            Check(site.Complete,$"dock at {x},{z}/{angle} failed construction");
            var dock=site.Construction;
            for(int n=0;n<4;n++)
            {
                int row=angle==0 ? 3 : angle==2 ? 0 : n;
                int col=angle==1 ? 3 : angle==3 ? 0 : n;
                int i=row*dock.Ground.width+col;
                int actual=world.GetHeight(dock.PointX(i,128),dock.PointZ(i,128));
                Check(actual==edge[n]-'0',$"dock shore at {x},{z}/{angle}, vertex {n}: expected {edge[n]}, got {actual}");
            }
            foreach(var worker in sim.Braves.Take(4)) Check(sim.Orders.OrderEnterDwelling(worker,site),"assign shipwright");
            int deadline=sim.TickNumber+2000;
            while (site.BoatsLaunched==0 && sim.TickNumber<deadline) sim.Tick();
            int berthX=GridRoutes.Wrap(2*x-dock.ApproachX,128), berthZ=GridRoutes.Wrap(2*z-dock.ApproachZ,128);
            Check(site.BoatsLaunched==1,$"completed dock at {x},{z}/{angle} could not launch its paid hull " +
                $"({site.HullWood} wood, berth {berthX},{berthZ} mean {TerrainSurface.CellMean(world,berthX,berthZ)}, " +
                $"centre {TerrainSurface.Sample(world,berthX,berthZ)})");
            var boat=sim.Boats.Single(b=>b.Tribe==Tribe.Blue);
            Check(boat.Passengers.Count==1 && boat.X==berthX && boat.Z==berthZ,"piloted launch at the central berth");
            for (int turn=0;turn<180;turn++) sim.Tick();
            Check(boat.Route==null && boat.Passengers.Count==1 && (boat.X!=berthX || boat.Z!=berthZ),
                "boat did not clear the slipway");
        }
    }

    private static void CheckDoorRecruitment()
    {
        var order=new (int x,int z)[]{(-1,1),(0,1),(1,1),(1,0),(1,-1),(0,-1),(-1,-1),(-1,0),(0,0)};
        var facings=new (int x,int z)[]{(0,-1),(-1,0),(0,1),(1,0)};
        for (int angle=0;angle<4;angle++)
        {
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            // Two orientations straddle the world seam. Reverse the roster to distinguish
            // original cell visitation from the order people are stored in the simulation.
            int doorX=2+2*facings[angle].x,doorZ=2+2*facings[angle].z;
            var inside=order.Reverse().Select(p=>((float)GridRoutes.Wrap(doorX+p.x,32),(float)GridRoutes.Wrap(doorZ+p.z,32)));
            var crew=inside.Append(((float)GridRoutes.Wrap(doorX+2,32),(float)doorZ)).ToArray();
            var sim=IslandSimulation.CreateFourTribeMatch(land,12,12,crew,new[]{(Tribe.Dakini,UnitRole.Shaman,20,20)},4752);
            var house=sim.PlaceSettlementPlan(Tribe.Blue,1,2,2,angle);
            house.Construction.Stage=4;house.Construction.Wood=300;
            sim.Tick();
            int completed=sim.TickNumber;
            for (int i=0;i<order.Length;i++)
            {
                int invite=completed+17+16*i;
                while (sim.TickNumber<invite-1)
                {
                    sim.Tick();
                    Check(house.Occupants.Count==0,"premature door invitation");
                }
                sim.Tick();
                var expected=sim.Braves[order.Length-1-i];
                Check(house.Births==0 && house.Occupants.Count==1 && house.Occupants[0]==expected,
                    $"wrong door invitation in orientation {angle} on turn {invite}");
                Check(sim.OrderMove(expected,12,14),"ground order did not release the bed");
            }
            for(int t=0;t<50;t++) sim.Tick();
            Check(house.Occupants.Count==0 && house.Births==0,"a Brave outside the doorway area was summoned");
        }
    }

    private static void CheckDoorIdleAge()
    {
        var land=new Program.Field(32);
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,4,4,new[]{(9f,9f),(10f,8f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,22,22)},4752);
        var other=sim.PlaceSettlementPlan(Tribe.Blue,4,15,10,0);
        other.Construction.Stage=4;other.Construction.Wood=other.Construction.RequiredWood;
        sim.Tick();
        // The second building created starts its clock one turn ahead of the first.
        var home=sim.PlaceSettlementPlan(Tribe.Blue,1,10,10,0);
        home.Construction.Stage=4;home.Construction.Wood=300;sim.Tick();
        int invite=sim.TickNumber+16;
        while (sim.TickNumber<invite-1) sim.Tick();
        var firstCell=sim.Braves[0];
        var centre=sim.Braves[1];
        firstCell.VillageIdleTurns=16;
        centre.VillageIdleTurns=17;
        sim.Tick();
        Check(home.Occupants.Count==1 && home.Occupants[0]==centre,"door search ignored its building phase or idle boundary");
        Check(sim.OrderMove(centre,16,16),"could not clear the first door invitation");
        for(int i=0;i<16;i++) sim.Tick();
        Check(home.Occupants.Count==1 && home.Occupants[0]==firstCell,"waiting Brave missed the next door search");
    }

    private static void CheckBirthWalk()
    {
        var expected=new (int x,int z)[,] {
            {(-192,512),(512,128),(128,-512),(-512,-192)},
            {(0,0),(0,0),(0,0),(0,0)},
            {(0,192),(128,0),(0,-64),(-128,0)}
        };
        var directions=new[]{(0,-1),(-1,0),(0,1),(1,0)};
        var covered=new bool[3,4];
        for (int seed=0;seed<80 && covered.Cast<bool>().Any(v=>!v);seed++)
        {
            int orientation=seed%4;
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,5,7,new[]{(7f,8f),(8f,9f),(8f,10f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,25,23)},seed);
            var home=sim.PlaceSettlementPlan(Tribe.Blue,1,10,10,orientation);
            int family=home.HouseVariant;
            if (covered[family,orientation]) continue;
            covered[family,orientation]=true;
            home.Construction.Stage=4;home.Construction.Wood=300;sim.Tick();
            foreach (var adult in sim.Braves) Check(sim.OrderEnterDwelling(adult,home),"could not reserve the three beds");
            home.Growth=DwellingSite.BirthCounterLimit(home.Model,sim.TribePopulation(Tribe.Blue))-1;
            while (sim.Braves.Count==3 && sim.TickNumber<8) sim.Tick();
            Check(sim.Braves.Count==4,"due birth did not create a single follower");
            var child=sim.Braves[3];
            var (dx,dz)=expected[family,orientation];
            Check(child.X==10+dx/512f && child.Z==10+dz/512f && child.BirthHouse==home && !child.IsInsideHut,
                $"wrong newborn point at orientation {orientation}, family {family}");
            var (fx,fz)=directions[orientation];
            int raw=orientation==2 || orientation==3 && family!=0 ? 960 : 896;
            var hut=home.Construction;
            Check(hut.ExitX==10+fx*raw/512f && hut.ExitZ==10+fz*raw/512f &&
                hut.ApproachX==10+2*fx && hut.ApproachZ==10+2*fz,"rotated house doorway");
            for (int i=0;i<6;i++) sim.Tick();
            Check(child.IsMoving && child.BirthHouse==home && !child.IsInsideHut,"newborn walk interrupted or hidden");
            if (family==0)
            {
                Check(sim.OrderMove(child,4,12) && child.BirthHouse==null && !home.Emerging.Contains(child) &&
                    child.HasDestination && !child.IsInsideHut,"new order did not interrupt emergence");
            }
            else
            {
                for (int i=0;i<55;i++) sim.Tick();
                Check(child.BirthHouse==null && !child.IsInsideHut && home.Occupants.Count==3 &&
                    child.X==hut.ExitX && child.Z==hut.ExitZ,"newborn stole a bed from an assigned resident");
            }
        }
        Check(covered.Cast<bool>().All(v=>v),"did not exercise all native house styles and orientations");
    }

    private static void CheckHouseReentry()
    {
        var land=new Program.Field(32);
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,6,6,new[]{(9f,8f),(10f,8f),(11f,8f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,24,24)},4752);
        var house=sim.PlaceSettlementPlan(Tribe.Blue,1,10,10,0);
        house.Construction.Stage=4;
        house.Construction.Wood=300;
        sim.Tick();
        house.Growth=DwellingSite.BirthCounterLimit(1,sim.TribePopulation(Tribe.Blue))-1;
        while (house.ResidentCount<3 && sim.TickNumber<140) sim.Tick();
        Check(house.Births==1 && house.ResidentCount==3,"first household did not fill");
        var interior=IslandSimulation.DwellingCentres[house.HouseVariant,house.Orientation];
        foreach (var resident in house.Occupants.ToArray())
        {
            Check(Math.Abs(resident.X-house.X-interior.x/512f)<.01f && Math.Abs(resident.Z-house.Z-interior.z/512f)<.01f,
                "house counted a resident at its outer entrance");
            Check(sim.OrderMove(resident,10,7),"could not send resident outside");
        }
        Check(house.Occupants.Count==0,"reserved a bed after departure");
        int claims=0,lastClaim=-100,previous=0;
        for (int t=0;t<200 && house.ResidentCount<3;t++)
        {
            sim.Tick();
            if (house.Occupants.Count==previous) continue;
            Check(house.Occupants.Count==previous+1 && sim.TickNumber-lastClaim>=16,"automatic reservations were not staggered");
            lastClaim=sim.TickNumber;
            previous=house.Occupants.Count;
            claims++;
        }
        Check(claims==3 && house.ResidentCount==3 && house.Births==1,"empty beds waited for another birth");
    }

    private static void CheckCrewVacatesPlot()
    {
        var land=new Program.Field(32);
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,5,6,new[]{(9f,9f),(10f,9f),(9f,10f),(10f,10f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,24,24)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,1,10,10,0);
        var hut=site.Construction;
        hut.Wood=100;
        foreach (var worker in sim.Braves) Check(sim.OrderBuild(worker,site),"could not assign the house crew");
        bool onPlot(SimUnit person) => Math.Abs(GridRoutes.Nearest(person.X,32)-10)<=1 &&
            Math.Abs(GridRoutes.Nearest(person.Z,32)-10)<=1;
        int departing=-1;
        while (hut.Stage<0 && sim.TickNumber<100)
        {
            sim.Tick();
            if (departing<0 && hut.Workers.Any(p=>p.WorkAction==HutWorkAction.VacatePlot))
            {
                departing=sim.TickNumber;
                Check(hut.Workers.Any(onPlot),"crew began vacating an empty footprint");
            }
        }
        Check(departing>0 && hut.Stage>=0 && hut.FoundationReadyTurn==sim.TickNumber &&
            sim.TickNumber>=departing+16 && (sim.TickNumber-hut.PlacedTurn)%16==0 &&
            !hut.Workers.Any(onPlot),"foundation appeared around a builder or outside the plot update");
    }
    private static void CheckHouseHammeringAndExit()
    {
        for (int facing=0;facing<4;facing++)
        {
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            // One plot straddles the world seam. A single timber load leaves time for several hammer strokes.
            int plotX=facing==3 ? 0 : 10;
            var sim=IslandSimulation.CreateFourTribeMatch(land,5,6,new[]{(4f,9f),(5f,9f),(6f,9f),(7f,9f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,24,24)},4752);
            var site=sim.PlaceSettlementPlan(Tribe.Blue,1,plotX,10,facing);
            var hut=site.Construction;
            hut.Wood=100;
            var crew=sim.Braves.ToArray();
            var followUp=new[]{FollowerCommand.AtSettlement(site),new FollowerCommand(FollowerAction.Walk,5,8)};
            Check(sim.Orders.IssueCommandList(crew[2],followUp),"could not queue a walk after construction");
            foreach (var worker in crew) Check(sim.OrderBuild(worker,site),"crew refused construction order");
            var centre=hut.TimberPoint.Value;
            int strokes=0;
            var working=new System.Collections.Generic.HashSet<SimUnit>();
            sim.HutWorkSound+=(worker,action)=>
            {
                if (action!=HutWorkAction.Build || worker.HutOrder!=hut) return;
                float dx=GridRoutes.Delta(worker.WallX,centre.x,32),dz=GridRoutes.Delta(worker.WallZ,centre.z,32);
                Check(Math.Abs(dx*dx+dz*dz-.25f)<.001f &&
                    Math.Abs(GridRoutes.Delta(worker.X,worker.WallX,32))<.011f &&
                    Math.Abs(GridRoutes.Delta(worker.Z,worker.WallZ,32))<.011f,
                    "hammer sounded away from the half-cell construction circle");
                Check(dx*worker.FacingX+dz*worker.FacingZ>.48f,"hammer stroke faced away from the construction centre");
                strokes++;
                working.Add(worker);
            };
            while ((strokes<12 || working.Count!=crew.Length) && sim.TickNumber<600) sim.Tick();
            Check(working.Count==4 && strokes>=12,"construction crew never reached the working circle");
            hut.Wood=hut.RequiredWood;
            sim.Tick();
            Check(site.Complete && hut.WorkerCount==4,"workers lost their construction orders on the final delivery");
            int roof=sim.TickNumber;
            var held=crew[0];
            while (sim.TickNumber<roof+96)
            {
                held.X=hut.X;held.Z=hut.Z;
                sim.Tick();
                if (sim.TickNumber==roof+35)
                    Check(sim.OrderMove(crew[1],5,6),"explicit order could not recall a worker from a finished house");
                Check(hut.WorkerCount==(sim.TickNumber<roof+35 ? 4 : 3),"a crew finished while an assigned worker still occupied the plot");
            }
            Check(site.Births>0 || site.Growth>1133,"leaving builders stopped household growth");
            // Move only the remaining builders outside. An unassigned bystander stays in the house footprint.
            for (int tick=0;tick<40 && hut.WorkerCount>0;tick++)
            {
                sim.Shaman.X=hut.X;sim.Shaman.Z=hut.Z;
                foreach (var worker in hut.Workers) { worker.X=hut.ApproachX;worker.Z=hut.ApproachZ; }
                sim.Tick();
            }
            Check(hut.WorkerCount==0 && ((sim.TickNumber-hut.PlacedTurn)&15)==0,
                "an unrelated visitor blocked the completed house or the crew left between plan updates");
            Check(crew[1].HutOrder!=hut,"the finishing crew recalled a worker who already received another order");
            sim.Tick();
            Check(crew[2].HasDestination && crew[2].GoalX==5 && crew[2].GoalZ==8,
                "the worker lost his queued walk after the crew left the footprint");
        }
    }

    private static void CheckFriendlyPlotVisitors()
    {
        foreach (bool alreadyWalking in new[]{false,true})
        {
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,5,6,new[]{(9f,9f),(10f,9f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,25,25)},4752);
            var site=sim.PlaceSettlementPlan(Tribe.Blue,1,10,10,0);
            var hut=site.Construction;
            hut.Wood=100;
            foreach (var builder in sim.Braves) Check(sim.OrderBuild(builder,site),"could not staff visitor plot");
            var visitor=sim.Shaman;
            visitor.X=10; visitor.Z=10;
            if (alreadyWalking) Check(sim.OrderMove(visitor,18,10),"crossing order");
            bool cleared=false,receivedWalk=false;
            // Repeated passages held the original dock before its two patrols were sent away.
            // Keep the participant on the footprint until turn 96, then let its real walk finish.
            while (hut.Stage<0 && sim.TickNumber<320)
            {
                if (sim.TickNumber<96) { visitor.X=10; visitor.Z=10; }
                sim.Tick();
                cleared|=hut.Workers.Any(u=>u.WorkAction==HutWorkAction.ClearFriendlyPerson);
                if (visitor.HasDestination)
                {
                    receivedWalk=true;
                    if (alreadyWalking) Check(visitor.GoalX==18 && visitor.GoalZ==10,"builder replaced passing unit's route");
                }
                if (sim.TickNumber<96) Check(hut.Stage<0,"foundation formed around friendly bystander");
            }
            Check(cleared && receivedWalk && hut.Stage>=0 && !hut.OccupiesPlot(visitor.X,visitor.Z,32),
                "builder could not clear a friendly unit before laying the walls");
        }
    }

}
