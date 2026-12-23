using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void DrawWindfall()
        {
            foreach (var tree in sim.Uprooted)
            {
                var flight=new FlyingCrown(tree,now);
                var root=Ground(tree.Tree.X,tree.Tree.Z);
                var below=Ground(flight.Cell.x,flight.Cell.y);
                var ball=below+Y*flight.Lift;
                if(!InView(root,.55f) && !InView(ball,.55f)) continue;
                int seed=tree.Start+tree.Tree.X*31+tree.Tree.Z*157;
                float age=flight.Age;
                float solid=flight.Power;
                bool water=game.Map.SurfaceHeight(flight.Cell.x,flight.Cell.y)<.042f;
                if (solid>0)
                {
                    Tile(below+Y*.032f,Vector3.right*.83f,Vector3.forward*.61f,Coal,
                        .55f*solid/(1+.78f*flight.Lift),4,1);
                    for (int j=0;j<7;j++)
                    {
                        int k=seed+j*5;
                        var side=flight.Turn*Radial(j*2.4f);
                        var foot=ball+side*(.057f+.052f*Noise(k))*solid;
                        Chip(foot,side,age*.17f+j,(.068f+.041f*Noise(k+1))*solid,
                            Color.Lerp(Silt,Coal,Noise(k+2)*.71f),.97f);
                        var fibre=foot+(side*.135f-flight.Turn*Y*.12f)*solid;
                        Ray(foot,fibre,.027f*solid,.004f,Silt,.93f,.7f,true,1);
                    }
                }

                // Detach leaves at successive heights on the trunk and let
                // the eddy carry them behind the heavier wood.
                for(int j=0;j<34;j++)
                {
                    int k=seed+j*9;
                    float birth=Noise(k)*27;
                    float t=(age-birth)/(6+6*Noise(k+3));
                    if (t<0 || t>1) continue;
                    var release=new FlyingCrown(tree,tree.Start+birth);
                    var p=Ground(release.Cell.x,release.Cell.y)+Y*release.Lift+
                        release.Turn*Y*(.72f+.49f*Noise(k+2));
                    float spin=6.28f*Noise(k+1)+3.6f*t;
                    var d=Radial(spin);
                    var cross=Vector3.Cross(d,Y);
                    p+=d*(.11f+t*(.67f+.81f*Noise(k+4)))+Y*(.59f*t-.74f*t*t);
                    var axis=cross*Cos(spin*2)+Y*Sin(spin*2);
                    float s=Sin(PI*t);
                    var colour=Color.Lerp(new Color(.082f,.227f,.019f),new Color(.539f,.597f,.106f),Noise(k+5));
                    Tile(p,axis*(.091f*s),d*(.047f*s),colour,s,7,1);
                }
                ScatterSoil(root,age,seed,false);
                ScatterSoil(below,age-Uprooting.Impact,seed+937,water);
            }
        }

        private void ScatterSoil(Vector3 centre,float age,int seed,bool water)
        {
            if(age<0 || age>=9) return;
            for(int i=0;i<24;i++)
            {
                int k=seed+i*7;
                float t=Clamp01((age-Noise(k)*1.8f)/(4+3*Noise(k+1)));
                if(t<=0 || t>=1) continue;
                float life=Sin(t*PI);
                var dir=Radial(i*2.4f);
                var p=centre+dir*(.104f+Out(t)*(.46f+.6f*Noise(k+2)))+
                    Y*(4*t*(1-t)*(.13f+.48f*Noise(k+3)));
                if(i%3==0)
                    Glow(p,(.19f+.31f*t)*life,water?Ice:Sand,.54f*life,9+.66f*Noise(k+5),1);
                else if (water)
                    Ray(p-dir*.048f-Y*.066f,p,.031f*life,.012f,Salt,.84f,.31f);
                else
                    Chip(p,dir,i+age*.67f,(.029f+.063f*Noise(k+4))*life,
                        Color.Lerp(Silt,Coal,Noise(k+5)),.94f);
            }
        }
    }
}
