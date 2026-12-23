using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private void FireStand(Vector3 fire)
        {
            var p=fire-Up*.969f;
            Part(1,()=>
            {
                Beam(p-Up*.134f,fire-Up*.165f,.143f,.082f,Trunk,9);
                for(int j=0;j<5;j++)
                {
                    var d=Radial(Tau*j/5+.38f);
                    Beam(p+d*.204f-Up*.032f,fire-Up*.246f+d*.044f,.032f,.022f,Rib,6);
                    Beam(p+Up*.362f+d*.13f,fire-Up*.138f-d*.133f,.027f,.021f,Trunk,6);
                    Beam(p+Up*.421f+d*.113f,fire-Up*.154f+d*.186f,.022f,.019f,Rib,5);
                }
                for(int k=0;k<3;k++)
                {
                    var a=p+Up*(.319f+k*.142f);
                    Binding(a,a+Up*.044f,.135f-.011f*k,Cord);
                }
            });
            Part(2,()=>
            {
                var copper=C(0x995033,246);
                Beam(fire-Up*.219f,fire-Up*.168f,.082f,.122f,Char,12);
                Beam(fire-Up*.169f,fire-Up*.069f,.117f,.232f,copper,16);
                Beam(fire-Up*.073f,fire,.23f,.279f,Trunk,16);
                Beam(fire-Up*.04f,fire,.292f,.287f,C(0xb57441,246),16);
                Beam(fire,fire+Up*.012f,.265f,.257f,Char,16);
                for(int j=0;j<10;j++)
                {
                    var d=Radial(j*Tau*.1f);
                    Beam(fire-Up*.14f+d*.149f,fire-Up*.016f+d*.273f,.014f,.016f,Amber,5);
                }
            });
            Part(4,()=>FireBowl(fire+Up*.012f,.193f,9));
        }

        // Domed red wood with a fork in the lower rim and three black bosses.
        private void FireShield(Vector3 centre,Vector3 face,Vector3 side)
        {
            Vector3 Edge(float a,float radius)
            {
                float split=SmoothStep(0,1,InverseLerp(.919f,.997f,-Cos(a)));
                var p=side*(Sin(a)*.338f)+Up*(Cos(a)*.374f+split*.144f);
                return centre+p*radius+face*(.131f-.099f*radius*radius);
            }
            const int panels=26;
            for(int k=0;k<panels;k++)
            {
                float a=k*Tau/panels,b=(k+1)*Tau/panels;
                var ink=Tone(C(0xed6647,231),Rand(.934f,1.07f));
                var l=Edge(a,1);var r=Edge(b,1);
                Quad(l-face*.061f,r-face*.061f,r,l,Char,Trunk);
                Quad(l,r,Edge(b,.901f),Edge(a,.901f),Char,Trunk);
                Quad(Edge(a,.904f),Edge(b,.904f),Edge(b,.43f),Edge(a,.43f),Tone(ink,.82f),ink);
                Tri(Edge(a,.43f),Edge(b,.43f),centre+face*.131f,ink);
                if(k%2==0)
                {
                    var stud=Edge(a,.832f);
                    Beam(stud,stud+face*.022f,.015f,.01f,C(0xc99965,246),6);
                }
            }
            for(int j=-1;j<=1;j++)
            {
                var p=centre+face*(j==0?.118f:.076f)+side*(.224f*j);
                float r=j==0?.086f:.042f;
                Beam(p,p+face*.028f,r,r*.911f,Char,12);
                Beam(p+face*.027f,p+face*.078f,r*.786f,r*.384f,j==0?C(0x90644e,246):Trunk,9);
                Beam(p+face*.077f,p+face*.082f,r*.342f,r*.329f,Amber,7);
            }
            var jewel=centre+Up*.224f+face*.094f;
            Beam(jewel,jewel+face*.036f,.037f,.032f,Trunk,8);
        }

        // A dancer reaching up over two rising flames. Taper the strokes to
        // the tip and repeat the same motif on the stones beside the yard.
        private void FireSign(Vector3 p,Vector3 x,Vector3 y,float w,float h)
        {
            Vector3 Map(float u,float v)=>p+x*(u*w)+y*(v*h);
            void Stroke(float u,float v,float a,float b,float r,float tip)
            {
                float angle=Atan2(v-b,u-a);
                float t=Sin(angle),s=-Cos(angle);
                Quad(Map(u-t*r,v-s*r),Map(u+t*r,v+s*r),Map(a+t*tip,b+s*tip),Map(a-t*tip,b-s*tip),dye);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                int s=sign;
                Stroke(.035f*s,.22f,s*.574f,.488f,.137f,.089f);
                Stroke(s*.551f,.451f,s*.739f,.824f,.099f,.031f);
                Stroke(s*.706f,.781f,s*.911f,.471f,.058f,.093f);
                Stroke(s*.911f,.524f,s*.864f,.274f,.099f,.019f);
                Stroke(s*.089f,-.285f,s*.448f,.076f,.141f,.106f);
                Stroke(s*.413f,.068f,s*.732f,-.024f,.114f,.093f);
                Stroke(s*.708f,.022f,s*.851f,-.578f,.106f,.031f);
                Stroke(s*.052f,-.468f,s*.523f,-.327f,.119f,.067f);
                Stroke(s*.516f,-.302f,s*.327f,-.788f,.082f,.084f);
                Stroke(s*.351f,-.742f,s*.148f,-.966f,.087f,.037f);
            }
            Stroke(.014f,.757f,0,-.492f,.103f,.096f);
            Quad(Map(-.149f,.652f),Map(0,.949f),Map(.181f,.659f),Map(.02f,.472f),dye);
        }
    }
}
