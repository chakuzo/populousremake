using UnityEngine;
using static UnityEngine.Mathf;
using static PopulousRemake.SkySpirit;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private sealed partial class Drake
        {
            private void Crown()
            {
                Vector3 p=At(Skull),chin=At(SkySpirit.Jaw),nose=p+North*.431f+Up*.013f;
                Oval(Skull,Lacquer,p+North*.132f+Up*.051f,new Vector3(.195f,.157f,.207f),Oxblood,Garnet,9,20);
                Sweep(Skull,Lacquer,p+Up*.10f+North*.114f,p+North*.262f+Up*.069f,nose,
                    .163f,.092f,.097f,Auburn,Garnet,18,12,.707f,.066f);
                Oval(Skull,Lacquer,nose,new Vector3(.098f,.067f,.085f),Char,Auburn,-13,16);
                Oval(Skull,Coal,p+North*.266f-Up*.022f,new Vector3(.095f,.026f,.18f),Garnet,Lava,4);
                Oval(SkySpirit.Jaw,Hide,chin+North*.168f-Up*.015f,new Vector3(.10f,.064f,.207f),Oxblood,Bronze,0,16);
                Oval(SkySpirit.Jaw,Coal,chin+North*.184f+Up*.021f,new Vector3(.089f,.021f,.177f),Garnet,Lava);
                Sweep(SkySpirit.Jaw,Bone,chin-Up*.03f,chin-Up*.131f-North*.027f,chin-Up*.173f-North*.131f,
                    .062f,.036f,.002f,Auburn,Brass);
                // A gilded central keel breaks up the profile of the snout.
                Sweep(Skull,Gold,p+North*.376f+Up*.076f,p+North*.15f+Up*.161f,
                    p+North*.044f+Up*.268f,.009f,.047f,.001f,Bronze,Brass,9,10,.63f);
                for(int s=-1;s<=1;s+=2)
                {
                    var x=East*s;
                    var brow=p+North*.195f+Up*.11f;
                    var eye=brow+x*.151f+North*.044f-Up*.024f;
                    Oval(Skull,Hide,eye,new Vector3(.046f,.058f,.093f),Dark,Char,26);
                    Oval(Skull,Eye,eye+x*.019f+North*.008f,new Vector3(.041f,.030f,.062f),Lava,Marrow,26);
                    Oval(Skull,Lacquer,eye+x*.058f+North*.017f-Up*.003f,new Vector3(.006f,.023f,.009f),Char,Dark,-8,8);
                    var ridge=brow+North*.116f+x*.135f-Up*.028f;
                    Sweep(Skull,Lacquer,ridge,brow+x*.199f+Up*.058f,
                        brow+x*.204f+Up*.093f-North*.174f,.017f,.064f,.014f,Bronze,Garnet,10,8,.72f);
                    var cheek=eye-Up*.054f;
                    Sweep(Skull,Gold,cheek+North*.091f-x*.046f,cheek+x*.124f-Up*.025f,
                        cheek+x*.121f-North*.247f+Up*.072f,.011f,.027f,0,Brass,Bronze);
                    // Two sweep-back horns and a second, lower pair of hooks.
                    var horn=p+North*.091f+x*.11f+Up*.143f;
                    var curve=horn+x*.192f+Up*.168f-North*.172f;
                    var point=horn+x*.163f+Up*.252f-North*.517f;
                    Sweep(Skull,Bone,horn,curve,point,.092f,.059f,.001f,Bronze,Marrow,14,15,.90f,.083f);
                    Sweep(Skull,Lacquer,horn-Up*.035f,horn+x*.085f+Up*.091f-North*.082f,
                        horn+x*.113f+Up*.108f-North*.157f,.098f,.093f,.064f,Auburn,Char,10,7);
                    Sweep(Skull,Gold,horn+x*.088f+Up*.086f-North*.118f,
                        horn+x*.108f+Up*.10f-North*.14f,horn+x*.121f+Up*.117f-North*.17f,
                        .075f,.081f,.061f,Bronze,Marrow,12,4);
                    for(int j=0;j<4;j++)
                    {
                        var a=p+North*.135f+x*.131f+Up*(.118f-j*.046f);
                        float h=.174f-.087f*j;
                        var blade=a+x*(.099f+.027f*j)+Up*h-North*(.381f-.025f*j);
                        Sweep(Skull,j==3?Bone:Lacquer,a,a+x*.138f+Up*(h*.36f)-North*.067f,blade,
                            .066f,.091f,.001f,j==3?Char:Garnet,j==3?Marrow:Lava,9,7,.64f,.1f);
                    }
                    var nostril=nose+Up*.044f+x*.053f+North*.032f;
                    Oval(Skull,Hide,nostril,new Vector3(.022f,.013f,.036f),Dark,Char,26,9);
                    Oval(Skull,Coal,nostril+Up*.009f,new Vector3(.012f,.008f,.022f),Bronze,Lava,25,8);
                    Sweep(Skull,Hide,p+x*.132f+North*.117f,p+x*.092f+North*.319f-Up*.037f,
                        nose+x*.058f-Up*.03f,.032f,.029f,.016f,Char,Auburn,8,7,.94f);
                    for(int i=0;i<7;i++)
                    {
                        float length=i==1?.079f:i==4?.055f:.032f;
                        var fang=nose+North*(.024f-.046f*i)+x*(.063f+.0106f*i)-Up*(.034f-.003f*i);
                        Sweep(Skull,Bone,fang,fang-Up*length*.74f+North*.008f,
                            fang-Up*length-North*.016f,i==1?.021f:.014f,.012f,0,Brass,Marrow,6,4);
                    }
                    for(int i=0;i<4;i++)
                    {
                        var a=chin+North*(.304f-.06f*i)+x*(.061f+.009f*i)+Up*.009f;
                        Sweep(SkySpirit.Jaw,Bone,a,a+Up*.037f+North*.004f,a+Up*.048f-North*.014f,
                            .015f,.01f,0,Brass,Marrow,6,4);
                    }
                }
            }

            private void Claws(int side,bool front)
            {
                int joint=front ? (side<0?LeftClaw:RightClaw) : (side<0?Left:Right)+Talon;
                int foot=front ? (side<0?LeftHand:RightHand) : (side<0?LeftFoot:RightFoot);
                var x=East*side;
                var a=At(joint);
                var b=At(foot);
                float r=front?.064f:.108f;
                var knee=Vector3.Lerp(a,b,.52f)+x*.052f-North*(front?.091f:.156f);
                Sweep(joint,Scales,a,knee+North*.054f+Up*.044f,knee,r,r*1.26f,.55f*r,Garnet,Oxblood,11,7);
                Oval(joint,Lacquer,knee,Vector3.one*r*.618f,Auburn,Char);
                Sweep(joint,Hide,knee,knee+North*.082f-Up*.075f,b,.57f*r,r*.48f,r*.38f,Char,Garnet);
                Sweep(joint,Bone,knee,knee-North*.041f-Up*.03f,knee-North*.113f,
                    .036f,.017f,0,Bronze,Marrow,8,4);
                Oval(foot,Lacquer,b,new Vector3(.062f,.035f,.056f),Char,Auburn);
                for(int i=-1;i<=1;i++)
                {
                    float h=front?.068f:.095f;
                    Vector3 toe=b+x*i*.059f+North*(i==0?h:h*.8f)-Up*.029f;
                    Sweep(foot,Lacquer,b,toe+Up*.043f-North*.003f,toe,
                        .026f,.032f,.018f,Auburn,Bronze,7,4);
                    Sweep(foot,Bone,toe,toe-Up*.063f+North*.019f,toe-Up*.075f-North*.045f,
                        .019f,.015f,0,Brass,Marrow,7,5);
                }
            }
        }
    }
}
