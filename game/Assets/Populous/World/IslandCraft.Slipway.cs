using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Positive local Z points out to sea. Keep the two passages open
        // and build the ribs, keel cradle and winch into the same workshop.
        private void Slipway(bool upgraded)
        {
            var c=North*.412f;
            var reed=C(0xd2b17a,201);
            var plaster=C(0xc79e76,221);
            const float run=3.83f,rail=.471f;
            const float drop=2.53f;
            Vector3 Bed(float z)=>c+North*z+Up*(.183f-.033f*Max(0,z-.72f)-.196f*Max(0,z-drop));
            Vector3 Side(float a)=>Rounded(a,1.168f,.981f,3.017f);
            float Rise(float a)
            {
                float cos=Cos(a);
                if(cos>-.668f)return 0;
                float x=Sin(a)/.689f;
                return Pow(Max(0,1-x*x),1.27f);
            }
            Vector3 Eave(float a,float t)
            {
                float gate=Rise(a);
                float height=.741f+.883f*t+.181f*Sin(PI*t)+.574f*gate*(1-t)*(1-t);
                var arch=North*(gate*.251f*(1-t));
                return c+Rounded(a,Lerp(1.397f,.138f,t),Lerp(1.171f,.128f,t),2.935f-.83f*t)
                    +arch+Up*height;
            }
            // Boarded floor is recessed inside the workshop walls. The
            // cross ties run into the sea on a shallow falling gradient.
            Part(0,()=>
            {
                for(int j=-5;j<=5;j++)
                {
                    float offset=j*.17f;
                    var at=c+North*offset;
                    var halfSpan=Lerp(1.149f,.734f,Pow(Abs(j)*.2f,3));
                    Box(at-Up*.059f,East*halfSpan,Up*.121f,North*.083f,Tone(Trunk,Rand(.89f,1.16f)));
                }
                for(int j=0;j<=13;j++)
                {
                    var p=Bed(.504f+j*.244f);
                    Box(p-Up*.033f,East*.564f,Up*.036f,(North-Up*.081f)*.053f,Tone(Rib,Rand(.94f,1.19f)));
                }
            });
            for(int sign=-1;sign<=1;sign+=2)
            {
                var outward=East*sign;
                for(int j=0;j<12;j++)
                {
                    float a=sign*Lerp(.258f,2.523f,j/12f),b=sign*Lerp(.258f,2.523f,(j+1)/12f);
                    var p=c+Side(a);var q=c+Side(b);
                    var u=c+Side(a)*.953f+Up*(.846f+.357f*Rise(a));
                    var v=c+Side(b)*.953f+Up*(.846f+.357f*Rise(b));
                    Part(1,()=>
                    {
                        Quad(p-Up*.37f,q-Up*.37f,q+Up*.145f,p+Up*.145f,Trunk,Tone(Rib,.769f));
                        if(j%3==0)Beam(p-Up*.161f,u,.043f,.032f,Trunk,7);
                        if(j==2 || j==8 || j==10)Lump(p+Up*.056f,new(.097f,.094f,.163f),Rock,6);
                    });
                    Part(2,()=>
                    {
                        Quad(p+Up*.143f,q+Up*.143f,v,u,Tone(plaster,.734f),plaster);
                        Strut(u,v,.054f,Rib);
                        if(j!=1 && j!=7 && j!=10)return;
                        var d=(p+q-2*c).normalized;
                        var mid=(p+q)*.5f;
                        Oculus(mid+Up*.466f,d,.082f,true);
                        var axis=Across(d);
                        Chevron(mid+Up*.235f+d*.01f,axis*.096f,Up*.055f,dye,true);
                    });
                }
                Part(2,()=>
                {
                    // Side loading shutters, with a diagonal wood brace.
                    var q=c+outward*1.16f-North*.061f;
                    Box(q+Up*.394f,outward*.021f,Up*.328f,North*.278f,Char);
                    for(int j=-3;j<=3;j++)
                        Box(q+Up*.381f+outward*.039f+North*(j*.074f),outward*.021f,Up*.308f,North*.034f,
                            Tone(Trunk,Rand(.931f,1.31f)));
                    var k=q+outward*.069f;
                    Strut(k+Up*.094f-North*.25f,k+Up*.614f+North*.25f,.023f,Rib);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var p=k+North*(j*.276f);
                        Beam(p-Up*.023f,p+Up*.732f,.041f,.032f,Trunk,6);
                    }
                });
                Part(1,()=>
                {
                    var shift=outward*rail;
                    Strut(Bed(-.345f)+shift,Bed(.717f)+shift,.043f,Trunk);
                    Strut(Bed(.717f)+shift,Bed(drop)+shift,.05f,Trunk);
                    Strut(Bed(drop)+shift,Bed(run)+shift,.05f,Trunk);
                    Strut(Bed(.717f)+shift+Up*.045f,Bed(drop)+shift+Up*.045f,.023f,Cord);
                    Strut(Bed(drop)+shift+Up*.045f,Bed(run)+shift+Up*.045f,.023f,Cord);
                    for(int j=0;j<5;j++)
                    {
                        var q=Bed(1.102f+.47f*j)+shift;
                        Beam(q-Up*.732f,q-Up*.044f,.047f,.045f,Char,6);
                    }
                });
                Part(2,()=>
                {
                    var foot=c+outward*.724f+North*.923f;
                    Beam(foot-Up*.152f,foot+Up*.869f,.11f,.083f,Trunk,9);
                    Binding(foot+Up*.526f,foot+Up*.593f,.101f,Cord);
                    var post=Bed(1.931f)+outward*.813f;
                    Beam(post-Up*.786f,post+Up*.421f,.067f,.056f,Trunk,7);
                    Binding(post+Up*.277f,post+Up*.359f,.079f,Cord);
                    var start=foot+Up*.575f;
                    for(int k=1;k<=9;k++)
                    {
                        float t=k/9f;
                        var end=Vector3.Lerp(foot+Up*.575f,post+Up*.313f,t)-Up*(.184f*Sin(PI*t));
                        Beam(start,end,.012f,.012f,Cord,5,.07f,false);
                        start=end;
                    }
                });
            }
            Part(2,()=>
            {
                Lintel(c-North*.954f+Up*.057f,.322f,.661f,.383f);
                for(int s=-1;s<=1;s+=2)
                {
                    var p=c+East*(s*.344f)-North*1.197f;
                    Beam(p-Up*.165f,p+Up*.734f,.041f,.032f,Trunk,6);
                    Binding(p+Up*.522f,p+Up*.602f,.045f,dye);
                }
                Stairs(c-North*1.374f,.289f,.084f,2,.173f);
                // Wide laminated arch. A second recessed curve is visible
                // beneath the turned-up lip from across the water.
                Vector3 Arch(float a,float z)=>c+East*(.731f*Cos(a))+Up*(.737f+.469f*Sin(a))+North*z;
                for(int k=0;k<18;k++)
                {
                    var l=Arch(k*PI/18,.959f);var r=Arch((k+1)*PI/18,.959f);
                    Beam(l,r,.079f,.077f,Rib,7,.033f,false);
                    Beam(l-North*.382f,r-North*.382f,.056f,.053f,Trunk,6,.051f,false);
                    if(k%3==0)Strut(l,l-North*.455f,.031f,Trunk);
                    Quad(l+Up*.037f,r+Up*.037f,r+Up*.229f,l+Up*.229f,Trunk,plaster);
                }
            });
            Thatch(3,40,6,reed,Eave,.026f,.058f);
            Part(3,()=>
            {
                for(int j=-5;j<5;j++)
                {
                    var l=Eave(PI+j*Tau/40,0);
                    var r=Eave(PI+(j+1)*Tau/40,0);
                    var backL=l-North*.443f-Up*.075f;
                    var backR=r-North*.443f-Up*.075f;
                    Quad(l-Up*.042f,r-Up*.042f,backR,backL,Trunk);
                    Beam(l-Up*.052f,r-Up*.052f,.023f,.024f,Rib,5,.08f,false);
                }
            });
            Part(4,()=>
            {
                // Unfinished frame on its cradle, distinct from a crewed boat.
                Strut(Bed(-.284f)+Up*.106f,Bed(1.546f)+Up*.106f,.043f,Rib);
                for(int k=0;k<7;k++)
                {
                    float t=k/6f;
                    var p=Bed(.041f+t*1.312f)+Up*.109f;
                    float width=.219f+Sin(PI*t)*.15f;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var d=East*sign*width;
                        var bend=p+d*.744f+Up*.087f;
                        var end=p+d+Up*(.218f+.068f*t*t);
                        Beam(p,bend,.027f,.022f,Cord,5);
                        Beam(bend,end,.023f,.019f,Cord,5);
                        if(k>0)
                        {
                            var previous=Bed(.041f+(t-1f/6)*1.312f)+Up*.109f;
                            float prev=.219f+Sin(PI*(t-1f/6))*.15f;
                            Strut(end,previous+East*sign*prev+Up*(.218f+.068f*Pow(t-1f/6,2)),.019f,Rib);
                        }
                    }
                }
                var peak=c+Up*1.632f;
                Beam(peak-Up*.059f,peak+Up*.022f,.306f,.179f,dye,24);
                Beam(peak+Up*.016f,peak+Up*.061f,.197f,.103f,reed,20);
                if(!upgraded)return;
                var basePoint=Bed(.899f)+East*.848f;
                Beam(basePoint,basePoint+Up*1.498f,.058f,.046f,Trunk,8);
                var tip=basePoint+Up*1.455f+North*1.01f-East*.431f;
                Strut(basePoint+Up*1.455f,tip,.051f,Rib);
                Beam(basePoint+Up*.816f,tip-North*.231f,.041f,.031f,Trunk,6);
                Beam(tip,tip-Up*.886f,.014f,.014f,Cord,5);
            });
        }
    }
}
