using System;

namespace PopulousRemake
{
    internal readonly struct WalkCell
    {
        internal readonly int Height;
        internal readonly byte GentleQuarters;
        internal readonly bool HasLand;
        private readonly uint directions;
        // Signed height change per 32 raw units from the centre to each edge.
        private readonly ulong grades;
        private static readonly int[] halfStepTimes=MakeHalfStepTimes();

        internal WalkCell(int height,uint directions,byte gentleQuarters,bool hasLand,ulong grades)
        {
            Height=height;
            this.directions=directions;
            GentleQuarters=gentleQuarters;
            HasLand=hasLand;
            this.grades=grades;
        }

        private static int[] MakeHalfStepTimes()
        {
            var times=new int[33];
            for (int rise=-16;rise<=16;rise++)
            {
                int pace=rise<=0 ? 64+4*Math.Max(1,-rise) : Math.Max(3,64-4*rise);
                times[rise+16]=(68*1024+pace/2)/pace;
            }
            return times;
        }

        // Both halves of a crossing must be climbable. A three-unit walking
        // stride on a steeper face otherwise lets units creep up a sheer wall.
        internal bool CanClimb(WalkCell next,int direction) =>
            (sbyte)(grades>>(8*direction))<=12 && (sbyte)(next.grades>>(8*(direction^4)))>=-12;

        internal int TravelCost(WalkCell destination,int direction,int flatCost)
        {
            int rise=(sbyte)(grades>>(8*direction));
            int reverseRise=(sbyte)(destination.grades>>(8*(direction^4)));
            int excess=halfStepTimes[16+rise]+halfStepTimes[16-reverseRise]-2048;
            // Share the cost equally between distance and estimated crossing
            // time. A longer gentle ramp can beat a shorter near-stalled climb.
            return flatCost+(flatCost*Math.Max(0,excess)+2048)/4096;
        }

        internal byte Directions(int quarter) => (byte)(directions>>(8*quarter));
        internal bool Allows(int quarter,int direction) => (Directions(quarter)&(1<<direction))!=0;
    }

    // Four neighbouring map cells share each height vertex. Recompute only those
    // cells after a spell, construction or a change at the map seam.
    internal sealed class WalkingTerrain
    {
        private readonly IPlayfield world;
        private readonly WalkCell?[] cells;
        private ushort?[] shores;
        internal WalkingTerrain(IPlayfield world)
        {
            this.world=world;
            cells=new WalkCell?[world.Size*world.Size];
        }

        internal WalkCell At(int x,int z)
        {
            if ((uint)x>=world.Size) x=GridRoutes.Wrap(x,world.Size);
            if ((uint)z>=world.Size) z=GridRoutes.Wrap(z,world.Size);
            int index=z*world.Size+x;
            if (cells[index] is WalkCell existing) return existing;
            var cell=TerrainSurface.MeasureWalkCell(world,x,z);
            cells[index]=cell;
            return cell;
        }

        // Route searches revisit a patch of water from up to eight directions.
        // Cache the same quarter-cell shape used by a hull in motion.
        internal ushort ShoreMask(int x,int z)
        {
            shores??=new ushort?[cells.Length];
            int index=GridRoutes.Wrap(z,world.Size)*world.Size+GridRoutes.Wrap(x,world.Size);
            if(shores[index] is ushort mask)return mask;
            ushort measured=TerrainSurface.MeasureShore(world,x,z);
            shores[index]=measured;
            return measured;
        }

        internal void Invalidate(int x,int z)
        {
            int west=GridRoutes.Wrap(x-1,world.Size),near=GridRoutes.Wrap(z-1,world.Size);
            cells[z*world.Size+x]=cells[z*world.Size+west]=cells[near*world.Size+x]=cells[near*world.Size+west]=null;
            if(shores==null)return;
            // Each of a tile's four corners tests its own 3 by 3 neighbourhood.
            for(int dz=-2;dz<=1;dz++)
            for(int dx=-2;dx<=1;dx++)
                shores[GridRoutes.Wrap(z+dz,world.Size)*world.Size+GridRoutes.Wrap(x+dx,world.Size)]=null;
        }
    }

    internal static class TerrainSurface
    {
        public const float VertexOffset = -0.5f;

        public static bool UsesCrossDiagonal(int nearLeft, int nearRight, int farLeft, int farRight)
        {
            int mean = (nearLeft + nearRight + farLeft + farRight) >> 2;
            int along = Math.Max(Math.Abs(nearLeft - mean), Math.Abs(farRight - mean));
            int across = Math.Max(Math.Abs(nearRight - mean), Math.Abs(farLeft - mean));
            return along >= across;
        }

