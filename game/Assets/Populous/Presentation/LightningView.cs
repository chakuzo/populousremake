using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class LightningView : MonoBehaviour
    {
        private readonly List<(SpriteRenderer sprite, int born, Vector3 point)> sparks =
            new List<(SpriteRenderer, int, Vector3)>();
        private readonly List<(LineRenderer line, int born, Vector3[] points)> strands = new();
        private IslandSession session;
        private LightningStrike strike;
        private SpriteRenderer cloud;
        private Material discharge;
        private System.Random variation;
        private int previousTurn;

        internal void Initialize(IslandSession owner, LightningStrike cast)
        {
            session = owner;
            strike = cast;
            previousTurn = cast.StartTurn;
            if (IslandHud.Modern)
            {
                session.PlayIncantation(strike.Owner, "LGHTNG", strike.SourceX, strike.SourceZ, strike.StartTurn);
                return;
            }
            variation = new System.Random(unchecked(cast.StartTurn * 397 ^ Mathf.RoundToInt(cast.TargetX * 512)));
            cloud = MakeSprite("Cloud");
            cloud.enabled = false;
            discharge = new Material(Resources.Load<Shader>("LightningDischarge")) { name = "Lightning channel" };
            session.PlayIncantation(strike.Owner, "LGHTNG", strike.SourceX, strike.SourceZ, strike.StartTurn);
        }

        private SpriteRenderer MakeSprite(string label)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            return obj.AddComponent<SpriteRenderer>();
        }

        private void Advance(int turn)
        {
            if (!IslandHud.Modern) strike.Flight.Emit(turn - strike.StartTurn, (x, z, altitude) =>
            {
                // The original scatters each spark by up to a few raw units on either axis.
                var point = new Vector3(x + variation.Next(-8, 8) / 512f, altitude, z + variation.Next(-8, 8) / 512f);
                var sprite = MakeSprite("Light spark");
                // The original rising elements have DF_GLASS throughout their lifetime.
                sprite.sharedMaterial = session.Art.SpiritMaterial();
                sprite.sortingOrder = -1;
                sparks.Add((sprite, turn, point));
            });
            // Native sound callbacks precede their numbered OnTurn observation. The spawn
            // recording puts the cloud's thunder 0.740s after the voice at 12 turns/second.
            if (turn == strike.CloudTurn - 1)
            {
                bool inferno = session.Sim.IsFourTribeMatch;
                session.PlaySpellSound(session.Art.LightningCue("SP_LIGHTNING"), strike.Owner,
                    inferno ? strike.SourceX : strike.TargetX, inferno ? strike.SourceZ : strike.TargetZ, .70f);
            }
            if (turn == strike.ImpactTurn - 1)
            {
                var clip = session.Art.LightningCue("SP_BLAST");
                bool inferno = session.Sim.IsFourTribeMatch;
                session.PlaySpellSound(clip, strike.Owner, strike.TargetX, strike.TargetZ,
                    inferno ? .70f : .40f, inferno ? Random.Range(.995f,1.005f) : .997f);
            }
            if (!IslandHud.Modern && turn >= strike.ImpactTurn && turn < strike.ImpactTurn + 3) AddStrands(turn);
        }

        private void AddStrands(int turn)
        {
            // The eight native effect objects each descend 128 altitude units. Successive
            // joints lie on rings that shrink by 25 raw units around the cast axis.
            const int sections = 8;
            var path = new Vector3[sections + 1];
            float stepX = Mathf.RoundToInt((strike.TargetX - strike.CloudX) * 512) / sections / 512f;
            float stepZ = Mathf.RoundToInt((strike.TargetZ - strike.CloudZ) * 512) / sections / 512f;
            for (int i = 0; i <= sections; i++)
            {
                float radius = i == 0 ? 0 : (sections - i) * 25 / 512f;
                float angle = variation.Next(2048) * Mathf.PI / 1024f;
                path[i] = new Vector3(strike.CloudX + stepX * i + Mathf.Cos(angle) * radius,
                    strike.CloudAltitude - i * 128,
                    strike.CloudZ + stepZ * i + Mathf.Sin(angle) * radius);
            }
            AddLine(turn, path, .21f, .16f, .95f);

            // Isolating one stage in the original leaves both its trunk segment and
            // a shorter jagged filament issuing from the same upper joint.
            for (int i = 0; i < sections; i++)
            {
                int steps = variation.Next(5, 12);
                var branch = new Vector3[steps + 1];
                branch[0] = path[i];
                float angle = Jitter(Mathf.PI);
                float reach = .14f + (float)variation.NextDouble() * .10f;
                for (int j = 1; j <= steps; j++)
                {
                    float heading = angle + Jitter(.85f);
                    float length = reach + Jitter(.07f);
                    branch[j] = branch[j - 1] + new Vector3(Mathf.Cos(heading) * length,
                        -variation.Next(33, 64), Mathf.Sin(heading) * length);
                }
                AddLine(turn, branch, .125f, .04f, .84f);
            }
        }

        private float Jitter(float amplitude) => (float)(variation.NextDouble() * 2 - 1) * amplitude;

        private void AddLine(int born, Vector3[] points, float startWidth, float endWidth, float brightness)
        {
            var obj = new GameObject("Lightning strand");
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = discharge;
            line.startWidth = startWidth;
            line.endWidth = endWidth;
            line.startColor = line.endColor = new Color(1, 1, 1, brightness);
            line.positionCount = points.Length;
            line.numCornerVertices = 2;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            strands.Add((line, born, points));
        }

        private Vector3 Position(Vector3 point)
        {
            var world = session.WorldPoint(point.x, point.z);
            world.y += point.y * WorldMap.HeightScale - session.Map.SurfaceHeight(point.x, point.z);
            return world;
        }

        private void LateUpdate()
        {
            if (session == null || session.Sim == null || session.IsNetworkGuest || session.IsNetworkHost)
            {
                Destroy(gameObject);
                return;
            }
            int turn = session.Sim.TickNumber;
            while (previousTurn < turn) Advance(++previousTurn);
            if (IslandHud.Modern)
            {
                if (turn>=strike.ImpactTurn) Destroy(gameObject);
                return;
            }
            var rotation = session.Rig.Camera.transform.rotation;
            int cloudAge = turn - strike.CloudTurn;
            cloud.enabled = cloudAge >= 0 && cloudAge < 8;
            if (cloud.enabled)
            {
                var camera = session.Rig.Camera;
                var point = Position(new Vector3(strike.CloudX, strike.CloudAltitude, strike.CloudZ));
                float depth = Vector3.Dot(point - camera.transform.position, camera.transform.forward);
                // At the reference zoom both measured bearings draw the same 80 by 42 tile.
                float pixel = 2 * Mathf.Max(camera.nearClipPlane, depth) * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad)
                    * session.Rig.ZoomScale / 600;
                int frame = Mathf.FloorToInt((cloudAge + session.RenderTurnFraction) * 30 / IslandSimulation.TicksPerSecond);
                cloud.sprite = session.Art.LightningCloud[frame % session.Art.LightningCloud.Length];
                cloud.transform.localScale = Vector3.one * (pixel * CharacterArt.PixelsPerCell);
                cloud.transform.SetPositionAndRotation(point + camera.transform.up * (4 * pixel), rotation);
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var spark = sparks[i];
                int age = turn - spark.born;
                if (age >= 7) { Destroy(spark.sprite.gameObject); sparks.RemoveAt(i); continue; }
                int bank = age < 4 ? 0 : 4;
                int frame = Mathf.FloorToInt((age + session.RenderTurnFraction) * 30 / IslandSimulation.TicksPerSecond) & 3;
                spark.sprite.sprite = session.Art.LightningSparks[bank + frame];
                spark.sprite.transform.SetPositionAndRotation(Position(spark.point), rotation);
            }
            for (int i = strands.Count - 1; i >= 0; i--)
            {
                var strand = strands[i];
                if (turn - strand.born >= 2) { Destroy(strand.line.gameObject); strands.RemoveAt(i); continue; }
                for (int j = 0; j < strand.points.Length; j++)
                    strand.line.SetPosition(j, Position(strand.points[j]));
            }
            if (cloudAge >= 8) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (discharge != null) Destroy(discharge);
        }
    }
}
