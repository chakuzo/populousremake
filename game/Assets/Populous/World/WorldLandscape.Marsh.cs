using UnityEngine;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        // A pool occupies the same nine cells that can catch a walker. Map each
        // texel to its local centre, so pools can overlap or straddle a seam.
        internal sealed class Pool
        {
            internal SpellHazard Hazard;
            internal int X,Z,Drain=int.MaxValue;
            internal float Level(float turn)
            {
                float spring=Mathf.SmoothStep(.34f,1,(turn-Hazard.Cast.ImpactTurn)/4.5f);
                return spring*Mathf.SmoothStep(1,0,(turn-Drain)/6);
            }
        }

        internal readonly List<Pool> Pools=new();
        private Texture2D marsh;
        private Color32[] pads;
        private int lastMarsh=-1;
        private static readonly int Wetland=Shader.PropertyToID("_Wetland");
        private static readonly int HasPools=Shader.PropertyToID("_HasPools");

        private void TrackPools(IslandSimulation sim,int turn)
        {
            if(lastMarsh==turn)return;
            lastMarsh=turn;
            bool dirty=false;
            for(int j=0;j<sim.Hazards.Count;j++)
            {
                var h=sim.Hazards[j];
                if(h.Cast.Model!=11 || h.Finished || turn<h.Cast.ImpactTurn)continue;
                bool tracked=false;
                foreach(var pool in Pools)if(h==pool.Hazard){tracked=true;break;}
                if(tracked)continue;
                Pools.Add(new Pool{Hazard=h,X=GridRoutes.Nearest(h.X,map.Size),Z=GridRoutes.Nearest(h.Z,map.Size)});
                dirty=true;
            }
            for(int j=Pools.Count-1;j>=0;j--)
            {
                var p=Pools[j];
                if(p.Hazard.Finished && p.Drain==int.MaxValue)p.Drain=turn;
                if(turn-p.Hazard.Cast.ImpactTurn<=6 || p.Hazard.Finished)dirty=true;
                if(turn-p.Drain>=6 || turn<p.Hazard.Cast.ImpactTurn)Pools.RemoveAt(j);
            }
            if(!dirty)return;
            if(!marsh)
            {
                marsh=new Texture2D(map.Size,map.Size,TextureFormat.RGBA32,false,true){
                    name="Quicksand and reeds", wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Point};
                pads=new Color32[map.Size*map.Size];
                terrain.SetTexture(Wetland,marsh);
                resources.Add(marsh);
            }
            System.Array.Clear(pads,0,pads.Length);
            foreach(var p in Pools)
            {
                byte start=(byte)Mathf.RoundToInt(255*p.Level(turn));
                byte end=(byte)Mathf.RoundToInt(255*p.Level(turn+1));
                for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++)
                {
                    int cell=GridRoutes.Wrap(p.X+x,map.Size)+map.Size*GridRoutes.Wrap(p.Z+z,map.Size);
                    var old=pads[cell];
                    // Ownership goes to the nearest, deepest pool at a junction.
                    int dx=old.r-2,dz=old.g-2;
                    int depth=(int)Mathf.Max(Mathf.Abs(x),Mathf.Abs(z));
                    int previous=(int)Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz));
                    if(old.b>0 && old.b*(3-previous)>=start*(3-depth))continue;
                    pads[cell]=new Color32((byte)(x+2),(byte)(z+2),start,end);
                }
            }
            marsh.SetPixelData(pads,0);
            marsh.Apply(false,false);
            terrain.SetInteger(HasPools,Pools.Count>0?1:0);
        }
    }
}
