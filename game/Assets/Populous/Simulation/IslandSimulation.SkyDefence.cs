namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal SummonedAngel DragonById(int id)
        {
            foreach (var angel in angels) if (angel.Id==id && angel.Alive) return angel;
            return null;
        }

        // The target may travel several cells before the host executes
        // this click. Never redirect a missed order to a different dragon.
        private bool SkyBolt(int id,bool autoCast)
        {
            var target=DragonById(id);
            if(target==null || Allied(target.Tribe,Commander))return false;
            if(CheckLightningTarget(target.X,target.Z)==CastTarget.OutOfRange)
                return ApproachPlayerSpell(3,target.X,target.Z,autoCast,target);
            return AimLightning(target.X,target.Z,target);
        }

        private bool FocusDragon(SimUnit shooter,int id)
        {
            if (!CanCommandUnit(shooter) || shooter.IsGhost || shooter.Role!=UnitRole.Firewarrior ||
                shooter.IsInsideHut && !shooter.InGuardTower || shooter.IsPanicking) return false;
            var dragon=DragonById(id);
            if (dragon==null || Allied(dragon.Tribe,shooter.Tribe)) return false;
            ClearCurrentOrder(shooter,castFromTower:true);
            shooter.Stop();
            shooter.HoldingGround=false;
            shooter.CommandList=null;
            shooter.SkyTarget=dragon;
            shooter.HasAttackOrder=true;
            return true;
        }

        private bool DefendSky(SimUnit shooter)
        {
            if (!shooter.IsAlive || shooter.ListeningTo!=null || shooter.GroundShoved || shooter.IsAirborne ||
                shooter.InCombat || shooter.IsPanicking || shooter.IsInsideHut && !shooter.InGuardTower) return false;
            float range=shooter.InGuardTower ? 9 : 6.25f;
            if(OnShores)range+=VolleyElevationBonus(TerrainSurface.CasterAltitude(world,shooter));
            var target=shooter.SkyTarget;
            if (target!=null)
            {
                if (!target.Alive || Allied(shooter.Tribe,target.Tribe))
                {
                    CancelAttack(shooter);
                    shooter.Stop();
                    return false;
                }
                if (CellDistance(shooter.X,shooter.Z,target.X,target.Z)>range*range)
                {
                    if (shooter.Boat==null && !shooter.InGuardTower && !shooter.HoldingGround &&
                        (!shooter.HasDestination || (TickNumber&7)==0))
                    {
                        int x=GridRoutes.Nearest(target.X,world.Size),z=GridRoutes.Nearest(target.Z,world.Size);
                        if (TryMoveCell(ref x,ref z)) SetMoveGoal(shooter,x,z);
                    }
                    return true;
                }
                shooter.Stop();
            }
            else
            {
                if (shooter.HasAttackOrder && !shooter.AutoVolley || shooter.HasDestination ||
                    TickNumber<shooter.NextFireTurn) return false;
                target=SkyAt(shooter.Tribe,shooter.X,shooter.Z,range);
                if (target==null) return false;
            }
            Face(shooter,target.X,target.Z);
            if (TickNumber>=shooter.NextFireTurn) ReleaseVolley(shooter,null,target);
            return true;
        }
    }
}
