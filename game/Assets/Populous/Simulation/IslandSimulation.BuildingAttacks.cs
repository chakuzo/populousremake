using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal enum RoofFireSource { SpellImpact, Spy, Earthquake }

    internal sealed partial class DakiniBuilding
    {
        internal readonly int X, Z, MaxWood;
        internal int EntranceX { get; private set; }
        internal int EntranceZ { get; private set; }
        private readonly int originalModel;
        internal int Model => Settlement?.Model ?? originalModel;
        internal readonly DwellingSite Settlement;
        private readonly Tribe mapOwner;
        internal bool IsPrison => originalModel==19;
        internal Tribe Owner => Settlement?.Tribe ?? mapOwner;
        internal string Name => Settlement?.Name ?? (IsPrison ? "Prison" : Model == 7 ? "Warrior Training Hut" : "Large Hut");
        private int standingWood;
        internal bool UnderConstruction => Settlement!=null && Settlement.Walls==null;
        internal bool IsMarkedPlan => UnderConstruction && Settlement.Construction.Stage<0;
        private bool foundationRemoved;
        internal int Wood
        {
            get => UnderConstruction ? Settlement.Construction.Wood : standingWood;
            private set
            {
                if (UnderConstruction) Settlement.Construction.Wood=value;
                else standingWood=value;
            }
        }
        internal int Damage { get; private set; }
        private Tribe? damageOwner, fireOwner;
        internal Tribe? DestroyedBy { get; private set; }
        internal int Durability => Math.Max(0, Wood / 100 * DamageThreshold - Damage);
        internal int MaxDurability => MaxWood / 100 * DamageThreshold;
        internal bool Destroyed => foundationRemoved || !UnderConstruction && Wood==0;
        internal bool Raised, HasSpecialAttacker;
        internal int Stage => Wood == MaxWood ? 4 : Wood * 4 / MaxWood;
        internal int LastVisualLossTurn { get; private set; } = -1000;
        private int[] stageLossTurns;
        internal int StageLossTurn(int stage) => stageLossTurns?[stage] ?? -1000;
        internal int LastLostModel { get; private set; }
        internal int LastLossTurn { get; private set; } = -1000;
        internal int LastDamageLossTurn { get; private set; } = -1000;
        internal int BurnStartTurn { get; private set; } = -1000;
        internal int BurningModel { get; private set; }
        internal int FireStateTurn { get; private set; } = -1000;
        internal int FireEscapeTurn { get; private set; } = -1;
        internal int LastDirectStrikeTurn { get; private set; } = -1000;
        internal bool IsBurning(int turn) => turn-FireStateTurn<126;
        internal bool Ignite(int turn,RoofFireSource source=RoofFireSource.SpellImpact,Tribe? owner=null)
        {
            if (Destroyed) return false;
            if (source!=RoofFireSource.Spy) LastDirectStrikeTurn=turn;
            if (IsBurning(turn)) return false;
            fireOwner=owner;
            BurnStartTurn=turn;
            BurningModel=Model;
            // A Spy creates the side flames one turn before the building
            // processes the same fire sequence as a direct bolt.
            FireStateTurn=turn+(source==RoofFireSource.Spy ? 1 : 0);
            FireEscapeTurn=source==RoofFireSource.Earthquake ? -1 : Model==4 ? turn : FireStateTurn+7;
            return true;
        }

        internal int RockTurns { get; private set; }
        internal int LastRoofBlow=-1000;
        internal int Roll { get; private set; }
        internal int Tilt { get; private set; }
        private int DamageThreshold => IsPrison ? 22000 : 2000;

        internal DakiniBuilding(IPlayfield world, int model, int x, int z, DwellingSite settlement = null,Tribe owner=Tribe.Dakini)
        {
            X = x;
            Z = z;
            originalModel = model;
            if (model>=0 && model<18) Foundation=settlement?.Construction.Ground ?? TrainingHut.GradingArea(model,0);
            mapOwner=owner;
            Settlement = settlement;
            if (settlement==null) RefreshEntrance(world);
            else
            {
                EntranceX=settlement.Construction.ApproachX;
                EntranceZ=settlement.Construction.ApproachZ;
            }
            standingWood = MaxWood = settlement?.Construction.RequiredWood ?? (IsPrison ? 100 : model == 7 ? 800 : 300);
        }

        internal void RemoveFoundation() => foundationRemoved=true;

        internal void RefreshEntrance(IPlayfield world)
        {
            int x=X,z=Z;
            world.Buildings.Redirect(ref x,ref z);
            EntranceX=x;
            EntranceZ=z;
        }

        internal void Repair(int wood) => Wood = Math.Min(MaxWood,Wood+wood);

        internal void ReclaimTimber(int turn)
        {
            Wood = Math.Max(0,Wood-100);
            LastLossTurn = turn;
        }

        internal void StartNextTier()
        {
            Wood = 100;
            Damage = RockTurns = Roll = Tilt = 0;
            FireEscapeTurn=-1;
            FireStateTurn = BurnStartTurn = LastDirectStrikeTurn = LastLossTurn = LastDamageLossTurn = LastVisualLossTurn = -1000;
        }

        internal void Hit(int amount,Tribe? owner=null)
        {
            if (amount<=0) return;
            Damage+=amount;
            damageOwner=owner;
        }

        internal void Rock(int turns) => RockTurns = turns;

        // At specialist schools the attacker walks through the same interior point
        // as a graduate, then takes a chopping position one cell from it. A tower's
        // work circle is much smaller and rotates with its offset from the plan.
        internal bool HasWorkCircle => Settlement!=null && (SchoolDoorways.Has(Model) || Model==4);
        internal (float x,float z) ShotTarget => HasWorkCircle ? WorkCentre : (X,Z);
        internal (float x,float z) WorkCentre
        {
            get
            {
                var hut=Settlement.Construction;
                if (SchoolDoorways.Has(Model)) return (hut.ExitX,hut.ExitZ);
                var facing=TrainingHut.Facing(hut.Orientation,false);
                return (X+facing.x*.125f,Z+facing.z*.125f);
            }
        }

        internal bool Advance(int turn)
        {
            if (Destroyed) return false;
            if (RockTurns > 0)
            {
                int phase = TimeSlice(turn);
                RockTurns--;
                Roll = RockTurns == 0 ? 0 : (phase & 2) == 0 ? -2 : 2;
                Tilt = RockTurns == 0 ? 0 : ((phase + 1) & 2) == 0 ? -2 : 2;
            }
            // EE checks for wood loss after crossing 2000, then retains the excess damage.
            if (!IsPrison && turn - FireStateTurn == 47) LoseWood(turn,fireOwner);
            bool recovering=(TimeSlice(turn)&3)==0;
            if (IsPrison && recovering && Damage>0) Damage--;
            if (!Destroyed && (IsPrison ? Damage>=DamageThreshold : Damage>DamageThreshold))
            {
                Damage -= DamageThreshold;
                LoseWood(turn,damageOwner);
            }
            if (!IsPrison && recovering && Damage>0) Damage--;
            return LastLossTurn == turn;
        }

        internal void Collapse(int turn)
        {
            while (!Destroyed) LoseWood(turn);
        }

        internal void LoseWood(int turn,Tribe? owner=null)
        {
            int oldStage = Stage;
            Wood = Math.Max(0,Wood-100);
            if (UnderConstruction && Wood==0) RemoveFoundation();
            if (Destroyed) DestroyedBy=owner;
            if (Destroyed || Stage != oldStage)
            {
                stageLossTurns ??= new int[5];
                stageLossTurns[oldStage]=turn;
                LastLostModel=Model;
                LastVisualLossTurn=turn;
                // The object returns upright when its faces detach. This turn's worker can start a fresh rock.
                RockTurns=Roll=Tilt=0;
            }
            LastLossTurn = turn;
            LastDamageLossTurn = turn;
        }

        private int TimeSlice(int turn) => Settlement==null ? turn+(Model==7 ? 2 : 0) :
            turn-Settlement.Construction.FoundationReadyTurn;
    }

    public sealed partial class SimUnit
    {
        internal DakiniBuilding BuildingTarget;
        internal bool BuildingAreaOrder;
        internal bool AtBuilding, HittingBuilding;
        internal float WallX, WallZ;
        internal float ShamanWorkX, ShamanWorkZ;
        internal int WorkUntil;
        internal int WallAnimationStart;
        internal int HouseApproachSteps;
        internal int BuildingDraw
        {
            get
            {
                if (BuildingTarget==null || !AtBuilding) return -1;
                if (Role==UnitRole.Shaman) return HittingBuilding ? 424 : 616;
                if (!HittingBuilding) return 40;
                return BuildingTarget.IsMarkedPlan ? 96 : 88;
            }
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<DakiniBuilding> dakiniBuildings = new List<DakiniBuilding>();
        internal IReadOnlyList<DakiniBuilding> DakiniBuildings => dakiniBuildings;
        // Keep completed-wall journal IDs in completion order. A roof already
        // occupies the map and can burn while its builders are still working.
        private readonly List<DakiniBuilding> raisedBuildings = new();
        internal IReadOnlyList<DakiniBuilding> RaisedBuildings => raisedBuildings;
        private void RegisterRoof(DakiniBuilding wall)
        {
            if (wall.Raised) return;
            wall.Raised=true;
            if (wall.Settlement?.IsHouse==true)
            {
                // Each new building starts its TimeSlice at the serial of its creation.
                // A household asks for a Brave on the turn after each sixteenth slice.
                wall.Settlement.FirstResidentSearch=TickNumber+17-(raisedBuildings.Count&15);
            }
            raisedBuildings.Add(wall);
        }
        private bool KnownAssaultTarget(DakiniBuilding wall) => wall!=null && (wall.UnderConstruction ?
            wall.Settlement.AssaultTarget==wall && dwellings.Contains(wall.Settlement) : dakiniBuildings.Contains(wall));

        // Older journals store completed walls in completion order. A plan can
        // receive an order before it joins that list, while it still has a site.
        private const int FoundationOrderOffset=1<<30;
        private int WallOrderId(DakiniBuilding wall)
        {
            if (wall?.UnderConstruction!=true) return dakiniBuildings.IndexOf(wall);
            int index=dwellings.IndexOf(wall.Settlement);
            return index<0 ? -1 : FoundationOrderOffset+index;
        }
        private DakiniBuilding WallFromOrder(int id) => id<FoundationOrderOffset ?
            dakiniBuildings[id] : dwellings[id-FoundationOrderOffset].AssaultTarget;
        // The native sound events are emitted by the attacker (CHOP_WOOD) or by the hut (WOOD_STRESS).
        internal event Action<DakiniBuilding, bool> BuildingSound;

        private Random buildingRandom;

        internal void StartBuildingAttacks(IEnumerable<(int model, int x, int z)> sites, int seed)
        {
            buildingRandom = new Random(seed);
            foreach (var site in sites)
            {
                var wall=new DakiniBuilding(world,site.model,site.x,site.z);
                RegisterRoof(wall);
                dakiniBuildings.Add(wall);
            }
        }

        // The first shock scans the map clockwise from the centre, stopping before
        // square 24. A person changes the impulse that reaches objects later in the scan.
        private static readonly int[,] RoofShockOrder={
            {19,18,17,16,15},
            {20, 6, 5, 4,14},
            {21, 7, 0, 3,13},
            {22, 8, 1, 2,12},
            {23,24, 9,10,11}
        };

        private readonly long[] roofCellEntries=new long[24];

        private uint RoofShockMask(int cx,int cz,Tribe caster,LightningStrike bolt)
        {
            bool loaded=bolt!=null;
            Array.Clear(roofCellEntries,0,roofCellEntries.Length);
            void Visit(SimUnit unit)
            {
                if (!unit.IsAlive || unit.IsInsideHut || unit.Boat!=null) return;
                int dx=(int)GridRoutes.Delta(cx,GridRoutes.Nearest(unit.X,world.Size),world.Size);
                int dz=(int)GridRoutes.Delta(cz,GridRoutes.Nearest(unit.Z,world.Size),world.Size);
                if (!InsideFirstBlastWave(dx,dz)) return;
                int i=RoofShockOrder[dz+2,dx+2];
                if (unit.CellEntryOrder<=Math.Abs(roofCellEntries[i])) return;
                bool enemy=!Allied(unit.Tribe,caster) && unit.Tribe!=Tribe.Neutral;
                roofCellEntries[i]=enemy ? unit.CellEntryOrder : -unit.CellEntryOrder;
            }
            Visit(Shaman);
            for (int i=0;i<ActiveBraveCount;i++) Visit(braves[i]);
            foreach (var p in enemies) Visit(p);
            foreach (var p in wildmen) Visit(p.Body);
            // Lightning strikes the target square before its travelling shock. A
            // Blast always leaves the centre with its ordinary single direct hit.
            if (bolt!=null)
            {
                if (Math.Abs(roofCellEntries[0])>bolt.LastStruckOrder) loaded=roofCellEntries[0]>0;
                else if (bolt.LastStruckTribe.HasValue)
                    loaded=!Allied(bolt.LastStruckTribe.Value,caster) && bolt.LastStruckTribe!=Tribe.Neutral;
                if (bolt.LostRoofImpulse) loaded=false;
            }
            uint mask=0;
            for (int i=0;i<24;i++)
            {
                uint bit=1u<<i;
                if (loaded) mask|=bit;
                if (i>0 && roofCellEntries[i]!=0) loaded=roofCellEntries[i]>0;
            }
            return mask;
        }

        private void StrikeBuildings(float x,float z,Tribe caster,bool blast=false,LightningStrike bolt=null,FireDisasterCast storm=null)
        {
            if (raisedBuildings.Count==0) return;
            int cellX = GridRoutes.Nearest(x, world.Size), cellZ = GridRoutes.Nearest(z, world.Size);
            uint shock=blast || bolt!=null ? RoofShockMask(cellX,cellZ,caster,bolt) : 0;
            foreach (var site in raisedBuildings)
            {
                if (site.Destroyed) continue;
                int dx = (int)GridRoutes.Delta(cellX, site.X, world.Size);
                int dz = (int)GridRoutes.Delta(cellZ, site.Z, world.Size);
                int ax = Math.Abs(dx), az = Math.Abs(dz);
                // The Balloon Hut arm extends three squares beyond the plan mark.
                if (ax>5 || az>5 || storm!=null && CellDistance(storm.X,storm.Z,site.X,site.Z)>
                    FireDisasterCast.StormRadius*FireDisasterCast.StormRadius) continue;
                int plotHits=0;
                if (!Allied(site.Owner,caster))
                {
                    BuildingPlots.VisitFootprint(site.Settlement?.PlanModel ?? 0,site.Settlement?.Orientation ?? 0,
                        (px,pz)=>{ if (InsideFirstBlastWave(dx+px,dz+pz)) plotHits++; });
                }
                var cell=site.EntityCell(world.Size);
                int entityX=(int)GridRoutes.Delta(cellX,cell.x,world.Size);
                int entityZ=(int)GridRoutes.Delta(cellZ,cell.z,world.Size);
                int entityHits=entityX==0 && entityZ==0 ? 1 : 0;
                if (InsideFirstBlastWave(entityX,entityZ) && (shock&(1u<<RoofShockOrder[entityZ+2,entityX+2]))!=0)
                    entityHits++;
                site.Hit(40 * (plotHits + entityHits),caster);
            }
        }

        internal event System.Action<Tribe> SpyIgnited;

        private void IgniteRoof(DakiniBuilding site,RoofFireSource source,Tribe owner)
        {
            if (!site.Ignite(TickNumber,source,owner)) return;
            if (source==RoofFireSource.Spy) SpyIgnited?.Invoke(owner);
            if (IsSkirmish) FrightenBesideBurningRoof(site);
        }

        private void IgniteBuildingAt(float x,float z,Tribe owner,LightningStrike bolt=null)
        {
            int cellX=GridRoutes.Nearest(x,world.Size),cellZ=GridRoutes.Nearest(z,world.Size);
            foreach (var site in raisedBuildings)
            {
                // The two authored skirmish huts cover nine squares. Constructed
                // roofs use their own rotated plan, including a tower's single square.
                bool hit=site.Settlement==null ?
                    Math.Abs(GridRoutes.Delta(site.X,cellX,world.Size))<=1 &&
                    Math.Abs(GridRoutes.Delta(site.Z,cellZ,world.Size))<=1 :
                    world.Buildings.Contains(cellX,cellZ,site.X,site.Z);
                if (!hit && !(IsFourTribeMatch && bolt!=null && site.Model==4 && DirectBolt(bolt,site.X,site.Z))) continue;
                IgniteRoof(site,RoofFireSource.SpellImpact,owner);
                if (bolt!=null && site.BurnStartTurn==TickNumber && (bolt.StruckTribes&(1<<(int)site.Owner))!=0 &&
                    site.HasSideFlameAt(cellX,cellZ,world.Size)) bolt.LostRoofImpulse=true;
            }
        }

        private void ClearDakiniBuildings(TrainingHutPlacement placement)
        {
            foreach (var site in dakiniBuildings)
            {
                if (!site.Destroyed) continue;
                world.Buildings.SetOccupied(site.X, site.Z, site.EntranceX, site.EntranceZ, true);
                placement?.ChangeLevelBuilding(site.X, site.Z, 1);
            }
            dakiniBuildings.Clear();
            raisedBuildings.Clear();
        }

        internal bool OrderBuildingAttack(SimUnit unit,DakiniBuilding site) =>
            BeginBuildingAttack(unit,site,areaOrder:false);

        private bool BeginBuildingAttack(SimUnit unit,DakiniBuilding site,bool areaOrder)
        {
            if (unit?.Boat!=null)
            {
                if (!areaOrder || !CanCommandUnit(unit) || unit.IsGhost || unit.IsPanicking || HoldingPlayerCast(unit) ||
                    site==null || site.Destroyed || Allied(site.Owner,unit.Tribe) || !KnownAssaultTarget(site)) return false;
                // Selecting an occupant for a roof attack gives the same area order
                // to the crew. The pilot can land even when only his gunner was selected.
                bool accepted=false;
                foreach (var rider in unit.Boat.Passengers)
                    if (CanCommandUnit(rider) && !rider.IsGhost && !rider.IsPanicking && !HoldingPlayerCast(rider))
                        accepted|=OrderEmbarkedRoofAttack(rider,site);
                return accepted;
            }
            if (unit?.Role==UnitRole.Spy && site?.IsPrison!=true) return OrderSabotage(unit,site);
            bool available = CanCommandUnit(unit) || (IsFourTribeMatch && !SkirmishEnded && unit != null && unit.IsAlive &&
                !unit.IsAirborne && !CommittedToEncounter(unit) && enemies.Contains(unit));
            if (!available || unit.IsGhost || site==null || HoldingPlayerCast(unit) || Allied(site.Owner,unit.Tribe) ||
                site.Destroyed || !KnownAssaultTarget(site) || unit.IsInsideHut) return false;
            // A player's roof click gives an area order. A Preacher turns it
            // into a ground sermon at the building's approach cell.
            if (unit.Role==UnitRole.Preacher) return areaOrder && OrderPreach(unit,site.EntranceX,site.EntranceZ);
            if (unit.BuildingTarget!=site)
            {
                ClearCurrentOrder(unit);
                unit.Stop();
                unit.BuildingTarget=site;
                unit.HasAttackOrder=true;
                if (unit.Role==UnitRole.Firewarrior) unit.NextFireTurn=Math.Max(unit.NextFireTurn,TickNumber+2);
                var aim=site.ShotTarget;
                if (unit.Role!=UnitRole.Firewarrior || site.IsMarkedPlan || !CanFireFromGround(unit,aim.x,aim.z))
                    OrderWallApproach(unit,site);
            }
            unit.BuildingAreaOrder=areaOrder;
            if (ResumeAfterPanic && areaOrder && (OnShores || unit.Tribe==Tribe.Blue)) unit.PanicUntil=0;
            unit.AutoVolley=false;
            return true;
        }

        private void OrderWallApproach(SimUnit unit,DakiniBuilding site)
        {
            // Inside a staffed school's footprint the original attacker walks
            // to the pupil's doorway without first backtracking to the street.
            if (site.Settlement?.Construction.Trainee!=null &&
                world.Buildings.Contains(GridRoutes.Nearest(unit.X,world.Size),GridRoutes.Nearest(unit.Z,world.Size),site.X,site.Z))
                return;
            if (site.IsPrison || site.Settlement?.IsHouse==true)
            {
                float dx=GridRoutes.Delta(site.X,unit.X,world.Size),dz=GridRoutes.Delta(site.Z,unit.Z,world.Size);
                int sideX=Math.Abs(dx)>Math.Abs(dz) ? Math.Sign(dx) : 0;
                int sideZ=sideX==0 ? (dz>=0 ? 1 : -1) : 0;
                int x=GridRoutes.Wrap(site.X+2*sideX,world.Size),z=GridRoutes.Wrap(site.Z+2*sideZ,world.Size);
                if (!world.Buildings.Contains(x,z) && GridRoutes.WalkHeight(world,x,z)>world.WaterHeight+1)
                {
                    SetMoveGoal(unit,x,z);
                    if (!unit.IsWaitingForRoute) return;
                }
            }
            SetMoveGoal(unit,site.EntranceX,site.EntranceZ);
            if (!site.HasWorkCircle || !unit.IsWaitingForRoute) return;
            var outward=TrainingHut.Facing(site.Settlement.Orientation,true);
            float side=GridRoutes.Delta(site.EntranceX,unit.X,world.Size)*outward.z-
                GridRoutes.Delta(site.EntranceZ,unit.Z,world.Size)*outward.x;
            int nearest=side>=0 ? 1 : -1;
            // An attacker can round a dry front corner when the central doorway is at sea.
            for (int edge=0;edge<2;edge++)
            for (int sideIndex=0;sideIndex<2;sideIndex++)
            {
                int flank=(edge+1)*(sideIndex==0 ? nearest : -nearest);
                int x=GridRoutes.Wrap(site.EntranceX+flank*outward.z-edge*outward.x,world.Size);
                int z=GridRoutes.Wrap(site.EntranceZ-flank*outward.x-edge*outward.z,world.Size);
                if (world.Buildings.Contains(x,z) || !TryMoveCell(ref x,ref z) || !CanReachCell(unit,x,z)) continue;
                SetMoveGoal(unit,x,z);
                return;
            }
        }

        private void ApproachHouseWall(SimUnit unit,DakiniBuilding site)
        {
            // In the four ordinary assaults the pathfinder led the Warrior to the outer
            // edge. He cut a corner, approached the hut centre, then took his first work spot.
            // The open back of the same hut admitted the southern attacker directly.
            int facing=site.Settlement.Orientation;
            int fx=facing==1 ? 1 : facing==3 ? -1 : 0,fz=facing==0 ? 1 : facing==2 ? -1 : 0;
            float dx=GridRoutes.Delta(site.X,unit.X,world.Size),dz=GridRoutes.Delta(site.Z,unit.Z,world.Size);
            float side=dx*fz-dz*fx,front=dx*fx+dz*fz;
            bool back=front<0 && -front>=Math.Abs(side);
            unit.HouseApproachSteps=back ? 1 : 2;
            float cornerX=back ? 0 : side<0 ? -1.35f : 1.35f;
            float cornerZ=back ? 0 : front>Math.Abs(side) ? 1.35f : -1.35f;
            unit.WallX=GridRoutes.Wrap(site.X+cornerX*fz+cornerZ*fx,world.Size);
            unit.WallZ=GridRoutes.Wrap(site.Z-cornerX*fx+cornerZ*fz,world.Size);
        }

        private bool AdvanceBuildingAttacks()
        {
            bool openedPlot = false;
            // Building processing precedes this turn's contributions from individual workers.
            foreach (var site in dakiniBuildings)
            {
                site.Advance(TickNumber);
                if (site.LastLossTurn == TickNumber && site.Destroyed)
                {
                    world.Buildings.SetOccupied(site.X, site.Z, 0, 0, false);
                    hutPlacement?.ChangeLevelBuilding(site.X, site.Z, -1);
                    if (site.Settlement != null) RemoveSettlement(site.Settlement);
                    openedPlot = true;
                }
                // Preserve the combat random stream. On the Shores only a
                // physical blow below makes a sound, never residual damage.
                if (!site.Destroyed && (site.Damage>0 || site.RockTurns>0) && (TickNumber & 3) == 0 &&
                    buildingRandom.Next(4) == 0 && !OnShores)
                    BuildingSound?.Invoke(site, true);
            }
            int count = ActiveBraveCount + (IsFourTribeMatch ? enemies.Count : 0);
            int participants=count+(Shaman.BuildingTarget!=null || Shaman.InterruptedSettlement!=null ? 1 : 0);
            for (int i = 0; i < participants; i++)
            {
                var unit = i==count ? Shaman : i < ActiveBraveCount ? braves[i] : enemies[i-ActiveBraveCount];
                ResumeSettlementOrder(unit);
                var site = unit.BuildingTarget;
                if (site == null) continue;
                if (site.Destroyed || SkirmishEnded || !unit.IsAlive || OnShores &&
                    (!unit.HasAttackOrder && !unit.AutoVolley || Allied(site.Owner,unit.Tribe) || unit.IsInsideHut || unit.IsDrowning || unit.Boat!=null))
                {
                    unit.Stop();
                    CancelAttack(unit);
                    continue;
                }
                if (ChallengeRoofAttacker(unit,site) || unit.Role==UnitRole.Firewarrior && !site.IsMarkedPlan || unit.IsAirborne || unit.GroundShoved || unit.OrderSuspended || unit.HasDestination || unit.InCombat) continue;
                if(OnShores && (unit.IsPanicking || unit.ListeningTo!=null || HoldingPlayerCast(unit)))continue;
                if(OnShores && CellDistance(unit.X,unit.Z,site.X,site.Z)>16)
                {
                    // A blast or a new coastline can leave the old work point
                    // far behind. Walk back before doing any more damage.
                    unit.HittingBuilding=unit.AtBuilding=false;
                    OrderWallApproach(unit,site);
                    continue;
                }
                if (!unit.AtBuilding)
                {
                    // Wall work moves the attacker away from the approach.
                    // A later attack at that same doorway must walk back out.
                    if(OnShores)unit.Stop();
                    unit.AtBuilding = true;
                    unit.WallAnimationStart=TickNumber;
                    if (site.Settlement?.IsHouse==true) ApproachHouseWall(unit,site);
                    else if (site.Settlement?.Construction.Trainee!=null)
                    {
                        unit.WallX=site.Settlement.Construction.ExitX;
                        unit.WallZ=site.Settlement.Construction.ExitZ;
                    }
                    else if (site.HasWorkCircle)
                    {
                        (unit.WallX,unit.WallZ)=site.WorkCentre;
                        unit.HouseApproachSteps=1;
                    }
                    else PickWall(unit,site);
                }
                if (unit.HittingBuilding && TickNumber>=unit.WorkUntil)
                {
                    if (site.IsMarkedPlan)
                    {
                        site.RemoveFoundation();
                        continue;
                    }
                    PickWall(unit,site);
                    // The first walking frame is at the old work spot, even when
                    // the next point on a tower is less than one walking step away.
                    if (site.HasWorkCircle || unit.Role==UnitRole.Shaman) continue;
                }
                if (!unit.HittingBuilding)
                {
                    float dx = GridRoutes.Delta(unit.X, unit.WallX, world.Size);
                    float dz = GridRoutes.Delta(unit.Z, unit.WallZ, world.Size);
                    float distance = (float)Math.Sqrt(dx * dx + dz * dz);
                    float step = unit.Role==UnitRole.Shaman && unit.FirstRoofStrike>=0 ? 8f/512 : 66f/512;
                    if (distance > step)
                    {
                        Face(unit, unit.WallX, unit.WallZ);
                        unit.X = GridRoutes.Wrap(unit.X + step * unit.FacingX, world.Size);
                        unit.Z = GridRoutes.Wrap(unit.Z + step * unit.FacingZ, world.Size);
                        continue;
                    }
                    if (site.HasWorkCircle) Face(unit,unit.WallX,unit.WallZ);
                    unit.X = unit.WallX;
                    unit.Z = unit.WallZ;
                    if (unit.HouseApproachSteps>0)
                    {
                        if (--unit.HouseApproachSteps==0) PickWall(unit,site);
                        else { unit.WallX=site.X;unit.WallZ=site.Z; }
                        continue;
                    }
                    if (!site.HasWorkCircle) Face(unit, site.X, site.Z);
                    unit.HittingBuilding = true;
                    if(OnShores)
                    {
                        unit.WallAnimationStart=TickNumber;
                        RevealFollower(unit);
                    }
                    if (unit.FirstRoofStrike<0)
                    {
                        unit.FirstRoofStrike=TickNumber;
                        if (unit.Role==UnitRole.Shaman) { unit.ShamanWorkX=unit.X; unit.ShamanWorkZ=unit.Z; }
                    }
                    if (site.IsMarkedPlan)
                    {
                        unit.WorkUntil=TickNumber+17;
                        continue;
                    }
                    unit.WorkUntil = TickNumber + buildingRandom.Next(8, 24);
                    if (site.IsPrison) unit.WorkUntil=int.MaxValue;
                    if (site.Settlement?.Construction.Trainee!=null) unit.WorkUntil=Math.Max(unit.WorkUntil,TickNumber+16);
                    if (!OnShores && site.Settlement?.Construction.Trainee==null) BuildingSound?.Invoke(site, false);
                }
                if (site.IsMarkedPlan) continue;
                // Occupied schools rock and creak during the challenge. Damage
                // begins only if the attacker returns to the undefended roof.
                if (site.Settlement?.Construction.Trainee==null)
                    site.Hit(unit.Role switch { UnitRole.Warrior=>12, UnitRole.Shaman=>10, _=>7 },unit.Tribe);
                if(!OnShores)site.Rock(6);
                else
                {
                    RevealFollower(unit);
                    int cycle=unit.Role==UnitRole.Shaman ? 10 : 8;
                    if((TickNumber-unit.WallAnimationStart)%cycle!=cycle/2 || TickNumber-site.LastRoofBlow<4)continue;
                    site.LastRoofBlow=TickNumber;
                    site.Rock(4);
                    BuildingSound?.Invoke(site,false);
                }
            }
            return openedPlot;
        }

        private void PickWall(SimUnit unit, DakiniBuilding site)
        {
            if (unit.Role==UnitRole.Shaman && unit.FirstRoofStrike>=0)
            {
                // Both World 1 roofs show a one- or two-turn shuffle between standing bouts.
                var offset=LandBridgeFlight.OffsetAtAngle(buildingRandom.Next(2048),buildingRandom.Next(13));
                unit.WallX=GridRoutes.Wrap(unit.ShamanWorkX+offset.x/512f,world.Size);
                unit.WallZ=GridRoutes.Wrap(unit.ShamanWorkZ+offset.z/512f,world.Size);
                unit.HittingBuilding=false;
                return;
            }
            if (site.IsPrison)
            {
                var offset=LandBridgeFlight.OffsetAtAngle(buildingRandom.Next(2048),880);
                unit.WallX=GridRoutes.Wrap(site.X+offset.x/512f,world.Size);
                unit.WallZ=GridRoutes.Wrap(site.Z+offset.z/512f,world.Size);
                unit.HittingBuilding=false;
                return;
            }
            if (site.HasWorkCircle)
            {
                var centre=site.WorkCentre;
                double bearing=buildingRandom.Next(2048)*Math.PI/1024;
                float workRadius=site.Model==4 ? 32f/512 : 1f;
                unit.WallX=GridRoutes.Wrap(centre.x+(float)Math.Sin(bearing)*workRadius,world.Size);
                unit.WallZ=GridRoutes.Wrap(centre.z+(float)Math.Cos(bearing)*workRadius,world.Size);
                unit.HittingBuilding=false;
                return;
            }
            if (site.Settlement?.IsHouse==true)
            {
                // EE Warriors walked between points on the circumference of the dwelling.
                // The broad third style has its contact circle displaced toward the frontage.
                double angle=buildingRandom.Next(2048)*Math.PI/1024;
                float offset=site.Settlement.HouseVariant==2 ? .36f : 0;
                int facing=site.Settlement.Orientation;
                float x=(float)Math.Sin(angle)*.5f+offset*(facing==1 ? 1 : facing==3 ? -1 : 0);
                float z=(float)Math.Cos(angle)*.5f+offset*(facing==0 ? 1 : facing==2 ? -1 : 0);
                unit.WallX=GridRoutes.Wrap(site.X+x,world.Size);
                unit.WallZ=GridRoutes.Wrap(site.Z+z,world.Size);
                unit.HittingBuilding=false;
                return;
            }
            // EE walkers stop at a series of different points on the same hut. Sample within
            // the measured wall bounds in map-space, independently for every attacker.
            float radius = site.Model == 7 ? 1f : .5f;
            unit.WallX = GridRoutes.Wrap(site.X + (float)(2 * buildingRandom.NextDouble() - 1) * radius, world.Size);
            unit.WallZ = GridRoutes.Wrap(site.Z + (site.Model == 7 ? .7f : .2f) +
                (float)(2 * buildingRandom.NextDouble() - 1) * radius, world.Size);
            unit.HittingBuilding = false;
        }

        private static void ClearBuildingAttack(SimUnit unit)
        {
            if(unit.BuildingTarget?.Settlement?.Model==4)unit.DoorStep=false;
            unit.BuildingTarget = null;
            unit.BuildingAreaOrder=false;
            unit.FirstRoofStrike=-1;
            unit.AtBuilding = unit.HittingBuilding = false;
            unit.HouseApproachSteps=0;
        }
    }
}
