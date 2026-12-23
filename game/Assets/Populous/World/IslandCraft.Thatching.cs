using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private List<(int first,float s,float end,float t,float top)> reedStrips;

        // The curve describes the underside of the thatch, from the eaves
        // up to the ridge. Together the battens and their loose ends are one
        // detachable piece. No roof draws into its neighbour's damage step.
        private void Thatch(int step,int panels,int courses,Color32 straw,
            Func<float,float,Vector3> edge,float overhang=.035f,float fringe=.052f)
        {
            reedStrips??=new();
            float seed=Rand(.01f,3.17f);
            Vector3 At(int index,float t)
            {
                float a=Tau*index/panels;
                return edge(a,t)+Up*((1-t)*(.012f*Sin(5*a+seed)+.008f*Cos(9*a+3*t+seed)));
            }
            float v=seed;
            for(int j=0;j<courses;j++)
            {
                float t=j/(float)courses,u=(j+1f)/courses;
                float span=0;
                for(int k=0;k<panels;k++)span+=(At(k,t)-At(k,u)).magnitude;
                float v2=v+.76f*span/panels;
                float s=seed+.17f*j;
                for(int k=0;k<panels;k++)
                {
                    var heel=At(k,t);var next=At(k+1,t);
                    var peak=At(k,u);var end=At(k+1,u);
                    var a=heel+(heel-peak).normalized*overhang+Up*.044f;
                    var b=next+(next-end).normalized*overhang+Up*.044f;
                    var c=end+Up*.003f;var d=peak+Up*.003f;
                    float s2=s+.65f*((a-b).magnitude+(c-d).magnitude)*.5f;
                    Part(step,()=>
                    {
                        var reed=Tone(straw,Rand(.951f,1.059f));
                        float drop=Rand(.78f,1.05f)*fringe;
                        // Return the outer edge with a frayed cut and a
                        // continuous shaded soffit visible from below.
                        reedStrips.Add((Count,s,s2,v-.65f*drop,v));
                        Quad(a-Up*drop,b-Up*drop,b,a,Tone(reed,.731f),Tone(reed,.953f));
                        Quad(a-Up*drop,d-Up*.049f,c-Up*.049f,b-Up*drop,Tone(Trunk,.76f));
                        reedStrips.Add((Count,s,s2,v,v2));
                        Quad(a,b,c,d,Tone(reed,1.056f),Tone(reed,.918f));
                        int tips=Clamp(CeilToInt((a-b).magnitude*23),2,10);
                        for(int l=0;l<tips;l++)
                        {
                            float w=(l+Rand(.04f,.57f))/tips;
                            var root=Vector3.Lerp(a,b,w);
                            var inward=Vector3.Lerp(d,c,w)-root;
                            var tip=root-Up*Rand(.71f,1.61f)*drop-inward.normalized*Rand(.015f,.048f);
                            var across=(b-a)/tips;
                            Tri(root+Up*.003f-across*.163f,tip,
                                root+across*Rand(.353f,.916f)+inward*Rand(.13f,.53f)+Up*.007f,
                                reed,Tone(reed,.78f),Tone(reed,1.17f));
                        }
                    });
                    s=s2;
                }
                v=v2;
            }
        }

        // A radius on the unit circle expanded toward the corners of a
        // rectangle. Power 2 gives a circle, 8 gives soft square corners.
        private static Vector3 Rounded(float radians,float halfX,float halfZ,float power)
        {
            var d=Radial(radians);
            float r=Pow(Pow(Abs(d.x),power)+Pow(Abs(d.z),power),-1f/power);
            return new Vector3(d.x*halfX*r,0,d.z*halfZ*r);
        }

        private void HipRoof(Vector3 p,float width,float depth,float ridge,float low,float high,
            int step,int rows,Color32 straw,int panels=32)
        {
            Vector3 Slope(float a,float t)
            {
                float x=Lerp(width,ridge,t),z=Lerp(depth,.051f,t);
                float bow=.052f*Sin(PI*t);
                float sag=.035f*Cos(4*a)*(1-t)+.026f*Abs(Cos(a));
                return p+Rounded(a,x,z,Lerp(6.5f,4.6f,t))+Up*(Lerp(low,high,t)+bow-sag);
            }
            Thatch(step,panels,rows,straw,Slope);
            Part(step,()=>
            {
                var cap=p+Up*(high+.016f);
                Beam(cap-East*(ridge+.046f),cap+East*(ridge+.046f),.081f,.079f,straw,9);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var edge=cap+East*(sign*(ridge-.048f));
                    Beam(edge-East*.016f,edge+East*.016f,.089f,.091f,Trunk,9);
                    for(int j=0;j<2;j++)
                    {
                        var peak=edge+North*(j==0?.096f:-.096f)+Up*.145f;
                        Beam(2*edge-peak-Up*.028f,peak,.023f,.014f,Rib,6);
                    }
                }
                // Keep the corners rounded while the ridge stays straight.
                for(int k=0;k<4;k++)
                {
                    var e=Slope(PI*.25f+PI*.5f*k,0);
                    var m=Slope(PI*.25f+PI*.5f*k,.5f);
                    var top=Slope(PI*.25f+PI*.5f*k,1);
                    Strut(e+Up*.026f,m+Up*.051f,.015f,Rib);
                    Strut(m+Up*.051f,top+Up*.037f,.014f,Rib);
                }
            });
        }

        // Projections on the flat limewashed panels. The signs are painted
        // on both long walls so each building reads on the return journey.
        private void Chevron(Vector3 centre,Vector3 x,Vector3 y,Color32 colour,bool hollow=false)
        {
            void Stroke(Vector3 start,Vector3 end,Vector3 width)
                =>Quad(start-width,start+width,end+width,end-width,colour);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var side=centre+sign*x;
                Stroke(side,centre+y,y*.132f);
                Stroke(side,centre-y,y*.132f);
            }
            if(!hollow)
                Quad(centre-x*.45f,centre+y*.456f,centre+x*.45f,centre-y*.456f,colour);
        }

        private void Binding(Vector3 p,Vector3 end,float radius,Color32 fibre)
        {
            var d=(end-p).normalized;
            Beam(p,end,radius,radius*.989f,fibre,7,.08f,false);
            Beam(p-d*.006f,p+d*.012f,radius*1.061f,radius*1.056f,Tone(fibre,.71f),7,.04f,false);
            Beam(end-d*.011f,end+d*.008f,radius*1.062f,radius*1.049f,Tone(fibre,.72f),7,.04f,false);
        }
    }
}
