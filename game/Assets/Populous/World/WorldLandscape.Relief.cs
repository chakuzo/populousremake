using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        // A simulation turn edits integral heights, sometimes several times
        // per vertex. Retain the surface visible at the start of that turn.
        // The renderer, footing and ray intersection all follow the same lift.
        private const int Corners=VertexStride*VertexStride;
        private const int Points=Corners+ChunkSize*ChunkSize;
        private struct Relief
        {
            internal int Stamp;
            internal ushort Previous,Current;
            internal bool Sea,WasSea;
        }

        private Relief[] relief;
        private readonly Vector4[] motion=new Vector4[Points];
        private readonly bool[] folded=new bool[WorldMap.Width*WorldMap.Width];
        private int reliefStamp,previousTurn=-1,changingTurn=-1;
        private float difference;
        private bool settling;
        private static readonly int GroundStep=Shader.PropertyToID("_GroundStep");
        private static int VertexId(int x,int z)=>GridRoutes.Wrap(z,WorldMap.Width)*WorldMap.Width+GridRoutes.Wrap(x,WorldMap.Width);

        private void StartRelief()
        {
            relief=new Relief[cellColours.Length];
            for(int i=0;i<relief.Length;i++)
            {
                relief[i].Current=(ushort)map.GetHeight(i%map.Size,i/map.Size);
                relief[i].Sea=cellColours[i].a==0;
            }
        }

        private void Rise(int turn,float fraction)
        {
            bool animate=turn==previousTurn+1 || turn==previousTurn;
            if(dirtyCellCount>0)
            {
                changingTurn=turn;
                reliefStamp++;
                for(int n=0;n<dirtyCellCount;n++)
                {
                    int v=dirtyCellIndices[n];
                    ref var r=ref relief[v];
                    r.Stamp=reliefStamp;
                    r.Previous=r.Current;
                    r.WasSea=r.Sea;
                    int x=v%map.Size,z=v/map.Size;
                    r.Current=(ushort)map.GetHeight(x,z);
                    r.Sea=r.Current<=map.WaterHeight && !TerrainSurface.HasGroundNearby(map,x,z);
                    // A load, a replay seek and a large network correction
                    // establish a new initial state. Never play hours of
                    // terrain changes back as a single wave.
                    if(!animate) { r.Previous=r.Current;r.WasSea=r.Sea; }
                }
            }
            // Mostly linear for a hill rising on consecutive turns. A short
            // ease at each end softens isolated steps on the platform.
            float d=turn==changingTurn ? 1-Lerp(fraction,SmoothStep(0,1,fraction),.25f):0;
            settling=(d!=difference || turn!=previousTurn) && (d>0 || difference>0);
            difference=d;
            previousTurn=turn;
            terrain.SetVector(GroundStep,new Vector4(reliefStamp,d,0,0));
        }

        private int Old(int x,int z)
        {
            ref var r=ref relief[VertexId(x,z)];
            return r.Stamp==reliefStamp ? r.Previous : r.Current;
        }

        private float Before(int x,int z)
        {
            ref var r=ref relief[VertexId(x,z)];
            bool active=r.Stamp==reliefStamp;
            if(active?r.WasSea:r.Sea)
                return WaveHeight(WaveOffset(x,z),waterTurn)*WaveHeightScale;
            return (active?r.Previous:r.Current)*WorldMap.HeightScale;
        }

        private Vector4 ReliefAt(int x,int z)
        {
            ref var r=ref relief[VertexId(x,z)];
            if(r.Sea && r.WasSea)return default;
            // A pivot can touch a stationary corner. Its earlier height
            // and slope still contribute half of the old diagonal.
            return new Vector4(Before(x,z),
                (Old(x-1,z)-Old(x+1,z))*WorldMap.HeightScale*.5f,
                (Old(x,z-1)-Old(x,z+1))*WorldMap.HeightScale*.5f,r.Stamp);
        }

        // If a diagonal flips, the two surfaces have their crease on opposite
        // edges. Split that cell about a temporary centre on the intersection.
        // At rest these four triangles reproduce the final two exactly.
        private bool Pivot(int x,int z,bool cross)
        {
            if(difference<=0 || relief==null)return false;
            ref var a=ref relief[VertexId(x,z)];
            ref var b=ref relief[VertexId(x+1,z)];
            ref var c=ref relief[VertexId(x,z+1)];
            ref var d=ref relief[VertexId(x+1,z+1)];
            if(a.Stamp!=reliefStamp && b.Stamp!=reliefStamp && c.Stamp!=reliefStamp && d.Stamp!=reliefStamp)return false;
            if(a.Sea || b.Sea || c.Sea || d.Sea)return false;
            return cross!=TerrainSurface.UsesCrossDiagonal(Old(x,z),Old(x+1,z),Old(x,z+1),Old(x+1,z+1));
        }

        private float CentreChange(int x,int z,bool cross)
        {
            if(!Pivot(x,z,cross))return 0;
            float h=Before(x,z)+Before(x+1,z+1)-Before(x+1,z)-Before(x,z+1);
            return h*(cross?.5f:-.5f)*difference;
        }
    }
}
