using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class FirewarriorVolleyView : MonoBehaviour
    {
        private IslandSession game;
        private IslandSimulation simulation;
        private AudioSource source;
        private BlastEmbers embers;
        private readonly List<SpriteRenderer> bolts = new List<SpriteRenderer>();
        private readonly List<Puff> smoke = new List<Puff>();
        private readonly Stack<SpriteRenderer> spare = new Stack<SpriteRenderer>();

        private struct Puff
        {
            internal SpriteRenderer Sprite;
            internal int Start;
            internal bool Landing;
            internal float X, Z, Altitude;
        }

        internal static void Create(IslandSession owner, Transform parent)
        {
            var obj = new GameObject("Firewarrior volleys");
            obj.transform.SetParent(parent, false);
            var view = obj.AddComponent<FirewarriorVolleyView>();
            view.game = owner;
            view.simulation = owner.Sim;
            if(owner.FieldAudio==null)view.source=owner.RegisterEffectSource(obj.AddComponent<AudioSource>());
            view.embers = new BlastEmbers(owner, obj.transform);
            view.simulation.BlastScorched += view.embers.OnScorched;
            view.simulation.FirewarriorFired += view.Release;
            view.simulation.FirewarriorHit += view.Impact;
            view.simulation.FirewarriorWallHit += view.WallImpact;
            view.simulation.FirewarriorTrail += view.Trail;
            view.simulation.PersonLanded += view.Land;
        }

        private void OnDestroy()
        {
            if (simulation == null) return;
            simulation.BlastScorched -= embers.OnScorched;
            simulation.FirewarriorFired -= Release;
            simulation.FirewarriorHit -= Impact;
            simulation.FirewarriorWallHit -= WallImpact;
            simulation.FirewarriorTrail -= Trail;
            simulation.PersonLanded -= Land;
        }

        private void Release(SimUnit shooter)
        {
            if(game.FieldAudio!=null)game.FieldAudio.Play(BattlefieldMix.Cue.Volley,
                game.Art.FightSound("SP_BLAST"),shooter.X,shooter.Z,.29f);
            else Play("SP_BLAST",.4f);
        }

        private void Impact(SimUnit target) => Burst(target.X,target.Z);
        private void Burst(float x,float z)
        {
            if(game.FieldAudio!=null)game.FieldAudio.Play(BattlefieldMix.Cue.Impact,
                game.Art.FightSound("EXPLOSION_1"),x,z,.35f);
            else Play("EXPLOSION_1",.42f);
        }

        private void WallImpact(FirewarriorShot shot)
        {
            if(game.FieldAudio!=null || game.SpellAudible(shot.Shooter.Tribe,shot.X,shot.Z))Burst(shot.X,shot.Z);
        }

        private void Play(string cue, float volume)
        {
            var clip = game.Art.FightSound(cue);
            if (clip != null) source.PlayOneShot(clip, volume);
        }

        private SpriteRenderer NewSprite(string label)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            return obj.AddComponent<SpriteRenderer>();
        }

        private void Trail(FirewarriorShot shot) => AddPuff(shot.X, shot.Z, shot.Altitude, false);
        private void Land(float x,float z,int altitude) => AddPuff(x, z, altitude, true);

        private void AddPuff(float x,float z,float altitude,bool landing)
        {
            if (IslandHud.Modern) return;
            var puff = spare.Count == 0 ? NewSprite("Dust") : spare.Pop();
            puff.enabled = !landing;
            smoke.Add(new Puff { Sprite=puff, Start=simulation.TickNumber+(landing ? 1 : 0),
                X=x, Z=z, Altitude=altitude, Landing=landing });
        }

        private void Put(SpriteRenderer sprite, float x, float z, float altitude)
        {
            var point = game.WorldPoint(x, z);
            point.y += altitude * WorldMap.HeightScale - game.Map.SurfaceHeight(x,z);
            sprite.transform.SetPositionAndRotation(point, game.Rig.Camera.transform.rotation);
        }

        private void LateUpdate()
        {
            if (game.Sim != simulation) { Destroy(gameObject); return; }
            if (IslandHud.Modern) return;
            embers.Present();
            var shots = simulation.FirewarriorShots;
            float t = game.RenderTurnFraction;
            float time = simulation.TickNumber + t;
            const float displayFramesPerTurn = 30f / IslandSimulation.TicksPerSecond;
            for (int i=0; i<shots.Count; i++)
            {
                var shot = shots[i];
                if (i == bolts.Count) bolts.Add(NewSprite("Fireball"));
                var head = bolts[i];
                head.enabled = true;
                int frame = Mathf.FloorToInt((time-shot.ReleaseTurn)*displayFramesPerTurn) & 3;
                head.sprite = game.Art.FirewarriorFire[frame];
                float x = shot.PreviousX + GridRoutes.Delta(shot.PreviousX,shot.X,game.Map.Size)*t;
                float z = shot.PreviousZ + GridRoutes.Delta(shot.PreviousZ,shot.Z,game.Map.Size)*t;
                Put(head,x,z,Mathf.Lerp(shot.PreviousAltitude,shot.Altitude,t));
            }
            for (int i=shots.Count; i<bolts.Count; i++) bolts[i].enabled=false;
            for (int i=smoke.Count-1; i>=0; i--)
            {
                var puff = smoke[i];
                float age = time-puff.Start;
                if (age < 0) continue;
                int frame = Mathf.FloorToInt(age*displayFramesPerTurn);
                if (puff.Landing && age < 7) frame = (age < 4 ? 0 : 4) + (frame & 3);
                if (frame >= 8)
                {
                    puff.Sprite.enabled = false;
                    spare.Push(puff.Sprite);
                    smoke.RemoveAt(i);
                    continue;
                }
                puff.Sprite.enabled = true;
                puff.Sprite.sprite = game.Art.BuildingDust[frame];
                Put(puff.Sprite,puff.X,puff.Z,puff.Altitude+10*age);
            }
        }
    }
}
