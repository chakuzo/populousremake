using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color Stem=new(.124f,.205f,.033f);
        private static readonly Color Cane=new(.69f,.405f,.046f);
        private static readonly Color Sulphur=new(.74f,.986f,.122f);

        private void DrawMarshes()
        {
            var all=game.Marshes;
            for(int i=0;i<all.Count;i++)
            {
                var pool=all[i];
                var centre=Ground(pool.X,pool.Z);
                if(!InView(centre,.63f))continue;
                var h=pool.Hazard;
                float age=now-h.Cast.ImpactTurn, life=pool.Level(now);
                float grow=SmoothStep(0,1,age*.105f)*life;
                int seed=h.Cast.StartTurn+h.ReedLayout*911;
                for(int j=0;j<33;j++)
                {
                    int k=seed+j*23;
                    float a=j*2.398f+Noise(k)*.41f;
                    var d=Radial(a);
                    float r=j<18 ? 1.20f+.24f*Noise(k+5) : .08f+.97f*Noise(k+4);
                    var q=centre+d*(r*life/Max(Abs(d.x),Abs(d.z)));
                    if(game.Map.SurfaceHeight(q.x,q.z)<.018f)continue;
                    var root=Project(q,.019f);
                    float t=Repeat(age*(.058f+.047f*Noise(k+9))+Noise(k+6),1);
                    if(j<18)Cattail(root,k,a,grow);
                    else
                    {
                        var side=Vector3.Cross(d,Y);
                        var p=Project(q+d*(.034f*Sin(.091f*age+j)),.045f);
                        float width=grow*(.066f+.151f*Noise(k+13));
                        var green=Color.Lerp(Stem,new Color(.52f,.72f,.127f),Noise(k));
                        Tile(p,d*width,side*(width*.77f),green,life*.99f,11,1);
                        if(j%3==0)
                        {
                            var tip=p+Y*.056f*grow;
                            var dot=Sulphur;
                            for(int n=0;n<5;n++)
                            {
                                var petal=Radial(n*Tau/5)*(.067f*grow);
                                Ray(p,tip+petal,.028f*grow,.008f*grow,dot,.7f,.99f,true,.82f);
                            }
                            Glow(tip,.054f*grow,Milk,.83f,1);
                        }
                    }
                    var pop=Project(q-d*.23f,.049f);
                    float size=(.042f+.057f*Noise(k+5))*grow;
                    float swell=Out(t*1.42f)*SmoothStep(1,0,(t-.84f)/.16f);
                    Tile(pop+Y*(size*t),right*(size*swell),up*(size*swell*1.07f),Slime,.88f*grow,10,.83f);
                    float spring=Repeat(t+.12f,1);
                    if(j%2==1 && spring<.64f)
                    {
                        float f=spring/.64f;
                        Circle(pop,.04f+.29f*f,.018f,Slime,Fade(f)*.73f*grow,true,0,Tau,0,14,.023f);
                        var mist=pop+Y*(f*.42f)-d*(f*.16f);
                        Glow(mist,.033f*grow,Milk,.97f*Fade(f),1);
                    }

                    // Fireflies stay visible even from the default playing height.
                    float w=Repeat(age/36+j*.611f,1), light=Sin(w*PI)*grow;
                    var fly=root+Y*(.081f+w*.58f)+Radial(w*6.91f+a)*.24f;
                    Glow(fly,.29f,Slime,.44f*light);
                    Glow(fly,.028f,Sulphur,1.61f*light,1);
                    if((j%3)==0)
                    {
                        var fog=Color.Lerp(Slime,Stem,.56f);
                        Glow(fly,.54f+.34f*w,fog,.117f*light,9+.51f*Noise(k),.83f);
                    }
                }
            }
        }

        private void Sink(Vector3 point,float age)
        {
            if(!InView(point) || age<0)return;
            for(int i=0;i<3;i++)
            {
                float t=(age-i*3.75f)/10.5f;
                if(t<0 || t>1)continue;
                Circle(point,.07f+Out(t)*.71f,.048f,Slime,.72f*Fade(t),true,0,Tau,0,25,.048f);
                for(int j=0;j<9;j++)
                {
                    var d=Radial(j*Tau/9+i*.35f);
                    float a=.34f+.29f*Noise(i*6+j);
                    var q=point+d*(.089f+t*a)+Y*(Sin(t*PI)*a*.64f+.044f);
                    Glow(q,.066f*Fade(t),Stem,.83f,1,1);
                    Glow(q+Y*.012f,.027f*Fade(t),Sulphur,1f,1);
                }
            }
        }

        private void Cattail(Vector3 root,int seed,float angle,float scale)
        {
            if(scale<.01f)return;
            var lean=Radial(angle+.66f)*scale;
            var side=Vector3.Cross(lean,Y);
            float size=.33f+.24f*Noise(seed);
            var p=root-Y*.041f;
            float sway=.083f+.042f*Sin(now*.13f+angle);
            var head=root+Y*(size*scale)+lean*sway;
            Ray(p,head,.018f*scale,.009f*scale,Stem,.97f,.94f,true,1);
            var tip=head+(head-root)*.24f;
            Ray(head,tip,.037f*scale,.029f*scale,Cane,.98f,.97f,true,1);
            Ray(tip,tip+Y*(.068f*scale),.009f*scale,.003f*scale,Sand,.78f,.7f,true,1);
            for(int j=-1;j<=1;j++)
            {
                float length=.18f+.23f*Noise(seed+4+j);
                var v=lean*(.056f+Noise(seed+14+j)*.112f)+side*(j*.15f);
                var middle=root+v*.34f+Y*(length*.44f*scale);
                var end=root+v+Y*(length*scale)+lean*sway;
                var blade=Color.Lerp(Stem,Sulphur,.15f+.33f*Noise(seed+7+j));
                Ray(p,middle,.018f*scale,.044f*scale,Stem,.91f,.99f,true,1);
                Ray(middle,end,.045f*scale,.002f*scale,blade,.99f,.91f,true,1);
            }
        }
    }
}
