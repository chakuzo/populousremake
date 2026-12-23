using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Every physical piece belongs to a construction step. Removing a step
        // during a raid releases the very same timbers, stones and thatch panels.
        private int lowest,highest,family,style;
        private List<int> pieces;
        private Color32 dye, braid;
        private static readonly Color32 Cedar=C(0x86502f,211), Rosewood=C(0x512d21,211), Oak=C(0xb8783a,211),
            Brass=C(0xca8034,246), Gold=C(0xffc858,246), Clay=C(0xc78148,221),
            Granite=C(0x524d55,221), Cream=C(0xffe9b6), Straw=C(0xdf9e43,201), Rock=C(0x857565,221),
            Window=C(0xffb943,177), Soot=C(0x2c1c25);

        internal Mesh Lodge(int model,int tribe,int variant,int stage,List<int> chunks=null,bool whole=false)
        {
            CarveLodge(model,tribe,variant,stage,chunks,whole);
            if(chunks==null)FoundationOutline.Register(model,stage,points);
            return Build($"Painted village {tribe}/{model}/{variant} step {stage}");
        }

        internal static IReadOnlyList<Vector3> Structure(int model)
        {
            // No Mesh, renderer or collider is made for this canonical sample.
            var craft=new IslandCraft(model*19841+1021);
            craft.CarveLodge(model,0,0,4,null,true);
            return craft.points;
        }

        private void CarveLodge(int model,int tribe,int variant,int stage,List<int> chunks,bool whole)
        {
            workshop=true;
            lowest=chunks==null || whole ? 0 : stage;
            highest=stage;
            pieces=chunks;
            family=tribe; style=variant;
            dye=Clan(family); braid=ClanShadow(family);
            dye.a=braid.a=231;
            switch(model)
            {
                case 1: case 2: case 3: Home(model); break;
                case 4: Watch(); break;
                case 5: Temple(); break;
                case 6: Pavilion(); break;
                case 0: case 7: Hall(); break;
                case 8: FireCourt(); break;
                case 13: case 14: Slipway(model==14); break;
                case 15: case 16: Loft(model==16); break;
                case 17: Marker(); break;
                case 19: Cage(); break;
            }
            // The crossing's school and balloon workshops deliver to the
            // opposite side. Rotate the mesh and all of its loose fragments.
            if(model is 0 or 15 or 16) TransformPart(0,Vector3.zero,Quaternion.Euler(0,180,0),Vector3.one);
        }

        private void Part(int step,System.Action draw)
        {
            int start=Count,index=faces.Count,firstStrip=reedStrips?.Count??0;
            // Draw in a deterministic stream, including skipped sections, so
            // neither the roof seams nor the weathered planks jump between stages.
            draw();
            int added=Count-start;
            if (added<=0) return;
            if (step>=lowest && step<=highest)
            {
                pieces?.Add(added);
                if(assembly!=null)MovingPart(start,added,step);
                return;
            }
            points.RemoveRange(start,added);
            normals.RemoveRange(start,added);
            paint.RemoveRange(start,added);
            faces.RemoveRange(index,faces.Count-index);
            if(reedStrips!=null && reedStrips.Count>firstStrip)
                reedStrips.RemoveRange(firstStrip,reedStrips.Count-firstStrip);
        }

        private void Post(Vector3 a,Vector3 b,float width,Color32 ink,bool tie=true)
        {
            Beam(a,b,width,width*.86f,ink,7,.13f);
            if(!tie) return;
            var d=(b-a).normalized*width;
            Beam(b-d*1.57f,b-d*.74f,width*1.11f,width*1.07f,Brass,7);
            Beam(b-d*.73f,b-d*.54f,width*1.09f,width*1.04f,Cream,7);
        }

        private void Strut(Vector3 a,Vector3 b,float r,Color32 c)
        {
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Abs(axis.z)>.98f ? Up : North).normalized*r;
            Box((a+b)*.5f,x,Vector3.Cross(axis,x),(b-a)*.5f,c);
        }

        private void Stairs(Vector3 basePoint,float halfWidth,float height,int steps,float run)
        {
            for(int j=0;j<steps;j++)
            {
                float rise=height*(j+1)/steps;
                var p=basePoint+North*(j*run)+East*Rand(-.019f,.021f);
                Box(p+Up*(rise-.24f)*.5f,East*halfWidth,Up*(rise+.24f)*.5f,North*(run*.53f),Tone(Trunk,Rand(.86f,1.01f)));
                var x=East*(halfWidth+Rand(.008f,.039f));
                var row=p+Up*rise;
                Box(row,x,Up*.023f,North*(run*.573f),Tone(Rib,Rand(1.08f,1.272f)));
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var peg=row+x*(sign*.805f);
                    Beam(peg+Up*.018f,peg+Up*.028f,.018f,.017f,Char,6);
                }
            }
        }

        private void RoundBase(Vector3 p,float radius,int sides,float h=.32f)
        {
            Part(0,()=>Beam(p-Up*.44f,p+Up*(h-.04f),radius*.97f,radius*.92f,Slate,sides));
            for(int i=0;i<sides;i++) Part(0,()=>
            {
                float a=Tau*(i+.5f)/sides;
                var n=Around(a);var tangent=Around(a+PI*.5f);
                var pos=p+n*(radius*.895f)+Up*(h*.5f-.075f);
                Box(pos,tangent*(Sin(PI/sides)*radius*.98f),Up*(h*.50f+Rand(.036f,.094f)),n*(radius*.114f),
                    Tone(Rock,Rand(.72f,1.18f)));
            });
        }

        private void Standard(Vector3 foot,float h,float w)
        {
            Post(foot,foot+Up*h,.039f,Cedar);
            Beam(foot+Up*h,foot+Up*(h+.158f),.068f,0,Gold,6);
            var top=foot+Up*(h-.078f);
            // The gold lozenge and its border are sewn into the same cloth.
            // Coincident vertices carry identical wind weights on both sides
            // of every seam, even at the moving free end.
            const int panels=14;
            Vector3 Edge(float u,float row)
            {
                float point=Max(0,(u-.82f)/.18f);
                float notch=point*.138f*(1-Abs(row*2-1));
                return top+East*((u-notch)*w)+North*(.053f*Sin(u*5.72f))+
                    Up*(w*(.033f*Sin(u*5.7f)-(.54f-.06f*u)*row-.042f*u*u));
            }
            void Band(int j,float a,float b,float d,float e,Color32 colour)
            {
                if(a==b && d==e)return;
                int i=Count;
                float l=(float)j/panels,r=(float)(j+1)/panels;
                var p=Edge(l,a);var q=Edge(r,d);var u=Edge(r,e);var v=Edge(l,b);
                var n=Vector3.Cross(q-p,-Up).normalized;
                void Stitch(Vector3 x,int column,float row)
                {
                    var ink=Tone(colour,Lerp(1.16f,.79f,row));
                    ink.a=(byte)(140+column);
                    V(x,n,ink);
                }
                Stitch(p,j,a);Stitch(q,j+1,d);Stitch(u,j+1,e);Stitch(v,j,b);
                if(d!=e)Indices(i,i+1,i+2);
                if(a!=b)Indices(i,i+2,i+3);
            }
            float Diamond(int j)=>Max(0,1-Abs(j-6)*.25f)*.356f;
            for(int j=0;j<panels;j++)
            {
                float a=Diamond(j),b=Diamond(j+1);
                float c=Max(0,a-.158f),d=Max(0,b-.158f);
                Band(j,0,.064f,0,.064f,Gold);
                Band(j,.064f,.5f-a,.064f,.5f-b,dye);
                Band(j,.5f-a,.5f-c,.5f-b,.5f-d,Cream);
                Band(j,.5f-c,.5f+c,.5f-d,.5f+d,braid);
                Band(j,.5f+c,.5f+a,.5f+d,.5f+b,Gold);
                Band(j,.5f+a,.922f,.5f+b,.922f,dye);
                Band(j,.922f,1,.922f,1,Gold);
            }
        }

        private void Wattle(Vector3 a,Vector3 b,int stakes,float high)
        {
            Part(0,()=>
            {
                for(int i=0;i<=stakes;i++)
                {
                    var v=Vector3.Lerp(a,b,(float)i/stakes);
                    var head=v+Up*high*Rand(1.092f,1.403f);
                    Beam(v-Up*.088f,head,.025f,.018f,Trunk,5,.076f,false);
                    Beam(head,head+Up*.035f,.018f,.006f,Cord,5,.088f,false);
                }
                var normal=Vector3.Cross((b-a).normalized,Up);
                const int rows=7;
                for(int row=0;row<rows;row++)
                {
                    var t=Up*(high*(row+.2f)/rows);
                    for(int col=0;col<stakes;col++)
                    {
                        Vector3 Path(int i)=>Vector3.Lerp(a,b,(float)i/stakes)+t+
                            normal*((row+i)%2==0?.025f:-.025f)+Up*(.007f*Sin(1.78f*i+row));
                        var x=Path(col);var y=Path(col+1);
                        var lit=Tone(Cord,Rand(.87f,1.176f));
                        var thick=Up*(high*.092f);
                        Quad(x,y,y+thick,x+thick,Tone(Rib,.77f),lit);
                        Quad(x+thick,y+thick,y+thick+normal*.014f,x+thick+normal*.014f,lit);
                    }
                }
            });
        }
    }
}
