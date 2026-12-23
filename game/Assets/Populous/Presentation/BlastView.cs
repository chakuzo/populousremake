using UnityEngine;

namespace PopulousRemake
{
    internal sealed class BlastView : MonoBehaviour
    {
        private IslandSession session;
        private BlastShot shot;
        private readonly SpriteRenderer[] fire = new SpriteRenderer[5];
        private SpriteRenderer explosion, smoke;
        private bool launched, impacted;
        private int soundedLaunch;
        private const float DisplayFramesPerTurn = 30f / IslandSimulation.TicksPerSecond;

        // World 1's impact smoke rises and drifts along +Z for seven turns.
        private static readonly int[] SmokeRise = { 0, 360, 792, 1238, 1620, 1938, 2192, 2382 };
        private static readonly int[] SmokeDrift = { 0, 382, 764, 1146, 1524, 1898, 2268, 2634 };
        private static readonly float[] ImpactLight = { 1f, .91f, .79f, .89f, .87f, .84f, 1f, .87f, .74f };

        internal void Initialize(IslandSession owner, BlastShot cast)
        {
            session = owner;
            shot = cast;
            launched=shot.GroundBurst;
            if (!shot.GroundBurst) session.PlayIncantation(shot.Owner, "BLAST", shot.SourceX, shot.SourceZ, shot.StartTurn);
            if (IslandHud.Modern) return;
            for (int i = 0; i < fire.Length; i++) fire[i] = NewSprite("Fireball");
            explosion = NewSprite("Explosion");
            explosion.sharedMaterial = session.Art.BlastImpactMaterial();
            smoke = NewSprite("Impact smoke");
        }

        private SpriteRenderer NewSprite(string label)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            var sprite = obj.AddComponent<SpriteRenderer>();
            sprite.enabled = false;
            return sprite;
        }

        private void Play(string cue, float volume, bool atSource = false)
        {
            bool inferno = session.Sim.IsFourTribeMatch;
            session.PlaySpellSound(session.Art.FightSound(cue), shot.Owner,
                atSource ? shot.SourceX : shot.TargetX, atSource ? shot.SourceZ : shot.TargetZ,
                inferno ? .70f : volume, inferno ? Random.Range(.995f,1.005f) : 1f);
        }

        private void LateUpdate()
        {
            if (session.Sim == null || !session.Sim.IsSkirmish) { Destroy(gameObject); return; }
            int turn = session.Sim.TickNumber;
            float time = turn + session.RenderTurnFraction;
            int launchTurn = shot.LegLaunchTurn;
            if (!shot.GroundBurst && turn>=launchTurn && (!launched || soundedLaunch!=launchTurn))
            {
                launched=true;
                soundedLaunch=launchTurn;
                Play("SP_BLAST",.42f,!session.Sim.IsFourTribeMatch);
            }
            if (turn >= shot.ImpactTurn && !impacted)
            {
                impacted = true;
                Play("SP_BLAST", .32f);
                Play("EXPLOSION_1", .55f);
            }

            if (IslandHud.Modern)
            {
                if (turn>=shot.ImpactTurn) Destroy(gameObject);
                return;
            }
            var rotation = session.Rig.Camera.transform.rotation;
            float age = time - shot.ImpactTurn;
            int castAge = turn - shot.StartTurn;
            var from = shot.PositionAtAge(castAge);
            var to = shot.PositionAtAge(castAge + 1);
            var segment = new Vector3(GridRoutes.Delta(from.x,to.x,session.Map.Size)*512, to.altitude-from.altitude,
                GridRoutes.Delta(from.z,to.z,session.Map.Size)*512);
            Vector3 direction = segment.normalized;
            Vector3 travelled = segment * session.RenderTurnFraction;
            for (int i = 0; i < fire.Length; i++)
            {
                var sprite = fire[i];
                int trailOffset = i * 80;
                sprite.enabled = !shot.GroundBurst && turn >= launchTurn && !impacted && (turn > launchTurn || travelled.magnitude >= trailOffset) &&
                    (i == 0 || turn < shot.ImpactTurn - 1);
                if (!sprite.enabled) continue;
                Vector3 offset = travelled - direction * trailOffset;
                // Table 40 cycles the head from HFX 1123. Each short-lived table 29
                // trail element starts its own four-frame sequence when it is emitted.
                int frame = i == 0 ? Mathf.FloorToInt((time - launchTurn) * DisplayFramesPerTurn) & 15 :
                    i + Mathf.FloorToInt(session.RenderTurnFraction * DisplayFramesPerTurn);
                sprite.sprite = session.Art.BlastFire[frame];
                sprite.transform.SetPositionAndRotation(Position(from.x + offset.x / 512,
                    from.z + offset.z / 512, from.altitude + offset.y), rotation);
            }

            // Draw table 30 advances its nine HFX frames on the 30 Hz display clock.
            int impactFrame = Mathf.FloorToInt(age * DisplayFramesPerTurn);
            var impactPoint = session.WorldPoint(shot.TargetX, shot.TargetZ);
            explosion.enabled = impactFrame >= 0 && impactFrame < session.Art.BlastExplosion.Length &&
                session.SeesBlastOrigin(impactPoint);
            if (explosion.enabled)
            {
                explosion.sprite = session.Art.BlastExplosion[impactFrame];
                explosion.transform.SetPositionAndRotation(
                    impactPoint, rotation);
            }
            int turnAfterImpact = Mathf.FloorToInt(age);
            smoke.enabled = turnAfterImpact >= 0 && turnAfterImpact + 1 < SmokeRise.Length;
            if (smoke.enabled)
            {
                int i = turnAfterImpact;
                float t = age - i;
                float z = shot.TargetZ + Mathf.Lerp(SmokeDrift[i], SmokeDrift[i + 1], t) / 512;
                float y = shot.TargetAltitude + Mathf.Lerp(SmokeRise[i], SmokeRise[i + 1], t);
                smoke.sprite = session.Art.BuildingDust[(i < 4 ? 0 : 4) + (impactFrame & 3)];
                smoke.transform.SetPositionAndRotation(Position(shot.TargetX, z, y), rotation);
            }

            if (turn > launchTurn && turn < shot.ImpactTurn - 1)
            {
                var head = fire[0].transform.position;
                session.LightBlast(shot, head.x, head.z, .8f);
            }
            else if (turnAfterImpact >= 0 && turnAfterImpact < ImpactLight.Length)
                session.LightBlast(shot, shot.TargetX, shot.TargetZ, ImpactLight[turnAfterImpact]);
            else if (launched)
                session.LightBlast(shot, 0, 0, 0);
            if (turnAfterImpact >= ImpactLight.Length) Destroy(gameObject);
        }

        private Vector3 Position(float x, float z, float altitude)
        {
            var point = session.WorldPoint(x, z);
            point.y += altitude * WorldMap.HeightScale - session.Map.SurfaceHeight(x, z);
            return point;
        }
    }
}
