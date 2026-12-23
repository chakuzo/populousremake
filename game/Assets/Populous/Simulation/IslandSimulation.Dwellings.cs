using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class DwellingSite
    {
        internal int HouseVariant;
        internal int Serial;
        internal int FrontierIndex=-1;
        internal bool Dismantling;
        internal readonly TrainingHut Construction;
        internal DakiniBuilding Walls;
        internal DakiniBuilding AssaultTarget;
        internal readonly Tribe Tribe;
        internal int Model { get; set; }
        internal bool IsHouse => Model >= 1 && Model <= 3;
        internal bool CanRallyGuards => IsHouse || Model==4 || TrainingRole.HasValue;
        internal SimUnit Garrison => Model==4 && Occupants.Count>0 && Occupants[0].Sheltered && Occupants[0].IsAlive ? Occupants[0] : null;
        internal bool IsGuardPost => Model==17;
        internal bool IsBoatyard => Model == 13 || Model == 14;
        internal bool IsBalloonHut => Model == 15 || Model == 16;
        internal int PlanModel => IsHouse ? 1 : IsBoatyard ? 13 : IsBalloonHut ? 15 : Model;
        internal int FirstResidentSearch;
        internal int CrewClearTurn = -1;
        internal int Beds => IsHouse ? Model + 2 : IsBoatyard ? 4 : IsBalloonHut ? 6 : 1;
        internal int HullWood, BoatsLaunched;
        internal int UpgradeCount, RepairDelay, RepairLossTurn = -1;
        // Presentation only. These are derived again as a save replays.
        internal int RenewalTurn=-1, UpperTurn=-1, ThatchTurn=-1, TrimTurn=-1;
        internal bool Renewing(int turn) => RenewalTurn>=0 && IsHouse && !Dismantling && Walls?.Destroyed==false &&
            Stage>=1 && (TrimTurn<0 || turn-TrimTurn<20);
        internal SimUnit StockCollector;
        internal readonly List<SimUnit> Occupants = new List<SimUnit>();
        internal readonly List<SimUnit> Emerging = new List<SimUnit>();
        internal int CompletedTurn, Growth, Births;
        internal int NextDefeatLoss=-1;
        internal static int BirthCounterLimit(int model,int population)
        {
            // The original scales the model's SproggingTime by a fixed-point
            // percentage in ten-person bands. An empty hut adds two per update.
            int band=Math.Min(19,population/10);
            int percent=band switch { 0=>30, 1=>35, 18=>195, 19=>200, _=>20+10*band };
            int time=model==1 ? 4000 : model==2 ? 3000 : 2000;
            return time*(percent*256/100)/256;
        }
        internal int HullCost => Model switch { 13 => 400, 14 => 600, 15 => 300, _ => 1000 };
        internal int X => Construction.X;
        internal int Z => Construction.Z;
        internal int Orientation => Construction.Orientation;
        internal int Stage => Walls?.Stage ?? Construction.Stage;
        internal bool Complete => Construction.Complete && (Walls == null || Walls.Wood == Walls.MaxWood);
        internal int Wood => Walls?.Wood ?? Construction.Wood;
        internal string Name => Model switch { 2 => "Medium hut", 3 => "Large hut", 4 => "Guard tower", 5 => "Temple", 6 => "Spy hut", 7 => "Warrior hut", 8 => "Firewarrior hut", 13 => "Boat hut", 14 => "Boat hut II", 15 => "Balloon hut", 16 => "Balloon hut II", 17 => "Guard post", _ => "Hut" };
        internal int WorkerCount => Construction.WorkerCount;
        internal int? FoundationAltitude => AssaultTarget?.FoundationAltitude;
        internal int CollapseTurn => AssaultTarget?.CollapseTurn ?? -1;
        internal int CollapseStage => AssaultTarget?.CollapseStage ?? 0;
        internal int BuilderCapacity => IsHouse ? 4+2*Model : Model==4 ? 12 : Model==5 ? 20 : 16;
        // DfltBuilders in the original building records. Explicit orders use BuilderCapacity.
        internal int DefaultBuilders => Model switch { 1=>4, 2=>6, 3=>8, 4=>9, 5=>14, 17=>0, _=>12 };
        internal UnitRole? TrainingRole => Model switch { 5 => UnitRole.Preacher, 6 => UnitRole.Spy, 7 => UnitRole.Warrior, 8 => UnitRole.Firewarrior, _ => (UnitRole?)null };
        private readonly bool equalTuition;
        internal int TrainingCost => TrainingRole == null ? 0 : equalTuition || Tribe == Tribe.Blue ? (Model is 6 or 8 ? 4000 : 3500) : 1000;
        internal int ResidentCount
        {
            get
            {
                int count = 0;
                foreach (var person in Occupants) if (person.Sheltered) count++;
                return count;
            }
        }

        internal DwellingSite(Tribe tribe, int model, TrainingHut construction,bool equalTuition=false)
        {
            Tribe = tribe;
            Model = model;
            Construction = construction;
            this.equalTuition=equalTuition;
        }
    }

    public sealed partial class SimUnit
    {
        internal DwellingSite Residence;
        internal DwellingSite BirthHouse;
        internal bool Sheltered;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<DwellingSite> dwellings = new List<DwellingSite>();
        private Random dwellingAppearance;
        private Random dwellingApproach;
        internal IReadOnlyList<DwellingSite> Dwellings => dwellings;
        internal event Action<SimUnit,SimUnit> SettlementTrained;

        internal void StartDwellings(IEnumerable<(int x, int z, int wood)> trees)
        {
            if (trees == null) throw new ArgumentNullException(nameof(trees));
            if (!IsFourTribeMatch || woodSources.Count > 0 || dwellings.Count > 0)
                throw new InvalidOperationException("Settlement timber must be loaded on a fresh four-tribe island.");
            foreach (var tree in trees)
                if (tree.wood > 0)
                    woodSources.Add(new WoodSource(GridRoutes.Wrap(tree.x, world.Size), GridRoutes.Wrap(tree.z, world.Size), tree.wood));
        }

        internal HutPlacementAssessment AssessSettlementPlan(Tribe tribe, int model, int x, int z, int orientation)
        {
            if (!ActiveTribe(tribe) || TribeDefeated(tribe)) return new HutPlacementAssessment(TrainingHutPlacement.AllCells,HutPlacementReason.Unavailable);
            int reserved=ReincarnationOverlap(model,x,z,orientation);
            if (reserved!=0) return new HutPlacementAssessment(reserved,HutPlacementReason.Occupied);
            if (!HasSettlementLand(tribe,model,x,z,orientation))
                return new HutPlacementAssessment(TrainingHutPlacement.AllCells,HutPlacementReason.OutsideTerritory);
            if (model==17 && IsFourTribeMatch && !ArmageddonActive && !SkirmishEnded)
                return AssessGuardPost(x,z);
            if (!IsFourTribeMatch || ArmageddonActive || SkirmishEnded || (model != 1 && (model < 4 || model > 8) && (model < 13 || model > 16)) || (uint)orientation > 3)
                return new HutPlacementAssessment(TrainingHutPlacement.AllCells, HutPlacementReason.Unavailable);
            var approach=TrainingHut.PlanApproach(model,orientation);
            int doorX=GridRoutes.Wrap(x+approach.x,world.Size);
            int doorZ=GridRoutes.Wrap(z+approach.z,world.Size);
            bool boatyard = model == 13 || model == 14;
            if (boatyard)
            {
                var coast=DockCoast(x,z,orientation);
                if (coast!=HutPlacementReason.None) return new HutPlacementAssessment(TrainingHutPlacement.AllCells,coast);
            }
            if (world.Buildings.Contains(doorX,doorZ) || !SharedFoundationHeight(x,z,model,orientation,out int? sharedHeight) ||
                boatyard && sharedHeight.HasValue && sharedHeight != world.WaterHeight+1)
                return new HutPlacementAssessment(TrainingHutPlacement.AllCells,HutPlacementReason.Occupied);
            int blocked=NeighbouringPlans(model,orientation,x,z);
            var reasons=blocked==0 ? HutPlacementReason.None : HutPlacementReason.Occupied;
            bool inland=model is 1 or 5 or 6 or 7 or 8 or 15 or 16;
            BuildingPlots.VisitFootprint(model,orientation,(dx,dz)=>
            {
                int cx = GridRoutes.Wrap(x+dx,world.Size), cz = GridRoutes.Wrap(z+dz,world.Size);
                var reason=FoundationGround(cx,cz,boatyard);
                // The native computer checks the adjoining squares around these foundations
                // for a 161-unit rise. The human cursor only checks the footprint.
                if (!OnShores && tribe!=Tribe.Blue)
                    for (int oz=-1;oz<=1;oz++)
                    for (int ox=-1;ox<=1;ox++)
                    {
                        var adjacent=FoundationHeights(cx+ox,cz+oz,2);
                        if (adjacent.high-adjacent.low>160) reason|=HutPlacementReason.Steep;
                    }
                if (inland && TrainingHutPlacement.NextToOpenWater(world,cx,cz)) reason|=HutPlacementReason.Water;
                if (reason!=HutPlacementReason.None) blocked|=1<<((Math.Sign(dz)+1)*3+Math.Sign(dx)+1);
                reasons|=reason;
            });
            return new HutPlacementAssessment(blocked,reasons);
        }

        private HutPlacementReason DockCoast(int x,int z,int orientation)
        {
            var forward=TrainingHut.Facing(orientation,false);
            if (TrainingHutPlacement.NextToOpenWater(world,x-forward.x,z-forward.z)) return HutPlacementReason.Water;
            for (int side=-1;side<=1;side++)
            {
                int rowX=x+side*forward.z, rowZ=z-side*forward.x;
                // The rear four squares require dry neighbours. Each front square
                // needs at least one coast or sea cell within two map squares.
                int frontX=rowX+forward.x,frontZ=rowZ+forward.z;
                if (TrainingHutPlacement.NextToOpenWater(world,rowX,rowZ) ||
                    !TrainingHutPlacement.NextToOpenWater(world,frontX,frontZ,2)) return HutPlacementReason.Water;
                // The original rejects a shore cell with Cliff >= 20. On Inferno
                // this cutoff matches a 160-unit spread across its nine vertices.
                var heights=FoundationHeights(frontX-1,frontZ-1,3);
                if (heights.high-heights.low>=160) return HutPlacementReason.Steep;
            }
            return HutPlacementReason.None;
        }

        private (int low,int high) FoundationHeights(int x,int z,int width)
        {
            int low=int.MaxValue,high=int.MinValue;
            for (int dz=0;dz<width;dz++)
            for (int dx=0;dx<width;dx++)
            {
                int height=world.GetHeight(GridRoutes.Wrap(x+dx,world.Size),GridRoutes.Wrap(z+dz,world.Size));
                low=Math.Min(low,height); high=Math.Max(high,height);
            }
            return (low,high);
        }

        private HutPlacementReason FoundationGround(int x,int z,bool allowWater)
        {
            var (low,high)=FoundationHeights(x,z,2);
            var reason=IsScorched(x,z) ? HutPlacementReason.Scorched : HutPlacementReason.None;
            if (!allowWater && high<=world.WaterHeight) reason|=HutPlacementReason.Water;
            // A 160-unit jump on any occupied square was accepted in EE. At 161
            // it failed, including diagonal corners. Distant squares tested independently.
            if (high-low>160) reason|=HutPlacementReason.Steep;
            return reason;
        }

        // Neighbours that share a terrain vertex must agree on its height, even
        // while both crews are still grading the ground.
        private bool SharedFoundationHeight(int x,int z,int model,int orientation,out int? height)
        {
            height = null;
            var proposed=TrainingHut.GradingArea(model,orientation);
            foreach (var site in dwellings)
            {
                if (site.IsGuardPost) continue;
                var other=site.Construction.Ground;
                float left=GridRoutes.Delta(x,site.X,world.Size)+other.left;
                float top=GridRoutes.Delta(z,site.Z,world.Size)+other.top;
                if (left+other.width<=proposed.left || proposed.left+proposed.width<=left ||
                    top+other.depth<=proposed.top || proposed.top+proposed.depth<=top) continue;
                int adjacent = site.Construction.TargetHeight;
                if (height.HasValue && height.Value != adjacent) return false;
                height = adjacent;
            }
            return true;
        }

        internal DwellingSite PlaceSettlementPlan(Tribe tribe, int model, int x, int z, int orientation = 0, bool preserveVillageAccess = false)
        {
            if (AssessSettlementPlan(tribe,model,x,z,orientation).BlockedCells != 0 ||
                (preserveVillageAccess && !KeepsVillageAccess(tribe,model,x,z,orientation))) return null;
            return CreateSettlementSite(tribe,model,x,z,orientation);
        }

        private DwellingSite CreateSettlementSite(Tribe tribe,int model,int x,int z,int orientation)
        {
            if (model==17) return PlaceGuardPost(tribe,x,z);
            SharedFoundationHeight(x,z,model,orientation,out int? height);
            bool boatyard = model == 13 || model == 14;
            int cost = model == 1 ? 300 : model == 4 || model == 13 ? 500 : model == 14 || model == 15 ? 1100 : 800;
            int variant=model==1 ? dwellingAppearance.Next(3) : -1;
            var hut = new TrainingHut(world, GridRoutes.Wrap(x,world.Size), GridRoutes.Wrap(z,world.Size),
                orientation, TickNumber, cost, boatyard ? world.WaterHeight+1 : height, boatyard,variant,model==4,model);
            var site = new DwellingSite(tribe,model,hut,OnShores);
            site.AssaultTarget=new DakiniBuilding(world,model,hut.X,hut.Z,site);
            if (model is 1 or 4 or 5 or 6 or 7 or 8) PrepareTreeClearing(hut,model);
            if (model==1) site.HouseVariant=variant;
            RegisterSettlement(site);
            return site;
        }

        private bool SettlementBrave(SimUnit unit) => unit != null && !unit.IsGhost && unit.IsAlive && unit.Boat == null && !unit.InCombat &&
            !unit.IsAirborne && unit.Role == UnitRole.Brave && (CanCommandUnit(unit) || enemies.Contains(unit) && !CommittedToEncounter(unit));

        internal DwellingSite PlaceDwelling(SimUnit builder, int x, int z, int orientation = 0)
        {
            if (!SettlementBrave(builder)) return null;
            var site = PlaceSettlementPlan(builder.Tribe,1,x,z,orientation);
            if (site != null) OrderBuild(builder,site);
            return site;
        }

        internal bool OrderBuild(SimUnit unit, DwellingSite site)
        {
            if (site == null || site.Dismantling || !dwellings.Contains(site) || !SettlementBrave(unit) || unit.Tribe != site.Tribe || site.Complete) return false;
            var hut = site.Construction;
            // Occupants share HutOrder with builders. A repair order on a
            // damaged home must take its resident outside and onto the crew.
            if (unit.HutOrder == hut && hut.Workers.Contains(unit)) return true;
            if (hut.WorkerCount>=site.BuilderCapacity) return false;
            AssignConstructionWorker(unit,hut);
            return true;
        }

        internal bool OrderEnterDwelling(SimUnit unit, DwellingSite site)
        {
            if (site == null || site.Dismantling || !dwellings.Contains(site) || !site.Complete || unit==null || unit.Tribe != site.Tribe) return false;
            if (site.IsGuardPost) return OrderGuardPost(unit,site);
            if (site.Model==4) return OrderEnterTower(unit,site);
            if (site.TrainingRole.HasValue) return OrderTrain(unit,site);
            if (site.IsHouse)
            {
                if (site.Construction.SealedHouse || !CanAssignGuard(unit,site) || Casting(unit)) return false;
            }
            else if (!SettlementBrave(unit)) return false;
            if (unit.Residence == site) return true;
            if (site.Occupants.Count >= site.Beds) return false;
            PrepareHutOrder(unit,site.Construction);
            unit.Residence = site;
            site.Occupants.Add(unit);
            Work(unit,HutWorkAction.WalkToBuild);
            return true;
        }

        internal bool OrderTrain(SimUnit unit,DwellingSite site)
        {
            if (site == null || site.Dismantling || !site.Complete || !site.TrainingRole.HasValue || !dwellings.Contains(site) ||
                !CanUseSettlement(unit,site) || unit.Role==UnitRole.Wildman || unit.IsDrowning ||
                Casting(unit)) return false;
            var hut = site.Construction;
            if (unit.HutOrder == hut) return true;
            PrepareHutOrder(unit,hut);
            hut.Queue.Add(unit);
            Work(unit,HutWorkAction.Queue);
            return true;
        }

        private bool AdvanceDwellings()
        {
            bool changed = false;
            for (int i=0;i<dwellings.Count;i++)
            {
                var site=dwellings[i];
                if (site.NextDefeatLoss>=0)
                {
                    if (AdvanceDefeatedBuilding(site)) {changed=true;i--;}
                    continue;
                }
                if (site.IsGuardPost) continue;
                var hut = site.Construction;
                if(OnShores && site.IsHouse && site.Walls!=null && !site.Walls.Destroyed)
                    hut.RefreshHouseDoor(world,site.Walls);
                if(site.Emerging.Count>0 && !hut.SealedHouse)AdvanceNewborns(site);
                var foundation=site.AssaultTarget;
                if (site.Walls==null)
                {
                    if (foundation.Damage>0 || foundation.RockTurns>0 || TickNumber-foundation.FireStateTurn==47) foundation.Advance(TickNumber);
                    if (foundation.Destroyed)
                    {
                        if (hut.Stage>=0) world.Buildings.SetOccupied(site.X,site.Z,0,0,false);
                        RemoveSettlement(site);
                        changed=true;
                        i--;
                        continue;
                    }
                    if (foundation.CollapseTurn>=TickNumber) continue;
                }
                if (site.Dismantling)
                {
                    if (AdvanceDismantling(site))
                    {
                        world.Buildings.SetOccupied(site.X,site.Z,0,0,false);
                        RemoveSettlement(site);
                        changed=true;
                        i--;
                    }
                    continue;
                }
                if (site.Walls != null)
                {
                    if (site.Walls.Destroyed || site.CollapseTurn>=TickNumber) continue;
                    if (!site.Complete)
                    {
                        AdvanceRepairs(site);
                        continue;
                    }
                    if (site.Walls.FireEscapeTurn>=0 && site.Walls.IsBurning(TickNumber))
                    {
                        AdvanceBurningSettlement(site);
                        continue;
                    }
                    if (site.TrainingRole.HasValue)
                    {
                        AdvanceTraining(hut,1,site);
                        continue;
                    }
                    AdvanceResidents(site);
                    if (site.Model==4) AdvanceGuardTower(site);
                    if (site.IsBoatyard || site.IsBalloonHut) AdvanceVehicleWorkshop(site);
                    if (site.IsHouse)
                    {
                        if ((OnShores || site.Tribe==Tribe.Blue) && hut.WorkerCount>0) AdvanceFinishedHouseCrew(site);
                        SeekHouseResident(site);
                        AdvanceDwellingGrowth(site);
                        AdvanceDwellingUpgrade(site);
                    }
                    continue;
                }
                if (foundation.LastDamageLossTurn>=0)
                {
                    hut.Stage=foundation.Stage;
                    if (WaitingForDamagedTimber(site)) continue;
                }
                changed |= AdvanceConstruction(hut,!OnShores && site.Tribe!=Tribe.Blue || site.IsBoatyard || site.IsHouse);
                if (hut.Stage>=0) RegisterRoof(foundation);
                if (!site.Complete) continue;
                site.CompletedTurn = TickNumber;
                foundation.RefreshEntrance(world);
                // A newly completed yard can meet the coast at a half-wet
                // berth. Use the same cutting wave that reopens its channel
                // after a terrain spell. Hulls still obey ordinary sea routes.
                if (site.IsBoatyard)
                {
                    int bx=GridRoutes.Wrap(2*site.X-hut.ApproachX,world.Size);
                    int bz=GridRoutes.Wrap(2*site.Z-hut.ApproachZ,world.Size);
                    if (TerrainSurface.BoatOnLand(world,bx,bz) && foundation.ChannelStart<0)
                    {
                        foundation.CheckSlipway(world,TickNumber,false);
                        if (foundation.ChannelStart>=0 && !settlingFoundations.Contains(foundation))
                            settlingFoundations.Add(foundation);
                    }
                }
                site.Walls = foundation;
                dakiniBuildings.Add(site.Walls);
                ChangeSettlementClaim(site,1);
                site.Growth = OnShores || site.Tribe == Tribe.Blue ? 1133 : 1336;
                if (!site.IsHouse || !OnShores && site.Tribe!=Tribe.Blue) ReleaseBuilders(hut,finished:true);
            }
            return changed;
        }

        private void RemoveSettlement(DwellingSite site)
        {
            if (site.Walls!=null) ChangeSettlementClaim(site,-1);
            // The original credits a physical foundation even with just one timber.
            // An abandoned plan still marked on the ground has no building to lose.
            if (!site.IsGuardPost && (site.Walls!=null || site.Stage>=0))
            {
                CountStat(site.Tribe,LevelStat.BuildingsLost);
                CountStat(site.AssaultTarget?.DestroyedBy,LevelStat.BuildingsDestroyed);
            }
            if (Shaman.Residence==site) Evacuate(Shaman,site.Construction);
            foreach (var person in site.Tribe == Tribe.Blue ? braves : enemies)
            {
                if (person.HutOrder != site.Construction) continue;
                CancelHutOrder(person, true);
                person.Stop();
                if (site.Dismantling)
                {
                    if (person.WoodCarrying > 0) person.DropWoodTurn=TickNumber+12;
                }
                else if (site.Walls!=null)
                {
                    person.X = site.Construction.ExitX;
                    person.Z = site.Construction.ExitZ;
                }
            }
            UnregisterSettlement(site);
            if (computerOpenings == null) return;
            foreach (var plan in computerOpenings)
            {
                if (plan.Owner != site.Tribe) continue;
                if (site==plan.PendingSite) plan.PendingSite=null;
                if (site==plan.HomeTower)
                {
                    plan.HomeTower=null;
                    // The old footprint is still rubble as the original starts its
                    // replacement search. Both villages first tried the next square.
                    plan.HomeTowerSearch=site.X==plan.TowerX && site.Z==plan.TowerZ ? 1 : 0;
                    plan.HomeTowerFacing=site.Orientation;
                }
            }
        }

        internal int HousingCapacity(Tribe tribe)
        {
            int capacity = 6;
            foreach (var house in dwellings)
                if (house.Tribe == tribe && house.IsHouse && house.Complete)
                    capacity += 2 * house.Model + 1;
            return Math.Min(200,capacity);
        }

        internal int TribePopulation(Tribe tribe)
        {
            int count=tribe==Tribe.Blue && Shaman.IsAlive ? 1 : 0;
            foreach (var person in tribe==Tribe.Blue ? braves : enemies)
                if (person.Tribe==tribe && person.IsAlive && !person.IsGhost) count++;
            return count;
        }

        private void AdvanceDwellingGrowth(DwellingSite site)
        {
            // Each native building has its own quarter-turn phase.
            if ((TickNumber & 3) != ((site.X+site.Z+2) & 3)) return;
            int population=TribePopulation(site.Tribe);
            if (population >= HousingCapacity(site.Tribe)) { site.Growth=0; return; }
            if(site.Construction.SealedHouse)return;
            site.Growth += 2*(site.ResidentCount+1);
            if (site.Growth < DwellingSite.BirthCounterLimit(site.Model,population)) return;
            site.Growth = 0;
            site.Births++;
            SpawnFromHouse(site);
        }
    }
}