        public static float Sample(IPlayfield world, float x, float z)
        {
            x -= VertexOffset;
            z -= VertexOffset;
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float u = x - ix, v = z - iz;
            int left = GridRoutes.Wrap(ix, world.Size), right = GridRoutes.Wrap(ix + 1, world.Size);
            int near = GridRoutes.Wrap(iz, world.Size), far = GridRoutes.Wrap(iz + 1, world.Size);
            int a = world.GetHeight(left, near), b = world.GetHeight(right, near);
            int c = world.GetHeight(left, far), d = world.GetHeight(right, far);
            return Interpolate(a, b, c, d, u, v, UsesCrossDiagonal(a, b, c, d));
        }

        // Each half-cell touching the terrain diagonal uses all four corners for
        // steepness. The other two half-cells lie entirely on one triangle.
        private static (int x, int z, bool steep,bool cross) Footing(IPlayfield world, int rx, int rz)
        {
            int x=GridRoutes.Wrap(rx >> 9,world.Size), z=GridRoutes.Wrap(rz >> 9,world.Size);
            int u=rx & 511, v=rz & 511;
            int right=GridRoutes.Wrap(x+1,world.Size), far=GridRoutes.Wrap(z+1,world.Size);
            int a=world.GetHeight(x,z), b=world.GetHeight(right,z);
            int c=world.GetHeight(x,far), d=world.GetHeight(right,far);
            bool cross=UsesCrossDiagonal(a,b,c,d);
            int dx,dz;
            if (cross)
            {
                bool near=u+v<512;
                dx=near ? b-a : d-c; dz=near ? c-a : d-b;
            }
            else
            {
                bool left=u<=v;
                dx=left ? d-c : b-a; dz=left ? c-a : d-b;
            }
            return (dx,dz,SteepHalfCell(a,b,c,d,cross,u,v),cross);
        }

        private static bool SteepHalfCell(int a,int b,int c,int d,bool cross,int u,int v)
        {
            if (((u<256)==(v<256))!=cross)
                return Math.Max(Math.Max(a,b),Math.Max(c,d))-Math.Min(Math.Min(a,b),Math.Min(c,d))>384;
            int first=cross ? b : a, second=cross ? c : d;
            int low=Math.Min(first,second), high=Math.Max(first,second);
            int third=cross ? (u<256 ? a : d) : (u<256 ? c : b);
            return Math.Max(high,third)-Math.Min(low,third)>384;
        }

        internal static (int x,int z,int friction) GroundRecoil(IPlayfield world,float x,float z,int speedX,int speedZ)
        {
            int rx=(int)Math.Floor((x-VertexOffset)*512), rz=(int)Math.Floor((z-VertexOffset)*512);
            var grade=Footing(world,rx,rz);
            int u=rx&511,v=rz&511;
            // At rest, the two downhill components act together. A diagonal cannot
            // trap a stationary body when its first slide takes it farther into this triangle.
            int diagonalOffset=grade.cross ? u+v-512 : u-v;
            int downhillCrossing=grade.cross ? -grade.x-grade.z : grade.z-grade.x;
            bool towardDiagonal=speedX!=0 || speedZ!=0 || diagonalOffset*downhillCrossing<0;
            int dx=AcrossValley(world,rx,rz,grade.x,u,grade.cross ? 512-v : v,true,towardDiagonal);
            int dz=AcrossValley(world,rx,rz,grade.z,v,grade.cross ? 512-u : u,false,towardDiagonal);
            return ((-3*dx)>>3,(-3*dz)>>3,grade.steep ? 0 : 28);
        }

        private static int AcrossValley(IPlayfield world,int rx,int rz,int slope,int coordinate,int diagonal,bool alongX,bool towardDiagonal)
        {
            if (slope==0) return 0;
            // Within 75 raw units of the next triangle edge, opposing faces
            // cancel downhill acceleration. A flat neighbor keeps the current push.
            int direction=-Math.Sign(slope);
            int distance=direction<0 ? coordinate : 512-coordinate;
            int toDiagonal=(diagonal-coordinate)*direction;
            if (towardDiagonal && toDiagonal>0 && (distance==0 || toDiagonal<distance)) distance=toDiagonal;
            if (distance==0 || distance>75) return slope;
            int offset=direction*(distance+1);
            var adjacent=Footing(world,alongX ? rx+offset : rx,alongX ? rz : rz+offset);
            return slope*(alongX ? adjacent.x : adjacent.z)<0 ? 0 : slope;
        }

