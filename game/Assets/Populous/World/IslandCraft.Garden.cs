using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        static readonly Color32 Bark=C(0x613b2c), BarkLight=C(0x915938), Root=C(0x44302a);
        // Fold a painted leaf spray along a curved spine. UVs stay anchored
        // when the outer half of the blade moves in the wind. No billboards.
        private List<Vector4> foliage;

        private void Leaves(Vector3 root,Vector3 axis,float radius,float arc,int tile,
            float value,float gold=0,float tilt=0,int sections=2)
        {
            foliage??=new List<Vector4>(512);
            while(foliage.Count<Count)foliage.Add(default);
            var side=Vector3.Cross(axis,Up).normalized;
            var north=Vector3.Cross(side,axis).normalized;
            if(north.y<0)north=-north;
            float u=tile%2==0?.008f:.502f;
            float v=tile<=1?.542f:.041f;
            float height=tile<=1?.448f:.493f;
            float width=tile%2==0?.479f:.491f;
            float bend=tile==2?.44f:.26f;
            for(int i=0;i<=sections;i++)
            {
                float t=i/(float)sections;
                Vector3 centre=root+axis*t+Up*(4*arc*t*(1-t));
                var tangent=axis+Up*(4*arc*(1-2*t));
                var normal=Vector3.Cross(side,tangent).normalized;
                if(normal.y<0)normal=-normal;
                for(int j=-1;j<=1;j++)
                {
                    float f=j==0?0:1;
                    Vector3 pt=centre+side*(radius*j)+north*(radius*(tilt*j-bend*f));
                    Vector3 n=(north*.29f+normal*.69f+side*(.39f*j)+Up*.21f).normalized;
                    Color32 c=Tone(C(0xf3faff),value*(.64f+.47f*t-.083f*f));
                    c.a=(byte)Mathf.Lerp(129,28,t);
                    int next=Count;
                    V(pt,n,c);
                    foliage.Add(new Vector4(u+width*.5f*(1+j),v+height*t,5+gold,0));
                    if(i==0 || j==-1)continue;
                    Indices(next-4,next-3,next);
                    Indices(next-4,next,next-1);
                }
            }
        }

        // Mark only the solid faces in a mixed mesh. A hard bevel always has
        // its own vertices, so stone and bark can share a sheet with foliage
        // without interpolating across the edges of the leaves.
        private void Patina(int first,int kind,float frequency)
        {
            foliage??=new List<Vector4>(512);
            while(foliage.Count<Count)foliage.Add(default);
            for(int i=first;i<Count;i++)
            {
                if(foliage[i].z!=0 || paint[i].a<200)continue;
                Vector3 n=normals[i],p=points[i];
                bool end=Mathf.Abs(n.y)>.72f;
                float s=!end && Mathf.Abs(n.x)>Mathf.Abs(n.z)?p.z:p.x;
                float t=end?p.z:p.y;
                if(kind==2)t*=.56f;
                float dark=kind==2?.57f*Mathf.Clamp01(1-p.y):0;
                foliage[i]=new Vector4(s*frequency+.21f,t*frequency+.38f,kind,dark);
            }
        }

        private void FinishLeaves(Mesh target)
        {
            if(foliage==null || foliage.Count==0)return;
            while(foliage.Count<Count)foliage.Add(default);
            target.SetUVs(0,foliage);
        }

        private void Palm(Vector3 baseAt,float size,int crown)
        {
            var lean=Around(Rand(0,Tau))*(Rand(.12f,.29f)*size);
            Vector3 Stem(float t)=>baseAt+(Up*(1.26f*size)+lean*(1.66f-.66f*t))*t;
            for(int i=0;i<10;i++)
            {
                float t=i*.1f,r=size*(.093f-.047f*t+.05f*Mathf.Pow(1-t,7));
                Beam(Stem(t-.009f),Stem(t+.102f),r*.84f,r,i%2==0?BarkLight:C(0x875438),8,.085f,false);
                Beam(Stem(t+.089f),Stem(t+.103f),r*1.02f,r*.99f,C(0xc58c55),8,.1f,false);
            }
            Vector3 palm=Stem(1);
            for(int i=0;i<14;i++)
            {
                var u=Around(2.39996f*i);
                float elevation=-.37f+.062f*i;
                float span=Rand(.58f,.81f)-.081f*Mathf.Max(0,i-8);
                float colour=i<5?.69f:i<10?.86f:1.02f;
                var start=palm-Up*.05f*size;
                Vector3 axis=(u*span+Up*elevation)*size;
                Leaves(start,axis,Rand(.128f,.173f)*size,Rand(.143f,.208f)*size,2,
                    colour*Rand(.94f,1.04f),0,Rand(-.24f,.29f),6);
            }
            for(int i=0;i<5;i++)
            {
                var bulb=palm+Around(i*1.27f)*.094f*size-Up*Rand(.055f,.168f)*size;
                Lump(bulb,new Vector3(.061f,.081f,.061f)*size,i==crown?C(0xffbe3c):C(0xb05a1b),5,.1f);
            }
        }
        private void Bough(Vector3 center,float size,int variety)
        {
            var top=variety==5?C(0xe18632):variety==3?C(0x76a643):C(0x76ab3e);
            var low=variety==5?C(0x923832):C(0x237452);
            Vector3 cap=center+(Up*.89f+Around(Rand(0,Tau))*.093f)*size;
            Beam(center-Up*.10f,cap,.112f*size,.049f*size,Bark,9);
            int clusters=variety==4?4:7;
            for(int i=0;i<clusters;i++)
            {
                float h=i/(clusters-1f);
                var radial=Around(i*2.4f+.75f);
                var mid=Vector3.Lerp(center,cap,.46f+.43f*h);
                var tip=cap+(radial*((1-h)*.33f+Rand(.055f,.185f))+Up*(.017f+h*.38f))*size;
                var joint=Vector3.Lerp(mid,tip,.56f)-Up*.07f*size;
                Beam(mid,joint,.062f*size,.042f*size,Bark,6);
                Beam(joint,tip,.046f*size,.017f*size,BarkLight,6);
                float r=(.324f-.08f*h+Rand(-.046f,.064f))*size;
                var leaves=Color32.Lerp(low,top,h*.8f+Rand(.02f,.24f));leaves.a=109;
                // The dark heart stops sunlit holes. Surround it with stems
                // facing out and up so the canopy has depth at any orbit angle.
                Lump(tip,new Vector3(.63f*r,.56f*r,.63f*r),Tone(leaves,.59f),7,.146f);
                float gold=variety==5?1:0;
                float value=Rand(.62f,.79f)+.23f*h;
                float phase=Rand(0,Tau);
                for(int k=0;k<6;k++)
                {
                    var dir=Around(k*(Tau/6)+phase);
                    var stem=tip+dir*.34f*r-Up*.53f*r;
                    var axis=dir*Rand(.54f,.82f)*r+Up*Rand(.88f,1.52f)*r;
                    Leaves(stem,axis,Rand(.54f,.86f)*r,Rand(.085f,.23f)*r,
                        (k+i)%4==0?1:0,value,gold,Rand(-.32f,.32f));
                }
                for(int k=0;k<3;k++)
                {
                    var dir=Around(k*2.094f+phase*.67f);
                    Leaves(tip+Up*.55f*r-dir*.51f*r,dir*1.69f*r-Up*Rand(.015f,.45f)*r,
                        .731f*r,.301f*r,k==1?1:0,value*1.23f,gold,.19f);
                }
                // The lower fans point down and catch the skylight under
                // the crown when the player lowers the camera.
                for(int k=0;k<(i<3 ? 5:2);k++)
                {
                    var dir=Around(k*2.4f-phase);
                    Leaves(tip+Up*.018f*r-dir*.27f*r,dir*1.31f*r-Up*.76f*r,
                        .59f*r,.13f*r,k%2,.71f*value,gold,-.23f);
                }
                if(i%2==0)
                    for(int b=0;b<3;b++)Lump(tip+radial*r*.83f+Around(b*2)*.045f-Up*r*.45f,
                        Vector3.one*.031f*size,variety==5?C(0xffdd6a):C(0xf49632),5,.13f);
            }
        }
        internal Mesh Tree(int species,int variation)
        {
            float size=Rand(.92f,1.18f);
            if(species==1 || species==4)Palm(Vector3.zero,size,species);
            else Bough(Vector3.zero,size,species);
            for(int i=0;i<5;i++)
            {
                var u=Around(i*Tau/5f);
                Beam(Up*.21f*size,u*Rand(.17f,.28f)*size-Up*.057f,.073f*size,.026f*size,Root,6);
            }
            Patina(0,2,2.5f);
            Underbrush(Vector3.zero,.26f*size,9);
            return Build($"Island canopy {species}.{variation}");
        }

        internal void Underbrush(Vector3 root,float size,int blades)
        {
            float angle=Rand(0,Tau);
            bool flowers=Rand()>.51f;
            int n=blades>=8 ? 5 : 3;
            for(int i=0;i<n;i++)
            {
                var dir=Around(angle+i*(Tau/n));
                var axis=dir*Rand(.43f,1.01f)+Up*Rand(.25f,.85f);
                Leaves(root-dir*.19f*size,axis*size,Rand(.34f,.62f)*size,
                    Rand(.14f,.24f)*size,flowers && i<2?3:0,Rand(.67f,1.07f),0,Rand(-.25f,.25f));
            }
        }
    }
}
