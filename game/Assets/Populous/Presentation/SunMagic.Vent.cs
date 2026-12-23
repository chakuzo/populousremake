using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // Before the caldera lifts, a copper glow breaks through the ground.
        // The blast is a separate phase. Keeping the ash moving outward lets
        // the player see rocks leaving the vent and the first channel forming.
        private void Caldera(Vector3 p,float age,int seed)
        {
            float charge=SmoothStep(0,1,age/55);
            float open=SmoothStep(0,1,(age-71)/37);
            float cool=SmoothStep(1,0,(age-131)/69);
            if(age<=123)
            {
                float flare=SmoothStep(1,0,(age-85)/38);
                for(int i=0;i<8;i++)
                {
                    int k=seed+i*7;
                    var d=Radial(i*Tau/8+Noise(k)*.57f);
                    float growth=Out((age-Noise(k+1)*16)/68);
                    Crack(p,d,1.63f+1.94f*Noise(k+2),growth,flare*(.17f+.83f*growth),k,14);
                }
                Glow(p+Y*.09f,1.54f+1.19f*charge,Flame,flare*charge*1.19f,0,.52f);
                for(int i=0;i<21;i++)
                {
                    int k=seed+i*31;
                    var d=Radial(i*2.4f);
                    float t=Repeat(age*.067f+Noise(k),1);
                    var a=Project(p+d*((1.17f+Noise(k+1))*charge+.45f*t));
                    var scale=Sin(PI*t)*flare*charge;
                    Chip(a+Y*(Sin(PI*t)*(.16f+.36f*Noise(k+4))),d,t*4+i,.112f*scale,Ash,scale);
                    Glow(a,.31f+.42f*t,Sienna,scale*.41f,9.12f,1);
                }
            }
            float pressure=SmoothStep(0,1,(age-19)/41)*cool;
            if(pressure<.001f)return;
            var ash=new Color(.19f,.165f,.198f);
            for(int i=0;i<44;i++)
            {
                int k=seed+i*29;
                float t=Repeat((age-35)*(.020f+.017f*Noise(k+9))+i*.618f,1);
                var d=Radial(i*2.411f+age*.027f+2.1f*t);
                float spread=.21f+(.38f+Noise(k+2))*t+open*.66f;
                var q=p+d*spread+Y*(t*(2.9f+3.5f*pressure));
                q+=new Vector3(.83f,.0f,.32f)*(t*t*2.13f);
                Color hue=Color.Lerp(new Color(.51f,.112f,.027f),Coal,SmoothStep(0,1,t*4.1f));
                hue=Color.Lerp(hue,ash,Clamp01((t-.34f)*1.44f));
                float strength=pressure*Sin(PI*t)*(.47f+.3f*Noise(k+4));
                float rad=.43f+.84f*t;
                Glow(q,rad,hue,strength,9+.57f*Noise(k),1);
            }
            float fire=Clamp01(pressure*(.42f+open));
            Glow(p+Y*.42f,1.47f,Flame,pressure*1.45f,0,.53f);
            for(int j=0;j<6;j++)
            {
                var d=Radial(j*2.42f+.028f*age);
                var q=Project(p+d*(.38f+.53f*open));
                FireCone(q,1.25f+.95f*open,fire*(.83f+.17f*Sin(j+age*.71f)),seed+j*71,false);
            }
            for(int i=0;i<43;i++)
            {
                int k=seed+i*37;
                float t=Repeat(age*(.034f+.028f*Noise(k+7))+Noise(k+1),1);
                var d=Radial(i*2.417f);
                float arc=(.61f+.8f*Noise(k+2))*(.38f+1.91f*open);
                var q=p+d*((.3f+1.91f*t)*Noise(k)) + Y*(4*t*(1-t)*arc);
                float r=.021f+.064f*Noise(k+4);
                float power=Sin(t*PI)*pressure;
                Glow(q,r*5.22f,Flame,1.1f*power);
                Glow(q,r,Sun,1.56f*power,1);
                if(i%3==0)Chip(q,d,k%37+t*7,r*.91f,Coal,power);
            }
        }
    }
}
