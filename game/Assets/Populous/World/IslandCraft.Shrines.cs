using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        internal static readonly Color32 Slate=C(0x424952), Stone=C(0x898783), Lime=C(0xe7d4b1),
            Desert=C(0xb5966e), Ochre=C(0xbf7943), Plate=C(0xf4bc5c), Reef=C(0x2c9c99), Spark=C(0x97ffe4,175);

        private void Block(Vector3 center,float x,float y,float z,float bevel,Color32 color)
        {
            Vector3 Edge(int i,int side)
            {
                Vector3 corner=new((i is 0 or 1 or 2 or 7?1:-1)*x,side*y,(i<4?1:-1)*z);
                if(i%4==1 || i%4==2) corner.x-=Mathf.Sign(corner.x)*bevel;
                else corner.z-=Mathf.Sign(corner.z)*bevel;
                return center+corner;
            }
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                var a=Edge(i,-1);var b=Edge(j,-1);
                var c=Edge(j,1);var d=Edge(i,1);
                var ink=Tone(color,Rand(.92f,1.03f));
                Quad(a,b,c,d,Tone(ink,.83f),ink);
                Tri(center+y*Up,c,d,Tone(ink,1.065f));
                Tri(center-y*Up,a,b,Tone(ink,.66f));
            }
        }
        // Hew the upright stones out of the same basalt as the coastal cliffs.
        // The shallow scallops on the cheeks are cut into the ring itself.
        private static float Chisel(float x,float power)=>Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),power);

        private void Hew(Vector3[,] rings,Color32[] colours,bool fracture,float wear=.035f)
        {
            int n=rings.GetLength(1),rows=rings.GetLength(0);
            Vector3 low=Vector3.zero,high=Vector3.zero;
            for(int i=0;i<n;i++){low+=rings[0,i];high+=rings[rows-1,i];}
            high/=n;low/=n;
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;
                Tri(low,rings[0,i],rings[0,next],colours[0]);
                for(int r=0;r<rows-1;r++)
                {
                    var a=rings[r,i];var b=rings[r,next];var c=rings[r+1,next];var d=rings[r+1,i];
                    float light=Rand(1-wear,1+wear);
                    Color32 bottom=Tone(colours[r],light),top=Tone(colours[r+1],light);
                    if(fracture && (r+i)%2==0)
                    {
                        Tri(a,d,b,bottom,top,bottom);
                        Tri(b,d,c,bottom,top,Tone(top,Rand(1-wear,1+wear)));
                    }
                    else Quad(b,a,d,c,bottom,top);
                }
                Tri(high,rings[rows-1,next],rings[rows-1,i],Tone(colours[rows-1],Rand(.93f,1.04f)));
            }
        }

        internal Mesh Sentinel(int team,int shape)
        {
            // Uneven crown, two nearly flat faces and a gently tapering base.
            const int n=12;
            float[] h={-.29f,.06f,.27f,.56f,.805f,.979f,1.037f};
            float[] w={.244f,.296f,.279f,.261f,.244f,.199f,.131f};
            float[] depth={.204f,.236f,.213f,.195f,.184f,.142f,.089f};
            float[] tone={.44f,.62f,.82f,.89f,.95f,1,1.16f};
            var rings=new Vector3[h.Length,n];
            var colours=new Color32[h.Length];
            var granite=C(0x716f72);
            for(int r=0;r<h.Length;r++)
            {
                colours[r]=Tone(granite,tone[r]);
                for(int i=0;i<n;i++)
                {
                    float a=(i+.5f)*Tau/n;
                    float x=Chisel(Mathf.Sin(a),.64f),z=Chisel(Mathf.Cos(a),.59f);
                    float outside=Mathf.Abs(x)>.56f?1:0;
                    float chip=Rand(-.023f,.021f)*outside+(r>=5?Rand(-.024f,.021f):0);
                    float drop=r>=5?x*(shape-1.5f)*.049f:0;
                    rings[r,i]=new Vector3(x*(w[r]+chip),h[r]+drop+chip,z*(depth[r]+chip));
                }
            }
            Hew(rings,colours,true,.062f);
            var cut=C(0x292832);
            var enamel=Tone(Clan(team),1.17f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var face=North*sign;
                var pin=Up*.712f+face*.181f;
                Beam(pin-face*.024f,pin+face*.007f,.119f,.115f,cut,13);
                Beam(pin+face*.006f,pin+face*.023f,.095f,.073f,C(0xb6a380),12);
                Beam(pin+face*.022f,pin+face*.029f,.073f,.061f,C(0xe7d8b4),12);
                Vector3 OnFace(float x,float y,float lift)=>
                    East*x+Up*y+face*(.192f+(.56f-y)*.066f-.073f*Mathf.Max(0,Mathf.Abs(x)-.064f)+lift);
                for(int k=0;k<2;k++)
                {
                    var shade=k==0?cut:enamel;
                    float lift=k==0?0:.004f;
                    float wide=k==0?.043f:.029f;
                    for(int i=-6;i<6;i++)
                    {
                        Vector3 Mark(int j,float offset)
                        {
                            float t=j/6f;
                            return OnFace(t*.18f,.416f+.107f*t*t+offset,lift);
                        }
                        Quad(Mark(i,-wide),Mark(i+1,-wide),Mark(i+1,wide),Mark(i,wide),shade);
                    }
                    for(int s=-1;s<=1;s+=2)
                    {
                        var p=OnFace(.101f*s,.327f,lift);
                        var q=OnFace(.17f*s,.26f,lift);
                        var e=OnFace(.142f*s,.121f,lift);
                        var right=East*(wide*.65f);
                        Tri(p,q-right,q+right,shade);
                        Tri(q-right,q+right,e,shade);
                    }
                }
            }
            for(int i=0;i<7;i++)
            {
                var offset=Around(i*2.39f)*Rand(.238f,.341f);
                Lump(offset,new Vector3(.101f,.049f,.092f)*Rand(.46f,1.16f),i%2==0?Slate:Stone,6,.2f);
            }
            Patina(0,-3,1.17f);
            for(int i=0;i<5;i++)Underbrush(Around(i*1.32f)*.287f,Rand(.089f,.193f),6);
            TransformPart(0,Vector3.zero,Quaternion.identity,new Vector3(1,.943f+shape*.031f,1));
            return Build("Sun court sentinel "+team+" / "+shape);
        }

        internal Mesh Idol()
        {
            var lava=C(0x776f65);
            var groove=C(0x302d31);
            var shadow=C(0x484347);
            var ocean=C(0x445f88);
            // Split flagstones over a buried foundation, including the lip below the chin.
            Block(new(0,-.091f,0),.688f,.222f,.596f,.14f,shadow);
            Block(new(0,.142f,0),.65f,.071f,.567f,.112f,C(0x8a8072));
            Beam(Up*.201f,Up*.357f,.461f,.414f,shadow,12);
            const int n=32;
            // From the countercut under the jaw up to the crown. Separate
            // dimensions for the face and rear allow deep-set eyes with
            // prominent cheekbones without pinching the back of the skull.
            float[] y={.292f,.358f,.494f,.604f,.711f,.803f,.87f,.963f,1.034f,1.127f,1.28f,1.434f,1.562f,1.63f,1.654f};
            float[] w={.286f,.37f,.429f,.448f,.455f,.481f,.484f,.476f,.477f,.483f,.476f,.439f,.367f,.232f,.119f};
            float[] front={.341f,.416f,.425f,.419f,.429f,.447f,.427f,.399f,.432f,.49f,.469f,.431f,.365f,.226f,.109f};
            float[] back={.316f,.36f,.412f,.439f,.458f,.471f,.486f,.49f,.49f,.478f,.452f,.408f,.347f,.219f,.111f};
            float[] tone={.54f,.8f,.85f,.88f,.91f,.98f,.94f,.63f,.52f,1,1.03f,1.04f,1.07f,1.08f,1.1f};
            var shell=new Vector3[y.Length,n];var colours=new Color32[y.Length];
            Vector3 Relief(int i,int r,float lift=0)
            {
                float a=i*Tau/n;
                float u=Chisel(Mathf.Sin(a),.756f);
                float z=Mathf.Cos(a);
                float arched=Mathf.Sin(Mathf.Abs(u)*Mathf.PI);
                float brow=r switch { 7=>.006f,8=>.064f,9=>.075f,10=>.021f,_=>0 };
                float ridge=r switch { 5=>.028f,6=>.026f,7=>-.027f,8=>-.025f,9=>.035f,_=>0 };
                float height=y[r]+(z>0?arched*brow:0);
                float depth=z>0?front[r]*Chisel(z,.6f)+ridge*arched:back[r]*Chisel(z,.9f);
                return new Vector3(u*w[r],height,depth+lift);
            }
            for(int r=0;r<y.Length;r++)
            {
                colours[r]=Tone(lava,tone[r]);
                for(int i=0;i<n;i++)
                {
                    var v=Relief(i,r);
                    if(v.z<.14f || r>11)v+=Around(i*2.67f+r*.19f)*Rand(.002f,.017f);
                    shell[r,i]=v;
                }
            }
            Hew(shell,colours,true);
            // Carved aquiline bridge, nostrils and tapering wings.
            float[] height={.665f,.706f,.764f,.912f,1.045f,1.114f};
            float[] breadth={.057f,.128f,.11f,.08f,.054f,.077f};
            float[] bridge={.502f,.595f,.59f,.533f,.493f,.47f};
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 Nose(int row,float t)=>new(side*breadth[row]*t,height[row],
                    Mathf.Lerp(bridge[row],.307f,Mathf.Pow(t,3)));
                for(int j=0;j<height.Length-1;j++)
                for(int k=0;k<3;k++)
                {
                    float a=k/3f,b=(k+1)/3f;
                    Quad(Nose(j,a),Nose(j,b),Nose(j+1,b),Nose(j+1,a),
                        j==0?shadow:Tone(lava,1.06f),Tone(lava,1.09f));
                }
                Lump(new(side*.093f,.714f,.475f),new(.081f,.053f,.078f),lava,9,.055f);
                Lump(new(side*.103f,.691f,.527f),new(.036f,.016f,.024f),groove,8,.018f);
                // Raised helix curled around the recessed concha.
                var ear=East*(side*.459f)+Up*.85f-North*.034f;
                Lump(ear,new(.099f,.228f,.147f),Tone(lava,.96f),12,.056f);
                Lump(ear+East*(side*.07f),new(.046f,.156f,.091f),groove,11,.019f);
                Vector3 Helix(float a)=>ear+East*(.098f*side)+Up*(.172f*Mathf.Sin(a))+
                    North*(.104f*Mathf.Cos(a)-.024f*Mathf.Sin(a));
                for(int i=0;i<15;i++)
                    Beam(Helix(i*Tau/16),Helix((i+1)*Tau/16),.031f,.032f,Tone(lava,1.071f),7,.05f,false);
                Beam(ear+East*(side*.114f)-Up*.098f,ear+East*(side*.124f)+Up*.054f+North*.021f,
                     .024f,.014f,Tone(lava,.94f),7);
                // Faded pigment crosses the brow and curls under each eye.
                for(int i=0;i<7;i++)
                {
                    Vector3 Arc(int j,int row,float t)=>Vector3.Lerp(Relief(j*side,row,.004f),Relief(j*side,row+1,.004f),t);
                    Quad(Arc(i,9,.02f),Arc(i+1,9,.02f),Arc(i+1,9,.39f),Arc(i,9,.39f),
                        Tone(ocean,.81f),Tone(ocean,1.085f));
                    if(i>=1)Quad(Arc(i,5,.58f),Arc(i+1,5,.58f),Arc(i+1,6,.13f),Arc(i,6,.13f),ocean);
                }
                // The aperture is a narrow slit at rest. The amber inside
                // catches the light as the worshippers begin to chant.
                Vector3 Lid(float t,float v)
                {
                    float s=Mathf.Sin(t*Mathf.PI);
                    return new Vector3(side*(.07f+.322f*t),.938f+.037f*t+v*.061f*s,
                        .425f+.052f*s-.126f*t*t-.016f*v*v);
                }
                for(int i=0;i<12;i++)
                {
                    float a=i/12f,b=(i+1)/12f;
                    void Band(float bottom,float top,Color32 k)
                    {
                        Quad(Lid(a,bottom),Lid(b,bottom),Lid(b,top),Lid(a,top),k);
                    }
                    Band(-1.12f,-.43f,shadow);Band(.43f,1.21f,Tone(lava,.98f));
                    int start=Count;
                    Band(-.43f,.43f,C(0x292428));
                    Patina(start,-4,1);
                }
            }
            Lump(new(0,.542f,.414f),new(.231f,.048f,.038f),groove,13,.028f);
            Lip(true);
            // A short procession of inlaid suns follows the curve of the forehead.
            for(int j=-2;j<=2;j++)
            {
                float x=j*.071f,u=Mathf.Abs(j);
                float size=j==0?.065f:.044f;
                var centre=new Vector3(x,1.317f-.045f*u,.477f+.009f*u-.0062f*u*u);
                var peak=Up*size-North*(size*.2f);var radius=(East-North*(.161f*j))*size*.54f;
                var gold=C(0xaf8c51);
                int first=Count;
                Quad(centre+peak,centre+radius,centre-peak,centre-radius,gold);
                Patina(first,-4,1);
            }
            // Hairline fissures follow the same planes as the original carving.
            void Crack(int i,int r,int side,float width)
            {
                var p=Relief(i,r,.006f);
                for(int step=0;step<4 && r>1;step++)
                {
                    if((step&1)==0)i+=side;
                    var q=Relief(i,--r,.006f);
                    Quad(p,p+East*width,q+East*width*.75f,q,groove);
                    width*=.72f;p=q;
                }
            }
            Crack(-2,13,-1,.015f);Crack(3,6,1,.012f);Crack(4,12,1,.011f);
            for(int i=0;i<14;i++)
            {
                var p=Around(i*2.39f)*Rand(.62f,.816f);
                Lump(p,new(.093f,.075f,.104f),i%2==0?Stone:Slate);
            }
            Patina(0,-3,.92f);
            for(int i=0;i<11;i++)Underbrush(Around(i*2.39f)*.68f,.155f,5);
            return Build("Sun oracle");
        }

        private void Lip(bool upper)
        {
            Vector3 L(float t,float v)
            {
                float k=1-t*t;
                float height=(upper?.058f:-.069f)*v*k;
                float bow=.551f-.026f*t*t+.012f*Mathf.Cos(t*3.4f*Mathf.PI)*k*(upper?v:0);
                float extend=.413f+.111f*k-.097f*v*v*k;
                return new Vector3(.238f*t,bow+height,extend);
            }
            for(int j=-9;j<9;j++)
            for(int r=0;r<4;r++)
            {
                float a=j/9f,b=(j+1)/9f;
                float lo=r*.25f,hi=lo+.25f;
                Quad(L(a,lo),L(b,lo),L(b,hi),L(a,hi),Tone(C(0x85786e),r==0?.74f:1));
            }
        }

        internal Mesh Jaw()
        {
            Lip(false);
            Lump(new(0,.414f,.399f),new(.242f,.092f,.065f),C(0x776f65),16,.042f);
            Patina(0,-3,.92f);
            TransformPart(0,-OracleHinge,Quaternion.identity,Vector3.one);
            return Build("Oracle jaw");
        }
        internal static readonly Vector3 OracleHinge=new(0,.538f,.317f);
    }
}
