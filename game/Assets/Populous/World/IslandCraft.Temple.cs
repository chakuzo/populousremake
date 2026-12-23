using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private static readonly Vector3 Sanctuary=-North*.415f;
        internal static readonly Vector3 TempleVent=Sanctuary+Up*1.808f;
        internal static Vector3 TempleFire(int sign) =>
            Sanctuary+Radial(sign*Tau/10)*1.361f+Up*.494f;

        // The sanctuary is an open framed wheel. Each side has its own
        // lintel, so the two hearths are recesses in the building itself.
        private void Temple()
        {
            var c=Sanctuary;
            const int bays=10;
            const float radius=1.568f;
            var wall=C(0xd7c5a6,221);
            Part(0,()=>Beam(c-Up*.42f,c+Up*.086f,1.438f,1.438f,Tone(Trunk,.781f),20));
            Part(0,()=>Stairs(c-North*2.102f,.365f,.121f,3,.169f));
            for(int k=0;k<bays;k++)
            {
                float a=k*Tau/bays;
                var d=Radial(a);var x=Across(d);
                var l=Radial(a-PI/bays);var r=Radial(a+PI/bays);
                var foot=c+l*radius;
                var cap=c+l*1.41f+Up*1.18f;
                var next=c+r*1.41f+Up*1.18f;
                bool fire=k==1 || k==bays-1;
                Part(0,()=>
                {
                    if(k!=0)Strut(foot+Up*.077f,c+r*radius+Up*.077f,.054f,Trunk);
                    for(int i=0;i<3;i++)
                    {
                        var p=Vector3.Lerp(foot,c+r*radius,(i+.52f)/3);
                        if(k!=0)Lump(p-d*.078f+Up*.036f,new Vector3(.185f,.103f,.163f),
                            Tone(Rock,Rand(.848f,1.21f)),6,.114f,Quaternion.Euler(0,-a*Rad2Deg,0));
                    }
                });
                Part(1,()=>
                {
                    Beam(foot-Up*.104f,cap,.065f,.048f,Trunk,7);
                    Binding(Vector3.Lerp(foot,cap,.745f),Vector3.Lerp(foot,cap,.817f),.063f,Cord);
                    Beam(foot+Up*.107f,c+l*1.041f+Up*.664f,.039f,.035f,Rib,6);
                    if(fire || k==0)
                    {
                        // Recede the dark inner wall to leave a usable bay.
                        var p=c+d*(fire?1.155f:.725f);
                        Quad(p-x*.459f,p+x*.459f,p+x*.45f+Up*.994f,p-x*.45f+Up*.994f,
                             fire?Tone(Clay,.516f):Char,Inside);
                        for(int i=-1;i<=1;i+=2)
                        {
                            var e=c+d*1.455f+x*(.431f*i);
                            var m=p+x*(.414f*i);
                            Quad(e,m,m+Up*1.02f,e+Up*.943f-d*.119f,Trunk,Char);
                        }
                    }
                    else
                    {
                        var o=c+l*1.52f;var v=c+r*1.52f;
                        var u=c+r*1.39f+Up*.948f;var w=c+l*1.39f+Up*.948f;
                        Quad(o-Up*.31f,v-Up*.31f,u,w,Tone(wall,.683f),wall);
                    }
                });
                Part(2,()=>
                {
                    // A deep, open truss band directly beneath the thatch.
                    var q=Vector3.Lerp(foot,cap,.752f);
                    var t=Vector3.Lerp(c+r*radius,next,.752f);
                    Strut(q,t,.036f,Rib);
                    Strut(cap,next,.054f,Trunk);
                    Strut(q,cap+x*.276f,.031f,Trunk);
                    Strut(t,next-x*.276f,.031f,Trunk);
                    Beam(q+d*.024f,next+d*.024f,.019f,.016f,Cord,5,.06f,false);
                    Beam(t+d*.016f,cap+d*.014f,.016f,.02f,Rib,5,.05f,false);
                    Strut(cap-Up*.067f,cap+l*.279f-Up*.031f,.049f,Trunk);
                    if(k==0 || fire)return;
                    if((k&1)!=0)
                    {
                        var port=c+d*1.412f+Up*.54f;
                        Oculus(port,d,.156f,true);
                        return;
                    }
                    var mid=c+d*1.411f+Up*.499f;
                    var v=(Up-d*.134f)*.364f;
                    var across=x*.33f;
                    // Broad brushed arms following the taper of the clay panels.
                    for(int j=-1;j<=1;j+=2)
                    {
                        var top=mid+v*j;
                        Quad(mid-across*.205f,mid+across*.226f,top+across*.14f,top-across*.107f,dye);
                        Tri(top-across*.278f-v*j*.195f,top+across*.266f-v*j*.192f,top+v*j*.08f,dye);
                        var hand=mid+across*j;
                        Quad(mid-v*.13f,mid+v*.171f,hand+v*.189f,hand-v*.154f,dye);
                        Tri(hand+v*.33f-across*.149f*j,hand-v*.302f-across*.151f*j,hand+across*.054f*j,dye);
                    }
                });
                if(fire)TempleAltar(k==1?1:-1,d,x);
            }

            // Low, almost level eaves and a raised, open smoke hole. The
            // central ring is visible even from the steep tactical camera.
            Vector3 Pitch(float a,float t)
            {
                float r=Lerp(1.72f,.481f,t);
                float h=1.179f+.303f*t+.062f*Sin(PI*t);
                return c+Radial(a)*(r+.024f*Cos(10*a)*(1-t))+Up*(h+.017f*Sin(5*a));
            }
            Thatch(3,40,4,C(0xb9a17e,201),Pitch,.022f,.057f);
            for(int i=0;i<3;i++)
            {
                float t=.262f+i*.246f;
                Part(3,()=>
                {
                    for(int k=0;k<40;k++)
                    {
                        var l=Pitch(Tau*k/40,t)+Up*.052f;
                        var r=Pitch(Tau*(k+1)/40,t)+Up*.052f;
                        Beam(l,r,.016f,.017f,i==2?Cord:Trunk,4,.047f,false);
                    }
                });
            }
            for(int k=0;k<bays;k++)
            {
                float a=(k+.5f)*Tau/bays;
                Part(3,()=>
                {
                    var mid=Pitch(a,.46f)+Up*.066f;
                    var tip=Pitch(a,0)+Up*.063f;
                    Beam(tip,mid,.014f,.012f,Rib,4,.046f,false);
                    Beam(mid,Pitch(a,1)+Up*.049f,.012f,.014f,Rib,4,.046f,false);
                });
            }
            TempleHood(0,.373f,.536f,.815f);
            TempleHood(3*Tau/bays,.364f,.545f,.854f);
            TempleWing();
            Part(4,()=>
            {
                var ring=c+Up*1.502f;
                var paint=dye;
                paint.a=201;
                Course(ring,TempleVent,.585f,.144f,32,Tone(Rush,.867f));
                Course(ring+Up*.016f,ring+Up*.159f,.628f,.404f,32,paint,variation:.091f);
                Beam(TempleVent-Up*.058f,TempleVent,.166f,.144f,Char,18);
                Ferrule(TempleVent+Up*.008f,Up,.197f,Earth,18);
                for(int i=0;i<24;i++)
                {
                    var ray=Radial(i*Tau/24);
                    var heel=ring+ray*.624f;
                    var top=TempleVent+ray*.153f;
                    Beam(heel,top,.019f,.012f,i%3==0?Trunk:Rib,5,.055f,false);
                    var a=ring+ray*.574f+Up*.042f;
                    Tri(a-Across(ray)*.078f,a+Across(ray)*.078f,ring+ray*.282f+Up*.248f,
                        i%2==0?dye:braid);
                }
            });
        }

        // The low storeroom and its descending roof break the symmetry of
        // the big altar wheel when seen from above or from behind.
        private void TempleWing()
        {
            var d=Radial(-2.43f*Tau/10);
            var x=Across(d);
            var p=Sanctuary+d*1.372f;
            var q=p+d*.782f;
            var mud=C(0xb59775,221);
            Part(0,()=>
            {
                Box((p+q)*.5f-Up*.078f,x*.411f,Up*.186f,d*.394f,Trunk);
                for(int i=-2;i<=2;i++)
                    Lump(q+x*(i*.187f)+Up*.039f,new Vector3(.151f,.111f,.125f),Tone(Rock,Rand(.852f,1.118f)),6);
            });
            Part(1,()=>
            {
                for(int i=-1;i<=1;i+=2)
                {
                    var a=p+x*(i*.388f);
                    var b=q+x*(i*.388f);
                    Quad(a,b,b+Up*.624f,a+Up*.914f,Tone(mud,.751f),mud);
                    Beam(b-Up*.046f,b+Up*.685f,.045f,.034f,Trunk,6);
                    Strut(b+Up*.124f,a+Up*.846f,.034f,Rib);
                    Strut(b+Up*.596f,a+Up*.871f,.034f,Trunk);
                }
                Quad(q-x*.389f,q+x*.389f,q+x*.389f+Up*.618f,q-x*.389f+Up*.618f,mud,Plaster);
                Oculus(q+Up*.393f,d,.119f,true);
                Strut(q-x*.474f+Up*.571f,q+x*.474f+Up*.571f,.039f,Trunk);
            });
            TempleHood(-2.43f*Tau/10,.437f,.711f,.575f);
        }

        private void TempleAltar(int sign,Vector3 d,Vector3 x)
        {
            var hearth=TempleFire(sign);
            Part(2,()=>
            {
                var basePoint=hearth-Up*.371f+d*.083f;
                // Clay hands cradle the black fire bowl under a pointed arch.
                for(int j=-1;j<=1;j+=2)
                {
                    var p=basePoint+x*(j*.358f);
                    var wrist=p-x*(j*.173f)+Up*.148f+d*.021f;
                    var hand=hearth+x*(j*.183f)-Up*.058f+d*.067f;
                    Beam(p,wrist,.117f,.102f,Earth,8);
                    Beam(wrist,hand,.102f,.061f,Plaster,8);
                    for(int k=-1;k<=1;k++)
                    {
                        var v=hand+(.048f*k)*d;
                        Beam(v,v+x*(j*.089f)+Up*.086f,.028f,.012f,Plaster,6);
                    }
                    var e=p+Up*.596f-d*.088f;
                    Strut(p+d*.045f,e,.039f,Trunk);
                    Strut(e,hearth+Up*.452f+d*.028f,.042f,Rib);
                    Beam(p,basePoint+Up*.111f,.039f,.039f,Rib,6);
                    for(int k=0;k<3;k++)
                        Beam(e+d*.023f+Up*(.038f*k),e-d*.162f+Up*(.038f*k),.023f,.026f,Cord,5);
                }
                Strut(basePoint-x*.41f,basePoint+x*.41f,.054f,Trunk);
                Beam(basePoint+Up*.049f,hearth-Up*.098f,.116f,.153f,Tone(Clay,.731f),10);
                Beam(hearth-Up*.119f,hearth,.112f,.249f,Char,14);
                Beam(hearth-Up*.018f,hearth,.257f,.253f,Amber,14);
                Beam(hearth,hearth+Up*.014f,.252f,.249f,Trunk,14);
            });
            Part(4,()=>FireBowl(hearth+Up*.017f,.169f,6));
        }

        private void TempleHood(float a,float width,float reach,float y)
        {
            var d=Radial(a);var x=Across(d);
            var start=Sanctuary+d*1.446f+Up*1.229f;
            var end=Sanctuary+d*(1.59f+reach)+Up*y;
            for(int side=-1;side<=1;side+=2)
            {
                var p=end+x*(width*side*.915f);
                Part(2,()=>
                {
                    var basePoint=Sanctuary+d*1.415f+x*(width*side)+Up*.478f;
                    if(a==0) Beam(p-Up*(y+.108f)-d*.132f,p-d*.115f,.052f,.041f,Trunk,7);
                    Beam(basePoint,p-d*.081f,.041f,.033f,Trunk,6);
                    Beam(start+x*(side*width*.941f),p,.042f,.046f,Trunk,6);
                });
            }
            Part(3,()=>
            {
                for(int j=0;j<3;j++)
                {
                    var v=Vector3.Lerp(end,start,j/3f)+Up*.012f;
                    var u=Vector3.Lerp(end,start,(j+1)/3f);
                    for(int k=-5;k<5;k++)
                    {
                        var off=x*(k*width*.206f);
                        var q=off+x*(width*.211f);
                        var straw=Tone(Rush,Rand(.86f,1.047f));
                        var lip=v+Up*Rand(.009f,.038f)+d*.026f;
                        Quad(lip+off,lip+q,u+q,u+off,straw,Tone(straw,.815f));
                        Quad(lip+off-Up*.063f,lip+q-Up*.063f,lip+q,lip+off,Tone(straw,.64f),straw);
                    }
                    var tie=Vector3.Lerp(v,u,.259f)+Up*.044f;
                    Beam(tie-x*(width+.022f),tie+x*(width+.022f),.014f,.014f,Trunk,5);
                }
            });
        }
    }
}
