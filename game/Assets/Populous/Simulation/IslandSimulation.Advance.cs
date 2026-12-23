namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool HoldingGround;
        internal bool Advancing => CommandList?.Current.Action==FollowerAction.Advance;
        internal (float X,float Z,int Turn)? PursuitOrigin;
        internal int SearchAgain;
    }

    public sealed partial class IslandSimulation
    {
        internal bool CanHoldGround(SimUnit person) => IsFourTribeMatch && !ArmageddonActive &&
            CanCommandUnit(person) && !person.IsGhost && !person.IsInsideHut && person.Boat==null &&
            !person.IsPanicking && !person.GroundShoved && !person.IsAirborne &&
            !person.OrderSuspended && person.DoorwayClashTurn<0 &&
            (!Casting(person) && (person!=Shaman || Vault?.IsInside(person)!=true));

        private bool OrderHoldGround(SimUnit person)
        {
            if(!CanHoldGround(person))return false;
            person.CommandList=null;
            ClearCurrentOrder(person);
            person.Stop();
            person.HoldingGround=true;
            return true;
        }

        // One attack-move can send a whole group toward the same
        // destination. Trace incoming steps once instead of starting
        // a map search at each follower, especially on a cut-off cliff.
        // The ordinary route still determines how each person walks.
        private GridRoutes.Reach advanceArea;
        private bool CanAdvanceTo(SimUnit person,int x,int z)
        {
            if(!OnShores)return CanReachCell(person,x,z);
            int sx=GridRoutes.Nearest(person.X,world.Size),sz=GridRoutes.Nearest(person.Z,world.Size);
            world.Buildings.Redirect(ref sx,ref sz);
            // A doorway may overlap a second structure. Retain the
            // original rules for starting or ending on a blocked cell.
            if(world.Buildings.Contains(sx,sz) || world.Buildings.Contains(x,z))
                return CanReachCell(person,x,z);
            return (advanceArea??=new GridRoutes.Reach(world,reverse:true)).From(x,z,sx,sz);
        }

        // Passengers share one crossing, then acquire targets on foot.
        private bool BeginAdvance(SimUnit person,int x,int z)
        {
            if(person.Boat is {} hull && OnShores && !person.IsGhost)
            {
                if(hull.IsThrown || !SailToLand(hull,x,z,person))return false;
                CancelPassengerTask(person);
                person.PursuitOrigin=null;
                person.SearchAgain=0;
                return true;
            }
            if (person.Boat!=null || person.IsInsideHut || person.IsGhost ||
                person.ManualTimber && person.WoodCarrying>0 ||
                !TryResolveRallyCell(x,z,out var goal) || !CanAdvanceTo(person,goal.x,goal.z) ||
                !OrderGatheringMove(person,goal.x,goal.z)) return false;
            person.PursuitOrigin=null;
            person.SearchAgain=0;
            return true;
        }

        // A nearby rival on the other bank might be reachable via a bridge
        // halfway round the world. Only break ranks for a short local route.
        private bool ShortPursuit(SimUnit person,SimUnit other)
        {
            int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
            int tx=GridRoutes.Nearest(other.X,world.Size),tz=GridRoutes.Nearest(other.Z,world.Size);
            world.Buildings.Redirect(ref x,ref z);
            world.Buildings.Redirect(ref tx,ref tz);
            return OnShores ? GridRoutes.Find(world,x,z,tx,tz,budget:96) is { Count:<=10 } :
                GridRoutes.Find(world,x,z,tx,tz,budget:48) is { Count:<=7 };
        }

        private void WatchAdvance(SimUnit person)
        {
            if (person.InterruptedMarch==null || !person.HasAttackOrder || person.AttackTarget is not {} target ||
                person.InCombat || person.AutoVolley)
            {
                person.PursuitOrigin=null;
                return;
            }
            // Measure from the place the unit left its route. Hits, panic
            // and a legitimate close fight should finish before resuming.
            if (person.IsAirborne || person.GroundShoved || person.IsPanicking || person.OrderSuspended ||
                person.DoorwayClashTurn>=0 || HoldingPlayerCast(person)) return;
            person.PursuitOrigin??=(person.X,person.Z,TickNumber);
            var first=person.PursuitOrigin.Value;
            if (target.IsAlive && !target.IsInvisible && !Allied(target.Tribe,person.Tribe) && !target.IsInsideHut &&
                !target.IsDrowning && target.Boat==null && TickNumber-first.Turn<6*TicksPerSecond &&
                CellDistance(first.X,first.Z,target.X,target.Z)<=5*5 &&
                CellDistance(first.X,first.Z,person.X,person.Z)<=5*5) return;
            CancelAttack(person);
            person.PursuitOrigin=null;
            person.SearchAgain=TickNumber+TicksPerSecond;
        }
    }
}
