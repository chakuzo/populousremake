using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class SettlementAssaultChecks
{
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Settlement assault: "+message);
    }

    internal static void Run()
    {
        var rows=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","settlement-assault-4752.csv")).Skip(1);
        foreach (var line in rows)
        {
            var row=line.Split(',');
            var world=new Program.Field(64);
            for (int z=0;z<64;z++)
            for (int x=0;x<64;x++) world.SetHeight(x,z,224);
            var sim=IslandSimulation.CreateFourTribeMatch(world,10,10,
                Enumerable.Range(0,6).Select(i=>(10f+i%3,11f+i/3)).ToArray(),
                new[]{(Tribe.Dakini,UnitRole.Warrior,40,40),(Tribe.Dakini,UnitRole.Shaman,41,42)},4752);
            sim.StartDwellings(new[]{(11,14,600)});
            var house=sim.PlaceSettlementPlan(Tribe.Blue,1,15,11,0);
            foreach (var builder in sim.Braves) Check(sim.OrderBuild(builder,house),"initial construction order");
            while (!house.Complete && sim.TickNumber<1500) sim.Tick();
            Check(house.Complete,"initial house");
            // The reference continually moved potential defenders away from the
            // roof to isolate its rocking, timber loss and repair.
            foreach (var builder in sim.Braves) sim.OrderMove(builder,10,14);
            house.Growth=0;
            var wall=house.Walls;
            var warrior=sim.Enemies[0];
            warrior.X=15+(row[0]=="east" ? 2 : row[0]=="west" ? -2 : 0);
            warrior.Z=11+(row[0]=="north" ? 2 : row[0]=="south" ? -2 : 0);
            Check(sim.OrderBuildingAttack(warrior,wall),"rival building order");
            int start=sim.TickNumber,first=-1,loss=-1;
            var poses=new System.Collections.Generic.HashSet<(int,int)>();
            while (loss<0 && sim.TickNumber-start<450)
            {
                int prior=wall.RockTurns;
                sim.Tick();
                if (warrior.HittingBuilding && first<0) first=sim.TickNumber;
                if (wall.Wood<300) {loss=sim.TickNumber;break;}
                if (prior<=1) Check(wall.Roll==0 && wall.Tilt==0,"onset and rest pose");
                else
                {
                    int slice=sim.TickNumber-house.Construction.FoundationReadyTurn;
                    var expected=((slice&2)==0 ? -2 : 2,((slice+1)&2)==0 ? -2 : 2);
                    Check((wall.Roll,wall.Tilt)==expected,"wall's own four-turn rocking phase");
                    poses.Add(expected);
                }
            }
            Check(poses.Count==4 && wall.Roll==0 && wall.Tilt==0 && wall.StageLossTurn(4)==loss,
                $"falling roof at first timber loss ({row[0]}, first={first}, loss={loss}, poses={poses.Count}, stage={wall.StageLossTurn(4)}, beds={house.ResidentCount}, warrior={warrior.Life}, target={warrior.AttackTarget?.Role}, wall={warrior.BuildingTarget!=null})");
            Check(loss>=0 && house.Wood==200 && sim.OrderTribalAttack(warrior,sim.Shaman),"withdrawal after first timber loss");
            sim.DamagePerson(warrior,warrior.Life);
            for (int n=0;n<8;n++) sim.Tick();
            Check(sim.Braves.Count(builder=>sim.OrderBuild(builder,house))==6,"repair order");
            while (!house.Complete && sim.TickNumber-loss<1750) sim.Tick();
            Check(house.Complete && house.Wood==300 && wall.StageLossTurn(4)==loss,"repair restored roof without shedding another");
            Console.WriteLine($"{row[0]} contact {first-start}/{row[1]}, loss {loss-start}/{row[2]}, repair {sim.TickNumber-loss}/{row[3]} (remake/EE turns)");
            Check(Math.Abs(first-start-int.Parse(row[1]))<=12 && Math.Abs(loss-start-int.Parse(row[2]))<=70 &&
                Math.Abs(sim.TickNumber-loss-int.Parse(row[3]))<=160,"timing envelope for "+row[0]);
        }
        CheckVolleySight();
        foreach (int model in new[]{1,4,7}) CheckVolleyShelter(model,false,false);
        CheckVolleyShelter(4,true,false);
        CheckVolleyShelter(4,false,true);
        foreach (int model in new[]{4,5,6,7,8})
            for (int facing=0;facing<4;facing++) CheckSpecialistWall(model,facing);
    }

    private static void CheckVolleySight()
    {
        foreach (var (altitude,dx,dz,rise,visible) in new[]{
            (128,4,4,0,true),(128,5,0,0,false),(255,5,0,0,false),(256,5,0,0,true),
            (383,6,0,0,false),(384,6,0,0,true),(639,7,0,0,false),(640,7,7,0,true),
            (895,8,0,0,false),(896,8,0,0,true),(1280,9,0,0,false),
            (128,4,0,128,true),(128,4,0,192,false),(128,4,0,-128,true)})
        foreach (bool roof in new[]{false,true})
        foreach (bool idle in new[]{false,true})
        {
            const int size=48,sx=46,sz=12;
            int tx=GridRoutes.Wrap(sx+dx,size),tz=sz+dz;
            var map=new Program.Field(size);
            for (int j=0;j<size;j++) for (int i=0;i<size;i++)
                map.SetHeight(i,j,altitude+(i==0 ? rise : 0));
            var sim=IslandSimulation.CreateFourTribeMatch(map,17,32,new[]{(17f,33f)},
                new[]{(Tribe.Matak,UnitRole.Firewarrior,sx,sz),(Tribe.Dakini,UnitRole.Shaman,24,39)},4752);
            var gunner=sim.Enemies[0];
            var target=roof ? null : sim.AddSettlementBrave(Tribe.Blue,tx,tz);
            var site=roof ? sim.PlaceSettlementPlan(Tribe.Blue,4,tx,tz) : null;
            if (roof)
            {
                var hut=site.Construction;
                hut.Wood=hut.RequiredWood; hut.Stage=4;
                map.Buildings.SetOccupied(tx,tz,hut.ApproachX,hut.ApproachZ,true,4);
                sim.Tick();
            }
            if (idle) sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            else Check(roof ? sim.OrderBuildingAttack(gunner,site.Walls) : sim.OrderTribalAttack(gunner,target),
                "ranged order on the measured ground");
            bool fired=false;
            sim.FirewarriorFired+=p=>fired|=p==gunner;
            for (int t=0;t<5;t++)
            {
                sim.Tick();
                gunner.X=sx; gunner.Z=sz;
                if (target!=null) { target.X=tx; target.Z=tz; }
            }
            Check(fired==visible,$"volley sight altitude {altitude} separation {dx},{dz} ridge {rise}, roof {roof}, idle {idle}, fired {fired}");
        }
    }

    private static void CheckVolleyShelter(int model,bool lethal,bool targetPerson)
    {
        const int x=16,z=16;
        var field=new Program.Field(48);
        for (int j=0;j<48;j++) for (int i=0;i<48;i++) field.SetHeight(i,j,320);
        var sim=IslandSimulation.CreateFourTribeMatch(field,30,32,new[]{(12f,16f)},
            new[]{(Tribe.Matak,UnitRole.Firewarrior,4,4),(Tribe.Matak,UnitRole.Shaman,40,40)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,model,x,z);
        var hut=site.Construction;
        hut.Wood=hut.RequiredWood;
        hut.Stage=4;
        field.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,model);
        sim.Tick();
        // A sheltered Shaman holds when the hostile bystanders enter her map cell.
        var resident=model is 1 or 4 ? sim.Shaman : sim.Brave;
        resident.X=hut.ApproachX;
        resident.Z=hut.ApproachZ;
        Check(sim.OrderEnterDwelling(resident,site),"volley setup entry");
        for (int i=0;i<100 && !resident.IsInsideHut;i++) sim.Tick();
        Check(resident.IsInsideHut,"volley setup failed to shelter");
        var shooter=sim.Enemies[0];
        shooter.X=x-4; shooter.Z=z;
        var aim=site.Walls.ShotTarget;
        int cx=GridRoutes.Nearest(aim.x,48),cz=GridRoutes.Nearest(aim.z,48);
        var victim=targetPerson ? sim.AddSettlementBrave(Tribe.Blue,cx,cz) : null;
        bool ordered=targetPerson ? sim.OrderFirewarriorAttack(shooter,victim) : sim.OrderBuildingAttack(shooter,site.Walls);
        Check(ordered,"ordinary volley order");
        for(int i=0;i<48 && !sim.FirewarriorShots.Any(s=>s.Shooter==shooter);i++) sim.Tick();
        Check(sim.FirewarriorShots.Any(s=>s.Shooter==shooter),"volley launch");
        var defender=sim.AddSettlementBrave(Tribe.Blue,cx+255f/512,cz);
        var across=sim.AddSettlementBrave(Tribe.Blue,cx+256f/512,cz);
        var guest=sim.AddSettlementBrave(Tribe.Dakini,cx,cz);
        var ally=sim.AddSettlementBrave(Tribe.Matak,cx,cz);
        var balloon=sim.LaunchVehicle(Tribe.Dakini,3,cx,cz);
        var own=sim.LaunchVehicle(Tribe.Matak,3,cx,cz);
        int hull=balloon.Life,ownHull=own.Life;
        resident.SetLife(lethal ? 80 : 800);
        int impact=-1;
        sim.FirewarriorWallHit+=s=>impact=sim.TickNumber;
        sim.FirewarriorHit+=p=>{if(p==victim) impact=sim.TickNumber;};
        for(int i=0;i<10 && impact<0;i++) sim.Tick();
        Check(impact==sim.TickNumber,"paired bolt did not hit");
        Check(defender.Life<=defender.MaxLife-90 && guest.Life<=guest.MaxLife-90 &&
            across.Life==across.MaxLife && ally.Life==ally.MaxLife,"volley cell edge or tribe");
        Check(balloon.Life<=hull-100 && ownHull-own.Life==hull-balloon.Life-100,"hostile hull and friendly control");
        Check(targetPerson ? site.Walls.Damage==0 : site.Walls.Damage>=99,"roof damage for the selected target");
        if (model!=4)
        {
            Check(resident.Life==800 && resident.IsInsideHut,"volley reached a sheltered follower");
            return;
        }
        int expectedLife=lethal ? 0 : 700+((impact&7)==0 ? resident.LifeRecovery : 0);
        Check(resident.Life==expectedLife,$"volley at {impact} expected {expectedLife}, saw {resident.Life} at {resident.X},{resident.Z}, sheltered={resident.InGuardTower} targetPerson={targetPerson}");
        Check(resident.InGuardTower && !resident.IsAirborne && site.Occupants.Contains(resident),"sentry left on impact");
        if (!lethal) return;
        sim.Tick();
        Check(site.Occupants.Contains(resident),"tower seat freed before the death turn");
        sim.Tick();
        Check(!resident.InGuardTower && !site.Occupants.Contains(resident),"retired sentry kept the tower seat");
    }

    private static void CheckSpecialistWall(int model,int facing)
    {
        var field=new Program.Field(48);
        for (int z=0;z<48;z++)
            for (int x=0;x<48;x++) field.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(field,22,22,new[]{(22f,21f)},
            new[]{(Tribe.Dakini,UnitRole.Warrior,0,0),(Tribe.Chumara,UnitRole.Firewarrior,10,8),
                (Tribe.Chumara,UnitRole.Preacher,9,8)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,model,1,1,facing);
        Check(site!=null,"specialist structure at seam");
        var hut=site.Construction;
        hut.Wood=hut.RequiredWood;
        hut.Stage=4;
        field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,facing);
        sim.Tick();
        var wall=site.Walls;
        var warrior=sim.Enemies[0];
        warrior.X=hut.ApproachX; warrior.Z=hut.ApproachZ;
        if (model==5 && facing==0)
        {
            // Inferno's coastal Temple had water across its front. Its nearest dry
            // perimeter tile to the door lay two cells west and one cell back.
            for (int i=-2;i<=2;i++)
                field.SetHeight(GridRoutes.Wrap(hut.ApproachX+i,field.Size),GridRoutes.Wrap(hut.ApproachZ,field.Size),0);
            warrior.X=GridRoutes.Wrap(hut.X-3,field.Size);
            warrior.Z=hut.Z;
        }
        Check(sim.OrderBuildingAttack(warrior,wall),"ordinary melee order");
        Check(!warrior.IsWaitingForRoute,"reachable outside of the building");
        for (int i=0;i<160&&!warrior.HittingBuilding;i++) sim.Tick();
        var centre=wall.WorkCentre;
        float dx=GridRoutes.Delta(centre.x,warrior.X,field.Size), dz=GridRoutes.Delta(centre.z,warrior.Z,field.Size);
        float radius=model==4 ? 32f/512 : 1f;
        Check(warrior.HittingBuilding && Math.Abs(Math.Sqrt(dx*dx+dz*dz)-radius)<.002 &&
            warrior.FacingX*dx+warrior.FacingZ*dz>radius*.95f,"first work spot and arrival heading");
        int end=warrior.WorkUntil;
        while (sim.TickNumber<end) sim.Tick();
        Check(warrior.BuildingDraw==40 && !warrior.HittingBuilding,"walking frame between wall strikes");
        if (model!=8 || facing!=0) return;
        sim.DamagePerson(warrior,warrior.Life);
        var gunner=sim.Enemies[1];
        gunner.X=site.X-2f;gunner.Z=site.Z;
        var priest=sim.Enemies[2];
        Check(!sim.OrderBuildingAttack(priest,wall) && priest.BuildingTarget==null,"Preacher picked up a chopping order");
        foreach (int vehicle in new[]{1,3})
        {
            gunner.Boat=new SimBoat(gunner.Tribe,vehicle,gunner.X,gunner.Z);
            Check(!sim.OrderBuildingAttack(gunner,wall) && gunner.BuildingTarget==null && gunner.Boat!=null,
                "seated Firewarrior took a building order");
            gunner.Boat=null;
        }
        int first=-1,second=-1,hit=-1,impactSounds=0;
        sim.FirewarriorWallHit+=shot=>
        {
            if (shot.Shooter==gunner && shot.Wall==wall) impactSounds++;
        };
        sim.FirewarriorFired+=p=>
        {
            if (p!=gunner) return;
            if (first<0) first=sim.TickNumber;
            else second=sim.TickNumber;
        };
        Check(sim.OrderBuildingAttack(gunner,wall),"ranged order");
        for (int i=0;i<75&&second<0;i++)
        {
            int before=wall.Damage;
            sim.Tick();
            if (wall.Damage-before>=99 && hit<0) hit=sim.TickNumber;
            Check(!gunner.HittingBuilding,"Firewarrior entered a melee work bout");
        }
        Check(first>=0 && second-first==32 && hit>=first && hit<=first+4,"paired building impacts and repeat interval");
        Check(impactSounds==1,"one impact sound from the first bolt pair");

        Check(sim.Orders.OrderBuildingAttack(gunner,wall),"player roof click");
        int third=-1,fourth=-1;
        sim.FirewarriorFired+=p=>
        {
            if (p!=gunner) return;
            if (third<0) third=sim.TickNumber;
            else fourth=sim.TickNumber;
        };
        for(int i=0;i<72 && fourth<0;i++) sim.Tick();
        Check(third>=0 && fourth-third==28,"ordinary roof click kept the targeted order cadence");
        Check(sim.Orders.OrderBuildingAttack(priest,wall) && priest.HasPreachOrder && priest.BuildingTarget==null &&
            priest.SermonX==wall.EntranceX && priest.SermonZ==wall.EntranceZ,"Preacher roof click did not give a doorway sermon");
    }
}
