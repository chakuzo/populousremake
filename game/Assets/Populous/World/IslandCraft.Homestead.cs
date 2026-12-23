using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private static float WallHeight(int level)=>.668f+.073f*level;
        private static float RoofHeight(int level)=>WallHeight(level)+.481f+.061f*level;
        internal static Vector3 HomeFlue(int level)=>new(-.537f,RoofHeight(level)+.214f,.266f);

        // Broad limewashed shoulders, eased corners, and a deep open threshold.
        // Draw the walls as two courses for the construction and damage views.
        private void LongRoom(Vector3 p,float width,float depth,float height,float entry,Color32 wall)
        {
            float curve=Atan2(entry,width);
            float y=height*.482f;
            Vector3 End(float a,float h)
                =>p+Rounded(a,width,depth,7)*(1-.046f*Max(0,h)/height)+Up*h;
            for(int i=0;i<20;i++)
            {
                float a=Lerp(curve,Tau-curve,i/20f),b=Lerp(curve,Tau-curve,(i+1)/20f);
                Part(0,()=>Quad(End(a,-.284f),End(b,-.284f),End(b,.081f),End(a,.081f),
                    Tone(Trunk,.78f),Tone(Earth,.67f)));
                Part(1,()=>Quad(End(a,.081f),End(b,.081f),End(b,y),End(a,y),Tone(wall,.77f),wall));
                Part(2,()=>Quad(End(a,y),End(b,y),End(b,height),End(a,height),wall,Tone(wall,.845f)));
            }
            var sill=p-North*depth;
            Part(0,()=>Box(p-Up*.062f,East*(width*.954f),Up*.134f,North*(depth*.985f),Trunk));
            Part(1,()=>
            {
                for(int i=-1;i<=1;i+=2)
                {
                    var basePost=p+East*(width*.899f*i);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var beam=basePost+North*(depth*.907f*j);
                        Beam(beam-Up*.047f,Vector3.Lerp(beam,p,.067f)+Up*(height+.028f),
                            .042f,.028f,Trunk,6,.09f,false);
                    }
                }
            });
            Part(2,()=>
            {
                var start=sill+Up*(height*.5f);
                Box(start+North*.34f,East*(entry+.042f),Up*height*.51f,North*.038f,Inside);
                for(int i=-1;i<=1;i+=2)
                    Box(start+East*(i*entry)+North*.169f,East*.029f,Up*height*.50f,North*.18f,Tone(Trunk,.69f));
                Lintel(sill+Up*.044f,entry,height-.072f,.203f);
                Beam(sill+Up*.069f-East*entry,sill+Up*.071f+East*entry,.054f,.057f,Trunk,7);
            });
        }

        private void Home(int level)
        {
            float h=WallHeight(level),peak=RoofHeight(level);
            float width=.658f+level*.086f, depth=.519f+level*.053f;
            var clay=style switch {1=>C(0xccaa83,221),2=>C(0xb38c68,221),_=>C(0xc5aa89,221)};
            var reed=style switch {1=>C(0xd2b886,201),2=>C(0xb49a72,201),_=>C(0xc2a074,201)};
            var p=North*.203f;
            var door=p-North*depth;
            LongRoom(p,width,depth,h,.212f,clay);
            HipRoof(p,width+.156f,depth+.169f,.358f+.107f*level,h-.013f,peak,3,level+2,reed);
            Part(0,()=>
            {
                // A few worn, sunken slabs rather than a formal staircase.
                for(int i=0;i<3;i++)
                {
                    var step=door-North*(.074f+.192f*i);
                    Box(step-Up*(.052f+.022f*i),East*Rand(.22f,.254f),Up*.123f,North*.095f,
                        Tone(Earth,Rand(.76f,.971f)));
                }
            });
            Part(2,()=>
            {
                var sign=door-East*(width*.644f)+Up*(h*.52f);
                var x=East*.11f;
                var y=Up*.112f+North*.005f;
                for(int i=-1;i<=1;i+=2)
                {
                    Tri(sign+i*x,sign+i*y,sign+i*x*.305f,dye);
                    Tri(sign+i*x,sign-i*y,sign+i*x*.305f,dye);
                }
                Chevron(p+North*depth+Up*(h*.524f),East*.246f,Up*.171f-North*.006f,dye);
                for(int j=-1;j<=1;j+=2)
                {
                    var d=East*j;
                    var q=p+d*(width*.982f)+Up*h*.524f;
                    Oculus(q+North*.176f,d,.102f,level>1);
                    Chevron(q-North*.176f+d*.013f,North*.137f,Up*.142f-d*.006f,dye,true);
                    var post=p+North*depth*.981f+East*(width*.508f*j);
                    Beam(post,post+Up*h,.035f,.03f,Trunk,6,.07f,false);
                }
                if(level==1)Oculus(door+East*.445f+Up*.412f,-North,.087f);
            });

            if(level>1)
            {
                // The store is a low wing of the house, under the long eave.
                var room=door+East*.603f-North*.119f;
                LongRoom(room,.309f,.204f,.528f,.114f,Tone(clay,.91f));
                HipRoof(room,.414f,.317f,.182f,.517f,.854f,3,2,Tone(reed,.952f),18);
                Part(4,()=>
                {
                    var flue=HomeFlue(level);
                    var foot=flue-Up*.559f+East*.036f;
                    Beam(foot,flue,.166f,.106f,Earth,11);
                    Beam(flue-Up*.051f,flue,.124f,.132f,Rib,11);
                    Beam(flue,flue+Up*.007f,.086f,.097f,Inside,11);
                    Beam(flue-Up*.132f,flue-Up*.079f,.133f,.126f,dye,11);
                    for(int j=0;j<7;j++)
                    {
                        var r=Radial(Tau*j/7);
                        Beam(foot+r*.165f,flue+r*.107f-Up*.116f,.021f,.012f,Trunk,5);
                    }
                    Ewer(new Vector3(.896f,.008f,-.84f),.127f,Clay);
                });
            }
            if(level==3)
            {
                // A timbered loft above the door breaks the long ridge.
                var gable=door+Up*(peak-.268f)+North*.072f;
                Part(3,()=>
                {
                    Beam(gable+North*.469f,gable,.225f,.216f,clay,14);
                    Oculus(gable-North*.014f,-North,.14f,true);
                    var previous=gable+East*.287f-North*.109f;
                    for(int i=1;i<=14;i++)
                    {
                        float a=PI*i/14;
                        var current=gable+East*(.287f*Cos(a))+Up*(.265f*Sin(a))-North*.109f;
                        var run=North*.486f+Up*.064f;
                        Quad(previous,current,current+run,previous+run,reed,Tone(reed,.865f));
                        Beam(previous,current,.032f,.032f,Rib,5,.07f,false);
                        previous=current;
                    }
                });
                Part(4,()=>
                {
                    for(int i=-1;i<=1;i+=2)
                    {
                        var post=door+East*(i*.289f)-North*.432f;
                        Beam(post-Up*.055f,post+Up*.619f,.028f,.035f,Trunk,6);
                        Beam(post+Up*.621f,post+North*.48f+Up*.792f,.036f,.03f,Rib,7);
                    }
                    for(int i=0;i<9;i++)
                    {
                        var v=door+East*((i-4)*.083f)-North*.233f+Up*.735f;
                        var run=North*.287f+Up*.106f;
                        Box(v,East*.039f,Up*.029f,run,Tone(Rib,Rand(.91f,1.3f)));
                    }
                });
            }
            Part(4,()=>
            {
                Ewer(new Vector3(level>1?.538f:.561f,.015f,-.985f),.118f,Clay);
                Ewer(new Vector3(.743f,.011f,-.995f),.083f,Tone(Rib,1.25f));
                for(int i=0;i<2+level;i++)
                {
                    var start=new Vector3(-1.021f,.078f+i/3*.104f,-.996f+i%3*.116f);
                    Beam(start,start+East*Rand(.405f,.583f),.057f,.056f,Rib,7);
                }
            });
            // Keep corners and the mouth of the gate fixed through upgrades.
            const float r=1.266f;
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 e=East*side*r;
                Wattle(e-North*r,e+North*r,9,.303f);
                Wattle(e-North*r,East*side*.398f-North*r,4,.316f);
                Part(0,()=>
                {
                    for(int j=-1;j<=1;j+=2)
                    {
                        var corner=e+North*(j*r);
                        Beam(corner-Up*.114f,corner+Up*.449f,.046f,.038f,Trunk,6);
                        Binding(corner+Up*.256f,corner+Up*.313f,.053f,Cord);
                    }
                    var gate=East*side*.397f-North*r;
                    Beam(gate-Up*.064f,gate+Up*.432f,.043f,.039f,Trunk,7);
                    Beam(gate+Up*.317f,gate+Up*.392f,.049f,.047f,dye,7);
                });
            }
            Wattle((North-East)*r,(North+East)*r,9,.303f);
        }
    }
}
