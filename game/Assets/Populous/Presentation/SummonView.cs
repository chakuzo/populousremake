using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class SummonView : MonoBehaviour
    {
        private struct Particle
        {
            public SpriteRenderer Image;
            public float X,Z,Altitude,VelocityY;
            public int Kind,Born,Life;
        }

        private readonly List<Particle> particles=new List<Particle>();
        private IslandSession session;
        private FollowerSpellCast cast;
        private System.Random random;
        private int lastTurn, audibleFrom;

        internal void Initialize(IslandSession game,FollowerSpellCast spell)
        {
            session=game; cast=spell; lastTurn=spell.StartTurn-1;
            audibleFrom=game.Sim.TickNumber;
            random=new System.Random(spell.StartTurn*31+17);
            string cue=spell.Model switch {4=>"WIND",9=>"GHOST",11=>"SWAMP",_=>"ANGEL"};
            game.PlayIncantation(spell.Owner, cue, spell.Flight, spell.StartTurn);
        }

        private void Play(string cue) =>
            session.PlaySpellSound(session.Art.FightSound(cue), cast.Owner, cast.X, cast.Z, .52f);

        private Particle New(int kind,int turn,int life)
        {
            var sprite=new GameObject().AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform,false);
            return new Particle{Image=sprite,Kind=kind,Born=turn,Life=life,X=cast.X,Z=cast.Z};
        }

        private void EmitEffects(int turn)
        {
            int age=turn-cast.ImpactTurn;
            if (!IslandHud.Modern && age<=0)
                cast.Flight.Emit(turn-cast.StartTurn,(x,z,alt)=>{
                    var spark=New(0,turn,session.Art.LightningSparks.Length);
                    spark.X=x; spark.Z=z; spark.Altitude=alt;
                    spark.Image.color=new Color(1,1,1,.6f);
                    particles.Add(spark);
                });
            if (turn>=audibleFrom && age==0 && cast.Model==9) Play("SP_GHOST");
            if (turn>=audibleFrom && age==0 && cast.Model==13)
                session.PlaySpellSound(session.Art.FightSound("SP_ANGEL"),cast.Owner,cast.X,cast.Z,.70f);
            if (!IslandHud.Modern && cast.Model==9 && age==1)
            {
                for (int i=0;i<81;i++)
                {
                    var p=New(1,turn,7);
                    p.X+=(float)random.NextDouble()-.5f; p.Z+=(float)random.NextDouble()-.5f;
                    p.Altitude=session.Map.SurfaceHeight(p.X,p.Z)/WorldMap.HeightScale;
                    p.VelocityY=10;
                    particles.Add(p);
                }
            }
        }

        private void LateUpdate()
        {
            int now=session.Sim.TickNumber;
            while(lastTurn<now) EmitEffects(++lastTurn);
            for(int i=particles.Count-1;i>=0;i--)
            {
                var p=particles[i];
                int age=now-p.Born;
                if (age>=p.Life) { Destroy(p.Image.gameObject); particles.RemoveAt(i); continue; }
                float x=p.X, z=p.Z, altitude=p.Altitude+p.VelocityY*age;
                if (p.Kind==0) p.Image.sprite=session.Art.LightningSparks[age];
                else p.Image.sprite=session.Art.BuildingDust[age<4 ? 0 : 4];
                var point=session.WorldPoint(x,z);
                point.y+=altitude*WorldMap.HeightScale-session.Map.SurfaceHeight(x,z);
                p.Image.transform.SetPositionAndRotation(point,session.Rig.Camera.transform.rotation);
            }
            if(now>=cast.PulseTurn+24 && particles.Count==0) Destroy(gameObject);
        }
    }

    public sealed partial class IslandSession
    {
        private void ShowGhostDispersal(SimUnit person)
        {
            if (!IslandHud.Modern && person.IsGhost) StartCoroutine(DisperseGhost(person));
        }

        private IEnumerator DisperseGhost(SimUnit person)
        {
            var simulation=Sim;
            // A lethal wound leaves the zero-life image in place for one turn.
            // Reaching a fight removes the image on the same turn as the column.
            int born=simulation.TickNumber+(person.IsDying ? 1 : 0);
            var obj=new GameObject("Ghost dispersal");
            obj.transform.SetParent(island.transform,false);
            var image=obj.AddComponent<SpriteRenderer>();
            image.color=(uint)person.Tribe<4 ? Art.GhostDispersalTint[(int)person.Tribe] : IslandCraft.Clan((int)person.Tribe);
            Vector3 point=WorldPoint(person.X,person.Z)+Vector3.up*person.AirHeight*WorldMap.HeightScale;
            // Effect 32 presents the sixteen frames of the original column at
            // 30 frames per second, wrapping until its 15 simulation turns elapse.
            while (obj && Sim==simulation && simulation.TickNumber-born<15)
            {
                if (simulation.TickNumber<born) { yield return null; continue; }
                float age=simulation.TickNumber-born+RenderTurnFraction;
                int frame=Mathf.FloorToInt(age*30/IslandSimulation.TicksPerSecond)&15;
                image.sprite=Art.GhostDispersal[frame];
                obj.transform.SetPositionAndRotation(point,Rig.Camera.transform.rotation);
                yield return null;
            }
            if (obj) Destroy(obj);
        }

        private void ShowSummon(FollowerSpellCast spell)
        {
            var obj=new GameObject(spell.Model==9 ? "Ghost Army" : "Angel of Death");
            obj.transform.SetParent(island.transform,false);
            obj.AddComponent<SummonView>().Initialize(this,spell);
        }
    }
}
