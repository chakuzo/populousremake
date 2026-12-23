using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void Aegis(SimUnit unit, Vector3 heart)
        {
            float dt=now-unit.ReflectedTurn;
            float hit=Fade(dt/5.62f);
            float begin=unit.SpellContactModel==19?now-unit.SpellContactTurn:100;
            float grow=Out(begin/3.78f);
            float shimmer=Clamp01((48-unit.ShieldEnds+now)/48);
            float size=(unit.Role==UnitRole.Shaman?.624f:.463f)*(.86f+.14f*grow+.159f*hit);
            Color tone=sim.OnShores?SoulLight(unit.DisplayTribe):(int)unit.DisplayTribe switch
            {
                1=>new Color(1,.193f,.068f), 2=>Sun, 3=>new Color(.184f,1,.409f), _=>Ice
            };
            float phase=now*.173f;
            float strength=.831f+.067f*Sin(phase)+.21f*hit-.3f*shimmer*(1+Cos(now*.935f));
            Glow(heart,size,tone,strength,16+hit*.78f,.39f);
            var edge=heart+Y*(.44f*size*Sin(phase*.47f));
            float radius=Sqrt(Max(0,size*size-(edge-heart).sqrMagnitude));
            for(int j=0;j<2;j++)
            {
                float ang=-phase+j*PI;
                Circle(edge,radius,.017f,tone,strength*.76f,false,ang,2.4f,0,16);
                var glint=edge+Radial(ang+1.03f)*radius;
                Star(glint,.053f,Salt,strength*.65f,ang);
            }
            Star(heart+size*(up*.711f-right*.448f),size*.331f,Salt,strength*.89f,-.21f);
            if(dt>9 || dt<0)return;

            // The flash follows the protected follower. Its fan points into
            // the new trajectory, including a second consecutive reflection.
            var aim=new Vector3(unit.ReflectedX,0,unit.ReflectedZ).normalized;
            var side=Vector3.Cross(Y,aim);
            var p=heart+aim*(size*.91f)+Y*.056f;
            float life=Fade(dt/8);
            Glow(p,.72f,tone,hit*1.39f);
            Glow(p,.16f,Milk,hit*1.51f,1);
            Star(p,.61f,Salt,hit*1.19f,.36f);
            for(int i=0;i<3;i++)
            {
                float t=(dt-.69f*i)/4.15f;
                if(t<0 || t>=1)continue;
                float angle=t*.74f+i*Tau/3;
                float r=(.27f+Out(t)*.71f);
                var prev=p+aim*t*.61f+(side*Cos(angle)+Y*Sin(angle))*r;
                for(int j=1;j<=24;j++)
                {
                    angle+=Tau/24;
                    var next=p+aim*t*.61f+(side*Cos(angle)+Y*Sin(angle))*r;
                    Ray(prev,next,.041f,.041f,i==0?Salt:tone,Fade(t)*1.26f);
                    prev=next;
                }
            }
            for(int j=0;j<16;j++)
            {
                float theta=2.412f*j;
                float t=Clamp01(dt/(3.68f+Noise(j)*4.15f));
                if(t>=1)continue;
                var drift=(side*Cos(theta)+Y*Sin(theta))*.43f;
                var direction=aim*(.25f+Noise(j+41))+drift;
                var q=p+direction*(1.26f*Out(t))-Y*(.447f*t*t);
                Ray(q-direction*life*.22f,q,.007f,.023f,Salt,0,Fade(t)*1.27f);
            }
        }
    }
}
