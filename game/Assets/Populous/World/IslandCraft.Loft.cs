using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // The landing circle is deliberately empty at the centre. Only
        // an actual, crewable balloon may occupy the mooring.
        private void Loft(bool upgraded)
        {
            var c=East*.292f;
            var stone=C(0x9e9180,221);
            Part(0,()=>Beam(c-Up*.351f,c+Up*.111f,1.351f,1.326f,stone,32));
            Part(0,()=>
            {
                for(int i=0;i<6;i++)
                {
                    var p=c-North*(1.791f-i*.121f)+Up*(i*.022f+.027f);
                    Box(p,East*Rand(.373f,.419f),Up*.039f,North*.059f,Tone(Rib,Rand(.844f,1.157f)));
                }
                for(int i=-1;i<=1;i+=2)
                    Strut(c+East*(.298f*i)-North*1.801f,c+East*(.298f*i)-North*1.138f+Up*.123f,.047f,Trunk);
            });
            for(int j=0;j<3;j++)
            {
                int n=j switch {0=>22,1=>19,_=>23};
                for(int i=0;i<n;i++)
                {
                    float a=Lerp(.317f,Tau-.317f,(i+.5f)/n);
                    var d=Radial(a);
                    float h=j==2?.077f:.137f;
                    var p=c+d*1.247f+Up*(.06f+j*.133f+h*.5f);
                    var span=3.541f/n;
                    Part(1,()=>
                    {
                        var cut=Tone(stone,Rand(.759f,1.156f));
                        var s=Across(d);
                        var r=j==2?.121f:.099f;
                        var up=Up*Rand(h*.45f,h*.527f);
                        // Wedge-shaped fieldstone. Weather the upper corners
                        // so individual blocks catch the light at low sun.
                        var left=p-s*span+d*r;var right=p+s*span+d*r;
                        var l=p-s*(span*.819f)-d*r;
                        var q=p+s*(span*.819f)-d*r;
                        var fall=up*.562f-d*.018f;
                        Quad(left-up,right-up,right+fall,left+fall,Tone(cut,.658f),cut);
                        Quad(left+fall,right+fall,right+up-d*.026f,left+up-d*.026f,cut,Tone(cut,1.114f));
                        Quad(l-up,q-up,q+up,l+up,Tone(cut,.769f),cut);
                        Quad(l+up,q+up,right+up-d*.026f,left+up-d*.026f,Tone(cut,1.05f));
                        Quad(l-up,left-up,left+fall,l+up,Tone(cut,.824f));
                        Quad(q-up,right-up,right+fall,q+up,Tone(cut,.82f));
                    });
                }
            }
            for(int j=0;j<=10;j++)
            {
                var d=Radial(Lerp(.291f,Tau-.291f,j/10f));
                var p=c+d*1.331f;
                Part(2,()=>
                {
                    Beam(p-Up*.139f,p+Up*.651f,.047f,.04f,Trunk,6);
                    Binding(p+Up*.465f,p+Up*.557f,.051f,Cord);
                });
            }
            var store=c-East*1.612f+North*.396f;
            RoundRoom(store,.616f,.782f,.23f,Earth,16);
            Thatch(3,20,3,Tone(Rush,1.041f),(a,t)=>store+Radial(a)*Lerp(.773f,.093f,t)+Up*(.721f+.608f*t));
            Part(2,()=>
            {
                Roundel(store+Up*.389f,.613f,.996f,.242f,0);
                Roundel(store+Up*.392f,.615f,-1.11f,.225f,0);
                for(int i=0;i<12;i++)
                {
                    var v=c+Up*.11f+Radial(PI*(i/6f))*.849f;
                    Lump(v,new Vector3(.112f,.024f,.128f),Tone(Earth,Rand(.829f,1.174f)),5);
                }
                for(int i=-1;i<=1;i+=2)
                {
                    // A painted border on the two front wedges.
                    for(int j=0;j<3;j++)
                    {
                        var d=Radial(i*(.538f+.249f*j));
                        Chevron(c+d*1.347f+Up*.217f,Across(d)*.119f,Up*.077f,dye,true);
                    }
                }
            });
            Part(3,()=>
            {
                var p=store+Up*1.304f;
                Beam(p-Up*.066f,p+Up*.098f,.161f,.078f,Rib,8);
                for(int i=0;i<6;i++)
                {
                    var v=Radial(Tau*i/6);
                    Beam(p+v*.032f,p+v*.111f+Up*.197f,.021f,.014f,Trunk,5);
                }
                Binding(p+Up*.073f,p+Up*.109f,.1f,Cord);
            });
            Part(4,()=>
            {
                // Rolls of linen, wicker panniers and neatly coiled tether.
                for(int i=0;i<4;i++)
                {
                    var start=c+North*(.81f-.16f*(i%3))+East*.194f+Up*(i==3?.318f:.188f);
                    var end=start-East*.769f;
                    var fabric=i switch {0=>dye,1=>C(0xa34721,231),2=>braid,_=>C(0xce8243,231)};
                    Beam(start,end,.081f,.078f,fabric,9);
                    for(int j=1;j<3;j++)
                    {
                        var q=Vector3.Lerp(start,end,j==1?.153f:.849f);
                        Beam(q-East*.011f,q+East*.011f,.084f,.084f,Cord,9);
                    }
                }
                for(int j=0;j<3;j++)
                {
                    var p=c+Radial(1.507f+j*.282f)*.931f+Up*.123f;
                    Beam(p,p+Up*.256f,.102f,.135f,Rib,10);
                    Beam(p+Up*.249f,p+Up*.266f,.144f,.143f,Cord,10);
                    Beam(p+Up*.266f,p+Up*.271f,.119f,.117f,Char,10);
                    for(int i=0;i<6;i++)
                    {
                        var d=Radial(Tau*i/6);
                        Beam(p+d*.105f,p+d*.139f+Up*.243f,.009f,.01f,Trunk,4,.04f,false);
                    }
                }
                Vector3 coil=c-East*.847f-North*.403f+Up*.139f;
                for(int i=0;i<48;i++)
                {
                    Vector3 Coil(int k)=>coil+Radial(k*Tau/16)*(.098f+.00247f*k);
                    Beam(Coil(i),Coil(i+1),.019f,.019f,Cord,4,.073f,false);
                }
                var mast=c+East*.773f+North*.863f;
                Standard(mast,1.161f,.485f);
                if(upgraded)Standard(c-East*.915f+North*.781f,.913f,.412f);
            });
            Part(4,()=>
            {
                // A half-woven cradle with its bridle hanging from a post.
                var p=c+East*.719f-North*.437f+Up*.111f;
                for(int row=0;row<6;row++)
                {
                    var a=p+Up*(.033f*row);
                    float r=.146f+row*.011f;
                    Course(a,a+Up*.038f,r,r+.014f,13,row%2==0?Rib:Cord);
                }
                Beam(p,p+Up*.031f,.159f,.147f,Trunk,12);
                var end=c+Radial(1.061f)*1.328f+Up*.592f;
                for(int k=0;k<8;k++)
                {
                    var d=Radial(k*Tau/8);
                    var u=p+d*.218f+Up*.23f;
                    Beam(p+d*.159f,u,.012f,.014f,Trunk,5);
                    if(k%2!=0)continue;
                    var m=Vector3.Lerp(u,end,.5f)-Up*.074f;
                    Beam(u,m,.009f,.008f,Cord,5);
                    Beam(m,end,.008f,.009f,Cord,5);
                }
                for(int j=0;j<2;j++)
                {
                    var a=c+Radial(.291f+j*.57f)*1.331f+Up*.499f;
                    var b=c+Radial(.861f+j*.57f)*1.331f+Up*.499f;
                    for(int k=0;k<6;k++)
                    {
                        Vector3 Rope(float t)=>Vector3.Lerp(a,b,t)-Up*(.098f*Sin(PI*t));
                        Beam(Rope(k/6f),Rope((k+1f)/6f),.017f,.017f,Cord,5,.07f,false);
                    }
                }
            });
        }
    }
}
