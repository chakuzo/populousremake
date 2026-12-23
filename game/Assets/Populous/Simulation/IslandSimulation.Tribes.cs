using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        public bool IsFourTribeMatch { get; private set; }
        internal event Action<SimUnit> PersonAdded;
        private InfernoOpening[] computerOpenings;
        private Random settlementLayout;
        private Random settlementTiming;
        private Random wildSearchTiming;
        private readonly (float x,float z)[] tribalHomes = new (float,float)[4];
        internal (float x,float z) TribalOrigin(Tribe tribe) => tribalHomes[(int)tribe];
        private readonly int[] tribalReturn = new int[4];

        private void AdvanceRivalReincarnation()
        {
            for (int i = 1; i < tribalReturn.Length; i++)
            {
                if (tribalReturn[i] != TickNumber) continue;
                tribalReturn[i] = -1;
                var tribe = (Tribe)i;
                if (TribeDefeated(tribe)) continue;
                if (!enemies.Exists(p => p.Tribe == tribe && !p.IsGhost && p.IsAlive && p.Role != UnitRole.Shaman)) continue;
                var shaman = enemies.Find(p => p.Tribe == tribe && !p.IsGhost && p.Role == UnitRole.Shaman);
                if (shaman == null || shaman.IsAlive) continue;
                shaman.Stop();
                (shaman.X,shaman.Z) = tribalHomes[i];
                shaman.FacingX = 0;
                shaman.FacingZ = 1;
                shaman.SetLife(RollShamanLife());
                LivingEnemies++;
                if(Viewer==tribe)ShamanReincarnated?.Invoke();
            }
        }

        internal void StartInfernoOpponents(InfernoOpening[] openings)
        {
            computerOpenings = openings;
        }

        private void AdvanceInfernoOpponents()
        {
            if (computerOpenings == null || SkirmishEnded) return;
            AdvanceMarkerPatrols();
            foreach (var plan in computerOpenings)
            {
                if (TribeDefeated(plan.Owner)) continue;
                bool villageDecision=((TickNumber+(int)plan.Owner)&255)==0;
                if (villageDecision && plan.Mana<plan.TreasuryThreshold)
                    plan.PendingTreasuryGrant=plan.TreasuryGrant;
                if (AdvanceLastAttack(plan)) continue;
                if ((TickNumber&255)==129-(int)plan.Owner)
                {
                    AdvanceVillageOrders(plan);
                    AssignMarkerPatrols(plan);
                    StaffFrontierTowers(plan);
                }
                if (TickNumber==plan.ConvertPaymentTurn)
                {
                    plan.Mana=Math.Max(0,plan.Mana-SpellCost(17));
                    plan.ConvertPaymentTurn=-1;
                }
                if (TickNumber==66+(int)plan.Owner && plan.SpellDefence is { } initialPost)
                {
                    var shaman=enemies.Find(p=>p.Tribe==plan.Owner && p.Role==UnitRole.Shaman && p.IsAlive && !p.IsGhost);
                    if (shaman!=null && !shaman.HasDestination) SetMoveGoal(shaman,initialPost.x,initialPost.z);
                }
                if (villageDecision) UpdateVillageBudget(plan);
                if (((TickNumber+(int)plan.Owner-1)&255)==0) RequestFrontierTower(plan);
                SearchFrontierTower(plan);
                if (villageDecision)
                {
                    plan.UpdateWildSearch(TribePopulation(plan.Owner));
                    plan.WildExpansion=Math.Min(plan.WildExpansion+plan.WildExpansionStep,plan.MaxWildExpansion);
                }
                AdvanceVillageBuilders(plan);
                FindIdleVillageWork(plan);
                bool convertDue=TickNumber>=plan.NextConvert;
                if (convertDue) plan.NextConvert=TickNumber+97+wildSearchTiming.Next(24);
                if (plan.SeekingWildmen && !plan.Assaulting && plan.AlarmMarchTurn<0 &&
                    (convertDue || plan.WildWalkUntil>=TickNumber) &&
                    plan.Mana>=SpellCost(17) && TryCastNearestConvert(plan.Owner))
                    plan.ConvertPaymentTurn=TickNumber+1;
                // The construction clock runs while the village is at its project limit.
                // An empty slot is reconsidered on the next opportunity.
                bool projectDue = TickNumber == plan.NextProjectTurn;
                if (projectDue)
                {
                    plan.NextProjectTurn = TickNumber + 65 + settlementTiming.Next(16);

                }
                if (plan.BoatyardSearch >= 0) AdvanceBoatyardSearch(plan);
                if (plan.HomeTowerSearch>=0)
                {
                    SearchHomeTower(plan);
                    continue;
                }
                if (plan.VillageModel!=0)
                {
                    AdvanceVillagePlot(plan);
                    continue;
                }
                if (!projectDue && TickNumber<plan.NextDecision) continue;
                if (!enemies.Exists(person=>person.Tribe==plan.Owner && person.IsAlive && !person.IsGhost)) continue;
                if (TickNumber >= plan.NextDecision)
                {
                    if (plan.PendingSite != null)
                    {
                        AssignOpeningBuilders(plan.PendingSite);
                        plan.PendingSite = null;
                    }
                    plan.NextDecision = TickNumber + 24;
                    TrainComputerFollowers(plan);
                    if (plan.HomeTower == null)
                    {
                        plan.HomeTowerSearch=0;
                        plan.HomeTowerFacing=settlementLayout.Next(4);
                        SearchHomeTower(plan);
                    }
                }
                if (!projectDue || plan.HomeTower == null || !HasAvailableProject(plan)) continue;
                if (NextComputerSchool(plan) is { } school && BeginVillagePlot(plan,school)) continue;
                if (BeginBoatyardSearch(plan)) continue;
                // Housing preferences count beds in existing and marked huts and towers.
                int beds=0;
                foreach (var site in dwellings)
                    if (site.Tribe==plan.Owner && (site.IsHouse || site.Model==4)) beds+=site.Beds;
                if (beds<plan.HousePercentage) BeginVillagePlot(plan,1);
            }
        }

        private void SearchHomeTower(InfernoOpening plan)
        {
            // SET_DRUM_TOWER_POS uses the same outward rings as BUILD_DRUM_TOWER.
            // TowerX/Z is the first square on ring one of the authored position.
            int radius=world.Size/2;
            int count=4*radius*(radius+1);
            int limit=Math.Min(count,plan.HomeTowerSearch+40);
            while (plan.HomeTowerSearch<limit)
            {
                var (dx,dz)=TowerSearchOffset(plan.HomeTowerSearch++);
                var site=PlaceSettlementPlan(plan.Owner,4,GridRoutes.Wrap(plan.TowerX-1+dx,world.Size),
                    GridRoutes.Wrap(plan.TowerZ-1+dz,world.Size),plan.HomeTowerFacing);
                if (site==null) continue;
                plan.HomeTower=site;
                plan.PendingSite=site;
                plan.HomeTowerSearch=-1;
                plan.NextDecision=TickNumber+3;
                return;
            }
            if (plan.HomeTowerSearch==count)
            {
                plan.HomeTowerSearch=-1;
                plan.NextDecision=TickNumber+24;
            }
        }

        private bool BeginBoatyardSearch(InfernoOpening plan)
        {
            if (!plan.WantsBuilding(13) || plan.BoatyardSearch >= 0 ||
                dwellings.Exists(site => site.Tribe == plan.Owner && site.IsBoatyard)) return false;
            var door=TrainingHut.Facing(plan.HomeTower.Orientation,true);
            plan.BoatyardX=plan.HomeTower.X+door.x;
            plan.BoatyardZ=plan.HomeTower.Z+door.z;
            plan.BoatyardSearch=0;
            AdvanceBoatyardSearch(plan);
            return true;
        }

        private void AdvanceBoatyardSearch(InfernoOpening plan)
        {
            // Boat plans inspect ten squares per turn and try all four orientations.
            // The search stays on the project list while the village starts other work.
            const int candidates=3500;
            int limit=Math.Min(candidates,plan.BoatyardSearch+10);
            while (plan.BoatyardSearch<limit)
            {
                var (dx,dz)=TowerSearchOffset(plan.BoatyardSearch++);
                int x=GridRoutes.Wrap(plan.BoatyardX+dx,world.Size),z=GridRoutes.Wrap(plan.BoatyardZ+dz,world.Size);
                for (int facing=0;facing<4;facing++)
                {
                    if (AssessSettlementPlan(plan.Owner,13,x,z,facing).BlockedCells!=0 ||
                        !HasOpenWaterForFleet(x,z,facing) || !KeepsVillageAccess(plan.Owner,13,x,z,facing)) continue;
                    CreateSettlementSite(plan.Owner,13,x,z,facing);
                    plan.BoatyardSearch=-1;
                    return;
                }
            }
            if (plan.BoatyardSearch==candidates) plan.BoatyardSearch=-1;
        }

        private bool HasOpenWaterForFleet(int x,int z,int orientation)
        {
            var front=TrainingHut.Facing(orientation,false);
            return HasFleetBasin(world.Size,x+2*front.x,z+2*front.z,
                (cx,cz)=>TerrainSurface.OpenSeaCell(world,cx,cz));
        }

        internal static bool HasFleetBasin(int size,int x,int z,Func<int,int,bool> isSea)
        {
            int Cell(int cx,int cz) => GridRoutes.Wrap(cz,size)*size+GridRoutes.Wrap(cx,size);
            bool Water(int cell) => isSea(cell%size,cell/size);
            int start=Cell(x,z);
            if (!Water(start)) start=Cell(x+1,z);
            if (!Water(start)) start=Cell(x-1,z);
            if (!Water(start)) start=Cell(x,z+1);
            if (!Water(start)) start=Cell(x,z-1);
            if (!Water(start)) return false;

            // The computer scans each row to the left and right of its entry square.
            // Neighbouring rows open beside those runs. A one-square neck can leave
            // part of a connected pond outside the boatyard's usable water.
            var visited=new HashSet<int>();
            var pending=new Queue<int>();
            pending.Enqueue(start);
            while (pending.Count>0)
            {
                int entry=pending.Dequeue(),row=entry/size;
                visited.Add(entry);
                for (int step=-1;step<=1;step+=2)
                {
                    int cx=entry%size;
                    while (true)
                    {
                        cx=GridRoutes.Wrap(cx+step,size);
                        int cell=Cell(cx,row);
                        if (!Water(cell) || !visited.Add(cell)) break;
                        if (visited.Count>=100) return true;
                        EnqueueRow(row+1);
                        EnqueueRow(row-1);

                        void EnqueueRow(int nextRow)
                        {
                            int next=Cell(cx,nextRow);
                            if (!visited.Contains(next) && Water(next)) pending.Enqueue(next);
                        }
                    }
                }
                if (visited.Count>=100) return true;
            }
            return false;
        }

        private int? NextComputerSchool(InfernoOpening plan)
        {
            bool Missing(int model) => plan.WantsBuilding(model) &&
                !dwellings.Exists(site => site.Tribe == plan.Owner && site.Model == model) &&
                TickNumber >= plan.VillageRetry[model];
            if (Missing(7)) return 7;
            if (Missing(5)) return 5;
            if (Missing(6)) return 6;
            if (Missing(8)) return 8;
            return null;
        }

        private void TrainComputerFollowers(InfernoOpening plan)
        {
            foreach (var site in dwellings)
            {
                if (site.Tribe != plan.Owner || !site.Complete || !site.TrainingRole.HasValue ||
                    site.Construction.Trainee != null) continue;
                var hut=site.Construction;
                if (hut.QueuedCount!=0)
                {
                    var pupil=hut.Queue[0];
                    if (!pupil.IsWaitingForRoute || CanReachCell(pupil,hut.ApproachX,hut.ApproachZ)) continue;
                    CancelHutOrder(pupil);
                    pupil.Stop();
                }
                var role=site.TrainingRole.Value;
                int target=TribePopulation(plan.Owner)*plan.TrainingPercentage(role)/100;
                int specialists=RoleCount(plan.Owner,role);
                foreach (var other in dwellings)
                    if (other.Tribe==plan.Owner && other.TrainingRole==role)
                        specialists+=other.Construction.QueuedCount+(other.Construction.Trainee==null ? 0 : 1);
                if (specialists>=target) continue;
                var recruit = NearestFreeBuilder(plan.Owner, hut.ApproachX, hut.ApproachZ, allowResidents: true, requireRoute: true);
                if (recruit != null) OrderTrain(recruit, site);
            }
        }

        private SimUnit NearestFreeBuilder(Tribe tribe, int x, int z, bool allowResidents = false, bool requireRoute = false)
        {
            SimUnit best = null;
            float nearest = float.MaxValue;
            foreach (var unit in enemies)
            {
                if (unit.Tribe != tribe || !unit.IsAlive || unit.IsPanicking) continue;
                bool resident = allowResidents && unit.Sheltered && unit.Role == UnitRole.Brave;
                if (!resident && (!IsUnassignedBrave(unit) || unit.Residence != null)) continue;
                float dx = GridRoutes.Delta(unit.X, x, world.Size), dz = GridRoutes.Delta(unit.Z, z, world.Size);
                float distance = dx * dx + dz * dz;
                if (distance >= nearest || (requireRoute && !CanReachCell(unit,x,z))) continue;
                best = unit;
                nearest = distance;
            }
            return best;
        }

        private bool BeginVillagePlot(InfernoOpening plan,int model)
        {
            if (TickNumber<plan.VillageRetry[model]) return false;
            var tower=dwellings.Find(site=>site.Tribe==plan.Owner && site.Model==4 && site.FrontierIndex<0);
            if (tower==null) return false;
            var door=TrainingHut.Facing(tower.Orientation,true);
            plan.VillageX=tower.X+door.x;
            plan.VillageZ=tower.Z+door.z;
            plan.VillageModel=model;
            plan.VillageFacing=settlementLayout.Next(4);
            plan.VillageIndex=0;
            AdvanceVillagePlot(plan);
            return true;
        }

        private void AdvanceVillagePlot(InfernoOpening plan)
        {
            // The fixed build side in all three level scripts visits the same rings as
            // the frontier tower orders. The chosen facing survives across search turns.
            const int candidateLimit=2000;
            int limit=Math.Min(candidateLimit,plan.VillageIndex+40);
            while (plan.VillageIndex<limit)
            {
                var (dx,dz)=TowerSearchOffset(plan.VillageIndex++);
                var plot=PlaceSettlementPlan(plan.Owner,plan.VillageModel,plan.VillageX+dx,plan.VillageZ+dz,
                    plan.VillageFacing,preserveVillageAccess:true);
                if (plot==null) continue;
                plan.PendingSite=plot;
                plan.NextDecision=TickNumber+3;
                plan.VillageModel=0;
                return;
            }
            if (plan.VillageIndex<candidateLimit) return;
            plan.VillageRetry[plan.VillageModel]=TickNumber+24;
            plan.VillageModel=0;
        }

        internal static IslandSimulation CreateFourTribeMatch(IPlayfield world, int x, int z,
            IReadOnlyList<(float x, float z)> blueBraves,
            IReadOnlyList<(Tribe tribe, UnitRole role, int x, int z)> opponents, int seed,ShoreRules shores=null)
        {
            var sim = new IslandSimulation(world, x, z, blueBraves,shores);
            sim.IsSkirmish = sim.IsFourTribeMatch = true;
            sim.tribalHomes[(int)Tribe.Blue] = (x,z);
            sim.recruitmentSeedPhase = seed & 7;
            sim.combatRandom = new Random(seed);
            sim.warriorLifeRandom = new Random(unchecked(seed + 1));
            sim.walkingPaces = new Random(unchecked(seed + 7));
            sim.buildingRandom = new Random(unchecked(seed + 3));
            sim.settlementLayout = new Random(unchecked(seed+6));
            sim.settlementTiming = new Random(unchecked(seed+8));
            sim.wildSearchTiming = new Random(unchecked(seed+9));
            sim.dwellingAppearance = new Random(unchecked(seed + 4));
            sim.dwellingApproach = new Random(unchecked(seed + 5));
            sim.swarmRandom = new Random(unchecked(seed + 2));
            sim.Shaman.SetLife(sim.RollShamanLife());
            foreach (var brave in sim.braves) brave.SetLife(sim.combatRandom.Next(768, 1024));
            foreach (var spawn in opponents)
            {
                var person = new SimUnit(spawn.role, spawn.x, spawn.z, world.Size, spawn.tribe, sim);
                if (spawn.role == UnitRole.Shaman) sim.tribalHomes[(int)spawn.tribe] = (spawn.x,spawn.z);
                person.SetLife(spawn.role == UnitRole.Shaman ? sim.RollShamanLife() :
                    spawn.role == UnitRole.Warrior ? sim.RollWarriorLife() : sim.combatRandom.Next(768, 1024));
                sim.enemies.Add(person);
            }
            for (int i=0;i<sim.tribalHomes.Length;i++)
            {
                var home=sim.tribalHomes[i];
                sim.homeAltitudes[i]=CircleAltitude(TerrainSurface.SpellAltitude(world,home.x,home.z));
            }
            sim.LivingEnemies = sim.enemies.Count;
            sim.StartSpellCharging();
            return sim;
        }

        internal SimUnit AddSettlementBrave(Tribe tribe, float x, float z)
        {
            var brave = new SimUnit(UnitRole.Brave, x, z, world.Size, tribe);
            brave.SetLife(combatRandom.Next(768, 1024));
            AddSettlementPerson(brave);
            return brave;
        }

        private void AddSettlementPerson(SimUnit person)
        {
            person.TrackCellEntries(this);
            if (person.Tribe == Tribe.Blue)
            {
                braves.Add(person);
                ActiveBraveCount = braves.Count;
            }
            else
            {
                enemies.Add(person);
                if (!person.IsGhost) LivingEnemies++;
            }
            IndexPerson(person);
            PersonAdded?.Invoke(person);
        }
    }
}
