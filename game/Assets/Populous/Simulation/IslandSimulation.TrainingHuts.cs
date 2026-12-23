using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private readonly List<TrainingHut> huts = new List<TrainingHut>();
        private readonly List<WoodSource> woodSources = new List<WoodSource>();
        private readonly Dictionary<int, (int original, int graded)> hutGround = new Dictionary<int, (int, int)>();
        private TrainingHutPlacement hutPlacement;
        public IReadOnlyList<TrainingHut> TrainingHuts => huts;
        public IReadOnlyList<WoodSource> WoodSources => woodSources;
        public event Action<SimUnit, HutWorkAction> HutWorkSound;
        public event Action<SimUnit, SimUnit> WarriorTrained;

        internal void StartTrainingHuts(IReadOnlyList<(int x, int z, int wood)> trees, TrainingHutPlacement placement)
        {
            if (trees == null) throw new ArgumentNullException(nameof(trees));
            if (placement == null) throw new ArgumentNullException(nameof(placement));
            ResetTrainingHuts();
            hutPlacement = placement;
            foreach (var tree in trees)
                if (tree.wood > 0)
                    woodSources.Add(new WoodSource(GridRoutes.Wrap(tree.x, world.Size), GridRoutes.Wrap(tree.z, world.Size), tree.wood));
        }

        private void ResetTrainingHuts()
        {
            if (hutPlacement == null) return;
            foreach (var unit in braves)
            {
                if (unit.HutOrder != null) { CancelHutOrder(unit); unit.Stop(); }
                unit.WoodCarrying = 0;
                unit.DropWoodTurn = 0;
            }
            for (int i = 0; i < braves.Count; i++)
                if (braves[i].Role == UnitRole.Warrior)
                    braves[i] = new SimUnit(UnitRole.Brave, braves[i].X, braves[i].Z, world.Size, Tribe.Blue, this);
            foreach (var hut in huts)
                if (hut.Stage >= 0) world.Buildings.SetOccupied(hut.X, hut.Z, hut.ApproachX, hut.ApproachZ, false);
            foreach (var entry in hutGround)
            {
                int x = entry.Key % world.Size, z = entry.Key / world.Size;
                if (world.GetHeight(x, z) == entry.Value.graded) world.SetHeight(x, z, entry.Value.original);
            }
            hutGround.Clear();
            huts.Clear();
            woodSources.Clear();
            hutPlacement.ResetPlans();
            hutPlacement = null;
        }

        internal HutPlacementAssessment AssessTrainingHut(int x, int z, int orientation)
        {
            if (hutPlacement == null || Vault?.PlanUnlocked != true)
                return new HutPlacementAssessment(TrainingHutPlacement.AllCells, HutPlacementReason.Unavailable);
            return hutPlacement.Assess(x, z, orientation);
        }

        public bool CanPlaceTrainingHut(int x, int z, int orientation) =>
            AssessTrainingHut(x, z, orientation).BlockedCells == 0;

        public TrainingHut PlaceTrainingHut(int x, int z, int orientation)
        {
            if (!CanPlaceTrainingHut(x, z, orientation)) return null;
            x = GridRoutes.Wrap(x, world.Size);
            z = GridRoutes.Wrap(z, world.Size);
            var hut = new TrainingHut(world, x, z, orientation, TickNumber);
            hutPlacement.AddPlan(x, z);
            huts.Add(hut);
            return hut;
        }

        private bool EligibleForHut(SimUnit unit, TrainingHut hut) => hut != null && huts.Contains(hut) &&
            CanCommandUnit(unit) && !unit.IsGhost && unit.Role == UnitRole.Brave && !unit.InCombat;

        public bool OrderBuild(SimUnit unit, TrainingHut hut)
        {
            if (!EligibleForHut(unit, hut) || hut.Complete) return false;
            if (unit.HutOrder == hut) return true;
            if (hut.Workers.Count >= 16) return false;
            AssignConstructionWorker(unit,hut);
            return true;
        }

        private void AssignConstructionWorker(SimUnit unit,TrainingHut hut)
        {
            bool hasLoad=unit.ManualTimber && unit.WoodCarrying>0;
            if (hasLoad) { unit.ManualTimber=false; unit.SupplySite=null; unit.SetDownTurn=0; }
            PrepareHutOrder(unit,hut);
            if (hut.IsDwelling)
            {
                // The same original craftsman collected the first load when the same
                // four build orders were issued in three different orders.
                var roster=unit.Tribe==Tribe.Blue ? braves : enemies;
                int rank=roster.IndexOf(unit);
                int at=hut.Workers.FindIndex(worker=>roster.IndexOf(worker)>rank);
                hut.Workers.Insert(at<0 ? hut.Workers.Count : at,unit);
            }
            else hut.Workers.Add(unit);
            unit.BringingWoodToSite=hasLoad;
            if (!hasLoad && hut.Stage<0 && hut.IsDwelling && hut.TimberPoint is {} centre)
            {
                // EE's build command gives each worker a point a quarter cell from the plan centre.
                double bearing=dwellingApproach.Next(2048)*Math.PI/1024;
                unit.PlanArrivalX=GridRoutes.Wrap(centre.x+(float)Math.Sin(bearing)*.25f,world.Size);
                unit.PlanArrivalZ=GridRoutes.Wrap(centre.z+(float)Math.Cos(bearing)*.25f,world.Size);
            }
            if (hasLoad)
            {
                unit.TimberX=hut.IsDwelling ? hut.ApproachX : GridRoutes.Wrap(2*hut.X-hut.ApproachX,world.Size);
                unit.TimberZ=hut.IsDwelling ? hut.ApproachZ : GridRoutes.Wrap(2*hut.Z-hut.ApproachZ,world.Size);
                if (!CanReachCell(unit,unit.TimberX,unit.TimberZ))
                {
                    unit.TimberX=hut.ApproachX;
                    unit.TimberZ=hut.ApproachZ;
                }
            }
            Work(unit,hasLoad ? HutWorkAction.Carry : HutWorkAction.WalkToBuild);
        }

        public bool OrderTrain(SimUnit unit, TrainingHut hut)
        {
            if (!EligibleForHut(unit, hut) || !hut.Complete) return false;
            if (unit.HutOrder == hut) return true;
            PrepareHutOrder(unit, hut);
            hut.Queue.Add(unit);
            Work(unit, HutWorkAction.Queue);
            return true;
        }

        public SimUnit OrderIdleBraveToTrain(TrainingHut hut)
        {
            if (hut == null || !hut.Complete || !huts.Contains(hut)) return null;
            var candidates = new List<(float distance, int rosterIndex)>();
            for (int i = 0; i < ActiveBraveCount; i++)
            {
                var unit = braves[i];
                if (!IsUnassignedBrave(unit) || unit.HoldFromRecruitment || unit.DropWoodTurn > 0) continue;
                candidates.Add((CellDistance(unit.X, unit.Z, hut.ApproachX, hut.ApproachZ), i));
            }
            if (candidates.Count == 0) return null;
            candidates.Sort();
            var starts = new int[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                var unit = braves[candidates[i].rosterIndex];
                int x = GridRoutes.Nearest(unit.X, world.Size), z = GridRoutes.Nearest(unit.Z, world.Size);
                world.Buildings.Redirect(ref x, ref z);
                starts[i] = z * world.Size + x;
            }
            int pick = GridRoutes.FirstReachableStart(world, hut.ApproachX, hut.ApproachZ, starts);
            if (pick < 0) return null;
            var recruit = braves[candidates[pick].rosterIndex];
            return OrderTrain(recruit, hut) ? recruit : null;
        }

        public bool TryResolveRallyCell(int x, int z, out (int x, int z) goal)
        {
            goal = default;
            if (!TryMoveCell(ref x, ref z)) return false;
            if (world.Buildings.Redirect(ref x, ref z) && world.GetHeight(x, z) <= world.WaterHeight) return false;
            goal = (x, z);
            return true;
        }

        internal bool RallyDestination(DwellingSite site,int x,int z,out (int x,int z) goal)
        {
            if(site.IsBoatyard || site.IsBalloonHut)
            {
                // Ships resolve dry destinations to a beach when launched.
                goal=(GridRoutes.Wrap(x,world.Size),GridRoutes.Wrap(z,world.Size));
                return true;
            }
            return TryResolveRallyCell(x,z,out goal);
        }

        public bool SetRallyPoint(TrainingHut hut, (int x, int z)? cell) => SetFlag(hut,cell,false);

        private bool SetFlag(TrainingHut hut,(int x,int z)? cell,bool toShaman)
        {
            if(hut==null || SkirmishEnded || toShaman && !OnShores)return false;
            if(IsFourTribeMatch)
            {
                var site=dwellings.Find(d=>d.Construction==hut);
                if(site==null || site.Tribe!=Commander || site.Dismantling || site.IsGuardPost)return false;
                if(toShaman && !site.CanRallyGuards)return false;
                if(cell is {} pin)
                {
                    if(!RallyDestination(site,pin.x,pin.z,out var goal))return false;
                    cell=goal;
                }
            }
            else
            {
                if(!hut.Complete || !huts.Contains(hut))return false;
                if(cell is {} pin)
                {
                    if(!TryResolveRallyCell(pin.x,pin.z,out var goal))return false;
                    cell=goal;
                }
            }
            hut.RallyPoint=cell;
            hut.RallyToShaman=toShaman;
            return true;
        }

        private bool MusterAtFlag(SimUnit unit,TrainingHut hut)
        {
            if(unit.CommandList!=null || !OnShores && unit.Tribe!=Tribe.Blue)return false;
            using var authority=As(unit.Tribe);
            if(hut.RallyToShaman)return AssignGuard(unit,Leader,fromFlag:true);
            return hut.RallyPoint is {} target && OrderGatheringMove(unit,target.x,target.z);
        }

        private void PrepareHutOrder(SimUnit unit, TrainingHut hut)
        {
            ClearCurrentOrder(unit);
            if (unit.DropWoodTurn > 0) DropWood(unit);
            unit.Stop();
            unit.HutOrder = hut;
            unit.NextGatherTurn = 0;
        }

        private void Work(SimUnit unit, HutWorkAction action, int wait = 0)
        {
            unit.WorkAction = action;
            if (action!=HutWorkAction.ClearFriendlyPerson) unit.PlotVisitor=null;
            unit.WorkActionTurn = TickNumber;
            unit.NextHutAction = TickNumber + wait;
            unit.AtSchoolFront = false;
            unit.DoorStep = false;
        }

        private void CancelHutOrder(SimUnit unit, bool planDeleted = false)
        {
            if (unit.BirthHouse!=null)
            {
                unit.BirthHouse.Emerging.Remove(unit);
                unit.BirthHouse=null;
            }
            CancelManualTimber(unit);
            unit.BringingWoodToSite=false;
            if (unit.Residence != null)
            {
                if (unit.Sheltered)
                {
                    unit.X=unit.Residence.Construction.ExitX;
                    unit.Z=unit.Residence.Construction.ExitZ;
                }
                if (unit.Residence.StockCollector == unit) unit.Residence.StockCollector = null;
                unit.Residence.Occupants.Remove(unit);
                unit.Residence = null;
                unit.Sheltered = false;
            }
            var hut = unit.HutOrder;
            if (hut == null)
            {
                if (!unit.IsAlive && unit.WoodCarrying > 0) DropWood(unit);
                return;
            }
            ReleaseWork(unit);
            hut.Workers.Remove(unit);
            hut.Queue.Remove(unit);
            if (hut.Trainee == unit) { hut.Trainee = null; hut.TrainingMana = 0; }
            if (unit.WoodCarrying > 0)
            {
                // In the ordinary PA17 observation the carrier kept its load on turns
                // 572..608 and deposited a single pile on 609.
                if (planDeleted) unit.DropWoodTurn = TickNumber + 37;
                else DropWood(unit);
            }
            unit.HutOrder = null;
            Work(unit, HutWorkAction.None);
        }

        private void DropWood(SimUnit unit)
        {
            AddLooseTimber(GridRoutes.Nearest(unit.X,world.Size),GridRoutes.Nearest(unit.Z,world.Size),unit.WoodCarrying);
            unit.WoodCarrying = 0;
            unit.DropWoodTurn = 0;
        }

        private static void ReleaseWork(SimUnit unit)
        {
            if (unit.Source != null) { unit.Source.Reserved -= 100; unit.Source = null; }
            if (unit.GroundPoint >= 0) { unit.HutOrder.Graders[unit.GroundPoint] = null; unit.GroundPoint = -1; }
        }

        internal void AddLooseTimber(int x,int z,int wood)
        {
            if (wood>0) woodSources.Add(new WoodSource(GridRoutes.Wrap(x,world.Size),GridRoutes.Wrap(z,world.Size),wood,true));
        }

        private void RegrowTimber()
        {
            foreach (var tree in woodSources)
            {
                if (tree.SinkTurn>=0)
                {
                    if (TickNumber-tree.SinkTurn>=(tree.IsLoose ? 1 : 32)) tree.Wood=0;
                    continue;
                }
                if (tree.Burning) { ConsumeBurningTimber(tree); continue; }
                if (tree.IsLoose) continue;
                if (tree.SaplingTurn>=0 && TickNumber>=tree.SaplingTurn)
                {
                    // A felled Inferno tree returns 2,500 turns later at or beside its former cell.
                    for (int radius=0;radius<=2 && tree.SaplingTurn>=0;radius++)
                    {
                        for (int dz=-radius;dz<=radius && tree.SaplingTurn>=0;dz++)
                        for (int dx=-radius;dx<=radius;dx++)
                        {
                            if (Math.Max(Math.Abs(dx),Math.Abs(dz)) != radius) continue;
                            int x=GridRoutes.Wrap(tree.X+dx,world.Size), z=GridRoutes.Wrap(tree.Z+dz,world.Size);
                            if (world.Buildings.Contains(x,z) || IsScorched(x,z) || GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight ||
                                OnMarkedFoundation(x,z) ||
                                woodSources.Exists(other=>!other.IsLoose && other.Wood>0 && other.X==x && other.Z==z)) continue;
                            tree.X=x; tree.Z=z; tree.Wood=Math.Min(100,tree.Capacity); tree.SaplingTurn=-1; tree.BurnTurn=-1;
                            break;
                        }
                    }
                    if (tree.SaplingTurn>=0) tree.SaplingTurn=TickNumber+16;
                }
                else if ((TickNumber&15)==0 && tree.Wood>0 && tree.Wood<tree.Capacity)
                    tree.Wood=Math.Min(tree.Capacity,tree.Wood+2);
            }
        }

        private bool AdvanceHuts()
        {
            foreach (var unit in braves)
                if (unit.DropWoodTurn != 0 && TickNumber >= unit.DropWoodTurn) DropWood(unit);
            if (hutPlacement == null) return false;
            bool changed = false;
            int activeSchools = 0;
            foreach (var site in huts) if (site.Trainee != null) activeSchools++;
            foreach (var hut in huts)
            {
                if (hut.Complete) { AdvanceTraining(hut, activeSchools); continue; }
                if (TickNumber % 128 == 2 && hut.PlacedTurn <= TickNumber - 2) Recruit(hut);
                changed |= AdvanceConstruction(hut);
                if (hut.Complete)
                {
                    hutPlacement.FinishPlan(hut.X, hut.Z);
                    while (hut.WorkerCount > 0)
                    {
                        var builder = hut.Workers[hut.WorkerCount - 1];
                        CancelHutOrder(builder);
                        builder.Stop();
                    }
                }
            }
            return changed;
        }

        private bool AdvanceConstruction(TrainingHut hut,bool clearPlot=false)
        {
            bool changed = false;
            for (int i = 0; i < hut.Workers.Count; i++) changed |= AdvanceBuilder(hut.Workers[i], hut);
            if (hut.Stage < 0 && hut.WorkerCount > 0 && (hut.Wood >= 100 || clearPlot && ((TickNumber-hut.PlacedTurn)&15)==0) &&
                Graded(hut) && !PendingTreeClearing(hut))
            {
                if (clearPlot)
                {
                    if (!FoundationPlotClear(hut)) return changed;
                    hut.FoundationReadyTurn=TickNumber;
                }
                else if (hut.FoundationReadyTurn < 0) hut.FoundationReadyTurn = TickNumber + 48;
                if (TickNumber >= hut.FoundationReadyTurn)
                {
                    hut.Stage = 0;
                    world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,hut.PlanModel,hut.Orientation);
                    foreach (var school in huts)
                        if (school.RallyPoint is { } point)
                            school.RallyPoint = TryResolveRallyCell(point.x, point.z, out var goal) ? goal : null;
                    changed = true;
                }
            }
            if (hut.Stage >= 0) hut.Stage = Math.Min(4, hut.Wood * 4 / hut.RequiredWood);
            return changed;
        }

        private bool FoundationPlotClear(TrainingHut hut)
        {
            if (((TickNumber-hut.PlacedTurn)&15)!=0 ||
                hut.Workers.Exists(person=>person.GroundPoint>=0 || person.WorkAction==HutWorkAction.ClearFriendlyPerson))
                return false;
            var tribe=hut.Workers[0].Tribe;
            bool Visitor(SimUnit person) => person!=null && person.Tribe==tribe && person.IsAlive && !person.IsInsideHut &&
                !person.IsAirborne && person.Boat==null && person.HutOrder!=hut && hut.OccupiesPlot(person.X,person.Z,world.Size);
            var visitor=Visitor(Shaman) ? Shaman : (tribe==Tribe.Blue ? braves : enemies).Find(Visitor);
            if (visitor!=null)
            {
                foreach (var builder in hut.Workers)
                {
                    if (builder.Source!=null || builder.WoodCarrying>0 || builder.IsAirborne || builder.InCombat) continue;
                    builder.Stop();
                    builder.PlotVisitor=visitor;
                    Work(builder,HutWorkAction.ClearFriendlyPerson);
                    break;
                }
                return false;
            }
            if (hut.Wood<100) return false;
            bool clear=true;
            foreach (var person in hut.Workers)
            {
                if (!hut.OccupiesPlot(person.X,person.Z,world.Size)) continue;
                clear=false;
                if (person.WorkAction==HutWorkAction.VacatePlot || person.Source!=null || person.WoodCarrying>0 ||
                    person.IsAirborne || person.InCombat || !PlotExit(hut,person,out float x,out float z)) continue;
                person.Stop();
                person.WallX=x;
                person.WallZ=z;
                Work(person,HutWorkAction.VacatePlot);
            }
            if (clear)
                foreach (var person in hut.Workers)
                    if (person.WorkAction==HutWorkAction.VacatePlot) Work(person,HutWorkAction.WalkToWall);
            return clear;
        }

        private bool PlotExit(TrainingHut hut,SimUnit person,out float x,out float z)
        {
            double heading=dwellingApproach.Next(2048)*Math.PI/1024;
            for (int i=0;i<8;i++,heading+=Math.PI/4)
            {
                float dx=(float)Math.Sin(heading)*.25f, dz=(float)Math.Cos(heading)*.25f;
                x=person.X; z=person.Z;
                for (int step=0;step<20 && hut.OccupiesPlot(x,z,world.Size);step++)
                {
                    x=GridRoutes.Wrap(x+dx,world.Size);
                    z=GridRoutes.Wrap(z+dz,world.Size);
                }
                int cellX=GridRoutes.Nearest(x,world.Size),cellZ=GridRoutes.Nearest(z,world.Size);
                if (!hut.OccupiesPlot(x,z,world.Size) && !world.Buildings.Contains(cellX,cellZ) &&
                    GridRoutes.WalkHeight(world,cellX,cellZ)>world.WaterHeight) return true;
            }
            x=person.X; z=person.Z;
            return false;
        }

        private void ClearFriendlyPerson(SimUnit builder,TrainingHut hut)
        {
            var visitor=builder.PlotVisitor;
            if (visitor==null || !visitor.IsAlive || visitor.IsInsideHut || visitor.Boat!=null || visitor.HutOrder==hut ||
                !hut.OccupiesPlot(visitor.X,visitor.Z,world.Size))
            {
                if (TickNumber-builder.WorkActionTurn>=32) Work(builder,HutWorkAction.WaitForWork);
                return;
            }
            if (builder.IsAirborne || builder.GroundShoved) return;
            if (CellDistance(builder.X,builder.Z,visitor.X,visitor.Z)>1)
            {
                ApproachBuildingPoint(builder,GridRoutes.Nearest(visitor.X,world.Size),GridRoutes.Nearest(visitor.Z,world.Size),visitor.X,visitor.Z);
                return;
            }
            // A stationary native Firewarrior or Shaman receives a short walk order.
            // A passing marker patrol keeps its command and can cross the plot again.
            if (visitor.HasDestination || visitor.Patrol!=null || visitor.HutOrder!=null || visitor.IsAirborne ||
                visitor.InCombat || visitor.GroundShoved || !PlotExit(hut,visitor,out float x,out float z)) return;
            SetMoveGoal(visitor,GridRoutes.Nearest(x,world.Size),GridRoutes.Nearest(z,world.Size));
        }

        private void Recruit(TrainingHut hut,DwellingSite settlement=null)
        {
            int capacity=settlement?.BuilderCapacity ?? 12;
            var willing=OnShores && settlement!=null ? households[(int)settlement.Tribe].Followers : braves;
            int count=OnShores ? willing.Count : ActiveBraveCount;
            for (int i = 0; i < count && hut.WorkerCount < capacity; i++)
            {
                var unit = willing[i];
                if (unit.HoldFromRecruitment || !IsUnassignedBrave(unit)) continue;
                // Idle Braves in reach volunteer for a nearby construction or repair order.
                if (CellDistance(unit.X, unit.Z, hut.X, hut.Z) > 16 * 16 ||
                    !CanReachCell(unit, hut.ApproachX, hut.ApproachZ)) continue;
                if (settlement!=null) OrderBuild(unit,settlement);
                else OrderBuild(unit,hut);
            }
        }

        private float CellDistance(float x, float z, float tx, float tz)
        {
            float dx = GridRoutes.Delta(x, tx, world.Size), dz = GridRoutes.Delta(z, tz, world.Size);
            return dx * dx + dz * dz;
        }

        private GridRoutes.Reach walkingArea,returnArea;
        private bool CanReachCell(SimUnit unit, int x, int z)
        {
            int sx = GridRoutes.Nearest(unit.X, world.Size), sz = GridRoutes.Nearest(unit.Z, world.Size);
            world.Buildings.Redirect(ref sx, ref sz);
            return (walkingArea??=new GridRoutes.Reach(world)).From(sx,sz,x,z);
        }

        private bool Graded(TrainingHut hut)
        {
            for (int i = 0; i < hut.Graders.Length; i++)
                if (hut.NeedsGrading(i,world)) return false;
            return true;
        }

        public bool CancelTrainingHut(TrainingHut hut)
        {
            if (hut == null || hut.Stage != -1 || !huts.Remove(hut)) return false;
            while (hut.WorkerCount > 0)
            {
                var unit = hut.Workers[hut.WorkerCount - 1];
                CancelHutOrder(unit, true);
                unit.Stop();
            }
            // PA17 after 100 delivered wood removed the marker without spawning a wood pile.
            hutPlacement.RemovePlan(hut.X, hut.Z);
            return true;
        }

        private void UseTimber(SimUnit unit, TrainingHut hut)
        {
            hut.Wood+=unit.WoodCarrying;
            unit.WoodCarrying=0;
            unit.NextGatherTurn=TickNumber+(IsFourTribeMatch?12:96);
            Work(unit,HutWorkAction.WaitForWork,2);
        }

        private bool AdvanceBuilder(SimUnit unit, TrainingHut hut,bool repair=false)
        {
            if (!unit.IsAlive || unit.InCombat || unit.IsAirborne || unit.GroundShoved || unit.OrderSuspended || TickNumber < unit.NextHutAction) return false;
            switch (unit.WorkAction)
            {
                case HutWorkAction.EnterHouseToBuild:
                    if (!unit.IsAirborne && !unit.GroundShoved && hut.TimberPoint is {} centre &&
                        ApproachBuildingPoint(unit,hut.ApproachX,hut.ApproachZ,centre.x,centre.z))
                        ChooseHouseHammerPoint(unit,hut);
                    break;
                case HutWorkAction.WalkToHammer:
                    if (!unit.IsAirborne && !unit.GroundShoved && StepThroughBuilding(unit,unit.WallX,unit.WallZ))
                    {
                        var middle=hut.TimberPoint.Value;
                        Face(unit,middle.x,middle.z);
                        Work(unit,HutWorkAction.Build,dwellingApproach.Next(16,32));
                        HutWorkSound?.Invoke(unit,HutWorkAction.Build);
                    }
                    break;
                case HutWorkAction.LeaveForTimber:
                    if (!unit.IsAirborne && !unit.GroundShoved && StepThroughBuilding(unit,hut.ExitX,hut.ExitZ))
                        Work(unit,HutWorkAction.WalkToTree);
                    break;
                case HutWorkAction.ClearFriendlyPerson:
                    ClearFriendlyPerson(unit,hut);
                    break;
                case HutWorkAction.VacatePlot:
                    if (!unit.IsAirborne && !unit.GroundShoved &&
                        StepThroughBuilding(unit,unit.WallX,unit.WallZ) && OnShores &&
                        hut.OccupiesPlot(unit.X,unit.Z,world.Size))
                    {
                        // A final step shorter than .01 can still straddle the
                        // footprint. Finish the step to the approved outside point.
                        unit.X=unit.WallX;
                        unit.Z=unit.WallZ;
                    }
                    break;
                case HutWorkAction.WalkToTree:
                    // Walking inside a workshop moves the carrier past the
                    // door. A new tree can stand on that same approach cell.
                    if (OnShores && unit.AlreadyAtGoal(unit.Source.X,unit.Source.Z)) unit.Stop();
                    if (AtCell(unit, unit.Source.X, unit.Source.Z))
                    {
                        Work(unit, HutWorkAction.Chop, unit.Source.IsLoose ? 1 : 19);
                        if (!unit.Source.IsLoose) HutWorkSound?.Invoke(unit, HutWorkAction.Chop);
                    }
                    break;
                case HutWorkAction.Chop:
                    HarvestReservedWood(unit);
                    break;
                case HutWorkAction.Carry:
                    if (unit.BringingWoodToSite)
                    {
                        if (AtCell(unit,unit.TimberX,unit.TimberZ))
                        {
                            unit.BringingWoodToSite=false;
                            SetDownTimber(unit);
                            Work(unit,HutWorkAction.WaitForWork,18);
                        }
                        break;
                    }
                    if (AtTimberDrop(unit,hut))
                    {
                        // Keep this load reserved until two visible hammer
                        // strokes have fixed it. Cancellation still returns the wood.
                        if(repair)
                        {
                            unit.Stop();
                            Face(unit,hut.X,hut.Z);
                            Work(unit,HutWorkAction.Build,17);
                            HutWorkSound?.Invoke(unit,HutWorkAction.Build);
                        }
                        else UseTimber(unit,hut);
                    }
                    break;
                case HutWorkAction.WalkToGround:
                    int i = unit.GroundPoint;
                    var area=hut.Ground;
                    int gx=GridRoutes.Wrap(hut.X+area.left+Math.Min(i%area.width,area.width-2),world.Size);
                    int gz=GridRoutes.Wrap(hut.Z+area.top+Math.Min(i/area.width,area.depth-2),world.Size);
                    if (hut.IsDwelling)
                    {
                        // The worker approaches the ground vertex from inside the
                        // footprint, 128 native units along the selected diagonal.
                        bool right=i%area.width==area.width-1;
                        bool north=i/area.width==area.depth-1 || right && i/area.width>0;
                        float px=GridRoutes.Wrap(hut.PointX(i,world.Size)-.5f+(right ? -91 : 90)/512f,world.Size);
                        float pz=GridRoutes.Wrap(hut.PointZ(i,world.Size)-.5f+(north ? -91 : 90)/512f,world.Size);
                        if (ApproachBuildingPoint(unit,GridRoutes.Nearest(px,world.Size),GridRoutes.Nearest(pz,world.Size),px,pz))
                            Work(unit,HutWorkAction.Stomp,8);
                        break;
                    }
                    if (hut.IsBoatyard) { gx=hut.ApproachX; gz=hut.ApproachZ; }
                    if (AtCell(unit, gx, gz)) Work(unit, HutWorkAction.Stomp, 14);
                    break;
                case HutWorkAction.Stomp:
                    int x = hut.PointX(unit.GroundPoint, world.Size), z = hut.PointZ(unit.GroundPoint, world.Size);
                    int height = world.GetHeight(x, z);
                    int flatten=hut.IsDwelling ? 40 : 24;
                    int target=hut.GradingTarget(unit.GroundPoint);
                    int step=Math.Max(-flatten,Math.Min(flatten,target-height));
                    if (step != 0)
                    {
                        int point = z * world.Size + x;
                        int original = hutGround.TryGetValue(point, out var prior) && height == prior.graded ? prior.original : height;
                        hutGround[point] = (original, height + step);
                        world.SetHeight(x, z, height + step);
                        HutWorkSound?.Invoke(unit, HutWorkAction.Stomp);
                    }
                    if (height + step == target)
                    {
                        ReleaseWork(unit);
                        ChooseWork(unit, hut);
                        if (unit.WorkAction == HutWorkAction.WalkToGround) unit.NextHutAction += hut.IsDwelling ? 8 : 14;
                    }
                    else Work(unit, HutWorkAction.Stomp, 8);
                    return step != 0;
                case HutWorkAction.WalkToBuild:
                    if (hut.Stage<0 && hut.IsDwelling)
                    {
                        float arriveX=unit.PlanArrivalX,arriveZ=unit.PlanArrivalZ;
                        if (ApproachBuildingPoint(unit,GridRoutes.Nearest(arriveX,world.Size),GridRoutes.Nearest(arriveZ,world.Size),arriveX,arriveZ))
                            Work(unit,HutWorkAction.WaitForWork,(-TickNumber)&15);
                    }
                    else if (hut.PlanModel==4 && hut.Stage<0)
                    {
                        if (AtCell(unit,hut.X,hut.Z)) ChooseWork(unit,hut);
                    }
                    else if (AtDoor(unit, hut)) ChooseWork(unit, hut);
                    break;
                case HutWorkAction.Build when repair && unit.WoodCarrying>0:
                    UseTimber(unit,hut);
                    break;
                case HutWorkAction.Build:
                case HutWorkAction.WalkToWall:
                case HutWorkAction.WaitForWork:
                    ChooseWork(unit, hut);
                    break;
            }
            return false;
        }

        private void ChooseWork(SimUnit unit, TrainingHut hut)
        {
            unit.BringingWoodToSite=false;
            bool foundation = hut.Stage >= 0;
            int collecting = 0;
            foreach (var other in hut.Workers)
                if (other.Source != null || other.WoodCarrying > 0) collecting++;
            // Four-tribe crews can alternate collectors after each timber load.
            int collectorLimit = !foundation ? 1 : IsFourTribeMatch ? Math.Max(1,hut.WorkerCount/2) :
                Math.Min(8, Math.Max(1, (hut.WorkerCount + 1) / 3));
            int woodLimit = foundation ? hut.RequiredWood : 100;
            bool woodCrew = !foundation || IsFourTribeMatch || hut.Workers.IndexOf(unit) < collectorLimit;
            if (woodCrew && TickNumber >= unit.NextGatherTurn && collecting < collectorLimit && hut.Wood + collecting * 100 < woodLimit)
            {
                var source=hut.DoorWood;
                if (source==null || source.Wood-source.Reserved<100)
                    source=IsFourTribeMatch ? FindConstructionWood(unit) : FindWood(unit);
                if (source != null)
                {
                    source.Reserved += 100;
                    unit.Source = source;
                    unit.Stop();
                    bool insideHouse=foundation && hut.IsDwelling && (OnShores || unit.Tribe==Tribe.Blue) &&
                        hut.OccupiesPlot(unit.X,unit.Z,world.Size);
                    Work(unit,insideHouse ? HutWorkAction.LeaveForTimber : HutWorkAction.WalkToTree);
                    return;
                }
            }
            if (!foundation)
            {
                int chosen = -1;
                float closest = float.MaxValue;
                int start=hut.IsDwelling ? dwellingApproach.Next(hut.Graders.Length) : 0;
                for (int n = 0; n < hut.Graders.Length; n++)
                {
                    int i=(start+n)%hut.Graders.Length;
                    int x = hut.PointX(i, world.Size), z = hut.PointZ(i, world.Size);
                    if (!hut.NeedsGrading(i,world)) continue;
                    if (hut.IsDwelling) { chosen=i; break; }
                    if (hut.Graders[i] != null) continue;
                    float distance = CellDistance(unit.X, unit.Z, x, z);
                    if (distance >= closest) continue;
                    chosen = i;
                    closest = distance;
                }
                if (chosen >= 0)
                {
                    unit.GroundPoint = chosen;
                    if (!hut.IsDwelling) hut.Graders[chosen] = unit;
                    unit.Stop();
                    Work(unit, HutWorkAction.WalkToGround);
                    return;
                }
                if (hut.Wood>=100 && Graded(hut) && ClearFootprintTree(unit,hut)) return;
            }
            if (foundation)
            {
                if (hut.IsDwelling && (OnShores || unit.Tribe==Tribe.Blue))
                {
                    if (unit.WorkAction==HutWorkAction.Build) ChooseHouseHammerPoint(unit,hut);
                    else
                    {
                        unit.Stop();
                        Work(unit,HutWorkAction.EnterHouseToBuild);
                        // A worker who just delivered timber is already at the plan centre.
                        unit.DoorStep=hut.OccupiesPlot(unit.X,unit.Z,world.Size);
                    }
                    return;
                }
                // Other building types use the exterior walls.
                int slot = hut.Workers.IndexOf(unit);
                int x = GridRoutes.Wrap(hut.ApproachX + ((hut.ApproachX == hut.X) ? slot % 3 - 1 : 0), world.Size);
                int z = GridRoutes.Wrap(hut.ApproachZ + ((hut.ApproachZ == hut.Z) ? slot % 3 - 1 : 0), world.Size);
                if (AtCell(unit, x, z))
                {
                    Face(unit, hut.X, hut.Z);
                    Work(unit, HutWorkAction.Build, 24);
                    HutWorkSound?.Invoke(unit, HutWorkAction.Build);
                    return;
                }
            }
            Work(unit, foundation ? HutWorkAction.WalkToWall : HutWorkAction.WaitForWork, foundation ? 4 : 8);
        }

        private WoodSource FindConstructionWood(SimUnit worker)
        {
            int size=world.Size;
            int x=GridRoutes.Nearest(worker.X,size),z=GridRoutes.Nearest(worker.Z,size);
            int exitX=x,exitZ=z;
            world.Buildings.Redirect(ref exitX,ref exitZ);
            int bestCost=TimberSearch.Budget;
            WoodSource best=null;
            foreach (var source in woodSources)
            {
                if (source.Unavailable || source.Wood-source.Reserved<100) continue;
                int dx=(int)Math.Abs(GridRoutes.Delta(x,source.X,size));
                int dz=(int)Math.Abs(GridRoutes.Delta(z,source.Z,size));
                if (dx*dx+dz*dz>=25*25) continue;
                int cost=source.IsLoose ? 0 : TimberSearch.Chop;
                int tripX=(int)Math.Abs(GridRoutes.Delta(exitX,source.X,size));
                int tripZ=(int)Math.Abs(GridRoutes.Delta(exitZ,source.Z,size));
                if (cost+TimberSearch.MinimumTrip(tripX,tripZ)>=bestCost) continue;
                int price=GridRoutes.PriceRoute(world,exitX,exitZ,source.X,source.Z,
                    TimberSearch.ReturnStep,200,bestCost-cost);
                if (price>=bestCost-cost || !CanDeliverWood(source,worker.HutOrder)) continue;
                bestCost=price+cost;
                best=source;
            }
            return best;
        }

        private bool CanDeliverWood(WoodSource source,TrainingHut destination)
        {
            if(destination==null)return true;
            int x=destination.ApproachX,z=destination.ApproachZ;
            if(destination.Stage<0 && destination.TimberPoint is {} point)
            {
                x=GridRoutes.Nearest(point.x,world.Size);
                z=GridRoutes.Nearest(point.z,world.Size);
            }
            world.Buildings.Redirect(ref x,ref z);
            return (returnArea??=new GridRoutes.Reach(world,reverse:true)).From(x,z,source.X,source.Z);
        }

        private WoodSource FindWood(SimUnit unit,bool standingTreesOnly=false,TrainingHut destination=null)
        {
            destination??=unit.HutOrder;
            // Check the closest candidate first. If it is cut off, the
            // failed search has already visited every reachable tree and a
            // second scan can consult that result. Equal distances still
            // favour the first entry in the original source order.
            for (int pass=0;pass<2;pass++)
            {
                WoodSource best=null;
                float bestDistance=float.MaxValue;
                foreach (var source in woodSources)
                {
                    if (source.Unavailable || source.Wood-source.Reserved<100 || standingTreesOnly && source.IsLoose)continue;
                    float distance=CellDistance(unit.X,unit.Z,source.X,source.Z);
                    if (distance>=bestDistance || pass==1 && (!CanReachCell(unit,source.X,source.Z) || !CanDeliverWood(source,destination)))continue;
                    bestDistance=distance;
                    best=source;
                }
                if (pass==1 || best==null || CanReachCell(unit,best.X,best.Z) && CanDeliverWood(best,destination))return best;
            }
            return null;
        }

        private bool AtCell(SimUnit unit, int x, int z)
        {
            if (CellDistance(unit.X, unit.Z, x, z) <= 0.015625f)
            {
                unit.Stop();
                return true;
            }
            SetMoveGoal(unit, x, z);
            return false;
        }

        private bool AtTimberDrop(SimUnit unit,TrainingHut hut)
        {
            if (hut.PlanModel==4 && hut.Stage<0) return AtCell(unit,hut.X,hut.Z);
            if (hut.TimberPoint is not {} point) return AtDoor(unit,hut);
            // Before a foundation stands, the original carrier walks directly
            // onto the plan. Once its walls go up the carrier uses the entrance.
            int x=hut.Stage<0 ? GridRoutes.Nearest(point.x,world.Size) : hut.ApproachX;
            int z=hut.Stage<0 ? GridRoutes.Nearest(point.z,world.Size) : hut.ApproachZ;
            return ApproachBuildingPoint(unit,x,z,point.x,point.z);
        }

        private bool AtDoor(SimUnit unit,TrainingHut hut) =>
            ApproachBuildingPoint(unit,hut.ApproachX,hut.ApproachZ,hut.ExitX,hut.ExitZ);

        private bool ApproachBuildingPoint(SimUnit unit,int accessX,int accessZ,float x,float z)
        {
            // A Shaman may complete a walking order in the doorway cell. The
            // final step to the actual interior or exterior point starts there.
            if (CellDistance(unit.X,unit.Z,x,z)>=.0001f && !unit.DoorStep &&
                !unit.AlreadyAtGoal(accessX,accessZ) && !AtCell(unit,accessX,accessZ)) return false;
            return StepThroughBuilding(unit,x,z);
        }

        private void AdvanceTraining(TrainingHut hut, int activeSchools, DwellingSite site = null)
        {
            if (site!=null && hut.Trainee==null && hut.TrainingMana>0 && (TickNumber&3)==0)
                hut.TrainingMana=Math.Max(0,hut.TrainingMana-100);
            if (hut.Trainee != null)
            {
                if (site != null)
                {
                    if (hut.Trainee.IsGhost || hut.TrainingMana >= site.TrainingCost) FinishTraining(hut,site);
                    else
                    {
                        int payment=Math.Min(site.TrainingCost/32,pupilShares[(int)site.Tribe]);
                        hut.TrainingMana=Math.Min(site.TrainingCost,hut.TrainingMana+payment);
                    }
                }
                else if (TickNumber % 8 == 0)
                {
                    // Two native blue training runs accumulated 236..292 mana per eight turns.
                    // Scale the local production estimate with living workers until the tribe's
                    // shared mana economy is available. Each hut holds a single trainee.
                    int workers = 0;
                    for (int i = 0; i < ActiveBraveCount; i++)
                        if (braves[i].IsAlive && braves[i].Role == UnitRole.Brave) workers++;
                    hut.TrainingMana += Math.Max(1, (124 + workers * 28) / Math.Max(1, activeSchools));
                    if (hut.TrainingMana >= TrainingHut.RequiredTrainingMana) FinishTraining(hut);
                }
            }
            // A matching specialist or Shaman can shelter in the school's single room.
            // An arriving pupil takes priority. The resident waits outside and then re-enters.
            bool occupied = site != null && site.Occupants.Count > 0;
            if (hut.LeavingPupil!=null && (hut.LeavingPupil.DepartingSchool!=hut || !hut.LeavingPupil.IsAlive))
                hut.LeavingPupil=null;
            if (hut.Queue.Count==0) return;
            bool open=hut.Trainee==null && hut.LeavingPupil==null;
            int next = !open ? -1 : occupied ? hut.Queue.FindIndex(person => NeedsTraining(person,site)) : 0;
            int rank=0;
            for (int i = 0; i < hut.Queue.Count; i++)
            {
                var unit = hut.Queue[i];
                if (i!=next) rank++;
                if (unit.InCombat || unit.IsAirborne || unit.GroundShoved || unit.OrderSuspended) continue;
                if (i == next)
                {
                    if (occupied)
                    {
                        if (!AtCell(unit,hut.ApproachX,hut.ApproachZ)) continue;
                        var resident=site.Occupants[0];
                        Evacuate(resident,hut);
                        OrderTrain(resident,site);
                        hut.Queue.RemoveAt(i);
                        hut.Queue.Insert(0,unit);
                        break;
                    }
                    // The head of a settled queue is already beside the
                    // threshold. Going back to the approach tile first makes
                    // the next pupil walk out into the street and double back.
                    if(unit.AtSchoolFront)
                    {
                        if(CellDistance(unit.X,unit.Z,hut.SchoolOuterX,hut.SchoolOuterZ)<1.5f*1.5f)
                        {
                            if(!StepThroughBuilding(unit,hut.SchoolOuterX,hut.SchoolOuterZ))continue;
                            unit.DoorStep=true;
                        }
                        unit.AtSchoolFront=false;
                    }
                    if (!AtDoor(unit, hut)) continue;
                    hut.Queue.RemoveAt(i);
                    if (site==null || NeedsTraining(unit,site))
                    {
                        hut.Trainee = unit;
                        Work(unit, HutWorkAction.Train);
                    }
                    else
                    {
                        unit.Residence=site;
                        unit.Sheltered=true;
                        site.Occupants.Add(unit);
                        Work(unit,HutWorkAction.None);
                    }
                    unit.Stop();
                    break;
                }
                WaitOutsideSchool(hut,unit,rank,i>0 ? hut.Queue[i-1] : null);
            }
        }

        private static bool NeedsTraining(SimUnit person,DwellingSite school) =>
            person.Role!=UnitRole.Shaman && person.Role!=school.TrainingRole;

        private int RollFollowerLife(UnitRole role) => role switch
        {
            UnitRole.Warrior => RollWarriorLife(),
            UnitRole.Preacher => warriorLifeRandom.Next(825,1100),
            UnitRole.Spy => warriorLifeRandom.Next(450,600),
            UnitRole.Firewarrior => warriorLifeRandom.Next(525,700),
            _ => combatRandom.Next(768,1024)
        };

        private void FinishTraining(TrainingHut hut,DwellingSite site = null)
        {
            var previous = hut.Trainee;
            var roster = previous.Tribe == Tribe.Blue ? braves : enemies;
            int index = roster.IndexOf(previous);
            CancelHutOrder(previous);
            previous.Stop();
            previous.Life = 0;
            var role = site?.TrainingRole ?? UnitRole.Warrior;
            var graduate = new SimUnit(role, hut.ExitX, hut.ExitZ, world.Size, previous.Tribe, this);
            graduate.SetLife(RollFollowerLife(role));
            if (previous.IsGhost)
            {
                graduate.IsGhost=true;
                ghosts.Remove(previous);
                ghosts.Add(graduate);
            }
            if (hypnotised.TryGetValue(previous,out var hypnosis))
            {
                hypnotised.Remove(previous);
                hypnotised.Add(graduate,hypnosis);
            }
            // Commands and selection follow the fresh, full-life person in this roster slot.
            roster[index] = graduate;
            IndexGraduate(previous,graduate);
            Face(graduate, hut.ApproachX, hut.ApproachZ);
            // Register guards before giving them the exit walk. The formation
            // takes over outside the door, even if the leader has moved by then.
            var list=previous.CommandList;
            if(hut.RallyToShaman && (list==null || list.Index+1>=list.Steps.Length))
                MusterAtFlag(graduate,hut);
            if (site!=null) BeginSchoolExit(graduate,site);
            if (hut.RallyPoint is { } point)
            {
                using var authority=As(OnShores ? graduate.Tribe : Tribe.Blue);
                OrderGatheringMove(graduate,point.x,point.z);
            }
            graduate.CommandList=previous.CommandList;
            previous.CommandList=null;
            if (site == null) WarriorTrained?.Invoke(previous, graduate);
            else SettlementTrained?.Invoke(previous, graduate);
        }
    }
}
