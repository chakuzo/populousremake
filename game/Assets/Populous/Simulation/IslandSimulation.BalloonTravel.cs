namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal (int x,int z)? BalloonDestination;
    }

    public sealed partial class IslandSimulation
    {
        // A long walk can use an empty enemy balloon or a free friendly seat.
        // The native search runs when the order changes, before the walk begins.
        private void SetTravelGoal(SimUnit unit,int x,int z,bool newOrder=false)
        {
            if (unit.BalloonDestination==(x,z) && (unit.Boat!=null || unit.BoardingBoat!=null)) return;
            if (unit.Boat!=null)
            {
                if (unit.BalloonDestination.HasValue && unit.Boat.Passengers[0]==unit &&
                    SailToCell(unit.Boat,x,z)) unit.BalloonDestination=(x,z);
                return;
            }
            if (unit.BalloonDestination.HasValue)
            {
                unit.BalloonDestination=null;
                unit.BoardingBoat=null;
            }
            if (!newOrder && (unit.KeepsDestination(x,z) || unit.AlreadyAtGoal(x,z))) return;
            SimBoat chosen=null;
            float nearest=16;
            if (CellDistance(unit.X,unit.Z,x,z)>25 && !unit.IsAirborne && !unit.IsInsideHut &&
                !unit.IsDrowning && unit.BoardingBoat==null)
            {
                foreach (var balloon in boats)
                {
                    if (!balloon.IsBalloon || balloon.IsThrown || !balloon.CanEmbark(unit.Tribe)) continue;
                    float distance=CellDistance(unit.X,unit.Z,balloon.X,balloon.Z);
                    if (distance>=nearest) continue;
                    int bx=GridRoutes.Nearest(balloon.X,world.Size),bz=GridRoutes.Nearest(balloon.Z,world.Size);
                    if (GridRoutes.WalkHeight(world,bx,bz)<=world.WaterHeight+1 || world.Buildings.Contains(bx,bz) ||
                        !CanReachCell(unit,bx,bz)) continue;
                    nearest=distance;
                    chosen=balloon;
                }
            }
            if (chosen!=null)
            {
                unit.BalloonDestination=(x,z);
                unit.BoardingBoat=chosen;
                x=unit.BoardX=GridRoutes.Nearest(chosen.X,world.Size);
                z=unit.BoardZ=GridRoutes.Nearest(chosen.Z,world.Size);
            }
            SetMoveGoal(unit,x,z);
        }

        private void AdvanceBalloonPickup(SimUnit unit,SimBoat balloon,(int x,int z) goal)
        {
            float distance=CellDistance(unit.X,unit.Z,balloon.X,balloon.Z);
            int bx=GridRoutes.Nearest(balloon.X,world.Size),bz=GridRoutes.Nearest(balloon.Z,world.Size);
            bool moved=bx!=unit.BoardX || bz!=unit.BoardZ;
            if (!unit.IsAlive || !balloon.CanEmbark(unit.Tribe) || balloon.IsThrown ||
                distance>=16 || moved && !CanReachCell(unit,bx,bz))
            {
                unit.BoardingBoat=null;
                unit.BalloonDestination=null;
                if (unit.IsAlive) SetMoveGoal(unit,goal.x,goal.z);
                return;
            }
            if (distance>1.25f*1.25f)
            {
                // A balloon can already be moving as a second rider approaches.
                // If it gets away, keep the original ground order.
                if (moved)
                {
                    unit.BoardX=bx;
                    unit.BoardZ=bz;
                    SetMoveGoal(unit,bx,bz);
                }
                return;
            }
            bool pilot=balloon.Passengers.Count==0;
            unit.BoardingBoat=null;
            SeatPassenger(unit,balloon);
            if (pilot || balloon.Route==null) SailToCell(balloon,goal.x,goal.z);
        }
    }
}
