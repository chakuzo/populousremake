using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class ConvertView : MonoBehaviour
    {
        private struct Spark
        {
            internal SpriteRenderer Renderer;
            internal float X,Z;
            internal int Altitude, Born;
            internal bool Ground;
        }
        private IslandSession session;
        private WildConversion cast;
        private int audibleFrom;
        private readonly List<Spark> live = new List<Spark>();
        private readonly Stack<SpriteRenderer> reusable = new Stack<SpriteRenderer>();
        private int lastTick;

        internal void Initialize(IslandSession session, WildConversion cast)
        {
            this.session=session; this.cast=cast;
            audibleFrom=session.Sim.TickNumber+(session.RestoringSpellViews ? 1 : 0);
            // Rebuild only particles still alive when the player loads a long cast.
            int history=Mathf.Max(session.Art.LightningSparks.Length, Mathf.CeilToInt(session.Art.ConvertSparkles.Length/2.5f));
            lastTick=Mathf.Max(cast.StartTurn-1, session.Sim.TickNumber-history);
            cast.Recruited+=OnRecruit;
            session.PlayIncantation(cast.Owner, "CONVERT", cast.SourceX, cast.SourceZ, cast.StartTurn);
        }

        private void OnDestroy()
        {
            if (cast!=null) cast.Recruited-=OnRecruit;
        }

        private void OnRecruit(WildPerson person) => Play("CONVERT",person.X,person.Z);

        private void Play(string cue,float x,float z) =>
            session.PlaySpellSound(session.Art.FightSound(cue), cast.Owner, x, z, .55f);

        private void Add(float x,float z,int altitude,int tick,bool ground)
        {
            SpriteRenderer renderer;
            if (reusable.Count!=0) { renderer=reusable.Pop(); renderer.enabled=true; }
            else
            {
                renderer=new GameObject("Spell sparkle").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform,false);
            }
            renderer.color=ground ? Color.white : new Color(1,1,1,.6f);
            live.Add(new Spark {Renderer=renderer,X=x,Z=z,Altitude=altitude,Born=tick,Ground=ground});
        }

        private void LateUpdate()
        {
            if (session==null || cast==null) return;
            int now=session.Sim.TickNumber;
            while (lastTick<now)
            {
                int tick=++lastTick;
                if (!IslandHud.Modern && tick<=cast.ImpactTurn)
                    cast.Flight.Emit(tick-cast.StartTurn,(x,z,alt)=>Add(x,z,alt,tick,false));
                if (tick==cast.ImpactTurn && tick>=audibleFrom) Play("CONVERT_WILD",cast.X,cast.Z);
                if (!IslandHud.Modern && tick>cast.ImpactTurn && tick<cast.ExpiresAt)
                {
                    for (int i=0;i<4;i++)
                    {
                        // Address each spark by its birth turn, so a restored cast
                        // and a paused or skipped frame have exactly the same trail.
                        int index=(tick-cast.ImpactTurn)*4+i;
                        double a=index*2.39996323+cast.StartTurn*.73+(int)cast.Owner*1.13;
                        float radius=WildConversion.Radius;
                        Add(cast.X+radius*(float)System.Math.Cos(a),cast.Z+radius*(float)System.Math.Sin(a),0,tick,true);
                    }
                }
            }
            for (int i=live.Count-1;i>=0;i--)
            {
                var spark=live[i];
                int age=now-spark.Born;
                var sprites=spark.Ground ? session.Art.ConvertSparkles : session.Art.LightningSparks;
                int frame=spark.Ground ? Mathf.FloorToInt((age+session.RenderTurnFraction)*2.5f) : age;
                if (frame>=sprites.Length)
                {
                    spark.Renderer.enabled=false; reusable.Push(spark.Renderer); live.RemoveAt(i); continue;
                }
                Vector3 p=session.WorldPoint(spark.X,spark.Z);
                if (spark.Ground) p.y+=.035f;
                else p.y+=spark.Altitude*WorldMap.HeightScale-session.Map.SurfaceHeight(spark.X,spark.Z);
                spark.Renderer.sprite=sprites[frame];
                spark.Renderer.transform.SetPositionAndRotation(p,session.Rig.Camera.transform.rotation);
            }
            if (now>=cast.ExpiresAt && live.Count==0) Destroy(gameObject);
        }
    }
}
