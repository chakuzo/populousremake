using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color VioletBolt=new(.23f,.126f,1);
        private static readonly Color Corona=new(.395f,.67f,1);

        private void Lightning(LightningStrike s,float age)
        {
            var source=Ground(s.SourceX,s.SourceZ);
            Channel(IslandSpell.Lightning,s.Owner,source,(now-s.StartTurn)/s.Flight.Windup,Spark,Salt);
            if(age< -3.4f)return;
            bool high=s.Quarry!=null;
            Vector3 g=Ground(s.TargetX,s.TargetZ);
            Vector3 at=high?High(s.TargetX,s.TargetZ,s.TargetAltitude):g+Y*.114f;
            // The leader meets the airborne body at contact. After that the
            // charge remains in place and the creature can fly out of it.
            if(high && age<.9f && island.Spirit(s.Quarry) is {} model)
                at=Vector3.Lerp(model.Sternum,at,SmoothStep(0,1,age/.9f));
            if(!InView(at,.71f))return;
            int seed=s.StartTurn*37+(int)s.Owner*11;
            Vector3 cloud=at+Y*(18.5f+4.2f*Noise(seed+4))+Radial(seed*.13f)*2.7f;
            float charge=Out((age+3.4f)/3)*Fade((age-1.36f)/6);
            if(charge>0)
            {
                if(InView(cloud,.53f))
                {
                    for(int i=0;i<17;i++)
                    {
                        var d=Radial(i*2.39996f+age*.034f);
                        var q=cloud+d*(.81f+2.13f*Noise(seed+i))*charge+Y*(.83f*Noise(seed+3*i)-.35f);
                        float r=(1.61f+1.56f*Noise(seed+i*61))*Sqrt(charge);
                        Tile(q,right*r,up*(r*.53f),new Color(.043f,.067f,.173f),charge*.84f,9+Noise(seed+i)*.81f,1);
                    }
                    Glow(cloud,3.1f,Spark,charge*1.68f);
                }
                float t=Out((age+3.4f)/3.3f);
                for(int j=0;j<5;j++)
                {
                    var d=Radial(j*2.41f+seed*.079f);
                    var p=at+d*(.31f+.52f*Noise(seed+j))*Fade(t);
                    var q=p+Y*(.21f+.64f*t);
                    Ray(p,q,.034f,.004f,Ice,.81f*charge,0);
                    Glow(q,.033f,Salt,charge,1);
                }
                Shine(at+.61f*Y,2.13f,Corona,charge*.73f);
            }
            if(age< -1.25f)return;
            float reach=SmoothStep(0,1,age+1.25f);
            float rebound=SmoothStep(0,1,(age-1.28f)*2.6f)*Fade((age-1.83f)/2.1f);
            float initial=Fade((age-.11f)/1.91f);
            float flash=Max(initial,.89f*rebound);
            float chargeLine=Max(.31f*Fade(age/6.75f),flash)*(.09f+.91f*reach);
            if(chargeLine>0)
            {
                SkyChannel(at,cloud,seed,chargeLine,1,rebound);
                if(rebound>.02f)SkyChannel(at,cloud,seed+134,rebound*.52f,.54f,0);
            }
            if(age<0)return;
            float after=Fade(age/8.79f);
            float radius=.18f+1.75f*Out(age/7.4f);
            if(high)
            {
                var floor=Project(at,.092f);
                if(at.y-floor.y>.25f)
                    Bolt(at,floor,seed+92,flash*.81f,.5f,14,false);
                for(int j=0;j<6 && age<8;j++)
                {
                    Vector3 q=at+Radial(seed*.69f+j*2.4f)*(radius*.77f)+Y*(Sin(j*2.41f)*radius*.43f);
                    Bolt(at,q,seed+j*31,after,.27f,8,false);
                }
            }
            else
            {
                for(int j=0;j<9 && age<8;j++)
                {
                    var d=Radial(j*Tau/9f+seed*.39f);
                    var q=Project(at+d*(radius*(.76f+.58f*Noise(seed+j))),.133f);
                    Bolt(at,q,seed+j*31,after*(.61f+.35f*Sin(age*2.74f+3*j)),.287f,8,false);
                }
                if(age<11)Dust(g,age*.84f,seed,1.41f,game.Map.SurfaceHeight(s.TargetX,s.TargetZ)<.019f);
            }
            Circle(g,radius,.118f,Spark,after*.94f);
            Circle(g,radius,.035f,Salt,after*1.27f);
            Burst(at,age,seed,Ice,Salt,1.57f,42,1.18f);
            var core=at+Y*.211f;
            // Wrap the broad flash over the ground, leaving only the hot
            // centre facing the lens. A vertical halo cuts a line into hills.
            if(!high)Print(g,seed,2.52f,flash*.89f,Corona,4,.03f);
            Glow(core+Y*.416f,2.31f,Spark,.27f*after+1.23f*flash);
            Glow(core-forward*.26f,.61f,Corona,flash*1.14f,4);
            Glow(core,.196f,Salt,flash*1.87f,1);
            for(int j=0;j<16 && age<4;j++)
            {
                var d=Radial(seed*1.49f+j*2.4f)+Y*(.26f+1.61f*Noise(seed+59*j));
                var q=at+d*(.43f+Noise(seed+41*j)*.82f)*(.52f+.43f*age);
                Ray(at,q,.039f,.002f,Ice,flash*1.53f,.01f,true);
            }
        }

        private void SkyChannel(Vector3 foot,Vector3 sky,int seed,float alpha,float width,float rebound)
        {
            // Irregular, joined leaders with the smallest steps at the ground.
            // The second flash reuses the main path with a shifted filament.
            Vector3 side=Radial(seed*.42f);
            Vector3 prior=foot;
            const int count=59;
            float last=0;
            for(int i=1;i<=count;i++)
            {
                int k=seed+i*37;
                float u=(i+(i==count?0:(Noise(k)-.5f)*.61f))/count;
                float t=u*(.58f+.42f*u);
                float taper=Min(1,t*16)*SmoothStep(0,1,(1-t)*9);
                float drift=.59f*Sin(u*17)+.32f*Sin(u*36.78f);
                Vector3 bend=side*drift+Radial(Tau*Noise(k+2))*(.14f+Noise(k+3)*.25f);
                bend+=right*(Sin(k*1.23f)*.117f*rebound);
                var p=Vector3.Lerp(foot,sky,t)+bend*taper;
                if(i%5==4 && i<38)
                {
                    float sign=i%10==4?-1:1;
                    var limb=right*sign*(.67f+2.068f*Noise(k+4))+
                        Radial(k*.113f)*.773f-Y*(.52f+Noise(k+1)*2.17f);
                    limb.y=Max(limb.y,-(p.y-foot.y)*.84f);
                    var fork=p+limb*.54f-Y*.26f;
                    Bolt(p,fork,k,alpha*.88f,width*.425f,8,false);
                    Bolt(fork,p+limb,k+65,alpha*.62f,width*.257f,10,false);
                    Bolt(fork,fork+limb*.17f-Y*.67f,k+37,alpha*.41f,width*.161f,5,false);
                }
                float r=width*(1+.36f*Noise(k+5)-.33f*t);
                float energy=alpha*(1-.25f*t);
                Ray(prior,p,.49f*r,.54f*r,VioletBolt,.41f*energy);
                Ray(prior,p,.27f*r,.23f*r,Spark,energy*1.52f);
                Ray(prior,p,.127f*r,.143f*r,Ice,energy*1.51f);
                Ray(prior,p,(last+r)*.021f,.046f*r,Salt,energy*2.2f,energy*2.05f,true);
                Glow(p,.088f*r,Salt,energy*1.59f,1);
                if(i%4==1)Glow(p,.79f*r,Corona,energy*.38f);
                last=r;
                prior=p;
            }
        }
    }
}
