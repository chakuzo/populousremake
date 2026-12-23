using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TrialIsland
    {
        private void Stone(Vector3 centre,float size,float height,uint stone=0x49505a,uint cap=0x728049)
        {
            const int sides=7;
            var shape=new Vector3[sides];
            float elongation=Pick(.61f,1.35f);
            float yaw=Pick(-12,16);
            for (int i=0;i<sides;i++)
            {
                var p=Radial(i*360f/sides+Pick(-10,10)+yaw,size*Pick(.82f,1.14f));
                p.z*=elongation;
                p.y=height*Pick(-.08f,.09f);
                shape[i]=p;
            }
            var wind=Radial(Pick(0,360),.15f*size);
            for (int i=0;i<sides;i++)
            {
                var a=shape[i]; var b=shape[(i+1)%sides];
                Vector3 A(Vector3 p) => centre+p*1.05f+Vector3.down*height*.27f;
                Vector3 B(Vector3 p) => centre+p+wind+Vector3.up*height*.65f;
                Vector3 C(Vector3 p) => centre+p*.77f+wind*1.13f+Vector3.up*height*.90f;
                Panel(A(a),A(b),B(b),B(a),Paint(stone,Pick(.67f,1.06f)));
                Panel(B(a),B(b),C(b),C(a),Paint(stone,Pick(.95f,1.21f)));
                Tri(C(a),C(b),centre+Vector3.up*height+wind,Paint(cap,Pick(.91f,1.08f)));
            }
        }

        private void Column(Vector3 foot,Vector3 top,float bottomRadius,float topRadius,int steps,float yaw,uint colour)
        {
            for (int i=0;i<steps;i++)
            {
                var a=Radial(yaw+i*360f/steps);
                var b=Radial(yaw+(i+1)*360f/steps);
                var p=top+a*topRadius;
                var q=top+b*topRadius;
                Panel(foot+a*bottomRadius,foot+b*bottomRadius,q,p,Paint(colour,Pick(.83f,1.13f)));
                if (topRadius>0) Tri(top,p,q,Paint(colour,1.16f));
            }
        }

        private void Frond(Vector3 start,float yaw,float length,float width,float lift,float droop,uint tint,int sections)
        {
            var across=Radial(yaw+90);
            var along=Radial(yaw);
            Vector3 Stem(float t) => start+along*(t*length)+Vector3.up*(t*lift-t*t*droop);
            float shade=Pick(.77f,1.11f);
            for (int j=0;j<sections;j++)
            {
                float t=(float)j/sections,u=(float)(j+1)/sections;
                float w=width*Mathf.Sin(Mathf.PI*t);
                float v=width*Mathf.Sin(Mathf.PI*u);
                byte alpha=(byte)((1-t)*97);
                for (int s=-1;s<=1;s+=2)
                {
                    Vector3 edge=across*s-Vector3.up*.38f+along*.31f;
                    var a=Stem(t); var b=Stem(u);
                    var left=a+edge*w;
                    var right=b+edge*v;
                    Color32 col=Paint(tint,shade*(.83f+.26f*u+.07f*s),alpha);
                    if (sections>4)
                    {
                        var notch=Vector3.Lerp(left,right,.7f)-along*length*.061f;
                        Tri(a,left,notch,col);
                        Tri(a,notch,b,col);
                        Tri(b,notch,right,Paint(tint,shade*.76f,alpha));
                    }
                    else Panel(a,left,right,b,col);
                }
            }
        }

        private void Palm(Vector3 basePoint,float h,float bearing)
        {
            Vector3 Trunk(float t) => basePoint+Radial(bearing,h*.23f*Mathf.Sin(t*1.88f),t*h);
            for (int i=0;i<12;i++)
            {
                float w=(.047f-.018f*i/12)*h;
                var a=Trunk(i/12f);
                var b=Trunk((i+1)/12f);
                Column(a,b,w*.92f,w,7,19,i%3==0 ? 0x775038u : 0x624433u);
            }
            var crown=Trunk(1);
            for (int i=0;i<14;i++)
            {
                bool high=i>=8;
                Frond(crown-Vector3.up*.055f,bearing+i*137.51f,h*Pick(.39f,.60f),h*.073f,
                      h*(high ? .53f : .224f),h*Pick(.41f,.56f),
                      high ? 0x73962fu : i%2==0 ? 0x326644u : 0x235145u,7);
            }
            for (int i=0;i<3;i++)
                Stone(crown+Radial(120*i,h*.029f,-h*.068f),h*.038f,h*.063f,0x725027,0x977431);
        }

        private void Brush(Vector3 basePoint,float scale,int count)
        {
            float angle=Pick(0,360);
            for (int i=0;i<count;i++)
            {
                var tint=i%3==0 ? 0x96ad3fu : i%3==1 ? 0x456f34u : 0x729833u;
                Frond(basePoint,angle+i*137.51f,scale*Pick(.34f,.85f),.125f*scale,
                      scale*Pick(1.21f,1.8f),.915f*scale,tint,3);
            }
            if (scale<.36f || dice.NextDouble()>.35f) return;
            for (int i=0;i<4;i++)
            {
                Vector3 p=basePoint+Radial(i*137,scale*.19f,scale*.45f);
                for (int j=0;j<4;j++)
                    Frond(p,j*90+angle,.132f*scale,.045f*scale,.32f*scale,.13f*scale,
                          j%2==0 ? 0xffac30u : 0xe65820u,2);
            }
        }

        private void Beacon(float bearing)
        {
            var foot=Radial(bearing,9.92f,-.22f);
            Vector3 P(float h) => foot+Vector3.up*h;
            Column(foot,P(.39f),.58f,.44f,6,bearing,0x46434a);
            Column(P(.39f),P(.49f),.45f,.41f,6,bearing,0x97662b);
            Column(P(.49f),P(1.44f),.356f,.26f,6,bearing,0x393844);
            Column(P(1.44f),P(1.72f),.27f,.50f,6,bearing,0x655244);
            Column(P(1.72f),P(1.81f),.52f,.51f,6,bearing,0xb67e32);
            Column(P(1.81f),P(2.24f),.28f,0,6,bearing,0x31323d);
            for (int i=0;i<6;i++)
            {
                float a=bearing+30+60*i;
                var centre=P(.99f)+Radial(a,.272f);
                var across=Radial(a+90,.116f);
                var height=Radial(a,-.022f,.25f);
                Tri(centre+across,centre-across,centre+height,Paint(0xf1ba59,1,128));
                Tri(centre+across,centre-across,centre-height,Paint(0xc99143));
            }
        }

        private void Garden()
        {
            for (int i=0;i<370;i++)
            {
                float r=Pick(5.6f,10.7f);
                if (r<7.55f && dice.NextDouble()<.66) continue;
                var p=Radial(Pick(0,360),r,-.02f-Mathf.Max(0,r-9.35f)*.17f);
                Brush(p,r<9.2f ? Pick(.04f,.14f) : Pick(.18f,.87f),6);
            }
            for (int i=0;i<14;i++)
            {
                float a=i*360f/14+Pick(-6,6);
                for (int j=0;j<8;j++)
                {
                    var p=Radial(a+Pick(-9,9),Pick(10,11.8f),-.32f);
                    Stone(p,Pick(.23f,.81f),Pick(.26f,.88f),0x53555a,0x73744d);
                    Brush(p*.935f+Vector3.up*.16f,Pick(.46f,.88f),8);
                }
            }
            foreach (float a in new[]{8,77,114,209,254,325})
            {
                Palm(Radial(a,10.14f,-.23f),Pick(3.28f,5.73f),a+88);
                Palm(Radial(a-9,10.85f,-.33f),Pick(2.44f,3.3f),a-63);
            }
            foreach (float a in new[]{33,128,196,290}) Beacon(a);
            Bake("Palm groves",-1,true);
            // Staggered headlands keep a distinct horizon from every orbit angle.
            for (int i=0;i<26;i++)
            {
                float a=i*360f/26+Pick(-4,4);
                var centre=Radial(a,Pick(34,73),-.73f);
                float height=Pick(3.1f,12.8f);
                for (int j=0;j<6;j++)
                {
                    var p=centre+Radial(j*137.51f,Pick(2.5f,6.5f));
                    Stone(p,Pick(2.5f,5.71f),height*Pick(.35f,1.24f),0x394459,0x596e48);
                }
            }
            foreach (float a in new[]{18,92,137,190,224,282,334})
            {
                var centre=Radial(a,Pick(19.5f,27),-.4f);
                for (int j=0;j<9;j++)
                {
                    var p=centre+Radial(j*137.51f,Pick(.3f,3.2f));
                    Stone(p,Pick(.8f,1.91f),Pick(.56f,2.9f));
                }
                Palm(centre+Vector3.up,Pick(3.51f,5.62f),a+81);
                Palm(centre+Radial(a+110,1.68f,1),Pick(2.22f,4.1f),a-117);
            }
            Bake("Headlands",0);
        }
    }
}
