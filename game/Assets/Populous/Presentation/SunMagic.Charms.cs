using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // Tie persistent enchantments to the body, including people on a deck
        // or in mid-air. The flash at the target may not have caught everyone.
        private void Blessing(SimUnit unit,Vector3 foot,Vector3 heart,bool charmed)
        {
            float since=now-unit.SpellContactTurn;
            int mark=unit.SpellContactModel;
            if(unit.IsBloodlusted && !unit.IsInvisible)
            {
                float beat=Pow(.5f+.5f*Cos(now*.677f),4);
                float power=1+.34f*beat;
                Glow(heart,.28f,Flame,.13f);
                for(int i=0;i<8;i++)
                {
                    float t=Repeat(now*(.081f+.025f*Noise(i+10))+i*.618f,1);
                    var d=Radial(i*2.41f+now*.111f+.63f*t);
                    var q=foot+d*(.164f+.105f*Sin(PI*t))+Y*(.016f+.71f*t);
                    var v=Y*(.126f+.09f*Noise(i))+Vector3.Cross(Y,d)*.054f;
                    Ray(q,q+v,.038f*power,.009f,Ember,Sin(t*PI)*1.55f,0,true,.69f);
                    Glow(q,.022f,Sun,Sin(PI*t)*.86f,7);
                }
                for(int i=0;i<2;i++)
                {
                    float spin=now*.19f+i*PI;
                    var glow=new Color(1,.078f,.03f);
                    Circle(foot+Y*.06f,.276f+.052f*beat,.028f,glow,.69f+.33f*beat,false,spin,2.27f,.123f,15);
                }
            }
            if(unit.IsInvisible || unit.IsGhost && unit.Tribe==sim.Viewer)
            {
                bool hidden=unit.IsInvisible;
                float stamp=hidden?since:now-unit.GhostBornTurn;
                var tint=hidden?Mist:Dream;
                for(int i=0;i<5;i++)
                {
                    float t=Repeat(stamp*.058f+.2f*i,1);
                    float a=now*.109f+i*2.41f;
                    var p=foot+Radial(a)*(.17f+.082f*Sin(PI*t))+Y*(.051f+t*(.61f+.124f*Noise(i)));
                    float strength=Sin(PI*t)*(hidden?.51f:.83f);
                    if(i%2==0)Star(p,.049f,tint,strength,a);
                    else Glow(p,.035f,tint,strength,7);
                }
                if(!hidden)
                {
                    Glow(heart,.39f,Dream,.26f);
                    float s=stamp/14;
                    if(s<=1)
                    {
                        Circle(foot+Y*(.067f+s*.961f),.205f,.035f,Dream,Fade(s),false,s*8,4.36f,.05f,15);
                        Star(heart+Y*.53f,.385f,Salt,Fade(s),stamp*.22f);
                    }
                }
            }
            float open=now-unit.RevealedTurn;
            if(open<9 && !unit.IsInvisible)
            {
                Burst(heart,open*1.5f,unit.RevealedTurn,Mist,Ice,.34f,12);
                Glow(heart,.51f,Ice,Fade(open/9));
            }
            if(charmed)Charm(unit,foot,since);
            if(since<0 || since>=15 || mark is 7 or 0)return;

            float u=since/15;
            Color essence=mark==19?Ice:mark==20?Ember:Mist;
            float height=mark==6?1-u:u;
            float radius=.339f-.212f*u;
            var centre=foot+Y*(.053f+height*.79f);
            float start=since*.52f;
            Circle(centre,radius,.044f,essence,Fade(u)*1.36f,false,start,4.712f,.055f,19);
            Star(centre+Radial(start+2.35f)*radius,.17f,Salt,Fade(u),u*1.76f);
        }

        private void Charm(SimUnit unit,Vector3 p,float since)
        {
            // A rotating knot above a temporarily converted fighter. It vanishes
            // on countercast along with the borrowed allegiance.
            float flare=unit.SpellContactModel==7 ? Fade(since/20) : 0;
            float spin=-now*.222f;
            Vector3 q=p+Y*(.794f+.029f*Sin(now*.19f));
            float radius=.084f+.112f*flare;
            Glow(q,radius*1.72f,new Color(.14f,.015f,.149f),.86f,1,.88f);
            for(int j=0;j<2;j++)
            {
                Vector3 last=q;
                for(int i=1;i<=13;i++)
                {
                    float t=i/13f;
                    float a=spin+PI*j+4.48f*t;
                    var next=q+(right*Cos(a)+up*Sin(a))*radius*t;
                    var hue=Color.Lerp(Salt,Rose,t*.96f);
                    Ray(last,next,.019f,.019f,hue,1.17f,1.13f,true,.73f);
                    last=next;
                }
            }
            if(flare<=0)return;
            Star(q,radius*1.62f,Milk,flare,spin);
            for(int j=0;j<3;j++)
            {
                var t=Clamp01(since/11-j*.19f);
                Circle(p+Y*(.073f+.78f*t),.157f+.21f*Fade(t),.05f,Rose,
                    Sin(PI*t)*1.13f,false,spin+j,4.11f,.11f,15);
            }
        }
    }
}
