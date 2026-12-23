using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Keep the gap between the fire stands on the graduate's route.
        // The hut's simulation origin is offset from the centre of the yard.
        private static readonly Vector3 FireHall=new(.375f,0,-.5f);
        internal static Vector3 GateFire(int side)=>FireHall+new Vector3(.572f*side,.969f,-1.649f);

        private void FireCourt()
        {
            var c=FireHall;
            var daub=C(0xb18c70,221);
            var straw=C(0xc9aa7c,201);
            // Packed, scorched ground inside the enclosure. Split the
            // floor into sections so a damaged yard can come apart.
            for(int i=0;i<20;i++)
            {
                var l=Rounded(i*Tau/20,1.661f,1.52f,7);
                var r=Rounded((i+1)*Tau/20,1.661f,1.52f,7);
                Part(0,()=>
                {
                    var dust=Tone(C(0x83634e,221),Rand(.952f,1.056f));
                    var p=c+Up*.029f;
                    Tri(p,p+l,p+r,Tone(dust,.781f),dust,dust);
                    Quad(p+l,p+r,p+r-Up*.265f,p+l-Up*.265f,dust,Tone(dust,.756f));
                });
            }
            Part(0,()=>
            {
                Box(c-Up*.069f,East*.497f,Up*.12f,North*.452f,Char);
                Stairs(c-North*.585f,.243f,.069f,2,.099f);
            });
            for(int side=-1;side<=1;side+=2)
            {
                var gate=GateFire(side)-Up*.969f;
                var corner=c+East*(side*1.294f)-North*1.567f;
                var start=c+East*(side*1.702f)-North*1.161f;
                var rear=c+East*(side*1.702f)+North*1.129f;
                var end=c+East*(side*1.276f)+North*1.553f;
                FireFence(gate+East*(side*.101f),corner,6);
                FireFence(corner,start,6);
                FireFence(start,rear,21);
                FireFence(rear,end,6);
                FireFence(end,c+North*1.553f,12);
                FireStand(GateFire(side));
                FireLodge(c+East*(side*1.388f)-North*.108f,side);
            }
            FireLodge(c+North*1.244f,0);
            // The hall is a tall timber frame, with flat panels large
            // enough for the painted dancer and round shields to read.
            for(int i=0;i<4;i++)
            {
                var d=Radial(i*PI*.5f);
                var x=Across(d);
                var a=c+d*.423f;
                var b=c+d*.388f+Up*1.653f;
                var foot=a-x*.433f;
                var top=b-x*.398f;
                Part(1,()=>
                {
                    Beam(foot-Up*.038f,top+Up*.157f,.054f,.037f,Trunk,8);
                    Beam(foot-d*.023f+x*.081f,top+x*.032f,.028f,.023f,Rib,6);
                    for(int h=0;h<3;h++)
                    {
                        var p=Vector3.Lerp(foot,top,.121f+.374f*h);
                        Binding(p-Up*.019f,p+Up*.021f,.057f,Cord);
                    }
                    var brace=foot+x*.176f+d*.087f;
                    Beam(brace,foot+Up*.521f+d*.012f,.039f,.029f,Trunk,6);
                    Beam(foot-x*.081f+d*.176f,foot+Up*.47f,.035f,.032f,Trunk,6);
                    var elbow=top+d*.139f-Up*.112f;
                    Beam(Vector3.Lerp(foot,top,.639f),elbow,.031f,.037f,Rib,6);
                    Beam(elbow,top+d*.205f+Up*.065f,.037f,.028f,Trunk,6);
                    Strut(top,b+x*.394f,.042f,Trunk);
                    Strut(a-x*.424f+Up*.788f,a+x*.419f+Up*.788f,.045f,Trunk);
                    if(i!=0)
                    {
                        Quad(a-x*.421f,a+x*.421f,b+x*.392f,b-x*.392f,Tone(daub,.697f),daub);
                        for(int j=-1;j<=1;j+=2)
                            Strut(a-x*(j*.303f),a+x*(j*.221f)+Up*.773f,.025f,Rib);
                    }
                    else
                    {
                        Box(a-d*.336f+Up*.43f,x*.318f,Up*.434f,d*.036f,Inside);
                        for(int j=-1;j<=1;j+=2)
                        {
                            var e=a+x*(j*.266f);
                            Quad(e,e-d*.4f,e-d*.4f+Up*.786f,e+Up*.793f,Char);
                            Quad(e,a+x*(j*.429f),a+x*(j*.425f)+Up*.81f,e+Up*.81f,daub);
                            Beam(e,e+Up*.8f,.037f,.032f,Trunk,6);
                        }
                        var p=a+Up*.781f-d*.018f;
                        var ochre=C(0xd7ac82,221);
                        Quad(p-x*.411f,p+x*.411f,b+x*.395f,b-x*.395f,Tone(ochre,.816f),ochre);
                    }
                });
                Part(2,()=>
                {
                    if(i==0)
                    {
                        for(int k=-5;k<=5;k++)
                        {
                            var p=a+x*(k*.069f)+Up*.802f;
                            var end=p+d*Rand(.217f,.258f)-Up*.042f;
                            Beam(p-d*.045f,end,.036f,.034f,Tone(Rib,Rand(.82f,1.21f)),6);
                        }
                        for(int j=-1;j<=1;j+=2)
                        {
                            var p=a+x*(j*.334f);
                            Strut(p+Up*.412f,p+Up*.714f+d*.209f,.026f,Trunk);
                        }
                        var lip=a+Up*.728f+d*.193f;
                        Beam(lip-x*.396f,lip+x*.396f,.035f,.033f,Trunk,6);
                    }
                    if(i%2==0)FireSign(a+Up*1.179f-d*.011f,x,Up-d*.023f,.341f,.374f);
                    else FireShield(a+Up*1.171f+d*.015f,d,x);
                    var tie=a+Up*.786f;
                    for(int j=0;j<3;j++)
                        Beam(tie-x*.456f+Up*(j*.016f),tie+x*.456f+Up*(j*.016f),.009f,.01f,Cord,5,.041f,false);
                });
            }
            // Low broad crown with a closed woven centre, in contrast to
            // the Temple's smoke hole and the Warrior Hut's open gallery.
            Thatch(3,28,4,straw,(a,t)=>c+Radial(a)*Lerp(.807f,.078f,t)+
                Up*(1.629f+.328f*t+.055f*Sin(t*PI)+.027f*Cos(a*4)*(1-t)),.016f,.063f);
            Part(3,()=>
            {
                var p=c+Up*1.952f;
                Beam(p-Up*.04f,p+Up*.037f,.188f,.131f,straw,18);
                for(int k=0;k<16;k++)
                {
                    var e=Radial(k*Tau/16);
                    Beam(p+e*.184f,p+Up*.048f,.018f,.022f,Rush,5,.086f,false);
                }
                Ferrule(p+Up*.047f,Up,.081f,Rib,15);
            });
        }

        private void FireFence(Vector3 start,Vector3 end,int count)
        {
            var n=Vector3.Cross(Up,end-start).normalized;
            var chalk=C(0xbfaa8c,221);
            Vector3 Point(int i)=>Vector3.Lerp(start,end,i/(float)count);
            float Height(int i)=>.286f-.109f*Abs(Sin(PI*i/Min(count,7)))+.025f*Sin(5.4f*i);
            Part(0,()=>
            {
                for(int i=0;i<count;i++)
                {
                    var a=Point(i);var b=Point(i+1);
                    var l=a+Up*Height(i);var r=b+Up*Height(i+1);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var d=n*j;
                        Quad(a+d*.069f-Up*.182f,b+d*.069f-Up*.182f,r+d*.042f,l+d*.042f,
                            Tone(chalk,.612f),Tone(chalk,Rand(.91f,1.09f)));
                    }
                    Quad(l+n*.044f,r+n*.044f,r-n*.044f,l-n*.044f,chalk);
                }
                Quad(start-n*.069f-Up*.164f,start+n*.069f-Up*.164f,start+n*.044f+Up*Height(0),start-n*.044f+Up*Height(0),chalk);
                Quad(end-n*.069f-Up*.164f,end+n*.069f-Up*.164f,end+n*.044f+Up*Height(count),end-n*.044f+Up*Height(count),chalk);
            });
            Part(1,()=>
            {
                for(int i=0;i<count;i++)
                {
                    var basePoint=Point(i)+n*Rand(-.009f,.009f);
                    var neck=basePoint+Up*Rand(.432f,.539f)+n*Rand(-.014f,.019f);
                    var wood=Tone(Trunk,Rand(.824f,1.12f));
                    Beam(basePoint+Up*.091f,neck,.042f,.034f,wood,5,.079f,false);
                    Beam(neck,neck+Up*Rand(.068f,.122f),.034f,0,Tone(Cord,1.153f),5,.1f,false);
                }
                for(int j=-1;j<=1;j+=2)
                {
                    var offset=Up*.382f+n*(.036f*j);
                    Beam(start+offset,end+offset,.015f,.014f,Rib,5);
                }
            });
        }

        private void FireLodge(Vector3 p,int side)
        {
            var d=side==0?-North:East*side;
            var x=Across(d);
            var mud=C(0xc4a17e,221);
            Part(1,()=>
            {
                if(side!=0)
                {
                    Course(p-Up*.11f,p+Up*.784f,.282f,.246f,13,mud);
                    return;
                }
                // Open arched doorway in the rear shelter.
                Course(p-Up*.13f,p+Up*.791f,.317f,.248f,16,mud,.687f);
                Box(p+Up*.332f,East*.199f,Up*.36f,North*.017f,Inside);
                for(int s=-1;s<=1;s+=2)
                {
                    var foot=p+d*.235f+x*(s*.187f);
                    var hip=foot+Up*.519f-x*(s*.047f);
                    Beam(foot,hip,.038f,.041f,Trunk,6);
                    Beam(hip,p+d*.21f+Up*.679f,.041f,.033f,Trunk,6);
                    Quad(foot,p+x*(s*.167f),p+x*(s*.163f)+Up*.531f,hip,Char);
                }
            });
            if(side!=0)Part(2,()=>
            {
                // A small painted stone outside the pointed fence.
                var foot=p+d*.387f;
                var head=foot-d*.064f+Up*.657f;
                Quad(foot-x*.202f,foot+x*.202f,head+x*.143f,head-x*.143f,Earth,Plaster);
                for(int j=-1;j<=1;j+=2)
                {
                    var a=foot+x*(j*.203f);var b=head+x*(j*.143f);
                    Quad(a,a-d*.218f,b-d*.18f,b,Earth,Plaster);
                }
                Quad(head-x*.148f,head+x*.148f,head+x*.148f-d*.188f,head-x*.148f-d*.188f,Earth);
                FireSign((head+foot)*.5f+d*.012f,x,Up-d*.097f,.138f,.242f);
            });
            Thatch(3,14,3,Tone(Rush,.956f),(a,t)=>p+Radial(a)*Lerp(.366f,.052f,t)
                +Up*(.711f+.418f*t-.026f*Sin(PI*t)),.012f,.057f);
            Part(3,()=>
            {
                var peak=p+Up*1.121f;
                for(int i=0;i<4;i++)
                {
                    var ray=Radial(i*PI*.5f+.315f);
                    Beam(peak-ray*.039f-Up*.066f,peak+ray*.072f+Up*Rand(.087f,.14f),.021f,.014f,Rib,6);
                }
                Binding(peak-Up*.029f,peak+Up*.048f,.061f,Trunk);
            });
        }
    }
}