        public static float Interpolate(float a, float b, float c, float d, float u, float v, bool cross)
        {
            if (cross)
                return u + v < 1f ? a + (b - a) * u + (c - a) * v :
                    d + (c - d) * (1 - u) + (b - d) * (1 - v);
            return u < v ? a + (c - a) * v + (d - c) * u :
                a + (b - a) * u + (d - b) * v;
        }

        // Native map sampling discards the lowest bit of each 16-bit world coordinate.
        public static int SpellAltitude(IPlayfield world, float x, float z)
        {
            int rawX=(int)Math.Floor((x-VertexOffset)*512f),rawZ=(int)Math.Floor((z-VertexOffset)*512f);
            return RawPointAltitude(world,rawX,rawZ);
        }

        private static int RawPointAltitude(IPlayfield world,int rawX,int rawZ)
        {
            int left=GridRoutes.Wrap(rawX>>9,world.Size),near=GridRoutes.Wrap(rawZ>>9,world.Size);
            int right=GridRoutes.Wrap(left+1,world.Size),far=GridRoutes.Wrap(near+1,world.Size);
            int a=world.GetHeight(left,near),b=world.GetHeight(right,near);
            int c=world.GetHeight(left,far),d=world.GetHeight(right,far);
            return PointAltitude(a,b,c,d,UsesCrossDiagonal(a,b,c,d),rawX&511,rawZ&511);
        }

        private static int PointAltitude(int a,int b,int c,int d,bool cross,int u,int v)
        {
            u=(u&510)>>1;
            v=(v&510)>>1;
            int origin,dx,dz;
            if (cross && u+v>=256)
            {
                origin=d; dx=c-d; dz=b-d;
                u=256-u; v=256-v;
            }
            else
            {
                origin=a;
                dx=cross || u>v ? b-a : d-c;
                dz=cross || u<=v ? c-a : d-b;
            }
            // A non-flat triangle retains one unit of shore height even where
            // the interpolated integer slope reaches zero.
            if (dx==0 && dz==0) return origin;
            return Math.Max(1,origin+((dx*u+dz*v)>>8));
        }

        internal static int WalkingStride(IPlayfield world,float x,float z,int heading,int pace)
        {
            int rawX=(int)Math.Floor((x-VertexOffset)*512f),rawZ=(int)Math.Floor((z-VertexOffset)*512f);
            var probe=LandBridgeFlight.OffsetAtAngle(heading,32);
            int drop=RawPointAltitude(world,rawX,rawZ)-RawPointAltitude(world,rawX+probe.x,rawZ+probe.z);
            int change=(pace*Math.Min(16,Math.Max(1,Math.Abs(drop))))>>4;
            return Math.Max(3,pace+(drop>=0 ? change : -change));
        }

        // Angles advance clockwise from positive Z in eighth-turns. At the
        // centre of a steep half-cell the person may step level or downhill.
        internal static byte WalkDirectionMask(IPlayfield world,int subX,int subZ)
        {
            int x=GridRoutes.Wrap(subX>>1,world.Size),z=GridRoutes.Wrap(subZ>>1,world.Size);
            var cell=world is ICellNavigation map ? map.WalkCell(x,z) : MeasureWalkCell(world,x,z);
            return cell.Directions((subX&1)+2*(subZ&1));
        }

        internal static WalkCell MeasureWalkCell(IPlayfield world,int x,int z)
        {
            int east=GridRoutes.Wrap(x+1,world.Size),far=GridRoutes.Wrap(z+1,world.Size);
            int a=world.GetHeight(x,z),b=world.GetHeight(east,z),c=world.GetHeight(x,far),d=world.GetHeight(east,far);
            int mean=(a+b+c+d+2)/4;
            int peak=Math.Max(Math.Max(a,b),Math.Max(c,d));
            bool land=peak>world.WaterHeight;
            // A single exposed corner can average down to sea level. Keep
            // fractional footing visible to both walkers and the route planner.
            if (land && mean<=world.WaterHeight) mean=world.WaterHeight+1;
            bool cross=UsesCrossDiagonal(a,b,c,d);
            int low=Math.Min(Math.Min(a,b),Math.Min(c,d));
            ulong grades=peak==low ? 0 : EdgeGrades(a,b,c,d,cross);
            if (peak-low<=384)
                return new WalkCell(mean,uint.MaxValue,15,land,grades);
            byte gentle=0;
            uint directions=0;
            for (int quarter=0;quarter<4;quarter++)
            {
                int u=(quarter&1)*256+128,v=(quarter>>1)*256+128;
                uint mask=255;
                if (SteepHalfCell(a,b,c,d,cross,u,v))
                {
                    int height=PointAltitude(a,b,c,d,cross,u,v);
                    mask=0;
                    for (int i=0;i<8;i++)
                        if (PointAltitude(a,b,c,d,cross,u+walkProbeX[i],v+walkProbeZ[i])<=height)
                            mask|=1u<<i;
                }
                else gentle|=(byte)(1<<quarter);
                directions|=mask<<(quarter*8);
            }
            return new WalkCell(mean,directions,gentle,land,grades);
        }

