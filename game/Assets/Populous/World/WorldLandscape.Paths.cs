using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        // Footpaths are marks in the existing swept-earth field. A rebuilt
        // plot or changed coast updates the field, never the walkable grid.
        private readonly List<(Vector2 point,Tribe tribe)> doorways=new();
        private uint pathHeights;

        private void PaintPaths(IslandSimulation sim)
        {
            pathHeights=map.HeightRevision;
            doorways.Clear();
            if(!sim.IsFourTribeMatch || sim.ArmageddonActive)return;
            for(int i=0;i<courts.Length;i++)
                if(courts[i].z>0)doorways.Add((new Vector2(courts[i].x,courts[i].y),(Tribe)i));

            foreach(var site in sim.Dwellings)
            {
                if(site.Stage<0 || site.IsGuardPost || site.CollapseTurn>=0)continue;
                var hut=site.Construction;
                var door=new Vector2(hut.ApproachX,hut.ApproachZ);
                var start=new Vector2(WorldMap.Near(hut.X,door.x),WorldMap.Near(hut.Z,door.y));
                if(site.Model==6)start+=Vector2.one*.5f;
                // Carry the apron right to the doorway, including the longer
                // entrances of the temple and the fire school.
                BrushTrail(Vector2.Lerp(start,door,.39f),door,Vector2.zero);
                float best=9.7f*9.7f;
                Vector2 next=door;
                foreach(var (point,tribe) in doorways)
                {
                    if(tribe!=site.Tribe)continue;
                    Vector2 to=new(WorldMap.Near(point.x,door.x),WorldMap.Near(point.y,door.y));
                    float d=(to-door).sqrMagnitude;
                    if(d<best){best=d;next=to;}
                }
                if(best<9.7f*9.7f && best>.004f)
                {
                    var d=next-door;
                    var side=new Vector2(-d.y,d.x).normalized;
                    float hand=((hut.X*7+hut.Z*3)&2)==0?1:-1;
                    // Pick the shallowest unbroken bend. A narrow peninsula
                    // should never gain a visible track across open water.
                    for(int pass=0;pass<6;pass++)
                    {
                        float curve=(.034f*Sqrt(best)+pass/2*.62f)*hand;
                        var bow=side*curve;
                        if(ClearTrail(door,next,bow))
                        {
                            BrushTrail(door,next,bow);
                            break;
                        }
                        hand=-hand;
                    }
                }
                doorways.Add((door,site.Tribe));
            }
        }

        private static Vector2 TrailPoint(Vector2 start,Vector2 end,Vector2 bend,float t) =>
            Vector2.LerpUnclamped(start,end,t)+bend*(4*t*(1-t));

        private bool ClearTrail(Vector2 start,Vector2 end,Vector2 bend)
        {
            int count=CeilToInt((end-start).magnitude*3);
            float previous=map.SurfaceHeight(start.x,start.y);
            for(int i=1;i<=count;i++)
            {
                var p=TrailPoint(start,end,bend,i/(float)count);
                if(map.Buildings.Contains(GridRoutes.Nearest(p.x,map.Size),GridRoutes.Nearest(p.y,map.Size)))return false;
                float level=map.SurfaceHeight(p.x,p.y);
                if(level<.029f || Abs(level-previous)>.258f)return false;
                previous=level;
            }
            return true;
        }

        private void BrushTrail(Vector2 start,Vector2 end,Vector2 bend)
        {
            int count=Max(1,CeilToInt(((end-start).magnitude+2*bend.magnitude)*5));
            for(int i=0;i<=count;i++)
            {
                var p=TrailPoint(start,end,bend,i/(float)count);
                float width=SamplesPerCell*(.594f+.063f*Sin((p.x+p.y)*1.17809725f));
                float x=p.x*SamplesPerCell-.5f,y=p.y*SamplesPerCell-.5f;
                int cx=RoundToInt(x),cy=RoundToInt(y);
                float inverse=1/(width*width);
                for(int v=cy-5;v<=cy+5;v++)
                for(int u=cx-5;u<=cx+5;u++)
                {
                    float r=((v-y)*(v-y)+(u-x)*(u-x))*inverse;
                    if(r>=1)continue;
                    int k=((GridRoutes.Wrap(v,FieldSize)*FieldSize+GridRoutes.Wrap(u,FieldSize))<<1)+1;
                    // Two darker grooves with a soft, broken central seam.
                    float rut=Clamp01(1-4*Abs(r-.17f));
                    int dirt=RoundToInt((1-r)*(144+68*rut));
                    if(dirt>coverBytes[k])coverBytes[k]=(byte)dirt;
                }
            }
        }
    }
}
