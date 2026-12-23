using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            private ShoreMap design=>sim.Shores.Map;
            private bool Naval=>useShips || design.SeaTotems || design.Layout==ShoreLayout.Rift;
            private bool IsSeparated=>Naval || design.Layout==ShoreLayout.Straits;
            private GridRoutes.Reach roads,reverseRoads;
            private bool bridging,useShips;
            private int bridgeTries,bridgeSince,bridgeSide=-1;
            private int nextCrossing,nextHarbour,airliftUntil;
            private SimBoat transport;
            private int muster,firstShip,shrineTried,angelShort,volcanoShort;
            private readonly System.Collections.Generic.List<SimBoat> flotilla=new(5);
            private bool pilgrims;
            // A big convoy can keep getting recalled before the last
            // boat is ready. Launch the first ship promptly. Hard and
            // Brutal keep sending single crews to sustain pressure.
            // A balloon only carries its pilot and one passenger. Once
            // established, send a pair even at the higher difficulties.
            private int ConvoySize=>Raids==0 || population<20 ? 1 :
                (skill==2 || skill==1 && Raids>1) && (flotilla.Count==0 || !flotilla[0].IsBalloon) ? 1 : 2;

            // Districts guide long-distance planning only. Before dispatch,
            // a real ground route (including bridges) takes precedence.
            private int Sector(float x,float z)
            {
                if(design.Layout==ShoreLayout.Rift)return x<design.Centre ? 0 : 1;
                if(!design.SeaTotems && !useShips)return 0;
                float dx=x-design.Centre,dz=z-design.Centre;
                if(design.Totems && design.SeaTotems)
                {
                    var a=design.Shrine(13);
                    var b=design.Shrine(16);
                    float range=Math.Max(7,design.Radius*.15f);
                    if(sim.CellDistance(x,z,a.x,a.z)<=range*range)return -1;
                    if(sim.CellDistance(x,z,b.x,b.z)<=range*range)return -2;
                }
                int index=0;
                float best=float.MaxValue;
                for(int i=0;i<design.Capacity;i++)
                {
                    var bay=design.Offset(i);
                    float d=(dx-bay.x)*(dx-bay.x)+(dz-bay.z)*(dz-bay.z);
                    if(d<best){index=i;best=d;}
                }
                return design.Island(index);
            }

            private bool OnBank(SimUnit p,(int x,int z) point) => !Naval ||
                Sector(p.X,p.Z)==Sector(point.x,point.z);

            private (int x,int z) RaidGoal(Tribe tribe)
            {
                var camp=design.Camp(sim.Shores[tribe].Start);
                if(turn<1800 && !Naval && design.Layout!=ShoreLayout.Straits && design.Layout!=ShoreLayout.Highlands)return camp;
                foreach(var site in sim.dwellings)
                    if(site.Tribe==tribe && site.Complete && !site.IsGuardPost && !site.Dismantling)
                    {
                        // A visible settlement may have been rebuilt on another island.
                        if(Naval && sim.CellDistance(site.X,site.Z,camp.x,camp.z)>24*24)
                            return (site.Construction.ApproachX,site.Construction.ApproachZ);
                        return camp;
                    }
                // A tribe can outlive its last roof. Land near an actual
                // survivor rather than repeatedly invading an empty shore.
                // On island maps a Shaman can draw every boat back to an
                // empty camp. Prefer a visible survivor after the first
                // raid. A failed bridge on Straits may also trigger boats,
                // but there the landing approach still matters.
                SimUnit target=null,returning=null;
                float closest=float.MaxValue;
                foreach(var p in others)
                {
                    if(p.Tribe!=tribe || p.IsGhost || !VisibleEnemy(p) || p.IsAirborne || p.Boat!=null)continue;
                    if(design.SeaTotems && Raids>0 && p.Role==UnitRole.Shaman){returning=p;continue;}
                    float d=sim.CellDistance(p.X,p.Z,home.x,home.z);
                    if(!OnBank(p,home))d+=100000;
                    if(d<closest){closest=d;target=p;}
                }
                target??=returning;
                if(target==null)return camp;
                int x=GridRoutes.Nearest(target.X,design.Size),z=GridRoutes.Nearest(target.Z,design.Size);
                sim.world.Buildings.Redirect(ref x,ref z);
                return sim.TryMoveCell(ref x,ref z)?(x,z):camp;
            }

            private void CancelLostRoute(SimUnit p)
            {
                if(Naval && p.IsWaitingForRoute && Usable(p) && p.BoardingBoat==null && p.HutOrder==null &&
                    !OnBank(p,(p.GoalX,p.GoalZ)) && !sim.CanReachCell(p,p.GoalX,p.GoalZ))
                    sim.OrderStop(p);
            }

            private bool InPort(SimBoat ship)
            {
                if(sim.CellDistance(ship.X,ship.Z,home.x,home.z)<400)return true;
                foreach(var site in sim.dwellings)
                    if(site.Tribe==seat && site.Complete && (ship.IsBalloon ? site.IsBalloonHut : site.IsBoatyard) && InTown(site) &&
                        sim.CellDistance(site.X,site.Z,ship.X,ship.Z)<81)return true;
                return false;
            }

            private void ReturnToSea(SimUnit p)
            {
                if(OnBank(p,home) || !Free(p))return;
                FindFerry(p);
            }

            // Terrain edits can trap a seaworthy hull in a lake. Use the
            // ordinary release order or head for a beach in the same water.
            // Leave the crew time ashore before looking at this hull again.
            private readonly System.Collections.Generic.List<(SimBoat boat,int until)> cutOff=new();

            private bool ReturnHome(SimBoat boat)
            {
                if(LandNear(boat,home))return true;
                if(boat.IsBalloon)return false;
                if(!sim.OrderReleaseCrew(boat,true))
                {
                    if(sim.SearchWater(boat,null,out int shore)==null ||
                        !sim.OrderDisembark(boat,shore%design.Size,shore/design.Size))return false;
                }
                cutOff.Add((boat,turn+120*TicksPerSecond));
                return true;
            }

            private bool AwaitingPassage(SimBoat ferry)
            {
                for(int i=cutOff.Count-1;i>=0;i--)
                {
                    var (boat,until)=cutOff[i];
                    if(boat.Gone || turn>=until)cutOff.RemoveAt(i);
                    else if(boat==ferry)return true;
                }
                return false;
            }

            private void FindFerry(SimUnit p)
            {
                SimBoat ferry=null;
                float nearest=48*48;
                foreach(var boat in sim.boats)
                {
                    if(boat.Route!=null || boat.Landing.Count>0 || boat.IsThrown ||
                       boat.Gone || boat==tender && p!=leader || !boat.CanEmbark(seat) || InPort(boat) || AwaitingPassage(boat))continue;
                    float d=sim.CellDistance(p.X,p.Z,boat.X,boat.Z);
                    if(d<nearest && sim.BoardingBeach(p,boat,out _,out _)){nearest=d;ferry=boat;}
                }
                if(ferry!=null)sim.OrderBoard(p,ferry);
            }

            private void RecallDefenders()
            {
                // A raid on our camp suspends new expeditions. Passengers
                // already at sea still need an order to reach the fighting.
                if(!(Naval || AirFront) || turn<nextCrossing)return;
                nextCrossing=turn+32;
                FinishPickup();
                foreach(var boat in sim.boats)
                {
                    if(boat==tender || !Stocked(boat) || boat.Route!=null || turn-boat.TravelStart<120)continue;
                    if(StillPrayingAshore(boat) || !ReturnHome(boat))continue;
                    flotilla.Remove(boat);
                    if(transport==boat)transport=null;
                }
            }

            private bool StillPrayingAshore(SimBoat boat)
            {
                if(boat.IsBalloon || !praying || !design.SeaTotems)return false;
                foreach(var p in ours)
                    if(sim.ShrineOrder(p)!=null && sim.CellDistance(boat.X,boat.Z,p.X,p.Z)<48*48 &&
                        sim.BoardingBeach(p,boat,out _,out _))return true;
                return false;
            }

            private void DispatchReturnees((int x,int z) target)
            {
                foreach(var boat in sim.boats)
                {
                    if(boat==tender || !Stocked(boat) || boat.Route!=null || turn-boat.TravelStart<120)continue;
                    if(InPort(boat) && (AirFront || homes>0 && population>2))continue;
                    if(boat.Passengers.Count<boat.Capacity)
                    {
                        // A passenger can come back to the ferry before
                        // the worshippers. Wait until they leave the altar.
                        if(StillPrayingAshore(boat))continue;
                        // The outbound voyage can be several minutes old by
                        // the time a ritual ends. Still wait for walkers.
                        bool Coming(SimUnit p)=>p.BoardingBoat==boat &&
                            (p.IsMoving || turn-boat.TravelStart<480);
                        bool coming=Coming(leader);
                        foreach(var p in ours)if(Coming(p)){coming=true;break;}
                        if(coming)continue;
                    }
                    if(!LandNear(boat,target))ReturnHome(boat);
                }
            }

            // The exact target may have sunk or been built over.
            private bool LandNear(SimBoat boat,(int x,int z) p)
            {
                for(int r=0;r<=9;r+=3)
                for(int i=0;i<(r==0?1:4);i++)
                {
                    int x=GridRoutes.Wrap(p.x+(i==0?r:i==1?-r:0),design.Size);
                    int z=GridRoutes.Wrap(p.z+(i==2?r:i==3?-r:0),design.Size);
                    if(sim.world.Buildings.Contains(x,z) || !sim.TryMoveCell(ref x,ref z))continue;
                    if(sim.OrderDisembark(boat,x,z))return true;
                }
                return false;
            }

            private bool RoadTo((int x,int z) p) =>
                (roads??=new GridRoutes.Reach(sim.world)).From(home.x,home.z,p.x,p.z);

            // A tribe can survive on the Highlands shelf after losing
            // its village. Reserve a bridge and approach a real foothold.
            // Search backwards from the high ground so a drop that only
            // permits travel downhill never counts as a way up.
            private void ApproachMesa()
            {
                if(turn<nextCrossing)return;
                nextCrossing=turn+48;
                bridging=false;
                if(turn<450 || !Usable(leader) || sim.IsShamanCasting || sim.bridge!=null)return;
                var (x,z)=design.Mesa;
                int edge=design.MesaRadius;
                bool stranded=false;
                foreach(var p in others)
                {
                    if(!VisibleEnemy(p) || p.IsAirborne || p.Boat!=null ||
                        sim.CellDistance(p.X,p.Z,x,z)>(edge+1)*(edge+1))continue;
                    if(GridRoutes.WalkHeight(sim.world,GridRoutes.Nearest(p.X,design.Size),
                            GridRoutes.Nearest(p.Z,design.Size))<540)continue;
                    stranded=true;
                    break;
                }
                if(!stranded)return;
                int face=bridgeTries%4;
                int dx=face==1?1:face==3?-1:0,dz=face==0?1:face==2?-1:0;
                int sx=x+dx*(edge+4),sz=z+dz*(edge+4);
                if((reverseRoads??=new GridRoutes.Reach(sim.world,reverse:true)).From(x,z,sx,sz))return;
                if(sim.world.Buildings.Contains(sx,sz)){bridgeTries++;return;}
                bridging=true;
                if(sim.LandBridgeCharges==0)ChargeOnly(12);
                if(sim.CellDistance(leader.X,leader.Z,sx,sz)>.25f)
                {
                    if(!leader.KeepsDestination(sx,sz) && !sim.OrderMove(leader,sx,sz))bridgeTries++;
                    else if(leader.IsWaitingForRoute && !sim.CanReachCell(leader,sx,sz))bridgeTries++;
                    return;
                }
                if(sim.LandBridgeCharges==0)return;
                bridgeTries++;
                if(Attempt(12,sx-dx*8,sz-dz*8))nextCrossing=turn+120;
            }

            private void PlanCrossing()
            {
                if(design.Layout==ShoreLayout.Highlands){ApproachMesa();return;}
                if(!IsSeparated || turn<nextCrossing)return;
                nextCrossing=turn+32;
                bridging=false;
                if(!Rival(opponent))opponent=FindOpponent();
                if(opponent==Tribe.Neutral)return;
                int destination=sim.Shores[opponent].Start;
                var target=RaidGoal(opponent);
                if(Naval)
                {
                    CollectSurvivors();
                    DispatchReturnees(target);
                    if(design.SeaTotems)PrayOnIsland();
                    if(RoadTo(target))
                    {
                        foreach(var boat in sim.boats)
                            if(boat!=tender && Stocked(boat) && InPort(boat) && boat.Route==null)LandNear(boat,target);
                        return;
                    }
                    if(turn>=nextRaid)Ferry(target);
                    return;
                }
                if(RoadTo(target)){bridgeSide=-1;return;}

                // Open our own strait first, then walk across the hub to
                // connect an opponent who has not built their own bridge.
                // Re-evaluate the route after damage, a death or a rival cast.
                bool outbound=!RoadTo(design.Shrine(home.x<design.Centre?13:16));
                if(!outbound && turn<nextRaid || turn<300 || !Usable(leader) ||
                   leader.AttackTarget!=null && sim.DistanceSquared(leader,leader.AttackTarget)<16 || sim.IsShamanCasting || sim.bridge!=null)return;
                int side=outbound?campSlot:destination;
                if(bridgeSide!=side)
                {
                    bridgeSide=side;
                    bridgeTries=0;
                    bridgeSince=turn;
                }
                // Terrain damage can strand a bridge on a sheer drop.
                // Stop spending mana on an impassable crossing.
                if(bridgeTries>=3 || turn-bridgeSince>6400)
                {
                    useShips=true;
                    nextPlan=turn;
                    return;
                }
                var delta=design.Offset(side);
                float x=design.Centre+delta.x*.48f,z=design.Centre+delta.z*.48f;
                float step=(outbound?3.95f:-3.95f)/design.Radius;
                float dx=delta.x*step,dz=delta.z*step;
                int sx=GridRoutes.Nearest(x+dx,design.Size),sz=GridRoutes.Nearest(z+dz,design.Size);
                bridging=true;
                if(sim.CellDistance(leader.X,leader.Z,sx,sz)>1.1f)
                {
                    if(!leader.KeepsDestination(sx,sz) && sim.CanReachCell(leader,sx,sz))sim.OrderMove(leader,sx,sz);
                    return;
                }
                if(sim.LandBridgeCharges==0)return;
                float tx=x-dx,tz=z-dz;
                float span=(float)Math.Sqrt(sim.CellDistance(leader.X,leader.Z,tx,tz));
                float ratio=Math.Min(1,(sim.LandBridgeRange-.01f)/Math.Max(.01f,span));
                if(Attempt(12,leader.X+ratio*(tx-leader.X),leader.Z+ratio*(tz-leader.Z)))
                {
                    bridgeTries++;
                    nextCrossing=turn+92;
                    if(outbound)nextPrayer=Math.Min(nextPrayer,nextCrossing);
                }
            }

            // A mature village can sustain a land column and still
            // send a pilot and a specialist over the fighting.
            private int nextFlight;
            private bool AirFront=>Brutal && !Naval && turn>=20*60*TicksPerSecond && Raids>=7;
            private bool ReserveAir=>AirFront && population>=30 && townBraves>=12 &&
                Rival(opponent) && seen[(int)opponent].Houses>0;

            private void StaffBalloonHut(DwellingSite hut)
            {
                if(!ReserveAir || hut.Occupants.Count>=2)return;
                int flying=0;
                foreach(var craft in sim.boats)
                {
                    if(!craft.IsBalloon || craft.Tribe!=seat || craft.Gone ||
                        craft.Life<=0 || craft.Passengers.Count==0)continue;
                    if(++flying>=3)return;
                }
                var pilot=FindWorker(hut.Construction.ApproachX,hut.Construction.ApproachZ,outerBeach:true);
                if(pilot!=null)sim.OrderEnterDwelling(pilot,hut);
            }

            private bool AwaitPassenger(SimBoat ship)
            {
                if(ship.Passengers.Count>=ship.Capacity)return false;
                bool Board(SimUnit p)=>Free(p) && !p.IsInsideHut &&
                    sim.CellDistance(p.X,p.Z,ship.X,ship.Z)<=225 && sim.OrderBoard(p,ship);
                if(leader.BoardingBoat==ship)return true;
                foreach(var p in ours)if(p.BoardingBoat==ship)return true;
                if(!sim.IsShamanCasting && Board(leader))return true;
                foreach(var p in ours)if(p.Role==UnitRole.Preacher && Board(p))return true;
                return false;
            }

            // Taking a drifting balloon or inheriting a seat does not
            // give a land-only player a standing airlift plan.
            private void ReturnIdleBalloons()
            {
                foreach(var ship in sim.boats)
                    if(ship.IsBalloon && Stocked(ship) && ship.Route==null && turn-ship.TravelStart>=120)
                        ReturnHome(ship);
            }

            private void FlyPastFront()
            {
                if(turn<nextFlight || !Rival(opponent))return;
                nextFlight=turn+36;
                // Losing a pilot or a landing tile can cancel a flight
                // over the channel. Recover those riders as we do at sea.
                var camp=RaidGoal(opponent);
                DispatchReturnees(camp);
                foreach(var ship in sim.boats)
                {
                    if(!ship.IsBalloon || !Stocked(ship) || ship.Route!=null || !InPort(ship))continue;
                    // Give a rider already walking to the basket ten more
                    // seconds to arrive. A lone pilot can return to work.
                    int waiting=turn-ship.TravelStart;
                    if(waiting<60*TicksPerSecond && AwaitPassenger(ship))continue;
                    if(ship.Passengers.Count<2)
                    {
                        if(waiting<50*TicksPerSecond)continue;
                        ReturnHome(ship);
                        continue;
                    }
                    // Only take the side entrance if it still connects
                    // to the target after any changes to the terrain.
                    var flank=design.Camp(sim.Shores[opponent].Start,6,-6);
                    if(sim.CellDistance(flank.x,flank.z,camp.x,camp.z)<196 &&
                        !sim.world.Buildings.Contains(flank.x,flank.z) &&
                        (roads??=new GridRoutes.Reach(sim.world)).From(flank.x,flank.z,camp.x,camp.z) &&
                        sim.OrderDisembark(ship,flank.x,flank.z))continue;
                    if(!LandNear(ship,camp))ReturnHome(ship);
                }
            }

            private bool SupplyRoute(DwellingSite yard,(int x,int z)? camp=null)
            {
                var hut=yard.Construction;
                if(GridRoutes.WalkHeight(sim.world,hut.ApproachX,hut.ApproachZ)<=sim.world.WaterHeight+1)return false;
                // A hillside can still admit workers through a one-way drop
                // after a battle. Shipwrights need to go back out for timber.
                return !yard.IsBoatyard || RoundTrip(camp??home,hut.ApproachX,hut.ApproachZ);
            }

            private bool RoundTrip((int x,int z) camp,int x,int z)
            {
                return (roads??=new GridRoutes.Reach(sim.world)).From(camp.x,camp.z,x,z) &&
                    (reverseRoads??=new GridRoutes.Reach(sim.world,reverse:true)).From(camp.x,camp.z,x,z);
            }

            // Leave room for two work crews to carry timber to the
            // waterfront. A school and a dock facing each other with
            // only a single shared threshold can trap the shipwrights.
            private bool SharedDoor(int x,int z,int plan=13)
            {
                foreach(var other in sim.dwellings)
                    if(!other.IsGuardPost && (plan==13 || other.IsBoatyard) &&
                       other.Construction.ApproachX==x && other.Construction.ApproachZ==z)return true;
                return false;
            }

            private DwellingSite FindBalloonSite()
            {
                for(int r=5;r<=15;r++)
                for(int u=-r;u<=r;u++)
                for(int side=0;side<4;side++)
                {
                    if(side>=2 && Math.Abs(u)==r)continue;
                    var (dx,dz)=side switch { 0=>(-r,u),1=>(r,u),2=>(u,-r),_=>(u,r) };
                    var p=design.Camp(campSlot,dx,dz);
                    for(int face=0;face<4;face++)
                    {
                        if(sim.AssessSettlementPlan(seat,15,p.x,p.z,face).BlockedCells!=0)continue;
                        var approach=TrainingHut.PlanApproach(15,face);
                        int x=GridRoutes.Wrap(p.x+approach.x,design.Size),z=GridRoutes.Wrap(p.z+approach.z,design.Size);
                        if(SharedDoor(x,z,15) || !RoadTo((x,z)) || FindWorker(x,z,outerBeach:true)==null)continue;
                        var hut=sim.PlaceSettlementPlan(seat,15,p.x,p.z,face,preserveVillageAccess:!Relocated);
                        if(hut!=null)return hut;
                    }
                }
                return null;
            }

            private DwellingSite PlanHarbour()
            {
                for(int row=-10;row>=-13;row--)
                for(int i=0;i<=14;i++)
                {
                    int side=(i+1)/2*(i%2==0?1:-1);
                    var p=design.Camp(campSlot,side,row);
                    var door=design.Camp(campSlot,side,row+2);
                    if(!RoundTrip(home,door.x,door.z) || SharedDoor(door.x,door.z))continue;
                    var yard=sim.PlaceSettlementPlan(seat,13,p.x,p.z,design.Seaward(campSlot),preserveVillageAccess:!Relocated);
                    if(yard!=null)return yard;
                }
                // A damaged coast or another foundation can close the starting
                // beach. Survey the rest of the island before giving up.
                const int radius=22;
                for(int r=6;r<=radius;r++)
                for(int u=-r;u<=r;u++)
                for(int side=0;side<4;side++)
                {
                    if(r*r+u*u>radius*radius || side>=2 && Math.Abs(u)==r)continue;
                    var (dx,dz)=side switch { 0=>(-r,u),1=>(r,u),2=>(u,-r),_=>(u,r) };
                    int x=GridRoutes.Wrap(home.x+dx,design.Size),z=GridRoutes.Wrap(home.z+dz,design.Size);
                    if(!TrainingHutPlacement.NearBeach(sim.world,x,z))continue;
                    for(int face=0;face<4;face++)
                    {
                        var approach=TrainingHut.PlanApproach(13,face);
                        int ax=GridRoutes.Wrap(x+approach.x,design.Size),az=GridRoutes.Wrap(z+approach.z,design.Size);
                        if(!RoundTrip(home,ax,az) || SharedDoor(ax,az))continue;
                        var yard=sim.PlaceSettlementPlan(seat,13,x,z,face,preserveVillageAccess:!Relocated);
                        if(yard!=null)return yard;
                    }
                }
                return null;
            }

            private bool Stocked(SimBoat boat) => boat.Tribe==seat && !boat.Gone &&
                boat.Life>0 && !boat.IsThrown && !boat.Stranded && boat.Passengers.Count>0 && boat.Landing.Count==0;

            private void StaffHarbour(DwellingSite yard)
            {
                int crew=Brutal && townBraves>=6 ? 2 : 1;
                if(yard.Occupants.Count>=crew || townBraves<4 || !SupplyRoute(yard))return;
                if(yard.IsBoatyard && turn<airliftUntil ||
                    yard.IsBalloonHut && turn>=airliftUntil && schools[13]>0)return;
                if(!Rival(opponent))opponent=FindOpponent();
                if(opponent==Tribe.Neutral || !NeedsPickup() && RoadTo(RaidGoal(opponent)))return;
                foreach(var boat in sim.boats)if(AvailableAtPort(boat))return;
                var p=FindWorker(yard.Construction.ApproachX,yard.Construction.ApproachZ,outerBeach:true);
                if(p!=null)sim.OrderEnterDwelling(p,yard);
            }

            private (int x,int z) PrayerGoal()
            {
                int first=home.x<design.Centre?13:16;
                if(!AvailableTotem(first==13?sim.AngelHead:sim.VolcanoHead))first=29-first;
                return design.Shrine(first);
            }

            // Below the minimum the altar loses progress. Wait for
            // stragglers or allied worshippers, then reclaim the boat.
            private bool RecallPrayer(StoneHead head,ref int since)
            {
                if(head.Depleted || head.Contested || head.Worshippers>=head.RequiredWorshippers ||
                    head.Attending(seat)==0)
                {
                    since=0;
                    return false;
                }
                if(since==0)since=turn;
                return turn-since>=30*TicksPerSecond;
            }

            private void PrayOnIsland()
            {
                if(!design.Totems || sim.AngelHead.Depleted && sim.VolcanoHead.Depleted)return;
                bool leaveAngel=RecallPrayer(sim.AngelHead,ref angelShort);
                bool leaveVolcano=RecallPrayer(sim.VolcanoHead,ref volcanoShort);
                foreach(var p in ours)
                {
                    if(p.Role!=UnitRole.Brave || !Usable(p) || p.BoardingBoat!=null)continue;
                    int shore=Sector(p.X,p.Z);
                    if(shore>=0)continue;
                    var head=shore==-1?sim.AngelHead:sim.VolcanoHead;
                    if(!AvailableTotem(head))continue;
                    if(shore==-1?leaveAngel:leaveVolcano)
                    {
                        if(head.HasOrder(p) && !p.HasAttackOrder)FindFerry(p);
                    }
                    else if(Free(p))sim.OrderWorship(p,shore==-1?WorshipSite.Angel:WorshipSite.Volcano);
                }
            }

            private bool AvailableAtPort(SimBoat boat)=>boat!=tender &&
                (boat.IsBalloon || turn>=airliftUntil) && Stocked(boat) && InPort(boat) && !flotilla.Contains(boat);

            // Change beaches after repeated raids so defenders can't camp
            // at one landing point. Only Brutal also speeds up reinforcements.
            private bool LongCrossing=>Brutal && Naval && Raids>=6 && turn>=20*60*TicksPerSecond;
            private bool VaryLanding=>Brutal ? LongCrossing :
                Naval && skill>=1 && Raids>=8 && turn>=(skill==2 ? 25 : 35)*60*TicksPerSecond;

            private bool FlankLanding(SimBoat boat,(int x,int z) goal)
            {
                if(!VaryLanding || boat.IsBalloon || Raids%3==0)return false;
                float dx=GridRoutes.Delta(home.x,goal.x,design.Size);
                float dz=GridRoutes.Delta(home.z,goal.z,design.Size);
                float offset=(Raids%3==1 ? 12 : -12)/Math.Max(1,(float)Math.Sqrt(dx*dx+dz*dz));
                int x=GridRoutes.Nearest(goal.x+dz*offset,design.Size);
                int z=GridRoutes.Nearest(goal.z-dx*offset,design.Size);
                // A dry tile can be on another island or behind a
                // one-way cliff. Check the walk towards the town.
                return sim.TryMoveCell(ref x,ref z) && !sim.world.Buildings.Contains(x,z) &&
                    (roads??=new GridRoutes.Reach(sim.world)).From(x,z,goal.x,goal.z) &&
                    sim.OrderDisembark(boat,x,z);
            }

            private bool SendFleet((int x,int z) goal)
            {
                if(flotilla.Count==0 || flotilla.Count<ConvoySize && turn-firstShip<240+480*(ConvoySize-1))return false;
                bool sent=false,blocked=false;
                foreach(var boat in flotilla)
                {
                    if(FlankLanding(boat,goal) || LandNear(boat,goal)){sent=true;continue;}
                    // Terrain spells can leave a perfectly usable Boat Hut
                    // on a pond. Bring back its crew and try the air route.
                    blocked|=!boat.IsBalloon;
                    ReturnHome(boat);
                }
                if(blocked && !sent)
                {
                    airliftUntil=turn+6*60*TicksPerSecond;
                    nextPlan=turn;
                }
                flotilla.Clear();
                if(sent)Launched(bySea:true);
                else nextRaid=turn+240;
                // A convoy can depart while the next boat is still returning
                // to the dock. Loading is suspended until the next raid.
                // Give that crew its boarding window when orders resume.
                if(transport!=null && transport.Passengers.Count<transport.Capacity)muster+=nextRaid-turn;
                return true;
            }

            private void Ferry((int x,int z) goal)
            {
                for(int i=flotilla.Count-1;i>=0;i--)
                    if(!Stocked(flotilla[i]))flotilla.RemoveAt(i);
                if(SendFleet(goal))return;
                if(transport==null || !Stocked(transport))
                {
                    transport=null;
                    // A full ship waiting off the dock is still in port.
                    // Its spaces are already counted in this convoy.
                    foreach(var boat in sim.boats)
                        if(AvailableAtPort(boat)){transport=boat;break;}
                    muster=turn;
                    pilgrims=design.Totems && transport!=null && !transport.IsBalloon && design.SeaTotems && Raids>=1 &&
                        shrineTried==0 && townBraves>=7 && (AvailableTotem(sim.AngelHead) || AvailableTotem(sim.VolcanoHead));
                }
                if(transport==null || transport.Route!=null)return;
                var vessel=transport;
                // The launch sails out to clear the dock. Sail back to the
                // loading berth so the crew can board through the hut door.
                foreach(var yard in sim.dwellings)
                {
                    if(yard.Tribe!=seat || !InTown(yard) || !yard.Complete)continue;
                    if(vessel.IsBalloon)
                    {
                        if(!yard.IsBalloonHut)continue;
                        var door=yard.Construction;
                        if(turn-muster<180 && sim.CellDistance(vessel.X,vessel.Z,door.ApproachX,door.ApproachZ)>1 &&
                            sim.OrderBoatMove(vessel,door.ApproachX,door.ApproachZ))return;
                        break;
                    }
                    if(!yard.IsBoatyard || !SupplyRoute(yard))continue;
                    if(sim.AtBoatBerth(vessel,yard))break;
                    int x=2*yard.X-yard.Construction.ApproachX,z=2*yard.Z-yard.Construction.ApproachZ;
                    if(turn-muster<180 && sim.OrderBoatMove(vessel,x,z))return;
                    break;
                }
                int waiting=leader.BoardingBoat==vessel ? 1 : 0;
                bool hasPriest=vessel.Passengers.Exists(p=>p.Role==UnitRole.Preacher);
                foreach(var p in ours)
                {
                    if(p.BoardingBoat!=vessel)continue;
                    waiting++;
                    if(p.Role==UnitRole.Preacher)hasPriest=true;
                }
                int seats=vessel.Capacity-vessel.Passengers.Count-waiting;
                bool Board(SimUnit p)
                {
                    if(!Free(p) || p.InGuardTower || sim.CellDistance(p.X,p.Z,home.x,home.z)>484)return false;
                    if(p.IsInsideHut && !sim.ReleaseSettlementOccupant(p.Residence,p))return false;
                    return sim.OrderBoard(p,vessel);
                }
                if(turn-muster<300)
                {
                    int reserve=Brutal ? Math.Min(9,HomeCrew) : pilgrims ? 3 : 5;
                    if(!pilgrims && seats>0 && !sim.IsShamanCasting && Board(leader)){seats--;waiting++;}
                    // Reserve one seat for a Priest, counting anyone already
                    // on the way to the dock. Extra Priests can fill gaps
                    // after the escort and before spare workers.
                    for(int pass=pilgrims ? 3 : skill>0 ? 0 : 1;pass<4 && seats>0;pass++)
                    {
                        foreach(var p in ours)
                        {
                            if(p.Role==UnitRole.Spy && (pilgrims || skill<2 || p.SabotageTarget!=null))continue;
                            int priority=p.Role==UnitRole.Brave ? 3 :
                                skill>0 && p.Role==UnitRole.Preacher ? hasPriest ? 2 : 0 : 1;
                            if(priority!=pass || pass==3 && townBraves<=reserve || !Board(p))continue;
                            if(p.Role==UnitRole.Spy && p.DisplayTribe!=opponent)sim.OrderDisguise(p,opponent);
                            if(p.Role==UnitRole.Preacher)hasPriest=true;
                            if(pass==3)townBraves--;
                            waiting++;
                            if(--seats==0)break;
                        }
                    }
                }
                if(turn-muster<450 && (waiting>0 || vessel.Passengers.Count<2))return;
                transport=null;
                if(pilgrims)
                {
                    shrineTried=turn;
                    if(vessel.Passengers.Count>=3 && LandNear(vessel,PrayerGoal()))
                    {
                        nextRaid=turn+320;
                        return;
                    }
                }
                if(flotilla.Count==0)firstShip=turn;
                flotilla.Add(vessel);
                if(!SendFleet(goal))
                {
                    var p=design.Camp(campSlot,flotilla.Count==1?-2:2,-16);
                    sim.OrderBoatMove(vessel,p.x,p.z);
                }
            }
        }
    }
}