        private static ulong EdgeGrades(int a,int b,int c,int d,bool cross)
        {
            int centre=PointAltitude(a,b,c,d,cross,256,256);
            // Headings increase clockwise from positive Z. Each half of the
            // crossing lies on one triangle, meeting its neighbour at the edge.
            ulong grades=0;
            for (int heading=0;heading<8;heading++)
            {
                int edge=heading switch
                {
                    0=>(c+d)>>1, 1=>d, 2=>(b+d)>>1, 3=>b,
                    4=>(a+b)>>1, 5=>a, 6=>(a+c)>>1, _=>c
                };
                int rise=edge-centre;
                double distance=(heading&1)==0 ? 8 : 8*Math.Sqrt(2);
                int grade=Math.Max(-16,Math.Min(16,(int)Math.Round(rise/distance)));
                grades|=(ulong)(byte)(sbyte)grade<<(8*heading);
            }
            return grades;
        }

        private static readonly int[] walkProbeX={0,22,32,22,0,-23,-32,-23};
        private static readonly int[] walkProbeZ={32,22,0,-23,-32,-23,0,22};

        // Native shore masks. The index uses the land flags of the NW, NE,
        // SW and SE corners (bits 0..3). Each bit in a mask covers one
        // quarter-by-quarter cell, in row order from the northwest.
        private static readonly ushort[] BoatShoreMasks =
        {
            0x0000,0x0001,0x0008,0x000f,0x1000,0x1111,0x1888,0x111f,
            0x8000,0x8881,0x8888,0x888f,0xf000,0xf111,0xf888,0xffff
        };

        internal static ushort MeasureShore(IPlayfield world,int x,int z)
        {
            int corners=(HasGroundNearby(world,x,z)?1:0) | (HasGroundNearby(world,x+1,z)?2:0) |
                (HasGroundNearby(world,x,z+1)?4:0) | (HasGroundNearby(world,x+1,z+1)?8:0);
            return BoatShoreMasks[corners];
        }

        internal static ushort ShoreMask(IPlayfield world,int x,int z) =>
            world is ICellNavigation nav ? nav.ShoreMask(x,z) : MeasureShore(world,x,z);

        internal static bool BoatOnLand(IPlayfield world,float x,float z)
        {
            float px=x-VertexOffset,pz=z-VertexOffset;
            int cellX=(int)Math.Floor(px),cellZ=(int)Math.Floor(pz);
            int u=(int)((px-cellX)*4),v=(int)((pz-cellZ)*4);
            return (ShoreMask(world,cellX,cellZ) & (1<<(v*4+u)))!=0;
        }

        // From a cell centre to its edge the bow visits the outer quarter.
        // At exactly a quarter step negative coordinates still round inwards.
        private static bool OpenHalf(int mask,int dx,int dz)
        {
            int edge=(dz==0?2:dz>0?3:0)*4+(dx==0?2:dx>0?3:0);
            int quarter=(2+dz)*4+2+dx;
            return (mask & ((1<<edge)|(1<<quarter)))==0;
        }

        internal static bool OpenWaterEdge(IPlayfield world,int x,int z,int nx,int nz)
        {
            int a=ShoreMask(world,x,z),b=ShoreMask(world,nx,nz);
            if((a|b)==0)return true;
            int dx=nx==x?0:GridRoutes.Wrap(x+1,world.Size)==nx?1:-1;
            int dz=nz==z?0:GridRoutes.Wrap(z+1,world.Size)==nz?1:-1;
            return OpenHalf(a,dx,dz) && OpenHalf(b,-dx,-dz);
        }

