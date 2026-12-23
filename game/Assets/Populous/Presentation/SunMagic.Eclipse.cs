using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color[] Torches={
            new(.062f,.405f,1.32f), new(1.17f,.053f,.016f),
            new(1.22f,.62f,.036f), new(.072f,1,.37f),
            new(.71f,.258f,1.31f), new(1.23f,.29f,.022f),
            new(.035f,1.18f,.99f), new(1.25f,1.08f,.8f)
        };

        private void Eclipse()
        {
            var ranks=sim.ArenaRanks;
            var centre=sim.ArenaCenter;
            var p=Ground(centre.x,centre.z);
            float age=sim.ArenaAge+game.RenderTurnFraction;
            float toClash=ranks.BattleTurn-now;

            // Dust and little chips of molten basalt follow the live front
            // rather than hovering at the old elevation during terraforming.
            if(age>34 && age<139)
            {
                float progress=SmoothStep(0,1,InverseLerp(55,126,age));
                float hot=Sin(PI*InverseLerp(34,139,age));
                float radius=progress*10.95f;
                for(int i=0;i<94;i++)
                {
                    float u=Repeat(Noise(i+1531)+age*.068f,1);
                    float a=i*2.39996f+u*.1f;
                    Vector3 root=Project(p+Radial(a)*(radius*(1-.15f*u)+Noise(i)*.39f));
                    float ink=Sin(u*PI)*hot;
                    if(i%3==0)
                    {
                        float size=(.3f+.53f*u)*hot;
                        Glow(root+Y*(.15f+.49f*u),size,new Color(.22f,.108f,.075f),.42f*ink,4,.64f);
                    }
                    else if(i%3==1)
                    {
                        Vector3 q=root+Y*(u*1.53f);
                        Ray(q,q+Y*.122f,.025f,.009f,Sun,1.4f*ink,0);
                    }
                    else Glow(root,.34f,Flame,.63f*ink);
                }
                for(int i=0;i<6;i++)
                    Circle(p,radius,.18f,Sun,hot*.71f,true,i*Tau/6+.01f*age,.91f,0,19);
            }

            // Each army arrives in stages. The column anticipates
            // the impact, then collapses down around the new body.
            void Arrive(int side,SimUnit unit,int slot)
            {
                if(unit==null)return;
                float since=now-unit.ArenaArrival;
                bool leader=slot<0;
                float warmup=leader?14:4, linger=leader?17:8;
                if(since < -warmup || since>linger)return;
                float u=Clamp01(1+since/warmup);
                float lift=Clamp01(1-since/linger);
                float intensity=u*lift;
                var offset=ArmageddonFormation.Offset(side,slot);
                var root=Ground(centre.x+offset.x/512f,centre.z+offset.z/512f)+Y*.04f;
                var tip=root+Y*((leader?5.4f:3.24f)*lift);
                var hue=Torches[side];
                var scale=leader?1:.61f;
                Ray(root,tip,.44f*scale,.16f*scale,hue,.96f*intensity,.025f);
                Ray(root,tip,.08f*scale,.017f*scale,Milk,intensity*1.47f,.09f);
                Glow(root+Y*.23f,scale*.95f,hue,intensity*.9f);
                Circle(root,scale*(.58f-.29f*u+.41f*(1-lift)),.047f,hue,1.33f*intensity,true,.1f*age,Tau,0,24);
                if(since>=0)
                {
                    Star(root+Y*(.885f*scale),scale*.77f,Milk,1.86f*Fade(since*.22f),since*.107f);
                    for(int k=0;k<(leader?14:5);k++)
                    {
                        float f=Repeat(.071f*since+k*.374f,1);
                        var q=root+Radial(k*2.4f+since*.22f)*(.33f*scale);
                        q.y+=f*1.4f;
                        Glow(q,.063f,Milk,Sin(PI*f)*intensity*1.9f);
                    }
                }
            }
            if(toClash>85)
            {
                for(int t=0;t<ranks.Shamans.Length;t++)
                {
                    Arrive(t,ranks.Shamans[t],-1);
                    foreach(var entry in ranks.Followers[t])Arrive(t,entry.person,entry.slot);
                }
            }
            if(toClash<26 && toClash>-18)
            {
                float charge=SmoothStep(0,1,InverseLerp(26,0,toClash));
                float burst=Clamp01(-toClash/18);
                float energy=charge*(1-burst);
                Circle(p,4.18f*(1-charge)+.89f+5.25f*Out(burst),.095f,Sun,1.22f*energy,true,0,Tau,0,92);
                Glow(p+Y*.14f,1.72f,Sun,energy*.73f);
                if(burst>0)Burst(p,-toClash,122,Sun,Milk,2.52f,36,1.3f);
            }
            if(age<96)return;
            float warmth=Clamp01((age-96)/34);
            for(int i=0;i<73;i++)
            {
                float t=Repeat(age*(.019f+.016f*Noise(i))+Noise(i+755),1);
                float theta=2.39996f*i-.23f*t;
                var q=Project(p+Radial(theta)*(6.18f+1.21f*Noise(i+299)),.078f+t*(.62f+1.06f*Noise(i+346)));
                if(!InView(q))continue;
                float power=warmth*Sin(PI*t);
                Ray(q,q+Y*.077f,.018f,.011f,Sun,1.53f*power,0);
                Glow(q,.136f,Flame,power*.5f);
            }
        }
    }
}
