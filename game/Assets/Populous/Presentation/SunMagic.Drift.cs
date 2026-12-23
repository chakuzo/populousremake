using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private struct SparkPath
        {
            internal PopulousCharacterView Body;
            internal int Seed,Start;
            internal float Last;
            internal Vector3 Point;
            internal bool Lightning;
        }
        private readonly List<SparkPath> trails=new(24);
        private readonly List<(Vector3 at,Vector3 velocity,float when,int seed,bool blue)> motes=new(256);

        private void Scattered(SimUnit person)=>ThrowTrail(person,false);
        private void Shocked(SimUnit person)=>ThrowTrail(person,true);

        private void ThrowTrail(SimUnit person,bool lightning)
        {
            if(person.IsInvisible && person.Tribe!=sim.Viewer)return;
            var body=game.FightingFigure(person);
            if(!body)return;
            for(int i=trails.Count-1;i>=0;i--)
                if(trails[i].Body==body)trails.RemoveAt(i);
            trails.Add(new SparkPath{
                Body=body,Seed=FloorToInt(person.X*41+person.Z*117)+sim.TickNumber,Lightning=lightning,
                Start=sim.TickNumber,Last=-1
            });
        }

        // Emit at fixed sub-turn intervals so faster displays don't leave a
        // thicker trail. Detached sparks stay behind on the bodyâ€™s actual arc.
        private void Blowback()
        {
            for(int i=trails.Count-1;i>=0;i--)
            {
                var path=trails[i];
                var view=path.Body;
                float age=now-path.Start;
                if(age>20 || !view || !view.OnIsland || age>1 && !view.Flight.Tumble)
                {
                    trails.RemoveAt(i);
                    continue;
                }
                var p=view.GroundPosition+Y*.288f;
                if(!InView(p,.2f) || age<.08f)continue;
                float h=view.Flight.Height;
                bool high=h>.14f;
                if(!high && age>2)continue;
                float intensity=Fade(age/21);
                if(path.Last<0 || now-path.Last>1.6f || (p-path.Point).sqrMagnitude>9)
                {
                    path.Last=now;
                    path.Point=p;
                }
                if(path.Lightning)
                {
                    float t=now*2+path.Seed;
                    var axis=(right*Cos(t)+up*Sin(t))*.32f;
                    Bolt(p+axis,p-axis,path.Seed+FloorToInt(now*6),intensity*.8f,.104f,8,false);
                    Glow(p,.412f,Spark,intensity*.66f);
                }
                else Glow(p,.32f,Flame,intensity*.52f,0,.21f);

                for(int j=0;j<6 && now-path.Last>=.29f;j++)
                {
                    int seed=path.Seed+FloorToInt(path.Last*119);
                    Vector3 drift=Radial(Noise(seed)*Tau)*(.018f+.028f*Noise(seed+1))+
                        Y*(.012f+.066f*Noise(seed+2));
                    Vector3 delta=(p-path.Point)/(now-path.Last);
                    path.Last+=.29f;
                    path.Point+=delta*.29f;
                    if(motes.Count<540)motes.Add((path.Point,drift+delta*.103f,path.Last,seed,path.Lightning));
                }
                trails[i]=path;
            }
            for(int i=motes.Count-1;i>=0;i--)
            {
                var (at,velocity,start,seed,blue)=motes[i];
                float age=now-start,t=age/(blue?3.2f:5.7f);
                if(t>=1)
                {
                    motes[i]=motes[^1];
                    motes.RemoveAt(motes.Count-1);
                    continue;
                }
                var p=at+(velocity-Y*(.011f*age))*age;
                p.x=WorldMap.Near(p.x,game.Rig.Focus.x);
                p.z=WorldMap.Near(p.z,game.Rig.Focus.y);
                if(!InView(p,.1f))continue;
                float weight=Fade(t)*(.47f+.47f*Noise(seed+16));
                var hot=blue?Ice:Sun;
                var halo=blue?Spark:Flame;
                Glow(p,.139f*Fade(t)+.024f,halo,weight*.81f);
                Ray(p,p+velocity-Y*(.022f*age),.022f,.006f,hot,weight*1.5f,.06f,true);
                if(!blue && (seed&1)==0)
                {
                    float r=.041f+.118f*t;
                    Tile(p+Y*(.219f*t),right*r,up*r,Ash,Sin(PI*Sqrt(t))*.25f,4,1);
                }
            }
        }

        private void Scuff(PopulousCharacterView view)
        {
            var f=view.Flight;
            if(f.Skid<.64f || f.Speed<.046f || f.Height>.06f || !InView(view.GroundPosition,.11f))return;
            var backwards=(-new Vector3(f.Velocity.x,0,f.Velocity.z)).normalized;
            var side=Vector3.Cross(backwards,Y);
            float k=Clamp01(f.Speed*3.52f);
            for(int i=0;i<5;i++)
            {
                float t=Repeat(f.Skid*.27f+.61f*i,1);
                var p=view.GroundPosition+backwards*(t*.68f*k)+side*(.118f*Sin(i*2.17f));
                float size=.07f+.185f*t;
                Tile(Project(p,.025f+.163f*t),right*size,up*size,Sand,Sin(PI*t)*.56f*k,4,.93f);
            }
        }
    }
}
