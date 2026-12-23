using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // A dry-looking corner isn't enough. Walking, impact and route checks
        // must agree about the same patch of ground before anyone steps out.
        private bool SafeLanding(int x,int z,bool fromSea)
        {
            int floor=TerrainSurface.SpellAltitude(world,x,z);
            return floor>world.WaterHeight+1 && (!fromSea || floor<=world.WaterHeight+336) &&
                GridRoutes.OpensToStreet(world,x,z);
        }

        private int NearbyLanding(float x,float z,int radius,bool fromSea=false,SimUnit walker=null)
        {
            int size=world.Size,bx=GridRoutes.Nearest(x,size),bz=GridRoutes.Nearest(z,size);
            int best=-1;
            float distance=float.MaxValue;
            for(int r=0;r<=radius;r++)
            {
                if(best>=0 && (r-.5f)*(r-.5f)>distance)break;
                for(int j=-r;j<=r;j++)
                for(int i=-r;i<=r;i+=Math.Abs(j)==r ? 1 : 2*r)
                {
                    int u=GridRoutes.Wrap(bx+i,size),v=GridRoutes.Wrap(bz+j,size);
                    float d=CellDistance(x,z,u,v);
                    if(d>=distance || !SafeLanding(u,v,fromSea))continue;
                    if(walker!=null && !CanReachCell(walker,u,v))continue;
                    best=v*size+u;
                    distance=d;
                }
            }
            return best;
        }

        // A loose hull may drift just beyond normal boarding distance. Let
        // the first walker call it back across a short connected stretch of
        // water. Ownership changes only when someone actually takes a seat.
        private bool CallEmptyVessel(SimUnit walker,SimBoat boat,out int x,out int z)
        {
            x=z=0;
            if(!OnShores || boat.Passengers.Count!=0 || boat.IsThrown || boat.Stranded)return false;
            if(boat.Pickup is {} first && first.IsAlive && first.BoardingBoat==boat)
            {
                x=first.BoardX;z=first.BoardZ;
                return CanReachCell(walker,x,z);
            }
            int size=world.Size,cell=NearbyLanding(boat.X,boat.Z,4,!boat.IsBalloon,walker);
            if(cell<0)return false;
            x=cell%size;z=cell/size;
            if(CellDistance(boat.X,boat.Z,x,z)>20.25f)return false;
            var route=boat.IsBalloon ? new List<int>{cell} :
                ShoreRoute(boat,x,z,out x,out z,null,true);
            if(route==null || route.Count>6 || !CanReachCell(walker,x,z))return false;
            if(route.Count==0 && CellDistance(boat.X,boat.Z,x,z)>4.05f)return false;
            boat.Pickup=walker;
            boat.Landing.Clear();
            SetVoyage(boat,route);
            return true;
        }

        // A passenger portrait refers to a person, even when a change of
        // helmsman has reassigned the seats between input and execution.
        internal bool OrderLeaveVehicle(SimBoat vessel,SimUnit rider)
        {
            if(rider==null || rider.Tribe!=Commander || rider.Boat!=vessel ||
                !CanReleaseCrew(vessel) || !vessel.Passengers.Contains(rider))return false;
            if(OnShores)return UnloadAtNearestShore(vessel,rider);
            vessel.TakeHelm(rider);
            return OrderReleaseCrew(vessel,false);
        }

        private bool ApproachNearestShore(SimBoat vessel)
        {
            int size=world.Size,shore;
            List<int> route;
            if(vessel.IsBalloon)
            {
                shore=NearbyLanding(vessel.X,vessel.Z,size/2);
                if(shore<0)return false;
                route=new List<int>{shore};
            }
            else
            {
                route=SearchWater(vessel,null,out shore);
                if(route==null)return false;
                int x=GridRoutes.Nearest(vessel.X,size),z=GridRoutes.Nearest(vessel.Z,size);
                if(vessel.X!=x || vessel.Z!=z)route.Insert(0,z*size+x);
            }
            if(vessel.BeachX!=shore%size || vessel.BeachZ!=shore/size)vessel.Landing.Clear();
            vessel.BeachX=vessel.InlandX=shore%size;
            vessel.BeachZ=vessel.InlandZ=shore/size;
            SetVoyage(vessel,route);
            return true;
        }

        private bool UnloadAtNearestShore(SimBoat vessel,SimUnit rider)
        {
            if(!ApproachNearestShore(vessel))return false;
            foreach(var p in vessel.Passengers)
            {
                if(rider!=null && rider!=p)continue;
                CancelPassengerTask(p);
                p.CommandList=null;
                if(!vessel.Landing.Contains(p))vessel.Landing.Add(p);
            }
            return true;
        }

        // Terrain or a new building may invalidate a previously dry beach.
        // Replan before removing a single rider, or keep everybody aboard.
        private bool ReadyToLand(SimBoat vessel)
        {
            int x=vessel.BeachX,z=vessel.BeachZ;
            if(CellDistance(vessel.X,vessel.Z,x,z)<=(vessel.IsBalloon ? .01f : 2.01f) &&
                SafeLanding(x,z,!vessel.IsBalloon))return true;
            ReplanLanding(vessel);
            return false;
        }

        private void ReplanLanding(SimBoat vessel)
        {
            vessel.Route=null;
            vessel.Speed=0;
            var party=vessel.Landing.ToArray();
            vessel.Landing.Clear();
            bool beachOnly=vessel.BeachX==vessel.InlandX && vessel.BeachZ==vessel.InlandZ;
            if(!SailToShore(vessel,vessel.InlandX,vessel.InlandZ,null,true) &&
                !(beachOnly && ApproachNearestShore(vessel)))return;
            vessel.Landing.AddRange(party);
        }

        // Aim at the dry point, never along the last steering vector. The
        // exit has its own arc so speed, seat and cliff height cannot throw
        // someone past the bank. Hostile impulses can still interrupt it.
        private void BeginLandingStep(SimUnit p,SimBoat vessel,int goalX,int goalZ,int x,int z)
        {
            if(x<0){x=goalX;z=goalZ;}
            // Unload from the bow in pairs. Only spread onto connected dry
            // footing that the boat actually touches. A narrow beach takes
            // everyone through the same gap, a moment apart.
            int slot=vessel.Landing.Count-1-vessel.Landing.IndexOf(p);
            int delay=slot;
            if(!vessel.IsBalloon && slot>0)
            {
                int size=world.Size;
                int dx=Math.Sign(GridRoutes.Delta(vessel.X,x,size));
                int dz=Math.Sign(GridRoutes.Delta(vessel.Z,z,size));
                int side=(slot&1)==0 ? -1 : 1;
                int sx=GridRoutes.Wrap(x+side*dz,size),sz=GridRoutes.Wrap(z-side*dx,size);
                if(CellDistance(vessel.X,vessel.Z,sx,sz)<=2.01f && SafeLanding(sx,sz,true) &&
                    GridRoutes.CanTraverse(world,sx,sz,x,z) && GridRoutes.CanTraverse(world,x,z,sx,sz))
                {
                    if(goalX==x && goalZ==z){goalX=sx;goalZ=sz;}
                    x=sx;z=sz;
                    delay=slot<=2 ? 1 : 4;
                }
            }
            p.Stop();
            p.IsAirborne=true;
            p.AirHeight=vessel.PassengerHeight;
            p.AirDraw=p.Role==UnitRole.Shaman ? 424 : 96;
            Face(p,x,z);
            blastThrows.Add(new BlastThrow
            {
                Unit=p,LaunchTurn=TickNumber,PulseTurn=-1,LandingFrom=vessel,StepDelay=delay,
                Altitude=TerrainSurface.SpellAltitude(world,p.X,p.Z)+(int)p.AirHeight,
                ExitX=p.X,ExitZ=p.Z,LandingBeachX=x,LandingBeachZ=z,
                WalkAfterLandingX=goalX,WalkAfterLandingZ=goalZ
            });
        }

        private float LandingPhase(BlastThrow step,float alpha) =>
            Math.Clamp((TickNumber-step.LaunchTurn-step.StepDelay+alpha)/(step.LandingFrom.IsBalloon?8f:6f),0,1);

        internal bool TryLandingStep(SimUnit p,float alpha,out (SimBoat ship,float phase,int x,int z) landing)
        {
            landing=default;
            if(!OnShores || !p.IsAirborne)return false;
            foreach(var step in blastThrows)
            {
                if(step.Unit!=p || step.LandingFrom==null)continue;
                landing=(step.LandingFrom,LandingPhase(step,alpha),step.LandingBeachX,step.LandingBeachZ);
                return true;
            }
            return false;
        }

        private bool AdvanceLandingStep(BlastThrow step)
        {
            var p=step.Unit;
            var vessel=step.LandingFrom;
            int x=step.LandingBeachX,z=step.LandingBeachZ,size=world.Size;
            float t=LandingPhase(step,0);
            int floor=TerrainSurface.SpellAltitude(world,x,z);
            p.X=GridRoutes.Wrap(step.ExitX+t*GridRoutes.Delta(step.ExitX,x,size),size);
            p.Z=GridRoutes.Wrap(step.ExitZ+t*GridRoutes.Delta(step.ExitZ,z,size),size);
            p.AirHeight=Math.Max(0,step.Altitude+(floor-step.Altitude)*t+4*t*(1-t)*64-
                TerrainSurface.SpellAltitude(world,p.X,p.Z));
            if(t<1)return true;
            p.ClearAirMotion();
            if(!SafeLanding(x,z,!vessel.IsBalloon))
            {
                if(vessel.CanEmbark(p.Tribe) && CellDistance(p.X,p.Z,vessel.X,vessel.Z)<=4.05f)
                {
                    SeatPassenger(p,vessel);
                    return false;
                }
                int other=NearbyLanding(x,z,1);
                if(other<0){ContactGround(p,floor,0,null);return false;}
                x=other%size;z=other/size;
            }
            p.X=x;p.Z=z;
            if(!TryResolveRallyCell(step.WalkAfterLandingX,step.WalkAfterLandingZ,out var goal))return false;
            if(goal.x!=x || goal.z!=z)SetMoveGoal(p,goal.x,goal.z);
            if(p.Advancing)p.WalkingToPlayerDestination=p.HasDestination;
            if(p.Role!=UnitRole.Shaman && p.VoyageTarget==null && p.VoyageBuilding==null)
                p.ArrivalCell=goal.z*size+goal.x;
            return false;
        }
    }
}
