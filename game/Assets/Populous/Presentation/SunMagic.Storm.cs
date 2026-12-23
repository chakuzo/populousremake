using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private Vector3 ShotPoint(BlastShot shot,float clock,Vector3 origin)
        {
            // A deflection appends a new trajectory to the original sample list.
            // Its first point is at the shield, on the exact turn of contact.
            int first=shot.LegLaunchTurn-shot.StartTurn;
            float flight=Max(1,shot.ImpactTurn-shot.LegLaunchTurn);
            float progress=Clamp01((clock-shot.LegLaunchTurn)/flight);
            float u=progress*(flight-1);
            int i=FloorToInt(u)+first;
            var a=shot.PositionAtAge(i);
            var b=shot.PositionAtAge(i+1);
            var q=Vector3.Lerp(High(a.x,a.z,a.altitude),High(b.x,b.z,b.altitude),u-Floor(u));
            q.y+=.11f+.24f*Sin(PI*progress);
            return shot.IsDeflected ? q : Vector3.Lerp(origin,q,Clamp01((clock-shot.LegLaunchTurn)*1.8f));
        }

        private void Fireball(BlastShot s,float age)
        {
            var source=Ground(s.SourceX,s.SourceZ);
            int seed=s.StartTurn*11+RoundToInt(50*s.TargetX);
            if (!s.GroundBurst && !s.IsDeflected)
                Channel(IslandSpell.Blast,s.Owner,source,(now-s.StartTurn)/s.Windup,Flame,Milk);
            if (now<s.LegLaunchTurn) return;
            var p=Ground(s.TargetX,s.TargetZ)+Y*.105f;
            if (age<0 && !s.GroundBurst)
            {
                var origin=game.StaffPoint(s.Owner,source);
                var head=ShotPoint(s,now,origin);
                game.LightBlast(s,head.x,head.z,.94f);
                if (!InView(head)) return;
                var prev=head;
                float length=Min(1.6f,now-s.LegLaunchTurn);
                for (int j=1;j<=18;j++)
                {
                    float t=j/18f, f=1-t;
                    var q=ShotPoint(s,now-length*t,origin);
                    var sway=Radial((t*4.1f+now*.23f)*Tau)*(.115f*t)+up*(.075f*Sin(23*t-now));
                    Ray(prev,q,.29f*(f+.055f),.29f*f,Flame,1.16f*f,f*1.16f,false,.73f);
                    Ray(prev,q,.091f*(f+.06f),.091f*f,Sun,.88f*f,f,true);
                    Glow(q+sway,.21f*f,Flame,.7f*f);
                    Glow(q-sway*.87f,.094f*f,Sun,f,1);
                    prev=q;
                }
                Glow(head,.99f,Flame,1.77f,0,.48f);
                Glow(head,.28f,Sun,1.44f,4);
                Glow(head,.121f,Milk,1.61f,1);
                Star(head,.425f,Milk,.98f,now*.49f);
                return;
            }
            if (age<0) return;
            game.LightBlast(s,s.TargetX,s.TargetZ,Fade(age/10f));
            if (!InView(p)) return;
            float intensity=Fade(age/7), f1=Fade(age/3.35f);
            float shock=.31f+1.57f*Out(age/6.3f);
            Circle(p,shock,.231f,Flame,intensity*1.7f);
            Circle(p,shock,.062f,Milk,f1*1.55f);
            if (age>1.5f) Circle(p,.17f+1.07f*Out((age-1.5f)/8.2f),.093f,Sun,.65f*Fade(age/9));
            for (int i=0;i<15;i++)
            {
                float f=Clamp01((age-Noise(seed+i)*1.42f)/(8.45f+5*Noise(seed+73*i)));
                if (f<=0 || f>=1) continue;
                var d=Radial(2.39996f*i+seed);
                float lift=.26f+1.14f*Noise(seed+i*19);
                var q=p+d*(Out(f)*(.55f+.79f*Noise(seed+i*7)))+Y*(f*lift-.064f);
                float r=.108f+.40f*Out(f);
                var ash=Color.Lerp(new Color(.32f,.107f,.031f),new Color(.102f,.085f,.09f),f);
                Glow(q,r,ash,1.36f*(1-f),4,1);
                if (i%2==0)
                {
                    Vector3 w=p+d*(Out(f)*.78f)+Y*(1.4f*lift*f);
                    Ray(q,w,.274f*intensity,.024f,Flame,intensity*1.98f,.30f,false,.86f);
                    Glow(w,.28f*intensity,Sun,intensity,4);
                }
            }
            Burst(p,age,seed,Flame,Milk,1.12f,42);
            var core=p+Y*(.13f+age*.082f);
            Glow(core,1.83f+Out(age/5),Flame,intensity*1.96f,0,.43f);
            Glow(core,.46f+.41f*Out(age/3),Sun,intensity*2.35f,4);
            Glow(core,.24f+.28f*Out(age/3),Milk,f1*2.3f,1);
            Star(core,1.68f,Milk,f1*1.6f,.17f);
        }

        // A channel's centre line stays coherent for two turns. A second,
        // independent return stroke traces it before the screen falloff fades.
        private void Bolt(Vector3 a,Vector3 b,int seed,float alpha,float scale,int count,bool forks)
        {
            if (alpha<=.001f) return;
            var d=(b-a).normalized;
            Vector3 u=Vector3.Cross(d,forward).normalized, v=Vector3.Cross(d,u);
            if(u.sqrMagnitude<.5f) {u=right; v=up;}
            Vector3 prev=a;
            float bend=(Noise(seed+6)-.5f)*1.05f;
            for(int i=1;i<=count;i++)
            {
                float t=i/(float)count;
                int k=seed+29*i;
                float x=(Noise(k)-.5f)*.48f+.24f*Sin(i*1.19f)+bend;
                float z=(Noise(k+3)-.5f)*.52f;
                Vector3 p=Vector3.Lerp(a,b,t)+(u*x+v*z)*(Sin(PI*t)*scale);
                if(forks && i>2 && i<count-2 && i%4==1)
                {
                    var q=p+u*((i%8==1 ? 1 : -1)*(.48f+.44f*Noise(k+78)))+d*(.25f+Noise(k+46));
                    Bolt(p,q,k+3,alpha*.63f,.43f*scale,7,false);
                }
                float s=scale*(1.09f-.44f*t);
                Ray(prev,p,.272f*s,.27f*s,Spark,alpha*1.4f);
                Ray(prev,p,.102f*s,.085f*s,Ice,alpha*1.26f);
                Ray(prev,p,.035f*s,.028f*s,Salt,alpha*1.7f,alpha*1.5f,true);
                Glow(p,.073f*s,Salt,alpha*1.26f,1);
                prev=p;
            }
        }

    }
}
