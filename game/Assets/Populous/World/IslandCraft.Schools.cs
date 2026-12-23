using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private void SunWheel(Vector3 p,float r,bool rays,Color32 center)
        {
            Vector3 crest=p-North*.14f;
            var obsidian=C(0x25304d,221);
            var luminous=center.a==Window.a;
            int teeth=rays?16:12;
            Beam(p,p-North*.075f,r*1.063f,r,Brass,24,.094f);
            Beam(p-North*.074f,p-North*.103f,r*.992f,r*.955f,Gold,24);
            Beam(p-North*.102f,p-North*.12f,r*.927f,r*.902f,obsidian,24);
            Beam(p-North*.119f,crest,r*.834f,r*.809f,luminous?C(0x174e5b,231):center,24);
            for(int i=0;i<teeth;i++)
            {
                float a=i*Tau/teeth;
                Vector3 d=East*Cos(a)+Up*Sin(a),u=Vector3.Cross(d,North)*(.104f*r);
                var q=crest-North*.004f;
                var foot=q+d*(r*.258f);
                var peak=q+d*(r*(i%2==0?.782f:.583f));
                var ridge=foot+d*(.095f*r)-North*(.124f*r);
                Tri(foot-u,peak,ridge,Brass,Cream,Gold);
                Tri(peak,foot+u,ridge,Gold,Brass,Brass);
                Tri(foot-u,ridge,foot+u,Brass);
                var stud=p-North*.13f+d*(r*.875f);
                var nail=d*r*.039f;var across=u*.433f;
                Quad(stud-across,stud-nail,stud+across,stud+nail,Brass,Cream);
                if(!rays)continue;
                var baseAt=p+d*(r*1.012f);
                var tip=p+d*(r*(i%2==0?1.471f:1.236f))-North*.054f;
                var rib=baseAt-North*.102f;
                Tri(baseAt-u,tip,rib,Brass,Gold,Cream);
                Tri(rib,tip,baseAt+u,Gold,Cream,Brass);
                Tri(baseAt-u,baseAt+u,tip,Brass);
            }
            if(rays)
            {
                // The crest stands proud of the roof. The return has its
                // own enamel rosette, visible when the camera swings round.
                var back=p+North*.027f;
                Beam(p+North*.001f,back,r*.953f,r*.89f,Gold,24);
                Beam(back,back+North*.022f,r*.86f,r*.785f,obsidian,24);
                back+=North*.026f;
                for(int i=0;i<12;i++)
                {
                    float a=Tau*i/12;
                    var d=East*Cos(a)+Up*Sin(a);
                    var u=Vector3.Cross(d,North);
                    var h=back+d*(r*.414f);
                    var rim=back+d*(r*.747f);
                    var joint=back+North*.033f+d*(r*.183f);
                    Tri(h-u*(r*.101f),rim,joint,Brass,Gold,Cream);
                    Tri(joint,rim,h+u*(r*.101f),Gold,Cream,Brass);
                }
                Beam(back,back+North*.061f,r*.29f,r*.23f,Gold,12);
                Beam(back+North*.061f,back+North*.078f,r*.21f,r*.158f,dye,12);
            }
            var boss=crest-North*(r*.073f);
            Beam(crest,boss,r*.331f,r*.268f,Brass,12);
            Beam(boss,boss-North*(r*.046f),r*.267f,r*.248f,Gold,12);
            var heart=boss-North*(r*.043f);
            var glass=luminous?C(0xff8a32,177):C(0x1893a5);
            var tipColor=luminous?C(0xffed97,177):C(0x98f5ed);
            for(int i=0;i<10;i++)
            {
                Vector3 Edge(int k)=>heart+(East*Cos(Tau*k/10)+Up*Sin(Tau*k/10))*(r*.217f);
                Tri(Edge(i),Edge(i+1),heart-North*(r*.144f),
                    Tone(glass,.847f+.28f*Sin(i*1.82f)),glass,tipColor);
            }
        }

        internal const float WatchFloor=1.628f;
        internal static readonly Vector3 TowerFlue=new(.0f,2.804f,0);

        // A split root grows into one curved support. Blue lozenges on the
        // basket read above the foliage, even when the sentry is inside.
        private void Watch()
        {
            var foot=-East*.113f+North*.026f;
            var bend=foot+East*.236f+Up*.716f;
            var neck=East*.142f+Up*1.194f;
            var crown=Up*(WatchFloor-.078f);
            Part(0,()=>
            {
                Beam(foot-Up*.348f,foot+Up*.366f,.369f,.262f,Trunk,12);
                for(int i=0;i<12;i++)
                {
                    var dir=Radial(Tau*i/12);
                    var joint=foot+dir*Rand(.242f,.328f)+Up*Rand(.126f,.325f);
                    Beam(foot+Up*.441f+dir*.164f,joint,.073f,.061f,Tone(Rib,1.29f),6);
                    var baseAt=foot+dir*Rand(.487f,.603f)-Up*.04f;
                    Beam(joint,baseAt,.067f,.026f,Tone(Rib,1.163f),6);
                    Beam(joint,Vector3.Lerp(joint,baseAt,.69f)+Across(dir)*.1f-Up*.078f,
                        .033f,.019f,Tone(Cord,.874f),5);
                }
            });
            Part(1,()=>
            {
                var start=foot+Up*.183f;
                Course(start,bend,.29f,.209f,14,Earth);
                Course(bend,neck,.209f,.136f,14,Plaster);
                Course(neck,crown,.136f,.403f,14,Plaster);
                var limb=foot-East*.456f+Up*.56f;
                Beam(foot+Up*.285f,limb,.206f,.119f,Trunk,9);
                Beam(limb,limb+Up*.031f,.119f,.106f,Earth,9);
                // A painted spiral wraps the leaning trunk from roots to eaves.
                Vector3 Winding(float t)
                {
                    var d=Radial(5.7f*t);
                    return t<.5f?Vector3.Lerp(start,bend,2*t)+d*Lerp(.299f,.222f,2*t):
                        Vector3.Lerp(bend,neck,2*t-1)+d*Lerp(.222f,.152f,2*t-1);
                }
                for(int side=0;side<2;side++)
                {
                    Vector3 Line(float t,float s)
                    {
                        var v=Winding(t);
                        var axis=t<.5f?Vector3.Lerp(start,bend,t*2):Vector3.Lerp(bend,neck,t*2-1);
                        return axis+Quaternion.Euler(0,side*180+s,0)*(v-axis);
                    }
                    for(int j=0;j<24;j++)
                    {
                        float f=j/24f,g=(j+1)/24f;
                        float left=-17f+9f*Sin(f*16);
                        float right=24f+12f*Cos(f*9);
                        Quad(Line(f,left),Line(g,left),Line(g,right),Line(f,right),dye);
                        if(j%6==1)Tri(Line(f,20),Line(g,20),Line(g,67),dye);
                        if(j%6==2)Tri(Line(f,-15),Line(g,-15),Line(f,-59),dye);
                    }
                }
            });
            const int count=10;
            Part(2,()=>Beam(crown,Up*WatchFloor,.502f,.642f,Trunk,20));
            for(int j=0;j<count;j++)
            {
                float a=Tau*j/count;
                var d=Radial(a);var t=Across(d);
                Part(2,()=>Beam(neck+d*.083f,Up*WatchFloor+d*.562f,.038f,.051f,Trunk,6));
                Part(3,()=>
                {
                    var p=Up*WatchFloor;
                    var u=Radial(a-PI/count);var v=Radial(a+PI/count);
                    var l=p+u*.579f;var r=p+v*.579f;
                    var x=p+v*.728f+Up*.427f;var y=p+u*.728f+Up*.427f;
                    Quad(r,l,y,x,Char,Trunk);
                    Beam(l,y,.029f,.035f,Rib,5);
                    Beam(l,x,.016f,.018f,Rib,4);
                    Beam(r,y,.016f,.018f,Rib,4);
                    Beam(y,x,.034f,.035f,Rib,6);
                    Beam(y,p+u*.707f+Up*.776f,.033f,.029f,Trunk,6);
                    var c=p+d*.655f+Up*.223f;var normal=(d-Up*.322f).normalized;
                    Beam(c-normal*.019f,c+normal*.026f,.167f,.168f,braid,10);
                    Ferrule(c+normal*.027f,normal,.17f,Rib,10);
                    Beam(c+normal*.026f,c+normal*.033f,.116f,.13f,dye,12);
                    var h=c+normal*.039f;
                    var up=Vector3.Cross(t,normal);
                    Quad(h+t*.064f,h+up*.099f,h-t*.064f,h-up*.099f,Plaster);
                    var bead=h+normal*.006f;
                    Quad(bead+t*.034f,bead+up*.061f,bead-t*.034f,bead-up*.061f,dye);
                });
            }
            // The open slit, basket lip and broad hat form a single cap.
            Thatch(4,28,3,C(0xcbaa76,201),(a,t)=>Radial(a)*Lerp(1.01f,.071f,t)+
                Up*(2.276f+.411f*t+.027f*Sin(t*PI)),.023f,.068f);
            Part(4,()=>
            {
                Beam(Up*2.635f,TowerFlue,.116f,.073f,Trunk,9);
                Beam(Up*2.662f,Up*2.747f,.186f,.083f,dye,10);
                for(int j=0;j<9;j++)
                {
                    var d=Radial(j*Tau/9);
                    Tri(Up*2.746f+d*.074f,Up*2.746f+d*.074f+Across(d)*.051f,Up*Rand(2.786f,2.847f)+d*.096f,Rush);
                    Tri(Up*2.683f+d*.151f-Across(d)*.051f,Up*2.683f+d*.151f+Across(d)*.051f,
                        Up*2.642f+d*.296f,dye);
                }
            });
        }

        private void Marker()
        {
            Part(0,()=>Beam(-Up*.076f,Up*.025f,.287f,.282f,Char,12));
            for(int i=0;i<9;i++)
            {
                var d=Radial(i*Tau/9);
                Part(1,()=>Lump(d*.309f+Up*.039f,new Vector3(.094f,.071f,.092f),Rock,5));
            }
            for(int i=0;i<6;i++)
            {
                var d=Radial(i*Tau/6);
                Part(2,()=>Beam(d*.245f+Up*.049f,-d*.041f+Up*.28f,.054f,.038f,Trunk,6));
            }
            Part(3,()=>FireBowl(Up*.118f,.146f,5));
            Part(4,()=>FireBowl(Up*.228f,.139f,4));
        }

    }
}
