using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public interface IPlayfield
    {
        int Size { get; }
        int WaterHeight { get; }
        BuildingPlots Buildings { get; }
        int GetHeight(int x, int z);
        void SetHeight(int x, int z, int height);
    }

    internal interface ICellNavigation
    {
        int WalkHeight(int x, int z);
        ushort ShoreMask(int x,int z);
        bool UsesCellHeights { get; }
        uint FootingRevision { get; }
        WalkCell WalkCell(int x,int z);
    }

    public sealed class BuildingPlots
    {
        private readonly int size;
        private readonly Dictionary<int,(int model,int orientation)> shapes=new();
        private readonly Dictionary<int,List<(int plot,int entrance)>> approaches=new();
        internal uint Revision { get; private set; }

        public BuildingPlots(int size) => this.size = size;

        internal void Add(int x, int z, int angle)
        {
            // The five World 1 structures occupy 3 x 3 cells (native map flag 512).
            // A ground order in any of them redirects to the entrance two cells out.
            int quarter = ((angle + 256) / 512) & 3;
            int entranceX = GridRoutes.Wrap(x + (quarter == 1 ? -2 : quarter == 3 ? 2 : 0), size);
            int entranceZ = GridRoutes.Wrap(z + (quarter == 0 ? -2 : quarter == 2 ? 2 : 0), size);
            SetOccupied(x, z, entranceX, entranceZ, true);
        }

        internal void SetOccupied(int x,int z,int entranceX,int entranceZ,bool occupied,int model=0,int orientation=0)
        {
            int centre=z*size+x;
            int Cell(int dx,int dz) => GridRoutes.Wrap(z+dz,size)*size+GridRoutes.Wrap(x+dx,size);
            if (shapes.TryGetValue(centre,out var previous))
            {
                VisitFootprint(previous.model,previous.orientation,(dx,dz)=>
                {
                    int cell=Cell(dx,dz);
                    var entries=approaches[cell];
                    entries.RemoveAll(entry=>entry.plot==centre);
                    if(entries.Count==0) approaches.Remove(cell);
                });
                shapes.Remove(centre);
            }
            if (occupied)
            {
                shapes[centre]=(model,orientation);
                int entrance=entranceZ*size+entranceX;
                VisitFootprint(model,orientation,(dx,dz)=>
                {
                    int cell=Cell(dx,dz);
                    if (!approaches.TryGetValue(cell,out var entries))
                        approaches[cell]=entries=new List<(int plot,int entrance)>(1);
                    entries.Add((centre,entrance));
                });
            }
            Revision++;
        }

        internal static void VisitFootprint(int model,int orientation,Action<int,int> visit,bool includeSlipway=false)
        {
            void Rectangle(int left,int right,int top,int bottom,bool rotate=true)
            {
                for (int dz=top;dz<=bottom;dz++)
                for (int dx=left;dx<=right;dx++)
                {
                    if (!rotate || orientation==0) visit(dx,dz);
                    else if (orientation==1) visit(dz,-dx);
                    else if (orientation==2) visit(-dx,-dz);
                    else visit(-dz,dx);
                }
            }
            switch (model)
            {
                case 0: case 1: case 2: case 3: case 7: Rectangle(-1,1,-1,1); break;
                case 4: case 17: visit(0,0); break;
                case 5: Rectangle(-1,1,-2,1); break;
                case 8: Rectangle(-1,2,-2,1); break;
                case 6: Rectangle(0,1,0,1,false); break;
                case 13: case 14:
                    Rectangle(0,0,-1,-1);
                    Rectangle(-1,1,0,1);
                    if (!includeSlipway) break;
                    // The six-cell slipway pivots about a half-cell center.
                    if (orientation==0) Rectangle(-2,3,2,7,false);
                    if (orientation==1) Rectangle(2,7,-2,3,false);
                    if (orientation==2) Rectangle(-2,3,-6,-1,false);
                    if (orientation==3) Rectangle(-6,-1,-2,3,false);
                    break;
                case 15: case 16:
                    Rectangle(-1,-1,-3,-2);
                    Rectangle(-2,2,-1,1);
                    break;
            }
        }

        internal bool Contains(int x, int z) => approaches.ContainsKey(z * size + x);

        internal bool Contains(int x,int z,int plotX,int plotZ)
        {
            if (!approaches.TryGetValue(z*size+x,out var entries)) return false;
            int plot=plotZ*size+plotX;
            foreach (var entry in entries) if (entry.plot==plot) return true;
            return false;
        }

        internal bool Redirect(ref int x, ref int z)
        {
            if (!approaches.TryGetValue(z * size + x, out var entries))
                return false;
            int entrance=entries[entries.Count-1].entrance;
            x = entrance % size;
            z = entrance / size;
            return true;
        }
    }

    internal static partial class GridRoutes
    {
        // World 1 uses unsigned height samples. This climb limit is a prototype rule.
        private const int MaxStep = 112;
        private static readonly int[] StepHeading = { 0, 2, 4, 6, 1, 3, 5, 7 };
        private static readonly int[] StepX = { 0, 1, 0, -1, 1, 1, -1, -1 };
        private static readonly int[] StepZ = { 1, 0, -1, 0, 1, -1, -1, 1 };

        public static int Wrap(int value, int size)
        {
            int remainder = value % size;
            return remainder < 0 ? remainder + size : remainder;
        }

        public static float Wrap(float value, int size)
        {
            float remainder = value % size;
            if (remainder >= 0) return remainder;
            float wrapped = remainder + size;
            // A stride a few float ULPs below zero can round to exactly size.
            return wrapped < size ? wrapped : 0f;
        }

        public static float Delta(float from, float to, int size)
        {
            return Wrap(to - from + size * 0.5f, size) - size * 0.5f;
        }

        public static int Nearest(float coordinate, int size)
        {
            return Wrap((int)Math.Floor(coordinate + 0.5f), size);
        }

        private static bool CanStep(IPlayfield world, int startHeight, int x, int z)
        {
            int height = WalkHeight(world, x, z);
            // The sampled native shore route was still blocked at height 1, and open by height 5.
            if (height < world.WaterHeight + 2) return false;
            return Math.Abs(height-startHeight)<=MaxStep;
        }

        private static readonly int[] walkHeadings={5,4,3,6,0,2,7,0,1};

        internal static bool OpensToStreet(IPlayfield world,int x,int z)
        {
            if(world.Buildings.Contains(x,z) || WalkHeight(world,x,z)<=world.WaterHeight+1)return false;
            for(int i=0;i<StepX.Length;i++)
            {
                int nx=Wrap(x+StepX[i],world.Size),nz=Wrap(z+StepZ[i],world.Size);
                if(CanTraverse(world,x,z,nx,nz) && CanTraverse(world,nx,nz,x,z))return true;
            }
            return false;
        }

        public static bool CanTraverse(IPlayfield world, int x, int z, int nextX, int nextZ)
        {
            if (world.Buildings.Contains(nextX,nextZ)) return false;
            if (world is ICellNavigation map && map.UsesCellHeights)
            {
                var from=map.WalkCell(x,z);var to=map.WalkCell(nextX,nextZ);
                if (!to.HasLand || from.GentleQuarters==0) return false;
                int dx=nextX==x ? 0 : nextX==Wrap(x+1,world.Size) ? 1 : -1;
                int dz=nextZ==z ? 0 : nextZ==Wrap(z+1,world.Size) ? 1 : -1;
                int heading=walkHeadings[(dz+1)*3+dx+1];
                if(!from.CanClimb(to,heading))return false;
                if (to.GentleQuarters==0)
                {
                    // A person can descend into a steep final cell. It cannot serve
                    // as a through route between two otherwise separate shelves.
                    int nearQuarter=(dx<0 ? 0 : 1)+(dz<0 ? 0 : 2);
                    int farQuarter=(dx>0 ? 0 : 1)+(dz>0 ? 0 : 2);
                    return from.Allows(nearQuarter,heading) && to.Allows(farQuarter,heading);
                }
                // The two cells must have walkable half-cells touching the same
                // side. A low corner in the far half of a tile cannot bridge a cliff.
                int start=from.GentleQuarters,end=to.GentleQuarters;
                if (dz==0) return dx>0 ? ((start>>1)&end&5)!=0 : (start&(end>>1)&5)!=0;
                if (dx==0) return dz>0 ? ((start>>2)&end&3)!=0 : (start&(end>>2)&3)!=0;
                int corner=(dx>0 ? 1 : 0)+(dz>0 ? 2 : 0);
                if ((start&(1<<corner))==0 || (end&(1<<(corner^3)))==0) return false;
                var sideX=map.WalkCell(nextX,z);var sideZ=map.WalkCell(x,nextZ);
                return sideX.HasLand && (sideX.GentleQuarters&(1<<(corner^1)))!=0 ||
                       sideZ.HasLand && (sideZ.GentleQuarters&(1<<(corner^2)))!=0;
            }
            int startHeight=WalkHeight(world,x,z);
            return CanStep(world,startHeight,nextX,nextZ) && (x==nextX || z==nextZ ||
                CanStep(world,startHeight,x,nextZ) && CanStep(world,startHeight,nextX,z));
        }

        internal static int WalkHeight(IPlayfield world, int x, int z) =>
            world is ICellNavigation map ? map.WalkHeight(x, z) : world.GetHeight(x, z);

        internal static int NearestReachable(IPlayfield world,int start,Func<int,int,bool> accepts)
        {
            int size=world.Size;
            var seen=new bool[size*size];
            var queue=new int[seen.Length];
            seen[start]=true;
            queue[0]=start;
            int tail=1;
            for (int head=0;head<tail;head++)
            {
                int cell=queue[head],x=cell%size,z=cell/size;
                if (accepts(x,z)) return cell;
                for (int i=0;i<StepX.Length;i++)
                {
                    int nx=Wrap(x+StepX[i],size),nz=Wrap(z+StepZ[i],size);
                    int next=nz*size+nx;
                    if (seen[next] || !CanTraverse(world,x,z,nx,nz)) continue;
                    seen[next]=true;
                    queue[tail++]=next;
                }
            }
            return -1;
        }

        private static int Estimate(int x, int z, int goalX, int goalZ, int size)
        {
            int dx = Math.Abs(x - goalX);
            int dz = Math.Abs(z - goalZ);
            dx = Math.Min(dx, size - dx);
            dz = Math.Min(dz, size - dz);
            return 10 * Math.Max(dx, dz) + 4 * Math.Min(dx, dz);
        }

        // Starts are ranked by the caller. Work backwards from the shared goal once.
        // CanTraverse checks the destination and diagonal shoulders, so reversing an
        // edge requires testing the move from the neighbor into the current cell.
        internal static int FirstReachableStart(IPlayfield world, int goalX, int goalZ, int[] starts)
        {
            if (starts.Length == 0) return -1;
            int size = world.Size, goal = goalZ * size + goalX;
            if (starts[0] == goal) return 0;
            var reached = new bool[size * size];
            var queue = new int[reached.Length];
            reached[goal] = true;
            queue[0] = goal;
            int tail = 1;
            for (int head = 0; head < tail; head++)
            {
                int x = queue[head] % size, z = queue[head] / size;
                for (int i = 0; i < StepX.Length; i++)
                {
                    int nx = Wrap(x + StepX[i], size), nz = Wrap(z + StepZ[i], size);
                    int neighbor = nz * size + nx;
                    if (reached[neighbor] || !CanTraverse(world, nx, nz, x, z)) continue;
                    if (neighbor == starts[0]) return 0;
                    reached[neighbor] = true;
                    queue[tail++] = neighbor;
                }
            }
            for (int i = 1; i < starts.Length; i++)
                if (reached[starts[i]]) return i;
            return -1;
        }

        // Completed orders keep their own route. Search storage can be reused by the next
        // request on this thread; a hover spanning several frames uses a separate search.
        [ThreadStatic] private static Search orderSearch;

        internal static int PriceRoute(IPlayfield world,int x,int z,int goalX,int goalZ,
            Func<IPlayfield,int,int,int,int,int> priceEdge,int scale,int costLimit)
        {
            if (orderSearch==null || orderSearch.Size!=world.Size) orderSearch=new Search(world.Size);
            orderSearch.Begin(z*world.Size+x,goalZ*world.Size+goalX);
            orderSearch.Advance(world,int.MaxValue,priceEdge:priceEdge,scale:scale,costLimit:costLimit);
            return orderSearch.RouteCost;
        }

        public static List<int> Find(IPlayfield world, int x, int z, int goalX, int goalZ, int budget = int.MaxValue, HashSet<int> reserved = null, Func<int,int,int,int,bool> canStep = null, Func<int,int,int> cardinalCost = null)
        {
            if (orderSearch == null || orderSearch.Size != world.Size) orderSearch = new Search(world.Size);
            orderSearch.Begin(z * world.Size + x, goalZ * world.Size + goalX);
            orderSearch.Advance(world, budget, reserved, canStep,cardinalCost);
            return orderSearch.BuildRoute();
        }
    }
}
