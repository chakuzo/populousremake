using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color Vapour=new(.58f,.706f,.747f);
        private static readonly Color Silt=new(.35f,.225f,.143f);

        private void Vortex(SpellHazard h,float age)
        {
            float f=game.RenderTurnFraction;
            var p=Vector3.Lerp(Ground(h.PreviousX,h.PreviousZ),Ground(h.X,h.Z),f)+Y*.071f;
            if(!InView(p,.78f))return;
            float power=Out((age+.25f)*.157f)*Clamp01((216-age)*.0625f);
            if(power<=0)return;
            int seed=h.Cast.StartTurn;
            // At maximum height a carried person can travel above five tiles.
            // The air tapers to their altitude. A water spout picks up spray.
            float height=power*WindFunnel.LayerCount*90*WorldMap.HeightScale;
            bool sea=game.Map.SurfaceHeight(p.x,p.z)<.046f;
            var baseHue=sea ? new Color(.269f,.60f,.66f) : Silt;
            Tile(p,Vector3.right*(1.58f*power),Vector3.forward*(1.58f*power),Coal,.64f*power,4,1);
            for(int i=0;i<33;i++)
            {
                int k=seed+i*13;
                float t=Repeat(age*.071f+Noise(k),1);
                var d=Radial(age*.38f+i*2.4f+t*.6f);
                var q=p+d*((1.37f-1.08f*t)*power);
                q=Project(q,.04f)+Y*(t*t*.67f*power);
                var smoky=Color.Lerp(baseHue,sea?Salt:Sand,.31f*Noise(k+1));
                Glow(q,(.26f+.39f*t)*power,smoky,.66f*Sin(t*PI),9+.62f*Noise(k+4),1);
                if(i%4==0)
                {
                    var wake=q-Vector3.Cross(d,Y)*.31f;
                    Ray(wake,q,.002f,.039f,sea?Salt:Sand,.0f,.51f*Sin(PI*t));
                }
            }
            for(int j=0;j<9;j++)WindCurrent(p,baseHue,seed,j,age,power,height);
            for(int i=0;i<48;i++)
            {
                int k=i*7+seed;
                float t=Repeat(age*(.032f+.02f*Noise(k+3))+Noise(k),1);
                float life=Sin(PI*t)*power;
                var d=Radial(age*.55f+i*2.4f-3*t);
                var q=Funnel(p,age,power,t,height)+d*((.61f+.44f*Noise(k+1)+t*t*.62f)*power);
                if(sea)
                {
                    Glow(q,.084f*life,Salt,.89f,1);
                    Glow(q,.29f*life,Ice,.36f);
                    continue;
                }
                if(i%3==1)
                {
                    Chip(q,d,i+age*.44f,(.033f+Noise(k+7)*.061f)*life,Color.Lerp(Ash,Coal,Noise(k+2)),.95f);
                    continue;
                }
                var u=Vector3.Cross(Y,d);
                var v=u*Cos(i+age*.71f)+Y*Sin(i+age*.71f);
                var leaf=Color.Lerp(new Color(.087f,.263f,.016f),new Color(.88f,.503f,.053f),Noise(k+2));
                Tile(q,v*(.129f*life),d*(.069f*life),leaf,life,7,1);
            }
            for(int j=0;j<3;j++)
            {
                var radius=power*(.65f+.48f*j);
                Circle(p,radius,.042f+.021f*j,sea?Salt:Sand,(.97f-.19f*j)*power,true,age*.57f+2.13f*j,3.27f,0,31,.089f);
            }
        }

        private static Vector3 Funnel(Vector3 foot,float age,float power,float t,float height)
        {
            var twist=Radial(5.72f*t+age*.11f);
            var bend=Radial(age*.042f+1.16f);
            return foot+Y*(height*t)+power*t*(twist*.288f+bend*.56f);
        }

        private void WindCurrent(Vector3 p,Color soil,int seed,int j,float age,float power,float height)
        {
            Vector3 prev=default,edge=default;
            float phase=Tau*j/9;
            float inner=j%3==0?.72f:1;
            const int count=60;
            float last=0;
            float kind=12+.78f*Noise(seed+j*11);
            for(int i=0;i<=count;i++)
            {
                float t=i/(float)count;
                float angle=phase+age*.55f-14.63f*t+.26f*Sin(t*7+age*.53f)-2.14f*t*t;
                var twist=Radial(angle);
                float r=(.13f+.27f*t+.91f*t*t+.061f*Sin(17*t+phase+age*.26f))*power;
                var axis=Funnel(p,age,power,t,height);
                var q=axis+twist*r*inner;
                var cross=(Y+twist*(.37f+t*.53f))*power*(.246f+.367f*t);
                float alpha=power*(.68f+.17f*Sin(phase+t*5.5f))*Min(1,(1-t)*6.5f);
                float lit=Clamp01(.43f+twist.x*-.42f-twist.z*.31f);
                var shade=Color.Lerp(soil,Vapour,SmoothStep(0,1,t*2));
                shade=Color.Lerp(shade,Salt,.165f*t);
                shade*=(.65f+.58f*lit)*inner;
                if(i>0)
                {
                    int start=channels.Count;
                    Quad(prev-edge,prev+edge,q+cross,q-cross,shade,last,alpha,kind,.98f);
                    if(channels.Count>start)
                    {
                        for(int a=start;a<start+4;a++)
                        {
                            var v=channels[a];v.x=a-start>=2?t:(i-1)/(float)count;channels[a]=v;
                        }
                    }
                    if(j%2==0)
                    {
                        float pulse=Repeat(1.69f*t+j*.61f-age*.094f,1);
                        float ribbon=SmoothStep(0,1,Sin(PI*pulse)*1.82f-.83f);
                        var w=.012f+.016f*ribbon;
                        Ray(prev+edge*.37f,q+cross*.37f,w,w,Salt,alpha*ribbon*.69f);
                    }
                }
                prev=q;edge=cross;last=alpha;
            }
        }
    }
}
