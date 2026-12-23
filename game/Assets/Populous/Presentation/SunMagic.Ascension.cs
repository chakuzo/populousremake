using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // An opening wave pushes the sparks outward. Three twisting ribbons
        // then pull the colour back through the Shaman's staff and up.
        private void RiseOfLight(Vector3 foot,float age,SimUnit unit,Color hue)
        {
            bool close=unit.Tribe==sim.Viewer || unit.FatalAttacker==sim.Viewer;
            float size=close?1:.68f;
            float life=Out(age/1.5f)*Fade((age-11)/17);
            float flash=Fade(age/10);
            var pearl=Color.Lerp(hue,Milk,.69f);
            var root=foot+Y*.17f;
            float radius=(.15f+2.47f*Out(age/17))*size;
            if(age<18)
            {
                float wave=Fade(age/18);
                Circle(foot,radius,.031f+.154f*wave,hue,1.47f*wave);
                Circle(foot,radius-.118f,.034f,Milk,.83f*wave);
                if(close)Burst(root+Y*.29f,age,unit.SoulStart,hue,pearl,1.25f,27,.56f);
            }

            float height=size*(.65f+5.19f*Out(age/12));
            var top=root+Y*height;
            Ray(root,top,.47f*size,.8f*size,hue,.61f*life,0);
            Ray(root,top,.11f*size,.037f*size,pearl,.97f*life,0);
            Glow(root+Y*.52f,1.34f*size,hue,.75f*life);
            Star(root+Y*.68f,1.97f*size,Milk,1.23f*flash,age*.083f);
            var seed=unit.SoulStart;
            int trails=close?3:2;
            for(int j=0;j<trails;j++)
            {
                var previous=root;
                float phase=Tau*j/trails+age*.32f;
                float travel=Clamp01((age-2-j)/18);
                for(int k=0;k<=22;k++)
                {
                    float u=k/22f;
                    float h=travel*(.35f+.65f*u);
                    float width=size*(.125f+(.7f+.24f*Sin(1.4f*j))*Sin(h*PI))*(1-.37f*h);
                    float angle=phase+7.6f*h;
                    var p=root+Y*(h*height)+Radial(angle)*width;
                    float ink=life*Sin(PI*u)*Out(travel*5);
                    if(k>0)
                    {
                        Ray(previous,p,.087f*size,.083f*size,hue,1.15f*ink);
                        Ray(previous,p,.018f,.016f,pearl,.87f*ink);
                    }
                    previous=p;
                }
                Glow(previous,.43f*size,hue,life);
                Star(previous,.32f*size,pearl,.89f*life,phase);
            }
            if(!close)return;
            for(int i=0;i<30;i++)
            {
                float t=(age-4-Noise(seed+71*i)*6)/(11+Noise(seed+51*i)*7);
                if(t<0 || t>1)continue;
                float a=i*2.39996f+age*.08f;
                float f=Sin(PI*t);
                var p=root+Radial(a)*(.37f+Noise(seed+i)*1.46f)*f+Y*(height*(.12f+.97f*t));
                Ray(p,p-Y*(.1f+.25f*t),.012f,.026f,hue,1.46f*f,0);
                Glow(p,.068f,pearl,1.27f*f,1);
            }
        }
    }
}
