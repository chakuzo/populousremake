using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private static readonly Color Sienna=new(.51f,.248f,.087f);

        // Opaque chips share the effects mesh. A spinning, lit solid keeps its
        // volume when the camera passes underneath it or a plume tosses it up.
        private void Chip(Vector3 centre,Vector3 axis,float roll,float radius,Color rock,float alpha)
        {
            if(alpha<.01f || radius<.001f)return;
            Vector3 d=Radial(roll),a=d*Cos(roll*.71f)+Y*Sin(roll*.71f);
            Vector3 b=Vector3.Cross(a,axis);
            if(b.sqrMagnitude<.001f)b=Vector3.Cross(a,Y);
            b.Normalize();
            Vector3 n=Vector3.Cross(a,b);
            var p=centre+a*radius;
            var q=centre+(b*.87f-a*.52f)*radius;
            var r=centre-(a*.66f+b*.84f)*radius;
            var top=centre+n*(radius*.72f);
            var bottom=centre-n*(radius*.57f);
            Facet(top,p,q,rock,alpha);
            Facet(top,q,r,rock,alpha);
            Facet(top,r,p,rock,alpha);
            Facet(bottom,q,p,rock,alpha);
            Facet(bottom,r,q,rock,alpha);
            Facet(bottom,p,r,rock,alpha);
        }

        private void Facet(Vector3 a,Vector3 b,Vector3 c,Color hue,float alpha)
        {
            var normal=Vector3.Cross(b-a,c-a);
            if(Vector3.Dot(forward,normal)>=0)return;
            normal.Normalize();
            float lit=Clamp01(.44f+.52f*(.84f*normal.y-.46f*normal.x-.35f*normal.z));
            hue*=.38f+lit*.89f;
            hue.a=alpha;
            int n=vertices.Count;
            var uv=new Vector4(0,0,1,1);
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            colours.Add(hue);colours.Add(hue);colours.Add(hue);
            channels.Add(uv);channels.Add(uv);channels.Add(uv);
            faces.Add(n);faces.Add(n+1);faces.Add(n+2);
        }

        private void Crack(Vector3 from,Vector3 direction,float span,float progress,float power,int seed,int count)
        {
            if(progress<=0 || power<=.01f)return;
            var side=Vector3.Cross(Y,direction);
            var a=Project(from,.036f);
            float u=Clamp01(progress)*count;
            for(int i=1;i<=count && i-1<u;i++)
            {
                int k=seed+i*13;
                float s=Min(i,u)/count;
                float width=(.042f+.06f*Noise(k+1))*power*(1-.43f*s);
                float travel=Clamp01(u-i+1);
                var dest=from+direction*(i*span/count)+side*((Noise(k)-.5f)*.36f+Sin(i*.71f)*.165f);
                var b=Project(Vector3.Lerp(a,dest,travel),.036f);
                if(game.Map.SurfaceHeight(b.x,b.z)>.012f)
                {
                    float light=.68f+.23f*Sin(now*.51f+3.82f*s);
                    Ray(a,b,width*1.62f,width*1.19f,Coal,.94f,-1,true,1);
                    var da=a+Y*.017f;var db=b+Y*.017f;
                    Ray(da,db,width*2.93f,width*1.43f,Flame,light*power,-1,false,.38f);
                    Ray(da,db,width*.49f,width*.21f,Sun,.64f+light*power);
                    if(i%4==2)
                    {
                        var tip=b+side*((Noise(k+3)>.5f?1:-1)*(.18f+Noise(k+2)*.34f))+direction*.19f;
                        var end=Project(Vector3.Lerp(b,tip,Clamp01(u-i)),.051f);
                        Ray(db,end,width,.006f,Coal,.89f,.31f,true,1);
                        Ray(db+Y*.01f,end+Y*.01f,width*.33f,.007f,Rust,1.21f,.26f);
                        Glow(db,.36f+.23f*power,Flame,power*light);
                    }
                }
                a=b;
            }
        }

        private void Tremor(GroundSpellCast cast,Vector3 p,float age,int seed)
        {
            // The fault opens on one of the four cell boundaries. Preview
            // that particular fracture, even when it crosses the map seam.
            var tangent=cast.Side<2?Vector3.forward:Vector3.right;
            var edge=Vector3.Cross(tangent,Y);
            var centre=Ground(Floor(p.x+.5f)-.5f,Floor(p.z+.5f)-.5f);
            float grow=SmoothStep(0,1,age/54);
            float life=SmoothStep(0,1,age/18)*SmoothStep(1,0,(age-59)/7);
            if(age<66)
            {
                Crack(centre,tangent,4.99f,grow,life,seed,22);
                Crack(centre,-tangent,4.99f,grow,life,seed+57,22);
                for(int i=0;i<35;i++)
                {
                    int k=seed+i*13;
                    float t=Repeat(age*.092f+Noise(k),1);
                    var q=centre+tangent*((Noise(k+1)-.5f)*10*grow)+edge*(Noise(k+3)-.5f);
                    if(game.Map.SurfaceHeight(q.x,q.z)<.015f)continue;
                    var at=Project(q,.03f)+Y*(.4f*t);
                    var heat=Sin(PI*t)*life;
                    Glow(at,.18f+.39f*t,Sienna,.21f*heat,9+.42f*Noise(k+2),1);
                    Chip(at+Y*(Sin(PI*t)*.21f),tangent,i+age*.33f,.09f*heat,Ash,heat);
                }
            }
            if(age<58 || age>=83)return;
            for(int i=0;i<62;i++)
            {
                int k=seed+i*17;
                float t=Clamp01((age-58-Noise(k+2)*4)/(7+12*Noise(k)));
                if(t<=0 || t>=1)continue;
                var origin=centre+tangent*((Noise(k+4)-.5f)*10);
                var q=origin+edge*((Noise(k+3)-.5f)*4*t)+tangent*((Noise(k)-.5f)*t);
                var at=Project(q,.06f)+Y*(4*t*(1-t)*(.75f+1.19f*Noise(k+1)));
                var hue=Color.Lerp(Ash,Coal,Noise(k+7));
                Chip(at,tangent,i+t*9.5f,.042f+.124f*Noise(k+5),hue,Fade(t*t*t));
                if(i%5==1)Glow(at,.29f,Flame,1-t);
            }
        }
    }
}
