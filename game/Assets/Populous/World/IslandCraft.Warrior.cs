using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // A flat fighting gallery encircles a separate adobe watch room.
        // The threshold sits slightly to port of the tower, on the line
        // from the training hall's inner point to its outer gate.
        private void Hall()
        {
            const float baseRadius=1.207f,deck=1.195f;
            const int sections=16;
            var c=North*.022f;
            Part(0,()=>Beam(c-Up*.41f,c+Up*.082f,1.206f,1.198f,Tone(Earth,.64f),24));
            Part(0,()=>Stairs(-North*1.371f-East*.19f,.354f,.091f,2,.13f));
            var colour=C(0xc8ac88,221);
            const float offset=-.161f;
            for(int i=0;i<sections;i++)
            {
                float a=offset+Lerp(.274f,Tau-.274f,i/(float)sections);
                float b=offset+Lerp(.274f,Tau-.274f,(i+1f)/sections);
                var l=Radial(a);var r=Radial(b);
                var p=c+l*baseRadius;var q=c+r*baseRadius;
                var h=c+l*1.139f+Up*.952f;var k=c+r*1.139f+Up*.952f;
                Part(1,()=>
                {
                    Quad(p+Up*.052f,q+Up*.052f,k,h,Tone(colour,.732f),colour);
                    if(i%2!=0 && i!=sections-1)return;
                    var foot=c+l*1.242f;
                    Beam(foot-Up*.079f,h,.05f,.035f,Trunk,7);
                    Binding(Vector3.Lerp(foot,h,.613f),Vector3.Lerp(foot,h,.677f),.052f,Cord);
                    Beam(foot+Up*.493f,h+Across(l)*.256f,.032f,.027f,Rib,5);
                    Beam(foot+Up*.51f,h-Across(l)*.285f,.028f,.03f,Trunk,5);
                    Lump(foot+Up*.067f,new Vector3(.107f,.147f,.086f),Rock,6);
                });
                Part(2,()=>
                {
                    Beam(h,k,.06f,.066f,Trunk,6);
                    if(i==2 || i==7 || i==11)Oculus((p+q)*.49f+Up*.551f,(l+r).normalized,.109f,true);
                });
            }
            var door=c+Radial(offset)*1.155f;
            Part(2,()=>
            {
                Lintel(door+Up*.045f,.327f,.808f,0);
                Box(door+North*.473f+Up*.473f,East*.366f,Up*.471f,North*.03f,Inside);
                for(int s=-1;s<=1;s+=2)
                {
                    var side=door+East*(s*.297f);
                    Box(side+North*.203f+Up*.465f,East*.039f,Up*.472f,North*.247f,Char);
                    Beam(side+Up*.555f,door+Up*.85f,.043f,.044f,Rib,6);
                }
                for(int j=0;j<4;j++)
                    HallMark(c,offset+.779f+j*PI*.5f);
                HallBadge(c,offset-.459f,.394f,true);
                HallBadge(c,offset+1.565f,.41f,false);
                HallBadge(c,offset+3.023f,.431f,true);
                HallBadge(c,offset-1.714f,.403f,false);
            });
            // Low eaves leave both the parapet and the plank floor visible.
            Vector3 Roof(float a,float t)=>c+Radial(a)*Lerp(1.419f,1.015f,t)+
                Up*(.913f+.248f*t+.017f*Sin(6*a)+.031f*Sin(t*PI));
            Thatch(3,34,2,C(0xc9ab7f,201),Roof,.023f);
            Part(3,()=>Beam(c+Up*1.064f,c+Up*1.169f,1.048f,1.073f,Trunk,28));
            for(int i=-8;i<=8;i++)
            {
                float x=i*.12f;
                float span=Sqrt(1.085f-x*x);
                Part(3,()=>Box(c+East*x+Up*1.178f,East*.058f,Up*.019f,North*span,Tone(Rib,Rand(.78f,1.1f))));
            }
            // Stout pointed stakes, spaced narrowly enough to give one
            // uninterrupted rim from above, with a pair of woven rails.
            const int pickets=54;
            for(int i=0;i<pickets;i++)
            {
                var l=Radial(i*Tau/pickets);var r=Radial((i+1)*Tau/pickets);
                Part(3,()=>
                {
                    var p=c+l*1.061f+Up*(deck-.067f);
                    var q=c+r*1.061f+Up*(deck-.067f);
                    var tip=p+l*.017f+Up*Rand(.249f,.346f);
                    var bark=Tone(Trunk,Rand(.886f,1.32f));
                    Beam(p,tip,.024f,.019f,bark,5,.063f,false);
                    Beam(tip,tip+Up*Rand(.048f,.081f),.021f,0,Cord,5,.074f,false);
                    for(int j=0;j<3;j++)
                    {
                        var up=Up*(.032f+j*.049f);
                        float wave=((i+j)&1)==0?.018f:.036f;
                        Beam(p+l*wave+up,q+r*(.054f-wave)+up,.015f,.017f,j==1?Rib:Cord,4,.088f,false);
                    }
                });
            }
            HallCrown(c+East*.171f-North*.139f,deck);
            // Covered stairhead on the far side of the tower.
            var porch=c-East*.515f+North*.212f+Up*deck;
            Part(3,()=>
            {
                for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    var p=porch+East*(.222f*i)+North*(.245f*j);
                    Beam(p,p+Up*.393f,.026f,.027f,Trunk,6);
                }
                Box(porch+Up*.046f,East*.232f,Up*.046f,North*.308f,Char);
            });
            HipRoof(porch,.31f,.36f,.181f,.36f,.544f,4,2,Tone(Rush,.883f),16);
        }

        private void HallCrown(Vector3 tower,float floor)
        {
            var c=tower+Up*floor;
            var cap=c+Up*1.103f;
            Part(3,()=>
            {
                Course(c,cap,.502f,.345f,20,C(0xcbb697,221));
                for(int j=0;j<4;j++)
                {
                    var d=Radial(j*PI*.5f);var x=Across(d);
                    var mid=c+Up*.65f+d*.434f;
                    var v=(Up-d*.139f)*.315f;
                    var w=x*.169f;
                    Quad(mid+v,mid+w,mid-v,mid-w,Inside);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var corner=mid+w*side;
                        Beam(mid+v,corner,.022f,.027f,Trunk,6);
                        Beam(mid-v,corner,.025f,.022f,Trunk,6);
                        Beam(mid+v*.601f+d*.012f,mid+w*side*.8f+d*.016f,.012f,.011f,Cord,4);
                        Beam(mid-v*.633f+d*.012f,mid+w*side*.8f+d*.016f,.011f,.012f,Cord,4);
                        var beam=Radial(j*PI*.5f+side*.607f);
                        Beam(c+beam*.505f,cap+beam*.362f,.036f,.029f,Trunk,6);
                    }
                }
            });
            Thatch(4,20,3,C(0xd2b680,201),(a,t)=>cap+Radial(a)*Lerp(.563f,.093f,t)+
                Up*(.604f*t-.035f*Sin(t*PI)-.025f),.019f,.049f);
            Part(4,()=>
            {
                var knot=cap+Up*.572f;
                Beam(knot-Up*.063f,knot+Up*.057f,.146f,.096f,Trunk,11);
                for(int j=0;j<15;j++)
                {
                    var d=Radial(Tau*j/15);
                    var a=knot+d*.111f+Up*.047f;
                    var b=knot+d*Rand(.184f,.231f)-Up*Rand(.059f,.105f);
                    Quad(a-Across(d)*.027f,a+Across(d)*.027f,b+Across(d)*.042f,b-Across(d)*.042f,braid,dye);
                    if(j%2==0)Beam(knot+d*.056f,knot+d*.106f+Up*Rand(.104f,.214f),.021f,.014f,Trunk,5);
                }
                Binding(knot+Up*.008f,knot+Up*.049f,.106f,Cord);
            });
        }

        private void HallBadge(Vector3 centre,float angle,float height,bool russet)
        {
            var d=Radial(angle);var x=Across(d);
            var p=centre+d*1.268f+Up*height;
            for(int i=-1;i<=1;i+=2)
                Beam(p-Up*height+x*(.213f*i),p+Up*.279f-x*(.108f*i),.022f,.016f,Rib,6);
            Beam(p,p+d*.057f,.215f,.202f,Trunk,14);
            Beam(p+d*.056f,p+d*.091f,.203f,.164f,russet?C(0x9c4334,211):braid,14);
            Ferrule(p+d*.069f,d,.208f,Cord,14);
            Beam(p+d*.087f,p+d*.139f,.064f,.036f,Amber,9);
            for(int i=0;i<8;i++)
            {
                var u=x*Cos(i*PI/4)+Up*Sin(i*PI/4);
                var stem=p+d*.067f+u*.156f;
                Beam(stem,stem+d*.035f,.012f,.012f,Amber,5);
            }
        }

        private void HallMark(Vector3 p,float angle)
        {
            Vector3 Map(float x,float y)=>p+Radial(angle+x*.254f)*(1.194f-.022f*y)+Up*(.427f+.315f*y);
            void Line(float a,float b,float x,float y)
            {
                float h=Atan2(y-b,x-a);
                float dx=-Sin(h)*.123f,dy=Cos(h)*.123f;
                Quad(Map(a+dx,b+dy),Map(a-dx,b-dy),Map(x-dx,y-dy),Map(x+dx,y+dy),dye);
            }
            Line(-.05f,1,.68f,.49f);Line(.69f,.55f,.143f,.211f);Line(.217f,.21f,-.137f,.391f);
            Line(-.71f,.366f,.17f,.932f);Line(-.76f,.423f,.04f,-.024f);
            Line(-.07f,-.021f,.751f,.087f);Line(.642f,.115f,.867f,-.302f);
            Line(.941f,-.207f,.594f,-.483f);Line(.646f,-.488f,-.644f,-.015f);
            Line(-.586f,.039f,-.898f,-.271f);Line(-.87f,-.192f,.168f,-.99f);
        }
    }
}
