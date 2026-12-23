using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    // Every camp gets level ground, a clear slipway and comparable resources.
    // Cells are sampled at their centre, height vertices half a cell further out.
    internal sealed partial class EightShores
    {
        internal const int HomeAltitude=224,StartingBraves=8,Angel=13,Volcano=16;
        internal readonly int Seed;
        internal readonly ShoreMap Design;
        internal int Size=>Design.Size;
        internal readonly ushort[] Heights;
        internal readonly List<(int x,int z,int kind)> Groves=new();
        internal readonly List<(int x,int z)> Wanderers=new();
        private readonly (int x,int z,int rotation)[] starts;

        internal EightShores(int seed,ShoreMap design=default)
        {
            Seed=seed;
            Design=design;
            starts=new (int,int,int)[Design.Capacity];
            for(int i=0;i<starts.Length;i++)
            {
                var offset=Design.Offset(i);
                starts[i]=(offset.x,offset.z,Design.Rotation(i));
            }
            Heights=new ushort[Size*Size];
            new Relief(this).Carve();
            Populate();
        }

        // Each capital has the same twenty trees within walking distance.
        // Outside the building plots, stands follow actual soil and elevation.
        private void Populate()
        {
            var taken=new bool[Size*Size];
            var (ax,az)=Design.Shrine(Angel);
            var (vx,vz)=Design.Shrine(Volcano);
            bool Plantable(int x,int z)
            {
                if(x<1 || z<1 || x>=Size-1 || z>=Size-1)return false;
                int k=z*Size+x;
                if(taken[k])return false;
                int a=Heights[k],b=Heights[k+1],c=Heights[k+Size],d=Heights[k+Size+1];
                int low=Math.Min(Math.Min(a,b),Math.Min(c,d)),peak=Math.Max(Math.Max(a,b),Math.Max(c,d));
                return low>32 && peak<524 && peak-low<143;
            }
            void Tree(int x,int z,int kind)
            {
                taken[z*Size+x]=true;
                Groves.Add((x,z,kind));
            }
            void Wild(int x,int z)
            {
                taken[z*Size+x]=true;
                Wanderers.Add((x,z));
            }
            for(int i=0;i<starts.Length;i++)
            {
                int variant=i%3;
                void Log(int across,int inland)
                {
                    var p=Design.Camp(i,across,inland);
                    Tree(p.x,p.z,1+(variant++%3));
                }
                Log(-6,1);Log(-7,2);Log(-7,0);Log(-9,1);
                Log(7,2);Log(8,1);Log(9,3);Log(7,4);
                Log(5,-7);Log(4,-8);Log(7,-8);
                Log(-5,-6);Log(-7,-7);Log(-5,-9);
                Log(-4,8);Log(-5,8);Log(-2,10);
                Log(7,7);Log(6,8);Log(6,6);
                void Gather(int across,int inland)
                {
                    var p=Design.Camp(i,across,inland);
                    if(Plantable(p.x,p.z))Wild(p.x,p.z);
                }
                Gather(4,7);Gather(3,8);Gather(2,7);
                Gather(-9,-3);Gather(-10,-3);Gather(-9,-4);
                Gather(9,-5);Gather(10,-5);Gather(10,-4);Gather(8,-4);
            }
            if(Design.Layout==ShoreLayout.Highlands)
            {
                var (mx,mz)=Design.Mesa;
                for(int i=-2;i<=2;i++)
                {
                    Tree(mx+i,mz-2,2+i%2);
                    Wild(mx+i,mz);
                }
            }
            bool Reserve(int x,int z)
            {
                foreach(var home in starts)
                    if(Math.Abs(x-Design.Centre-home.x)<=11 && Math.Abs(z-Design.Centre-home.z)<=11)return true;
                return Design.Offshore(x,z) || Design.Totems && ((x-ax)*(x-ax)+(z-az)*(z-az)<36 || (x-vx)*(x-vx)+(z-vz)*(z-vz)<36);
            }
            uint state=(uint)(Seed*7919+53);
            int Draw(int n)
            {
                state=unchecked(state*1664525+1013904223);
                return (int)(((ulong)state*(uint)n)>>32);
            }
            for(int i=0;i<Size*Size/103;i++)
            {
                int x=Draw(Size),z=Draw(Size);
                if(!Plantable(x,z) || Reserve(x,z))continue;
                int count=Draw(6)+2,kind=1+Draw(3);
                for(int t=0;t<count;t++)
                {
                    int tx=x+Draw(6)-3,tz=z+Draw(6)-3;
                    if(Plantable(tx,tz) && !Reserve(tx,tz))Tree(tx,tz,t%4==0?1+Draw(3):kind);
                }
            }
            // Keep the simulation population bounded even on a huge island.
            int limit=Design.Capacity*(10+(int)Design.Scale*4);
            for(int i=0;i<Size*Size/72 && Wanderers.Count<limit;i++)
            {
                int x=Draw(Size),z=Draw(Size);
                if(!Plantable(x,z) || Reserve(x,z))continue;
                int count=2+Draw(3);
                for(int t=0;t<count && Wanderers.Count<limit;t++)
                {
                    int tx=x+Draw(4)-2,tz=z+Draw(4)-2;
                    if(Plantable(tx,tz) && !Reserve(tx,tz))Wild(tx,tz);
                }
            }
        }

        internal void Raise(IPlayfield world)
        {
            if(world.Size!=Size)throw new ArgumentException("The field does not fit the chosen map.");
            for(int z=0;z<Size;z++)for(int x=0;x<Size;x++)
                world.SetHeight(x,z,Heights[z*Size+x]);
            TerrainSurface.PrepareCoast(world);
        }

        private static double Ease(double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        private double Noise(double x,double z,int scale,int salt)
        {
            double u=x/scale,v=z/scale;
            int i=(int)Math.Floor(u),j=(int)Math.Floor(v);
            double a=Ease(u-i),b=Ease(v-j);
            double Hash(int k,int l)
            {
                uint n=unchecked((uint)(k*73856093 ^ l*19349663 ^ Seed*83492791 ^ (int)Design.Layout*486187739 ^ salt));
                n^=n>>16; n=unchecked(n*0x7feb352du); n^=n>>15;
                n=unchecked(n*0x846ca68bu); n^=n>>16;
                return (n&65535)/32767.5-1;
            }
            return (Hash(i,j)*(1-a)+Hash(i+1,j)*a)*(1-b)+(Hash(i,j+1)*(1-a)+Hash(i+1,j+1)*a)*b;
        }
    }
}
