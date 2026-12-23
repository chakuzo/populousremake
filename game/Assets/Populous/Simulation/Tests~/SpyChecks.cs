using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class SpyChecks
{
    private static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException("Spy: "+message);
    }

    internal static void Run()
    {
        CheckChangingDisguise();
        CheckTimberArson();
        CheckConstructionArson();
        var land=new Program.Field(32);
        for(int z=0;z<32;z++) for(int x=0;x<32;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,12,14,new[]{(12f,15f)},new[]{
            (Tribe.Chumara,UnitRole.Spy,15,15),(Tribe.Dakini,UnitRole.Spy,17,15),
            (Tribe.Matak,UnitRole.Shaman,26,26)
        },4752);
        sim.StartBuildingAttacks(new[]{(1,18,15)},4752);
        var spy=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue); var red=sim.Enemies[1]; var hut=sim.DakiniBuildings[0];
        Check(sim.OrderDisguise(spy,Tribe.Dakini) && !sim.OrderDisguise(sim.Braves[0],Tribe.Matak) &&
            sim.OrderDisguise(red,Tribe.Blue),"role eligibility");
        for(int i=0;i<SimUnit.MaskDuration-1;i++) sim.Tick();
        Check(spy.DisplayTribe==Tribe.Blue && red.DisplayTribe==Tribe.Dakini,"disguise changed too early");
        sim.Tick();
        Check(spy.DisplayTribe==Tribe.Dakini && spy.DisplayRole(Tribe.Blue)==UnitRole.Brave &&
            red.DisplayTribe==Tribe.Blue && red.DisplayRole(Tribe.Blue)==UnitRole.Brave,"wearing a rival disguise");
        for(int i=0;i<12;i++) sim.Tick();
        red.X=spy.X+.75f;
        Check(red.DisplayTribe==Tribe.Blue && sim.Orders.OrderInterrogate(spy,red),"passive reveal or failed interrogation order");
        sim.Tick(); sim.Tick();
        Check(red.DisplayTribe==Tribe.Dakini && red.IsAlive && red.MaxLife==red.Life && !spy.HasAttackOrder,"exposure without damaging target");
        // This hut has no Spy watching its door.
        red.X=26; red.Z=24;
        Check(sim.OrderBuildingAttack(spy,hut) && !sim.OrderSabotage(red,hut),"order failed or allowed friendly fire");
        int torch=-1, flame=-1, lost=-1, lit=0;
        sim.SpyLitFire+=(p)=>{lit++; flame=sim.TickNumber;};
        while(sim.TickNumber<650 && lost<0)
        {
            sim.Tick();
            if(torch<0 && spy.SpyDraw(sim.TickNumber)==136) torch=sim.TickNumber;
            if(hut.Wood<hut.MaxWood) lost=sim.TickNumber;
        }
        Check(torch>=0 && lit==1 && flame-torch==23 && hut.BurnStartTurn==flame+8 &&
            lost-hut.BurnStartTurn==48 && hut.MaxWood-hut.Wood==100 && spy.DisplayTribe==Tribe.Dakini,"torch windup, burn, wood loss or disguise");
        Check(sim.UnmaskSpy(spy) && spy.DisplayTribe==Tribe.Blue && !sim.UnmaskSpy(spy),"explicit unmask");
        CheckSpyWatch();
        CheckSabotageWitnesses();
        Console.WriteLine("Spy passed disguise, interrogation, sabotage, player exposure and ground and tower concealment.");
    }

    private static void CheckChangingDisguise()
    {
        var field=new Program.Field(32);
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) field.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(4f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Spy,5,4),(Tribe.Dakini,UnitRole.Brave,24,24)},4752);
        var spy=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
        spy.DisguiseTribe=spy.IntendedDisguise=Tribe.Dakini;
        Check(sim.Orders.OrderDisguise(spy,Tribe.Chumara),"second outfit command");
        for (int n=0;n<SimUnit.MaskDuration/2;n++)
        {
            sim.Tick();
            Check(spy.DisplayTribe==Tribe.Dakini,"the old mask should stay intact while changing");
        }
        Check(sim.Orders.OrderDisguise(spy,Tribe.Matak),"change of orders during preparation");
        for (int n=1;n<SimUnit.MaskDuration;n++)
        {
            sim.Tick();
            Check(spy.DisplayTribe==Tribe.Dakini,"replacement outfit appeared early");
        }
        sim.Tick();
        Check(spy.DisplayTribe==Tribe.Matak && spy.MaskTurn==sim.TickNumber,"interruption did not restart preparation");
        Check(sim.Orders.OrderDisguise(spy,Tribe.Matak),"already-worn outfit command");
        sim.Tick();
        Check(spy.DisplayTribe==Tribe.Matak && spy.DisguiseReady==sim.TickNumber+SimUnit.MaskDuration-1,"mask timer");
        while (spy.DisguiseReady>=0) sim.Tick();
        Check(sim.Orders.OrderDisguise(spy,Tribe.Blue) && spy.DisplayTribe==Tribe.Matak,"premature removal");
        for(int n=0;n<SimUnit.MaskDuration;n++)sim.Tick();
        Check(spy.DisplayTribe==Tribe.Blue && spy.DisplayRole(Tribe.Blue)==UnitRole.Spy,"return to the original costume");
    }

    private static void CheckTownInspections(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var plan=plans.Single(p=>p.Owner==Tribe.Matak);
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var house=InfernoChecks.PlantTarget(sim,Tribe.Matak,1,70,92);
        house.Construction.Wood=house.Construction.RequiredWood;house.Construction.Stage=4;
        while(sim.TickNumber<210)sim.Tick();
        Check(sim.IsSpellTerritory(Tribe.Matak,64,86) && !sim.IsSpellTerritory(Tribe.Matak,60,86),"inspection boundary setup");
        var add=typeof(IslandSimulation).GetMethod("AddSettlementPerson",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        SimUnit Infiltrator(int x,Tribe coat,Tribe owner=Tribe.Blue)
        {
            var person=new SimUnit(UnitRole.Spy,x,86,128,owner);
            person.SetLife(590);
            person.DisguiseTribe=person.IntendedDisguise=coat;
            add.Invoke(sim,new object[]{person});
            return person;
        }
        var waiting=Infiltrator(64,Tribe.Matak);
        var beside=Infiltrator(65,Tribe.Matak);
        var traveller=Infiltrator(66,Tribe.Dakini);
        var hidden=Infiltrator(64,Tribe.Matak);
        hidden.IsInvisible=true;hidden.InvisibilityEnds=sim.TickNumber+1000;
        Check(sim.Orders.OrderMove(traveller,69,86),"walking Spy");
        for(int n=0;n<288;n++)
        {
            if((n&63)==0)plan.NextProjectTurn=sim.TickNumber+1;
            sim.Tick();
            Check(waiting.IsDisguised && beside.IsDisguised && traveller.IsDisguised && hidden.IsDisguised &&
                  !waiting.HasAttackOrder,"territory or waiting exposed an infiltrator");
        }
        Check(sim.UnmaskSpy(waiting) && beside.IsDisguised && traveller.IsDisguised,
            "exposing one Spy affected other people");
    }

    private static void CheckConstructionArson()
    {
        foreach (int wood in new[]{100,200})
        {
            (IslandSimulation sim,SimUnit spy,DwellingSite site) Setup()
            {
                var field=new Program.Field(48);
                for (int z=0;z<48;z++) for (int x=0;x<48;x++) field.SetHeight(x,z,128);
                var sim=IslandSimulation.CreateFourTribeMatch(field,6,6,new[]{(7f,7f)},new[]{
                    (Tribe.Dakini,UnitRole.Shaman,40,40),(Tribe.Matak,UnitRole.Spy,23,24)},4752);
                var spy=sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue);
                var site=sim.PlaceSettlementPlan(Tribe.Dakini,1,22,22);
                var hut=site.Construction;
                hut.Wood=wood;
                sim.Orders.Journal=new InfernoJournal(4752,false,new string('A',64));
                Check(!sim.Orders.OrderBuildingAttack(spy,site.AssaultTarget) && sim.Orders.Journal.CommandCount==0,
                    "Spy set fire to funded stakes");
                hut.Stage=wood*4/hut.RequiredWood;
                field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,1,0);
                sim.Tick();
                return (sim,spy,site);
            }
            var (live,spy,site)=Setup();
            var (restored,replaySpy,replaySite)=Setup();
            Check(live.Orders.OrderSabotage(spy,site.AssaultTarget),"Spy declined the exposed timber frame");
            restored.Orders.Replay(live.Orders.Journal.Entries.Single());
            Check(replaySpy.SabotageTarget==replaySite.AssaultTarget,"saved Spy order lost its frame");
            int ignition=-1,loss=-1;
            for (int turn=0;turn<200;turn++)
            {
                live.Tick();
                restored.Tick();
                var wall=site.AssaultTarget;
                if (wall.BurnStartTurn>=0) ignition=wall.BurnStartTurn;
                if (loss<0 && wall.Wood<wood) loss=live.TickNumber;
            }
            Check(ignition>=0 && loss==ignition+48 && site.AssaultTarget.LastDirectStrikeTurn<0 &&
                site.AssaultTarget.Wood==wood-100 && live.Dwellings.Contains(site)==(wood>100) &&
                restored.Dwellings.Contains(replaySite)==(wood>100) && replaySite.AssaultTarget.Wood==wood-100,
                "unfinished building fire, one-load loss, or restored order");
        }
    }

    private static void CheckTimberArson()
    {
        var land=new Program.Field(32);
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,4,4,new[]{(4f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Spy,14,14),(Tribe.Matak,UnitRole.Shaman,26,26)},4752);
        sim.StartDwellings(new[]{(15,14,310),(16,14,300)});
        var spy=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
        var source=sim.WoodSources[0]; var neighbour=sim.WoodSources[1];
        sim.AddLooseTimber(14,15,900);var pile=sim.WoodSources[2];
        Check(sim.Orders.OrderBurnTimber(spy,source),"tree arson order");
        for (int t=0;t<40 && spy.ArsonStart<0;t++)sim.Tick();
        Check(spy.SpyDraw(sim.TickNumber)==136 && sim.OrderStop(spy),"uninterruptible fire setting");
        Check(spy.ArsonWood==null && !source.Burning,"interrupted arson ignited tree");
        Check(sim.Orders.OrderBurnTimber(spy,source),"could not reorder timber arson");
        Check(sim.Orders.OrderGatherWood(sim.Braves[0],source) && source.Reserved==100,"collector failed to reserve timber");
        for (int t=0;t<50 && !source.Burning;t++)sim.Tick();
        Check(source.BurnTurn==spy.ArsonStart+23 && source.Wood==310,"incorrect tree ignition");
        Check(source.Reserved==0 && sim.Braves[0].Source==null && sim.Braves[0].WoodCarrying==0,"fire left a reservation on destroyed timber");
        sim.Tick();Check(source.Wood==310 && spy.ArsonWood==null,"fire or Spy advanced too early");
        sim.Tick();Check(source.Wood==306 && !neighbour.Burning,"incorrect burn rate or fire spread");
        for (int t=0;t<60 && source.Wood>0;t++)sim.Tick();
        Check(source.Wood==0 && source.SaplingTurn==sim.TickNumber+4000,"burnt tree dormancy");
        Check(sim.Orders.OrderBurnTimber(spy,pile),"pile arson order");
        for (int t=0;t<50 && !pile.Burning;t++)sim.Tick();
        Check(pile.Burning && pile.Wood==900,"pile failed to catch fire");
        sim.Tick(); Check(pile.Wood==900,"burning pile immediately removed");
        sim.Tick(); Check(pile.Wood==100,"pile did not leave its last log");
        sim.Tick(); Check(pile.Wood==0 && pile.SaplingTurn<0 && neighbour.Wood==300,"pile left a phantom load or sapling");
        int sprout=source.SaplingTurn;
        while (sim.TickNumber<sprout-1) sim.Tick();
        Check(source.Wood==0 && source.SaplingTurn==sprout,"burnt tree respawned as a chopped tree");
        sim.Tick(); Check(source.Wood==100 && source.BurnTurn<0,"burnt tree failed to return after 4000 turns");
    }

    private static void CheckSabotageWitnesses()
    {
        var trials = new[]{(UnitRole.Brave,0,true), (UnitRole.Preacher,0,true), (UnitRole.Firewarrior,0,true),
            (UnitRole.Brave,33,true), (UnitRole.Brave,34,false)};
        foreach (var (role,delay,exposed) in trials)
        {
            var land = new Program.Field(32);
            for (int z=0; z<32; z++) for (int x=0; x<32; x++) land.SetHeight(x,z,256);
            var sim = IslandSimulation.CreateFourTribeMatch(land,4,4,new[]{(4f,5f)},new[]{
                (Tribe.Chumara,UnitRole.Spy,10,10),(Tribe.Dakini,role,26,26),
                (Tribe.Matak,UnitRole.Shaman,26,5)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            sim.StartBuildingAttacks(new[]{(1,16,16)},4752);
            var spy = sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var defender = sim.Enemies[1];
            var hut = sim.DakiniBuildings[0];
            spy.X=hut.EntranceX; spy.Z=hut.EntranceZ;
            spy.DisguiseTribe=spy.IntendedDisguise=Tribe.Dakini;
            Check(sim.Orders.OrderSabotage(spy,hut),"sabotage witness setup");
            for (int i=0; i<100 && spy.SabotageArrival<0; i++) sim.Tick();
            Check(spy.SabotageArrival>=0,"Spy never reached test door");
            for (int i=0; i<delay; i++) sim.Tick();
            Check(spy.DisplayTribe==Tribe.Dakini,"with no witness the Spy lost his colours");
            defender.X=spy.X+.125f; defender.Z=spy.Z;
            sim.Tick();
            Check((spy.DisplayTribe==spy.Tribe)==exposed,"unexpected exposure at sabotage age "+(delay+1));
            if (delay!=0) continue;
            bool responded=false;
            for (int i=0; i<60 && !responded; i++)
            {
                sim.Tick();
                responded=role==UnitRole.Preacher ? spy.ListeningTo==defender :
                    defender.AttackTarget==spy || spy.Life<spy.MaxLife;
            }
            Check(responded,role+" failed to respond to an exposed saboteur");
        }
    }

    internal static void Fleet(string level,bool withSchool)
    {
        if (withSchool) CheckTownInspections(level);
        var land=new Program.Field(128){CellNavigation=true};
        using(var input=new BinaryReader(File.OpenRead(level)))
            for(int z=0;z<128;z++) for(int x=0;x<128;x++) land.SetHeight(x,z,input.ReadUInt16());
        TerrainSurface.PrepareCoast(land);
        var rivals=Enumerable.Range(0,6).Select(i=>(Tribe.Chumara,UnitRole.Brave,84+i%2,29+i/2)).ToList();
        rivals.Add((Tribe.Chumara,UnitRole.Spy,84,31));
        rivals.Add((Tribe.Chumara,UnitRole.Spy,85,31));
        rivals.Add((Tribe.Matak,UnitRole.Shaman,46,44));
        var sim=IslandSimulation.CreateFourTribeMatch(land,31,30,new[]{(30f,37f),(31f,37f),(32f,37f),(33f,37f)},rivals,4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        sim.AddLooseTimber(85,30,2400);
        var yard=sim.PlaceSettlementPlan(Tribe.Chumara,13,82,29,3);
        Check(yard!=null,"Chumara pier placement");
        var workers=sim.Enemies.Where(p=>p.Role==UnitRole.Brave).ToArray();
        foreach(var worker in workers) Check(sim.OrderBuild(worker,yard),"boat hut builder");
        DwellingSite school=null;
        if(withSchool)
        {
            school=sim.PlaceSettlementPlan(Tribe.Blue,8,31,35);
            Check(school!=null,"Blue school placement");
            sim.AddLooseTimber(school.Construction.ApproachX,school.Construction.ApproachZ,1000);
            foreach(var worker in sim.Braves) Check(sim.OrderBuild(worker,school),"school builder");
        }
        while(!yard.Complete && sim.TickNumber<3000) sim.Tick();
        Check(yard.Complete,"Chumara pier construction");
        foreach(var worker in workers.Take(3)) sim.OrderEnterDwelling(worker,yard);
        while((sim.Boats.Count<2 || withSchool && !school.Complete) && sim.TickNumber<5000) sim.Tick();
        Check(sim.Boats.Count>=2 && (!withSchool || school.Complete),
            $"fleet setup at {sim.TickNumber}, hulls {sim.Boats.Count}, Blue school {school?.Complete}, wood {school?.Construction.Wood}");
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        sim.StartInfernoOpponents(plans);
        var yellow=plans.Single(p=>p.Owner==Tribe.Chumara);
        var marker=yellow.Marker(41);
        var home=yellow.Marker(40);
        var spies=sim.Enemies.Where(p=>p.Role==UnitRole.Spy).ToArray();
        SimUnit raider=null;
        int markerTurn=-1,disguised=-1,landed=-1;
        int end=sim.TickNumber+4000;
        while(sim.TickNumber<end)
        {
            sim.Tick();
            if(raider==null)
            {
                raider=spies.FirstOrDefault(p=>p.IntendedDisguise==Tribe.Blue);
                if(raider==null) continue;
                Check(raider.Boat!=null && raider.Boat.X==marker.x && raider.Boat.Z==marker.z &&
                    raider.SabotageTarget==null,"Spy must change at the offshore marker");
                markerTurn=sim.TickNumber;
            }
            if(disguised<0 && raider.DisplayTribe==Tribe.Blue) disguised=sim.TickNumber;
            if(raider.Boat!=null) continue;
            if(landed<0) landed=sim.TickNumber;
            if(withSchool ? raider.SabotageTarget?.Model==8 : raider.GoalX==home.x && raider.GoalZ==home.z) break;
        }
        Check(sim.TickNumber<end && disguised==markerTurn+SimUnit.MaskDuration && landed>disguised &&
            sim.YellowRaidLandings==(withSchool ? 1 : 0),"coast landing, Blue disguise or final order");
        Console.WriteLine($"Chumara Spy sailed via ({marker.x},{marker.z}) on {markerTurn}, wore Blue on {disguised}, " +
            $"landed on {landed} and received {(withSchool ? "sabotage" : "return home")} on {sim.TickNumber}.");
    }

    private static void CheckSpyWatch()
    {
        var land = new Program.Field(64);
        for (int z=0; z<64; z++) for (int x=0; x<64; x++) land.SetHeight(x,z,384);
        var sim = IslandSimulation.CreateFourTribeMatch(land,4,5,new[]{(5f,5f),(6f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Spy,40,40),(Tribe.Chumara,UnitRole.Spy,3,4),
            (Tribe.Matak,UnitRole.Shaman,45,46)},4752);
        var observer = sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue);
        var rival = sim.Enemies[0];
        void Advance(int turns) { for (int i=0; i<turns; i++) sim.Tick(); }
        observer.X=63.7f; observer.Z=4;
        rival.X=.3f; rival.Z=4; rival.DisguiseTribe=Tribe.Matak;
        Advance(1);
        Check(rival.DisplayTribe==Tribe.Matak,"mask lost on entering the cell");
        Advance(1);
        Check(rival.DisplayTribe==Tribe.Matak,"passing a Spy in the same wrapped cell broke concealment");
        rival.X=.501f; rival.DisguiseTribe=Tribe.Blue;
        Advance(8);
        Check(rival.DisplayTribe==Tribe.Blue,"ground Spy saw into a neighbouring cell");

        var journal = new InfernoJournal(4752,false,"spy-watch");
        sim.Orders.Journal=journal;
        Check(!sim.Orders.ExposeEnemySpy(observer) && sim.Orders.ExposeEnemySpy(rival) && !sim.Orders.ExposeEnemySpy(rival),
            "player exposure affected the player's own Spy or an undisguised rival");
        var command=journal.Entries.Single();
        Check(command.Kind==InfernoOrder.ExposeSpy && command.Turn==sim.TickNumber,"exposure was not journaled once");
        rival.DisguiseTribe=Tribe.Blue;
        sim.Orders.Replay(command);
        Check(rival.DisplayTribe==rival.Tribe,"saved exposure did not replay");

        rival.X=40; rival.Z=40;
        sim.StartDwellings(new[]{(5,7,500)});
        var tower=sim.PlaceSettlementPlan(Tribe.Blue,4,4,3);
        foreach (var brave in sim.Braves.Where(b=>b.Role==UnitRole.Brave))
            Check(sim.OrderBuild(brave,tower),"test tower builder");
        for (int i=0; !tower.Complete && i<3000; i++) sim.Tick();
        Check(tower.Complete && sim.OrderEnterDwelling(observer,tower),"Spy could not enter the completed tower");
        for (int i=0; tower.Garrison!=observer && i<600; i++) sim.Tick();
        Check(tower.Garrison==observer,"no Spy on watch");

        void At(int dx,int dz,Tribe coat)
        {
            rival.X=GridRoutes.Wrap(tower.X+dx,64); rival.Z=GridRoutes.Wrap(tower.Z+dz,64); rival.DisguiseTribe=coat;
        }
        At(-8,8,Tribe.Blue);
        while ((sim.TickNumber & 15)!=4) sim.Tick();
        rival.DisguiseTribe=Tribe.Blue;
        sim.Tick();
        Check(rival.DisplayTribe==Tribe.Blue,"a distant sentry broke cover");
        At(-9,9,Tribe.Blue); Advance(16);
        Check(rival.DisplayTribe==Tribe.Blue,"tower searched beyond its circular footprint");
        At(-6,0,Tribe.Matak); Advance(16);
        Check(rival.DisplayTribe==Tribe.Matak,"tower revealed a rival wearing another rival's colours");
        for (int z=tower.Z-2; z<=tower.Z+2; z++)
        for (int x=tower.X-2; x<=tower.X+2; x++) land.SetHeight(x,z,615);
        At(13,0,Tribe.Blue); Advance(16);
        Check(rival.DisplayTribe==Tribe.Blue,"raising the tower broke cover");
        Check(sim.OrderExitTower(observer),"Spy could not leave the tower");
        At(8,0,Tribe.Blue); Advance(32);
        Check(rival.DisplayTribe==Tribe.Blue,"empty tower kept detecting");
    }
}
