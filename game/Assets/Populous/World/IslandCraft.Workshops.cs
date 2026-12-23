using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Nested, curved flame tongues share one mesh. The shader holds
        // their roots in the bowl and flutters the thin tips independently.
        private void FireBowl(Vector3 at,float radius,int tongues)
        {
            Beam(at-Up*.012f,at+Up*(radius*.126f),radius,radius*.916f,C(0xff8337,177),12);
            for(int j=0;j<tongues;j++)
            {
                float a=Tau*j/tongues;
                var ray=Around(a);var across=Vector3.Cross(ray,Up);
                float h=radius*Rand(.47f,1.165f);
                var baseAt=at+ray*radius*Rand(.05f,.516f);
                var axis=East*Rand(.141f,.32f)+ray*.087f;
                float width=radius*Rand(.203f,.395f);
                Vector3 Spine(float t)=>baseAt+h*(Up*t+axis*(t*t)+
                    across*(.147f*t*Sin(t*6.3f+a))+ray*(.092f*Sin(t*5.7f)));
                Vector3 Side(int k,float t)
                {
                    float twist=Tau*k/5+t*.82f;
                    var side=across*Sin(twist)+ray*Cos(twist);
                    float taper=(1-t*t)*(1-t*.693f);
                    return Spine(t)+side*(width*taper);
                }
                for(int layer=0;layer<6;layer++)
                {
                    Color32 Heat(int i)
                    {
                        int ink=i switch
                        {
                            0=>0xffed91,1=>0xffc138,2=>0xff9519,3=>0xff7c13,
                            4=>0xff510c,5=>0xf13908,_=>0xd53014
                        };
                        return Tone(C(ink,(byte)(181+2*i)),.887f+.109f*Sin(4*a+i*.53f));
                    }
                    var low=Heat(layer);
                    var high=Heat(layer+1);
                    float t=layer/6f,u=(layer+1)/6f;
                    for(int k=0;k<5;k++)
                    {
                        var l=Side(k,t);
                        var r=Side(k+1,t);
                        if(layer==5)Tri(l,r,Spine(1),low,low,high);
                        else Quad(l,r,Side(k+1,u),Side(k,u),low,high);
                    }
                }
            }
        }

        private void SailBulb(Vector3 p,float r,int count)
        {
            Vector3 Globe(float v,float a) => p+r*(Around(a)*Cos(v)+Up*(Sin(v)*1.101f));
            for(int i=0;i<count;i++)
            {
                float a=Tau*i/count,b=Tau*(i+1)/count;
                for(int j=0;j<9;j++)
                {
                    float f=PI*(j/10f-.41f),g=f+PI*.1f;
                    var v=Globe(f,a);var w=Globe(f,b);var x=Globe(g,b);var y=Globe(g,a);
                    var tone=j==0 || j==8 ? Brass : j==4 ? Gold : (i%2==0 ? dye : braid);
                    Quad(v,w,x,y,Tone(tone,.85f),Tone(tone,1.11f));
                    if(j==3 || j==5)
                    {
                        Vector3 mid=(j==3 ? (v+w) : (x+y))*.5f;
                        Vector3 Out(Vector3 pt)=>p+(pt-p)*1.018f;
                        Tri(Out(j==3 ? x:v),Out(j==3 ? y:w),Out(mid),Gold);
                    }
                    if(i%2==0 && count>=16)
                        Beam(v,y,.015f,.016f,Brass,4,.1f,false);
                }
            }
            Beam(p+Up*(r*1.022f),p+Up*(r*1.115f),r*.297f,r*.137f,Gold,9);
            Beam(p-Up*(r*1.08f),p-Up*(r*.952f),r*.24f,r*.308f,Rosewood,9);
        }

        private void Cage()
        {
            RoundBase(Vector3.zero,1.183f,12,.21f);
            for(int i=0;i<16;i++)
            {
                var d=Around(Tau*i/16);
                var side=Around(Tau*(i+1)/16);
                // Keep opposed braces upright longest, then the lower band.
                int bar=i%4==0 ? 0 : (i%2==0 ? 1 : (i*5%3)+1);
                Part(bar,()=>
                {
                    Beam(d*1.118f,d*.993f+Up*1.661f,.063f,.047f,Slate,6);
                    Beam(d*1.103f+Up*.22f,d*1.096f+Up*.317f,.089f,.087f,Brass,6);
                });
                Part(i%2==0?3:4,()=>Beam(d*.993f+Up*1.65f,d*.183f+Up*2.013f,.066f,.044f,Rock,6));
                Part(i%4==1?3:2,()=>Strut(d*1.022f+Up*1.48f,side*1.022f+Up*1.48f,.089f,Rosewood));
                Part(i%4==0?0:1,()=>Strut(d*1.105f+Up*.415f,side*1.105f+Up*.415f,.049f,Brass));
            }
            Part(3,()=>
            {
                Beam(Up*1.873f,Up*2.157f,.389f,.285f,dye,8);
                Beam(Up*2.159f,Up*2.247f,.34f,.279f,Gold,8);
            });
            Part(4,()=>SunWheel(-North*1.093f+Up*1.467f,.302f,false,braid));
        }
    }
}
