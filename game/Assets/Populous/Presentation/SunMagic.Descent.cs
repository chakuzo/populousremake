using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color Iris=new(.49f,.14f,1), Azure=new(.081f,.51f,1);
        private static readonly Color Ember=new(.96f,.068f,.013f), Wine=new(.27f,.014f,.047f);

        private void Descent(Spell spell,Vector3 target,float age)
        {
            var cast=spell.Influence;
            var meteor=cast.Meteor;
            bool pass=cast.Model==21;
            float lead=cast.PulseTurn-meteor.StartTurn;
            if(pass)
            {
                // The player may be looking only at the caster, only at the
                // destination or at both. Don't lose the near end on a far cast.
                bool departed=meteor.DepartureSmoke!=null;
                if((age<0 && cast.Caster.IsAlive || departed) && age<12)
                {
                    var here=departed?Ground(meteor.Departure.X,meteor.Departure.Z):Ground(cast.Caster.X,cast.Caster.Z);
                    if(InView(here))Gate(meteor,here,age,lead,true);
                }
            }
            if(!InView(target,.55f))return;
            if(pass)Gate(meteor,target,age,lead,false);
            else Hatch(spell,target,age,lead);
            Shards(meteor,age,pass);
        }

        private void Gate(SpellMeteor meteor,Vector3 target,float age,float lead,bool leaving)
        {
            float remain=Fade(Max(0,age)/(leaving?8:12));
            if(remain<=0)return;
            float energy=Out((age+lead)/Max(1,lead*.79f));
            float flash=Fade(Abs(age-.3f)/2.4f);
            float spin=age*(leaving?.209f:-.229f);
            float expansion=SmoothStep(0,1,energy)*SmoothStep(0,1,remain);
            var hue=leaving?Iris:Azure;
            var basePos=target+Y*.115f;
            float size=expansion*(1+.043f*Sin(age*.8f)+flash*.12f);
            Vector3 normal=Vector3.Cross(right,Y);
            float behind=leaving?SmoothStep(.211f,-.135f,(age+2.17f)/2.17f):.19f;
            var centre=target+Y*.61f+normal*behind;
            var axis=(.65f*Y+.35f*up).normalized;
            var upper=axis*(.842f*Min(1,size*2));
            var side=right*(size*.592f);
            Tile(centre,side,upper,hue,.92f*expansion,leaving?13.5f:13,1);
            Glow(basePos,.97f,hue,.72f*expansion,0,.31f);

            // Motions run in opposite directions. Keep the Shaman readable
            // as the opening contracts into a fine vertical line behind her.
            for(int j=0;j<2;j++)
            {
                var shade=j==0?Ice:Dream;
                float theta=spin+j*PI;
                Circle(target,size*.638f,.052f,shade,remain*energy,true,theta,2.89f,steps:24);
                for(int i=0;i<15;i++)
                {
                    float f=i/14f, a=theta+2.42f*f;
                    var at=centre+(side*Cos(a)+upper*Sin(a))*(.92f+.06f*Sin(f*PI));
                    float strength=Fade(f)*energy*remain;
                    if(i==0)Star(at,.158f,Milk,.99f*strength,spin);
                    else if(i%3==0)Glow(at,.028f,shade,strength,7);
                    float h=a+.173f;
                    var next=centre+(side*Cos(h)+upper*Sin(h))*(.92f+.06f*Sin((f+.071f)*PI));
                    Ray(at,next,.021f,.016f,shade,strength);
                }
            }
            if(flash>0)
            {
                var p=target+Y*.55f;
                Glow(p,1.44f,Dream,flash*1.53f,0,.35f);
                Ray(p-Y*.44f,p+Y*1.71f,.24f,.019f,Ice,flash*1.62f,.02f);
                Star(p,.897f,Salt,flash,-.064f);
            }
            if(age<=0)return;
            Circle(target,.17f+Out(age/7)*.76f,.065f,Ice,Fade(age/8));
            if(leaving)
            {
                for(int i=0;i<meteor.DepartureSmoke.Length;i+=5)
                {
                    var part=meteor.DepartureSmoke[i];
                    var p=High(part.X,part.Z,part.Altitude);
                    float t=age/(6.3f+Noise(i)*5.1f);
                    if(t>=1)continue;
                    var q=Vector3.Lerp(p,centre,t*t)+Y*(.084f+Sin(t*PI)*.48f);
                    Glow(q,.127f+t*.228f,new Color(.18f,.079f,.54f),.51f*Fade(t),9+Noise(i+2)*.8f,.86f);
                    Glow(q+Y*.119f,.035f,Ice,Fade(t),7);
                }
            }
        }

        // Orbs preserve the two spells' real trajectories. Build the streak
        // backwards from the interpolated head, so it never disappears at a tick.
        private void Shards(SpellMeteor meteor,float age,bool pass)
        {
            float t=game.RenderTurnFraction;
            float seen=now-meteor.StartTurn;
            if(seen<=3 || seen>48 || age>28)return;
            float start=SmoothStep(0,1,(seen-3)*1.36f);
            bool rising=now>=meteor.BreakTurn+1f;
            for(int i=0;i<meteor.Orbs.Length;i++)
            {
                var orb=meteor.Orbs[i];
                if(!orb.Visible)continue;
                var prev=meteor.PreviousOrbs[i];
                var a=High(prev.X,prev.Z,prev.Altitude);
                var b=High(orb.X,orb.Z,orb.Altitude);
                var p=Vector3.Lerp(a,b,t);
                if(!InView(p,.13f))continue;
                var v=b-a;
                float random=Noise(meteor.FrameOffsets[i]*37+i);
                float life=start*Fade((age-2)/(4+random*14));
                float energy=life*(.51f+random*.42f);
                if(energy<=.008f)continue;
                if(!rising)v=Vector3.Lerp(v,Vector3.down,.39f);
                var tail=p-v*(.52f+random*.67f);
                Color shade=pass?Color.Lerp(Iris,Ice,random):Color.Lerp(Ember,Sun,random);
                if(pass)
                {
                    Ray(tail,p,.007f,.058f,shade,0,energy*.84f);
                    Glow(p,.188f,shade,energy*.8f);
                    if(i%3==0)Star(p,.098f,Ice,energy,-spin(i));
                    Glow(p,.051f,Salt,energy,7);
                }
                else if(rising)
                {
                    float angle=spin(i)+Sin(now*.514f+i);
                    Cinder(p,angle,.169f+.086f*random,life,random);
                }
                else
                {
                    Ray(tail,p,.01f,.12f,Ember,.02f,energy,true,.54f);
                    Ray(tail,p,.001f,.034f,Sun,0,energy*1.18f);
                    Glow(p,.28f,shade,energy*.94f);
                    Glow(p,.075f,Milk,energy*1.01f,1);
                }
            }
            float spin(int i)=>i*1.75f+age*.17f;
        }


        private void Cinder(Vector3 p,float angle,float size,float alpha,float hue)
        {
            var along=right*Cos(angle)+up*Sin(angle);
            var heat=Color.Lerp(Ember,Sun,hue);
            Chip(p,along,angle,size*.42f,Wine,.81f*alpha);
            Ray(p-along*size,p,.011f,.044f,Ember,0,alpha*.81f);
            Glow(p+along*(size*.18f),size*.42f,heat,alpha);
            Glow(p,size*.11f,Milk,alpha*.94f,1);
        }

        private void Hatch(Spell s,Vector3 target,float age,float lead)
        {
            float heat=Out((age+lead)*.159f)*Fade(age/14);
            if(heat<=0)return;
            float flash=Fade(Abs(age)/3.15f);
            float fall=now-s.Impact;
            var hot=target+Y*.15f;
            float dive=Out((fall-2)/1.26f)*Fade(age+1);
            if(dive>0)
            {
                // Ball of cinders travelling at the centre of the falling shell.
                var core=High(target.x,target.z,2048-256*(fall-2)+255);
                var flick=core+Y*1.79f;
                Glow(core,.897f,Wine,dive,1,.94f);
                Glow(core,1.39f,Ember,dive*.89f);
                Chip(core,Vector3.down,age*.149f,.517f,new Color(.25f,.017f,.044f),dive);
                Ray(flick,core,.054f,.81f,Ember,.039f,dive*.91f,false,.53f);
                for(int j=0;j<6;j++)
                {
                    float w=age*.173f+j*Tau/6;
                    var f=core+Radial(w)*.454f;
                    var end=f+Y*(.87f+Noise(j)*1.39f)-Radial(w+.72f)*.294f;
                    Ray(f,end,.16f,.01f,Ember,dive,.05f,true,.49f);
                    Ray(f,end,.062f,.003f,Sun,dive*1.18f,.01f);
                }
            }
            Glow(hot,1.51f,Ember,heat*.73f);
            var waves=s.Influence.Meteor.WaveTurns;
            for(int j=0;j<waves.Count;j++)
            {
                float t=(now-waves[j])/7;
                Circle(target,.15f+3.15f*Out(t),.102f,Ember,Fade(t)*.85f,steps:54);
            }
            // A flare of sparks blows out of the shell on the first wingbeat.
            float spread=Out((age+4)/7);
            float colour=SmoothStep(0,1,(age+4)*.38f)*Fade((age-.35f)/7);
            for(int j=0;j<9;j++)
            {
                float u=j/8f;
                float a=1.481f-u*spread*1.66f+.035f*Sin(j+age);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var d=right*(Cos(a)*sign)+Y*Sin(a);
                    var p=hot+forward*.383f+d*(.627f+.428f*spread+.273f*Sin(PI*u))+Y*.19f;
                    var end=p+d*(.17f+.41f*spread);
                    Ray(hot,end,.071f,.115f,Ember,colour*.96f,colour*.34f);
                    Cinder(p,a*sign+(sign<0?PI:0),.191f,colour,.3f+.61f*Sin(u*PI));
                }
            }
            if(flash>0)
            {
                Glow(hot,2.47f,Sun,1.25f*flash);
                Star(hot+Y*.189f,1.54f,Milk,1.75f*flash,.069f);
            }
            if(age>=0)
            {
                Circle(target,.31f+1.82f*Out(age/7),.093f,Sun,Fade(age/7));
                Burst(hot,age,s.Seed,Ember,Sun,1.18f,38);
                for(int i=0;i<13;i++)
                {
                    float t=age/(9f+Noise(i)*5);
                    if(t>=1)continue;
                    var p=Project(hot+Radial(i*2.4f)*(.44f+Out(t)*1.79f),.14f+.61f*t);
                    Glow(p,.41f+.43f*t,Wine,Fade(t)*.88f,9+.62f*Noise(i+5),1);
                }
            }
        }
    }
}
