using UnityEngine;
using static UnityEngine.Mathf;
using static PopulousRemake.SkySpirit;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private sealed partial class Drake
        {
            private void Wing(int side)
            {
                int arm=side<0?Left:Right,bone=side<0?NearWing:FarWing;
                var x=East*side;
                var shoulder=At(arm); var elbow=At(arm+Elbow); var wrist=At(arm+Wrist);
                var tips=new Vector3[6];
                for(int j=0;j<tips.Length;j++)tips[j]=WingEnd(side,j);
                Vector3 Rib(int j,float t)
                {
                    var bend=Up*(.078f+.012f*j)+North*((j-1)*.031f)+x*(.097f-.013f*j);
                    // The short inner edge of the wing follows the elbow.
                    if(j==0)bend=-x*.048f-Up*.065f-North*.069f;
                    return Vector3.Lerp(wrist,tips[j],t)+bend*Sin(PI*t);
                }
                Vector3 Web(int j,float t,float s)
                {
                    var point=Vector3.Lerp(Rib(j,t),Rib(j+1,t),s);
                    float bow=Sin(PI*s);
                    var inset=(wrist-Vector3.Lerp(tips[j],tips[j+1],.5f)).normalized;
                    return point+inset*((.185f+.015f*j)*t*t*bow)+Up*(.049f*Sin(PI*t)*bow);
                }
                for(int j=0;j<5;j++)
                {
                    const int strips=12, rows=13;
                    for(int i=0;i<=rows;i++)
                    {
                        float t=Max(.002f,i/(float)rows);
                        for(int col=0;col<=strips;col++)
                        {
                            float s=col/(float)strips;
                            var p=Web(j,t,s);
                            var tangent=Web(j,t,s+.005f)-Web(j,t,s-.005f);
                            var longitudinal=Web(j,t+.005f,s)-Web(j,t-.005f,s);
                            var norm=Vector3.Cross(tangent,longitudinal).normalized;
                            if(norm.y<0)norm=-norm;
                            float edge=1-Abs(2*s-1);
                            var colour=Mix(Oxblood,Garnet,SmoothStep(0,1,(t-.16f)*1.28f));
                            colour=Mix(colour,Lava,.57f*edge*t);
                            Vertex(p,norm,Tone(colour,.71f+.29f*Sqrt(edge)),bone,s,t,Sail,j);
                            if(col>0 && i>0)Stitch(mesh.Count-1,strips+1,side>0);
                        }
                    }
                }
                var root=shoulder-North*.035f;
                // A flexible leading web between shoulder, thumb and first rib.
                for(int i=0;i<=10;i++)
                {
                    float t=i*.1f;
                    var edge=Vector3.Lerp(wrist,root,t);
                    for(int j=0;j<=5;j++)
                    {
                        float s=j*.2f;
                        var p=Vector3.Lerp(edge,Rib(0,t),s)-Up*(.049f*Sin(PI*t)*Sin(PI*s));
                        Vertex(p,Up,Mix(Auburn,Oxblood,s),bone,s,t,Hide);
                        if(i>0 && j>0)Stitch(mesh.Count-1,6,side>0);
                    }
                }
                for(int j=0;j<6;j++)
                {
                    for(int i=0;i<8;i++)
                    {
                        float t=i*.125f;
                        float Radius(float a)=>Lerp(j==5?.058f:.028f,j==5?.016f:.009f,a);
                        var a=Rib(j,t);
                        var b=Rib(j,t+.125f);
                        Sweep(bone,Lacquer,a+(a-b)*.07f,Rib(j,t+.0625f),b+(b-a)*.07f,
                            Radius(t),Radius(t+.06f),Radius(t+.125f),Mix(Char,Bronze,t*.77f),
                            Mix(Char,Bronze,(t+.125f)*.77f),8,2);
                    }
                    var end=tips[j];
                    var outwards=(end-Rib(j,.91f)).normalized;
                    Sweep(bone,Bone,end-outwards*.033f,end+outwards*.094f,
                        end+outwards*(j==5?.217f:.137f)-North*.061f+Up*.011f,
                        j==5?.034f:.024f,.016f,.001f,Bronze,Marrow,8,6);
                }
                Sweep(bone,Scales,shoulder,shoulder+x*.263f+Up*.056f,elbow,.124f,.085f,.084f,Auburn,Garnet,12,9);
                Sweep(bone,Hide,elbow,elbow+x*.224f+Up*.041f+North*.154f,wrist,.084f,.082f,.042f,Char,Garnet,12,9);
                Oval(bone,Lacquer,elbow,new Vector3(.082f,.084f,.112f),Char,Garnet);
                Oval(bone,Lacquer,wrist,new Vector3(.086f,.076f,.104f),Char,Auburn);
                Sweep(bone,Bone,wrist,wrist+North*.109f+Up*.154f,
                    wrist+x*.164f+North*.198f+Up*.144f,.061f,.042f,.001f,Bronze,Marrow,10,8);
                for(int j=0;j<5;j++)
                {
                    var a=Vector3.Lerp(elbow,wrist,(j+.44f)*.18f)+Up*.033f;
                    var tip=a+x*.102f+Up*.078f-North*(.188f-.021f*j);
                    Sweep(bone,j==2?Heraldry:Lacquer,a,a+x*.069f+Up*.104f-North*.064f,tip,
                        .049f,.064f,0,Garnet,Bronze,9,6,.52f);
                }
                // Embossed tribe-coloured pauldrons identify summoners at game zoom.
                for(int j=0;j<3;j++)
                {
                    var a=root+x*.113f+North*(.109f-.095f*j)+Up*.073f;
                    Sweep(bone,Gold,a,a+x*.139f+Up*.123f-North*.036f,
                        a+x*.31f+Up*.042f-North*.189f,.088f,.128f,0,Bronze,Brass,10,8,.47f);
                    Sweep(bone,Heraldry,a+Up*.022f,a+x*.132f+Up*.154f-North*.036f,
                        a+x*.28f+Up*.066f-North*.156f,.069f,.103f,0,Char,Marrow,10,8,.46f);
                }
            }
        }
    }
}
