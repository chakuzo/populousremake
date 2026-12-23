using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void Spray(Vector3 p,float age)
        {
            float t=age/16;
            for(int i=0;i<3;i++)
            {
                float u=t-i*.132f;
                if(u<=0)continue;
                Circle(p,.101f+.89f*Out(u),.024f+i*.008f,Salt,.77f*Fade(t),false,
                    .16f*i,Tau-.1f,0,24);
            }
            for(int i=0;i<23;i++)
            {
                float k=age/(5+Noise(i+9)*8);
                if(k>=1)continue;
                Vector3 dir=Radial(i*2.4f);
                float speed=Noise(331+i);
                var q=p+dir*(.11f+(.65f*speed+.04f)*k)+Y*((.31f+.45f*Noise(i+52))*4*k*(1-k));
                Ray(q,q+(dir*.06f+Y*(.22f*(.55f-k))),.03f,.048f*Fade(k),Ice,Fade(k),.67f*Fade(k));
                Glow(q,.056f,Salt,1.04f*Fade(k),1,.19f);
            }
            Glow(p+Y*.11f,.58f,Ice,Fade(t*3)*.84f);
        }

        private Color SoulLight(Tribe owner) =>
            sim.BannerFor(owner) switch { Tribe.Dakini=>Flame, Tribe.Chumara=>Sun, Tribe.Matak=>Slime,
                Tribe.Blue or Tribe.Neutral=>Ice, var banner=>IslandCraft.Clan((int)banner) };

        // A land death has two separate beats. The headdress breaks into
        // light on impact, then the last sparks follow the rising spirit.
        // Derive both from the unit so save, pause and replay need no timer.
        private void ShamanFarewell(SimUnit unit)
        {
            float age=now-unit.SoulStart;
            if(age<0 || age>=(unit.WaterSoul?32:167) || !unit.WaterSoul && age>=29 && age<132)return;
            var foot=Ground(unit.X,unit.Z);
            if(!InView(foot,.22f))return;
            var hue=SoulLight(unit.Tribe);
            var hot=Color.Lerp(hue,Milk,.8f);
            if(age<29)
            {
                RiseOfLight(foot,age,unit,hue);
                float strength=SmoothStep(0,1,age/1.7f)*Fade((age-9)/20);
                var core=foot+Y*(.36f+.13f*Sin(age*.24f));
                float flash=Fade(age/8);
                Glow(core,.79f,hue,1.08f*strength);
                Star(core+Y*.12f,.81f,hot,1.34f*flash,.08f*age);
                Ray(core,core+Y*(1.09f+2.15f*Out(age/11)),.162f,.034f,hue,.63f*strength,0);
                int seed=unit.SoulStart;
                for(int i=0;i<23;i++)
                {
                    float t=(age-Noise(seed+i)*4)/(14+Noise(seed+53*i)*10);
                    if(t<=0 || t>=1)continue;
                    // A short outward fall, a turn at the rim and a long,
                    // tightening ascent. Each wisp leaves a tapered wake.
                    float start=i*2.39996f, span=.43f+.47f*Noise(seed+i*71);
                    float height=1.43f+Noise(seed+25*i)*1.48f;
                    Vector3 Bead(float u)
                    {
                        float lift=SmoothStep(0,1,InverseLerp(.24f,1,u));
                        float radius=(.076f+Out(u*3.31f)*span)*(1-.88f*lift);
                        float y=.46f-.23f*Out(u*4)+height*u*u+.11f*Sin(u*6.2f+start);
                        return foot+Radial(start+u*(2.23f+u*2.52f))*radius+Y*y;
                    }
                    var pos=Bead(t);
                    float f=Out(t*7)*Fade((t-.51f)/.49f);
                    Glow(pos,.153f,hue,1.04f*f);
                    Glow(pos,.036f,hot,1.35f*f,1);
                    if(i%4==0)Star(pos,.116f,Milk,.9f*f,start+t*PI);
                    for(int j=1;j<=4;j++)
                    {
                        var prev=Bead(Max(0,t-j*.026f));
                        Ray(pos,prev,.015f,.012f,hue,f*(5-j)*.25f,f*(4-j)*.25f);
                        pos=prev;
                    }
                }
            }
            if(!unit.WaterSoul && age<132)return;
            float rise=age-(unit.WaterSoul?0:132);
            var spirit=foot+Y*(.42f+unit.SpiritHeight(sim.TickNumber,game.RenderTurnFraction)*WorldMap.HeightScale);
            float glow=SmoothStep(0,1,rise/4)*Fade((rise-20)/12);
            Glow(spirit,.54f,hue,.74f*glow);
            for(int i=0;i<7;i++)
            {
                float a=Tau*i/7+rise*.28f;
                var pos=spirit+Radial(a)*.264f-Y*(.23f+.2f*Sin(a*2));
                Ray(pos,pos-Y*.6f,.026f,.01f,hue,.85f*glow,0);
                Glow(pos,.039f,Salt,glow,1);
            }
        }

        // The signal for a returning Shaman precedes her arrival. The
        // opening uses the same pulse with a longer gathering of light.
        private void FirstLight(Vector3 p,float age,Tribe owner,bool opening)
        {
            const float reach=IslandSimulation.RebirthRadius;
            var hue=SoulLight(owner);
            var core=Color.Lerp(hue,Milk,.78f);
            var foot=p+Y*.15f;
            float build=Out(1+age/(opening?IslandSimulation.OpeningCircleTurn:IslandSimulation.ReturnLead));
            float flash=Fade(age/5);
            float stream=build*Fade((age-1)/10);
            float energy=Fade((age-2)/14);
            var heart=foot+Y*(.19f+.68f*build);
            if(stream>0)
            {
                // A narrow pillar forms at the convergence of the eight
                // stones. Its outer ribbons peel away as the wave leaves.
                float height=1.2f+build*(3+6*Out(age/3));
                float radius=.18f+.72f*Out(age/4);
                var top=foot+Y*height;
                Ray(foot,top,radius*1.34f,.46f,hue,stream*1.18f,.03f);
                Ray(foot,top,.64f*radius,.13f,core,stream*.96f,0);
                Ray(foot,top,.167f*radius,.02f,Milk,flash*build*1.29f,0,true);
                for(int j=0;j<8;j++)
                {
                    float angle=Tau*j/8+age*.09f;
                    Vector3 d=Radial(angle);
                    float s=.36f+2.45f*Fade(build)+.57f*Out(age/6);
                    var start=Project(p+d*s,.064f);
                    var above=foot+d*(s*.27f)+Y*(height*(.48f+.36f*Noise(j)));
                    Ray(start,above,.108f,.022f,hue,.76f*stream,0);
                    Ray(start,above,.023f,.007f,core,.88f*stream,0);
                    Glow(start,.32f,hue,.73f*stream);
                    if(age<0)Ray(Project(p+d*reach),start,.036f,.088f,hue,0,.78f*stream);
                }
                Shine(heart,2.75f,hue,stream*1.93f);
                Glow(heart,1.68f,hue,build*(.57f+.96f*Out(age))*flash);
                Star(heart,.39f+1.51f*Out(age),Milk,flash*build*1.32f,age*.123f);
                Print(p,71,2.74f,stream*.49f,hue,4,.09f);
            }
            if(age<0)return;
            if(energy>0)
            {
                float edge=reach*(.047f+.953f*Out(age/8));
                float inner=reach*Out(age/14);
                Print(p,0,edge,energy*1.17f,hue,21.25f,.27f);
                Circle(p,edge*.97f,.041f,Milk,energy*1.42f,steps:88,lift:.087f);
                Circle(p,inner,.137f,hue,energy*.61f,steps:72);
                Circle(p,inner,.026f,core,energy*1.06f,steps:72);
                if(age<9)Burst(foot,age,117+(int)owner,hue,Milk,1.39f,41,1.1f);
                // Short rays shoot out of the dais between the figures.
                for(int j=0;j<32;j++)
                {
                    var d=Radial(Tau*j/32);
                    float r=j%4==0?1:.49f+Noise(76*j)*.42f;
                    var point=Project(p+d*(edge*r),.14f);
                    Ray(foot,point,.181f,.012f,hue,flash*.37f,energy*.87f);
                    Ray(foot,point,.038f,.011f,Milk,flash*.68f,energy*.59f);
                    Glow(point,.24f,hue,energy*.9f);
                }
            }
            // Eject a crown of coloured fragments, leaving a few gold
            // flecks above the stones while the new followers gather.
            for(int j=0;j<71;j++)
            {
                int k=1231+j*53;
                float t=(age-Noise(k+2)*5)/(9+16*Noise(k));
                if(t<=0 || t>=1)continue;
                float power=Sin(PI*t);
                var d=Radial(j*2.4f+Sin(t*PI)*.113f);
                float r=reach*(.81f+.18f*Noise(k+4))*Out((age-1)/7);
                float lift=.11f+power*(.53f+1.68f*Noise(k+1));
                var q=Project(p+d*r,lift);
                var other=q-Y*((.52f-t)*.69f)-d*(.39f*Fade(age/9));
                var tint=j%3==0?Milk:hue;
                Ray(other,q,.013f,.042f,tint,0,power*1.44f,true);
                Glow(q,.048f,core,power*1.35f,1);
                if(j%4!=0)continue;
                Glow(q,.37f,hue,.85f*power);
                Star(q,.142f,Milk,power,age*.11f+j*.42f);
            }
        }
    }
}
