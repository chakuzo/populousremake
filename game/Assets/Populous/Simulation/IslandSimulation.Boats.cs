using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class SimBoat
    {
        internal Tribe Tribe { get; private set; }
        internal readonly int Model;
        internal bool IsBalloon => Model >= 3;
        internal int Capacity => IsBalloon ? 2 : 5;
        internal bool CanEmbark(Tribe tribe) => Life>0 && !Stranded && Passengers.Count<Capacity && (Passengers.Count==0 || Tribe==tribe);
        internal void Embark(SimUnit person)
        {
            if (Passengers.Count==0) Tribe=person.Tribe;
            if (Passengers.Count>0) Passengers[0].VehicleSeat=0;
            int seat=0;
            while (seat<Passengers.Count && Passengers[seat].VehicleSeat==seat) seat++;
            person.VehicleSeat=seat;
            Passengers.Insert(seat,person);
        }
        internal void TakeHelm(SimUnit person)
        {
            int seat=Passengers.IndexOf(person);
            if (seat<=0) return;
            Passengers[0].VehicleSeat=person.VehicleSeat;
            person.VehicleSeat=0;
            (Passengers[0],Passengers[seat])=(person,Passengers[0]);
        }
        internal float AirHeight, PreviousAirHeight;
        internal float PassengerHeight => AirHeight+(IsBalloon ? 60 : 48);
        internal bool IsThrown, Stranded;
        internal int ImpactX,ImpactY,ImpactZ,ImpactAltitude,LastImpulse;
        internal int LaunchTurn,DriftSince=-1,DriftNextSearch,BalloonDriftTurn;
        internal float DriftX,DriftZ;
        internal int HoverPhase;
        internal int CollisionWait,CollisionTurn,CollisionPhase;
        internal int LastBerth=-1;
        internal SimUnit Pickup;
        internal readonly List<SimUnit> Passengers = new List<SimUnit>();
        internal readonly List<SimUnit> Landing = new List<SimUnit>();
        internal List<int> Route;
        internal int NextCell, Speed, TravelStart, BeachX, BeachZ, InlandX, InlandZ;
        internal float X, Z, PreviousX, PreviousZ, FacingX, FacingZ = 1;
        internal int Life = 5000;
        internal int DyingSince=-1;
        internal bool Gone;
        internal SimBoat(Tribe tribe,int model,float x,float z)
        {
            Tribe=tribe; Model=model; X=PreviousX=x; Z=PreviousZ=z;
        }
    }

    public sealed partial class SimUnit
    {
        internal SimBoat Boat, BoardingBoat;
        internal int VehicleSeat;
        internal SimUnit VoyageTarget;
        internal int PursuitX,PursuitZ;
        internal DakiniBuilding VoyageBuilding;
        internal int BoardX, BoardZ;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SimBoat> boats = new List<SimBoat>();
        internal IReadOnlyList<SimBoat> Boats => boats;

        private bool CanFloatAt(int x,int z) => TerrainSurface.ShoreMask(world,x,z)!=ushort.MaxValue &&
            !world.Buildings.Contains(x,z) && (!OnShores || !TerrainSurface.BoatOnLand(world,x,z));

        internal bool IsLandDestination(int x,int z) => TryMoveCell(ref x,ref z) && !CanFloatAt(x,z);

        private bool OpenPassage(int x,int z,int nx,int nz) =>
            (x==nx || z==nz || CanFloatAt(x,nz) && CanFloatAt(nx,z)) &&
            (!OnShores || TerrainSurface.OpenWaterEdge(world,x,z,nx,nz));

        private void AdvanceVehicleWorkshop(DwellingSite site)
        {
            var hut=site.Construction;
            int cost=site.HullCost;
            int assigned=site.HullWood;
            foreach (var person in site.Occupants) if (person.Source!=null || person.WoodCarrying>0) assigned+=100;
            foreach (var person in site.Occupants)
            {
                if (person.InCombat || person.IsAirborne) continue;
                if (person.WoodCarrying>0)
                {
                    if (!AtDoor(person,hut)) continue;
                    site.HullWood+=person.WoodCarrying;
                    person.WoodCarrying=0;
                    person.Sheltered=true;
                    Work(person,HutWorkAction.None);
                }
                else if (person.Source!=null) AdvanceBuilder(person,hut);
                else if (person.Sheltered && assigned<cost && TickNumber>=person.NextGatherTurn)
                {
                    var tree=FindWood(person);
                    if (tree==null) continue;
                    assigned+=100;
                    person.Source=tree;
                    tree.Reserved+=100;
                    person.Sheltered=false;
                    person.X=hut.ExitX; person.Z=hut.ExitZ;
                    Work(person,HutWorkAction.WalkToTree);
                }
            }
            if (site.HullWood<cost) return;
            int x=GridRoutes.Wrap(2*site.X-hut.ApproachX,world.Size), z=GridRoutes.Wrap(2*site.Z-hut.ApproachZ,world.Size);
            if (site.IsBoatyard && (world.Buildings.Contains(x,z) ||
                TerrainSurface.BoatOnLand(world,x,z))) return;
            if (site.IsBalloonHut)
            {
                // The basket leaves the side of the workshop before ascending over its roof.
                int frontX=(int)GridRoutes.Delta(site.X,hut.ApproachX,world.Size)/2;
                int frontZ=(int)GridRoutes.Delta(site.Z,hut.ApproachZ,world.Size)/2;
                x=GridRoutes.Wrap(site.X-frontZ,world.Size);
                z=GridRoutes.Wrap(site.Z+frontX,world.Size);
            }
            var captain=site.Occupants.Find(p=>p.Sheltered);
            if (captain==null) return;
            var boat=LaunchVehicle(site.Tribe,site.Model-12,x,z);
            CancelHutOrder(captain);
            Board(captain,boat);
            site.HullWood-=cost;
            site.BoatsLaunched++;
            ReleaseComputerShipwrights(site);
            if(hut.RallyPoint is {} goal && OrderBoatMove(boat,goal.x,goal.z))
            {
                SeparateLaunch(boat);
                return;
            }
            if (boat.IsBalloon)
            {
                int sideX=(int)GridRoutes.Delta(x,site.X,world.Size);
                int sideZ=(int)GridRoutes.Delta(z,site.Z,world.Size);
                if (OrderBoatMove(boat,x+2*sideZ+6*sideX,z-2*sideX+6*sideZ))
                    SeparateLaunch(boat);
                return;
            }
            // The completed hull sails out with a builder at the oars.
            int dx=(int)GridRoutes.Delta(site.X,x,world.Size)/2, dz=(int)GridRoutes.Delta(site.Z,z,world.Size)/2;
            boat.FacingX=dx;boat.FacingZ=dz;
            for (int distance=4;distance>0;distance--)
                if (OrderBoatMove(boat,GridRoutes.Wrap(x+dx*distance,world.Size),GridRoutes.Wrap(z+dz*distance,world.Size)))
                {
                    SeparateLaunch(boat);
                    break;
                }
        }

        // A workshop repeats the same launch heading. Keep the first pilot's
        // berth and use the group-move search for each subsequent launch.
        // Only automatic launches reserve space. A player's explicit order wins.
        private void SeparateLaunch(SimBoat vehicle)
        {
            if (!IsFourTribeMatch) return;
            int goal=VoyageDestination(vehicle);
            var taken=new HashSet<int>();
            foreach (var other in boats)
            {
                if (other==vehicle || other.IsBalloon!=vehicle.IsBalloon || other.Life<=0 || other.IsThrown) continue;
                taken.Add(VoyageDestination(other));
            }
            if (!taken.Contains(goal)) return;
            int size=world.Size;
            taken.Add(GridRoutes.Nearest(vehicle.Z,size)*size+GridRoutes.Nearest(vehicle.X,size));
            int free=FreeVehicleDestination(vehicle,goal%size,goal/size,taken);
            if (free>=0) SailToCell(vehicle,free%size,free/size);
        }

        internal SimBoat LaunchVehicle(Tribe owner,int model,int x,int z)
        {
            var vessel=new SimBoat(owner,model,x,z) { LaunchTurn=TickNumber,CollisionPhase=boats.Count&15 };
            if (vessel.IsBalloon)
            {
                vessel.AirHeight=vessel.PreviousAirHeight=116;
                // Simultaneously created native balloons start their drift one turn apart.
                vessel.BalloonDriftTurn=TickNumber+64-(boats.Count&31);
            }
            boats.Add(vessel);
            return vessel;
        }

        internal bool OrderBoard(SimUnit unit,SimBoat boat)
        {
            if (SkirmishEnded || unit==null || boat==null || boat.Life<=0 || !boats.Contains(boat) || !InRoster(unit) ||
                !unit.IsAlive || CommittedToEncounter(unit) || (unit.IsAirborne && !unit.FallingWithGround) || unit.IsInsideHut || unit.Boat!=null || !boat.CanEmbark(unit.Tribe)) return false;
            if (!BoardingBeach(unit,boat,out int x,out int z) && !CallEmptyVessel(unit,boat,out x,out z))
            {
                // An upright follower accepts the balloon command during a drop into sea.
                // They can board only if they reach a dry spot before drowning.
                if (!unit.FallingWithGround || !boat.IsBalloon) return false;
                x=GridRoutes.Nearest(boat.X,world.Size);
                z=GridRoutes.Nearest(boat.Z,world.Size);
            }
            ClearCurrentOrder(unit);
            unit.BoardingBoat=boat;
            unit.BoardX=x;unit.BoardZ=z;
            if(OnShores && boat.Passengers.Count==0 && !boat.IsThrown && boat.Pickup==null)boat.Pickup=unit;
            SetMoveGoal(unit,x,z);
            return true;
        }

        private bool BoardingBeach(SimUnit unit,SimBoat boat,out int x,out int z)
        {
            int bx=GridRoutes.Nearest(boat.X,world.Size),bz=GridRoutes.Nearest(boat.Z,world.Size);
            float best=float.MaxValue;
            x=z=0;
            foreach (var site in dwellings)
            {
                if (!AtBoatBerth(boat,site)) continue;
                var hut=site.Construction;
                if (!CanReachCell(unit,hut.ApproachX,hut.ApproachZ)) continue;
                x=hut.ApproachX;z=hut.ApproachZ;best=CellDistance(unit.X,unit.Z,x,z);
            }
            for (int dz=-2;dz<=2;dz++)
            for (int dx=-2;dx<=2;dx++)
            {
                int cx=GridRoutes.Wrap(bx+dx,world.Size),cz=GridRoutes.Wrap(bz+dz,world.Size);
                if (CellDistance(boat.X,boat.Z,cx,cz)>4.05f) continue;
                int waterline=boat.IsBalloon ? world.WaterHeight : world.WaterHeight+1;
                if (GridRoutes.WalkHeight(world,cx,cz)<=waterline || world.Buildings.Contains(cx,cz)) continue;
                float distance=CellDistance(unit.X,unit.Z,cx,cz);
                if(distance>=best || !CanReachCell(unit,cx,cz)) continue;
                best=distance;x=cx;z=cz;
            }
            return best<float.MaxValue;
        }

        private bool AtBoatBerth(SimBoat boat,DwellingSite site)
        {
            if (boat.IsBalloon || !site.IsBoatyard || !site.Complete || site.Tribe!=boat.Tribe) return false;
            var hut=site.Construction;
            int launchX=GridRoutes.Wrap(2*site.X-hut.ApproachX,world.Size);
            int launchZ=GridRoutes.Wrap(2*site.Z-hut.ApproachZ,world.Size);
            return CellDistance(boat.X,boat.Z,launchX,launchZ)<=1.01f;
        }

        private void Board(SimUnit unit,SimBoat boat)
        {
            ClearCurrentOrder(unit);
            SeatPassenger(unit,boat);
        }

        private void SeatPassenger(SimUnit unit,SimBoat boat)
        {
            if(boat.Passengers.Count==0)
            {
                boat.Pickup=null;
                boat.Route=null;boat.Speed=0;
                boat.Landing.Clear();
            }
            unit.Stop();
            unit.Boat=boat;
            boat.Embark(unit);
            boat.DriftSince=-1;
            boat.BalloonDriftTurn=0;
            boat.Life=5000;
            SetPassengerPositions(boat);
        }

        internal bool OrderBoatMove(SimBoat boat,int x,int z)
        {
            if (!CanOrderBoat(boat)) return false;
            x=GridRoutes.Wrap(x,world.Size); z=GridRoutes.Wrap(z,world.Size);
            if (!boat.IsBalloon && !CanFloatAt(x,z))
            {
                if (!SailToShore(boat,x,z,null,false)) return false;
                boat.Landing.Clear();
            }
            else if (!SailToCell(boat,x,z)) return false;
            ResetCrewOrders(boat);
            return true;
        }

        private bool SailToCell(SimBoat boat,int x,int z)
        {
            if (!CanOrderBoat(boat)) return false;
            x=GridRoutes.Wrap(x,world.Size); z=GridRoutes.Wrap(z,world.Size);
            if (!boat.IsBalloon && !CanFloatAt(x,z)) return false;
            var route=boat.IsBalloon ? new List<int>{z*world.Size+x} : SeaRoute(boat,x,z);
            if(route==null) return false;
            boat.Landing.Clear();
            SetVoyage(boat,route);
            return true;
        }

        internal bool OrderDisembark(SimBoat boat,int x,int z)
        {
            if (!SailToLand(boat,x,z,null)) return false;
            ResetCrewOrders(boat);
            return true;
        }

        private void ResetCrewOrders(SimBoat boat)
        {
            foreach(var rider in boat.Passengers)
            {
                CancelPassengerTask(rider);
                if(OnShores)rider.CommandList=null;
            }
        }

        internal bool CanReleaseCrew(SimBoat boat) => boat?.Tribe==Commander &&
            (OnShores ? CanOrderBoat(boat) && !boat.IsThrown : FindCrewLanding(boat,out _,out _));

        private bool FindCrewLanding(SimBoat boat,out int x,out int z)
        {
            x=z=0;
            if (!CanOrderBoat(boat) || boat.IsThrown) return false;
            int bx=GridRoutes.Nearest(boat.X,world.Size), bz=GridRoutes.Nearest(boat.Z,world.Size);
            // The original accepts (79,32) two diagonal steps from the Inferno beach.
            // One cell farther out the very same player command leaves every rider aboard.
            for (int radius=0;radius<=2;radius++)
            {
                for (int i=0;i<(radius==0 ? 1 : SeaX.Length);i++)
                {
                    x=GridRoutes.Wrap(bx+radius*SeaX[i],world.Size);
                    z=GridRoutes.Wrap(bz+radius*SeaZ[i],world.Size);
                    if (TerrainSurface.SpellAltitude(world,x,z)>world.WaterHeight+1 &&
                        !world.Buildings.Contains(x,z)) return true;
                }
            }
            return false;
        }

        internal bool OrderReleaseCrew(SimBoat boat,bool all)
        {
            if(OnShores)return CanReleaseCrew(boat) && UnloadAtNearestShore(boat,all?null:boat.Passengers[0]);
            if (boat?.Tribe!=Commander || !FindCrewLanding(boat,out int x,out int z)) return false;
            ReleaseCrew(boat,all,x,z);
            return true;
        }

        private void ReleaseCrew(SimBoat boat,bool all,int x,int z)
        {
            int count=all ? boat.Passengers.Count : 1;
            for (int i=0;i<count;i++)
            {
                var person=boat.Passengers[0];
                boat.Passengers.RemoveAt(0);
                boat.Landing.Remove(person);
                person.Boat=null;
                ClearCurrentOrder(person);
                person.Stop();
                JumpFromVehicle(person,boat,x,z,true);
            }
            if (boat.Passengers.Count==0)
            {
                boat.Route=null;
                boat.Landing.Clear();
                boat.Speed=0;
            }
        }

        private void CancelPassengerTask(SimUnit rider)
        {
            if(OnShores && rider.Role==UnitRole.Shaman && !rider.IsGhost)books[(int)rider.Tribe].Approach=null;
            rider.BalloonDestination=null;
            rider.VoyageTarget=null;
            rider.VoyageBuilding=null;
            if (rider.HasPreachOrder) CancelPreaching(rider);
        }

        private bool OrderPassengerMove(SimUnit unit,int x,int z)
        {
            x=GridRoutes.Wrap(x,world.Size); z=GridRoutes.Wrap(z,world.Size);
            bool accepted=unit.Boat.IsBalloon || CanFloatAt(x,z) ? SailToCell(unit.Boat,x,z) : SailToLand(unit.Boat,x,z,unit);
            if (accepted)
            {
                CancelPassengerTask(unit);
                unit.Boat.TakeHelm(unit);
            }
            return accepted;
        }

        private int OrderSelectedPassengers(IReadOnlyList<SimUnit> group,int x,int z)
        {
            x=GridRoutes.Wrap(x,world.Size); z=GridRoutes.Wrap(z,world.Size);
            var crews=new Dictionary<SimBoat,List<SimUnit>>();
            foreach (var person in group)
            {
                var vessel=person?.Boat;
                if (vessel==null || !CanCommandUnit(person) || !vessel.Passengers.Contains(person)) continue;
                if (!crews.TryGetValue(vessel,out var selected)) crews.Add(vessel,selected=new List<SimUnit>());
                if (!selected.Contains(person)) selected.Add(person);
            }
            var occupied=new HashSet<int>();
            foreach (var vessel in boats)
                if (!crews.ContainsKey(vessel)) occupied.Add(VoyageDestination(vessel));
            int ordered=0;
            foreach (var pair in crews)
            {
                var vessel=pair.Key;
                var selected=pair.Value;
                if (!vessel.IsBalloon && !CanFloatAt(x,z))
                {
                    // Sail once. Only the people given the shore order get off.
                    if (!SailToLand(vessel,x,z,selected[0],occupied)) continue;
                    foreach (var person in selected)
                        if (!vessel.Landing.Contains(person)) vessel.Landing.Add(person);
                }
                else
                {
                    int destination=z*world.Size+x;
                    if (occupied.Contains(destination))
                    {
                        destination=FreeVehicleDestination(vessel,x,z,occupied);
                        if (destination<0) continue;
                    }
                    if (!SailToCell(vessel,destination%world.Size,destination/world.Size)) continue;
                }
                if (selected.Count==1) vessel.TakeHelm(selected[0]);
                foreach (var rider in selected)
                {
                    CancelPassengerTask(rider);
                    rider.CommandList=null;
                }
                occupied.Add(VoyageDestination(vessel));
                ordered+=selected.Count;
            }
            return ordered;
        }

        private bool OrderEmbarkedRoofAttack(SimUnit rider,DakiniBuilding wall)
        {
            if (rider.VoyageBuilding==wall) return true;
            var hull=rider.Boat;
            if (hull.IsThrown) return false;
            int x=wall.EntranceX,z=wall.EntranceZ;
            // Everyone travels to the same building entrance. A balloon gunner
            // stays aboard when a Warrior in the other seat goes down to fight.
            if (hull.IsBalloon && (rider.Role!=UnitRole.Firewarrior || wall.IsMarkedPlan))
            {
                if (!SailToLand(hull,x,z,rider)) return false;
            }
            else if (hull.IsBalloon)
            {
                if (VoyageDestination(hull)!=z*world.Size+x && !SailToCell(hull,x,z)) return false;
                hull.Landing.Remove(rider);
            }
            else if (OnShores ? !SailToLand(hull,x,z,rider) : !SailToShore(hull,x,z,null,true)) return false;
            ClearCurrentOrder(rider);
            rider.Stop();
            rider.VoyageBuilding=wall;
            return true;
        }

        private void AdvanceEmbarkedRoofAttack(SimUnit rider)
        {
            var site=rider.VoyageBuilding;
            var hull=rider.Boat;
            if (site.Destroyed || Allied(site.Owner,rider.Tribe) || !rider.IsAlive || SkirmishEnded)
            {
                hull?.Landing.Remove(rider);
                rider.VoyageBuilding=null;
                if (site.Destroyed && rider.IsAlive && hull?.IsBalloon==true && hull.Route==null &&
                    hull.Passengers.Count>0 && !hull.IsThrown && !SkirmishEnded)
                    SailToCell(hull,site.EntranceX,site.EntranceZ);
                return;
            }
            if (hull==null)
            {
                if (rider.IsAirborne || rider.GroundShoved || rider.WadingAshore) return;
                rider.VoyageBuilding=null;
                // A boat gunner who abandons his seat starts a ground lookout
                // volley (32 turns). A balloon gunner keeps the directed 28-turn order.
                BeginBuildingAttack(rider,site,areaOrder:rider.Role!=UnitRole.Firewarrior || site.IsMarkedPlan);
                return;
            }
            if (hull.IsThrown) return;
            if(OnShores)
            {
                // All land-bound attackers use the pilot's checked berth.
                if(hull.Route==null && !hull.Landing.Contains(rider) &&
                    !(hull.IsBalloon && rider.Role==UnitRole.Firewarrior))rider.VoyageBuilding=null;
                return;
            }
            if (hull.IsBalloon)
            {
                if (hull.Landing.Contains(rider) &&
                    CellDistance(hull.X,hull.Z,hull.InlandX,hull.InlandZ)<=2f)
                    LandRider(-1,-1);
                return;
            }
            var aim=site.ShotTarget;
            // An ordinary roof click beaches a boat. A gunner who can already
            // reach the roof from the bank gets out to shoot from the ground.
            if (rider.Role==UnitRole.Firewarrior && !site.IsMarkedPlan &&
                CanFireFromGround(rider,aim.x,aim.z) && FindCrewLanding(hull,out int bx,out int bz))
                LandRider(bx,bz);
            else if (hull.Route==null) rider.VoyageBuilding=null;

            void LandRider(int beachX,int beachZ)
            {
                hull.Passengers.Remove(rider);
                hull.Landing.Remove(rider);
                rider.Boat=null;
                JumpFromVehicle(rider,hull,site.EntranceX,site.EntranceZ,false,beachX,beachZ);
            }
        }

        private bool OrderVesselAttack(SimUnit rider,SimUnit enemy)
        {
            if (rider.VoyageTarget==enemy) return true;
            if (!ApproachVesselTarget(rider,enemy)) return false;
            ClearCurrentOrder(rider);
            rider.Stop();
            rider.VoyageTarget=enemy;
            if (rider.Boat.IsBalloon && rider.Role==UnitRole.Firewarrior)
            {
                rider.PursuitX=GridRoutes.Nearest(enemy.X,world.Size);
                rider.PursuitZ=GridRoutes.Nearest(enemy.Z,world.Size);
                if (CanFireFromBasket(rider,enemy)) rider.NextFireTurn=Math.Max(rider.NextFireTurn,TickNumber+1);
            }
            return true;
        }

        private bool ApproachVesselTarget(SimUnit rider,SimUnit enemy)
        {
            var boat=rider.Boat;
            int x=GridRoutes.Nearest(enemy.X,world.Size),z=GridRoutes.Nearest(enemy.Z,world.Size);
            if (CanFloatAt(x,z) || boat.IsBalloon && rider.Role==UnitRole.Firewarrior)
            {
                if (VoyageDestination(boat)==z*world.Size+x) return true;
                return SailToCell(boat,x,z);
            }
            return SailToLand(boat,x,z,rider);
        }

        private void AdvanceVesselAttack(SimUnit rider)
        {
            var target=rider.VoyageTarget;
            if (target==null) return;
            if (!rider.IsAlive || !target.IsAlive || target.IsInsideHut || target.IsInvisible || Allied(target.Tribe,rider.Tribe))
            {
                rider.VoyageTarget=null;
                rider.Boat?.Landing.Remove(rider);
                return;
            }
            if (rider.Boat!=null)
            {
                if ((TickNumber&15)==2 && !rider.Boat.IsThrown &&
                    (!rider.Boat.IsBalloon || rider.Role!=UnitRole.Firewarrior)) ApproachVesselTarget(rider,target);
                return;
            }
            if (rider.IsAirborne || rider.GroundShoved || rider.WadingAshore) return;
            rider.VoyageTarget=null;
            StartPersonAttack(rider,target);
        }

        private int VoyageDestination(SimBoat vessel)
        {
            if (vessel.Route!=null && vessel.Route.Count>0) return vessel.Route[vessel.Route.Count-1];
            return GridRoutes.Nearest(vessel.Z,world.Size)*world.Size+GridRoutes.Nearest(vessel.X,world.Size);
        }

        private int FreeVehicleDestination(SimBoat vessel,int x,int z,HashSet<int> occupied)
        {
            // Search outward from the click through the same medium. A narrow
            // channel can force the second hull more than one cell from the click.
            var cells=new List<int>{z*world.Size+x};
            var seen=new HashSet<int>(cells);
            for (int i=0; i<cells.Count; i++)
                foreach (var step in GroupMoveSteps)
                {
                    int nx=GridRoutes.Wrap(cells[i]%world.Size+step.x,world.Size);
                    int nz=GridRoutes.Wrap(cells[i]/world.Size+step.z,world.Size);
                    int index=nz*world.Size+nx;
                    if (!vessel.IsBalloon && (!CanFloatAt(nx,nz) ||
                        !OpenPassage(cells[i]%world.Size,cells[i]/world.Size,nx,nz)))continue;
                    if (!seen.Add(index)) continue;
                    if (!occupied.Contains(index)) return index;
                    cells.Add(index);
                }
            return -1;
        }

        private bool CanOrderBoat(SimBoat boat) => boat!=null && !SkirmishEnded && boat.Life>0 && boats.Contains(boat) && boat.Passengers.Count>0;

        private bool SailToLand(SimBoat boat,int x,int z,SimUnit person, HashSet<int> occupied = null)
        {
            if (!SailToShore(boat,x,z,occupied,true)) return false;
            if (person==null)
            {
                boat.Landing.Clear();
                boat.Landing.AddRange(boat.Passengers);
            }
            else if (!boat.Landing.Contains(person)) boat.Landing.Add(person);
            return true;
        }

        private bool SailToShore(SimBoat boat,int x,int z,HashSet<int> occupied,bool disembark)
        {
            if (!CanOrderBoat(boat) || !TryMoveCell(ref x,ref z)) return false;
            if(OnShores && world.Buildings.Redirect(ref x,ref z) && !TryMoveCell(ref x,ref z))return false;
            if (boat.IsBalloon && (OnShores ? !SafeLanding(x,z,false) :
                GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight+1 || world.Buildings.Contains(x,z))) return false;
            if (!disembark || boat.Landing.Count==0 || boat.InlandX!=x || boat.InlandZ!=z || occupied?.Contains(VoyageDestination(boat))==true)
            {
                int beachX=x,beachZ=z;
                var route=boat.IsBalloon ? new List<int>{z*world.Size+x} : ShoreRoute(boat,x,z,out beachX,out beachZ,occupied,disembark);
                if (route==null) return false;
                boat.Landing.Clear();
                boat.InlandX=x;boat.InlandZ=z;
                boat.BeachX=beachX;boat.BeachZ=beachZ;
                SetVoyage(boat,route);
            }
            return true;
        }

        private void SetVoyage(SimBoat boat,List<int> route)
        {
            // Only the first order starts the launch delay and rider pose.
            // A pilot may redirect every turn while the craft is moving.
            if (boat.Route==null) boat.TravelStart=TickNumber;
            else if (boat.IsBalloon && boat.Route.Count==1 && route.Count==1 &&
                     boat.Route[0]==route[0]) return;
            boat.Route=route;boat.NextCell=0;
        }

        private static readonly int[] SeaX={1,0,-1,0,1,-1,-1,1};
        private static readonly int[] SeaZ={0,1,0,-1,1,1,-1,-1};

        private List<int> ShoreRoute(SimBoat boat,int tx,int tz,out int beachX,out int beachZ,HashSet<int> occupied,bool disembark)
        {
            int size=world.Size,bx=GridRoutes.Nearest(boat.X,size),bz=GridRoutes.Nearest(boat.Z,size);
            beachX=beachZ=0;
            bool CanTravel(int x,int z,int nx,int nz)
            {
                bool fromWater=CanFloatAt(x,z),toWater=CanFloatAt(nx,nz);
                if (!fromWater) return !toWater && GridRoutes.CanTraverse(world,x,z,nx,nz);
                if (toWater) return OpenPassage(x,z,nx,nz);
                return occupied?.Contains(z*size+x)!=true && (OnShores ? SafeLanding(nx,nz,true) :
                    !world.Buildings.Contains(nx,nz) && GridRoutes.WalkHeight(world,nx,nz)>world.WaterHeight+1);
            }
            // Where the direct heading crosses a usable beach, the rider keeps
            // it. When a headland blocks that heading, the native boat sails
            // around the headland before the slower shore and walking legs.
            var journey=new List<int>{bz*size+bx};
            int cx=bx,cz=bz;
            while (cx!=tx || cz!=tz)
            {
                int nx=GridRoutes.Wrap(cx+Math.Sign(GridRoutes.Delta(cx,tx,size)),size);
                int nz=GridRoutes.Wrap(cz+Math.Sign(GridRoutes.Delta(cz,tz,size)),size);
                if (!CanTravel(cx,cz,nx,nz))
                {
                    // An open-water hull covers 110 raw units per tick. A Brave's
                    // midrange stride is 78, giving the 10:14 travel cost.
                    int Cost(int x,int z) => TerrainSurface.OpenSeaCell(world,x,z) ? 10 : 14;
                    journey=GridRoutes.Find(world,bx,bz,tx,tz,canStep:CanTravel,cardinalCost:Cost);
                    break;
                }
                journey.Add(nz*size+nx);
                cx=nx;
                cz=nz;
            }
            if (journey==null) return null;
            int landing=journey.FindIndex(cell=>!CanFloatAt(cell%size,cell/size));
            if (landing<0) return null;
            if (landing==0)
            {
                beachX=bx;beachZ=bz;
                return occupied?.Contains(bz*size+bx)==true ? null : new List<int>();
            }
            beachX=journey[landing]%size;beachZ=journey[landing]/size;
            int berth=landing-1;
            // Skirmish boats sail all the way to the last navigable cell.
            if (!OnShores && disembark && berth>0 && occupied?.Contains(journey[berth-1])!=true)
            {
                int previous=journey[berth-1];
                if (Math.Abs(GridRoutes.Delta(previous%size,beachX,size))<=2 &&
                    Math.Abs(GridRoutes.Delta(previous/size,beachZ,size))<=2) berth--;
            }
            var route=journey.GetRange(1,berth);
            if(OnShores && berth==0 && (boat.X!=bx || boat.Z!=bz))route.Add(bz*size+bx);
            return route;
        }

        private List<int> SeaRoute(SimBoat boat,int tx,int tz) =>
            SearchWater(boat,(tx,tz),out _);

        // With no fixed destination this searches the same connected water
        // for a usable beach. A nearby cell across a headland may be unreachable.
        private List<int> SearchWater(SimBoat boat,(int x,int z)? destination,out int shore,SpellApproach cast=null)
        {
            shore=-1;
            int size=world.Size, start=GridRoutes.Nearest(boat.Z,size)*size+GridRoutes.Nearest(boat.X,size);
            int[] parents=new int[size*size], queue=new int[parents.Length];
            for (int i=0;i<parents.Length;i++) parents[i]=-1;
            int tail=1,end=-1;
            parents[start]=start; queue[0]=start;
            float best=float.PositiveInfinity;
            int nearest=start;
            for(int head=0;head<tail && end<0;head++)
            {
                int cell=queue[head],x=cell%size,z=cell/size;
                if(destination==(x,z)) {end=cell;break;}
                if(cast!=null)
                {
                    float d=CellDistance(x,z,cast.X,cast.Z);
                    if(d<best){nearest=cell;best=d;}
                    // Leave room for the offset of a passenger on either side.
                    float range=PlayerSpellRange(cast.Model)-.65f;
                    if(d<=range*range){end=cell;break;}
                }
                for(int j=0;j<SeaX.Length;j++)
                {
                    int nx=GridRoutes.Wrap(x+SeaX[j],size),nz=GridRoutes.Wrap(z+SeaZ[j],size),next=nz*size+nx;
                    if(CanFloatAt(nx,nz))
                    {
                        if(parents[next]>=0 || !OpenPassage(x,z,nx,nz))continue;
                        parents[next]=cell;queue[tail++]=next;
                    }
                    else if(cast==null && !destination.HasValue && SafeLanding(nx,nz,true))
                    {
                        end=cell;shore=next;break;
                    }
                }
            }
            if(end<0 && cast!=null)end=nearest;
            if(end<0) return null;
            var route=new List<int>();
            for(int i=end;i!=start;i=parents[i]) route.Add(i);
            route.Reverse();
            return route;
        }

        private void AdvanceBoats()
        {
            foreach(var unit in braves) AdvanceBoarding(unit);
            foreach(var unit in enemies) AdvanceBoarding(unit);
            AdvanceBoarding(Shaman);
            foreach(var boat in boats)
            {
                for(int i=boat.Passengers.Count-1;i>=0;i--)
                    if (!boat.Passengers[i].IsAlive)
                    {
                        boat.Landing.Remove(boat.Passengers[i]);
                        boat.Passengers[i].BalloonDestination=null;
                        boat.Passengers[i].Boat=null;
                        boat.Passengers.RemoveAt(i);
                    }
                boat.PreviousX=boat.X;boat.PreviousZ=boat.Z;
                boat.PreviousAirHeight=boat.AirHeight;
                if (AdvanceVesselDecay(boat) || boat.IsThrown)
                {
                    if (boat.IsBalloon && boat.DriftSince>=0 && boat.Life>0) UpdateBalloonHeight(boat);
                    continue;
                }
                var gunner=boat.IsBalloon ? DirectedGunner(boat) : null;
                if (gunner!=null) FlyOverTarget(boat,gunner);
                else if(boat.Route!=null && boat.Passengers.Count>0 && TickNumber-boat.TravelStart>1) AdvanceVoyage(boat);
                if (boat.IsBalloon) UpdateBalloonHeight(boat);
                SetPassengerPositions(boat);
            }
        }

        private static SimUnit DirectedGunner(SimBoat balloon)
        {
            foreach (var passenger in balloon.Passengers)
                if (passenger.Role==UnitRole.Firewarrior && (passenger.VoyageTarget?.IsAlive==true ||
                    passenger.VoyageBuilding is {} wall && !wall.IsMarkedPlan && !wall.Destroyed)) return passenger;
            return null;
        }

        private void FlyOverTarget(SimBoat balloon,SimUnit gunner)
        {
            var wall=gunner.VoyageBuilding;
            var opponent=gunner.VoyageTarget;
            if (opponent!=null && TickNumber-balloon.TravelStart<3) return;
            // While releasing a volley the pilot retains the target cell from the start of the pass.
            int age=TickNumber-gunner.FirewarriorReleaseTurn;
            if (opponent!=null && (age==6 || TickNumber>=gunner.NextFireTurn))
            {
                gunner.PursuitX=GridRoutes.Nearest(opponent.X,world.Size);
                gunner.PursuitZ=GridRoutes.Nearest(opponent.Z,world.Size);
            }
            int x=wall?.EntranceX ?? gunner.PursuitX,z=wall?.EntranceZ ?? gunner.PursuitZ;
            float dx=GridRoutes.Delta(balloon.X,x,world.Size),dz=GridRoutes.Delta(balloon.Z,z,world.Size);
            const double angleUnit=Math.PI/1024;
            int heading=(int)Math.Round(Math.Atan2(balloon.FacingX,balloon.FacingZ)/angleUnit);
            int wish=(int)Math.Round(Math.Atan2(dx,dz)/angleUnit);
            int turn=((wish-heading+1024)&2047)-1024;
            if (turn==-1024) turn=1024;
            var pilot=balloon.Passengers[0];
            int sinceShot=TickNumber-pilot.FirewarriorReleaseTurn;
            if (opponent!=null && pilot==gunner && balloon.Speed==0 && sinceShot>=0 && sinceShot<8) return;
            bool coasting=pilot.Role==UnitRole.Firewarrior && pilot.FirewarriorReleaseTurn>=0 && sinceShot>=1 && sinceShot<=6;
            if (opponent!=null && pilot==gunner && sinceShot==7 && !CanFireFromBasket(gunner,opponent)) coasting=true;
            int limit=coasting ? 0 : Math.Abs(turn)>64 ? 27 : 110;
            if (balloon.Speed>limit)
            {
                balloon.Speed=Math.Max(limit,balloon.Speed*11/16);
                if (balloon.Speed<6) balloon.Speed=1;
            }
            else if (limit>0)
                balloon.Speed=Math.Min(limit,balloon.Speed<10 ? 10 : balloon.Speed*7/4);

            // The pilot flies on the old heading, then turns for the next frame.
            // Passing through the target cell holds the heading and carries the basket past it.
            balloon.X=GridRoutes.Wrap(balloon.X+(int)Math.Round(balloon.FacingX*balloon.Speed)/512f,world.Size);
            balloon.Z=GridRoutes.Wrap(balloon.Z+(int)Math.Round(balloon.FacingZ*balloon.Speed)/512f,world.Size);
            if (GridRoutes.Nearest(balloon.X,world.Size)==x && GridRoutes.Nearest(balloon.Z,world.Size)==z)
            {
                if (balloon.Landing.Count==0) balloon.Route=null;
                balloon.LastBerth=z*world.Size+x;
            }
            else if (turn!=0)
            {
                heading+=Math.Max(-170,Math.Min(170,turn));
                balloon.FacingX=(float)Math.Sin(heading*angleUnit);
                balloon.FacingZ=(float)Math.Cos(heading*angleUnit);
            }
        }

        private void AdvanceBoarding(SimUnit unit)
        {
            if (unit.VoyageTarget!=null) AdvanceVesselAttack(unit);
            if (unit.VoyageBuilding!=null) AdvanceEmbarkedRoofAttack(unit);
            var boat=unit.BoardingBoat;
            if(boat==null) return;
            if (unit.FallingWithGround && boat.IsBalloon && TerrainSurface.SpellAltitude(world,unit.X,unit.Z)<=world.WaterHeight) return;
            if (unit.BalloonDestination is {} destination)
            {
                AdvanceBalloonPickup(unit,boat,destination);
                return;
            }
            if(!unit.IsAlive || !boat.CanEmbark(unit.Tribe))
            {
                unit.BoardingBoat=null;unit.Stop();return;
            }
            // A Shaman finishes a walk inside the final half-cell. An accepted
            // shore order at that cell also reaches the embarkation point.
            if (CellDistance(unit.X,unit.Z,unit.BoardX,unit.BoardZ)>.03f &&
                !unit.AlreadyAtGoal(unit.BoardX,unit.BoardZ)) return;
            if(boat.Pickup!=null && boat.Route!=null && boat.Passengers.Count==0)return;
            bool atDock = false;
            foreach (var site in dwellings)
                if (AtBoatBerth(boat,site) && site.Construction.ApproachX==unit.BoardX && site.Construction.ApproachZ==unit.BoardZ)
                { atDock=true; break; }
            bool reachedBeach=unit.AlreadyAtGoal(unit.BoardX,unit.BoardZ) &&
                CellDistance(unit.BoardX,unit.BoardZ,boat.X,boat.Z)<=4.05f;
            if (atDock || reachedBeach || CellDistance(unit.X,unit.Z,boat.X,boat.Z)<=4.05f) Board(unit,boat);
            else if (BoardingBeach(unit,boat,out int bx,out int bz))
            {
                unit.BoardX=bx;unit.BoardZ=bz;SetMoveGoal(unit,bx,bz);
            }
            else { unit.BoardingBoat=null;unit.Stop(); }
        }

        // A new helm order or a passing manoeuvre can start a leg off-centre.
        // Rejoin the safe channel without snapping the boat, unloading its
        // passengers or changing where they were told to disembark.
        private void RejoinChannel(SimBoat boat)
        {
            if(OnShores)
            {
                int size=world.Size,x=GridRoutes.Nearest(boat.X,size),z=GridRoutes.Nearest(boat.Z,size);
                int from=z*size+x,goal=boat.Route[boat.Route.Count-1];
                // The last water cell can become land during a voyage. The
                // rider's inland destination still matters even if that
                // particular berth is no longer connected to the channel.
                if(boat.Landing.Count>0 && CanFloatAt(x,z) && boat.Route[boat.NextCell]!=from)
                {
                    ReplanLanding(boat);
                    if(boat.Route!=null && (boat.X!=x || boat.Z!=z) && (boat.Route.Count==0 || boat.Route[0]!=from))
                        boat.Route.Insert(0,from);
                    return;
                }
                if(boat.Route[boat.NextCell]!=from && CanFloatAt(x,z) && CanFloatAt(goal%size,goal/size))
                {
                    var route=SeaRoute(boat,goal%size,goal/size);
                    if(route!=null)
                    {
                        if(boat.X!=x || boat.Z!=z)route.Insert(0,from);
                        SetVoyage(boat,route);
                        return;
                    }
                }
            }
            boat.Route=null;boat.Landing.Clear();boat.Speed=0;
        }

        private void AdvanceVoyage(SimBoat boat)
        {
            if(boat.NextCell < boat.Route.Count)
            {
                int cell=boat.Route[boat.NextCell], x=cell%world.Size,z=cell/world.Size;
                if(!boat.IsBalloon && !CanFloatAt(x,z)) {RejoinChannel(boat);return;}
                float dx=GridRoutes.Delta(boat.X,x,world.Size),dz=GridRoutes.Delta(boat.Z,z,world.Size);
                float distance=(float)Math.Sqrt(dx*dx+dz*dz);
                if (boat.CollisionWait>0) boat.CollisionWait--;
                // A casting pilot coasts during the gesture. A casting passenger leaves the pilot sailing.
                if (boat.Passengers.Count!=0 && Casting(boat.Passengers[0]))
                    boat.Speed=boat.Speed*11/16;
                else if (boat.CollisionWait>0)
                    boat.Speed=Math.Max(6,boat.Speed*3/4);
                else
                    boat.Speed=boat.Speed<10 ? 10 : Math.Min(110,(boat.Speed*7+(boat.IsBalloon?2:0))/4);
                if (!boat.IsBalloon && distance>0 && AvoidMovingBoat(boat,dx/distance,dz/distance)) return;
                float step=Math.Min(boat.Speed/512f,distance);
                if(distance>0)
                {
                    boat.FacingX=dx/distance;boat.FacingZ=dz/distance;
                    float px=GridRoutes.Wrap(boat.X+boat.FacingX*step,world.Size);
                    float pz=GridRoutes.Wrap(boat.Z+boat.FacingZ*step,world.Size);
                    if(OnShores && !boat.IsBalloon && step<distance && TerrainSurface.BoatOnLand(world,px,pz))
                    {
                        RejoinChannel(boat);
                        return;
                    }
                    boat.X=px;
                    boat.Z=pz;
                }
                if(step>=distance) { boat.X=x; boat.Z=z; boat.NextCell++; }
                return;
            }
            if(OnShores && boat.Landing.Count>0 && !ReadyToLand(boat))return;
            boat.LastBerth=GridRoutes.Nearest(boat.Z,world.Size)*world.Size+GridRoutes.Nearest(boat.X,world.Size);
            boat.Route=null;
            foreach(var person in boat.Landing)
            {
                if (person.Boat!=boat || !person.IsAlive) continue;
                boat.Passengers.Remove(person);
                person.Boat=null;
                if (boat.IsBalloon)
                {
                    JumpFromVehicle(person,boat,boat.InlandX,boat.InlandZ,false);
                    continue;
                }
                JumpFromVehicle(person,boat,boat.InlandX,boat.InlandZ,false,boat.BeachX,boat.BeachZ);
            }
            boat.Speed=0;
            boat.Landing.Clear();
        }

        private void JumpFromVehicle(SimUnit unit,SimBoat boat,int shoreX,int shoreZ,bool releaseHere,int beachX=-1,int beachZ=-1)
        {
            unit.BalloonDestination=null;
            if(OnShores)
            {
                BeginLandingStep(unit,boat,shoreX,shoreZ,beachX,beachZ);
                return;
            }
            unit.IsAirborne=true;
            unit.AirDraw=beachX>=0 && unit.Role==UnitRole.Shaman ? 424 :
                releaseHere || beachX>=0 ? 96 : unit.Role==UnitRole.Brave ? 40 : -1;
            unit.AirHeight=boat.PassengerHeight;
            float dx=boat.FacingX,dz=boat.FacingZ;
            if (beachX>=0)
            {
                dx=GridRoutes.Delta(unit.X,beachX,world.Size);dz=GridRoutes.Delta(unit.Z,beachZ,world.Size);
                float length=(float)Math.Sqrt(dx*dx+dz*dz);
                if (length>.001f) { dx/=length;dz/=length; }
            }
            float forward=releaseHere || beachX>=0 ? 160 : boat.Speed+50;
            blastThrows.Add(new BlastThrow
            {
                Unit=unit, LaunchTurn=beachX>=0 ? TickNumber-1 : TickNumber, PulseTurn=-1, SpeedY=60,
                Altitude=TerrainSurface.SpellAltitude(world,unit.X,unit.Z)+(int)unit.AirHeight,
                SpeedX=(int)Math.Round(dx*forward),
                SpeedZ=(int)Math.Round(dz*forward),
                WalkAfterLandingX=shoreX, WalkAfterLandingZ=shoreZ, LandingBeachX=beachX,LandingBeachZ=beachZ,ReleasedByPlayer=releaseHere
            });
        }

        private void UpdateBalloonHeight(SimBoat boat)
        {
            int age=TickNumber-boat.LaunchTurn;
            if (age<22)
            {
                boat.AirHeight=Math.Min(560,boat.AirHeight+(age<5 ? 23 : 46));
                return;
            }
            float dx=GridRoutes.Delta(boat.PreviousX,boat.X,world.Size);
            float dz=GridRoutes.Delta(boat.PreviousZ,boat.Z,world.Size);
            int speed=Math.Min(110,(int)Math.Round(Math.Sqrt(dx*dx+dz*dz)*512));
            float sway=(speed==0 ? 14 : 4)*(float)Math.Sin(++boat.HoverPhase*Math.PI/16);
            int ground=TerrainSurface.SpellAltitude(world,boat.X,boat.Z);
            int ahead=TerrainSurface.SpellAltitude(world,boat.X+6*dx,boat.Z+6*dz);
            float target=200+sway+ahead-ground;

            // In a flat pass, one tree in the flight row added 360 raw height.
            // The roof covered three adjacent rows. Flying alongside either at
            // the same height left the basket level with the clear-ground pass.
            int nearX=GridRoutes.Nearest(boat.X+2.5f*dx,world.Size);
            int nearZ=GridRoutes.Nearest(boat.Z+2.5f*dz,world.Size);
            int farX=GridRoutes.Nearest(boat.X+6*dx,world.Size);
            int farZ=GridRoutes.Nearest(boat.Z+6*dz,world.Size);
            if (world.Buildings.Contains(nearX,nearZ) || world.Buildings.Contains(farX,farZ))
                target+=360;
            else
                foreach(var tree in woodSources)
                    if (!tree.IsLoose && tree.Wood>0 && (tree.X==nearX && tree.Z==nearZ || tree.X==farX && tree.Z==farZ))
                    {
                        target+=360;
                        break;
                    }
            float altitude=TerrainSurface.SpellAltitude(world,boat.PreviousX,boat.PreviousZ)+boat.PreviousAirHeight-ground;
            float rise=22+speed*3/16,descent=16+speed/8;
            boat.AirHeight=(float)Math.Max(0,Math.Round(altitude+Math.Max(-descent,Math.Min(rise,target-altitude))));
        }

        private static readonly int[] BoatSeats={-128,-64,-16,64,128};
        private static readonly int[] BalloonSeats={-64,64};

        private void SetPassengerPositions(SimBoat boat)
        {
            if (boat.Passengers.Count>0) boat.Passengers[0].VehicleSeat=0;
            for(int i=0;i<boat.Passengers.Count;i++)
            {
                var person=boat.Passengers[i];
                int seat=person.VehicleSeat;
                float along=(boat.IsBalloon ? BalloonSeats[seat] : BoatSeats[seat])/512f;
                float across=boat.IsBalloon ? 0 : 40f/512;
                person.X=GridRoutes.Wrap(boat.X+boat.FacingX*along-boat.FacingZ*across,world.Size);
                person.Z=GridRoutes.Wrap(boat.Z+boat.FacingZ*along+boat.FacingX*across,world.Size);
                if (person.FirewarriorDraw(TickNumber)<0)
                { person.FacingX=boat.FacingX;person.FacingZ=boat.FacingZ; }
            }
        }
    }
}
