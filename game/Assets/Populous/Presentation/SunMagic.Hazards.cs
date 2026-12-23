using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void Colony(Spell cast,float age,int seed)
        {
            var swarm=cast.Swarm;
            var prev=cast.PreviousCloud;
            // Smooth the moving centre as well as the insects, including
            // the instant the flock crosses the island's wrapping seam.
            float f=game.RenderTurnFraction;
            float x=Lerp(prev.x,WorldMap.Near(swarm.X,prev.x),f);
            float z=Lerp(prev.z,WorldMap.Near(swarm.Z,prev.z),f);
            var p=Ground(x,z);
            if(!InView(p) || age<0)return;
            float power=Out(age*.26f)*Clamp01((SwarmCast.Duration-age)/8);
            if(power<=.001f)return;
            float y=Max(.44f,Lerp(prev.y,swarm.Altitude,f)*WorldMap.HeightScale-game.Map.SurfaceHeight(x,z));
            var dark=new Color(.048f,.024f,.016f);
            var wing=new Color(.69f,.83f,.858f);
            var band=new Color(.999f,.566f,.026f);
            var centre=p+Y*y;
            Tile(p+Y*.036f,Vector3.right*1.07f,Vector3.forward*.88f,dark,.27f*power,4,1);
            for(int i=0;i<48;i++)
            {
                int k=seed+i*11;
                float rate=.20f+Noise(k+1)*.41f;
                float v=age*rate;
                float angle=v*Sign(Noise(k)-.5f)+i*2.4f;
                float r=(.14f+Noise(k+3)*.73f+.085f*Cos(v*1.92f))*power;
                var d=Radial(angle);
                var q=centre+d*r+Y*(.039f+Sin(v*1.36f+i)*.32f+.139f*Sin(v*.57f+i));
                var side=Vector3.Cross(Y,d)*Sign(Noise(k)-.5f);
                var dxy=new Vector2(Vector3.Dot(right,side),Vector3.Dot(up,side)+.44f*Cos(v*1.36f+i)).normalized;
                float size=(.037f+.04f*Noise(k+5))*power;
                var dx=(right*dxy.x+up*dxy.y)*size;
                var dy=(up*dxy.x-right*dxy.y)*(size*.70f);
                Tile(q,dx,dy,dark,.987f,1,1);
                Tile(q-dx*.18f,dx*.47f,dy*.97f,band,.97f,1,.92f);
                Tile(q+dx*.46f,dx*.22f,dy*.73f,Sun,.94f,1,.86f);
                float wingBeat=.78f+.74f*Sin(age*6.8f+i);
                var l=dy*wingBeat;
                Tile(q+l,dx*.55f,l,wing,.81f,1,.55f);
                Tile(q-l,dx*.55f,l,Milk,.69f,1,.55f);
                if(i%4==0)
                {
                    Glow(q,.16f,Sun,.37f*power);
                    Ray(q-dx*3.4f,q-dx*.7f,.002f,.018f,Sun,.025f,.36f);
                }
            }
        }

        private void Flatten(Vector3 p,float age)
        {
            float t=age/21f;
            float wave=Out(t)*3.41f;
            Circle(p,wave,.10f,Sand,Fade(t)*1.4f);
            for(int i=0;i<28;i++)
            {
                var d=Radial(i*Tau/28);
                var q=Project(p+d*wave,.079f);
                var a=Project(p+d*Max(wave-1.04f,0),.063f);
                Ray(a,q,.014f,.076f,Sun,.01f,Fade(t)*1.5f);
                Glow(q,.25f,Sand,Fade(t));
                Star(q,.19f,Milk,Fade(t)*1.15f,i*.4f);
            }
        }

        private void RaiseBridge(Vector3 source,Vector3 target,float age)
        {
            var side=Vector3.Cross(target-source,Y).normalized;
            float life=Fade(age/38);
            if (life<=0) return;
            for (int j=0;j<2;j++)
            {
                var d=side*(j==0 ? 1 : -1);
                var prev=source;
                for (int i=0;i<=25;i++)
                {
                    float t=i/25f,u=Clamp01((age-t*8)/18f);
                    var p=Vector3.Lerp(source,target,u);
                    var q=Project(p+d*(Sin(PI*u)*(.63f+.13f*Sin(age*.84f+t))),.11f);
                    if(i>0) Ray(prev,q,.08f,.056f,Mist,Fade(t)*life);
                    else Glow(q,.37f,Mist,life*1.24f);
                    prev=q;
                }
            }
        }

        private void Rupture(GroundSpellCast cast,float age,int seed)
        {
            var p=Ground(cast.X,cast.Z);
            if (cast.Model==10)
            {
                float force=Fade((age-46)/22);
                for (int j=0;j<4;j++)
                {
                    float t=Repeat(age/22+j*.25f,1);
                    Circle(p,.14f+2.95f*(1-t),.21f,Ice,force*Sin(PI*t)*.76f,true,j*Tau/4+age*.117f,4.8f);
                }
                for (int j=0;j<31;j++)
                {
                    float t=Repeat(age/27+j*.618f,1);
                    var q=Project(p+Radial(j*2.4f+age*.07f)*(2.78f*Fade(t)),.06f+Sin(t*PI)*.29f);
                    Glow(q,.31f,new Color(.17f,.39f,.43f),.78f*Sin(t*PI)*force,4,1);
                }
                return;
            }
            Tremor(cast,p,age,seed);
            if (age<60)
            {
                float f=age/60;
                for(int i=0;i<6;i++)
                {
                    float t=Repeat(age*.049f+i/6f,1);
                    Circle(p,.34f+3.62f*t,.142f,Rust,Sin(PI*t)*(.62f+.38f*f),true,1.31f*i,1.92f,0,17);
                }
            }
            if(age>=60 && age<=78)
            {
                float t=(age-60)/18;
                for(int i=0;i<cast.Rupture.Count;i++)
                {
                    var corner=cast.Rupture[i];
                    var q=Ground(corner.x-.5f,corner.z-.5f);
                    var d=Radial(seed+i*2.4f);
                    q+=d*(t*.64f)+Y*(t*(.93f+Noise(seed+i)));
                    Glow(q,.44f+.62f*t,new Color(.40f,.22f,.092f),.85f*Fade(t),4,1);
                    if(i%3==0) Burst(q,age-60,seed+i,Rust,Sun,.66f,4);
                }
            }
            if(age<61 || age>=117) return;
            for(int i=0;i<cast.Lava.Count;i++)
            {
                var cell=cast.Lava[i];
                var q=Ground(cell.x,cell.z)+Y*.14f;
                float t=Repeat(age*.152f+i*.618f,1);
                float power=Fade((age-72)/26);
                var d=Radial(i*2.43f+Sin(age*.17f));
                q=Project(q+d*.231f,.077f);
                Glow(q,.58f,Flame,power*(.72f+.39f*Sin(i+age*.61f)),0,.46f);
                if((i&1)==1)FireCone(q,.84f,power*(.68f+.32f*Sin(i+age*.32f)),i+seed,false);
                Glow(q+Y*(t*.73f),.074f,Sun,power*Fade(t),1);
            }
        }

        private Vector3 MeteorPoint(FireMeteor rock,float t,bool opening)
        {
            var p=High(rock.OriginX+rock.StepX*t,rock.OriginZ+rock.StepZ*t,rock.HeightAt(t));
            if(rock.ShotModel!=4)return p;
            // Stretch the upper part of the fall, keeping the final
            // segment vertical and locked to the physical contact turn.
            float left=Fade(t/(opening?6:10));
            var drift=Radial(rock.Start*.23f);
            return p+(Y*(opening?7.3f:5.36f)+drift*1.42f)*left*left;
        }

        private void Erupt(FireDisasterCast cast,float age,int seed)
        {
            bool volcano=cast.Model==16;
            var centre=Ground(cast.X,cast.Z);
            if(volcano && age<201 && InView(centre,.7f))
                Caldera(centre,age,seed);
            if(!volcano && age<=232 && InView(centre,.83f))StormAsh(centre,age,seed);
            foreach(var rock in cast.Meteors)
            {
                float t=now-rock.Start,land=now-rock.Land;
                if(t<0 || land>=(volcano?15:44))continue;
                bool opening=!volcano && rock==cast.Meteors[0];
                if(land<0)
                {
                    var q=MeteorPoint(rock,t,opening);
                    if(InView(q,.39f))FireStone(rock,q,t,volcano,opening);
                }
                else
                {
                    var q=Ground(rock.X,rock.Z);
                    if(!InView(q,.18f))continue;
                    RainImpact(rock,q,land,volcano,opening);
                }
            }
        }
    }
}
