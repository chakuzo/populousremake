using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        // Positive codes are buildings. Negative codes are vegetation, the
        // head, and the stone circle. The view supplies the true transforms,
        // including trees sunk by spells and the moving pillars at the start.
        private readonly List<(Transform root,int model)> footings=new();

        internal void GroundMarks(List<Vector4> marks,IslandSimulation sim)
        {
            void Add(float x,float z,int model,float scale,float angle,int stage=4)
            {
                if (scale<=0)return;
                float radius=model switch
                {
                    -9=>.552f,-12=>.346f,<0=>.221f*scale,
                    1 or 2 or 3=>.768f+model*.131f,
                    4=>.576f,5=>1.39f,6=>.847f,
                    0 or 7 or 8=>1.178f,13 or 14=>1.494f,
                    15 or 16=>1.253f,17=>.278f,18=>1.442f,19=>1.16f,
                    _=>.72f
                };
                // Snap wrapped centres to a small fraction of a texel so a pan
                // across the seam does not invalidate the texture.
                float Wrap(float v)=>Repeat(Round(v*64)/64,WorldMap.Width);
                float a=Wrap(x),b=Wrap(z);
                int key=FoundationOutline.Key(model,stage);
                if(model>=0 && FoundationOutline.Get(key)!=null)
                    marks.Add(new Vector4(a,b,angle,key));
                else marks.Add(new Vector4(a,b,radius,model<0?-1:1));
                if (model>=0 && model!=17 && model!=19)
                {
                    float d=radius+.434f;
                    float u=Sin(angle*Deg2Rad),v=Cos(angle*Deg2Rad);
                    if(model is 0 or 15 or 16 or 18)d=-d;
                    marks.Add(new Vector4(Wrap(a-u*d),Wrap(b-v*d),.438f,0));
                }
                if(model is <0 and >=-6)
                    marks.Add(new Vector4(a,b,scale*.814f,-2));
            }
            foreach(var (root,model) in footings)
            {
                if(!root.gameObject.activeSelf)continue;
                var p=root.position;
                float scale=model<0 ? Round(root.localScale.x*8)/8:1;
                Add(p.x,p.z,model,scale,model>0?Round(root.eulerAngles.y/45)*45:0);
            }
            foreach(var v in sim.Dwellings)
            {
                if(v.Stage<0)continue;
                float d=v.Model==6?.5f:0;
                Add(v.Construction.X+d,v.Construction.Z+d,v.Model,1,90*v.Construction.Orientation,v.Stage);
            }
            if(!sim.IsFourTribeMatch)
                foreach(var hut in sim.TrainingHuts)
                    if(hut.Stage>=0) Add(hut.X,hut.Z,0,1,90*hut.Orientation,hut.Stage);
        }
    }

    public sealed partial class WorldLandscape
    {
        private const int SamplesPerCell=8;
        private static int FieldSize=>SamplesPerCell*WorldMap.Width;
        private readonly List<Vector4> marks=new(),previousMarks=new();
        private Texture2D coverField;
        private byte[] coverBytes;
        private int lastMarkTurn=-100;

        // A mark is snapped to eighths of a texel. Cache the small footprint
        // at its exact sub-pixel alignment, including the rounded edge values.
        // Felling one tree then only needs a series of byte maxima. Do not
        // approximate the edge or discard a second roof's overlapping shade.
        private readonly Dictionary<Vector4,Imprint[]> brushes=new();
        private readonly struct Imprint
        {
            internal readonly short X,Y;
            internal readonly byte Shade,Soil;
            internal Imprint(int x,int y,int shade,int soil)
            {
                X=(short)x; Y=(short)y;
                Shade=(byte)shade; Soil=(byte)soil;
            }
        }

        private Imprint[] Brush(Vector4 key)
        {
            if(brushes.TryGetValue(key,out var brush))return brush;
            bool track=key.w==0,canopy=key.w==-2;
            var outline=key.w>1?FoundationOutline.Get((int)key.w):null;
            float r=(outline?.Reach??key.z)*SamplesPerCell;
            float cosine=Cos(key.z*Deg2Rad)/SamplesPerCell,sine=Sin(key.z*Deg2Rad)/SamplesPerCell;
            int half=CeilToInt(r+7);
            var values=new List<Imprint>((half*2+1)*(half*2+1));
            for(int y=-half;y<=half;y++)
            {
                float dy=y-key.y;
                for(int x=-half;x<=half;x++)
                {
                    float dx=x-key.x;
                    float edge=outline==null?(Sqrt(dx*dx+dy*dy)-r)/SamplesPerCell:
                        outline.Distance(dx*cosine-dy*sine,dx*sine+dy*cosine);
                    if(edge>.82f)continue;
                    int shade=0;
                    if(!track)
                    {
                        float v=canopy ? .32f*Clamp01((.38f-edge)/1.06f):
                            .79f*Clamp01((.392f-edge)/.535f)+.208f*Clamp01((.84f-edge)/.97f);
                        if(outline!=null)
                        {
                            float strength=outline.Strength;
                            v=Clamp01((.23f+strength*.22f-edge)/.545f)*strength;
                        }
                        shade=RoundToInt(v*v*255);
                        if(canopy)shade*=3;
                    }
                    int dirt=key.w>=0?RoundToInt(250*Clamp01((.73f-edge)*1.06f)):0;
                    if(shade+dirt>0)values.Add(new Imprint(x,y,shade,dirt));
                }
            }
            return brushes[key]=values.ToArray();
        }

        // R is soft contact shade, G is worn soil at a wall or doorstep.
        // Both channels repeat at the same seam as the landscape.
        private void PaintFootings(IslandSimulation sim)
        {
            if(sim.TickNumber>=lastMarkTurn && sim.TickNumber-lastMarkTurn<3)return;
            lastMarkTurn=sim.TickNumber;
            marks.Clear();
            scenery.GroundMarks(marks,sim);
            if(coverField && marks.Count==previousMarks.Count && (!sim.IsFourTribeMatch || pathHeights==map.HeightRevision))
            {
                int count=0;
                while(count<marks.Count && marks[count]==previousMarks[count])count++;
                if(count==marks.Count)return;
            }
            if(!coverField)
            {
                coverField=new Texture2D(FieldSize,FieldSize,TextureFormat.RG16,false,true)
                {
                    name="Foundation shade and swept earth",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat
                };
                terrain.SetTexture("_Footings",coverField);
                resources.Add(coverField);
                coverBytes=new byte[FieldSize*FieldSize*2];
            }
            previousMarks.Clear();
            previousMarks.AddRange(marks);
            System.Array.Clear(coverBytes,0,coverBytes.Length);
            foreach(var m in marks)
            {
                float u=m.x*SamplesPerCell-.5f,v=m.y*SamplesPerCell-.5f;
                int cx=RoundToInt(u),cy=RoundToInt(v);
                var ink=Brush(new Vector4(u-cx,v-cy,m.z,m.w));
                foreach(var pt in ink)
                {
                    int i=(GridRoutes.Wrap(cy+pt.Y,FieldSize)*FieldSize+GridRoutes.Wrap(cx+pt.X,FieldSize))<<1;
                    if(pt.Shade>coverBytes[i])coverBytes[i]=pt.Shade;
                    if(pt.Soil>coverBytes[i+1])coverBytes[i+1]=pt.Soil;
                }
            }
            PaintPaths(sim);
            coverField.LoadRawTextureData(coverBytes);
            coverField.Apply(false,false);
        }
    }
}
