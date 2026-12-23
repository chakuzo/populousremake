using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public enum UnitRole { Shaman, Brave, Warrior, Firewarrior, Preacher, Spy, Wildman }
    public enum Tribe { Blue, Dakini, Chumara, Matak, Violet, Ember, Teal, Ivory, Neutral = 8 }
    public enum SpellPhase { Idle, Windup, Rising, Recovery }
    public enum WorshipSite { LandBridge, Lightning, Vault, Firestorm, Angel, Volcano }
    internal enum DiscoveryCue { Reveal, SpellRise }

    public sealed partial class SimUnit
    {
        public UnitRole Role { get; }
        internal bool InterruptedOpeningRitual;
        // The original eight can receive orders from the first frame. A
        // personal order brings that person's transformation forward.
        internal int FoundingTurn=-1;
        internal bool FoundingAt(int turn)=>FoundingTurn>=0 && turn<FoundingTurn &&
            !InterruptedOpeningRitual && IsAlive && !IsAirborne && !GroundShoved;
        public bool IsPrayingToShaman { get; internal set; }
        private IslandSimulation cellMap;
        internal bool UsesShoreClock => cellMap?.OnShores==true;
        private float x,z;
        internal long CellEntryOrder { get; private set; }
        public float X { get => x; internal set => SetCoordinate(ref x,value); }
        public float Z { get => z; internal set => SetCoordinate(ref z,value); }

        internal void TrackCellEntries(IslandSimulation map)
        {
            if (cellMap==map) return;
            cellMap=map;
            CellEntryOrder=map.NextPersonCellEntry();
            MarchLookPhase=map.NextMarchLookPhase();
        }

        private void SetCoordinate(ref float coordinate,float value)
        {
            if (cellMap!=null && cellMap.PersonCell(coordinate)!=cellMap.PersonCell(value))
                CellEntryOrder=cellMap.NextPersonCellEntry();
            coordinate=value;
        }
        public float FacingX { get; internal set; }
        public float FacingZ { get; internal set; } = 1;
        public bool HasDestination { get; internal set; }
        internal bool WalkingToPlayerDestination, WadingAshore, FinishCastingStep;
        internal int ResumeMovementAfterCast = -1;
        public bool IsWaitingForRoute => HasDestination && !IsMoving;
        public bool IsMoving => IsAlive && !InCombat &&
            (DepartingSchool!=null ? SchoolExitWalking : DoorStep || ClosingWithinCell || EscortStepping || SteppingIntoPlace || replicaMoving ||
             (HasDestination && !waiting && route != null && next < route.Count));

        internal const int MaxPreviewSteps = 8;
        internal int PreviewStepCount
        {
            get
            {
                if (!HasDestination || !IsMoving || DepartingSchool!=null || DoorStep || ClosingWithinCell || IsInsideHut) return 0;
                if (replicaMoving) return replicaPreview?.Length ?? 0;
                return Math.Min(MaxPreviewSteps, route.Count - next);
            }
        }

        internal int PreviewStep(int offset)
        {
            if ((uint)offset >= PreviewStepCount) throw new ArgumentOutOfRangeException(nameof(offset));
            return replicaMoving ? replicaPreview[offset] : route[next + offset];
        }

        internal int GoalX, GoalZ;
        private List<int> route;
        private int next;
        private int failedOnTurn;
        private bool waiting;
        private bool refreshNavigation;
        internal int RunningPace { get; private set; }
        private int stridesRemaining;
        private bool lastGoalReached;
        private bool replicaMoving;
        private ushort[] replicaPreview;

        internal void ApplyReplica(float x, float z, float facingX, float facingZ, bool hasGoal, bool moving,
            int goalX, int goalZ, ushort[] preview = null)
        {
            route = null;
            X = x;
            Z = z;
            FacingX = facingX;
            FacingZ = facingZ;
            HasDestination = hasGoal;
            GoalX = goalX;
            GoalZ = goalZ;
            replicaMoving = moving;
            replicaPreview = preview;
        }

        public Tribe Tribe { get; }

        internal SimUnit(UnitRole role, float x, float z, int size, Tribe tribe = Tribe.Blue)
            : this(role,x,z,size,tribe,null) { }

        internal SimUnit(UnitRole role,float x,float z,int size,Tribe tribe,IslandSimulation map)
        {
            Tribe = tribe;
            DisguiseTribe = IntendedDisguise = tribe;
            Role = role;
            SetLife(role == UnitRole.Wildman ? 32 : role == UnitRole.Shaman ? 1600 : 900);
            X = GridRoutes.Wrap(x, size);
            Z = GridRoutes.Wrap(z, size);
            if (map!=null) TrackCellEntries(map);
        }

        internal void Stop()
        {
            LeaveStandingCell();
            DepartingSchool=null;
            SchoolExitWalking=false;
            WadingAshore=false;
            HasDestination = false;
            WalkingToPlayerDestination = false;
            FinishCastingStep = false;
            ClosingWithinCell = false;
            lastGoalReached = false;
            route = null;
            next = 0;
            ResetRunningPace();
        }

        internal void ResetRunningPace()
        {
            RunningPace=0;
            stridesRemaining=0;
        }

        internal bool AlreadyAtGoal(int x, int z) => lastGoalReached && GoalX == x && GoalZ == z;
        internal bool KeepsDestination(int x, int z) => HasDestination && GoalX == x && GoalZ == z;
        internal int ActiveRouteEnd(int fallback) => route != null && route.Count > 0 ? route[route.Count - 1] : fallback;

        internal void Plan(IPlayfield world, int turn)
        {
            WadingAshore=false;
            FindRoute(world);
            waiting = route == null;
            failedOnTurn = turn;
            refreshNavigation = false;
            lastGoalReached = false;
        }

        internal bool FailedRouteNeedsFooting(int turn) => HasDestination && waiting && route==null && turn==failedOnTurn+2;

        internal (int x,int z) FailedStride(IPlayfield world)
        {
            int dx=(int)Math.Round(GridRoutes.Delta(X,GoalX,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(Z,GoalZ,world.Size)*512);
            int heading=WalkingHeading(), goal=LandBridgeFlight.Heading(dx,dz);
            int difference=(goal-heading+2048)&2047;
            if (difference>1024) difference-=2048;
            heading=(heading+Math.Max(-256,Math.Min(256,difference)))&2047;
            return LandBridgeFlight.OffsetAtAngle(heading,WalkingStride(world,Role,heading));
        }

        internal bool HasWadingShore(IPlayfield world)
        {
            if (!WadingAshore || route==null || route.Count==0) return false;
            int first=route[0], x=first%world.Size, z=first/world.Size;
            return !world.Buildings.Contains(x,z) && GridRoutes.WalkHeight(world,x,z)>world.WaterHeight+1;
        }

        internal void WalkAshore(IPlayfield world,int x,int z,int inlandX=-1,int inlandZ=-1)
        {
            WadingAshore=true;
            GoalX=x; GoalZ=z; HasDestination=true;
            route=inlandX>=0 ? GridRoutes.Find(world,x,z,inlandX,inlandZ) : null;
            if (route!=null) { GoalX=inlandX;GoalZ=inlandZ; }
            else route=new List<int>{z*world.Size+x};
            next=0;
            waiting=false;
            lastGoalReached=false;
        }

        private void FindRoute(IPlayfield world)
        {
            bool leavingPlot = ResolveRoute(world, GoalX, GoalZ, out int start, out int end);
            int size = world.Size;
            route = GridRoutes.Find(world, start % size, start / size, end % size, end / size);
            next = GridRoutes.FirstStep(route?.Count ?? 0, leavingPlot);
        }

        internal bool ResolveRoute(IPlayfield world, int tx, int tz, out int start, out int end)
        {
            int x = GridRoutes.Nearest(X, world.Size);
            int z = GridRoutes.Nearest(Z, world.Size);
            bool leavingPlot = world.Buildings.Redirect(ref x, ref z);
            world.Buildings.Redirect(ref tx, ref tz);
            start = z * world.Size + x;
            end = tz * world.Size + tx;
            return leavingPlot;
        }

        internal void Advance(IPlayfield world, UnitRole role, int turn, bool terrainChanged,Random paces=null)
        {
            if (Boat != null || OrderSuspended || LastForcedStep==turn || GroundBurnUntil>=turn || turn<MarchAfterVolley) return;
            if (DepartingSchool!=null && !GroundShoved && !IsAirborne)
            {
                AdvanceSchoolExit(world,turn);
                return;
            }
            if (!HasDestination || GroundShoved || IsAirborne)
                return;
            if (waiting)
            {
                refreshNavigation |= terrainChanged;
                int age = turn - failedOnTurn;
                if (age == 1 && terrainChanged)
                {
                    // The first native command executes one turn after it was issued.
                    FindRoute(world);
                    if (route != null)
                    {
                        waiting = false;
                        return;
                    }
                }
                // Script4 sees new connectivity every eighth turn. Failed orders use
                // the refreshed navigation on the following turn. Fresh orders can
                // already use an open crossing while the zone query still reports zero.
                if (refreshNavigation && turn % 8 == 1)
                {
                    FindRoute(world);
                    refreshNavigation = false;
                }
                // Count2 ticks down from eight per cycle. On the third expiry the
                // person switches to the long wait, then retries on its 128-turn slice.
                bool retry = age == 3 || age == 12 || age == 21 || (age > 30 && turn % 128 == 0);
                if (route == null || !retry)
                    return;
                waiting = false;
                return; // The native walking state changes one frame before the first stride.
            }
            else if (route!=null)
            {
                refreshNavigation|=terrainChanged;
                if (terrainChanged && !NextStepIsOpen(world))
                    Plan(world,turn);
                else if (refreshNavigation && (turn&7)==1)
                {
                    refreshNavigation=false;
                    for (int i=Math.Max(1,next);i<route.Count;i++)
                    {
                        if (RouteEdgeIsOpen(world,i)) continue;
                        Plan(world,turn);
                        break;
                    }
                }
            }
            if (route == null)
                return;

            int x = route[next] % world.Size;
            int z = route[next] / world.Size;
            float dx = GridRoutes.Delta(X, x, world.Size);
            float dz = GridRoutes.Delta(Z, z, world.Size);
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            bool inStageCell = Math.Abs(dx) <= 0.5f && Math.Abs(dz) <= 0.5f;
            bool final = next == route.Count - 1;
            // Both native roles take at most 256 / 2048 of a full turn per tick.
            int heading=WalkingHeading();
            if (distance > 0.0001f)
            {
                int target=LandBridgeFlight.Heading((int)Math.Round(dx*512),(int)Math.Round(dz*512));
                int difference=((target-heading+1024)&2047)-1024;
                heading=(heading+Math.Max(-256,Math.Min(256,difference)))&2047;
                double angle=heading*(Math.PI/1024);
                FacingX=(float)Math.Sin(angle);
                FacingZ=(float)Math.Cos(angle);
            }
            if (paces!=null)
            {
                // Original walking orders draw a pace on the first stride and
                // again on strides 25, 50, 75, even on a straight, clear route.
                if (stridesRemaining==0)
                {
                    int basePace=BaseRunningPace(role);
                    stridesRemaining=RunningPace==0 ? 24 : 25;
                    RunningPace=basePace+paces.Next(basePace/4);
                }
                stridesRemaining--;
            }
            int stride=WalkingStride(world,role,heading);
            float speed=stride/512f;
            float startX=X,startZ=Z;
            bool IsDry(float px,float pz) =>
                GridRoutes.WalkHeight(world,GridRoutes.Nearest(px,world.Size),GridRoutes.Nearest(pz,world.Size))>world.WaterHeight ||
                TerrainSurface.SpellAltitude(world,px,pz)>world.WaterHeight;
            if (distance <= speed)
            {
                // A reachable shore cell may have only a sliver of dry ground.
                // End the casting step at the last dry point along this stride.
                if (final && FinishCastingStep && !IsDry(x,z) && IsDry(X,Z))
                {
                    int steps=(int)Math.Ceiling(distance*512);
                    for (int i=1;i<steps;i++)
                    {
                        float px=GridRoutes.Wrap(startX+dx*i/steps,world.Size);
                        float pz=GridRoutes.Wrap(startZ+dz*i/steps,world.Size);
                        if (!IsDry(px,pz)) break;
                        X=px; Z=pz;
                    }
                }
                else { X=x; Z=z; }
            }
            else
            {
                var motion=LandBridgeFlight.OffsetAtAngle(heading,stride);
                float toX=GridRoutes.Wrap(X+motion.x/512f,world.Size),toZ=GridRoutes.Wrap(Z+motion.z/512f,world.Size);
                // A diagonal route between two free cells can still round
                // into a corner of the school. Crossing that corner sends a
                // pupil back to the door instead of to their place in line.
                if(WorkAction==HutWorkAction.Queue && world.Buildings.Contains(GridRoutes.Nearest(toX,world.Size),GridRoutes.Nearest(toZ,world.Size)) &&
                    !world.Buildings.Contains(GridRoutes.Nearest(X,world.Size),GridRoutes.Nearest(Z,world.Size)))
                {
                    if(!world.Buildings.Contains(GridRoutes.Nearest(toX,world.Size),GridRoutes.Nearest(Z,world.Size)))toZ=Z;
                    else if(!world.Buildings.Contains(GridRoutes.Nearest(X,world.Size),GridRoutes.Nearest(toZ,world.Size)))toX=X;
                    else {toX=X;toZ=Z;}
                }
                // A turning stride can clip the wet corner between two legal
                // waypoints. Follow the dry bank along the unblocked axis.
                if (!WadingAshore && world is ICellNavigation map && map.UsesCellHeights &&
                    !IsDry(toX,toZ) && IsDry(X,Z))
                {
                    if (IsDry(X,toZ)) toX=X;
                    else if (IsDry(toX,Z)) toZ=Z;
                    else { toX=X; toZ=Z; }
                }
                X=toX; Z=toZ;
            }
            RecordGroundStep(GridRoutes.Delta(startX,X,world.Size),GridRoutes.Delta(startZ,Z,world.Size));
            if (final && (distance <= speed ||
                          (role == UnitRole.Shaman && !FinishCastingStep && turn % 4 == 2 && distance < 0.5f)))
            {
                int arrival=ArrivalCell;
                Stop();
                ArrivalCell=arrival;
                lastGoalReached = true;
            }
            else if (!final && inStageCell)
            {
                if (WadingAshore && next==0) WadingAshore=false;
                next++;
                if (!NextStepIsOpen(world))
                    Plan(world, turn);
            }
        }

        private int WalkingHeading() => (int)Math.Round(Math.Atan2(FacingX,FacingZ)*(1024/Math.PI))&2047;

        private float WalkingStep(IPlayfield world, UnitRole role) => WalkingStride(world,role,WalkingHeading())/512f;

        private int WalkingStride(IPlayfield world, UnitRole role,int heading)
        {
            int basePace=BaseRunningPace(role);
            int pace=RunningPace>0 ? RunningPace : basePace+(basePace/4-1)/2;
            return TerrainSurface.WalkingStride(world,X,Z,heading,pace*(IsBloodlusted ? 2 : 1));
        }

        private static int BaseRunningPace(UnitRole role) => role switch
        {
            UnitRole.Brave => 70, UnitRole.Warrior => 59, UnitRole.Firewarrior => 55,
            UnitRole.Spy => 66, UnitRole.Wildman => 40, _ => 58
        };

        private bool NextStepIsOpen(IPlayfield world)
        {
            if (next == 0 || next >= route.Count)
                return true;
            return RouteEdgeIsOpen(world,next);
        }

        private bool RouteEdgeIsOpen(IPlayfield world,int index)
        {
            int from = route[index-1];
            int to = route[index];
            return GridRoutes.CanTraverse(world, from % world.Size, from / world.Size,
                                           to % world.Size, to / world.Size);
        }
    }

    public sealed partial class IslandSimulation
    {
        // PopRe build 4752, World 1. The Shaman's observed initial radius was
        // 4480 world units and each map cell spans 512 units.
        public const int TicksPerSecond = 12;
        public const float MaxCastRange = 4480f / 512f;
        public const int RiseTicks = 64;
        // EE build 4752 released at +8 on the near shore and +10 on the longer spawn cast.
        internal const int NearReleaseTicks = 8;
        // One shared turn clock on the host, guests, bots and replays.
        // Keep a normal cast close to its former real-time length at 9 Hz.
        internal int CastingTurns => OnShores ? 8 : 10;
        private int GestureTicks => OnShores ? CastingTurns : 11;
        private static readonly (int x, int z)[] GroupMoveSteps =
        {
            (0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (1, -1), (-1, -1), (-1, 1)
        };

        private Random walkingPaces;
        public SimUnit Shaman { get; }
        public SimUnit Brave => braves[0];
        public IReadOnlyList<SimUnit> Braves { get; }
        public int ActiveBraveCount { get; private set; }
        public int TickNumber { get; private set; }
        public int LandBridgeCharges { get=>Book.Ready[12]; private set=>Book.Ready[12]=value; }
        public int LightningCharges { get=>Book.Ready[3]; private set=>Book.Ready[3]=value; }
        public StoneHead Head { get; private set; }
        public StoneHead LightningHead { get; private set; }
        internal StoneHead FirestormHead { get; private set; }
        internal int FirestormsDiscovered { get; private set; }

        internal void StartFirestormHead(int x,int z,int prayer,int occurrences,int count,int reactivation)
        {
            FirestormHead=new StoneHead(x,z,prayer,occurrences,count,faceEast:true, reactivation:reactivation)
                { UseVisibleAwardTiming=true };
        }
        public KnowledgeVault Vault { get; private set; }
        public bool HasCastLandBridge { get=>Book.UsedBridge; private set=>Book.UsedBridge=value; }
        public SpellPhase BridgePhase { get=>Book.Phase; private set=>Book.Phase=value; }
        public int WindupTicks { get=>Book.Windup; private set=>Book.Windup=value; }
        public bool IsShamanCasting => ExceptionalCastAge >= 0 || FireDisasterCastAge >= 0 || HazardCastAge >= 0 || GroundSpellCastAge >= 0 || SummonCastAge >= 0 || FlattenCastAge >= 0 || EnchantmentCastAge >= 0 || HypnotismCastAge >= 0 || IsConvertCasting || IsSwarmCasting || IsBlastCasting || IsLightningCasting || (BridgePhase != SpellPhase.Idle && spellAge < GestureTicks);
        public float CastProgress => BridgePhase == SpellPhase.Idle ? 0f : (float)spellAge / (WindupTicks + RiseTicks - 1);
        internal int BlastCastAge => IsBlastCasting ? TickNumber - lastBlast.Value : -1;
        public float CastAnimationProgress => OnShores ? Math.Max(0,RivalCastAge(Commander))/(float)CastingTurns :
            ExceptionalCastAge >= 0 ? ExceptionalCastAge / 10f : FireDisasterCastAge >= 0 ? FireDisasterCastAge/10f : HazardCastAge>=0 ? HazardCastAge/10f : GroundSpellCastAge >= 0 ? GroundSpellCastAge / 10f : SummonCastAge>=0 ? SummonCastAge/10f : FlattenCastAge >= 0 ? FlattenCastAge / 10f : EnchantmentCastAge >= 0 ? EnchantmentCastAge / 10f : HypnotismCastAge >= 0 ? HypnotismCastAge / 10f : IsConvertCasting ? ConvertCastAge / 10f : IsSwarmCasting ? SwarmCastAge / 10f : IsBlastCasting ? BlastCastAge / 10f :
            IsLightningCasting ? LightningAnimationProgress :
            IsShamanCasting ? (float)spellAge / GestureTicks : 0f;
        public event Action CastReleased;
        internal event Action BridgeStarted;
        internal event Action<LandBridgeFlight,float,float> BridgeAimed;
        internal event Action<float,float> BridgeGroundSoundDue;
        internal event Action<DiscoveryCue> DiscoverySoundDue;
        public event Action<float, float> BridgeSmoke;
        public event Action<float, float, int> BridgeProjectile;

        private readonly IPlayfield world;
        // Mapwho visits people sharing a square in their order of arrival. Saves
        // replay the same cell crossings, so each game keeps its own sequence.
        private long personCellEntries;
        internal long NextPersonCellEntry() => ++personCellEntries;
        internal int PersonCell(float coordinate) => GridRoutes.Nearest(coordinate,world.Size);

        private readonly List<SimUnit> braves;
        private bool openingTribe;
        private RisingBridge bridge { get=>Book.Bridge; set=>Book.Bridge=value; }
        private LandBridgeFlight flight { get=>Book.Flight; set=>Book.Flight=value; }
        private int spellAge { get=>Book.Age; set=>Book.Age=value; }
        internal int SpellAge => spellAge;

        internal void ApplyReplica(int tick, int charges, SpellPhase phase, int age, int releaseTurn)
        {
            TickNumber = tick;
            LandBridgeCharges = charges;
            BridgePhase = phase;
            spellAge = age;
            WindupTicks = releaseTurn;
        }

        public IslandSimulation(IPlayfield world, float shamanX, float shamanZ, float braveX, float braveZ)
            : this(world, shamanX, shamanZ, new[] { (braveX, braveZ) })
        {
        }

        public IslandSimulation(IPlayfield world, float shamanX, float shamanZ,
                                IReadOnlyList<(float x, float z)> braveSpawns)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            if (world.Size < 2)
                throw new ArgumentException("The playfield needs at least two cells per axis.", nameof(world));
            if (braveSpawns == null || braveSpawns.Count == 0)
                throw new ArgumentException("World 1 needs at least one Brave.", nameof(braveSpawns));
            Shaman = new SimUnit(UnitRole.Shaman, shamanX, shamanZ, world.Size, Tribe.Blue, this);
            shamanHomeX = Shaman.X;
            shamanHomeZ = Shaman.Z;
            braves = new List<SimUnit>(braveSpawns.Count);
            foreach (var spawn in braveSpawns)
                braves.Add(new SimUnit(UnitRole.Brave, spawn.x, spawn.z, world.Size, Tribe.Blue, this));
            Braves = braves.AsReadOnly();
            ActiveBraveCount = braves.Count;
        }

        public void StartWorship(int x, int z)
        {
            Head = new StoneHead(x, z);
            LandBridgeCharges = 0;
        }

        public void StartCentralWorship(int lightningX, int lightningZ, int vaultX, int vaultZ,
                                       int lightningPrayer = 32, int lightningOccurrences = 4,
                                       int vaultPrayer = 32, int lightningWorshippers = 1)
        {
            LightningHead = new StoneHead(lightningX, lightningZ, lightningPrayer, lightningOccurrences, lightningWorshippers);
            Vault = new KnowledgeVault(world, vaultX, vaultZ, vaultPrayer);
            LightningCharges = 0;
        }

        internal void SetCoopRoster(bool coop)
        {
            if (coop)
            {
                var placement = hutPlacement;
                ResetTrainingHuts();
                ClearDakiniBuildings(placement);
            }
            if (coop && (Head != null || Vault != null || LightningHead != null || VaultGuard != null || IsSkirmish))
            {
                if (HasWorshipOrder(Shaman)) Shaman.Stop();
                foreach (var unit in braves) if (HasWorshipOrder(unit)) unit.Stop();
                Head = null;
                LightningHead = null;
                Vault?.RestorePlot();
                Vault = null;
                LandBridgeCharges = 1;
                ClearSwarm();
                ClearBlast();
                deckLaunches.Clear();
                ResetLightning();
                LightningCharges = 0;
                ClearVaultGuard();
            }
            int count = coop ? 1 : braves.Count;
            if (ActiveBraveCount == count) return;
            ActiveBraveCount = count;
            // Paused solo orders may now have a crossing that was raised by the host.
            for (int i = 1; i < count; i++)
                if (braves[i].HasDestination) braves[i].Plan(world, TickNumber);
        }

        internal void FaceBravesToward(float x, float z)
        {
            // At the end of World 1 reincarnation each authored Brave faces the Shaman.
            openingTribe = true;
            foreach (var brave in braves)
            {
                brave.IsPrayingToShaman = true;
                Face(brave, x, z);
            }
        }

        private void Face(SimUnit unit, float x, float z)
        {
            float dx = GridRoutes.Delta(unit.X, x, world.Size);
            float dz = GridRoutes.Delta(unit.Z, z, world.Size);
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (distance == 0) return;
            unit.FacingX = dx / distance;
            unit.FacingZ = dz / distance;
        }

        internal bool IsIdleBrave(SimUnit unit) => unit != null && IsUnassignedBrave(unit) &&
            (OnShores ? Followers.Contains(unit) : braves.IndexOf(unit, 0, ActiveBraveCount) >= 0);

        private bool IsUnassignedBrave(SimUnit unit) => !unit.HoldingGround && !unit.IsGhost && !unit.IsDrowning && unit.Role == UnitRole.Brave && unit.IsAlive && unit.Boat == null && unit.BoardingBoat == null && !unit.IsAirborne &&
            !unit.HasDestination && !unit.ManualTimber && unit.GuardedShaman == null && unit.HutOrder == null && !unit.InCombat &&
            unit.AttackTarget == null && unit.BuildingTarget == null && !HasWorshipOrder(unit) && !OnDakiniSortie(unit);

        private void UpdateIdleBrave(SimUnit unit, int index)
        {
            if (!Shaman.IsAlive || !IsUnassignedBrave(unit))
            {
                unit.IsPrayingToShaman = false;
                return;
            }
            // Native idle rechecks are staggered. Holding and acquiring the gesture
            // have different ranges, measured on each side of a map-cell boundary.
            int interval = unit.IsPrayingToShaman ? 32 : 64;
            if ((TickNumber + index * 8) % interval == 0)
            {
                int radius = unit.IsPrayingToShaman ? 4 : 1;
                int size = world.Size;
                float dx = GridRoutes.Delta(GridRoutes.Nearest(unit.X, size), GridRoutes.Nearest(Shaman.X, size), size);
                float dz = GridRoutes.Delta(GridRoutes.Nearest(unit.Z, size), GridRoutes.Nearest(Shaman.Z, size), size);
                unit.IsPrayingToShaman = Math.Abs(dx) <= radius && Math.Abs(dz) <= radius;
            }
            if (unit.IsPrayingToShaman) Face(unit, Shaman.X, Shaman.Z);
        }

        public bool OrderMove(UnitRole role, int x, int z)
        {
            if (role == UnitRole.Shaman) return OrderMove(Shaman, x, z);
            for (int i = 0; i < ActiveBraveCount; i++)
                if (braves[i].Role == role && braves[i].IsAlive) return OrderMove(braves[i], x, z);
            return false;
        }

        public bool HasWorshipOrder(SimUnit unit) => unit?.InterruptedShrine!=null || AngelHead?.HasOrder(unit)==true || VolcanoHead?.HasOrder(unit)==true ||
            FirestormHead?.HasOrder(unit)==true || Head?.HasOrder(unit) == true ||
            LightningHead?.HasOrder(unit) == true || Vault?.HasOrder(unit) == true;

        public bool OrderWorship(SimUnit unit) => OrderWorship(unit, WorshipSite.LandBridge);

        public bool OrderWorship(SimUnit unit, WorshipSite site)
        {
            if (!CanCommandUnit(unit) || unit.IsGhost || Casting(unit)) return false;
            switch (site)
            {
                case WorshipSite.Vault: return unit == Shaman && Vault?.Order(this, unit) == true;
                default: return StoneAt(site)?.Order(this,unit)==true;
            }
        }

        internal bool MoveToWorshipSlot(SimUnit person,int x,int z)
        {
            if (person.Tribe==Tribe.Blue || OnShores) return OrderMove(person,x,z);
            if (!IsFourTribeMatch || !InRoster(person) || !person.IsAlive || person.IsDrowning || person.IsAirborne ||
                person.IsGhost || person.InCombat || person.Boat!=null || !TryMoveCell(ref x,ref z)) return false;
            ClearCurrentOrder(person);
            SetMoveGoal(person,x,z);
            return true;
        }

        private void CancelWorship(SimUnit unit)
        {
            unit.InterruptedShrine=null;
            AngelHead?.Cancel(unit);
            VolcanoHead?.Cancel(unit);
            FirestormHead?.Cancel(unit);
            Head?.Cancel(unit);
            LightningHead?.Cancel(unit);
            Vault?.Cancel(unit);
        }

        public bool TrySpendLightning() => SpendSpellShot(3);

        internal bool CanReceiveFootMove(SimUnit unit) => CanCommandUnit(unit,allowBlastMove:true) && !Casting(unit) || CanWaitForFight(unit);

        public bool OrderMove(SimUnit unit, int x, int z)
        {
            if(CanWaitForFight(unit))return WaitForFight(unit,new[]{new FollowerCommand(FollowerAction.Walk,x,z)},false,false);
            if (unit?.Boat != null)
            {
                if (!CanCommandUnit(unit) || !OrderPassengerMove(unit,x,z)) return false;
                unit.CommandList=null;
                return true;
            }
            if (!CanReceiveFootMove(unit) || !TryMoveCell(ref x, ref z))
                return false;
            if (ResumeAfterPanic) unit.PanicUntil=0;
            unit.CommandList=null;
            if (unit.ManualTimber && unit.WoodCarrying>0)
            {
                CarryWoodTo(unit,x,z);
                return true;
            }
            // A deliberate withdrawal drops the audience. Give listeners time
            // to get up and retaliate before another automatic sermon can start.
            if (unit.SermonStart>=0) unit.ResumeSermonsAt=TickNumber+2*TicksPerSecond;
            ClearCurrentOrder(unit);
            SetTravelGoal(unit, x, z, newOrder:true);
            unit.WalkingToPlayerDestination = unit.HasDestination;
            return true;
        }

        public bool TryOrderIdleBraves(int x, int z, out int ordered, bool gather=false)
        {
            var idle = new List<SimUnit>();
            for (int i = 0; i < (OnShores ? Followers.Count : ActiveBraveCount); i++)
                if (IsUnassignedBrave(Followers[i])) idle.Add(Followers[i]);
            return TryOrderGroupMove(idle, x, z, out ordered,gather);
        }

        internal bool TryOrderGroupMove(IReadOnlyList<SimUnit> group, int x, int z, out int ordered,bool gather=false)
        {
            ordered = 0;
            bool dry = TryResolveRallyCell(x, z, out var goal);
            int footCount = group.Count;
            foreach (var unit in group) if (unit?.Boat != null) footCount--;
            if (footCount != group.Count) ordered = OrderSelectedPassengers(group,x,z);
            if (!dry)
            {
                if (ordered == 0) return false;
                // Box-selecting a fleet can also catch people on the bank.
                // Only change the orders of the crews able to sail there.
                if(OnShores)return true;
                // A mixed native group accepts the water click. The people on shore
                // stay on land in NAVIGATION_FAILED while the selected boats sail.
                foreach (var unit in group)
                    if (unit?.Boat == null && CanReceiveFootMove(unit))
                    {
                        ClearCurrentOrder(unit);
                        unit.CommandList=null;
                        SetMoveGoal(unit,GridRoutes.Wrap(x,world.Size),GridRoutes.Wrap(z,world.Size));
                        unit.WalkingToPlayerDestination = unit.HasDestination;
                    }
                return true;
            }
            if (footCount == 0) return group.Count==0 || ordered>0;
            if (gather)
            {
                foreach (var unit in group)
                    if (unit?.Boat==null && OrderGatheringMove(unit,goal.x,goal.z)) ordered++;
                return true;
            }
            var cells = GroupMoveCells(goal.x, goal.z, footCount);
            int walkers = 0;
            foreach (var unit in group)
            {
                if (unit?.Boat != null) continue;
                int cell = walkers < cells.Count ? cells[walkers] : cells[0];
                if (OrderMove(unit, cell % world.Size, cell / world.Size)) walkers++;
            }
            ordered += walkers;
            return true;
        }

        private List<int> GroupMoveCells(int x, int z, int count)
        {
            int size = world.Size;
            int center = z * size + x;
            var cells = new List<int> { center };
            var seen = new HashSet<int> { center };
            // Expand from the destination so nearby cells across a channel or cliff stay out.
            for (int i = 0; i < cells.Count && cells.Count < count; i++)
            {
                int fromX = cells[i] % size, fromZ = cells[i] / size;
                foreach (var step in GroupMoveSteps)
                {
                    int nx = GridRoutes.Wrap(fromX + step.x, size), nz = GridRoutes.Wrap(fromZ + step.z, size);
                    int cell = nz * size + nx;
                    if (seen.Contains(cell) || !GridRoutes.CanTraverse(world, fromX, fromZ, nx, nz) ||
                        !GridRoutes.CanTraverse(world, nx, nz, fromX, fromZ)) continue;
                    cells.Add(cell);
                    seen.Add(cell);
                    if (cells.Count == count) break;
                }
            }
            return cells;
        }

        internal bool CanPreviewWalk(SimUnit unit,bool leaveTower=false) => CanCommandUnit(unit) && !unit.IsDying && !unit.InCombat &&
            !unit.ClosingWithinCell && !unit.DoorStep && (!unit.IsInsideHut || leaveTower && unit.InGuardTower) &&
            !(Casting(unit) || unit==Shaman && Vault?.IsInside(unit)==true);

        internal bool TryMoveCell(ref int x, ref int z)
        {
            x = GridRoutes.Wrap(x, world.Size);
            z = GridRoutes.Wrap(z, world.Size);
            return GridRoutes.WalkHeight(world, x, z) > world.WaterHeight;
        }

        public bool CanStopOrder(SimUnit unit) => CanCommandUnit(unit) && !unit.IsInsideHut &&
            !unit.InCombat &&
            !(Casting(unit) || unit==Shaman && Vault?.IsInside(unit)==true) &&
            (unit.HoldingGround || (unit==Leader && spellApproach!=null) || unit.CommandList!=null || unit.GuardStation!=null || unit.SteppingIntoPlace || unit.HasDestination || unit.ManualTimber || unit.HasAttackOrder || unit.GuardedShaman != null || unit.HutOrder != null || unit.HasPreachOrder ||
             unit.SermonStart>=0 || unit.ListeningTo!=null || unit.SabotageTarget!=null || unit.ArsonWood!=null || unit.InterrogateTarget!=null ||
             unit.VoyageBuilding!=null || HasWorshipOrder(unit));

        public bool OrderStop(SimUnit unit)
        {
            if (!CanStopOrder(unit)) return false;
            if (unit.VoyageBuilding!=null) unit.Boat?.Landing.Remove(unit);
            unit.CommandList=null;
            ClearCurrentOrder(unit);
            unit.Stop();
            // A stopped Brave remains available for selection without immediately volunteering again.
            unit.HoldFromRecruitment = unit.Role == UnitRole.Brave;
            return true;
        }

        private void ClearCurrentOrder(SimUnit unit,bool castFromTower=false,bool preservePatrol=false)
        {
            unit.AfterFight=null;
            unit.HoldingGround=false;
            unit.InterruptedMarch=null;
            unit.MarchAfterVolley=0;
            ClearSettlementInterruption(unit);
            unit.VillageIdleTurns=unit.NearbyWorkUntil=0;
            unit.SeekingCamp=false;
            if (unit==Shaman || OnShores && unit.Role==UnitRole.Shaman && !unit.IsGhost)
            {
                StopCastVoyage(books[(int)unit.Tribe].Approach);
                books[(int)unit.Tribe].Approach=null;
            }
            unit.LeaveStandingCell();
            unit.WalkingToPlayerDestination=false;
            unit.InterruptedOpeningRitual=true;
            unit.GuardStation=null;
            if (!preservePatrol) unit.Patrol=null;
            unit.GuardedShaman=null;
            unit.EscortTarget=null;
            unit.EscortStepping=false;
            unit.BoardingBoat=null;
            unit.BalloonDestination=null;
            unit.VoyageTarget=null;
            unit.VoyageBuilding=null;
            CancelPreaching(unit);
            CancelSabotage(unit);
            unit.IsPrayingToShaman = false;
            unit.HoldFromRecruitment = false;
            CancelAttack(unit);
            CancelWorship(unit);
            if (!castFromTower || !unit.InGuardTower) CancelHutOrder(unit);
        }

        private void SetMoveGoal(SimUnit unit, int x, int z)
        {
            unit.LeaveStandingCell();
            unit.WalkingToPlayerDestination = false;
            // Rebuilding the route mid-stride would send the unit back to its nearest cell centre.
            if (unit.KeepsDestination(x, z) || unit.AlreadyAtGoal(x, z))
                return;
            if (unit.X == x && unit.Z == z)
            {
                unit.Stop();
                return;
            }
            unit.ResetRunningPace();
            unit.FinishCastingStep = false;
            unit.GoalX = x;
            unit.GoalZ = z;
            unit.HasDestination = true;
            unit.Plan(world, TickNumber);
        }

        public enum CastTarget { Available, Blocked, OutOfRange }

        private bool HoldingPlayerCast(SimUnit unit) =>
            Casting(unit) || (unit==Shaman || OnShores && unit.Role==UnitRole.Shaman) && TickNumber<=unit.ResumeMovementAfterCast;

        private bool KeepOrderDuringCast(SimUnit caster)
        {
            if (!IsFourTribeMatch) return false;
            if (BoundToFight(caster))
            {
                // Cast from the current spot. Cancel only our own unfinished
                // strike and keep the opponent and the formation occupied.
                caster.SwingTarget=null;
                caster.OpeningPush=false;
                caster.CombatAction=CombatAction.Idle;
                caster.PoseEnds=0;
                caster.ResumeMovementAfterCast=TickNumber+GestureTicks-1;
                caster.NextStrike=Math.Max(caster.NextStrike,TickNumber+GestureTicks+2);
                return true;
            }
            if (caster == Shaman || OnShores && caster.Boat==null)
            {
                if (!caster.WalkingToPlayerDestination && !(caster.HasAttackOrder && caster.AttackTarget != null)) return false;
            }
            else
            {
                // A deck cast leaves the ordered landing or balloon destination intact.
                if (caster.Role != UnitRole.Shaman) return false;
                if (caster.Boat != null) return true;
                if (!caster.HasDestination || caster.HasAttackOrder || caster.IsInsideHut) return false;
            }

            // Player and computer Shamans resume their march after the same gesture.
            caster.ResumeMovementAfterCast = TickNumber + GestureTicks - 1;
            return true;
        }

        private void BeginMobileCast(SimUnit caster, float x, float z)
        {
            if (OnShores) rivalCastTurn[(int)caster.Tribe]=TickNumber;
            if (!KeepOrderDuringCast(caster))
            {
                ClearCurrentOrder(caster,castFromTower:true);
                caster.Stop();
            }
            Face(caster,x,z);
        }

        public CastTarget CheckLandBridgeTarget(float targetX, float targetZ)
        {
            if (SkirmishEnded || !Leader.IsAlive || LandBridgeCharges == 0 || bridge != null ||
                IsShamanCasting || Leader.CannotCastFromBody || Leader.Boat!=null)
                return CastTarget.Blocked;
            float dx = GridRoutes.Delta(Leader.X, targetX, world.Size);
            float dz = GridRoutes.Delta(Leader.Z, targetZ, world.Size);
            float distanceSquared = dx * dx + dz * dz;
            float range = LandBridgeRange;
            if (distanceSquared > range * range) return CastTarget.OutOfRange;
            if(OnShores && Shores.Map.BoatTotems)
            {
                int steps=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(distanceSquared)));
                for(int i=0;i<=steps;i++)
                    if(Shores.Map.DeepChannel(Leader.X+dx*i/steps,Leader.Z+dz*i/steps))return CastTarget.Blocked;
            }
            return float.IsNaN(distanceSquared) ? CastTarget.Blocked : CastTarget.Available;
        }

        public bool CanCastLandBridge(float targetX, float targetZ) =>
            CheckLandBridgeTarget(targetX, targetZ) == CastTarget.Available;

        public bool CastLandBridge(float targetX, float targetZ)
        {
            if (!CanCastLandBridge(targetX, targetZ))
                return false;
            spellApproach=null;
            float dx = GridRoutes.Delta(Leader.X, targetX, world.Size);
            float dz = GridRoutes.Delta(Leader.Z, targetZ, world.Size);
            // Inferno's paid targeting action stores the clicked altitude in the projectile.
            int targetAltitude=IsFourTribeMatch ? TerrainSurface.SpellAltitude(world,targetX,targetZ) : 0;
            flight = new LandBridgeFlight(world,Leader,targetX,targetZ,targetAltitude);
            WindupTicks = flight.ReleaseTurn;
            bridge = new RisingBridge(world, Leader.X, Leader.Z, dx, dz);
            if (!KeepOrderDuringCast(Leader))
            {
                CancelAttack(Leader);
                CancelWorship(Leader);
                Leader.Stop();
            }
            Face(Leader,targetX,targetZ);
            if (OnShores) rivalCastTurn[(int)Commander]=TickNumber;
            HasCastLandBridge = true;
            BridgePhase = SpellPhase.Windup;
            spellAge = 0;
            BridgeStarted?.Invoke();
            BridgeAimed?.Invoke(flight,targetX,targetZ);
            ReportCast(Leader,12,targetX,targetZ);
            return true;
        }

        public void Tick()
        {
            using var turn=As(Tribe.Blue);
            if (OnShores) AdvanceStewards();
            TickNumber++;
            if (IsFourTribeMatch) CheckTribalEliminations();
            AdvanceSpellCharging();
            AdvanceFollowerSpells();
            if(IsFourTribeMatch && !ArmageddonActive) AdvanceSanctuaries();
            AdvanceWildmen();
            if (IsFourTribeMatch)
            {
                foreach (var ally in braves) CountIdleVillageTurn(ally);
                foreach (var rival in enemies) CountIdleVillageTurn(rival);
                if (!ArmageddonActive)
                {
                    FindConstructionWork(braves);
                    if (OnShores) FindConstructionWork(enemies);
                    AdvanceRivalShamans();
                    AdvanceInfernoOpponents();
                    AdvanceRivalReincarnation();
                    AdvanceInfernoRaids();
                    AdvanceInfernoRivals();
                }
                if(OnShores)
                {
                    ResumeAfterFight(Shaman);
                    foreach(var ally in braves)ResumeAfterFight(ally);
                    foreach(var rival in enemies)ResumeAfterFight(rival);
                }
                AdvanceGuardOrder(Shaman);
                foreach (var ally in braves) AdvanceGuardOrder(ally);
                foreach (var rival in enemies) AdvanceGuardOrder(rival);
                AdvanceShamanGuards();
                AdvanceBoats();
                if (!ArmiesForming)
                {
                    AdvancePreaching();
                    AdvanceSpies();
                }
                AdvanceSummons();
            }
            AdvanceLightning();
            if (IsSkirmish)
            {
                AdvanceBlast();
                AdvanceSwarm();
                AdvancePanic();
                if (IsFourTribeMatch || Prison!=null) AdvanceFirewarriors();
                if (IsFourTribeMatch) AdvanceHazards();
            }
            else AdvanceBlastBodies(); // A World 1 Lightning strike can also throw a surviving follower.
            bool terrainChanged = AdvanceBridges();
            terrainChanged |= AdvanceSpellMeteors();
            terrainChanged |= AdvanceArmageddon();
            terrainChanged |= AdvanceFlatten();
            terrainChanged |= AdvanceFireDisasters();
            if (IsFourTribeMatch) AdvanceThrownVehicles();
            terrainChanged |= AdvanceGroundSpells();
            terrainChanged |= AdvanceDisturbedFoundations();
            RecoverDamagedLand();
            terrainChanged |= RaiseTribalPlatforms();
            if (IsFourTribeMatch)
            {
                terrainChanged |= AdvanceReincarnationGround();
                AdvanceFallingGround();
                AdvanceDepartures();
            }
            terrainChanged |= Vault?.AdvanceSinking(TickNumber) == true;
            RegrowTimber();
            if (IsFourTribeMatch)
            {
                foreach (var ally in braves) AdvanceManualTimber(ally);
                foreach (var rival in enemies) if (rival.ManualTimber) AdvanceManualTimber(rival);
            }
            terrainChanged |= AdvanceHuts();
            if (IsFourTribeMatch)
            {
                terrainChanged |= AdvanceDwellings();
                AdvanceTowerAlarms();
            }
            if (IsFourTribeMatch || dakiniBuildings.Count>0) terrainChanged |= AdvanceBuildingAttacks();
            if (Prison!=null) AdvancePrison();
            PrepareGuardOrders();
            if (Shaman.IsAlive && !Shaman.InCombat && !HoldingPlayerCast(Shaman))
                Shaman.Advance(world, UnitRole.Shaman, TickNumber, terrainChanged,walkingPaces);
            if (!OnShores && spellApproach!=null) AdvancePlayerSpellApproach(terrainChanged);
            for (int i = 0; i < ActiveBraveCount; i++)
            {
                if (braves[i].IsAlive && !braves[i].InCombat)
                {
                    braves[i].Advance(world, braves[i].Role, TickNumber, terrainChanged,walkingPaces);
                    AdvanceFollowerArrival(braves[i]);
                }
                if (openingTribe && ActiveBraveCount > 1)
                    UpdateIdleBrave(braves[i], i);
            }
            if (IsFourTribeMatch)
                foreach (var unit in enemies)
                    if (unit.IsAlive && !unit.InCombat && TickNumber > unit.ResumeMovementAfterCast && (!OnShores || !Casting(unit)))
                    {
                        unit.Advance(world, unit.Role, TickNumber, terrainChanged,walkingPaces);
                        if (OnShores || unit.IsGhost) AdvanceFollowerArrival(unit);
                    }
            if (OnShores) AdvanceApproaches(terrainChanged);
            if (IsFourTribeMatch && (TickNumber&3)==0)
            {
                if (Shaman.CommandList!=null) AdvanceCommandList(Shaman);
                foreach (var person in braves)
                    if (person.CommandList!=null) AdvanceCommandList(person);
                if (OnShores) AdvanceOtherOrders();
            }
            if (IsSkirmish) AdvancePassiveEncounter();
            else AdvanceGuardEncounter(terrainChanged);
            if (Head != null && Head.Tick(TickNumber, world.Size))
                LandBridgeCharges = Math.Min(StoneHead.MaximumCharges, LandBridgeCharges + 1);
            if (LightningHead != null && LightningHead.Tick(TickNumber, world.Size))
                LightningCharges = Math.Min(StoneHead.MaximumCharges, LightningCharges + 1);
            if (Vault!=null)
            {
                bool unlocked=Vault.PlanUnlocked;
                Vault.Tick(TickNumber);
                if (!unlocked && Vault.PlanUnlocked) CountStat(Tribe.Blue,LevelStat.VaultsRaided);
            }
            if (FirestormHead?.Tick(TickNumber,world.Size)==true)
            {
                AwardFirestormHead(FirestormHead.RewardOwner);
            }
            if (OnShores)
            {
                ResolveShrine(AngelHead,EightShores.Angel);
                ResolveShrine(VolcanoHead,EightShores.Volcano);
            }
            EmitHeadDiscovery(FirestormHead);
            EmitHeadDiscovery(Head);
            EmitHeadDiscovery(LightningHead);
            if (Vault?.DiscoveryTurn == TickNumber) DiscoverySoundDue?.Invoke(DiscoveryCue.Reveal);
            AdvanceDeckReleases();
            if (IsFourTribeMatch) RememberFooting();
            // Smoke, souls and camera animation can play past the verdict.
            // In the arena the fallen player spectates the remaining armies.
            if (SkirmishEnded && (!ArmageddonActive || ArenaFinished)) resultTurn ??= TickNumber;
        }

        private void EmitHeadDiscovery(StoneHead head)
        {
            if (head?.DiscoveryTurn == TickNumber) DiscoverySoundDue?.Invoke(DiscoveryCue.Reveal);
            if (head?.DiscoveryTurn == TickNumber - 6 && head.RewardOwner==Viewer) DiscoverySoundDue?.Invoke(DiscoveryCue.SpellRise);
        }

        private bool AdvanceSpell()
        {
            if (bridge == null)
                return false;
            spellAge++;
            flight?.Emit(spellAge, BridgeProjectile);
            // Native creation callbacks run before the numbered turn's observation.
            // The mixed BUILD_BRIDGE sample begins one interval before that tick boundary.
            if (spellAge == WindupTicks - 1 && flight != null)
            {
                var origin = flight.LaunchPoint;
                BridgeGroundSoundDue?.Invoke(origin.x,origin.z);
            }
            if (spellAge < WindupTicks)
                return false;
            if (spellAge == WindupTicks)
            {
                SpendSpellShot(12);
                flight = null;
                BridgePhase = SpellPhase.Recovery;
                CastReleased?.Invoke();
            }
            if (spellAge >= GestureTicks)
                BridgePhase = SpellPhase.Rising;
            int elapsed = spellAge - WindupTicks;
            bool changed = bridge.Advance(world, elapsed, BridgeSmoke, IsFourTribeMatch || dakiniBuildings.Count>0 ? disturbedVertices : null);
            if (elapsed >= RiseTicks - 1)
            {
                bridge = null;
                BridgePhase = SpellPhase.Idle;
            }
            return changed;
        }
    }
}
