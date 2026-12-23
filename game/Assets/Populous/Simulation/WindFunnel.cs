using System;

namespace PopulousRemake
{
    // Positions are sampled once per game turn, even if several turns pass between rendered frames.
    internal sealed class WindFunnel
    {
        internal const int LayerCount=16, DustLifetime=8, DustEndAge=223+DustLifetime;
        internal readonly (float x,float z,int altitude)[] Layers=new (float,float,int)[LayerCount];
        internal readonly (float x,float z,int altitude,int born)[] Dust=new (float,float,int,int)[DustLifetime];
        internal int VisibleLayers { get; private set; }
        private readonly Random random;

        internal WindFunnel(int seed)
        {
            random=new Random(seed);
        }

        internal void Advance(IPlayfield world,SpellHazard wind,int age)
        {
            VisibleLayers=Math.Clamp(216-age,0,LayerCount);
            int altitude=TerrainSurface.SpellAltitude(world,wind.X,wind.Z);
            if (age==0 && wind.Cast.Flight.IsDeflected)
                altitude=Math.Max(altitude,wind.Cast.Flight.TargetAltitude);
            int dx=0,dz=0;
            // During collapse the original offsets the missing top ring once more.
            if(age>200 && age<=216) { dx=random.Next(-20,20); dz=random.Next(-20,20); }
            for(int layer=VisibleLayers-1;layer>=0;layer--)
            {
                dx+=random.Next(-20,20);
                dz+=random.Next(-20,20);
                int level=age>200 ? layer-1 : layer;
                Layers[layer]=(wind.X+dx/512f,wind.Z+dz/512f,altitude+level*90);
            }
            if(age==0) return;
            float x=GridRoutes.Wrap(wind.X+dx/512f,world.Size);
            float z=GridRoutes.Wrap(wind.Z+dz/512f,world.Size);
            Dust[age%DustLifetime]=(x,z,TerrainSurface.SpellAltitude(world,x,z),age);
        }

        internal bool HasDust(int index,int age)
        {
            int born=Dust[index].born;
            return born>0 && age>=born && age-born<DustLifetime;
        }
    }
}
