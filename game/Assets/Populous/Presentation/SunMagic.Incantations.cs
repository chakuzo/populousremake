using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // Let the jade catch the sun at the top of the idle sweep. No
        // surrounding ring, and no pulse at all during the motionless vigil.
        private void StaffGlint(PopulousCharacterView view)
        {
            float t=view.Flourish;
            if(t<.16f || t>=.55f || !view.StaffPoint(view.GroundPosition,out var tip) || !InView(tip))return;
            float peak=SmoothStep(0,1,InverseLerp(.172f,.307f,t))*SmoothStep(0,1,InverseLerp(.528f,.375f,t));
            float light=peak*(.63f+.37f*Cos(30*(t-.303f)));
            float size=Lerp(.089f,.152f,InverseLerp(2.3f,.89f,game.Rig.ZoomScale));
            Glow(tip,size,Mist,light*.72f);
            Glow(tip-forward*.012f,size*.158f,Milk,light*1.4f,1);
            Star(tip-forward*.016f,size*.75f,Salt,light*1.18f,6*t);
        }

        private void Channel(IslandSpell spell,Tribe owner,Vector3 p,float t,Color light,Color hot)
        {
            if(t<0 || t>1.55f || !InView(p))return;
            Vector3 head=game.StaffPoint(owner,p);
            float energy=Out(t)*Fade((t-1)*1.85f);
            float amplitude=.83f+.17f*Sin(now*2.2f);
            // At close range keep the hands and face visible through the flash.
            float size=Lerp(.54f,1,InverseLerp(2.94f,1.12f,game.Rig.ZoomScale));
            float spark=SmoothStep(0,1,InverseLerp(.69f,1,t))*Fade((t-1)*3.6f);
            float strength=energy*(.69f+.31f*size);
            switch(spell)
            {
                case IslandSpell.Lightning:
                    GatheringStorm(head,t,strength,size);
                    break;
                case IslandSpell.Blast:
                case IslandSpell.Firestorm:
                    Stoke(head,t,strength,size);
                    break;
                case IslandSpell.LandBridge:
                case IslandSpell.Earthquake:
                case IslandSpell.Flatten:
                case IslandSpell.Erosion:
                case IslandSpell.Volcano:
                    StoneBeat(p,head,t,strength,light,hot);
                    break;
                case IslandSpell.Whirlwind:
                case IslandSpell.Swamp:
                case IslandSpell.Swarm:
                    Twist(head,t,strength,size,light,hot);
                    break;
                case IslandSpell.GhostArmy:
                case IslandSpell.Teleport:
                case IslandSpell.Armageddon:
                case IslandSpell.AngelOfDeath:
                    Constellation(p,head,t,strength,light,hot);
                    break;
                default:
                    Offer(head,t,strength,size,light,hot);
                    break;
            }
            float radius=.68f*energy*size;
            if(radius<=.395f)Shine(head,.46f,light,1.35f*strength);
            Glow(head,radius,light,(1.36f*amplitude+.42f*spark)*strength);
            Glow(head,.089f*energy*size,hot,1.63f,1);
            Star(head,(.126f+.275f*spark)*energy*size,hot,strength*(.8f+.48f*spark),now*.15f);
        }

        private void GatheringStorm(Vector3 tip,float t,float power,float size)
        {
            for(int i=0;i<4;i++)
            {
                float cycle=Repeat(t*2.35f+i*.276f,1);
                float pulse=power*Sin(PI*cycle);
                Vector3 d=Radial(i*2.4f+t*2.5f);
                Vector3 at=tip;
                float length=(.187f+.33f*cycle)*size;
                Vector3 end=tip+length*(d+Y*(.62f+Sin(i+t*4)));
                for(int j=1;j<=6;j++)
                {
                    float s=j/6f;
                    Vector3 kink=Radial(i*35+j*71+now*6.3f)+Y*Sin(12*j+8*now);
                    Vector3 next=Vector3.Lerp(tip,end,s)+length*.182f*Sin(PI*s)*kink;
                    Ray(at,next,.019f,.012f,Spark,pulse*.68f);
                    Ray(at,next,.0058f,.004f,Salt,pulse);
                    at=next;
                }
                Glow(end,.03f*size,Salt,pulse,1);
            }
        }

        private void Stoke(Vector3 tip,float t,float power,float size)
        {
            for(int j=0;j<14;j++)
            {
                float age=Repeat(t*1.48f+j*.729f,1);
                float a=j*2.4f+age*1.36f;
                Vector3 pos=tip+(Radial(a)*(.074f+age*.16f)+Y*(age*.57f-.124f))*size;
                float strength=Sin(age*PI)*power;
                Ray(pos,pos+(Y*.095f-Radial(a)*.032f)*size,.021f*size,.002f,Sun,strength,0);
                Glow(pos,.021f*size,Milk,strength*1.36f,1);
            }
            for(int j=0;j<4;j++)
            {
                Vector3 flame=tip+Radial(j*1.57f+t*3.7f)*.064f*size+Y*.028f;
                float h=(.086f+.066f*Noise(j+7))*size*power;
                Tile(flame,right*h*.57f,up*h,Flame,power*.83f,8+j*.18f,.68f);
            }
        }

        private void StoneBeat(Vector3 ground,Vector3 tip,float t,float power,Color light,Color hot)
        {
            // As the heel strikes, fans of light run radially along the ground.
            // Keep the contact on the local surface even during a large tilt.
            Vector3 strike=Project(tip);
            float age=Clamp01((t-.91f)*1.8f);
            for(int i=0;i<11;i++)
            {
                float seed=Noise(i+42);
                Vector3 d=Radial(i*2.4f);
                float radius=.36f+seed*.42f;
                float beat=power*Sin(PI*age);
                Vector3 a=Project(strike+d*(radius*age*.48f));
                Vector3 b=Project(strike+d*(radius*age));
                Ray(a,b,.041f,.005f,light,beat,beat*.32f);
                Glow(b+Y*beat*.051f,.024f,hot,beat,1);
                float v=Repeat(t+seed,1);
                Vector3 mote=Project(ground+d*(.28f+radius*.55f))+Y*(v*.23f);
                Tile(mote,right*.018f,up*(.016f+seed*.032f),Sand,power*Sin(PI*v)*.89f,7,.85f);
            }
            if(age>0)Glow(strike,.46f,light,power*Sin(PI*age));
        }

        private void Twist(Vector3 tip,float t,float power,float size,Color light,Color hot)
        {
            // Two strands contract into the tip. Offset the second turn so
            // there is never a hard seam at either end of the helix.
            for(int j=0;j<2;j++)
            {
                Vector3 last=tip;
                for(int i=1;i<=19;i++)
                {
                    float u=i/19f;
                    Vector3 dir=Radial(t*10+j*PI-u*7.6f);
                    var pos=tip+(dir*(.41f*u)+Y*(u*(j==0?.32f:-.233f)))*size;
                    float opacity=power*Sin(u*PI);
                    Ray(last,pos,.024f*size,.023f*size,light,opacity*.74f);
                    if(i%4==0)Glow(pos,.018f*size,hot,opacity,1);
                    last=pos;
                }
            }
        }

        private void Constellation(Vector3 from,Vector3 tip,float t,float power,Color hue,Color hot)
        {
            for(int i=0;i<9;i++)
            {
                float u=Repeat(t*.84f+i*.57f,1);
                var d=Radial(i*2.4f+t*.67f);
                Vector3 ground=Project(from+d*(.24f+.335f*Noise(i+23)));
                Vector3 p=Vector3.Lerp(ground,tip,u*u)+Y*(u*(1-u)*2.4f);
                float shine=power*Sin(PI*u);
                Star(p,.057f,hot,shine,t*(i%2==0?1:-1));
                Glow(p,.125f,hue,shine*.54f);
                Ray(p,p-Y*.18f,.016f,.004f,hue,shine*.59f,0);
            }
        }

        private void Offer(Vector3 tip,float t,float power,float size,Color hue,Color hot)
        {
            for(int i=0;i<10;i++)
            {
                float u=Repeat(t*.82f+i*.39f,1);
                Vector3 d=Radial(i*2.4f+t*1.53f);
                var a=(d*.68f+Y*(Noise(i+61)-.81f))*size;
                var pos=tip+a*(1-u);
                float light=Sin(u*PI)*power;
                Glow(pos,.032f*size,hot,light,1);
                Ray(pos,pos+a*.22f,.018f,.002f,hue,light,0);
                if(i%3==0)Star(pos,.086f*size,hot,light,t);
            }
        }
    }
}
