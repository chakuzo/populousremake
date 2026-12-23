using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoStrategyChecks
{
    internal static void Run(string map)
    {
        CheckTrainingPreferences(map);
        CheckVillageRequests(map,false);
        CheckVillageRequests(map,true);
        CheckFleetSize(map);
        InfernoNavalCrewChecks.Run(map);
        CheckConstructionSearch(map);
        CheckIdleVillageWork(map);
        CheckRivalPlotVisitor();
        CheckConstructionCollectors();
        CheckConstructionWoodSearch();
        CheckLooseWoodPreference();
        CheckHousingBudget(map);
        CheckMatakVillageHarbour(map);
        BuildMatakHomeTower(map);
        CheckMatakTower(map,false);
        CheckMatakTower(map,true);
        CheckMatakVillageMarch(map);
        CheckMatakVillageMarch(map,relocated:true);
        CheckMatakVillageMarch(map,funded:true);
        CheckChumaraShaman(map);
        CheckChumaraShaman(map,60000);
        CheckChumaraShaman(map,86000);
        CheckChumaraShaman(map,171000);
        CheckChumaraShaman(map,256000);
        CheckShrineCompetition(map);
        SpyChecks.Fleet(map,true);
        SpyChecks.Fleet(map,false);
    }

    private static void CheckIdleVillageWork(string map)
    {
        // The same Matak Brave in the original became unemployed after dropping
        // wood. Removing just one or more of the three active projects at 2229
        // changed the order he received at 2236.
        foreach (var trial in new[]{(5,255),(8,255),(1,255),(0,255),(5,128)})
        {
            var (firstModel,age)=trial;
            var plan=InfernoOpening.Load(Path.GetDirectoryName(map)).Single(p=>p.Owner==Tribe.Matak);
            var sim=InfernoChecks.LoadMatch(map,out _,new[]{plan},403679499);
            DwellingSite first=null;
            if(firstModel==5) first=InfernoChecks.PlantTarget(sim,Tribe.Matak,5,66,90);
            if(firstModel==5 || firstModel==8)
            {
                var school=InfernoChecks.PlantTarget(sim,Tribe.Matak,8,66,95);
                first??=school;
            }
            if(firstModel!=0)
            {
                var house=InfernoChecks.PlantTarget(sim,Tribe.Matak,1,70,96);
                first??=house;
            }
            var standing=InfernoChecks.PlantTarget(sim,Tribe.Matak,1,75,87);
            standing.Construction.Stage=4;
            standing.Construction.Wood=standing.Construction.RequiredWood;
            var brave=sim.AddSettlementBrave(Tribe.Matak,67,92);
            brave.VillageIdleTurns=age;
            sim.Tick();
            if(brave.HutOrder!=null || brave.Residence!=null)
                throw new InvalidOperationException("An idle village Brave took work before the recorded age.");
            sim.Tick();
            if(age==128 ? brave.HutOrder!=null || brave.Residence!=null :
                first!=null ? brave.HutOrder!=first.Construction : brave.Residence!=standing)
                throw new InvalidOperationException($"Matak idle age {age} expected first project {firstModel}, got {brave.HutOrder?.X},{brave.HutOrder?.Z} home {brave.Residence?.X}.");
        }
        Console.WriteLine("Matak idle builders chose the original Temple, fire school, hut and standing-home alternatives.");
    }

    private static void CheckRivalPlotVisitor()
    {
        foreach (int model in new[]{1,4,5,8})
        {
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,24,25,new[]{(24f,27f)},
                new[]{(Tribe.Matak,UnitRole.Shaman,3,2),(Tribe.Matak,UnitRole.Brave,12,10),
                (Tribe.Matak,UnitRole.Brave,10,12),(Tribe.Matak,UnitRole.Firewarrior,10,10)},4752);
            var site=InfernoChecks.PlantTarget(sim,Tribe.Matak,model,10,10);
            var hut=site.Construction;
            hut.Wood=100;
            foreach (var worker in sim.Enemies.Where(p=>p.Role==UnitRole.Brave)) sim.OrderBuild(worker,site);
            var visitor=sim.Enemies.Single(p=>p.Role==UnitRole.Firewarrior);
            bool cleared=false;
            while (sim.TickNumber<200)
            {
                if (sim.TickNumber<100) { visitor.X=10; visitor.Z=10; }
                sim.Tick();
                cleared|=hut.Workers.Any(u=>u.WorkAction==HutWorkAction.ClearFriendlyPerson);
                if (hut.Stage>=0) break;
            }
            if (!cleared || sim.TickNumber<100 || hut.Stage<0 || hut.OccupiesPlot(visitor.X,visitor.Z,32))
                throw new InvalidOperationException($"Matak model {model} did not wait for the Firewarrior, turn {sim.TickNumber}.");
        }
        Console.WriteLine("Matak huts, towers, Temples and Firewarrior schools cleared the held visitor before their foundations.");
    }

    private static void CheckConstructionWoodSearch()
    {
        foreach (var owner in new[]{Tribe.Blue,Tribe.Matak})
        foreach (var offset in new[]{(0,0),(0,24),(0,25),(6,24),(7,24),(18,17),(18,18),(0,32)})
        {
            var land=new Program.Field(80);
            for (int z=0;z<land.Size;z++) for (int x=0;x<land.Size;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,40,35,new[]{(41f,35f)},
                new[]{(Tribe.Matak,UnitRole.Shaman,50,50)},4752);
            sim.StartDwellings(Array.Empty<(int,int,int)>());
            var site=InfernoChecks.PlantTarget(sim,owner,8,10,70);
            var hut=site.Construction;
            hut.Wood=100;hut.Stage=0;
            var worker=sim.AddSettlementBrave(owner,hut.ApproachX,hut.ApproachZ);
            sim.AddLooseTimber(GridRoutes.Wrap(hut.ApproachX+offset.Item1,80),
                GridRoutes.Wrap(hut.ApproachZ+offset.Item2,80),500);
            var wood=sim.WoodSources.Single();
            if (!sim.OrderBuild(worker,site)) throw new InvalidOperationException("Could not staff the timber test.");
            worker.NextHutAction=0;worker.WorkAction=HutWorkAction.WaitForWork;
            sim.Tick();
            bool available=offset.Item1*offset.Item1+offset.Item2*offset.Item2<625;
            if ((worker.Source==wood)!=available)
                throw new InvalidOperationException($"{owner} builder at {hut.ApproachX},{hut.ApproachZ} timber {offset} available {worker.Source==wood}, expected {available}.");
            if (!available && owner==Tribe.Blue && !sim.OrderGatherWood(worker,wood))
                throw new InvalidOperationException("An explicit timber order failed outside the automatic search.");
        }
        Console.WriteLine("The automatic timber search matched the measured 24 rings on flat ground, including the map seam.");
    }

    private static void CheckLooseWoodPreference()
    {
        foreach (var owner in new[]{Tribe.Blue,Tribe.Matak})
        foreach (int distance in new[]{5,6,7,8})
        {
            var land=new Program.Field(64);
            for (int z=0;z<64;z++) for (int x=0;x<64;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,50,40,new[]{(50f,42f)},
                new[]{(Tribe.Matak,UnitRole.Shaman,40,40)},4752);
            // An eastward trip across level ground costs exactly 2,000 per cell.
            const int workerX=20,workerZ=22;
            sim.StartDwellings(new[]{(workerX+3,workerZ,500)});
            var site=InfernoChecks.PlantTarget(sim,owner,8,15,15);
            var hut=site.Construction;
            sim.AddLooseTimber(workerX+distance,workerZ,500);
            hut.Wood=100;hut.Stage=0;
            var worker=sim.AddSettlementBrave(owner,workerX,workerZ);
            if (!sim.OrderBuild(worker,site)) throw new InvalidOperationException("Could not staff the timber preference test.");
            worker.NextHutAction=0;worker.WorkAction=HutWorkAction.WaitForWork;
            sim.Tick();
            bool expectsPile=distance<7;
            if (worker.Source?.IsLoose!=expectsPile)
                throw new InvalidOperationException($"{owner} chose the wrong source with a tree three cells and a pile {distance} cells away.");
        }
    }

    private static void CheckConstructionCollectors()
    {
        foreach (var owner in new[]{Tribe.Blue,Tribe.Matak})
        foreach (int count in new[]{1,2,3,4,5,7,8})
        {
            var land=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(land,2,2,new[]{(3f,2f)},
                new[]{(Tribe.Matak,UnitRole.Shaman,25,25)},4752);
            sim.StartDwellings(new[]{(16,12,1500),(16,13,1500)});
            var site=InfernoChecks.PlantTarget(sim,owner,8,10,10);
            var hut=site.Construction;
            hut.Wood=100;hut.Stage=0;
            var crew=new List<SimUnit>();
            for (int i=0;i<count;i++)
            {
                var worker=sim.AddSettlementBrave(owner,hut.ApproachX,hut.ApproachZ);
                if (!sim.OrderBuild(worker,site)) throw new InvalidOperationException("Could not staff the Firewarrior school.");
                worker.NextHutAction=0;worker.WorkAction=HutWorkAction.WaitForWork;
                crew.Add(worker);
            }
            // The first worker is still busy after an earlier delivery. In the
            // original a later member of the same pair could fetch the next load.
            if (count>1) crew[0].NextGatherTurn=120;
            sim.Tick();
            int expected=Math.Max(1,count/2);
            int collecting=crew.Count(w=>w.Source!=null);
            if (collecting!=expected || count>1 && crew[0].Source!=null)
                throw new InvalidOperationException($"{owner} school with {count} builders sent {collecting} collectors, expected {expected}.");
        }
        Console.WriteLine("Odd and even crews sent the original number of wood collectors, including later-listed builders.");
    }

    private static void CheckTrainingPreferences(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var roles=new[]{UnitRole.Spy,UnitRole.Preacher,UnitRole.Warrior,UnitRole.Firewarrior};
        foreach (var plan in plans)
        {
            bool yellow=plan.Owner==Tribe.Chumara;
            if (!roles.Select(plan.TrainingPercentage).SequenceEqual(yellow ? new[]{10,10,10,30} : new[]{0,20,20,20}))
                throw new InvalidOperationException($"Wrong initial trainee percentages for {plan.Owner}.");
            var sim=InfernoChecks.LoadMatch(map,out _,new[]{plan});
            for (int i=0;i<9;i++)
            {
                var farm=InfernoChecks.PlantTarget(sim,plan.Owner,3,11+4*i,23);
                farm.Construction.Wood=farm.Construction.RequiredWood;
                farm.Construction.Stage=4;
                typeof(IslandSimulation).GetMethod("UpdateVillageBudget",System.Reflection.BindingFlags.NonPublic|
                    System.Reflection.BindingFlags.Instance).Invoke(sim,new object[]{plan});
                if (plan.DevelopedTraining!=(i==8)) throw new InvalidOperationException("Specialist targets changed at the wrong farm count.");
            }
            if (!roles.Select(plan.TrainingPercentage).SequenceEqual(yellow ? new[]{10,20,20,35} : new[]{0,25,30,30}))
                throw new InvalidOperationException($"Wrong developed trainee percentages for {plan.Owner}.");
        }
        var matak=plans.Single(plan=>plan.Owner==Tribe.Matak);
        foreach (int population in new[]{23,24})
        {
            var field=new Program.Field(32);
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) field.SetHeight(x,z,128);
            var members=new List<(Tribe,UnitRole,int,int)> { (Tribe.Matak,UnitRole.Shaman,10,10) };
            for (int i=1;i<population;i++) members.Add((Tribe.Matak,i<=5 ? UnitRole.Preacher : UnitRole.Brave,10,12));
            var sim=IslandSimulation.CreateFourTribeMatch(field,3,3,new[]{(4f,4f)},members,4752);
            sim.StartDwellings(Array.Empty<(int,int,int)>());
            var temple=InfernoChecks.PlantTarget(sim,Tribe.Matak,5,10,16);
            temple.Construction.Wood=temple.Construction.RequiredWood;
            temple.Construction.Stage=4;
            typeof(IslandSimulation).GetMethod("TrainComputerFollowers",System.Reflection.BindingFlags.NonPublic|
                System.Reflection.BindingFlags.Instance).Invoke(sim,new object[]{matak});
            if (temple.Construction.QueuedCount!=population/4-5)
                throw new InvalidOperationException($"A 25% training target queued the wrong number with five Preachers and {population} people.");
        }
        Console.WriteLine("All three specialist budgets matched at zero, eight and nine farms. A 25% order recruited its sixth pupil at population 24.");
    }

    private static void CheckVillageRequests(string map,bool greenSchools)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var green=plans.Single(p=>p.Owner==Tribe.Matak);
        var marked=new Dictionary<Tribe,int>();
        int dock=-1;
        if (!plans.Single(p=>p.Owner==Tribe.Chumara).WantsBuilding(13) || green.WantsBuilding(13))
            throw new InvalidOperationException("Wrong starting Boathouse preferences in the installed scripts.");
        while(sim.TickNumber<2400 && (greenSchools ? dock<0 : marked.Count<3))
        {
            sim.Tick();
            int t=sim.TickNumber;
            if (t==100)
            {
                void Complete(Tribe tribe,int model,int x,int z)
                {
                    var building=InfernoChecks.PlantTarget(sim,tribe,model,x,z);
                    building.Construction.Wood=building.Construction.RequiredWood;
                    building.Construction.Stage=4;
                }
                if (greenSchools)
                {
                    Complete(Tribe.Matak,5,67,96);
                    Complete(Tribe.Matak,8,72,97);
                }
                else Complete(Tribe.Blue,5,36,35);
            }
            if (t>=252 && t<=255)
            {
                if (greenSchools)
                {
                    if (green.WantsBuilding(13)!=(t>=253) || green.WantsBuilding(7)!=(t>=253))
                        throw new InvalidOperationException("Matak did not unlock its Boathouse and Warrior school on the native scan.");
                }
                else foreach(var plan in plans)
                    if (plan.WantsBuilding(5)!=(t>=256-(int)plan.Owner))
                        throw new InvalidOperationException($"The {plan.Owner} response to Blue's Temple missed turn {t}.");
            }
            foreach(var site in sim.Dwellings)
            {
                if (site.Tribe!=Tribe.Blue && site.Model==5 && !marked.ContainsKey(site.Tribe)) marked[site.Tribe]=t;
                if (site.Tribe==Tribe.Matak && site.IsBoatyard && dock<0) dock=t;
            }
        }
        if (greenSchools ? dock<0 : marked.Count<3 || marked.Values.Any(turn=>turn>=1500))
            throw new InvalidOperationException($"Early original school requests failed to produce their plans (dock {dock}).");
        Console.WriteLine(greenSchools ? $"Matak marked a Boathouse on {dock} after its two schools opened on 100." :
            $"Blue's turn-100 Temple drew plans from all three rivals: {string.Join(", ",marked)}.");
    }

    private static void CheckConstructionSearch(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var green=plans.Single(plan=>plan.Owner==Tribe.Matak);
        green.RequestBuilding(13);
        var sim=InfernoChecks.LoadMatch(map,out var field,plans,403679499);
        var cells=new List<(int x,int z)> { (79,90) };
        var water=new HashSet<(int,int)> { cells[0] };
        foreach (int count in new[]{99,100,101,102,104})
        {
            for (int i=0;cells.Count<count && i<cells.Count;i++)
            {
                var (x,z)=cells[i];
                foreach (var (dx,dz) in new[]{(1,0),(-1,0),(0,1),(0,-1)})
                {
                    var next=(x+dx,z+dz);
                    if (cells.Count<count && TerrainSurface.OpenSeaCell(field,next.Item1,next.Item2) && water.Add(next))
                        cells.Add(next);
                }
            }
            if (cells.Count!=count || IslandSimulation.HasFleetBasin(field.Size,78,90,(x,z)=>water.Contains((x,z)))!=(count>=102))
                throw new InvalidOperationException($"Matak's east yard chose the wrong bay with {count} water cells.");
        }
        var intervals=new HashSet<int>();
        int firstYellow=-1,previous=0;
        while (sim.TickNumber<550)
        {
            sim.Tick();
            if (green.NextProjectTurn!=previous)
            {
                if (previous!=0) intervals.Add(green.NextProjectTurn-previous);
                previous=green.NextProjectTurn;
            }
            if (firstYellow<0 && sim.Dwellings.Any(d=>d.Tribe==Tribe.Chumara && d.IsHouse)) firstYellow=sim.TickNumber;
        }
        var dock=sim.Dwellings.SingleOrDefault(d=>d.Tribe==Tribe.Matak && d.IsBoatyard);
        if (dock==null || (dock.X,dock.Z,dock.Orientation,dock.Construction.PlacedTurn)!=(76,90,1,84) ||
            sim.Dwellings.Any(d=>d.Tribe==Tribe.Chumara && d.IsBoatyard) || firstYellow<138 || firstYellow>169 ||
            intervals.Count<2 || intervals.Any(interval=>interval<65 || interval>80))
            throw new InvalidOperationException($"Early Boathouse, Yellow hut or project clock changed: {dock?.X},{dock?.Z}, {firstYellow}.");
        Console.WriteLine($"Matak east dock on {dock.Construction.PlacedTurn}; Chumara searched its coast while marking a house on {firstYellow}.");
    }

    private static void CheckHousingBudget(string map)
    {
        foreach (var (tier,budget,expectHouse) in new[]{(0,1,false),(0,2,true),(1,4,false),(2,5,false),
                 (2,6,true),(3,6,false),(3,7,true)})
        {
            var plan=InfernoOpening.Load(Path.GetDirectoryName(map)).Single(p=>p.Owner==Tribe.Matak);
            var sim=InfernoChecks.LoadMatch(map,out _,new[]{plan},403679499);
            if (tier!=0)
            {
                var roof=InfernoChecks.PlantTarget(sim,Tribe.Matak,tier,67,95);
                roof.Construction.Wood=roof.Construction.RequiredWood;
                roof.Construction.Stage=4;
            }
            plan.HousePercentage=budget;
            for (int i=0;i<180;i++) sim.Tick();
            bool added=sim.Dwellings.Any(site=>site.Tribe==Tribe.Matak && site.IsHouse && site.Construction.PlacedTurn>0);
            if (added!=expectHouse) throw new InvalidOperationException($"Tier {tier} and budget {budget} produced housing={added}.");
        }
    }

    private static void CheckMatakVillageHarbour(string level)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        DwellingSite yard=null;
        while (!sim.SkirmishEnded && sim.TickNumber<9500)
        {
            sim.Tick();
            if (yard==null) yard=sim.Dwellings.FirstOrDefault(site=>site.Tribe==Tribe.Matak && site.IsBoatyard);
            if (yard?.BoatsLaunched>=2) break;
        }
        Console.WriteLine($"Matak village boatyard at {yard?.X},{yard?.Z}: {yard?.BoatsLaunched} launches by turn {sim.TickNumber}.");
        if (yard?.BoatsLaunched!=2 || !yard.Complete || yard.Occupants.Count!=0)
            throw new InvalidOperationException("The Matak village failed to build a working boatyard on its claimed coast.");
    }

    private static void CheckFleetSize(string map)
    {
        var plan=InfernoOpening.Load(Path.GetDirectoryName(map)).Single(p=>p.Owner==Tribe.Matak);
        if (plan.PeoplePerBoat!=8) throw new InvalidOperationException("Missing native Matak boat allocation.");
        foreach (int population in new[]{23,24,25})
        {
            var sim=InfernoChecks.LoadMatch(map,out _);
            while (sim.TribePopulation(Tribe.Matak)<population) sim.AddSettlementBrave(Tribe.Matak,67,84);
            var yard=InfernoChecks.PlantTarget(sim,Tribe.Matak,13,68,83);
            yard.Construction.Stage=4;
            yard.Construction.Wood=yard.Construction.RequiredWood;
            var hull=sim.LaunchVehicle(Tribe.Matak,1,68,75);
            sim.LaunchVehicle(Tribe.Matak,1,68,74);
            sim.LaunchVehicle(Tribe.Matak,1,68,73);
            void Staff() => typeof(IslandSimulation).GetMethod("ServiceBoatyard",System.Reflection.BindingFlags.NonPublic|
                System.Reflection.BindingFlags.Instance).Invoke(sim,new object[]{plan});
            Staff();
            if (yard.Occupants.Count!=(population>=24 ? 1 : 0))
                throw new InvalidOperationException($"The Matak yard mishandled three boats and {population} people.");
            hull.Life=0;
            int before=yard.Occupants.Count;
            Staff();
            if (yard.Occupants.Count!=before+1) throw new InvalidOperationException("A lost boat kept its place in the fleet.");
        }
        Console.WriteLine("Three Matak boats fulfil a population of 23. A 24th person or a lost hull lets the yard recruit again.");
    }

    private static void CheckMatakVillageMarch(string map,bool relocated=false,bool funded=false)
    {
        var world=new Program.Field(128){CellNavigation=true};
        using(var file=new BinaryReader(File.OpenRead(map)))
            for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,file.ReadUInt16());
        TerrainSurface.PrepareCoast(world);
        var soldiers=new List<(Tribe,UnitRole,int,int)>();
        foreach(var role in new[]{UnitRole.Warrior,UnitRole.Firewarrior,UnitRole.Preacher})
            for (int n=0;n<8;n++) soldiers.Add((Tribe.Matak,role,50+n*3,84));
        var sim=IslandSimulation.CreateFourTribeMatch(world,31,30,new[]{(30f,31f)},soldiers,4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        while (sim.TickNumber<1404) sim.Tick();
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        sim.StartInfernoOpponents(plans);
        var matak=plans.Single(p=>p.Owner==Tribe.Matak);
        matak.Mana=funded ? 600000 : 20000;
        if (relocated)
        {
            matak.HomeTower=InfernoChecks.PlantTarget(sim,Tribe.Matak,4,73,95);
            matak.HomeTower.Construction.Wood=500;
            matak.HomeTower.Construction.Stage=4;
        }
        var marchers=sim.Enemies.Where(p=>p.Role==UnitRole.Warrior).Take(5)
            .Concat(sim.Enemies.Where(p=>p.Role==UnitRole.Firewarrior).Take(2)).ToArray();
        bool Near(SimUnit p,int x,int z) => Math.Pow(p.X-x,2)+Math.Pow(p.Z-z,2)<=12.25;
        int home=-1,approach=-1,contact=-1;
        int decision=funded ? 1405+6*2048 : 1405;
        while(sim.TickNumber<decision+1895 && !sim.SkirmishEnded)
        {
            if (funded) matak.Mana=600000;
            sim.Tick();
            if (sim.TickNumber<decision)
            {
                if (sim.GreenRaidOrders!=0 || sim.GreenStrategyStage!=0)
                    throw new InvalidOperationException("An untriggered tower lookout mobilized too early.");
                continue;
            }
            if (home<0 && marchers.All(p=>Near(p,relocated ? 73 : 78,relocated ? 95 : 85))) home=sim.TickNumber;
            if (approach<0 && marchers.All(p=>Near(p,29,48))) approach=sim.TickNumber;
            if (marchers.Any(p=>p.AttackTarget?.Tribe==Tribe.Blue)) { contact=sim.TickNumber; break; }
        }
        Console.WriteLine($"Matak village march after turn {decision}. Home muster {home}, Blue approach {approach}, first attack {contact}, {sim.GreenRaidOrders} marchers.");
        if (sim.GreenStrategyStage!=1 || sim.GreenRaidOrders!=10 || home<=decision || approach<=home || contact<=approach)
            throw new InvalidOperationException("The first Matak village party missed a rally or failed to reach Blue.");
    }

    // Match the original fixture's SET_USER_VARIABLE_VALUE. All orders after this
    // initial script state go through the game's four-tribe decision tick.
    internal static void Stage(IslandSimulation sim,string property,int value) =>
        typeof(IslandSimulation).GetProperty(property,System.Reflection.BindingFlags.NonPublic|
            System.Reflection.BindingFlags.Instance).SetValue(sim,value);

    private static void CheckChumaraShaman(string map,int crossingFunds=600000)
    {
        var world=new Program.Field(128){CellNavigation=true};
        using(var file=new BinaryReader(File.OpenRead(map)))
            for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,file.ReadUInt16());
        TerrainSurface.PrepareCoast(world);
        var people=Enumerable.Range(0,8).Select(i=>(Tribe.Chumara,UnitRole.Brave,84+i%2,29+i/2)).ToList();
        people.Add((Tribe.Chumara,UnitRole.Shaman,86,33));
        var sim=IslandSimulation.CreateFourTribeMatch(world,31,30,new[]{(31f,32f),(32f,32f),(30f,37f),(36f,23f)},people,4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        sim.AddLooseTimber(85,30,2400);
        var yard=sim.PlaceSettlementPlan(Tribe.Chumara,13,82,29,3);
        var builders=sim.Enemies.Where(p=>p.Role==UnitRole.Brave).ToArray();
        foreach(var worker in builders) sim.OrderBuild(worker,yard);
        while(!yard.Complete && sim.TickNumber<3000) sim.Tick();
        foreach(var p in builders.Take(3)) sim.OrderEnterDwelling(p,yard);
        while(sim.Boats.Count<2 && sim.TickNumber<5000) sim.Tick();
        if (sim.Boats.Count<2) throw new InvalidOperationException("Missing both test hulls.");
        var profiles=InfernoOpening.Load(Path.GetDirectoryName(map));
        var yellow=profiles.Single(p=>p.Owner==Tribe.Chumara);
        var shaman=sim.Enemies.Single(p=>p.Role==UnitRole.Shaman);
        sim.StartInfernoOpponents(profiles);
        Stage(sim,"YellowStrategyStage",4);
        var times=new List<int>();
        var targets=new List<(float,float)>();
        sim.HypnotismStarted+=spell=>{
            if (spell.Owner!=Tribe.Chumara) return;
            times.Add(sim.TickNumber);
            targets.Add((spell.X,spell.Z));
        };
        int firstBoard=-1,landing=-1,reboard=-1,home=-1;
        bool withdrew=crossingFunds<85000;
        int expectedShots=Math.Min(3,crossingFunds/85000);
        float landingX=-1;
        int homeOrder=-1;
        int until=sim.TickNumber+4200;
        while (sim.TickNumber<until && !sim.SkirmishEnded)
        {
            if (firstBoard<0 || sim.TickNumber<firstBoard+64) yellow.Mana=600000;
            else if (sim.TickNumber==firstBoard+64) yellow.Mana=crossingFunds;
            sim.Tick();
            if (firstBoard<0 && shaman.Boat!=null) firstBoard=sim.TickNumber;
            if (firstBoard>=0 && landing<0 && shaman.Boat==null) { landing=sim.TickNumber;landingX=shaman.X; }
            if (landing>=0 && shaman.Boat==null && Math.Abs(shaman.GoalX-yellow.TowerX)<=1 &&
                Math.Abs(shaman.GoalZ-yellow.TowerZ)<=2 && homeOrder<0) homeOrder=sim.TickNumber;
            if (!withdrew && expectedShots<3 && homeOrder>=0) break;
            if (withdrew && landing>=0 && Math.Abs(shaman.X-yellow.TowerX)<2 && Math.Abs(shaman.Z-yellow.TowerZ)<3)
            { home=sim.TickNumber;break; }
            if (times.Count==3 && shaman.Boat!=null && reboard<0) reboard=sim.TickNumber;
            if (reboard>=0 && shaman.Boat==null) { home=sim.TickNumber;break; }
        }
        Console.WriteLine($"Chumara Shaman with {crossingFunds} mana boarded {firstBoard}, landed {landing}, Hypnotism {string.Join("/",times)}, reboarded {reboard}, home order {homeOrder}, home arrival {home}.");
        if (withdrew)
        {
            if (firstBoard<0 || landing<=firstBoard || times.Count!=0 || home<=landing || reboard>=0 || landingX<60)
                throw new InvalidOperationException("Chumara failed to bring the unfunded Shaman directly home by boat.");
            return;
        }
        if (expectedShots<3)
        {
            if (landingX>50 || times.Count!=expectedShots || homeOrder<=times.Last())
                throw new InvalidOperationException("The landing party kept spending after its last funded Hypnotism.");
            return;
        }
        if (firstBoard<0 || landing<=firstBoard || times.Count!=3 || times[0]<landing || times[1]!=times[0]+4 ||
            times[2]!=times[1]+4 || targets.Distinct().Count()!=1 || reboard<=times[2] || home<=reboard)
            throw new InvalidOperationException("Chumara's Shaman missed her three-cast naval sortie or the home crossing.");
    }

    private static void CheckShrineCompetition(string map)
    {
        var world=new Program.Field(128){CellNavigation=true};
        for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,192);
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var marker=plans[2].Marker(13);
        var roster=new List<(Tribe,UnitRole,int,int)>();
        for(int i=0;i<52;i++)roster.Add((Tribe.Matak,i<20 ? UnitRole.Warrior : UnitRole.Brave,75+i%3,83+i/5%3));
        roster.Add((Tribe.Matak,UnitRole.Shaman,75,82));
        roster.Add((Tribe.Dakini,UnitRole.Shaman,30,124));
        var sim=IslandSimulation.CreateFourTribeMatch(world,31,30,new[]{(30f,32f)},roster,4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        sim.StartInfernoOpponents(plans);
        bool fight=false;
        while (sim.TickNumber<2450 && !fight)
        {
            if (sim.TickNumber==1404)
            {
                Stage(sim,"GreenStrategyStage",4);
                for(int i=0;i<12;i++)sim.AddSettlementBrave(Tribe.Dakini,marker.x,marker.z);
            }
            sim.Tick();
            if (sim.TickNumber==1405 && (sim.GreenStrategyStage!=5 || sim.GreenRaidOrders!=8))
                throw new InvalidOperationException($"Green shrine decision: stage {sim.GreenStrategyStage}, {sim.GreenRaidOrders} orders.");
            fight=sim.Enemies.Any(p=>p.Tribe==Tribe.Matak && p.AttackTarget?.Tribe==Tribe.Dakini);
        }
        Console.WriteLine($"Matak's eight-strong party made contact with Red at shrine {marker} on turn {sim.TickNumber}: {fight}.");
        if (!fight) throw new InvalidOperationException("Green never reached its rival at the shrine.");
    }

    private static void BuildMatakHomeTower(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out var world,plans,seed:-940154202);
        var matak=plans.Single(plan=>plan.Owner==Tribe.Matak);
        while (sim.TickNumber<48) sim.Tick();
        var site=matak.HomeTower;
        if (site==null || site.Orientation!=3 || (site.X,site.Z)!=(78,85) || site.WorkerCount!=2 ||
            world.GetHeight(80,85)>world.WaterHeight || site.Construction.ApproachX!=79)
            throw new InvalidOperationException("The Matak shoreline tower did not receive its two original builders.");
        while (!site.Complete && sim.TickNumber<900) sim.Tick();
        if (!site.Complete || site.Wood<site.Construction.RequiredWood)
            throw new InvalidOperationException("Matak builders failed to deliver the boat-side tower's 500 wood.");
        Console.WriteLine($"Matak completed the east-facing home tower with {site.Wood} wood on turn {sim.TickNumber}.");
    }

    private static void CheckMatakTower(string map,bool coast)
    {
        var world=new Program.Field(128){CellNavigation=true};
        if (coast)
        {
            using var file=new BinaryReader(File.OpenRead(map));
            for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,file.ReadUInt16());
            TerrainSurface.PrepareCoast(world);
        }
        else for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,192);
        var soldiers=new List<(Tribe,UnitRole,int,int)>();
        foreach(var role in new[]{UnitRole.Warrior,UnitRole.Firewarrior,UnitRole.Brave,UnitRole.Preacher})
            for (int i=0;i<10;i++) soldiers.Add((Tribe.Matak,role,75+i%3,83+i/3));
        soldiers.Add((Tribe.Matak,UnitRole.Shaman,74,83));
        var sim=IslandSimulation.CreateFourTribeMatch(world,31,30,new[]{(30f,31f)},soldiers,4752);
        var profiles=InfernoOpening.Load(Path.GetDirectoryName(map));
        var green=profiles.Single(p=>p.Owner==Tribe.Matak);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        sim.StartInfernoOpponents(profiles);
        var caster=sim.Enemies.Single(p=>p.Role==UnitRole.Shaman);
        GroundSpellCast landslide=null;
        int launched=-1,firstShot=-1,gathered=-1,homeOrder=-1,homeAgain=-1;
        bool NearHome(float x,float z) => Math.Abs(x-green.TowerX)<=2 && Math.Abs(z-green.TowerZ)<=2;
        sim.GroundSpellStarted+=spell=>
        {
            if (spell.Model==10 && spell.Fire.Owner==Tribe.Matak && landslide==null)
            {
                firstShot=sim.TickNumber;landslide=spell;
            }
        };
        int charges=sim.SpellShots(10);
        while (sim.TickNumber<5300 && landslide==null)
        {
            green.Mana=600000;
            sim.Tick();
            int t=sim.TickNumber;
            if (t==1405 && (sim.GreenStrategyStage!=0 || sim.GreenRaidOrders!=0))
                throw new InvalidOperationException("High-mana Matak attacked without the Blue border tower.");
            if (t==3000)
            {
                var tower=sim.PlaceSettlementPlan(Tribe.Blue,4,coast ? 39 : 36,coast ? 81 : 79);
                if (tower==null) throw new InvalidOperationException("The control tower was rejected.");
                tower.Construction.Wood=tower.Construction.RequiredWood;tower.Construction.Stage=4;
            }
            if (sim.GreenStrategyStage==1 && launched<0) launched=t;
            if (launched>=0 && gathered<0 && NearHome(caster.X,caster.Z)) gathered=t;
        }
        if (landslide!=null)
        {
            while (sim.TickNumber<firstShot+900 && homeAgain<0)
            {
                sim.Tick();
                if (homeOrder<0 && NearHome(caster.GoalX,caster.GoalZ)) homeOrder=sim.TickNumber;
                if (homeOrder>=0 && NearHome(caster.X,caster.Z)) homeAgain=sim.TickNumber;
            }
            var post=green.SpellDefence.Value;
            int resumedPost=-1,arrivedAtPost=-1;
            while (sim.TickNumber<firstShot+1200 && arrivedAtPost<0)
            {
                sim.Tick();
                if (caster.GoalX==post.x && caster.GoalZ==post.z && resumedPost<0) resumedPost=sim.TickNumber;
                if (resumedPost>=0 && Math.Abs(caster.X-post.x)<=2 && Math.Abs(caster.Z-post.z)<=2) arrivedAtPost=sim.TickNumber;
            }
            if (resumedPost<=homeAgain || arrivedAtPost<=resumedPost)
                throw new InvalidOperationException("The border Shaman failed to resume her post after reaching the tower.");
            Console.WriteLine($"Matak resumed post {post} at {resumedPost}, arrived {arrivedAtPost}.");
            Console.WriteLine($"Matak tower muster {gathered}, border spell {firstShot}, home order {homeOrder}, returned {homeAgain}.");
        }
        Console.WriteLine($"Matak first-stage decision {launched} (clear border until turn 3000), soldiers {sim.GreenRaidOrders}, Erosion {firstShot} at {landslide?.X},{landslide?.Z}, leader {caster.X:F1},{caster.Z:F1}; authored waypoints {green.Marker(24)} then {green.Marker(42)}.");
        if (launched!=3453 || sim.GreenRaidOrders!=11 || landslide==null || sim.SpellShots(10)!=charges ||
            landslide.X!=36 || landslide.Z!=79 || gathered<=launched || firstShot<=gathered ||
            homeOrder!=firstShot+1 || homeAgain<=homeOrder)
            throw new InvalidOperationException("Matak's tower order missed its phase, ten followers, attack position, or faction-owned Erosion.");
    }
}
