using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        // Signed world-space distance from the shoreline. This small field
        // lets waves break at the edge of new land even across the map seam.
        private Texture2D littoral;
        internal Texture2D CoastTexture => littoral;
        private readonly byte[] coastLine=new byte[WorldMap.Width*WorldMap.Width];
        private readonly byte[] drySpan=new byte[WorldMap.Width*WorldMap.Width];
        private bool refreshShore;
        // R stays authoritative for the globe. G and B bracket the rendered
        // turn. A darkens the patch where the last sheet of water drains away.
        private readonly Color32[] surf=new Color32[WorldMap.Width*WorldMap.Width];
        private readonly bool[] flowing=new bool[WorldMap.Width*WorldMap.Width];
        private readonly List<(int i,int born,byte old)> fronts=new();
        private int lastTide=-1;
        private bool stillWater=true;
        private static readonly int TideBlend=Shader.PropertyToID("_TideBlend");
        private readonly Vector4[] courts=new Vector4[ShoreRules.Seats];
        private static readonly int Courts=Shader.PropertyToID("_Courts");

        private static readonly int Battlefield=Shader.PropertyToID("_FinalBattle");
        private Vector2? arenaFloor;
        private void UpdateArenaFloor(IslandSimulation sim,float blend)
        {
            var (x,z)=sim.ArenaCenter;
            float age=sim.ArenaAge+blend;
            terrain.SetVector(Battlefield,new Vector4(x,z,age,sim.ArenaCountdown-blend));
            if(age<56 || arenaFloor.HasValue)return;
            arenaFloor=new Vector2(x,z);
            // Regrow clears decorative grass underneath the new basalt floor.
            // Restore the same appearance from a save after the crater formed.
            for(int i=0;i<sow.Length;i++)
            {
                int mx=i%Chunks*ChunkSize+ChunkSize/2;
                int mz=i/Chunks*ChunkSize+ChunkSize/2;
                if(Mathf.Abs(WorldMap.Near(mx,x)-x)<ChunkSize/2+9 && Mathf.Abs(WorldMap.Near(mz,z)-z)<ChunkSize/2+9)
                    sow[i]=true;
            }
        }

        private void MakeShore()
        {
            terrain.DisableKeyword("POPULOUS_LAND_TABLES");
            terrain.EnableKeyword("SUNCREST");
            terrain.SetTexture("_Solstice",Resources.Load<Texture2D>("SunSolstice"));
            terrain.SetTexture("_Eclipse",Resources.Load<Texture2D>("SunEclipse"));
            terrain.SetVector(Battlefield,Vector4.zero);
            terrain.SetTexture("_SunMeadow",Resources.Load<Texture2D>("CoastEarth"));
            littoral=new Texture2D(map.Size,map.Size,TextureFormat.RGBA32,false,true)
            {
                name="Distance to the shore",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
            };
            resources.Add(littoral);
            terrain.SetTexture("_SunCoast",littoral);
            MakeHills();
            int i=0;
            for(int z=0;z<map.Size;z++)for(int x=0;x<map.Size;x++)
                drySpan[i++]=LandwardSpan(x,z);
            ReadShore();
            foreach(var o in map.Objects)
            {
                if(o.AppearTurn<=0 || o.Model!=12 || (uint)o.Owner>=courts.Length)continue;
                float a=o.Angle*Mathf.Deg2Rad;
                var offset=new Vector2(Mathf.Round(Mathf.Sin(a)*3),Mathf.Round(Mathf.Cos(a)*3));
                var center=o.Position-offset;
                int clan=map.Roster?[o.Owner].Clan ?? o.Owner;
                courts[o.Owner]=new Vector4(center.x,center.y,2.95f,clan);
            }
            terrain.SetVectorArray(Courts,courts);
        }

        // Fraction of a mixed edge between the dry vertex and the swash.
        // At gentle shores that is half the edge. At the foot of a cliff
        // the water stops within a few centimetres of the lower vertex.
        private byte LandwardSpan(int x,int z)
        {
            int height=map.GetHeight(x,z)-map.WaterHeight;
            if (height<=0)return 0;
            const float swash=.071f*18/WorldMap.HeightScale;
            return (byte)(18-Mathf.Clamp(Mathf.RoundToInt(swash/height),1,9));
        }

        internal float Waterline(Vector2 from,Vector2 direction)
        {
            // Follow the shore painted on the GPU. The simulation stops a
            // drinker on dry land, sometimes on the diagonal of a beach.
            int w=map.Size;
            float previous=0;
            for(int i=0;i<=23;i++)
            {
                float distance=i*.036f;
                var q=from+direction*distance;
                float x=q.x+.5f,z=q.y+.5f;
                int x0=Mathf.FloorToInt(x),z0=Mathf.FloorToInt(z);
                int left=GridRoutes.Wrap(x0,w),right=(left+1)%w;
                int row=GridRoutes.Wrap(z0,w)*w,next=(row+w)%(w*w);
                float near=Mathf.Lerp(coastLine[row+left],coastLine[row+right],x-x0);
                float far=Mathf.Lerp(coastLine[next+left],coastLine[next+right],x-x0);
                float dry=Mathf.Lerp(near,far,z-z0)-128;
                if(dry<=0)return i==0?0:distance-.036f*Mathf.InverseLerp(dry,previous,0);
                previous=dry;
            }
            return .59f;
        }

        private void TrackCoast(int i)
        {
            byte value=LandwardSpan(i%WorldMap.Width,i/WorldMap.Width);
            if(drySpan[i]==value)return;
            drySpan[i]=value;
            refreshShore=true;
        }

        private void ReadShore()
        {
            int width=map.Size;
            int Wrap(int n)=>GridRoutes.Wrap(n,width);
            for(int z=0,i=0;z<width;z++)
                for(int x=0;x<width;x++,i++)
                {
                    int dry=drySpan[i];
                    int left=drySpan[z*width+Wrap(x-1)],right=drySpan[z*width+Wrap(x+1)];
                    int front=drySpan[Wrap(z+1)*width+x],back=drySpan[Wrap(z-1)*width+x];
                    int distance=126;
                    if(dry==0)
                    {
                        int reach=Mathf.Max(Mathf.Max(left,right),Mathf.Max(front,back));
                        if(reach>0)distance=18-reach;
                    }
                    else if(left==0 || right==0 || front==0 || back==0)
                        distance=dry;
                    coastLine[i]=(byte)distance;
                }
            // Distances in eighteenth-cells. A wrapped strip on both sides of
            // each pass covers shores which begin on the opposite map edge.
            for(int pass=0;pass<2;pass++)
            {
                int sign=pass==0?1:-1;
                for(int v=-8;v<width+8;v++)
                {
                    int row=Wrap(v*sign)*width, prev=Wrap((v-1)*sign)*width;
                    for(int u=-8;u<width+8;u++)
                    {
                        int x=Wrap(u*sign),l=Wrap(x-sign),r=Wrap(x+sign);
                        int nearest=Mathf.Min(18+Mathf.Min(coastLine[row+l],coastLine[prev+x]),
                            25+Mathf.Min(coastLine[prev+l],coastLine[prev+r]));
                        if(nearest<coastLine[row+x])coastLine[row+x]=(byte)nearest;
                    }
                }
            }
            for(int i=0;i<coastLine.Length;i++)
                coastLine[i]=(byte)(128+(drySpan[i]>0?coastLine[i]:-coastLine[i]));
            int turn=Residents?.TickNumber ?? 0;
            // The longest sheet of foam lives for 34 turns. After a seek
            // to a restored battle, the old coastline is already gone.
            bool continuous=!stillWater && lastTide>=0 && turn>=lastTide && turn-lastTide<34;
            for(int i=0;i<surf.Length;i++)
            {
                byte next=coastLine[i];
                if(continuous && !flowing[i] && Mathf.Abs(next-surf[i].r)>=5 &&
                    (next<139 || surf[i].r<139) && (next>63 || surf[i].r>63))
                {
                    fronts.Add((i,turn,surf[i].r));
                    flowing[i]=true;
                }
                surf[i]=new Color32(next,next,next,0);
            }
            stillWater=refreshShore=false;
            AdvanceFoam(turn,true);
        }

        private void AdvanceFoam(int turn,bool changed=false)
        {
            if(!changed && lastTide==turn)return;
            lastTide=turn;
            if(!changed && fronts.Count==0)return;
            for(int v=fronts.Count-1;v>=0;v--)
            {
                var (i,born,prior)=fronts[v];
                int age=turn-born;
                byte target=coastLine[i];
                bool emerging=prior<128 && target>128;
                float period=emerging ? Mathf.Min(18,10+(128-prior)*.14f) : 5.1f;
                if(age<0 || age>=period+(emerging?16:0))
                {
                    surf[i]=new Color32(target,target,target,0);
                    flowing[i]=false;
                    fronts[v]=fronts[^1];
                    fronts.RemoveAt(fronts.Count-1);
                    continue;
                }
                byte start=(byte)Mathf.RoundToInt(Mathf.SmoothStep(prior,target,age/period));
                byte end=(byte)Mathf.RoundToInt(Mathf.SmoothStep(prior,target,(age+1)/period));
                byte sheen=emerging ? (byte)Mathf.RoundToInt(255*Mathf.SmoothStep(1,0,(age-period)*.0625f)) : (byte)0;
                surf[i]=new Color32(target,start,end,sheen);
            }
            littoral.SetPixelData(surf,0);
            littoral.Apply(false,false);
        }
    }
}
