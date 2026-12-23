using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void FireStone(FireMeteor rock,Vector3 p,float t,bool volcano,bool opening)
        {
            int seed=rock.Start*7+FloorToInt(rock.OriginX*17);
            float size=volcano?.137f:opening?.528f:.291f;
            var prev=p;
            for(int n=1;n<=8;n++)
            {
                float u=n/8f;
                float fade=1-u;
                var tail=MeteorPoint(rock,Max(0,t-u*(volcano?2.55f:3.3f)),opening);
                var centre=tail+right*(Sin(now*.73f+seed+u*3)*size*u*.62f);
                Ray(prev,centre,(1.87f-u)*size,(1.76f-u)*size,Ember,fade*1.54f,fade*1.38f,false,.51f);
                Ray(prev,centre,(1.04f-u)*size,(1-u)*size,Sun,fade*1.35f,fade*1.1f);
                if(!volcano)
                {
                    var side=right*Sin(n*4.192f+t)*size;
                    var r=size*(.91f+u*.82f);
                    var ash=Color.Lerp(new Color(.51f,.089f,.019f),Coal,Out(u));
                    Glow(centre+side*.73f,r,ash,.68f*Sin(PI*u),9+.71f*Noise(seed+n),.93f);
                    var ember=centre+side*1.68f;
                    Ray(ember,ember+.33f*(tail-p),.017f,.005f,Sun,.84f*fade,0);
                }
                prev=centre;
            }
            var velocity=p-MeteorPoint(rock,Max(0,t-.32f),opening);
            Glow(p,size*5.24f,Flame,1.31f,0,.34f);
            Glow(p,size*1.32f,Sun,1.45f,1);
            var v=velocity.normalized;
            float turn=seed%63+t*.73f;
            Chip(p,v,turn,size,Coal,1);
            for(int n=0;n<(volcano?3:6);n++)
            {
                var d=Radial(n*2.41f+turn);
                var offset=d*(.37f+.16f*Cos(n+turn))+Y*(.34f*Sin(n*1.42f+turn));
                Chip(p+size*offset,d,turn+n*1.77f,size*.653f,Color.Lerp(Coal,Sienna,.26f+.21f*Sin(n+turn)),1);
            }
            var front=p+v*size*.74f;
            Glow(front,size*1.61f,Sun,1.41f);
            if(volcano)return;
            Glow(p-forward*size*.55f,size*1.15f,Salt,1,19.12f+.7f*Noise(seed),1);
            var mark=Ground(rock.X,rock.Z);
            float near=Clamp01((3.04f-p.y+mark.y)/2.89f);
            if(near<=0)return;
            float core=opening?FireDisasterCast.OpeningCore:FireDisasterCast.RainCore;
            Print(mark,seed,core,near*.77f,Ember,4,.24f);
            Circle(mark,core*(.16f+.84f*Fade(near)),.043f,Sun,.71f*near,true,
                   seed+now*.43f,4.71f,steps:15);
        }

        // Wind blows a veil of sparks across the whole shower. Every actual
        // strike and warning on the ground still belongs to an individual shot.
        private void StormAsh(Vector3 centre,float age,int seed)
        {
            const float extent=FireDisasterCast.StormRadius;
            float rain=Out(age/8)*Fade((age-219)/13);
            float width=extent*(.64f+.36f*Out(age/6));
            Print(centre,seed,width,rain*.9f,Flame,18.35f,.87f);
            for(int i=0;i<118;i++)
            {
                int k=seed+i*23;
                float u=Repeat(age*(.034f+.039f*Noise(k))+Noise(k+5),1);
                var wind=new Vector3(.71f+.29f*Sin(k+age*.11f),0,.36f);
                var d=Radial(i*2.4011f+Noise(k+7)*.19f+Sin(age*.06f+i)*.041f);
                float offset=i%3==0 ? .854f+.132f*Noise(k+3) : Sqrt(Noise(k+3))*.889f;
                if(i%3==0)
                {
                    var from=Project(centre+d*(width*offset),.091f);
                    float s=Sin(u*PI)*(.36f+.6f*Noise(k+6));
                    float h=.16f+.65f*Noise(k+1);
                    Glow(from,h,Ember,.49f*rain*s);
                    Tile(from+Y*(h*.958f),right*(.864f*h),(Y+d*.27f)*h,new Color(1,.25f,.027f),rain*s,20.1f+Noise(k)*.61f,.7f);
                    continue;
                }
                var q=centre+d*(width*offset)+wind*(u-.39f);
                var p=Project(q,.13f+4.38f*(1-u));
                float life=rain*Sin(u*PI);
                Ray(p,p+Y*(.13f+Noise(k+7)*.14f)-.091f*wind,.021f,.004f,Ember,life*1.22f,.02f);
                Glow(p,.024f,Sun,life*1.34f,1);
            }
        }

        private void RainImpact(FireMeteor rock,Vector3 p,float age,bool volcano,bool opening)
        {
            int seed=rock.Start*31+FloorToInt(rock.OriginZ*19);
            bool sea=game.Map.SurfaceHeight(rock.X,rock.Z)<.039f;
            var q=p+Y*.129f;
            float hot=Fade(age/(sea?5f:volcano?8:13));
            float spark=Fade(age/4.46f);
            float strength=volcano?.72f:opening?2.2f:1.32f;
            float core=volcano?.79f:opening?FireDisasterCast.OpeningCore:FireDisasterCast.RainCore;
            float extent=volcano?1.32f:opening?FireDisasterCast.OpeningWave:FireDisasterCast.RainWave;
            if(!volcano && !sea)
            {
                float ash=Fade((age-18)/26);
                Print(p,seed,core*(.43f+.79f*Out(age/3)),ash,HotInk(age),15+.84f*hot);
                if(opening)Shatter(p,age,seed);
            }
            if(sea && age<16)Spray(p+Y*.039f,age);
            if(age>=21 || (volcano && age>=15))return;

            for(int j=0;j<(volcano?4:8);j++)
            {
                int k=seed+j*11;
                float t=age/((volcano?6f:12)+8*Noise(k));
                if(t>=1)continue;
                var d=Radial(j*2.4f+seed);
                float radius=.1f+.51f*Out(t);
                float height=.11f+t*(.83f+1.51f*Noise(k+1));
                var centre=q+d*(.47f*Out(t*2))+new Vector3(.67f*t*t,height,.31f*t*t);
                var colour=sea?Color.Lerp(Ice,Salt,t):Color.Lerp(new Color(.39f,.087f,.018f),Coal,Out(t*2.21f));
                Glow(centre,radius,colour,(sea?.44f:.79f)*strength*Fade(t),9+Noise(k+4)*.82f,1);
                if(!sea && j<6 && t<.61f)
                {
                    float u=t/.61f;
                    var fragment=Project(p+d*(.167f+u*(.741f+.38f*Noise(k+2))),.061f+.78f*Sin(u*PI));
                    Chip(fragment,d,k%67+t*8,.039f+.061f*Noise(k+3),Sienna,Fade(u));
                    Glow(fragment,.19f,Flame,Fade(u));
                }
            }

            if(hot>0)
            {
                if(!sea)FireCone(q,1.07f*strength,hot,seed,false);
                Circle(p,extent*(.14f+.86f*Out(age/6)),.104f,sea?Salt:Flame,Fade(age/6)*1.36f,steps:36);
                Glow(q,1.16f*strength,Flame,hot*1.28f,0,.36f);
                Glow(q+Y*.151f,.41f,Sun,spark*1.65f,4);
                if(volcano)Star(q+Y*.151f,.87f*strength,Milk,spark*1.27f,.11f);
                Burst(q,age,seed,Flame,Milk,.78f*strength,volcano?9:17);
            }
        }

        // The first rock breaks open into long spokes. Let the
        // whiter, faster pulse mark the lethal part of the impact.
        private void Shatter(Vector3 p,float age,int seed)
        {
            if(age>18)return;
            const float core=FireDisasterCast.OpeningCore,wave=FireDisasterCast.OpeningWave;
            var basePoint=p+Y*.17f;
            float flash=Fade(age/5.2f);
            Print(p,seed,core,flash*1.55f,Milk,4,.11f);
            for(int i=0;i<37;i++)
            {
                int k=seed+47*i;
                float t=age/(8+10*Noise(k));
                if(t>=1)continue;
                var d=Radial(i*2.39996f+seed*.39f);
                float r=Lerp(core*.78f,wave,Noise(k+1));
                float height=.153f+(.46f+2.05f*Noise(k+3))*Sin(PI*t);
                var q=Project(p+d*(r*Out(t)),height);
                var trail=Vector3.Lerp(basePoint,q,.57f+t*.33f);
                Ray(trail,q,.011f,.074f,Ember,.037f,1.39f*Fade(t));
                Ray(trail,q,.006f,.031f,Milk,.017f,1.31f*Fade(t),true);
                Glow(q,.185f,Flame,Fade(t));
                if(i%2==0)
                {
                    Chip(q,d,t*17+k*.074f,.132f*Fade(t),Sienna,Fade(t));
                    var vent=Project(p+d*(core*Out(age/3)*(.69f+.29f*Noise(k+5))),.11f);
                    float h=.41f+1.045f*Noise(k+2);
                        Glow(vent+Y*.17f,h*.52f,Ember,.62f*Fade(t));
                    Tile(vent+Y*(h*.976f),right*(h*.79f),(Y+d*.39f)*h,Sun,Fade(t),20.15f+Noise(k)*.64f,.73f);
                }
            }
        }

        private static Color HotInk(float age)=>Color.Lerp(Sun,Flame,Out(age/5));

        // Use the terrain's corners and centres. The four wedges also
        // follow cells changing diagonals while the landscape settles.
        private void Print(Vector3 foot,int seed,float radius,float opacity,Color hue,float kind,float absorb=1)
        {
            if(opacity<.001f || radius<.001f)return;
            Vector3 u=Radial(seed)/radius,v=Vector3.Cross(Y,u);
            hue.a=opacity;
            const float offset=TerrainSurface.VertexOffset;
            int x0=FloorToInt(foot.x-radius-offset),x1=CeilToInt(foot.x+radius-offset);
            int z0=FloorToInt(foot.z-radius-offset),z1=CeilToInt(foot.z+radius-offset);
            int start=vertices.Count,stride=x1-x0+1;
            for(int z=z0;z<=z1;z++)
            for(int x=x0;x<=x1;x++)
                Point(x+offset,z+offset);
            for(int z=z0;z<z1;z++)
            for(int x=x0;x<x1;x++)
            {
                int a=start+(z-z0)*stride+x-x0,b=a+stride,m=vertices.Count;
                Point(x+offset+.5f,z+offset+.5f);
                Wedge(a,b,m);Wedge(b,b+1,m);Wedge(b+1,a+1,m);Wedge(a+1,a,m);
            }
            void Point(float x,float z)
            {
                var d=new Vector3(x-foot.x,0,z-foot.z);
                vertices.Add(Ground(x,z)+Y*.024f);
                colours.Add(hue);
                channels.Add(new Vector4(Vector3.Dot(d,u),Vector3.Dot(d,v),kind,absorb));
            }
            void Wedge(int a,int b,int m)
            {
                faces.Add(a);faces.Add(b);faces.Add(m);
            }
        }
    }
}
