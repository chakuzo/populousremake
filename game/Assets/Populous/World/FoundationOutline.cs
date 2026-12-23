using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Short range occlusion from the actual planks and masonry. Keep a small
    // convex profile for each stage instead of projecting the overhanging roof
    // or assuming the plot marker is the centre of a circular foundation.
    internal sealed class FoundationOutline
    {
        private const int Sides=32,Models=32;
        private readonly Vector3[] walls=new Vector3[Sides];
        private static readonly Dictionary<int,FoundationOutline> byStage=new();
        internal readonly float Reach,Strength;

        // Leave -2 through 1 for the canopy, stone and path brushes.
        internal static int Key(int model,int stage)=>model+Models*(stage+1);
        internal static FoundationOutline Get(int key)
        {
            byStage.TryGetValue(key,out var form);
            return form;
        }

        internal static void Register(int model,int stage,List<Vector3> points)
        {
            var key=Key(model,stage);
            if(byStage.ContainsKey(key) || points.Count==0)return;
            var outline=new FoundationOutline(points,stage);
            if(outline.Reach>0)byStage.Add(key,outline);
        }

        private FoundationOutline(List<Vector3> points,int stage)
        {
            Strength=stage switch {0=>.51f,1=>.72f,2=>.84f,_=>.91f};
            for(int i=0;i<Sides;i++)
            {
                float a=i*(2*PI/Sides);
                walls[i]=new Vector3(Cos(a),Sin(a),float.NegativeInfinity);
            }
            float far=0;
            foreach(var p in points)
            {
                if(p.y<-.82f || p.y>.285f)continue;
                far=Max(far,p.x*p.x+p.z*p.z);
                for(int j=0;j<walls.Length;j++)
                {
                    ref var n=ref walls[j];
                    n.z=Max(n.z,n.x*p.x+n.y*p.z);
                }
            }
            Reach=Sqrt(far);
        }

        internal float Distance(float x,float z)
        {
            float gap=float.NegativeInfinity;
            foreach(var n in walls)gap=Max(gap,x*n.x+z*n.y-n.z);
            return gap;
        }
    }
}
