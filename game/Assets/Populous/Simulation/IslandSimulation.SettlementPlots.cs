using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed partial class DakiniBuilding
    {
        private readonly (int left,int top,int width,int depth,ulong points) Foundation;
        private int PointX(int i,int size) => GridRoutes.Wrap(X+Foundation.left+i%Foundation.width,size);
        private int PointZ(int i,int size) => GridRoutes.Wrap(Z+Foundation.top+i/Foundation.width,size);

        internal bool FoundationPollDue(int turn)
        {
            int start=Settlement?.Construction.FoundationReadyTurn ?? 0;
            return ((turn-Math.Max(0,start))&3)==0;
        }

        internal bool TouchesGround(HashSet<int> vertices,int size)
        {
            for (int i=0;i<Foundation.width*Foundation.depth;i++)
            {
                if ((Foundation.points&(1UL<<i))==0) continue;
                if (vertices.Contains(PointZ(i,size)*size+PointX(i,size))) return true;
            }
            if (Settlement?.IsBoatyard==true)
            {
                for (int row=0;row<6;row++)
                for (int col=0;col<6;col++)
                {
                    var (x,z)=SlipwayPoint(row,col,size);
                    if (vertices.Contains(z*size+x)) return true;
                }
            }
            return false;
        }

        internal int? FoundationAltitude;
        internal int CollapseTurn=-1, CollapseStage;

        internal bool SettleGround(IPlayfield land,int turn,out bool moved,bool checkSupport=false)
        {
            var area=Foundation;
            int vertices=area.width*area.depth;
            int sum=0,count=0,flooded=0,unsupported=0,low=int.MaxValue,high=int.MinValue;
            for (int i=0;i<vertices;i++)
            {
                if ((area.points&(1UL<<i))==0) continue;
                int h=land.GetHeight(PointX(i,land.Size),PointZ(i,land.Size));
                sum+=h;
                if (h<=land.WaterHeight) flooded++;
                if (h<=land.WaterHeight+1) unsupported++;
                low=Math.Min(low,h);
                high=Math.Max(high,h);
                count++;
            }
            bool dock=Settlement?.IsBoatyard==true;
            int mean=dock ? land.WaterHeight+1 : Math.Max(land.WaterHeight+1,sum/count);
            moved=false;
            // A split plot can have every corner within 200 of the mean
            // while straddling a sheer drop. Match the placement tolerance
            // across the actual supporting vertices. Piers use a graded slipway.
            bool lostBank=unsupported>=2 && unsupported*4>=count && high-low>64;
            if(checkSupport && !dock && (high-low>160 || unsupported*2>=count || lostBank))
            {
                FoundationAltitude??=Settlement?.Construction.TargetHeight??mean;
                return MarkCollapse(turn);
            }
            FoundationAltitude=mean;
            if (!dock && flooded*8>count*5) return MarkCollapse(turn);
            // EE grades in map-row order. Points before the first unstable one still move on the collapse turn.
            for (int i=0;i<vertices;i++)
            {
                if ((area.points&(1UL<<i))==0) continue;
                int x=PointX(i,land.Size),z=PointZ(i,land.Size);
                int height=land.GetHeight(x,z);
                int target=dock ? Settlement.Construction.GradingTarget(i) : mean;
                int delta=target-height;
                if (Math.Abs(delta)>200) return MarkCollapse(turn);
                if (delta==0) continue;
                if (height<=land.WaterHeight) continue;
                land.SetHeight(x,z,height+Math.Clamp(delta,-2,2));
                moved=true;
            }
            if (flooded>0)
            {
                // Shore reclassification includes the quads around the graded plot.
                for (int dz=area.top-1;dz<=area.top+area.depth;dz++)
                for (int dx=area.left-1;dx<=area.left+area.width;dx++)
                    moved|=TerrainSurface.RefreshCoast(land,X+dx,Z+dz);
            }
            return moved;
        }

        internal bool MarkCollapse(int turn)
        {
            CollapseTurn=turn+1;
            CollapseStage=Stage;
            return true;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly HashSet<int> disturbedVertices = new HashSet<int>();
        private readonly List<DakiniBuilding> settlingFoundations = new List<DakiniBuilding>();
        private readonly Queue<DwellingSite> markedDocksAtRisk = new();
        internal event Action<DakiniBuilding> FoundationGaveWay;

        internal bool LostMarkedGround(DwellingSite site)
        {
            var hut=site.Construction;
            for (int i=0;i<hut.Ground.width*hut.Ground.depth;i++)
            {
                if ((hut.Ground.points&(1UL<<i))==0) continue;
                int x=hut.PointX(i,world.Size),z=hut.PointZ(i,world.Size);
                if (!hut.OccupiesPlot(x,z,world.Size)) continue;
                if (IsScorched(x,z) || !site.IsBoatyard && TrainingHutPlacement.NextToOpenWater(world,x,z)) return true;
                // A marked plan tolerates a steep patch within 200 units of its
                // chosen height, and follows a level plateau through a larger rise.
                if (Math.Abs(world.GetHeight(x,z)-hut.TargetHeight)<=200) continue;
                var (low,high)=FoundationHeights(x,z,2);
                if (high-low>160) return true;
            }
            return false;
        }

        private bool AdvanceDisturbedFoundations()
        {
            bool changed=false;
            // On Inferno the marked Boat Hut outlasts its last viable shore by one turn.
            while (markedDocksAtRisk.Count>0)
            {
                var dock=markedDocksAtRisk.Dequeue();
                if (dock.AssaultTarget?.IsMarkedPlan!=true || dock.AssaultTarget.Destroyed ||
                    DockCoast(dock.X,dock.Z,dock.Orientation)==HutPlacementReason.None) continue;
                RemoveSettlement(dock);
                changed=true;
            }
            if (disturbedVertices.Count>0)
            {
                for (int i=dwellings.Count-1;i>=0;i--)
                {
                    var plan=dwellings[i];
                    if (plan.AssaultTarget?.IsMarkedPlan!=true ||
                        !plan.AssaultTarget.TouchesGround(disturbedVertices,world.Size)) continue;
                    if (LostMarkedGround(plan))
                    {
                        RemoveSettlement(plan);
                        changed=true;
                    }
                    else if (plan.IsBoatyard && DockCoast(plan.X,plan.Z,plan.Orientation)!=HutPlacementReason.None)
                        markedDocksAtRisk.Enqueue(plan);
                }
                foreach (var site in raisedBuildings)
                {
                    if (site.Destroyed || site.IsPrison || site.Settlement?.IsGuardPost==true ||
                        settlingFoundations.Contains(site)) continue;
                    if (site.TouchesGround(disturbedVertices,world.Size)) settlingFoundations.Add(site);
                }
                disturbedVertices.Clear();
            }

            for (int i=0;i<settlingFoundations.Count;)
            {
                var site=settlingFoundations[i];
                if (site.CollapseTurn==TickNumber && !site.Destroyed)
                {
                    site.Collapse(TickNumber);
                    if(OnShores)FoundationGaveWay?.Invoke(site);
                }
                if (!site.Destroyed)
                {
                    bool dock=site.Settlement?.IsBoatyard==true;
                    if (dock && site.ChannelStart>=0) changed|=site.ClearSlipway(world,TickNumber);
                    // Each building polls on its own four-turn clock.
                    if (site.CollapseTurn>TickNumber || !site.FoundationPollDue(TickNumber))
                    {
                        i++;
                        continue;
                    }
                    bool settling=site.SettleGround(world,TickNumber,out bool moved,checkSupport:OnShores);
                    changed|=moved;
                    if (site.CollapseTurn==TickNumber+1) ReleaseRoofOccupants(site.Settlement);
                    else if (dock && site.ChannelStart<0) site.CheckSlipway(world,TickNumber,moved);
                    if (settling || site.ChannelStart>=0)
                    {
                        i++;
                        continue;
                    }
                    site.FoundationAltitude=null;
                }
                settlingFoundations.RemoveAt(i);
            }
            return changed;
        }

        private bool[] reincarnationGround;
        private int[][] settlementClaims;
        private int[] settlementClearance;
        private int[] markedFoundations;

        private int settlementSerial;
        private void RegisterSettlement(DwellingSite site)
        {
            site.Serial=++settlementSerial;
            dwellings.Add(site);
            ChangePlanClearance(site,1);
        }

        private bool UnregisterSettlement(DwellingSite site)
        {
            if (!dwellings.Remove(site)) return false;
            if (site.Construction.Stage>=0 && !site.IsGuardPost) MarkSpellTerritory(site,false);
            if (site.AssaultTarget!=null) settlingFoundations.Remove(site.AssaultTarget);
            site.AssaultTarget?.RemoveFoundation();
            ChangePlanClearance(site,-1);
            return true;
        }

        private void ChangePlanClearance(DwellingSite site,int delta)
        {
            settlementClearance??=new int[world.Size*world.Size];
            markedFoundations??=new int[world.Size*world.Size];
            // The native cursor reserves one square beyond each solid building cell
            // from the instant a plan is marked. No timber or claim is required.
            BuildingPlots.VisitFootprint(site.PlanModel,site.Orientation,(dx,dz)=>
            {
                markedFoundations[GridRoutes.Wrap(site.Z+dz,world.Size)*world.Size+
                    GridRoutes.Wrap(site.X+dx,world.Size)]+=delta;
                for (int oz=-1;oz<=1;oz++)
                for (int ox=-1;ox<=1;ox++)
                    settlementClearance[GridRoutes.Wrap(site.Z+dz+oz,world.Size)*world.Size+
                        GridRoutes.Wrap(site.X+dx+ox,world.Size)]+=delta;
            });
        }

        private bool ReservedForPlan(int x,int z) =>
            settlementClearance!=null && settlementClearance[z*world.Size+x]>0;

        private bool OnMarkedFoundation(int x,int z) =>
            markedFoundations!=null && markedFoundations[z*world.Size+x]>0;

        private int NeighbouringPlans(int model,int orientation,int x,int z)
        {
            if (settlementClearance==null && world.Buildings.Revision==0) return 0;
            int blocked=0;
            BuildingPlots.VisitFootprint(model,orientation,(dx,dz)=>
            {
                int cx=GridRoutes.Wrap(x+dx,world.Size),cz=GridRoutes.Wrap(z+dz,world.Size);
                if (ReservedForPlan(cx,cz) || world.Buildings.Contains(cx,cz))
                    blocked|=1<<((Math.Sign(dz)+1)*3+Math.Sign(dx)+1);
            });
            return blocked;
        }

        internal void ReserveReincarnationSites()
        {
            reincarnationGround=new bool[world.Size*world.Size];
            settlementClaims=new int[TribeSlots][];
            for (int owner=0;owner<TribeSlots;owner++) settlementClaims[owner]=new int[world.Size*world.Size];
            void Reserve(SimUnit shaman)
            {
                var home=tribalHomes[(int)shaman.Tribe];
                int x=GridRoutes.Nearest(home.x,world.Size),z=GridRoutes.Nearest(home.z,world.Size);
                TrainingHutPlacement.Stamp(reincarnationGround,world.Size,x,z,4,true);
                for (int dz=-4;dz<=4;dz++)
                for (int dx=-4;dx<=4;dx++)
                    if (Math.Abs(dx)+Math.Abs(dz)!=8) ExtendSettlementLand(shaman.Tribe,x+dx,z+dz,1);
            }
            Reserve(Shaman);
            foreach (var person in enemies)
                if (person.Role==UnitRole.Shaman) Reserve(person);
        }

        // A cell in the proposed footprint must reach within four squares of an
        // owned building cell. An unfinished foundation and a Guard Post give no land.
        private void ExtendSettlementLand(Tribe owner,int x,int z,int delta)
        {
            var claims=settlementClaims[(int)owner];
            for (int dz=-4;dz<=4;dz++)
            for (int dx=-4;dx<=4;dx++)
                claims[GridRoutes.Wrap(z+dz,world.Size)*world.Size+GridRoutes.Wrap(x+dx,world.Size)]+=delta;
        }

        private void ChangeSettlementClaim(DwellingSite site,int delta)
        {
            if (settlementClaims==null || site.IsGuardPost) return;
            VisitSettlementFootprint(site.PlanModel,site.Orientation,
                (dx,dz)=>ExtendSettlementLand(site.Tribe,site.X+dx,site.Z+dz,delta));
        }

        private bool HasSettlementLand(Tribe owner,int model,int x,int z,int orientation)
        {
            if (settlementClaims==null || model==4) return true;
            var claims=settlementClaims[(int)owner];
            bool near=false;
            // A dock may anchor up to six squares from owned ground. The ordinary
            // claim map already accounts for four. The offshore slipway grants no reach.
            int extra=model is 13 or 14 ? 2 : 0;
            BuildingPlots.VisitFootprint(model,orientation,(dx,dz)=>
            {
                for (int oz=-extra;oz<=extra && !near;oz++)
                for (int ox=-extra;ox<=extra && !near;ox++)
                    near=claims[GridRoutes.Wrap(z+dz+oz,world.Size)*world.Size+GridRoutes.Wrap(x+dx+ox,world.Size)]>0;
            });
            return near;
        }

        internal Tribe? ReincarnationOwner(int x,int z)
        {
            if(reincarnationGround==null || !reincarnationGround[GridRoutes.Wrap(z,world.Size)*world.Size+GridRoutes.Wrap(x,world.Size)])
                return null;
            for(int i=0;i<tribalHomes.Length;i++)
            {
                var home=tribalHomes[i];
                if(Math.Abs(GridRoutes.Delta(home.x,x,world.Size))<=4 && Math.Abs(GridRoutes.Delta(home.z,z,world.Size))<=4)
                    return (Tribe)i;
            }
            return null;
        }

        // Original building permission tests map bit 0x10000 across a different
        // footprint for each model. BlockedCells projects that footprint onto the 3x3 cursor.
        private int ReincarnationOverlap(int model,int x,int z,int orientation)
        {
            if (reincarnationGround==null) return 0;
            int result=0;
            void Block(int dx,int dz)
            {
                int cx=GridRoutes.Wrap(x+dx,world.Size),cz=GridRoutes.Wrap(z+dz,world.Size);
                if (reincarnationGround[cz*world.Size+cx])
                    result|=1<<((Math.Sign(dz)+1)*3+Math.Sign(dx)+1);
            }
            VisitSettlementFootprint(model,orientation,Block);
            return result;
        }

        private static void VisitSettlementFootprint(int model,int orientation,Action<int,int> visit) =>
            BuildingPlots.VisitFootprint(model,orientation,visit,includeSlipway:true);

        private void PrepareTreeClearing(TrainingHut hut,int model)
        {
            VisitSettlementFootprint(model,hut.Orientation,(dx,dz)=>
            {
                int x=GridRoutes.Wrap(hut.X+dx,world.Size),z=GridRoutes.Wrap(hut.Z+dz,world.Size);
                foreach (var tree in woodSources)
                    if (!tree.IsLoose && tree.X==x && tree.Z==z && tree.Wood>=100)
                        hut.ClearingTrees.Add((tree,x,z));
            });
            // Two original Blue Temples stored their cleared trees three cells behind the
            // centre. Other land buildings stage timber outside the back of the footprint.
            var facing=TrainingHut.Facing(hut.Orientation,false);
            int distance=model is 5 or 8 ? 3 : 2;
            hut.StashX=GridRoutes.Wrap(hut.X-facing.x*distance,world.Size);
            hut.StashZ=GridRoutes.Wrap(hut.Z-facing.z*distance,world.Size);
        }

        private static bool ClearingNeeded((WoodSource tree,int x,int z) entry) =>
            entry.tree.X==entry.x && entry.tree.Z==entry.z && !entry.tree.Unavailable && entry.tree.Wood>=100;

        private bool PendingTreeClearing(TrainingHut hut)
        {
            foreach (var entry in hut.ClearingTrees)
                if (ClearingNeeded(entry)) return true;
            return false;
        }

        private bool ClearFootprintTree(SimUnit unit,TrainingHut hut)
        {
            foreach (var entry in hut.ClearingTrees)
            {
                var tree=entry.tree;
                if (!ClearingNeeded(entry) || tree.Wood-tree.Reserved<100 || !CanReachCell(unit,tree.X,tree.Z)) continue;
                unit.TimberX=hut.StashX;
                unit.TimberZ=hut.StashZ;
                if (!CanReachCell(unit,unit.TimberX,unit.TimberZ))
                {
                    unit.TimberX=hut.ApproachX;
                    unit.TimberZ=hut.ApproachZ;
                }
                unit.BringingWoodToSite=true;
                unit.Source=tree;
                tree.Reserved+=100;
                unit.Stop();
                Work(unit,HutWorkAction.WalkToTree);
                return true;
            }
            return false;
        }
    }
}
