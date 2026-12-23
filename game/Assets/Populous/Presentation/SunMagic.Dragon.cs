using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void Dragon(SummonedAngel a)
        {
            var body=island.Spirit(a);
            if(body==null || !InView(body.Sternum,.62f))return;
            Vector3 p=body.Sternum;
            var ground=Project(p);
            int seed=a.Id;
            float born=now-a.Born;
            if(born<16)
            {
                Burst(ground,born,seed,Flame,Sun,1.28f,42,.54f);
                Glow(p,.97f,Flame,Fade(born/12)*1.3f);
            }
            if(a.Departing)
            {
                float exit=now-a.DiedAt;
                float burn=SmoothStep(0,1,(exit-4)/8)*Fade((exit-15)/9);
                Burst(p,Repeat(exit,8),seed+7,Sun,Flame,.42f+.32f*burn,12);
                Glow(p,1.27f+burn,Sun,1.4f*burn);
                if(exit>=13)
                    Burst(p,exit-13,seed+9,Milk,Sun,1.24f,32);
            }
            else if(!a.Alive)
            {
                float f=now-a.DiedAt;
                float live=Fade((f-15)/9);
                if(f<19)
                {
                    FireCone(p,1.32f,live,seed,true);
                    FireCone(body.Grip,.82f,live,seed+51,false);
                    Burst(p,Repeat(f,7),seed+2,Sun,Milk,.52f,13);
                }
                if(f<15)return;
                float drop=f-15;
                bool splash=game.Map.SurfaceHeight(a.X,a.Z)<.015f;
                Dust(ground,drop,seed,1.73f,splash);
                Burst(ground,drop,seed+9,splash?Ice:Flame,splash?Salt:Sun,1.24f,36);
                Glow(ground+Y*.31f,2.9f,splash?Salt:Flame,Fade(drop/6)*1.7f);
                return;
            }
            float strike=now-a.HitTurn;
            if(strike<7)
            {
                Burst(p,strike*1.48f,a.HitTurn,Sun,Milk,.524f,16);
                Glow(p,.91f,Flame,.81f*Fade(strike/4));
            }
            if(a.CapturedAt>=0)
            {
                float held=now-a.CapturedAt;
                if(held<10)
                {
                    var at=Project(body.Grip);
                    Dust(at,held,a.CapturedAt,a.Hunt.RoofPickup?1.42f:.8f,false);
                    if(a.Hunt.RoofPickup)Burst(at+Y*.93f,held,seed,new Color(.56f,.27f,.08f),Sun,.71f,19);
                }
            }
            float age=now-a.Fire.Start;
            if(age<0 || age>=17)return;
            bool casting=a.Fire.Prey!=null;
            float strength=SmoothStep(0,1,(age+.23f)*.74f)*Fade((age-10)/7);
            var mouth=body.Muzzle;
            var front=body.Face;
            float reach=SmoothStep(0,1,age/7)*3.84f+.23f;
            Vector3 end=mouth+front*reach;
            Vector3 lift=Y*.27f;
            if(casting)
            {
                float ejected=age-3;
                var person=game.FightingFigure(a.Fire.Prey);
                if(ejected<0)end=mouth+front*.34f;
                else if(person && a.Fire.Prey.ScorchedAt==a.Fire.Start+3)
                {
                    // Follow the rendered captive including interpolation
                    // and the curved surface. Detach once it outruns the jet.
                    var to=person.GroundPosition+Y*.24f-mouth;
                    end=mouth+Vector3.ClampMagnitude(to,4.6f)+front*(.38f+.041f*ejected);
                    lift=Y*(.047f+.049f*ejected);
                }
            }
            else if(a.Rival!=null && island.Spirit(a.Rival) is { } rival)
                end=Vector3.Lerp(mouth,rival.Sternum,Min(1,age/2.2f));
            float length=(end-mouth).magnitude;
            var axis=(end-mouth).normalized;
            if(length<.04f || strength<.001f)return;
            var span=Vector3.Cross(forward,axis);
            if(span.sqrMagnitude<.005f)span=right;
            span.Normalize();
            var flareWidth=Clamp(length*.21f,.064f,.63f);
            var centre=Vector3.Lerp(mouth,end,.46f)+lift*Clamp01(length*.72f);
            var cross=Vector3.Cross(span,axis);
            Vector3 Curve(float t)=>Vector3.Lerp(Vector3.Lerp(mouth,centre,t),Vector3.Lerp(centre,end,t),t);

            // One continuous strip with a shared centreline. Both edges use
            // matching positions and flame coordinates at every subdivision.
            const int strips=14;
            var a0=mouth;
            var a1=a0;
            for(int i=0;i<=strips;i++)
            {
                float t=(float)i/strips;
                var c=Curve(t);
                float w=(.092f+flareWidth*Pow(t,.684f))*(.94f+.12f*Sin(9*t-1.38f*now));
                Vector3 d=span*w;
                if(i>0)
                {
                    int n=channels.Count;
                    Quad(a0,a1,c+d,c-d,Flame,1.19f*strength,1.19f*strength,17,.87f);
                    if(channels.Count>n)
                    {
                        float start=(i-1)/(float)strips;
                        channels[n]=new Vector4(start,-1,17,.87f);
                        channels[n+1]=new Vector4(start,1,17,.87f);
                        channels[n+2]=new Vector4(t,1,17,.87f);
                        channels[n+3]=new Vector4(t,-1,17,.87f);
                    }
                }
                a0=c-d;
                a1=c+d;
            }
            for(int j=0;j<26;j++)
            {
                int id=seed+83*j;
                float t=Repeat(Noise(id)+age*(.082f+.051f*Noise(id+2)),1);
                float angle=Tau*Noise(id+6);
                float r=flareWidth*t*(.23f+Noise(id+4));
                Vector3 at=Curve(t)+(span*Sin(angle)+cross*Cos(angle))*r;
                float power=Sin(t*PI)*strength;
                float scale=.079f+.32f*r;
                if(j%3==0)
                    Tile(at,span*(scale*.86f),axis*scale*2.7f,Sun,power*.84f,8+Noise(id)*.64f,.68f);
                else
                    Ray(at-axis*scale,at,.003f,scale*.113f,Sun,0,1.84f*power,true);
            }
            Glow(mouth,.41f,Sun,strength*.99f);
            Glow(centre,1.5f,Flame,.56f*strength);
            Glow(Curve(.68f),1.06f,Sun,strength*.47f);
        }

        private void BurningFlight(PopulousCharacterView view,SimUnit unit)
        {
            float age=now-unit.ScorchedAt;
            if(age<0 || !unit.IsAlive || !unit.IsAirborne)return;
            var p=view.GroundPosition+Y*.266f;
            var v=view.Flight.Velocity;
            if(v.sqrMagnitude<.001f)return;
            float intensity=Min(1,age/2.8f);
            var tail=-v.normalized;
            var side=Vector3.Cross(forward,tail).normalized;
            for(int i=0;i<6;i++)
            {
                float t=Repeat(age*.217f+i/6f,1);
                float width=.225f-.134f*t;
                var q=p+tail*(.111f+t*.87f)+Y*(t*t*.21f)+side*(Cos(i*4.81f+now*.49f)*.131f);
                Tile(q,side*width,tail*(width*2.3f),Flame,Fade(t)*intensity,8+i*.08f,.61f);
                Glow(q,.214f,Sun,Fade(t)*intensity*.47f);
            }
        }
    }
}
