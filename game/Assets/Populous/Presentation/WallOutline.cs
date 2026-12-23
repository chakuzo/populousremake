using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // A roof can overhang the walls by half a cell. Base each stance on
    // posts and steps below shoulder height, independent of the roof and
    // the level of damage. All orientations share one profile per building.
    internal static class WallOutline
    {
        private const int Sides=32, Samples=360;
        private static readonly float[][] profiles=new float[20][];

        internal static Vector3 Origin(int model)=>model switch
        {
            5=>new Vector3(0,0,-.431f),
            8=>new Vector3(.42f,0,-.41f),
            13 or 14=>new Vector3(0,0,.467f),
            _=>Vector3.zero
        };

        private static float[] Form(int model)
        {
            var centre=Origin(model);
            var points=IslandCraft.Structure(model);
            var support=new float[Sides];
            var normals=new Vector2[Sides];
            for(int j=0;j<Sides;j++)
            {
                float a=j*(2*PI/Sides);
                normals[j]=new Vector2(Cos(a),Sin(a));
            }
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i]-centre;
                if(p.y<-.56f || p.y>.64f)continue;
                float space=Lerp(.151f,.248f,InverseLerp(.08f,.354f,p.y));
                for(int j=0;j<Sides;j++)
                {
                    float extent=p.x*normals[j].x+p.z*normals[j].y+space;
                    if(support[j]<extent)support[j]=extent;
                }
            }

            // Intersect each radial line with the convex envelope once.
            // Runtime lookup only interpolates two neighbouring distances.
            var radius=new float[Samples+1];
            for(int i=0;i<Samples;i++)
            {
                float a=i*(2*PI/Samples);
                Vector2 ray=new(Cos(a),Sin(a));
                float hit=10;
                for(int j=0;j<Sides;j++)
                {
                    float d=Vector2.Dot(normals[j],ray);
                    if(d>.0001f)hit=Min(hit,support[j]/d);
                }
                radius[i]=hit;
            }
            radius[Samples]=radius[0];
            return radius;
        }

        internal static Vector2 Rim(DakiniBuilding target,float angle) =>
            Rim(target.Model,target.Settlement?.Construction.Orientation??0,angle);

        internal static Vector2 Rim(int model,int orientation,float angle)
        {
            if((uint)model>=profiles.Length)return default;
            var profile=profiles[model]??=Form(model);
            float t=Repeat(angle+90*orientation,360f)*(Samples/360f);
            int i=Min(Samples-1,FloorToInt(t));
            float r=LerpUnclamped(profile[i],profile[i+1],t-i);
            return new Vector2(Cos(angle*Deg2Rad)*r,Sin(angle*Deg2Rad)*r);
        }
    }
}