        internal static bool OpenSeaCell(IPlayfield world,int x,int z)
        {
            for (int dz=-1;dz<=2;dz++)
            for (int dx=-1;dx<=2;dx++)
                if (world.GetHeight(GridRoutes.Wrap(x+dx,world.Size),GridRoutes.Wrap(z+dz,world.Size))>world.WaterHeight)
                    return false;
            return true;
        }

        // Native boats seek a low side or corner of the coast. A three-land-corner
        // tile is too enclosed. A nearby vertex above 336 rules out a steep bank.
        internal static bool BoatLandingCell(IPlayfield world,int x,int z)
        {
            int corners=0;
            for (int dz=-1;dz<=2;dz++)
            for (int dx=-1;dx<=2;dx++)
            {
                int h=world.GetHeight(GridRoutes.Wrap(x+dx,world.Size),GridRoutes.Wrap(z+dz,world.Size))-world.WaterHeight;
                if (h>336) return false;
                if (h<=0) continue;
                int cols=dx<0 ? 5 : dx>1 ? 10 : 15;
                int rows=dz<0 ? 3 : dz>1 ? 12 : 15;
                corners|=cols&rows;
            }
            return corners!=0 && corners!=7 && corners!=11 && corners!=13 && corners!=14 && corners!=15;
        }

        internal static int ProjectileOriginHeight(IPlayfield world,SimUnit caster) =>
            CasterAltitude(world,caster)+caster.TowerDeckHeight;

        internal static int CasterAltitude(IPlayfield world, SimUnit caster)
        {
            var vessel = caster.Boat;
            if (vessel == null) return SpellAltitude(world, caster.X, caster.Z);
            int surface = vessel.IsBalloon ? SpellAltitude(world, vessel.X, vessel.Z) : world.WaterHeight;
            return surface + (int)vessel.PassengerHeight;
        }

        // World 1 creates a 32-vertex reincarnation platform at the opening Shaman.
        // The measured flat-ground interval is 64, with half-intervals rounded down.
        public static void PrepareCoast(IPlayfield world)
        {
            for (int z = 0; z < world.Size; z++)
            for (int x = 0; x < world.Size; x++)
                RefreshCoast(world, x, z);
        }

        internal static int CellMean(IPlayfield world, int x, int z)
        {
            int nextX = GridRoutes.Wrap(x + 1, world.Size), nextZ = GridRoutes.Wrap(z + 1, world.Size);
            return (world.GetHeight(x,z) + world.GetHeight(nextX,z) + world.GetHeight(x,nextZ) + world.GetHeight(nextX,nextZ) + 2) / 4;
        }

        public static void PrepareWorldOne(IPlayfield world, float shamanX, float shamanZ)
        {
            PrepareCoast(world);
            int sampled = SpellAltitude(world, shamanX, shamanZ);
            if (sampled == 0) return;
            int plateau = Math.Max(64, ((sampled + 31) / 64) * 64);
            int cx = (int)Math.Floor(shamanX + .5f), cz = (int)Math.Floor(shamanZ + .5f);
            for (int dz = -2; dz <= 3; dz++)
            {
                bool outer = dz == -2 || dz == 3;
                for (int dx = outer ? -1 : -2; dx <= (outer ? 2 : 3); dx++)
                    world.SetHeight(GridRoutes.Wrap(cx + dx, world.Size), GridRoutes.Wrap(cz + dz, world.Size), plateau);
            }
        }

        // A zero vertex becomes a one when all surrounding quads use the land texture.
        // Each quad gets that class when all four corners have ground in their 3x3 neighborhood.
        public static bool RefreshCoast(IPlayfield world, int x, int z)
        {
            x = GridRoutes.Wrap(x, world.Size);
            z = GridRoutes.Wrap(z, world.Size);
            if (world.GetHeight(x,z)!=world.WaterHeight || !HasLandTexture(world,x,z)) return false;
            world.SetHeight(x,z,world.WaterHeight+1);
            return true;
        }

        internal static bool HasLandTexture(IPlayfield world,int x,int z,Func<int,int,bool> excluded=null)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (!HasGroundNearby(world,x+dx,z+dz,excluded)) return false;
            return true;
        }

        internal static bool HasGroundNearby(IPlayfield world,int x,int z,Func<int,int,bool> excluded=null)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx=GridRoutes.Wrap(x+dx,world.Size),cz=GridRoutes.Wrap(z+dz,world.Size);
                if (world.GetHeight(cx,cz)>world.WaterHeight && (excluded==null || !excluded(cx,cz))) return true;
            }
            return false;
        }
    }
}
