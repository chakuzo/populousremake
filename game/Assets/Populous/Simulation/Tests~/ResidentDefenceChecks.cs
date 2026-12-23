using System;
using System.Linq;
using PopulousRemake;

internal static class ResidentDefenceChecks
{
    private enum Followup { Continue, Move, AttackResident }

    private static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException("Occupied building defence: "+message);
    }

    private static void Until(IslandSimulation sim,Func<bool> ready,int turns,string message)
    {
        for (int i=0;i<turns && !ready();i++) sim.Tick();
        Check(ready(),message);
    }

    internal static void Run()
    {
        BuildingReliefChecks.Run();
        Encounter(5);
        Encounter(1);
        Encounter(1,Followup.Move);
        Encounter(5,playerShaman:true);
        Encounter(5,Followup.Move,playerShaman:true);
        Encounter(5,Followup.AttackResident,playerShaman:true);
        Encounter(1,playerShaman:true);
        HouseApproach(UnitRole.Brave,2,2,true);
        HouseApproach(UnitRole.Warrior,2,-2,true);
        HouseApproach(UnitRole.Brave,3,0,false);
        HouseApproach(UnitRole.Brave,2,3,false);
        HouseApproach(UnitRole.Preacher,1,1,true);
        HouseApproach(UnitRole.Preacher,2,0,false);
        HouseApproach(UnitRole.Spy,0,0,false);
        foreach (var (height,range) in new[]{(128,4),(320,5),(640,7)})
        {
            HouseVolley(height,range,true,false);
            HouseVolley(height,range+1,false,false);
        }
        HouseVolley(320,5,true,true);
        HouseVolley(320,6,false,true);
        for (int facing=0;facing<4;facing++) DefendBehindHouse(facing);
        IdleBuildingOrders();
        FoundationAssaults();
        FoundationSpells();
        FoundationRepair(10);
        FoundationRepair(1390);
        foreach (var entry in new[]{
            (Tribe.Dakini,4,0,0,0,120,80), (Tribe.Blue,4,0,0,0,80,40),
            (Tribe.Dakini,1,0,0,0,440,400), (Tribe.Dakini,5,0,0,0,560,520),
            (Tribe.Dakini,6,0,1,0,240,200), (Tribe.Dakini,6,1,1,0,200,160),
            (Tribe.Chumara,8,0,0,-1,680,640), (Tribe.Matak,8,0,0,-1,640,600),
            (Tribe.Chumara,8,1,-1,0,720,680), (Tribe.Matak,8,1,-1,0,680,640),
            (Tribe.Dakini,15,0,-1,-5,40,40), (Tribe.Dakini,15,0,2,-5,0,0)})
        {
            var (tribe,model,orientation,dx,dz,bolt,blast)=entry;
            RoofSplash(tribe,model,orientation,dx,dz,3,bolt);
            RoofSplash(tribe,model,orientation,dx,dz,2,blast);
        }
        foreach (int spell in new[]{2,3})
        foreach (var owner in new[]{Tribe.Blue,Tribe.Dakini})
        {
            CrowdedRoofShock(spell,owner,Array.Empty<(int,int,Tribe)>(),spell==3);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Blue)},false);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Dakini)},true);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Dakini),(1,0,Tribe.Blue)},false);
            CrowdedRoofShock(spell,owner,new[]{(1,0,Tribe.Dakini),(0,1,Tribe.Blue)},true);
            CrowdedRoofShock(spell,owner,new[]{(-2,-1,Tribe.Blue),(0,1,Tribe.Dakini)},true);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Blue),(0,1,Tribe.Dakini)},true);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Dakini),(0,1,Tribe.Blue)},false);
            CrowdedRoofShock(spell,owner,new[]{(0,1,Tribe.Blue),(0,1,Tribe.Dakini)},false,returnFirst:true);
        }
        // Enemy and visiting witnesses on an ignited school and on its bare centre.
        RoofSplash(Tribe.Dakini,5,0,0,0,3,560,Tribe.Dakini);
        RoofSplash(Tribe.Dakini,5,0,0,0,3,520,Tribe.Blue);
        RoofSplash(Tribe.Dakini,6,0,0,0,3,160,Tribe.Dakini);
        RoofSplash(Tribe.Dakini,6,0,0,0,3,200,Tribe.Matak);
        // Both witnesses now fall in the same direct circle.
        RoofSplash(Tribe.Dakini,6,0,0,0,3,160,Tribe.Dakini,Tribe.Matak);
        RoofFireBystanders();
        foreach (var (model,dx,dz,falls) in new[]{
            (4,-2,-2,true),(4,3,3,true),(4,-3,0,false),(4,0,4,false),
            (6,4,0,true),(6,-2,0,false),(8,0,-3,true),(8,0,3,false)})
            CraterOpening(model,dx,dz,falls);
        BurningShelter(1,0,0,true);
        BurningShelter(7,0,0,true);
        BurningShelter(4,0,0,true);
        BurningShelter(4,1,0,true);
        BurningShelter(4,1,1,false);
        BurningShelter(4,0,0,true,shaman:true);
        BurningShelter(6,-1,0,false);
        BurningShelter(5,0,-2,true);
        OccupiedGroundCollapse(Tribe.Dakini,1,14);
        OccupiedGroundCollapse(Tribe.Matak,5,14);
        OccupiedGroundCollapse(Tribe.Chumara,4,14);
        OccupiedGroundCollapse(Tribe.Chumara,4,16);
        OccupiedGroundCollapse(Tribe.Blue,1,14,true);
        Console.WriteLine("A Temple pupil defended and returned. House encounters preserved the surviving raider's order and respected a replacement move.");
    }

    private static void RoofSplash(Tribe owner,int model,int angle,int dx,int dz,int spell,int expected,Tribe? centre=null,Tribe? firstRing=null)
    {
        // A mark close to the seam exercises both the plot and the model's physical cell.
        const int x=2,z=3;
        var world=new Program.Field(64);
        for (int j=0;j<64;j++) for (int i=0;i<64;i++) world.SetHeight(i,j,320);
        var sim=IslandSimulation.CreateFourTribeMatch(world,GridRoutes.Wrap(x+dx-5,64),GridRoutes.Wrap(z+dz-1,64),new[]{(18f,17f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,38,38)},4752);
        var site=sim.PlaceSettlementPlan(owner,model,x,z,angle);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,model,angle);
        sim.Tick();
        int impact=-1;
        sim.GrantHeadShot(spell);
        sim.LightningStarted+=s=>impact=s.ImpactTurn+1;
        sim.BlastStarted+=s=>impact=s.ImpactTurn;
        bool fired=spell==3 ? sim.CastLightning(x+dx,z+dz) : sim.CastBlast(x+dx,z+dz);
        Check(fired && impact>sim.TickNumber,"failed to cast on "+site.Name);
        Until(sim,()=>sim.TickNumber==impact-3,40,"splash approach");
        // The isolated original control clears the house's first child alongside its builders.
        foreach (var child in site.Emerging.ToArray())
        {
            child.BirthHouse=null;
            child.Stop();
            child.X=18; child.Z=17;
        }
        site.Emerging.Clear();
        if (centre.HasValue) sim.AddSettlementBrave(centre.Value,x+dx,z+dz);
        if (firstRing.HasValue) sim.AddSettlementBrave(firstRing.Value,x+dx,z+dz+1);
        Until(sim,()=>sim.TickNumber==impact,40,"splash did not reach "+site.Name);
        Check(site.Walls.Damage==expected || expected>0 && site.Walls.Damage==expected-1,
            $"{owner} {model}/{angle} spell {spell} at ({dx},{dz}) gave {site.Walls.Damage}, expected {expected}");
    }

    private static void CrowdedRoofShock(int spell,Tribe owner,(int dx,int dz,Tribe tribe)[] witnesses,bool objectHit,bool returnFirst=false)
    {
        const int x=28,z=24;
        var world=new Program.Field(64);
        for (int j=0;j<64;j++) for (int i=0;i<64;i++) world.SetHeight(i,j,320);
        var sim=IslandSimulation.CreateFourTribeMatch(world,x-4,z-2,new[]{(16f,16f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,52,50)},4752);
        var site=sim.PlaceSettlementPlan(owner,4,x,z+2);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z+2,hut.ApproachX,hut.ApproachZ,true,4);
        sim.Tick();
        int impact=-1;
        sim.LightningStarted+=bolt=>impact=bolt.ImpactTurn+1;
        sim.BlastStarted+=shot=>impact=shot.ImpactTurn;
        sim.GrantHeadShot(spell);
        Check(spell==3 ? sim.CastLightning(x,z) : sim.CastBlast(x,z),"crowded roof cast");
        Until(sim,()=>sim.TickNumber==impact-1,32,"crowded roof approach");
        SimUnit first=null;
        foreach (var witness in witnesses)
        {
            var p=sim.AddSettlementBrave(witness.tribe,x+witness.dx,z+witness.dz);
            first??=p;
        }
        if (first!=null) first.Z+=.125f; // Moving within the same square preserves its arrival order.
        if (returnFirst)
        {
            first.Z=z+4;
            first.Z=z+witnesses[0].dz;
        }
        sim.Tick();
        int expected=(owner==Tribe.Blue ? 0 : 40)+(objectHit ? 40 : 0);
        Check(site.Walls.Damage==expected || expected>0 && site.Walls.Damage==expected-1,
            $"spell {spell} on {owner} roof with {witnesses.Length} bystanders: {site.Walls.Damage}, expected {expected}");
    }

    private static void CraterOpening(int model,int dx,int dz,bool falls)
    {
        const int x=2,z=3;
        var world=new Program.Field(64);
        void Level()
        {
            for (int j=0;j<64;j++) for (int i=0;i<64;i++) world.SetHeight(i,j,320);
        }
        Level();
        int cx=GridRoutes.Wrap(x+dx,64),cz=GridRoutes.Wrap(z+dz,64);
        var sim=IslandSimulation.CreateFourTribeMatch(world,GridRoutes.Wrap(cx-5,64),GridRoutes.Wrap(cz-1,64),
            new[]{(15f,18f)},new[]{(Tribe.Chumara,UnitRole.Shaman,38,38)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Chumara,model,x,z);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,model);
        sim.Tick();
        var wall=site.Walls;
        int opening=-1;
        sim.FireDisasterStarted+=cast=>opening=cast.ImpactTurn+110;
        sim.GrantHeadShot(16);
        Check(sim.CastFireDisaster(16,cx,cz),"Volcano on flat plot");
        while (sim.TickNumber<opening-1)
        {
            sim.Tick();
            Level();
        }
        Check(!wall.Destroyed && wall.CollapseTurn<0 && wall.Damage==0,"roof lost before eruption");
        sim.Tick();
        Check((wall.CollapseTurn==opening+1)==falls && !wall.Destroyed && wall.Damage==0,
            $"initial crater footprint for {model}, offset {dx},{dz}");
        sim.Tick();
        Check(wall.Destroyed==falls,"roof did not follow the crater's terminal turn");
    }

    private static void RoofFireBystanders()
    {
        const int x=26,z=20;
        var world=new Program.Field(64);
        for (int j=0;j<64;j++) for (int i=0;i<64;i++) world.SetHeight(i,j,320);
        var sim=IslandSimulation.CreateFourTribeMatch(world,x-5,z-3,
            Enumerable.Repeat((14f,14f),5).ToArray(),new[]{
                (Tribe.Matak,UnitRole.Brave,40,40),(Tribe.Matak,UnitRole.Shaman,41,40)},4752);
        var school=sim.PlaceSettlementPlan(Tribe.Blue,7,x,z);
        var hut=school.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,7);
        sim.Tick();
        int impact=-1;
        sim.LightningStarted+=bolt=>impact=bolt.ImpactTurn;
        sim.GrantHeadShot(3);
        Check(sim.CastLightning(x-1,z-1),"paid spell against own school");
        Until(sim,()=>sim.TickNumber==impact-1,40,"fire proximity setup");
        var offsets=new[]{255,256,767,768,256};
        for (int i=0;i<offsets.Length;i++)
        {
            sim.Braves[i].X=x+offsets[i]/512f;
            sim.Braves[i].Z=z;
        }
        var guest=sim.Enemies[0];
        guest.X=x+1;
        guest.Z=z;
        int[] life=sim.Braves.Select(p=>p.Life).ToArray();
        sim.Tick();
        Check(school.Walls.BurnStartTurn==impact,"school did not catch fire");
        for (int i=0;i<offsets.Length;i++)
        {
            var p=sim.Braves[i];
            bool flees=offsets[i]>=256 && offsets[i]<768;
            Check(p.IsPanicking==flees && p.Life==life[i] && (!flees || p.PanicDraw==416 && p.PanicUntil==impact+64),
                "side flame at raw offset "+offsets[i]);
        }
        Check(!guest.IsPanicking,"visiting tribe fled a roof flame");
    }

    private static void BurningShelter(int model,int dx,int dz,bool burns,bool shaman=false)
    {
        const int x=36,z=30;
        var world=new Program.Field(64);
        for (int j=0;j<64;j++) for (int i=0;i<64;i++) world.SetHeight(i,j,320);
        var sim=IslandSimulation.CreateFourTribeMatch(world,x-4,z-3,new[]{(7f,8f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,55,55),(Tribe.Dakini,UnitRole.Brave,50,50)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Dakini,model,x,z,0);
        var hut=site.Construction;
        hut.Stage=4; hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,model,0);
        sim.Tick();
        var person=sim.Enemies[shaman ? 0 : 1];
        person.X=hut.ApproachX; person.Z=hut.ApproachZ;
        Check(sim.Orders.OrderEnterDwelling(person,site),"entry before Lightning");
        Until(sim,()=>person.IsInsideHut,100,"shelter before Lightning");
        int life=person.Life;
        sim.GrantHeadShot(3);
        int impact=-1;
        sim.LightningStarted+=strike=>impact=strike.ImpactTurn;
        Check(sim.CastLightning(x+dx,z+dz),"cast against occupied site");
        Until(sim,()=>sim.TickNumber==impact+1,40,"Lightning hit");
        if (model==4 && burns)
        {
            int roofDamage=shaman ? 120 : 80;
            Check(site.Walls.Damage>=roofDamage-1 && site.Walls.Damage<=roofDamage,
                $"occupied guard tower with {person.Role}: {site.Walls.Damage}, expected {roofDamage}");
        }
        Until(sim,()=>sim.TickNumber==impact+6,40,"Lightning on its square");
        Check((site.Walls.BurnStartTurn==impact)==burns,"Lightning ignition footprint, model "+model);
        if (model==4 && burns)
        {
            Check(!person.IsAlive && !person.InGuardTower && person.LightningDraw==(shaman ? 584 : 776) &&
                !person.IsAirborne && person.LightningBodyHeight==0,"tower sentry did not remain electrocuted");
            sim.Tick();
            Check(shaman ? person.LightningBodyHeight>400 : person.LightningBodyHeight==0,
                "stationary follower or delayed Shaman flight from the tower");
            return;
        }
        Check(person.IsInsideHut && person.Life==life,"Lightning hit somebody under a roof");
        if (burns && site.TrainingRole.HasValue)
            Check(hut.Trainee==null && person.Sheltered,"burning school continued to charge its pupil");
        sim.Tick();
        if (!burns)
        {
            Check(person.IsInsideHut && site.Walls.Wood==hut.RequiredWood,"neighbouring bolt emptied a safe site");
            return;
        }
        Check(!person.IsInsideHut && person.PanicDraw==416 && person.PanicUntil==impact+71 &&
            person.Life==life && hut.Trainee==null && site.Walls.Wood==hut.RequiredWood,"premature or absent evacuation");
        int escape=sim.TickNumber;
        float startX=person.X,startZ=person.Z;
        Until(sim,()=>sim.TickNumber==impact+47,50,"first fire loss");
        Check(site.Walls.Wood==hut.RequiredWood-100 && person.IsPanicking &&
            (Math.Abs(startX-person.X)>1 || Math.Abs(startZ-person.Z)>1),"refugee stopped before the wood broke");
        Until(sim,()=>sim.TickNumber==escape+64,32,"fire panic expiry");
        Check(!person.IsPanicking,"fire flight exceeded 64 turns");
    }

    private static void OccupiedGroundCollapse(Tribe owner,int model,int spell,bool rescue=false)
    {
        const int x=36,z=30;
        var world=new Program.Field(64);
        for (int iz=0;iz<64;iz++)
        for (int ix=0;ix<64;ix++) world.SetHeight(ix,iz,320);
        var role=model==4 ? UnitRole.Firewarrior : UnitRole.Brave;
        var rival=owner==Tribe.Blue ? Tribe.Dakini : owner;
        var sim=IslandSimulation.CreateFourTribeMatch(world,x-4,z-3,new[]{(10f,8f)},
            new[]{(rival,UnitRole.Shaman,54,54),(rival,role,52,54)},4755);
        var site=sim.PlaceSettlementPlan(owner,model,x,z,0);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,model,0);
        sim.Tick();
        var wall=site.Walls;
        var person=owner==Tribe.Blue ? sim.Brave : sim.Enemies.Single(p=>p.Role==role);
        person.X=hut.ApproachX;
        person.Z=hut.ApproachZ;
        Check(sim.OrderEnterDwelling(person,site),"admission before ground spell");
        Until(sim,()=>person.IsInsideHut,100,"never entered before ground spell");
        sim.GrantHeadShot(spell);
        Check(spell==14 ? sim.CastGroundSpell(spell,x,z) : sim.CastFireDisaster(spell,x,z),"cast on occupied roof");
        if (rescue)
        {
            for (int i=0;i<6;i++) sim.Tick();
            Check(sim.Orders.OrderMove(person,x-8,z-4) && !person.IsInsideHut,"withdraw resident before fault");
        }
        bool released=false, burned=false, thrown=false;
        for (int t=0;t<290;t++)
        {
            float px=person.X,pz=person.Z;
            int health=person.Life;
            bool inside=person.IsInsideHut;
            sim.Tick();
            if (inside && !person.IsInsideHut)
            {
                Console.WriteLine($"{owner} {model}/{spell} released at age {t+1}, collapse {wall.CollapseTurn}, life {health}->{person.Life}, shift {person.X-px},{person.Z-pz}, wood {wall.Wood}");
                if (wall.CollapseTurn==sim.TickNumber+1)
                {
                    Check(person.X==px && person.Z==pz && person.Life==health,"foundation loss moved or hurt a sheltered person");
                    Check(person.Residence==null && person.HutOrder==null && !wall.Destroyed,"stale indoor order on final roof turn");
                    released=true;
                }
            }
            if (wall.CollapseTurn==sim.TickNumber) Check(wall.Destroyed,"unstable roof persisted another turn");
            burned|=person.GroundFire!=null;
            thrown|=person.IsAirborne;
        }
        Check(wall.Destroyed,"damaged roof remained");
        if (rescue)
            Check(person.IsAlive && !burned && !thrown,"withdrawn resident caught in fault");
        else
        {
            Check(!person.IsAlive && burned,"follower escaped a direct hit on this occupied roof");
            Check(released,"resident left before the roof entered its terminal state");
            if (spell==16) Check(thrown,"exposed Firewarrior missed the volcanic blast");
        }
    }

    private static void FoundationAssaults()
    {
        foreach (int timber in new[]{0,100,200})
        foreach (var role in new[]{UnitRole.Warrior,UnitRole.Firewarrior})
        {
            IslandSimulation Setup(out SimUnit attacker,out DwellingSite site)
            {
                var world=new Program.Field(48);
                for (int z=0;z<48;z++)
                for (int x=0;x<48;x++) world.SetHeight(x,z,192);
                var sim=IslandSimulation.CreateFourTribeMatch(world,8,8,new[]{(8f,7f)},
                    new[]{(Tribe.Dakini,UnitRole.Shaman,36,36),(Tribe.Dakini,role,18,18)},4752);
                attacker=sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue);
                site=sim.PlaceSettlementPlan(Tribe.Dakini,1,20,20);
                if (timber>0)
                {
                    var hut=site.Construction;
                    hut.Stage=1; hut.Wood=timber;
                    world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,1,0);
                }
                return sim;
            }
            var sim=Setup(out var actor,out var site);
            var target=site.AssaultTarget;
            var journal=new InfernoJournal(4752,false,new string('A',64));
            sim.Orders.Journal=journal;
            bool queued=role==UnitRole.Firewarrior && timber==0;
            bool issued=queued ? sim.Orders.IssueCommandList(actor,new[]{new FollowerCommand(FollowerAction.Building,target:target),
                new FollowerCommand(FollowerAction.Walk,12,12)}) : sim.Orders.OrderBuildingAttack(actor,target);
            Check(issued,"rejected explicit foundation attack");
            int volleys=0;
            sim.FirewarriorFired+=p=>{if (p==actor) volleys++;};
            Until(sim,()=>actor.BuildingDraw==96 || target.Damage>0,130,"unworked foundation");
            int began=sim.TickNumber;
            if (timber==0) Check(actor.BuildingDraw==96 && volleys==0,"stakes were hit with a ranged or chopping action");
            else Check((role==UnitRole.Firewarrior)==(volleys>0),"shell took the wrong kind of hit");
            journal.SavedTurn=sim.TickNumber;
            journal.SavedState=sim.InfernoStateFingerprint();
            var replay=Setup(out var replayActor,out var replaySite);
            journal.Restore(replay,System.Threading.CancellationToken.None);
            Check(replayActor.BuildingTarget==replaySite.AssaultTarget && replayActor.BuildingDraw==actor.BuildingDraw &&
                replaySite.AssaultTarget.Damage==target.Damage,"saved order lost the exact unfinished building or work phase");
            if (timber>0)
            {
                replaySite.Construction.Wood=replaySite.Construction.RequiredWood;
                replay.Tick();
                Check(replaySite.Complete && replaySite.Walls==replaySite.AssaultTarget && replayActor.BuildingTarget==replaySite.Walls,
                    "completion lost the existing assault before any timber was destroyed");
            }
            Until(sim,()=>target.Destroyed || timber>0 && target.Wood<timber,1100,"no construction timber or stakes lost");
            if (timber==0) Check(sim.TickNumber-began==17,"stake pulling duration");
            if (timber<200)
            {
                sim.Tick();
                Check(!sim.Dwellings.Contains(site) && actor.BuildingTarget==null,"destroyed plan retained an order or its plot");
            }
            else
            {
                Check(site.Wood==100 && site.Walls==null,"half-built house did not lose one stack");
                Check(site.RepairDelay==1200,"unfinished timber loss did not start the native delay");
            }
        }
    }

    private static void FoundationSpells()
    {
        const int x=20,z=20;
        foreach (var (wood,raised) in new[]{(0,false),(100,false),(100,true),(200,true),(300,true)})
        foreach (var owner in new[]{Tribe.Blue,Tribe.Dakini})
        foreach (int model in new[]{2,3,4})
        {
            var world=new Program.Field(64);
            for (int iz=0;iz<64;iz++)
            for (int ix=0;ix<64;ix++) world.SetHeight(ix,iz,256);
            var sim=IslandSimulation.CreateFourTribeMatch(world,x,z-4,new[]{(5f,5f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,48,48)},4752);
            var site=sim.PlaceSettlementPlan(owner,1,x,z);
            var wall=site.AssaultTarget;
            site.Construction.Wood=wood;
            if (raised)
            {
                var hut=site.Construction;
                hut.Stage=wood*4/hut.RequiredWood;
                world.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,1,0);
            }
            sim.Tick();
            Check(sim.RaisedBuildings.Contains(wall)==raised,"physical roof before cast");
            sim.GrantHeadShot(model);
            int before=sim.HeadShots(model);
            bool accepted=model switch { 2=>sim.CastBlast(x,z),3=>sim.CastLightning(x,z),_=>sim.CastHazard(model,Tribe.Blue,x,z) };
            Check(accepted,"in-range spell on building site");
            int peak=0,loss=-1;
            for (int t=0;t<170;t++)
            {
                if (model==4 && sim.Hazards.Count>0)
                {
                    var wind=sim.Hazards[0];
                    wind.X=x;
                    wind.Z=z;
                }
                sim.Tick();
                peak=Math.Max(peak,wall.Damage);
                if (loss<0 && wall.Wood<wood) loss=sim.TickNumber;
            }
            Check(sim.HeadShots(model)==before-1,"building-site cast refunded");
            if (model==4)
            {
                Check(wall.Wood==(raised ? 0 : wood) && sim.Dwellings.Contains(site)==!raised,"wind on stakes and timber");
                continue;
            }
            // At three loads a house is occupied. The wider enemy bolt hits
            // the escaping resident, consuming the second roof impulse.
            bool caughtResident=wood==300 && owner==Tribe.Dakini && model==3;
            if (caughtResident) Check(sim.Enemies.Any(p=>p.Role==UnitRole.Brave && !p.IsAlive),
                "enemy emerging from the finished house escaped a direct bolt");
            int expected=!raised ? 0 : (owner==Tribe.Blue ? 0 : 360)+(model==2 || caughtResident ? 40 : 80);
            Check(peak>=expected-1 && peak<=expected,$"building splash {owner}/{wood}/{model} was {peak}, expected {expected}");
            bool burns=model==3 && raised;
            Check(burns ? loss==wall.BurnStartTurn+47 && wall.Wood==wood-100 : wall.BurnStartTurn<0 && loss<0,
                "single Lightning burn consumed one timber bundle after 47 turns");
            Check(sim.Dwellings.Contains(site)==(!burns || wood!=100),"spent shell still occupied the plot");
            if (burns && wood==200) Check(site.Walls==null && site.RepairDelay>0,"lost timber resumed premature construction");
        }
    }

    private static void FoundationRepair(int assign)
    {
        var field=new Program.Field(48);
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++) field.SetHeight(x,z,192);
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,
            Enumerable.Range(0,6).Select(i=>(5f+i%3,5f+i/3)).ToArray(),
            new[]{(Tribe.Dakini,UnitRole.Shaman,38,38),(Tribe.Dakini,UnitRole.Warrior,17,20)},4752);
        sim.StartDwellings(new[]{(22,23,800)});
        var site=sim.PlaceSettlementPlan(Tribe.Blue,1,20,20);
        var hut=site.Construction;
        hut.Stage=2; hut.Wood=200;
        field.Buildings.SetOccupied(20,20,hut.ApproachX,hut.ApproachZ,true,1,0);
        var actor=sim.Enemies[1];
        Check(sim.OrderBuildingAttack(actor,site.AssaultTarget),"repair control start");
        Until(sim,()=>hut.Wood==100,440,"one of two bundles was never lost");
        int loss=sim.TickNumber;
        sim.DamagePerson(actor,4000);
        while (sim.TickNumber<loss+assign) sim.Tick();
        if (assign>1200) Check(site.RepairDelay==1,"unstaffed foundation released its final repair count");
        foreach (var worker in sim.Braves)
            Check(sim.OrderBuild(worker,site),"builder could not return to damaged foundation");
        if (assign==10)
        {
            while (sim.TickNumber<loss+32) sim.Tick();
            Check(hut.Wood==100 && Math.Abs(site.RepairDelay-1166)<=1,"delay after worker assignment");
        }
        Until(sim,()=>site.RepairDelay==0,1160,"foundation repair cooldown never elapsed");
        int opened=sim.TickNumber-loss;
        Check(hut.Wood==100 && ((sim.TickNumber-hut.PlacedTurn)&15)==0 &&
            (assign==10 ? opened>=1128 && opened<=1146 : opened>assign && opened<=assign+16),
            "foundation opened outside its repair phase");
        Until(sim,()=>site.Complete,900,"assigned workers did not finish the original foundation");
        Check(site.Walls==site.AssaultTarget,"completion replaced the original assault target");
        Console.WriteLine($"Unfinished hut reopened {opened} turns after timber loss and finished at +{sim.TickNumber-loss}.");
    }

    private static void DefendBehindHouse(int facing)
    {
        var field=new Program.Field(64);
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) field.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(field,48,42,new[]{(28f,32f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,44,44),(Tribe.Dakini,UnitRole.Spy,40,42)},4752);
        var home=sim.PlaceSettlementPlan(Tribe.Blue,1,18,18,facing);
        var hut=home.Construction;
        hut.Stage=4; hut.Wood=hut.RequiredWood;
        field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,1,facing);
        sim.Tick();
        home.HouseVariant=1;
        var resident=sim.Brave;
        resident.X=hut.ApproachX; resident.Z=hut.ApproachZ;
        Check(sim.OrderEnterDwelling(resident,home),"admit resident for rear approach");
        Until(sim,()=>resident.IsInsideHut,80,"resident not ready for rear approach");
        var visitor=sim.Enemies.Single(p=>p.Role==UnitRole.Spy);
        visitor.X=home.X+2*Math.Sign(home.X-hut.ApproachX);
        visitor.Z=home.Z+2*Math.Sign(home.Z-hut.ApproachZ);
        Until(sim,()=>!resident.IsInsideHut,5,"resident missed the rear of his defence area");
        bool beyond=false;
        for (int t=0;t<160 && !resident.InCombat;t++)
        {
            Check(resident.Residence==null,"resident abandoned rear challenge when passing his door");
            if (Math.Abs(sim.PersonCell(resident.X)-sim.PersonCell(visitor.X))>2 ||
                Math.Abs(sim.PersonCell(resident.Z)-sim.PersonCell(visitor.Z))>2) beyond=true;
            sim.Tick();
        }
        Check(beyond && resident.InCombat && resident.AttackTarget==visitor,
            $"rear challenge at facing {facing} did not reach the visitor around the Hut");
    }

    private static void HouseVolley(int height,int cells,bool visible,bool roof)
    {
        var world=new Program.Field(64);
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) world.SetHeight(x,z,height);
        var sim=IslandSimulation.CreateFourTribeMatch(world,44,44,new[]{(32f,36f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,48,48),(Tribe.Dakini,UnitRole.Firewarrior,36,38)},4752);
        const int x0=18,z0=18;
        DwellingSite Build(Tribe tribe,int model,int x,int z)
        {
            var site=sim.PlaceSettlementPlan(tribe,model,x,z,0);
            var hut=site.Construction;
            hut.Stage=4; hut.Wood=hut.RequiredWood;
            world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,0);
            sim.Tick();
            return site;
        }
        var home=Build(Tribe.Dakini,1,x0,z0);
        home.HouseVariant=1;
        var gunner=sim.Enemies.Single(p=>p.Role==UnitRole.Firewarrior);
        gunner.X=home.Construction.ApproachX; gunner.Z=home.Construction.ApproachZ;
        Check(sim.OrderEnterDwelling(gunner,home),"Firewarrior admission");
        Until(sim,()=>gunner.IsInsideHut,80,"Firewarrior never sheltered");
        var volleys=new System.Collections.Generic.List<int>();
        sim.FirewarriorFired+=p=>{ if (p==gunner) volleys.Add(sim.TickNumber); };
        var victim=sim.Braves[0];
        float ox=gunner.X,oz=gunner.Z;
        int life=victim.Life;
        DwellingSite tower=null;
        if (roof) tower=Build(Tribe.Blue,4,x0+cells,z0+cells);
        else { victim.X=x0+cells; victim.Z=z0+cells; }
        for (int i=0;i<12 && volleys.Count==0;i++) sim.Tick();
        Check((volleys.Count==1)==visible,$"indoor volley at height {height}, {cells} cells, roof {roof}");
        if (!visible) return;
        Check(sim.FirewarriorShots.Count(s=>s.Shooter==gunner)==2 && !gunner.IsInsideHut &&
            gunner.X==ox && gunner.Z==oz,"indoor pair moved the shooter");
        int first=volleys[0];
        while (sim.TickNumber<first+7)
        {
            Check(gunner.FirewarriorDraw(sim.TickNumber)==(sim.TickNumber-first<5 ? 56 : -1),"house firing pose duration");
            Check(!gunner.IsInsideHut,"Firewarrior sheltered before finishing the return");
            sim.Tick();
        }
        Check(gunner.IsInsideHut && gunner.Residence==home,"Firewarrior failed to shelter between shots");
        // As in the native range control, hold the victim in the tested map cell.
        for (int t=0;t<32 && volleys.Count<2;t++)
        {
            if (!roof) { victim.X=x0+cells; victim.Z=z0+cells; }
            sim.Tick();
        }
        Check(volleys.Count==2,$"indoor repeat volley at {height}, {cells} cells, roof {roof}");
        Check(volleys[1]-first==32 && (roof ? tower.Walls.Damage>0 : victim.Life<life),"indoor cadence or damage");
    }

    private static void HouseApproach(UnitRole role,int dx,int dz,bool leaves)
    {
        var world=new Program.Field(64);
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) world.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(world,44,44,new[]{(32f,36f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,48,48),(Tribe.Dakini,role,36,38)},4752);
        var home=sim.PlaceSettlementPlan(Tribe.Dakini,1,18,18,0);
        var hut=home.Construction;
        hut.Stage=4; hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,1,0);
        sim.Tick();
        var resident=sim.Enemies.Single(p=>p.Role==role);
        resident.X=hut.ApproachX; resident.Z=hut.ApproachZ;
        Check(sim.OrderEnterDwelling(resident,home),"sentry admission");
        Until(sim,()=>resident.IsInsideHut,80,"sentry never sheltered");
        var passer=sim.Braves[0];
        float indoorsX=resident.X,indoorsZ=resident.Z;
        passer.X=GridRoutes.Nearest(indoorsX,world.Size)+dx;
        passer.Z=GridRoutes.Nearest(indoorsZ,world.Size)+dz;
        for (int i=0;i<5 && resident.IsInsideHut;i++) sim.Tick();
        Check(resident.IsInsideHut!=leaves,$"{role} alarm at {dx},{dz}");
        if (!leaves) return;
        Check(resident.X==indoorsX && resident.Z==indoorsZ,"resident jumped to the door");
        for (int i=0;i<4;i++) sim.Tick();
        if (role==UnitRole.Preacher)
            Check(resident.SermonStart>=0 && resident.X==indoorsX && resident.Z==indoorsZ,
                "housed Preacher did not open his book in place");
        else Check(resident.IsMoving && Math.Abs(resident.Z-indoorsZ)>.1f &&
            Math.Abs(resident.Z-indoorsZ)<.7f,"resident did not walk through his own house");
        if (role==UnitRole.Preacher) sim.DamagePerson(passer,4000);
        passer.X=32; passer.Z=36;
        Until(sim,()=>resident.IsInsideHut && resident.Residence==home,100,"resident never returned");
        Check(home.Walls.Damage==0,"passing intruder damaged the roof");
    }

    private static void IdleBuildingOrders()
    {
        foreach (var test in new[]{
            (UnitRole.Warrior,-3,-3,true),(UnitRole.Brave,3,3,true),
            (UnitRole.Firewarrior,2,0,true),(UnitRole.Warrior,-4,0,false),
            (UnitRole.Brave,0,4,false),(UnitRole.Spy,2,0,false),
            (UnitRole.Preacher,2,0,false)})
        {
            var world=new Program.Field(48);
            for (int z=0;z<world.Size;z++)
            for (int x=0;x<world.Size;x++) world.SetHeight(x,z,192);
            // The house straddles the map seam. Both the search and approach
            // must use the same wrapped coordinates as a normal assault order.
            var (role,dx,dz,attacks)=test;
            var sim=IslandSimulation.CreateFourTribeMatch(world,25,25,new[]{(26f,25f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,36,36),(Tribe.Dakini,role,16,16)},4752);
            bool playerAttacks=role==UnitRole.Warrior && attacks;
            var site=sim.PlaceSettlementPlan(playerAttacks ? Tribe.Dakini : Tribe.Blue,5,1,1,0);
            var hut=site.Construction;
            hut.Stage=4;
            hut.Wood=hut.RequiredWood;
            world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,5,0);
            sim.Tick();
            var actor=playerAttacks ? sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue) : sim.Enemies[1];
            actor.X=GridRoutes.Wrap(hut.X+dx,world.Size);
            actor.Z=GridRoutes.Wrap(hut.Z+dz,world.Size);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            int shots=0;
            sim.FirewarriorFired+=person=>{if (person==actor) shots++;};
            sim.Tick();
            Check((actor.BuildingTarget==site.Walls)==attacks,$"idle {role} at ({dx},{dz})");
            if (attacks)
            {
                Until(sim,()=>site.Walls.Damage>0,160,$"idle {role} failed to hit the roof");
                Check((shots>0)==(role==UnitRole.Firewarrior),"wrong attack type at empty roof");
                if (role==UnitRole.Warrior)
                {
                    Check(sim.OrderMove(actor,12,4),"move away from roof");
                    for (int i=0;i<12;i++) sim.Tick();
                    Check(actor.BuildingTarget==null && actor.HasDestination,"idle search replaced a move in progress");
                }
            }
            else
            {
                for (int i=0;i<52;i++) sim.Tick();
                Check(site.Walls.Damage==0 && actor.SabotageTarget==null,"idle bystander attacked or lit the roof");
                if (role==UnitRole.Warrior)
                {
                    actor.X=hut.X+3;
                    actor.Z=hut.Z+1;
                    sim.Brave.X=actor.X+.25f;
                    sim.Brave.Z=actor.Z;
                    Until(sim,()=>actor.AttackTarget==sim.Brave,8,"nearby opponent was bypassed for the building");
                    Check(actor.BuildingTarget==null,"held simultaneous person and building orders");
                }
            }
        }
    }

    private static void Encounter(int model,Followup followup=Followup.Continue,bool playerShaman=false)
    {
        var world=new Program.Field(48);
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++) world.SetHeight(x,z,192);
        var rivalRole=playerShaman && model==5 ? UnitRole.Brave : UnitRole.Warrior;
        var sim=IslandSimulation.CreateFourTribeMatch(world,8,8,new[]{(12f,12f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,34,38),(Tribe.Dakini,rivalRole,38,38)},4752);
        var site=sim.PlaceSettlementPlan(playerShaman ? Tribe.Dakini : Tribe.Blue,model,19,19,0);
        var hut=site.Construction;
        hut.Stage=4;hut.Wood=hut.RequiredWood;
        world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,0);
        sim.Tick();
        var rival=sim.Enemies.Single(p=>p.Role==rivalRole);
        var resident=playerShaman ? rival : sim.Braves[0];
        resident.X=hut.ApproachX;resident.Z=hut.ApproachZ;
        Check(sim.OrderEnterDwelling(resident,site),"admission");
        Until(sim,()=>resident.IsInsideHut,95,"resident never entered");
        var attacker=playerShaman ? sim.Shaman : rival;
        attacker.X=site.X;attacker.Z=site.Z-(playerShaman && model==5 ? 890f/512 : 2);
        int ordered=sim.TickNumber;
        Check(sim.OrderBuildingAttack(attacker,site.Walls),"roof order");
        if (model==5)
        {
            Until(sim,()=>attacker.FirstRoofStrike>=0,130,"Temple roof untouched");
            int first=attacker.FirstRoofStrike;
            if (playerShaman) Check(first-ordered>=10 && first-ordered<=15,
                $"inside-footprint Shaman took {first-ordered} turns to reach the pupil");
            Check(site.Walls.RockTurns==6 && site.Walls.Damage==0,"staffed school should shake before damage");
            hut.TrainingMana=500;
            Until(sim,()=>!resident.IsInsideHut,40,"pupil never responded");
            Check(sim.TickNumber-first==16 && hut.TrainingMana>=400 && site.Walls.Damage==0,
                $"sortie after {sim.TickNumber-first} turns with {hut.TrainingMana} mana and {site.Walls.Damage} damage");
            int amount=hut.TrainingMana;
            float start=resident.Z,raiderZ=attacker.Z;
            for (int i=0;i<4;i++) sim.Tick();
            Check(hut.TrainingMana==amount-100,"empty school did not lose one hundred mana in four turns");
            Check(Math.Abs(start-resident.Z-4*192/512f)<.002f && Math.Abs(raiderZ-attacker.Z)<.002f,
                "pupil's opening rush and raider's six-turn hold");
            if (playerShaman)
            {
                for (int i=0;i<5;i++) sim.Tick();
                Check(Math.Abs(raiderZ-attacker.Z-3*120/512f)<.002f,"Shaman missed her steps through the doorway");
            }
        }
        else Until(sim,()=>!resident.IsInsideHut,60,"resident never responded");
        Check(resident.AttackTarget==attacker && attacker.AttackTarget==resident &&
            resident.InterruptedSettlement==site && attacker.InterruptedSettlement==site,"encounter targets lost");
        Check(site.Wood==hut.RequiredWood,"response only after losing timber");
        if (playerShaman && followup!=Followup.Continue)
        {
            bool accepted=followup==Followup.Move ? sim.OrderMove(attacker,11,8) : sim.Orders.OrderAttack(attacker,resident);
            Check(!accepted && attacker.AttackTarget==resident && attacker.InterruptedSettlement==site,
                "Shaman replaced a committed doorway fight");
            sim.DamagePerson(resident,4000);
            sim.Tick();
            Check(sim.OrderMove(attacker,11,8),"Shaman still locked after the pupil died");
            for (int i=0;i<160;i++) sim.Tick();
            Check(attacker.InterruptedSettlement==null && attacker.BuildingTarget==null &&
                site.Walls.Damage==0 && site.Wood==hut.RequiredWood,"replaced roof order resumed");
        }
        else if (playerShaman && model==1)
        {
            int life=resident.Life,shamanLife=attacker.Life;
            Until(sim,()=>resident.Life<life || attacker.Life<shamanLife,100,
                "two living opponents remained on opposite sides of the house footprint");
            sim.DamagePerson(attacker,4000);
            Until(sim,()=>resident.IsInsideHut,160,"Warrior did not return home after defeating the Shaman");
            Check(site.Walls.Damage==0 && attacker.InterruptedSettlement==null,"dead Shaman retained a raid");
        }
        else if (model==5 && !playerShaman)
        {
            sim.DamagePerson(attacker,4000);
            Until(sim,()=>hut.Trainee==resident,130,"surviving pupil did not resume training");
        }
        else if (followup==Followup.Move)
        {
            Check(!sim.OrderMove(resident,10,10),"defender walked away from a doorway fight");
            sim.DamagePerson(attacker,4000);
            sim.Tick();
            Check(sim.OrderMove(resident,10,10),"defender still locked after defeating attacker");
            for (int i=0;i<150;i++) sim.Tick();
            Check(resident.Residence==null && resident.InterruptedSettlement==null && !resident.IsInsideHut,"replacement move was lost");
        }
        else
        {
            sim.DamagePerson(resident,4000);
            Until(sim,()=>attacker.BuildingTarget==site.Walls,25,"raider forgot the roof after defeating its occupant");
            Until(sim,()=>attacker.HittingBuilding,150,"resumed raid never struck");
        }
    }
}
