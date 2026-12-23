using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static (IslandSimulation game,Program.Field field,SimBoat boat,SimUnit[] party) Passage(
        bool flying=false,int count=2,bool drift=false,Tribe owner=Tribe.Blue)
    {
        // Keep the far bank clear of the compact map's Blue camp.
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Grand,8);
        var (game,field)=World(new ShoreRules(Roster(2,2),map:map));
        for(int t=0;t<90;t++)game.Tick();
        for(int z=6;z<=34;z++)
        for(int x=4;x<=52;x++)field.SetHeight(x,z,x<16 || x>35?80:0);
        game.SetViewer(owner);
        var crew=new[]{game.Leader}.Concat(game.MyPeople.Take(count-1)).ToArray();
        var hull=game.LaunchVehicle(drift ? (owner==Tribe.Blue?Tribe.Dakini:Tribe.Blue) : owner,
            flying?3:1,drift?19:flying?14:17,20);
        for(int i=0;i<crew.Length;i++)
        {
            var p=crew[i];
            p.Stop();(p.X,p.Z)=(13,19+i);
            Check(game.Orders.OrderBoard(p,hull),$"board {i} flying {flying} drift {drift}");
        }
        if(drift)Check(hull.Tribe!=owner,"changed colour before boarding");
        for(int i=0;i<180 && hull.Passengers.Count<count;i++)game.Tick();
        Check(hull.Passengers.Count==count && hull.Tribe==owner && crew.All(p=>p.Boat==hull) &&
            !hull.CanEmbark(owner==Tribe.Blue?Tribe.Dakini:Tribe.Blue),
            $"embarkation {count}, flying {flying} drift {drift}, aboard {hull.Passengers.Count}, hull {hull.X},{hull.Z}");
        return (game,field,hull,crew);
    }

    private static void SafeArrivals()
    {
        foreach(bool air in new[]{false,true})
        foreach(var seat in new[]{Tribe.Blue,Tribe.Dakini})
        {
            var (sim,field,hull,party)=Passage(air,air?2:5,true,seat);
            Check(sim.Orders.OrderBoatMove(hull,26,21),"steer captured hull");
            for(int t=0;t<19;t++)sim.Tick();
            Check(sim.Orders.OrderDisembark(hull,41,23),"walk ashore");
            for(int t=0;t<380;t++)
            {
                if(t==52 && !air)
                {
                    int bx=hull.BeachX,bz=hull.BeachZ;
                    for(int z=bz-2;z<=bz+2;z++)
                    for(int x=bx-1;x<=bx+1;x++)field.SetHeight(x,z,0);
                }
                bool aboard=party.All(p=>p.Boat==hull);
                sim.Tick();
                foreach(var p in party)
                    if(!p.IsAlive || p.IsDrowning)
                        throw new InvalidOperationException($"Lost {p.Role} {seat} at turn {t}, craft air={air} at {hull.X},{hull.Z}, stranded={hull.Stranded}, landing {hull.BeachX},{hull.BeachZ} rider {p.X},{p.Z} hp={p.Life} drowning={p.IsDrowning} airborne={p.IsAirborne} embarked={p.Boat==hull}");
                if(aboard && party.Any(p=>p.Boat==null))
                    Check(SquaredGap(hull.X,hull.Z,hull.BeachX,hull.BeachZ)<=2.01f &&
                        TerrainSurface.SpellAltitude(field,hull.BeachX,hull.BeachZ)>field.WaterHeight+1,"left too early");
            }
            foreach(var p in party)
                Check(p.Boat==null && !p.IsAirborne && SquaredGap(41,23,p.X,p.Z)<2,
                    $"missed inland order {air} at {p.X},{p.Z}, hull {hull.X},{hull.Z}, beach {hull.BeachX},{hull.BeachZ}");
        }
        foreach(bool air in new[]{false,true})
        {
            var (sim,field,hull,party)=Passage(air,2,false,Tribe.Dakini);
            Check(sim.Orders.OrderBoatMove(hull,25,20),"pilot to midwater");
            for(int t=0;t<160 && hull.Route!=null;t++)sim.Tick();
            ShoreOrder packet=default;
            sim.Orders.Submit=o=>{packet=o;return true;};
            Check(sim.Orders.OrderLeaveVehicle(hull,party[1]),"passenger request");
            hull.TakeHelm(party[1]);
            Check(!sim.Orders.Resolve(Tribe.Blue,packet) && sim.Orders.Resolve(Tribe.Dakini,packet),
                "only the owner can release a specific passenger");
            for(int t=0;t<200;t++)sim.Tick();
            Check(party[1].IsAlive && !party[1].IsDrowning && party[1].Boat==null && party[0].Boat==hull &&
                hull.Passengers.Count==1 && hull.Passengers[0].VehicleSeat==0,"wrong rider left after seat change");
            Check(sim.Orders.OrderReleaseCrew(hull,true) && sim.Orders.Resolve(Tribe.Dakini,packet),"unload everyone");
            for(int t=0;t<80;t++)sim.Tick();
            Check(party.All(p=>p.IsAlive && p.Boat==null && !p.IsDrowning),"remaining passenger drowned");
        }
        Console.WriteLine("Captured drifting boats and balloons, approached an edited beach, landed full crews, and released a named passenger after changing pilots.");
    }

    private static void ChangingCoast()
    {
        foreach(var change in new[]{"raised","flooded","basket"})
        {
            bool air=change=="basket";
            var (sim,field,hull,party)=Passage(air,air?2:5);
            Check(sim.Orders.OrderDisembark(hull,43,21),"start before shoreline edit");
            bool edited=false,returned=false;
            for(int t=0;t<300;t++)
            {
                if(change=="raised" && t==20)
                {
                    int last=hull.Route.Last();
                    for(int x=last%field.Size-1;x<=last%field.Size+1;x++)
                    for(int z=last/field.Size-2;z<=last/field.Size+2;z++)field.SetHeight(x,z,80);
                    edited=true;
                }
                else if(!edited && party.Any(p=>p.Boat==null && p.IsAirborne))
                {
                    // Land vanished during the short step from the deck.
                    for(int z=hull.BeachZ-1;z<=hull.BeachZ+1;z++)
                    for(int x=hull.BeachX-1;x<=hull.BeachX+1;x++)field.SetHeight(x,z,0);
                    edited=true;
                }
                sim.Tick();
                Check(party.All(p=>p.IsAlive && !p.IsDrowning),"unsafe exit during "+change);
                if(edited && change!="raised" && !returned && party.All(p=>p.Boat==hull))
                {
                    returned=true;
                    Check(sim.Orders.OrderDisembark(hull,47,21),"retry after rising water");
                }
            }
            Check(edited && (change=="raised" || returned) &&
                party.All(p=>p.Boat==null && !p.IsAirborne && SquaredGap(p.X,p.Z,returned?47:43,21)<2),
                $"failed to recover {change} at {hull.X},{hull.Z}, back aboard {returned}, remaining {hull.Passengers.Count}");
        }
        {
            var (sim,field,_,_)=Passage();
            var recruit=sim.MyPeople.First(p=>p.Boat==null && p.Role==UnitRole.Brave);
            recruit.Stop();(recruit.X,recruit.Z)=(7,20);
            var loose=sim.LaunchVehicle(Tribe.Dakini,1,19,20);
            Check(sim.Orders.OrderBoard(recruit,loose) && loose.Pickup==recruit,"summon a loose boat");
            for(int x=3;x<=11;x++)
            for(int z=16;z<=24;z++)
                if(Math.Max(Math.Abs(x-7),Math.Abs(z-20))>=2)field.SetHeight(x,z,0);
            for(int i=0;i<120;i++)sim.Tick();
            Check(recruit.IsAlive && recruit.Boat==null && recruit.BoardingBoat==null &&
                loose.Pickup==null && loose.Tribe==Tribe.Dakini,
                $"cut-off pickup at {loose.X},{loose.Z} by {loose.Tribe}, reserved {loose.Pickup!=null}, "+
                $"Brave at {recruit.X},{recruit.Z}, alive {recruit.IsAlive}, bound {recruit.BoardingBoat!=null}, riding {recruit.Boat!=null}");
        }
        Console.WriteLine("Replanned a raised berth, reboarded over submerged footing and released a cut-off boarding order.");
    }

    private static void OrdersOnDeck()
    {
        {
            var (game,_,hull,crew)=Passage(false,5);
            Check(game.IsLandDestination(40,20) && !game.IsLandDestination(29,20) &&
                game.Orders.OrderDisembark(hull,40,20),"whole boat to shore");
            foreach(var p in crew)
                Check(game.Orders.QueueAfterCurrent(p,new FollowerCommand(FollowerAction.Walk,45,26)),
                    "arrange second leg on foot");
            Check(hull.InlandX==40 && hull.InlandZ==20 && hull.Landing.Count==crew.Length,
                "second order replaced the crossing");
            bool reachedFirst=false,staggered=false;
            var exits=new System.Collections.Generic.HashSet<(int,int)>();
            for(int i=0;i<360;i++)
            {
                game.Tick();
                bool waiting=false,stepping=false;
                foreach(var p in crew)
                    if(game.TryLandingStep(p,0,out var exit))
                    {
                        exits.Add((exit.x,exit.z));
                        waiting|=exit.phase==0;
                        stepping|=exit.phase>0;
                    }
                staggered|=waiting && stepping;
                reachedFirst|=crew.Any(p=>p.Boat==null && !p.IsAirborne && SquaredGap(p.X,p.Z,40,20)<1);
            }
            Check(staggered && exits.Count==3,"full crew should stagger over three open landing cells");
            Check(reachedFirst && crew.All(p=>p.IsAlive && p.Boat==null && SquaredGap(p.X,p.Z,45,26)<2),
                "crew missed the second leg");
        }
        foreach(bool air in new[]{false,true})
        {
            foreach(bool auto in new[]{false,true})
            {
                var (sim,_,boat,people)=Passage(air,2,false,Tribe.Dakini);
                sim.Orders.SetAllSpellCharging(false,false);
                sim.GrantHeadShot(3);
                int flashes=0;
                sim.LightningStarted+=_=>flashes++;
                Check(sim.Orders.ApproachSpell(3,39,23,auto) && boat.Route!=null,"approach on deck");
                sim.SetViewer(Tribe.Blue);
                for(int t=0;t<220;t++)sim.Tick();
                sim.SetViewer(Tribe.Dakini);
                Check(boat.Route==null && boat.X>19 && boat.X<39 && people.All(p=>p.Boat==boat) &&
                    flashes==(auto?1:0) && sim.HeadShots(3)==(auto?0:1) && !sim.ApproachingSpell,
                    $"cast from {boat.X},{boat.Z} air={air} auto={auto} charges {sim.HeadShots(3)} flashed {flashes}");
                if(!auto)
                {
                    Check(sim.Orders.ApproachSpell(3,6,22,true) && sim.Orders.OrderBoatMove(boat,22,22),"change helm");
                    for(int t=0;t<200;t++)sim.Tick();
                    Check(!sim.ApproachingSpell && boat.X==22 && boat.Z==22 && flashes==0,"explicit steering lost to older spell");
                }
            }
            var (game,field,ship,party)=Passage(air);
            var advance=new FollowerCommand(FollowerAction.Advance,46,23);
            foreach(var p in party)Check(game.Orders.IssueCommandList(p,new[]{advance}),"attack move from a vessel");
            Check(ship.Landing.Count==2,"last rider replaced earlier land orders");
            for(int t=0;t<20;t++)game.Tick();
            Check(party.All(p=>p.Advancing && p.Boat==ship),"advance cleared during crossing");
            for(int t=0;t<440;t++)game.Tick();
            Check(party.All(p=>p.Boat==null && p.IsAlive && !p.IsDrowning && !p.Advancing &&
                SquaredGap(p.X,p.Z,46,23)<2),$"ashore on advance {air}, positions {party[0].X}, {party[1].X}");
            var (fight,_,carrier,group)=Passage(air);
            fight.SetViewer(Tribe.Dakini);
            var sentry=fight.MyPeople.First(p=>p.Role==UnitRole.Brave && !p.IsInsideHut);
            Check(fight.Orders.HoldGround(sentry),"hold beach defender");
            (sentry.X,sentry.Z)=(41,25);
            fight.SetViewer(Tribe.Blue);
            if(air)advance=new FollowerCommand(FollowerAction.Advance,40,22);
            foreach(var p in group)Check(fight.Orders.IssueCommandList(p,new[]{advance}),"approach guarded beach");
            bool fought=false;
            for(int i=0;i<300 && !fought;i++)
            {
                fight.Tick();
                fought=group.Any(p=>p.InCombat && p.Boat==null && p.AttackTarget==sentry);
            }
            Check(fought && carrier.Passengers.Count==0,"ignored sentry after landing from "+(air?"balloon":"boat"));
        }
        Console.WriteLine("Deck casting, steering changes, queued walks and attack-moves onto both empty and defended beaches passed.");
    }
}
