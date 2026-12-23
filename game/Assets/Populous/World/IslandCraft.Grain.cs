using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private bool workshop;
        private const int ShadeSize=72;
        private static readonly float[] Cover=new float[ShadeSize*ShadeSize];

        // The buildings are shared across the village by stage. Bake a shallow
        // overhead occlusion field once per mesh to shade beneath deep eaves.
        private void PaintWood(Mesh mesh)
        {
            if (Count==0) return;
            var bounds=new Bounds(points[0],Vector3.zero);
            for(int i=1;i<Count;i++) bounds.Encapsulate(points[i]);
            float density=(ShadeSize-4)/Max(.38f,Max(bounds.size.x,bounds.size.z));
            var origin=bounds.min;
            Vector2 At(Vector3 p) => new(2+(p.x-origin.x)*density,2+(p.z-origin.z)*density);
            System.Array.Fill(Cover,-12f);
            for(int j=0;j<faces.Count;j+=3)
            {
                var a=points[faces[j]];var b=points[faces[j+1]];var c=points[faces[j+2]];
                var x=At(a);var y=At(b);var z=At(c);
                var u=y-x; var v=z-x;
                float area=u.x*v.y-u.y*v.x;
                if(Abs(area)<.016f) continue;
                int minX=CeilToInt(Min(x.x,Min(y.x,z.x))),maxX=FloorToInt(Max(x.x,Max(y.x,z.x)));
                int minY=CeilToInt(Min(x.y,Min(y.y,z.y))),maxY=FloorToInt(Max(x.y,Max(y.y,z.y)));
                for(int row=minY;row<=maxY;row++)
                for(int col=minX;col<=maxX;col++)
                {
                    float m=((col-x.x)*v.y-(row-x.y)*v.x)/area;
                    float n=((row-x.y)*u.x-(col-x.x)*u.y)/area;
                    if(m<0 || n<0 || m+n>1) continue;
                    int k=row*ShadeSize+col;
                    Cover[k]=Max(Cover[k],a.y+m*(b.y-a.y)+n*(c.y-a.y));
                }
            }

            var uv=new Vector4[Count];
            int reach=Max(2,RoundToInt(density*.119f));
            for(int i=0;i<Count;i++)
            {
                Vector3 p=points[i],n=normals[i];
                var xy=At(p);
                float blocked=0;
                for(int y=-1;y<=1;y++)
                for(int x=-1;x<=1;x++)
                {
                    int col=Clamp(RoundToInt(xy.x)+x*reach,0,ShadeSize-1);
                    int row=Clamp(RoundToInt(xy.y)+y*reach,0,ShadeSize-1);
                    blocked+=Clamp01((Cover[row*ShadeSize+col]-p.y-.12f)*2.7f);
                }
                float shade=Clamp01(blocked/9f+.47f*Clamp01((.25f-p.y)*3.4f));
                int corner=paint[i].a-PaneCorner;
                if((uint)corner<4)
                {
                    uv[i]=new Vector4(corner&1,corner>>1,-1,0);
                    continue;
                }
                int material=paint[i].a switch {201=>1,211=>2,221=>3,231 or >=140 and <=154=>4,246=>-2,_=>0};
                float scale=material switch {1=>.611f,2=>1.31f,3=>.71f,_=>.795f};
                // Follow the pitch of the roof. Keep stone courses level and
                // vertical grain continuous around the faces of a post.
                float s=Abs(n.x)>Abs(n.z)?p.z:p.x;
                float t=Abs(n.y)>.87f ? (Abs(n.x)>Abs(n.z)?p.x:p.z) : p.y;
                if (material==1)
                {
                    var u=Vector3.Cross(n,Up).normalized;
                    if (u.sqrMagnitude<.25f) u=East;
                    var down=Vector3.Cross(n,u);
                    s=Vector3.Dot(p,u);
                    t=Vector3.Dot(p,-down);
                }
                // Sunlight bounced from the sand still reaches the upright
                // mud walls and the cut ends of reeds below a deep overhang.
                if(material is 1 or 3)shade*=Lerp(.632f,1,Abs(n.y));
                uv[i]=new Vector4(s*scale+.32f,t*scale+.46f,material,shade);
            }
            // Carry the fibres continuously around a hip, arch or rounded
            // corner. Face-local projection otherwise restarts at every rib.
            if(reedStrips!=null)
                foreach(var strip in reedStrips)
                {
                    int i=strip.first;
                    uv[i].x=uv[i+3].x=strip.s;
                    uv[i+1].x=uv[i+2].x=strip.end;
                    uv[i].y=uv[i+1].y=strip.t;
                    uv[i+2].y=uv[i+3].y=strip.top;
                }
            mesh.SetUVs(0,uv);
        }
    }
}
