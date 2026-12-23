using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool ManualTimber, BringingWoodToSite;
        internal DwellingSite SupplySite;
        internal int TimberX, TimberZ, SetDownTurn;
    }

    public sealed partial class IslandSimulation
    {
        internal event Action<SimUnit,string> ManualWoodSound;

        internal bool OrderGatherWood(SimUnit unit,WoodSource source)
        {
            if (!IsFourTribeMatch || !CanCommandUnit(unit) || unit.Role!=UnitRole.Brave || unit.IsGhost ||
                unit.Boat!=null || unit.IsInsideHut || unit.InCombat || source==null || source.Wood<100 || source.SinkTurn>=0 || source.Flight!=null ||
                !woodSources.Contains(source) || !CanReachCell(unit,source.X,source.Z)) return false;
            if (unit.ManualTimber && unit.Source==source) return true;
            if (source.Burning || source.Wood-source.Reserved+(unit.Source==source ? 100 : 0)<100)
            {
                WoodSource other=null;
                float bestSquared=9;
                foreach (var tree in woodSources)
                {
                    if (tree.Unavailable || tree.IsLoose!=source.IsLoose || tree.Wood-tree.Reserved<100) continue;
                    if (source.IsLoose && (source.X!=tree.X || source.Z!=tree.Z)) continue;
                    float d=CellDistance(tree.X,tree.Z,source.X,source.Z);
                    if (d>bestSquared || !CanReachCell(unit,tree.X,tree.Z)) continue;
                    other=tree;bestSquared=d;
                }
                if (other==null) return false;
                source=other;
            }
            BeginTimberTrip(unit,source);
            return true;
        }

        private void BeginTimberTrip(SimUnit unit,WoodSource source)
        {
            ClearCurrentOrder(unit);
            unit.Stop();
            unit.ManualTimber=true;
            unit.Source=source;
            source.Reserved+=100;
            Work(unit,HutWorkAction.WalkToTree);
            SetMoveGoal(unit,source.X,source.Z);
        }

        private void HarvestReservedWood(SimUnit unit)
        {
            var source=unit.Source;
            source.Wood-=100;
            if (IsFourTribeMatch && !source.IsLoose && source.Wood<100)
            {
                source.Wood=0;
                source.SaplingTurn=TickNumber+2500;
            }
            unit.WoodCarrying=100;
            ReleaseWork(unit);
            unit.Stop();
            Work(unit,HutWorkAction.Carry);
        }

        private void CancelManualTimber(SimUnit unit)
        {
            if (!unit.ManualTimber) return;
            unit.ManualTimber=false;
            unit.SupplySite=null;
            unit.SetDownTurn=0;
            ReleaseWork(unit);
            if (unit.WoodCarrying>0) SetDownTimber(unit);
            Work(unit,HutWorkAction.None);
        }

        private void SetDownTimber(SimUnit unit)
        {
            DropWood(unit);
            ManualWoodSound?.Invoke(unit,"DROP_WOOD");
        }

        private void CarryWoodTo(SimUnit unit,int x,int z)
        {
            unit.TimberX=x;
            unit.TimberZ=z;
            unit.SetDownTurn=0;
            SetMoveGoal(unit,x,z);
        }

        private void AdvanceManualTimber(SimUnit unit)
        {
            if (!unit.ManualTimber || !unit.IsAlive || unit.InCombat || unit.IsAirborne || unit.GroundShoved || unit.OrderSuspended) return;
            var source=unit.Source;
            if (unit.WorkAction==HutWorkAction.WalkToTree)
            {
                if (!AtCell(unit,source.X,source.Z)) return;
                Work(unit,HutWorkAction.Chop,source.IsLoose ? 2 : 19);
                HutWorkSound?.Invoke(unit,HutWorkAction.Chop);
                if (source.IsLoose) ManualWoodSound?.Invoke(unit,"LIFT_WOOD");
                return;
            }
            if (unit.WorkAction==HutWorkAction.Chop)
            {
                if (TickNumber<unit.NextHutAction)
                {
                    if (source.IsLoose) ManualWoodSound?.Invoke(unit,"LIFT_WOOD");
                    return;
                }
                HarvestReservedWood(unit);
                if (unit.SupplySite!=null && dwellings.Contains(unit.SupplySite))
                {
                    var hut=unit.SupplySite.Construction;
                    CarryWoodTo(unit,hut.ApproachX,hut.ApproachZ);
                    return;
                }
                if(unit.SupplySite==null && JoinNearbyPlan(unit,true))return;
                // Without a nearby plan, clear the tree before setting down the load.
                // A later ground order can redirect the same carried bundle.
                int x=source.X,z=source.Z;
                if (!source.IsLoose)
                {
                    int start=(TickNumber+source.X+source.Z)&7;
                    for (int i=0;i<GroupMoveSteps.Length;i++)
                    {
                        var step=GroupMoveSteps[(start+i)&7];
                        int nx=GridRoutes.Wrap(x+step.x,world.Size),nz=GridRoutes.Wrap(z+step.z,world.Size);
                        if (!GridRoutes.CanTraverse(world,x,z,nx,nz) || world.Buildings.Contains(nx,nz)) continue;
                        x=nx;z=nz;break;
                    }
                }
                CarryWoodTo(unit,x,z);
                return;
            }
            if (!AtCell(unit,unit.TimberX,unit.TimberZ)) return;
            if (unit.SetDownTurn==0) unit.SetDownTurn=TickNumber+9;
            if (TickNumber<unit.SetDownTurn) return;
            CancelManualTimber(unit);
        }
    }
}
