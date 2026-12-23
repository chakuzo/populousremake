using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal enum GroundParticle { Shot, Dust, Smoke }

    internal sealed class GroundParticles
    {
        private readonly List<(SpriteRenderer sprite,float x,float z,int altitude,int born,GroundParticle kind)> particles=new();
        private readonly Stack<SpriteRenderer> pool=new();
        private readonly IslandSession game;
        private readonly Transform transform;
        internal int Count => particles.Count;

        internal GroundParticles(IslandSession game,Transform parent)
        {
            this.game=game;
            transform=parent;
        }

        internal void Emit(float x,float z,int y,int born,GroundParticle kind)
        {
            SpriteRenderer sprite;
            if (pool.Count>0) sprite=pool.Pop();
            else
            {
                sprite=new GameObject("Particle").AddComponent<SpriteRenderer>();
                sprite.transform.SetParent(transform,false);
            }
            sprite.enabled=true;
            particles.Add((sprite,x,z,y,born,kind));
        }

        internal void Present(int turn)
        {
            float phase=turn+game.RenderTurnFraction;
            for (int i=particles.Count-1;i>=0;i--)
            {
                var part=particles[i];
                var frames=part.kind switch {GroundParticle.Smoke=>game.Art.BuildingSmoke,GroundParticle.Dust=>game.Art.BuildingDust,_=>game.Art.LightningSparks};
                int frame=part.kind==GroundParticle.Shot ? turn-part.born : Mathf.FloorToInt((phase-part.born)*30/IslandSimulation.TicksPerSecond);
                if (frame>=frames.Length)
                {
                    part.sprite.enabled=false;
                    pool.Push(part.sprite);
                    particles.RemoveAt(i);
                    continue;
                }
                var point=game.WorldPoint(part.x,part.z);
                float rise=part.kind==GroundParticle.Shot ? 0 : (phase-part.born)*10;
                point.y+=(part.altitude+rise)*WorldMap.HeightScale-game.Map.SurfaceHeight(part.x,part.z);
                part.sprite.sprite=frames[frame];
                part.sprite.transform.SetPositionAndRotation(point,game.Rig.Camera.transform.rotation);
            }
        }
    }

    internal sealed class GroundFireView : MonoBehaviour
    {
        private IslandSession game;
        private GroundParticles particles;
        private GroundFireSource fire;
        private AudioSource cries;
        private int expires;

        internal static void Attach(IslandSession game,Transform island,GroundFireSource fire,int lastExposure)
        {
            var emitter=new GameObject("Burning followers");
            emitter.transform.SetParent(island,false);
            var view=emitter.AddComponent<GroundFireView>();
            view.game=game;
            view.fire=fire;
            view.expires=lastExposure;
            view.particles=new GroundParticles(game,emitter.transform);
            if(game.FieldAudio==null)view.cries=game.RegisterEffectSource(emitter.AddComponent<AudioSource>(),.42f);
            fire.FireStep+=view.FollowingFire;
        }

        private void FollowingFire(SimUnit unit,int turn)
        {
            expires=Mathf.Max(expires,unit.GroundBurnUntil);
            int altitude=Mathf.RoundToInt(game.Map.SurfaceHeight(unit.X,unit.Z)/WorldMap.HeightScale);
            if(!IslandHud.Modern)particles.Emit(unit.X,unit.Z,altitude+48,turn,GroundParticle.Smoke);
            if(game.FieldAudio!=null)game.FieldAudio.Play(BattlefieldMix.Cue.Fire,game.Art.FightSound("ONFIRE"),unit.X,unit.Z,.34f);
            else if (!cries.isPlaying)
            {
                var clip=game.Art.FightSound("ONFIRE");
                if (clip) cries.PlayOneShot(clip);
            }
        }

        private void LateUpdate()
        {
            if (!game) return;
            int turn=game.Sim.TickNumber;
            particles.Present(turn);
            if (turn>expires+1 && particles.Count==0 && (!cries || !cries.isPlaying)) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (fire!=null) fire.FireStep-=FollowingFire;
        }
    }
}
