using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class ReincarnationEffects : MonoBehaviour
    {
        private const int WaveTurns=26;
        private IslandSession session;
        private readonly List<Display> active=new();
        private readonly List<SpriteRenderer> pool=new();
        private int used;
        private AudioSource sound;

        private struct Display
        {
            internal int Start;
            internal bool Water;
            internal float X,Z;
        }

        internal void Initialize(IslandSession game)
        {
            session=game;
            sound=game.RegisterEffectSource(gameObject.AddComponent<AudioSource>());
            sound.playOnAwake=false;
            session.Sim.ReincarnationStarted+=PrepareHome;
            if(IslandHud.Modern) { enabled=false;return; }
            foreach (var wave in session.Sim.ReincarnationsSince(session.Sim.TickNumber-WaveTurns+1))
                active.Add(new Display{Start=wave.start,X=wave.x,Z=wave.z});
            session.Sim.DrowningStarted+=Splash;
        }

        private void OnDestroy()
        {
            if (session==null || session.Sim==null) return;
            session.Sim.ReincarnationStarted-=PrepareHome;
            session.Sim.DrowningStarted-=Splash;
        }

        private void Splash(SimUnit person) => active.Add(new Display {
            Start=session.Sim.TickNumber, X=person.X, Z=person.Z, Water=true
        });

        private void PrepareHome(Tribe tribe,float x,float z)
        {
            if(!IslandHud.Modern)active.Add(new Display{Start=session.Sim.TickNumber,X=x,Z=z});
            var focus=session.Rig.Focus;
            float distance=Vector2.Distance(focus,new Vector2(WorldMap.Near(x,focus.x),WorldMap.Near(z,focus.y)));
            var clip=session.Art.FightSound("REIN_BUILD");
            if (clip && distance<20) sound.PlayOneShot(clip,.4f*(1-distance/20));
        }

        private void LateUpdate()
        {
            int previous=used;
            used=0;
            for (int i=active.Count-1;i>=0;i--)
            {
                var display=active[i];
                float age=session.Sim.TickNumber-display.Start+session.RenderTurnFraction;
                if (age>=(display.Water ? 16 : WaveTurns)) { active.RemoveAt(i); continue; }
                var centre=session.WorldPoint(display.X,display.Z);
                var view=session.Rig.Camera.WorldToViewportPoint(centre);
                if (view.z<=0 || view.x<-.4f || view.x>1.4f || view.y<-.4f || view.y>1.4f) continue;
                if (display.Water)
                    Place(session.Art.WaterSplash[Mathf.FloorToInt(age)],centre+Vector3.up*.025f,.65f,1);
                else DrawHome(display,centre,age);
            }
            for (int i=used;i<previous;i++) pool[i].enabled=false;
        }

        private void DrawHome(Display home,Vector3 centre,float age)
        {
            for (int i=0;i<32;i++)
            {
                float origin=i*Mathf.PI/16;
                for (int trail=0;trail<7;trail++)
                {
                    float phase=age-1-trail;
                    if (phase<(trail==0 ? 0 : -1) || phase>=20 || age<1) continue;
                    // The native large sparks sweep through 16 degrees per turn, from
                    // radius 320 out to 2048. Each small spark stays where it was shed.
                    float r=phase<0 ? 0 : Mathf.Min(2048,320+160*phase)/512;
                    float angle=origin+(phase+1)*.28f;
                    float x=home.X+r*Mathf.Sin(angle),z=home.Z+r*Mathf.Cos(angle);
                    Vector3 pos=session.WorldPoint(x,z);
                    if (trail==0)
                    {
                        pos.y=centre.y+.035f;
                        Place(session.Art.HomeSparkles[Mathf.FloorToInt(phase)%6],pos,1,1);
                    }
                    else
                    {
                        pos.y=phase<0 ? centre.y-40*WorldMap.HeightScale : centre.y+.025f;
                        // Effect 61 retains full size and opacity for its six turns.
                        Place(session.Art.HomeSparkles[6+(trail-1)%6],pos,1,1);
                    }
                }
                float puff=age-5;
                if (puff>=0 && puff<5)
                {
                    float radius=puff*.105f, angle=origin*7;
                    var pos=centre+new Vector3(radius*Mathf.Sin(angle),(90-14*puff)*WorldMap.HeightScale,radius*Mathf.Cos(angle));
                    Place(session.Art.BuildingDust[puff<2 ? 0 : 4],pos,1,.6f);
                }
            }
        }

        private void Place(Sprite image,Vector3 position,float scale,float alpha)
        {
            if (used==pool.Count)
            {
                var renderer=new GameObject("Reincarnation particle").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform,false);
                pool.Add(renderer);
            }
            var part=pool[used++];
            part.enabled=true;
            part.sprite=image;
            part.color=new Color(1,1,1,alpha);
            part.transform.SetPositionAndRotation(position,session.Rig.Camera.transform.rotation);
            part.transform.localScale=Vector3.one*scale;
        }
    }
}
