using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // The lowest of the schools is hidden in a living roof. The
        // half-cell pivot is supplied once by the site, including on turns.
        private void Pavilion()
        {
            var loam=C(0x8e725a,221);
            var thatch=C(0x918168,201);
            Part(0,()=>Beam(-Up*.332f,Up*.054f,.769f,.764f,Trunk,18));
            Part(1,()=>
            {
                Course(-Up*.121f,Up*.56f,.795f,.768f,20,loam,.39f);
                Box(-North*.215f+Up*.372f,East*.384f,Up*.361f,North*.028f,Inside);
                Box(Up*.054f-North*.648f,East*.294f,Up*.037f,North*.331f,Tone(Trunk,.893f));
                for(int i=-1;i<=1;i+=2)
                {
                    var p=East*(i*.285f);
                    Box(p+Up*.368f-North*.472f,East*.038f,Up*.371f,North*.256f,Char);
                    Beam(p-North*.778f,p+Up*.714f-North*.636f,.051f,.049f,Trunk,7);
                }
            });
            for(int i=-1;i<=1;i+=2)
            {
                var a=East*(i*.505f)-North*.81f;
                var b=East*(i*.337f)-North*.678f+Up*.776f;
                Part(2,()=>
                {
                    // Wide splayed jambs leave a black, recessed doorway.
                    var x=East*.161f;
                    var y=East*.103f;
                    var z=North*.163f;
                    var u=a-Up*.086f;
                    var stone=Tone(Plaster,1.194f);
                    Quad(u-x,u+x,b+y,b-y,Tone(stone,.75f),stone);
                    for(int j=-1;j<=1;j+=2)
                        Quad(u+x*j,u+x*j+z*2,b+y*j+z*2,b+y*j,loam,Earth);
                    Quad(b-y,b+y,b+y+z*2,b-y+z*2,Earth);
                    var p=Vector3.Lerp(u,b,.526f)-North*.012f;
                    var v=(b-u)*.169f;
                    Chevron(p,x*.756f,v,dye);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var peak=p+v*(j*1.635f);
                        var side=p+v*(j*1.037f);
                        for(int k=-1;k<=1;k+=2)
                            Strut(peak,side+x*(.561f*k),.01f,dye);
                    }
                });
            }
            Part(2,()=>
            {
                Beam(new(-.441f,.703f,-.725f),new(.441f,.703f,-.725f),.066f,.061f,Trunk,8);
                Course(Up*.451f,Up*.764f,.778f,.481f,24,Trunk,.427f);
                for(int i=1;i<=7;i++)
                {
                    var dir=Radial(i*PI/4);
                    Beam(dir*.9f-Up*.066f,dir*.686f+Up*.625f,.039f,.032f,Trunk,6);
                }
            });
            Vector3 Mantle(float a,float t)
            {
                float gate=SmoothStep(0,1,InverseLerp(.781f,.99f,Cos(a)));
                var v=Rounded(a,Lerp(.993f,.499f,t),Lerp(.92f,.492f,t),3f);
                v.z-=gate*.149f*(1-t);
                v.y=.529f+.468f*t+.074f*Sin(t*PI)+gate*.298f*(1-t)+.016f*Cos(4*a);
                return v;
            }
            Thatch(3,32,3,thatch,Mantle,.024f,.072f);
            Part(3,()=>
            {
                Beam(Up*.921f,Up*1.184f,.535f,.524f,Inside,24);
                for(int i=0;i<20;i++)
                {
                    var a=Radial(i*Tau/20);
                    var b=Radial((i+1)*Tau/20);
                    var l=a*.556f+Up*.991f;var r=b*.556f+Up*.991f;
                    Beam(l,r+Up*.213f,.013f,.016f,Rib,4,.09f,false);
                    Beam(r,l+Up*.213f,.013f,.016f,Trunk,4,.09f,false);
                    Beam(l,r,.027f,.026f,Rib,5,.06f,false);
                    if(i%2==0)Beam(l,l+Up*.212f,.024f,.02f,Trunk,6,.061f,false);
                }
            });
            Vector3 Hat(float a,float t)=>Radial(a)*Lerp(.715f,.099f,t)+Up*(1.173f+.263f*t+.031f*Sin(PI*t));
            Thatch(4,24,2,Tone(thatch,1.079f),Hat,.02f,.06f);
            Part(4,()=>
            {
                var crown=Up*1.406f;
                Beam(crown,crown+Up*.082f,.245f,.098f,braid,16);
                for(int i=0;i<20;i++)
                {
                    var d=Radial(i*Tau/20);
                    var at=crown+d*.224f;
                    var peak=crown+Up*Rand(.103f,.138f)+d*.092f;
                    var fibre=i%3==0?braid:dye;
                    Quad(at-Across(d)*.041f,at+Across(d)*.041f,peak+Across(d)*.02f,peak-Across(d)*.02f,fibre);
                }
                Beam(crown+Up*.055f,crown+Up*.11f,.098f,.09f,Trunk,14);
                Binding(crown+Up*.071f,crown+Up*.086f,.109f,Cord);
                Ferrule(crown+Up*.111f,Up,.087f,Rib,16);
            });

            // Irregular trails collect into broad patches at the lower edge.
            // Keep the opening and the horizontal lookout slit clear.
            for(int j=0;j<14;j++)
            {
                float a=Lerp(.68f,Tau-.684f,j/13f)+Rand(-.066f,.066f);
                Part(4,()=>
                {
                    int clusters=j%3==0?4:2;
                    for(int k=0;k<clusters;k++)
                    {
                        float initial=a+(k-1)*.14f;
                        int count=Rand(0,1)<.49f?13:9;
                        if(k==0 && j%2==0)count=15;
                        float phase=Rand(0,Tau);
                        Vector3 last=default;
                        for(int i=0;i<count;i++)
                        {
                            float f=initial+.132f*Sin(i*.584f+phase);
                            var d=Radial(f);
                            var tangent=Across(d);
                            float t=Max(0,.966f-.113f*i);
                            var at=Mantle(f,t)+(d+Up)*.044f;
                            if(i>8)at-=Up*((i-8)*.075f);
                            var down=i>8?-Up:(d-Up*.873f).normalized;
                            if(i>0)
                                Beam(last,at,.007f,.005f,C(0x65642d),3,.077f,false);
                            last=at;
                            IvyLeaf(at,tangent,down,i%2==0?1:-1);
                            if(i%3!=0)IvyLeaf(at,tangent,down,i%2==0?-1:1);
                            if(i>5 && j%3!=1 && k==1 && i%4==0)
                            {
                                var axis=Vector3.Cross(tangent,down).normalized;
                                var bud=at+(.044f*d+.032f*Up);
                                for(int z=0;z<5;z++)
                                {
                                    var s=tangent*Cos(z*Tau/5)+down*Sin(z*Tau/5);
                                    var l=Vector3.Cross(axis,s)*.009f;
                                    Tri(bud-l,bud+l,bud+s*Rand(.025f,.041f),C(0xe2c266),C(0xeada98),C(0xfff9dc));
                                }
                            }
                            if(i<6 && k==0)
                            {
                                var p=Hat(f+.326f,.562f-.104f*i)+(d+Up)*.047f;
                                IvyLeaf(p,tangent,d-Up*.558f,i%2==0?1:-1);
                            }
                        }
                    }
                });
            }
        }

        private void IvyLeaf(Vector3 p,Vector3 side,Vector3 down,int sign)
        {
            var hue=Tone(Rand(0,1)<.48f?C(0x869d43,116):C(0x5a7333,116),Rand(.658f,1.286f));
            float r=Rand(.062f,.124f);
            var stem=down+side*(sign*Rand(.43f,1.133f));
            var normal=Vector3.Cross(side,down).normalized;
            var tip=p+stem*r+normal*(r*.196f);
            var spread=(side-down*(sign*.781f))*(r*Rand(.308f,.428f));
            var ridge=p+stem*(r*.435f)+normal*(r*.229f);
            var light=Tone(hue,1.248f);
            var baseInk=Tone(hue,.653f);
            for(int j=-1;j<=1;j+=2)
            {
                var h=p+spread*(j*.622f)+normal*(.095f*r);
                var l=p+stem*(r*.38f)+spread*j;
                var e=p+stem*(r*.584f)+spread*(j*.592f)+normal*(r*.045f);
                Tri(p,h,ridge,baseInk,hue,light);
                Tri(h,l,ridge,hue,Tone(hue,.841f),light);
                Tri(ridge,l,e,light,hue,hue);
                Tri(ridge,e,tip,light,hue,Tone(hue,.821f));
            }
        }
    }
}
