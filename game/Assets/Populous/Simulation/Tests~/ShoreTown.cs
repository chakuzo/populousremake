using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void TowerCast()
    {
        var (sim,field)=World(new ShoreRules(Roster(2),training:true));
        var hero=sim.Leader;
        var tower=sim.Dwellings.Single(d=>d.Model==4 && d.Tribe==Tribe.Blue);
        for(int t=0;t<80 && tower.Garrison==null;t++)sim.Tick();
        Check(tower.Garrison!=null && sim.Orders.ReleaseSettlementOccupant(tower,tower.Garrison) &&
            sim.Orders.OrderEnterDwelling(hero,tower),"tower changeover");
        for(int t=0;t<320 && !hero.InGuardTower;t++)sim.Tick();
        Check(hero.InGuardTower && tower.Garrison==hero,"tower entry");
        int bolts=0,blasts=0;
        LightningStrike bolt=null;
        BlastShot blast=null;
        sim.LightningStarted+=s=>{if(s.Owner==Tribe.Blue){bolts++;bolt=s;}};
        sim.BlastStarted+=s=>{if(s.Owner==Tribe.Blue){blasts++;blast=s;}};
        int start=sim.TickNumber;
        Check(sim.Orders.CastSpell(3,tower.X,tower.Z-4),"near tower cast");
        for(int t=0;t<12;t++)
        {
            Check(hero.InGuardTower && sim.IsShamanCasting==(t<8),"deck gesture "+t);
            sim.Tick();
        }
        Check(bolts==1 && bolt.ImpactTurn-start<=9 && bolt.Flight.Windup==4,"tower windup");
        int reach=(int)Math.Ceiling(sim.PlayerSpellRange(2));
        var aim=sim.Shores.Map.Camp(0,0,reach-3);
        Check(sim.CheckPlayerSpellTarget(2,aim.x,aim.z)==IslandSimulation.CastTarget.OutOfRange,"tower range fixture "+reach);
        int bank=sim.SpellShots(2);
        ShoreOrder order=default;
        sim.Orders.Submit=o=>{order=o;return true;};
        Check(sim.Orders.ApproachSpell(2,aim.x,aim.z,true) && hero.InGuardTower &&
            sim.Orders.Resolve(Tribe.Blue,order) && !hero.InGuardTower && tower.Garrison==null &&
            sim.SpellShots(2)==bank && hero.HasDestination,"tower exit");
        for(int t=0;t<480 && blasts==0;t++)sim.Tick();
        Check(blasts==1 && blast.Windup==4 && blast.ImpactTurn-blast.StartTurn<=9 &&
            sim.CheckPlayerSpellTarget(2,aim.x,aim.z)==IslandSimulation.CastTarget.Blocked,"approach stalled or cast time");
        for(int t=0;t<30;t++)sim.Tick();
        Check(blasts==1 && sim.SpellShots(2)==bank-1,"duplicate or unpaid cast");
        Console.WriteLine($"Stayed for deck Lightning ({bolt.ImpactTurn-start} turns), left and walked for one Blast ({blast.ImpactTurn-blast.StartTurn} turns).");
    }

    private static void MendSchool()
    {
        foreach(int count in new[]{1,4})
        {
            var (sim,_)=World(new ShoreRules(Roster(2),training:true));
            var school=sim.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.Model==8);
            var crew=sim.MyPeople.Where(p=>p.Role==UnitRole.Brave && p.Residence==null).ToArray();
            foreach(var p in crew.Skip(count))Check(sim.Orders.HoldGround(p),"hold other repair workers");
            var roof=school.Walls;
            int noises=0,last=-1,swings=0,first=-1;
            sim.BuildingSound+=(target,stress)=>{if(target==roof){noises++;last=sim.TickNumber;}};
            sim.HutWorkSound+=(p,work)=>{if(work==HutWorkAction.Build && p.HutOrder==school.Construction)swings++;};
            roof.Hit(1700);
            for(int t=0;t<132;t++)sim.Tick();
            Check(roof.Damage>0 && noises==0,"residual wall damage kept creaking");
            for(int t=0;t<48;t++){roof.Rock(5);sim.Tick();}
            Check(noises==0,"a rocking effect alone made attack noises");
            for(int t=0;t<110;t++)sim.Tick();
            Check(last<=185,"phantom wall creaks "+last);
            if(count==1)roof.LoseWood(sim.TickNumber);
            else
            {
                Check(roof.Ignite(sim.TickNumber),"fire fixture");
                for(int i=0;i<50;i++)sim.Tick();
            }
            Check(!school.Complete,"damaged Fire Warrior school fixture");
            foreach(var p in crew.Take(count))Check(sim.Orders.OrderBuild(p,school),"start school repair");
            int start=sim.TickNumber;
            int working=0;
            for(int t=0;t<465 && !school.Complete;t++)
            {
                sim.Tick();
                foreach(var p in crew.Take(count))
                {
                    if(p.WorkAction!=HutWorkAction.Build)continue;
                    Check(!p.ShowingBundle && !roof.IsBurning(sim.TickNumber),"hammering while burning or carrying");
                    if(first<0)first=sim.TickNumber-start;
                    if(p.WoodCarrying>0)working++;
                }
            }
            Check(school.Complete && school.WorkerCount==0 && swings>0 && working>=15 && noises==0 && roof.RockTurns==0,
                $"repair incomplete {school.Wood}, swings {swings}, hands {working}");
            Console.WriteLine($"Fire Warrior school, {count} workers, first hammer {first}, repaired {sim.TickNumber-start}, reserved timber {working} turns.");
        }
    }

    private static void PlotEdge()
    {
        var (sim,field)=World(new ShoreRules(Roster(2,2)));
        var p=ShoreMap.Classic.Camp(0,-6,2);
        var site=sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,p.x,p.z,0);
        var worker=sim.MyPeople.First();
        Check(site!=null && sim.Orders.OrderBuild(worker,site),"edge plot");
        var hut=site.Construction;
        // Straddle the half cell by less than the normal door tolerance.
        worker.Stop();
        worker.X=p.x-1.499f;
        worker.WallX=p.x-1.506f;
        worker.Z=worker.WallZ=p.z;
        worker.WorkAction=HutWorkAction.VacatePlot;
        worker.NextHutAction=0;
        Check(hut.OccupiesPlot(worker.X,worker.Z,field.Size) &&
            !hut.OccupiesPlot(worker.WallX,worker.WallZ,field.Size),"edge straddles wall");
        sim.Tick();
        Check(!hut.OccupiesPlot(worker.X,worker.Z,field.Size),"builder still straddles the foundation");
    }

    private static void WorkshopTimber()
    {
        var (sim,_)=World(new ShoreRules(Roster(2,2)));
        var p=ShoreMap.Classic.Camp(0,0,-10);
        var port=sim.Orders.PlaceSettlementPlan(Tribe.Blue,13,p.x,p.z,ShoreMap.Classic.Seaward(0));
        Check(port!=null,"no legal dock");
        foreach(var w in sim.MyPeople.Take(4))Check(sim.Orders.OrderBuild(w,port),"crew");
        for(int t=0;t<1900 && !port.Complete;t++)sim.Tick();
        Check(port.Complete,"unfinished dock");
        var door=port.Construction;
        // The last cell of a return trip can be the next source. Inside
        // the door, the worker still has to step out to lift that bundle.
        var person=sim.MyPeople.Last();
        Check(sim.Orders.OrderEnterDwelling(person,port),"send a boat builder");
        for(int t=0;t<340 && person.WoodCarrying==0;t++)sim.Tick();
        Check(person.WoodCarrying==100,"first workshop load");
        sim.AddLooseTimber(door.ApproachX,door.ApproachZ,port.HullCost-100);
        var pile=sim.WoodSources.Last();
        for(int t=0;t<440 && port.BoatsLaunched==0;t++)sim.Tick();
        Check(port.BoatsLaunched==1 && pile.Wood==0 && pile.Reserved==0 && person.Boat!=null,
            $"dock supply stuck at the door {person.WorkAction}, {pile.Wood} timber, {pile.Reserved} reserved");
    }

    private static void CapturedBalloon()
    {
        var map=new ShoreMap(ShoreLayout.Crown,ShoreScale.Standard,8);
        var (sim,_)=World(new ShoreRules(Roster(2),training:true,map:map));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var home=map.Camp(sim.Shores[Tribe.Blue].Start);
        var ship=sim.LaunchVehicle(Tribe.Blue,3,home.x,home.z);
        var pilot=sim.Braves.First(p=>!p.IsInsideHut);
        Check(sim.Orders.OrderBoard(pilot,ship),"board a captured balloon");
        for(int i=0;i<140 && pilot.Boat==null;i++)sim.Tick();
        Check(pilot.Boat==ship && sim.OrderBoatMove(ship,map.Centre,map.Centre),"fly across a land map");
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Easy),"let a land commander take over");
        for(int i=0;i<1800 && ship.Route!=null;i++)sim.Tick();
        Check(ship.Landing.Count==0 && pilot.Boat==ship &&
            SquaredGap(ship.X,ship.Z,map.Centre,map.Centre)<2,"interrupted an active flight");
        for(int i=0;i<2100 && pilot.Boat!=null;i++)sim.Tick();
        Check(pilot.IsAlive && pilot.Boat==null && SquaredGap(pilot.X,pilot.Z,home.x,home.z)<144,
            "captured balloon failed to bring its crew home");
    }

    private static void IsolatedPort()
    {
        var (sim,field)=BusyPort();
        var owner=Tribe.Dakini;
        DwellingSite port=null;
        for(int t=0;t<4500 && port==null;t++)
        {
            sim.Tick();
            port=sim.Dwellings.FirstOrDefault(d=>d.IsBoatyard && d.Tribe==owner && d.Complete);
        }
        Check(port!=null,"missing opening dock");
        var hut=port.Construction;
        int x=hut.ApproachX,z=hut.ApproachZ;
        Check(field.WalkHeight(x,z)>field.WaterHeight+1,"dock must stay dry");
        for(int dx=-1;dx<=1;dx++)
        for(int dz=-1;dz<=1;dz++)
            if((dx!=0 || dz!=0) && !field.Buildings.Contains(x+dx,z+dz))
                field.Buildings.SetOccupied(x+dx,z+dz,x,z,true,4);
        var home=sim.Shores.Map.Camp(sim.Shores[owner].Start);
        Check(GridRoutes.Find(field,x,z,home.x,home.z)==null,"unsealed workshop");
        bool NewLaunch()=>sim.Dwellings.Any(d=>d!=port && d.Tribe==owner &&
            (d.IsBoatyard || d.IsBalloonHut) && d.BoatsLaunched>0);
        for(int t=0;t<6000 && !NewLaunch();t++)sim.Tick();
        Check(NewLaunch(),"dry workshop exit kept the whole fleet ashore");
    }

    private static void GuardFlag()
    {
        var (sim,field)=World(new ShoreRules(Roster(8),training:true));
        var seat=(Tribe)7;
        sim.SetSteward(seat,ShorePlayer.Human);
        sim.SetViewer(seat);
        var leader=sim.MyShaman;
        var schools=sim.Dwellings.Where(d=>d.Tribe==seat && d.TrainingRole!=null).ToArray();
        var pupils=sim.MyPeople.Where(p=>p.Role==UnitRole.Brave && !p.IsInsideHut).Take(4).ToArray();
        var camp=sim.Shores[7].Start;
        var mark=sim.Shores.Map.Camp(camp,0,5);
        var graduates=new List<SimUnit>();
        sim.SettlementTrained+=(before,after)=>{if(after.Tribe==seat)graduates.Add(after);};
        ShoreOrder order=default;
        sim.Orders.Submit=o=>{order=o;return true;};
        bool Flush()=>sim.Orders.Resolve(seat,order);
        Check(!sim.Orders.SetShamanRally(sim.Dwellings.First(d=>d.Tribe==Tribe.Blue).Construction),"foreign guard flag");
        for(int i=0;i<4;i++)
        {
            var hut=schools[i].Construction;
            Check(sim.Orders.SetRallyPoint(hut,mark) && Flush(),"initial flag");
            Check(sim.Orders.OrderTrain(pupils[i],schools[i]) && Flush(),"train new guard");
            ulong before=sim.ShoreDigest();
            Check(sim.Orders.SetShamanRally(hut) && !hut.RallyToShaman && !sim.Orders.Resolve(Tribe.Blue,order) &&
                sim.ShoreDigest()==before && Flush() && hut.RallyToShaman && hut.RallyPoint==null &&
                sim.ShoreDigest()!=before,"guard flag authority and change");
        }
        Check(sim.Orders.OrderMove(leader,mark.x,mark.z) && Flush(),"move leader during training");
        sim.SetViewer(Tribe.Blue);
        for(int t=0;t<650 && graduates.Count<4;t++)
        {
            foreach(var site in schools)
                if(site.Construction.Trainee!=null)site.Construction.TrainingMana=site.TrainingCost;
            sim.Tick();
        }
        Check(graduates.Count==4 && graduates.All(g=>g.GuardedShaman==leader),"graduate followed the wrong leader or no leader");
        Check(graduates.Any(g=>g.DepartingSchool!=null),"guard skipped the doorway");
        sim.SetViewer(seat);
        var first=schools[0].Construction;
        Check(sim.Orders.SetRallyPoint(first,mark) && Flush() && !first.RallyToShaman && first.RallyPoint!=null,
            "fixed flag replaces guard order");
        var second=schools[1].Construction;
        Check(sim.Orders.SetShamanRally(second) && Flush() && sim.Orders.SetRallyPoint(second,null) && Flush() &&
            !second.RallyToShaman && second.RallyPoint==null,"clear guard flag");
        var next=sim.Shores.Map.Camp(camp,0,-4);
        Check(sim.Orders.OrderMove(leader,next.x,next.z) && Flush(),"move after graduation");
        for(int t=0;t<340;t++)sim.Tick();
        foreach(var g in graduates)
        {
            float dx=GridRoutes.Delta(leader.X,g.X,field.Size),dz=GridRoutes.Delta(leader.Z,g.Z,field.Size);
            Check(g.GuardedShaman==leader && g.DepartingSchool==null && dx*dx+dz*dz<1.5f,
                $"guard {g.Role} stayed at the old flag or door ({dx}, {dz})");
        }
        Check(sim.Orders.OrderStop(graduates[0]) && Flush() && graduates[0].GuardedShaman==null,"override guard");
        var last=schools[3];
        var pupil=graduates.First(g=>g.Role!=last.TrainingRole);
        Check(sim.Orders.OrderTrain(pupil,last) && Flush(),"final trainee");
        for(int i=0;i<300 && last.Construction.Trainee==null;i++)sim.Tick();
        Check(last.Construction.Trainee==pupil,"final pupil reached school");
        sim.DamagePerson(leader,leader.Life,1,Tribe.Blue);
        last.Construction.TrainingMana=last.TrainingCost;
        sim.Tick();
        Check(graduates.Count==5 && graduates[4].AwaitShamanReturn && !leader.IsAlive,"graduate lost during return");
        for(int i=0;i<650 && !leader.IsAlive;i++)sim.Tick();
        for(int i=0;i<160;i++)sim.Tick();
        Check(leader.IsAlive && !graduates[4].AwaitShamanReturn && graduates[4].GuardedShaman==leader &&
            graduates.Take(4).All(p=>p.GuardedShaman==null),"new guard did not join after return or old guards reinstated");
        Console.WriteLine("All four schools dispatched guards for the eighth seat, followed a moving leader and respected new orders.");
    }

    private static void Household()
    {
        var rules=new ShoreRules(Roster(2),training:true);
        var (sim,field)=World(rules);
        var other=Tribe.Blue;
        sim.SetViewer(other);
        var home=sim.Dwellings.First(d=>d.Tribe==other && d.IsHouse);
        var resident=home.Occupants.Single();
        var door=home.Construction;
        var crew=sim.MyPeople.Where(p=>p.Role==UnitRole.Brave && p.Residence==null).ToArray();
        foreach(var p in crew.Skip(2))Check(sim.Orders.HoldGround(p) && sim.Orders.OrderStop(p),"hold back the crew");
        var resting=crew[0];
        resting.X=crew[1].X=crew[2].X=door.ApproachX;
        resting.Z=crew[1].Z=crew[2].Z=door.ApproachZ;
        Check(sim.Orders.HoldGround(crew[1]),"hold ground next to door");
        for(int t=0;t<88;t++)sim.Tick();
        Check(resident.Sheltered && resting.Residence==null,"rest timer");
        for(int t=0;t<67;t++)sim.Tick();
        Check(resting.Residence==home && resting.Sheltered && crew[1].Residence==null &&
            crew[2].Residence==null,"sleep only when free "+resting.VillageIdleTurns+" "+resting.Residence?.Name);

        var goal=rules.Map.Camp(rules[0].Start,0,2);
        ShoreOrder message=default;
        sim.Orders.Submit=o=>{message=o;return true;};
        ulong before=sim.ShoreDigest();
        Check(sim.Orders.SetRallyPoint(door,goal) && !door.RallyPoint.HasValue &&
            !sim.Orders.Resolve((Tribe)1,message) && !door.RallyPoint.HasValue &&
            sim.Orders.Resolve(other,message) && door.RallyPoint==goal && before!=sim.ShoreDigest(),"flag authority or hash");
        Check(sim.Orders.ReleaseSettlementOccupant(home,resting) && sim.Orders.Resolve(other,message) &&
            resting.ArrivalCell==goal.z*field.Size+goal.x,"resident ignored flag");
        Check(sim.Orders.SetRallyPoint(door,null) && sim.Orders.Resolve(other,message) &&
            !door.RallyPoint.HasValue && resting.HasDestination,"clear flag changed dispatched unit");
        Check(!sim.Orders.SetRallyPoint(sim.Dwellings.First(d=>d.Tribe!=other).Construction,goal),"foreign flag");
        var (birth,world)=World(new ShoreRules(Roster(2,2)));
        var spot=ShoreMap.Classic.Camp(0,-6,2);
        var plot=birth.Orders.PlaceSettlementPlan(Tribe.Blue,1,spot.x,spot.z,0);
        var mark=ShoreMap.Classic.Camp(0,0,1);
        Check(plot!=null && birth.Orders.SetRallyPoint(plot.Construction,mark),"plan flag");
        foreach(var worker in birth.MyPeople.Take(3))Check(birth.Orders.OrderBuild(worker,plot),"build family house");
        for(int i=0;i<1500 && !plot.Complete;i++)birth.Tick();
        Check(plot.Complete,"finish family house");
        // A second home adds the population space needed for a new arrival.
        var second=ShoreMap.Classic.Camp(0,7,2);
        var next=birth.Orders.PlaceSettlementPlan(Tribe.Blue,1,second.x,second.z,0);
        foreach(var worker in birth.MyPeople.Skip(3).Take(3))Check(birth.Orders.OrderBuild(worker,next),"build second house");
        for(int i=0;i<1500 && !next.Complete;i++)birth.Tick();
        Check(next.Complete,"second house completion");
        var family=plot.Construction;
        var front=(family.ApproachX,family.ApproachZ);
        for(int q=0;q<4;q++)
        {
            var (dx,dz)=TrainingHut.Facing(q,true);
            for(int i=-1;i<=1;i++)
                world.Buildings.SetOccupied(spot.x+2*dx-i*dz,spot.z+2*dz+i*dx,0,0,true,4);
        }
        int arrivals=plot.Births;
        plot.Growth=30000;
        for(int i=0;i<6;i++)birth.Tick();
        Check(family.SealedHouse && plot.Births==arrivals && plot.Emerging.Count==0,"new child trapped on blocked plot");
        world.Buildings.SetOccupied(spot.x+2,spot.z,0,0,false);
        for(int i=0;i<6 && plot.Emerging.Count==0;i++)birth.Tick();
        var doorPath=new ReliefDoor(plot);
        Check(!family.SealedHouse && family.AlternativeDoor && (family.ApproachX,family.ApproachZ)!=front &&
            (plot.Walls.EntranceX,plot.Walls.EntranceZ)==(family.ApproachX,family.ApproachZ) &&
            (doorPath.OutX,doorPath.OutZ)==(1,0),"family and defenders did not use the same side exit");
        Check(plot.Emerging.Count>0,"house had no child");
        var child=plot.Emerging[0];
        for(int i=0;i<85 && child.BirthHouse!=null;i++)birth.Tick();
        Check(child.ArrivalCell==mark.z*world.Size+mark.x,"child ignored flag");
        Console.WriteLine("Homes: idle rest, held workers, ordered flags, release and birth passed.");
    }
}
