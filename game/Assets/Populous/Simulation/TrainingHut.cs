using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public enum HutWorkAction { None, WalkToTree, Chop, Carry, WalkToGround, Stomp, WalkToBuild, WalkToWall, WaitForWork, Build, Queue, Train, EnterHome, VacatePlot, ClearFriendlyPerson,
        EnterHouseToBuild, WalkToHammer, LeaveForTimber, LeaveBuiltHouse, StepAsideAtDoor, WaitOutsideHouse }

    public sealed class WoodSource
    {
        public int X { get; internal set; }
        public int Z { get; internal set; }
        internal int SaplingTurn { get; set; } = -1;
        internal int TreeScale => Wood < 100 ? 0 : 26 + 134 * Math.Min(Wood,400) / 400;
        public int Wood { get; internal set; }
        public bool IsLoose { get; }
        internal int Capacity { get; }
        internal int Reserved;
        internal int BurnTurn=-1, FirstBurnLoss;
        internal WindTimber Flight;
        internal int WindBite=-100, WindCrown;
        internal int SinkTurn=-1;
        internal bool Unavailable => Burning || Flight!=null || SinkTurn>=0;
        internal bool Burning => BurnTurn>=0 && Wood>0;

        internal WoodSource(int x, int z, int wood, bool loose = false)
        {
            X = x;
            Z = z;
            Wood = Capacity = wood;
            IsLoose = loose;
        }
    }

    public sealed class TrainingHut
    {
        public const int RequiredTrainingMana = 3500;
        public int X { get; }
        public int Z { get; }
        public int Orientation { get; }
        public int Stage { get; internal set; } = -1;
        public bool Complete => Stage == 4;
        public int Wood { get; internal set; }
        public int WorkerCount => Workers.Count;
        public int QueuedCount => Queue.Count;
        public int TargetHeight { get; }
        internal int RequiredWood { get; }
        internal int PlanModel { get; }
        internal bool IsBoatyard { get; }
        internal bool IsDwelling { get; }
        internal WoodSource DoorWood;
        internal readonly List<(WoodSource tree,int x,int z)> ClearingTrees=new();
        internal int StashX,StashZ;
        public int TrainingMana { get; internal set; }
        public SimUnit Trainee { get; internal set; }
        public (int x, int z)? RallyPoint { get; internal set; }
        internal bool RallyToShaman { get; set; }
        public float ExitX { get; private set; }
        public float ExitZ { get; private set; }
        internal float SchoolOuterX { get; }
        internal float SchoolOuterZ { get; }
        internal readonly (float x,float z)? TimberPoint;
        internal readonly int PlacedTurn;
        internal int ApproachX { get; private set; }
        internal int ApproachZ { get; private set; }
        internal bool SealedHouse { get; private set; }
        internal int DoorOrientation { get; private set; }
        internal bool AlternativeDoor { get; private set; }
        private readonly float houseDoorOffset;
        private bool checkedDoor,checkedCells;
        private uint doorGround,doorPlots;
        internal readonly List<SimUnit> Workers = new List<SimUnit>();
        internal readonly List<SimUnit> Queue = new List<SimUnit>();
        internal SchoolLine WaitingLine;
        internal SimUnit LeavingPupil;
        internal readonly SimUnit[] Graders;
        internal readonly (int left,int top,int width,int depth,ulong points) Ground;
        private readonly ulong seaEdge, solidCells;
        internal int FoundationReadyTurn = -1;

        private static readonly (int left,int top,int width,int depth,ulong points)[,] gradingAreas=BuildGradingAreas();
        internal static (int left,int top,int width,int depth,ulong points) GradingArea(int model,int orientation) =>
            gradingAreas[model,orientation];

        private static (int left,int top,int width,int depth,ulong points)[,] BuildGradingAreas()
        {
            var areas=new (int,int,int,int,ulong)[18,4];
            for (int model=0;model<18;model++)
            for (int orientation=0;orientation<4;orientation++)
            {
                int left=0,right=0,top=0,bottom=0;
                var points=new HashSet<(int x,int z)>();
                BuildingPlots.VisitFootprint(model,orientation,(x,z)=>
                {
                    left=Math.Min(left,x);right=Math.Max(right,x+1);
                    top=Math.Min(top,z);bottom=Math.Max(bottom,z+1);
                    points.Add((x,z));points.Add((x+1,z));points.Add((x,z+1));points.Add((x+1,z+1));
                });
                int width=right-left+1,depth=bottom-top+1;
                ulong mask=0;
                foreach (var p in points) mask|=1UL<<((p.z-top)*width+p.x-left);
                areas[model,orientation]=(left,top,width,depth,mask);
            }
            return areas;
        }

        internal static (int x,int z) Facing(int orientation,bool nativeEntrance)
        {
            int dx=orientation==1 ? 1 : orientation==3 ? -1 : 0;
            int dz=orientation==0 ? 1 : orientation==2 ? -1 : 0;
            return nativeEntrance ? (-dx,-dz) : (dx,dz);
        }

        internal static (int x,int z) PlanApproach(int model,int orientation)
        {
            if (SchoolDoorways.Has(model)) return SchoolDoorways.Approach(model,orientation);
            var facing=Facing(orientation,model is 1 or 4 or 13 or 14);
            // A Drum Tower's single-cell footprint leaves its doorway in the adjoining cell.
            int distance=model==4 ? 1 : 2;
            return (distance*facing.x,distance*facing.z);
        }

        // A Volcano can lift the entrance onto a cliff while the house survives.
        // Keep the original door wherever possible. If it leads nowhere, use
        // a walkable opening on this very plot, never a distant "safe" tile.
        internal void RefreshHouseDoor(IPlayfield world,DakiniBuilding walls=null)
        {
            var map=world as ICellNavigation;
            if(checkedDoor && map!=null && checkedCells==map.UsesCellHeights &&
               doorGround==map.FootingRevision && doorPlots==world.Buildings.Revision)return;
            if(!IsDwelling || !world.Buildings.Contains(X,Z,X,Z))return;

            int size=world.Size;
            bool Door(int orientation,int side)
            {
                var (dx,dz)=Facing(orientation,true);
                int x=GridRoutes.Wrap(X+2*dx-side*dz,size);
                int z=GridRoutes.Wrap(Z+2*dz+side*dx,size);
                if(!GridRoutes.OpensToStreet(world,x,z))return false;
                if((orientation!=Orientation || side!=0) &&
                   !GridRoutes.CanTraverse(world,GridRoutes.Wrap(x-dx,size),GridRoutes.Wrap(z-dz,size),x,z))
                    return false;
                if(x==ApproachX && z==ApproachZ)return true;
                ApproachX=x;
                ApproachZ=z;
                DoorOrientation=orientation;
                AlternativeDoor=orientation!=Orientation || side!=0;
                ExitX=GridRoutes.Wrap(X+houseDoorOffset*dx-side*dz,size);
                ExitZ=GridRoutes.Wrap(Z+houseDoorOffset*dz+side*dx,size);
                // Orders on a roof and orders from a resident must agree.
                world.Buildings.SetOccupied(X,Z,x,z,true,PlanModel,Orientation);
                walls?.RefreshEntrance(world);
                return true;
            }
            bool FaceOpen(int turn)
            {
                int face=(Orientation+turn)&3;
                return Door(face,0) || Door(face,1) || Door(face,-1);
            }
            SealedHouse=!(FaceOpen(0) || FaceOpen(1) || FaceOpen(3) || FaceOpen(2));
            checkedDoor=true;
            checkedCells=map?.UsesCellHeights??false;
            doorGround=map?.FootingRevision??0;
            doorPlots=world.Buildings.Revision;
        }

        internal TrainingHut(IPlayfield world, int x, int z, int orientation, int turn, int requiredWood = 800,
            int? sharedHeight = null, bool boatyard = false,int dwellingVariant=-1,bool guardTower=false,int model=0)
        {
            X = x;
            Z = z;
            Orientation = orientation;
            DoorOrientation=orientation;
            PlacedTurn = turn;
            RequiredWood = requiredWood;
            PlanModel = model;
            IsBoatyard = boatyard;
            IsDwelling=dwellingVariant>=0;
            var (dx,dz)=Facing(orientation,IsDwelling || guardTower);
            if (boatyard) { dx = -dx; dz = -dz; }
            var approach=model==0 ? (x:2*dx,z:2*dz) : PlanApproach(model,orientation);
            ApproachX = GridRoutes.Wrap(x+approach.x,world.Size);
            ApproachZ = GridRoutes.Wrap(z+approach.z,world.Size);
            float offset = orientation < 2 ? 1.25f : 1.125f;
            if (dwellingVariant>=0) offset=orientation==2 || (orientation==3 && dwellingVariant!=0) ? 960f/512 : 896f/512;
            if (guardTower) offset=orientation<2 ? 384f/512 : 448f/512;
            houseDoorOffset=offset;
            ExitX = GridRoutes.Wrap(x + dx * offset, world.Size);
            ExitZ = GridRoutes.Wrap(z + dz * offset, world.Size);
            if (SchoolDoorways.Has(model))
            {
                var door=SchoolDoorways.Offsets[model-5,orientation];
                ExitX=GridRoutes.Wrap(x+door.x/512f,world.Size);
                ExitZ=GridRoutes.Wrap(z+door.z/512f,world.Size);
                SchoolOuterX=GridRoutes.Wrap(x+door.doorX/512f,world.Size);
                SchoolOuterZ=GridRoutes.Wrap(z+door.doorZ/512f,world.Size);
                TimberPoint=(ExitX,ExitZ);
            }
            if (IsDwelling)
            {
                // All native house plans use the first style's centre for deliveries,
                // even when the finished building chooses another style for its occupants.
                var centre=IslandSimulation.DwellingCentres[0,orientation];
                TimberPoint=(GridRoutes.Wrap(x+centre.x/512f,world.Size),GridRoutes.Wrap(z+centre.z/512f,world.Size));
            }
            Ground=GradingArea(model,orientation);
            ulong footprint=0;
            BuildingPlots.VisitFootprint(model,orientation,(dx,dz)=>
                footprint|=1UL<<((dz-Ground.top)*Ground.width+dx-Ground.left));
            solidCells=footprint;
            Graders=new SimUnit[Ground.width*Ground.depth];
            int sum=0,points=0;
            for (int i=0;i<Graders.Length;i++)
            {
                if ((Ground.points&(1UL<<i))==0) continue;
                sum+=world.GetHeight(PointX(i,world.Size),PointZ(i,world.Size));
                points++;
            }
            // Both native holdouts leveled to 64. The height selection away from
            // these two islands is estimated from the local mean and height band.
            int heightBand=points*64;
            TargetHeight = sharedHeight ?? Math.Max(world.WaterHeight + 1, Math.Max(64, ((sum+heightBand/2)/heightBand)*64));
            if (IsBoatyard) seaEdge=FindDockWater(world);
        }

        private ulong FindDockWater(IPlayfield world)
        {
            // When a dock reaches its foundation the four vertices facing its slipway
            // become sea surface or low coast according to the surrounding ground.
            bool Front(int x,int z)
            {
                int col=(int)GridRoutes.Delta(X,x,world.Size)-Ground.left;
                int row=(int)GridRoutes.Delta(Z,z,world.Size)-Ground.top;
                if ((uint)col>=Ground.width || (uint)row>=Ground.depth) return false;
                return Orientation switch { 0=>row==Ground.depth-1,1=>col==Ground.width-1,2=>row==0,_=>col==0 };
            }
            ulong water=0;
            for (int i=0;i<Graders.Length;i++)
            {
                int x=PointX(i,world.Size),z=PointZ(i,world.Size);
                if (Front(x,z) && !TerrainSurface.HasLandTexture(world,x,z,Front)) water|=1UL<<i;
            }
            return water;
        }

        internal int GradingTarget(int i) => (seaEdge&(1UL<<i))!=0 ? TargetHeight-1 : TargetHeight;

        internal bool NeedsGrading(int i,IPlayfield world)
        {
            int height = world.GetHeight(PointX(i,world.Size),PointZ(i,world.Size));
            if ((Ground.points&(1UL<<i))==0) return false;
            if (IsBoatyard && height<=world.WaterHeight) return false;
            return height != GradingTarget(i);
        }

        internal bool OccupiesPlot(float x,float z,int size)
        {
            int col=(int)GridRoutes.Delta(X,GridRoutes.Nearest(x,size),size)-Ground.left;
            int row=(int)GridRoutes.Delta(Z,GridRoutes.Nearest(z,size),size)-Ground.top;
            return (uint)col<(uint)Ground.width && (uint)row<(uint)Ground.depth &&
                (solidCells&(1UL<<(row*Ground.width+col)))!=0;
        }
        internal int PointX(int i, int size) => GridRoutes.Wrap(X+Ground.left+i%Ground.width,size);
        internal int PointZ(int i, int size) => GridRoutes.Wrap(Z+Ground.top+i/Ground.width,size);
    }

    public sealed partial class SimUnit
    {
        public TrainingHut HutOrder { get; internal set; }
        public HutWorkAction WorkAction { get; internal set; }
        public int WorkActionTurn { get; internal set; }
        public int WoodCarrying { get; internal set; }
        internal bool ShowingBundle => WoodCarrying>0 && WorkAction!=HutWorkAction.Build;
        public bool IsInsideHut => WorkAction == HutWorkAction.Train || Sheltered;
        internal WoodSource Source;
        internal SimUnit PlotVisitor;
        internal int GroundPoint = -1, NextHutAction, NextGatherTurn, DropWoodTurn;
        internal bool DoorStep, AtSchoolFront, HoldFromRecruitment;
        internal float PlanArrivalX, PlanArrivalZ;
    }
}
