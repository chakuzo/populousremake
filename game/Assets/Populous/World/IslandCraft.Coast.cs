using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Local forward points out through the entrance. The site applies the
        // quarter-turn once, to this mesh and its detached pieces together.
        private static Vector3 Radial(float angle) => new(Sin(angle),0,-Cos(angle));
        private static Vector3 Across(Vector3 d) => new(-d.z,0,d.x);
        private static readonly Color32 Earth=C(0xb69a7d,221), Plaster=C(0xd5bc98,221),
            Trunk=C(0x635041,211), Rib=C(0x916947,211), Rush=C(0xc0a277,201),
            Cord=C(0xaa9068,211), Char=C(0x322920,211), Inside=C(0x241a15), Amber=C(0xe8b95c,246);

        // A course is an annular shell, so windows, boathouse slips and
        // balconies can open through it. Both ends may shift for a bent trunk.
        private void Course(Vector3 foot,Vector3 head,float radius,float topRadius,
            int sides,Color32 ink,float gap=0,float variation=.05f,float light=1)
        {
            var first=Radial(gap);
            var previous=first;
            for(int j=1;j<=sides;j++)
            {
                var next=j==sides && gap==0 ? first : Radial(gap+(Tau-2*gap)*j/sides);
                var tint=Tone(ink,Rand(1-variation,1+variation));
                Quad(foot+next*radius,foot+previous*radius,head+previous*topRadius,head+next*topRadius,
                     Tone(tint,.87f),Tone(tint,light));
                previous=next;
            }
        }

        private void Ferrule(Vector3 p,Vector3 d,float r,Color32 ink,int sides=10)
        {
            var up=Abs(d.y)<.91f ? Up : East;
            var right=Vector3.Cross(d,up).normalized;
            up=Vector3.Cross(right,d);
            for(int j=0;j<sides;j++)
            {
                float a=Tau*j/sides,b=Tau*(j+1)/sides;
                var u=Cos(a)*right+Sin(a)*up;var v=Cos(b)*right+Sin(b)*up;
                Quad(p+u*r,p+v*r,p+v*r*.77f,p+u*r*.77f,Tone(ink,.77f),ink);
            }
        }

        private void Oculus(Vector3 p,Vector3 face,float r,bool cross=false)
        {
            var q=p+face*.012f;
            Beam(q-face*.06f,q,r,r,Inside,12);
            Ferrule(q+face*.005f,face,r*1.13f,Trunk,12);
            if(!cross)return;
            var side=Across(face);
            Beam(q-side*r,q+side*r,.012f,.012f,Rib,4);
            Beam(q-Up*r,q+Up*r,.012f,.012f,Rib,4);
        }

        // This is paint on a curved wall. Each wave is laid along that wall
        // so the sign reads in profile as well as from the front.
        private void Roundel(Vector3 p,float radius,float angle,float size,int kind)
        {
            Vector3 Map(float x,float y)
            {
                float r=radius+.019f-.065f*y*size;
                return p+Radial(angle+x*size/radius)*r+Up*(y*size);
            }
            void Line(float a,float b,float x,float y,float w)
            {
                float d=Max(.001f,Sqrt((x-a)*(x-a)+(y-b)*(y-b)));
                float dx=(b-y)*w/d,dy=(x-a)*w/d;
                Quad(Map(a+dx,b+dy),Map(a-dx,b-dy),Map(x-dx,y-dy),Map(x+dx,y+dy),dye);
            }
            if(kind==0)
            {
                for(int j=-1;j<=1;j+=2)
                {
                    Line(-.87f,j*.12f,0,j*.79f,.113f);Line(.87f,j*.12f,0,j*.79f,.113f);
                }
                Line(-.4f,0,.4f,0,.084f);
            }
            else
            {
                for(int i=0;i<16;i++)
                {
                    float a=i*.53f,b=a+.53f;
                    float r=.145f+i*.043f;
                    Line(r*Cos(a),r*Sin(a),(r+.043f)*Cos(b),(r+.043f)*Sin(b),.105f);
                }
                Line(-.81f,-.87f,.76f,-.87f,.081f);
            }
        }

        private void Ewer(Vector3 p,float s,Color32 color)
        {
            Beam(p,p+Up*(s*.69f),s*.45f,s,color,9);
            Beam(p+Up*(s*.69f),p+Up*(s*1.47f),s,s*.54f,color,9);
            Beam(p+Up*(s*1.461f),p+Up*(s*1.68f),s*.46f,s*.58f,Tone(color,.83f),9);
            Beam(p+Up*(s*1.68f),p+Up*(s*1.69f),s*.425f,s*.443f,Inside,9);
        }

        private void Lintel(Vector3 origin,float w,float height,float reach)
        {
            for(int sign=-1;sign<=1;sign+=2)
            {
                var p=origin+East*(sign*w);
                Beam(p-Up*.07f,p+Up*height+East*(sign*.018f),.051f,.039f,Trunk,7);
                var top=p+Up*height;
                Beam(top-Up*.079f,top-Up*.027f,.056f,.058f,Cord,7);
                Strut(top-Up*.148f,top-East*sign*.15f,.02f,Rib);
            }
            Vector3 edge=origin+Up*height;
            Strut(edge-East*(w+.088f),edge+East*(w+.088f),.045f,Rib);
            if(reach<=0)return;
            Vector3 a=edge+Up*.167f+North*.101f,b=edge-North*reach;
            for(int i=0;i<9;i++)
            {
                float x=Lerp(-w-.1f,w+.1f,i/9f);
                var d=East*x;var q=East*((2*w+.2f)/9+.006f);
                Quad(b+d,b+d+q,a+d+q,a+d,Tone(Rush,Rand(.82f,1.12f)),Tone(Rush,.86f));
                Quad(b+d-Up*.044f,b+d+q-Up*.044f,b+d+q,b+d,Tone(Rush,.65f));
            }
        }

        private void RoundRoom(Vector3 p,float r,float h,float halfEntry,Color32 wall,int sides=20)
        {
            float gap=Asin(halfEntry/r);
            float lip=Cos(gap)*r;
            Part(0,()=>Beam(p-Up*.425f,p+Up*.082f,r*1.018f,r*1.017f,Tone(Earth,.62f),sides));
            Part(1,()=>Course(p+Up*.065f,p+Up*(h*.44f),r,r*.992f,sides,wall,gap));
            Part(2,()=>Course(p+Up*(h*.44f),p+Up*h,r*.992f,r*.951f,sides,wall,gap,.048f,.88f));
            for(int i=0;i<=8;i++)
            {
                var d=Radial(Lerp(gap,Tau-gap,i/8f));
                Part(1,()=>Beam(p+d*r*.98f,p+d*r*.966f+Up*(h+.043f),.045f,.031f,Trunk,6,.1f,false));
            }
            Part(2,()=>
            {
                Box(p+Up*h*.51f-North*(lip*.47f),East*(halfEntry+.139f),Up*h*.5f,North*.042f,Inside);
                for(int j=-1;j<=1;j+=2)
                {
                    var c=p+East*(halfEntry+.026f)*j+Up*h*.5f-North*lip*.72f;
                    Box(c,East*.041f,Up*h*.50f,North*lip*.268f,Tone(Trunk,.65f));
                }
                Lintel(p-North*lip+Up*.067f,halfEntry,h-.122f,Min(.25f,r*.19f));
            });
        }
    }
}
