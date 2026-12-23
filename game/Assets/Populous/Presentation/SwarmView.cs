using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class SwarmView : MonoBehaviour
    {
        private const int Leaders = 60, FriendsPerLeader = 5, Marks = Leaders * (FriendsPerLeader + 1);
        private struct Fly
        {
            internal int X, Y, Z, LastX, LastY, LastZ, SpeedX, SpeedZ, PreferredHeight;
        }
        private IslandSession session;
        private SwarmCast cast;
        private System.Random random;
        private Mesh insects;
        private MeshRenderer insectRenderer;
        private readonly Fly[] flies = new Fly[Leaders];
        private readonly Vector2[] friends = new Vector2[Leaders * FriendsPerLeader];
        private readonly Vector3[] vertices = new Vector3[Marks * 3];
        private readonly int[] triangles = new int[Marks * 3];
        private readonly List<(SpriteRenderer sprite, Vector3 raw, int born)> sparks = new();
        private int lastTurn, nextBuzz, visibleLeaders = Leaders;

        internal void Initialize(IslandSession owner, SwarmCast spell)
        {
            session = owner;
            cast = spell;
            lastTurn = cast.StartTurn - 1;
            nextBuzz = cast.ImpactTurn + 1;
            random = new System.Random(unchecked(cast.StartTurn * 397 ^ Mathf.RoundToInt(cast.TargetX * 512)));
            session.PlayIncantation(cast.Owner, "INSECT", cast.SourceX, cast.SourceZ, cast.StartTurn);
            if (!IslandHud.Modern) CreateInsects();
        }

        private void CreateInsects()
        {
            var uv = new Vector2[vertices.Length];
            var colours = new Color32[vertices.Length];
            for (int i = 0; i < flies.Length; i++)
            {
                ref var fly = ref flies[i];
                fly.LastX = fly.X = random.Next(-256,256);
                fly.LastZ = fly.Z = random.Next(-256,256);
                fly.PreferredHeight = random.Next(-64, 64);
                fly.LastY = fly.Y = fly.PreferredHeight;
                fly.SpeedX = random.Next(128);
                fly.SpeedZ = random.Next(128);
                var colour = session.Art.FlyColour(random.Next(16) == 0);
                for (int j = 0; j <= FriendsPerLeader; j++)
                {
                    int v = (i * (FriendsPerLeader + 1) + j) * 3;
                    uv[v + 1] = Vector2.right;
                    uv[v + 2] = Vector2.up;
                    for (int k = v; k < v + 3; k++) { triangles[k] = k; colours[k] = colour; }
                    if (j > 0)
                        friends[i * FriendsPerLeader + j - 1] = new Vector2(random.Next(-256, 256), random.Next(-256, 256)) / 512;
                }
            }
            insects = new Mesh { name = "Insect plague" };
            insects.MarkDynamic();
            insects.vertices = vertices;
            insects.uv = uv;
            insects.colors32 = colours;
            insects.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = insects;
            insectRenderer = gameObject.AddComponent<MeshRenderer>();
            insectRenderer.sharedMaterial = session.Art.GetSwarmMaterial(session.Folder);
            insectRenderer.shadowCastingMode = ShadowCastingMode.Off;
            insectRenderer.receiveShadows = false;
            insectRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (session.Sim == null || !session.Sim.IsSkirmish) { Destroy(gameObject); return; }
            int now = session.Sim.TickNumber;
            while (lastTurn < now) Advance(++lastTurn);
            if (IslandHud.Modern)
            {
                if (now>=cast.EndTurn) Destroy(gameObject);
                return;
            }
            RenderSparks(now);
            int remaining = cast.EndTurn - now;
            int live = now <= cast.ImpactTurn ? 0 : Mathf.Clamp(remaining * 4, 0, Leaders);
            insectRenderer.enabled = live > 0;
            if (live > 0) RenderInsects(live);
            if (remaining <= 0) Destroy(gameObject);
        }

        private void Advance(int turn)
        {
            if (!IslandHud.Modern && turn <= cast.ImpactTurn)
                cast.Flight.Emit(turn - cast.StartTurn, (x, z, y) =>
                {
                    var particle = new GameObject("Swarm flight spark");
                    particle.transform.SetParent(transform, false);
                    var sprite = particle.AddComponent<SpriteRenderer>();
                    sprite.color = new Color(1, 1, 1, .6f);
                    sparks.Add((sprite, new Vector3(x + random.Next(-8, 8) / 512f, y, z + random.Next(-8, 8) / 512f), turn));
                });
            if (!IslandHud.Modern && turn==cast.ImpactTurn)
            {
                int x=Mathf.RoundToInt(cast.TargetX*512),z=Mathf.RoundToInt(cast.TargetZ*512);
                int ground=TerrainSurface.SpellAltitude(session.Map,cast.TargetX,cast.TargetZ);
                for (int i=0;i<flies.Length;i++)
                {
                    ref var fly=ref flies[i];
                    fly.LastX=fly.X+=x;
                    fly.LastZ=fly.Z+=z;
                    fly.LastY=fly.Y+=ground;
                }
            }
            if (turn <= cast.ImpactTurn || turn >= cast.EndTurn) return;
            if (turn >= nextBuzz)
            {
                var clip = session.Art.FightSound("SP_INSECT");
                if (clip != null)
                {
                    session.PlaySpellSound(clip, cast.Owner, cast.X, cast.Z, .55f);
                    nextBuzz = turn + Mathf.CeilToInt(clip.length * IslandSimulation.TicksPerSecond);
                }
                else nextBuzz = cast.EndTurn;
            }

            if (IslandHud.Modern) return;
            int goalX = Mathf.RoundToInt(cast.X * 512), goalZ = Mathf.RoundToInt(cast.Z * 512);
            for (int i = 0; i < flies.Length; i++)
            {
                ref var f = ref flies[i];
                // The original divides 32 units of acceleration between X and Z using
                // Manhattan distance. Each velocity component has its own 128-unit cap.
                int dx = (short)(goalX - f.X), dz = (short)(goalZ - f.Z);
                int span = Mathf.Max(1, Mathf.Abs(dx) + Mathf.Abs(dz));
                f.SpeedX = Mathf.Clamp(f.SpeedX + 32 * dx / span, -128, 128);
                f.SpeedZ = Mathf.Clamp(f.SpeedZ + 32 * dz / span, -128, 128);
                f.LastX = f.X; f.LastY = f.Y; f.LastZ = f.Z;
                f.X += f.SpeedX; f.Z += f.SpeedZ;
                int ground = TerrainSurface.SpellAltitude(session.Map, f.X / 512f, f.Z / 512f);
                if (f.Y > ground + f.PreferredHeight) f.Y = Mathf.Max(f.Y - 35, ground + f.PreferredHeight);
                if (f.Y < ground) f.Y = ground + 2;
            }
        }

        private Vector3 Position(float x, float z, float altitude)
        {
            Vector3 ground = session.WorldPoint(x, z);
            ground.y += altitude * WorldMap.HeightScale - session.Map.SurfaceHeight(x, z);
            return ground;
        }

        private void RenderSparks(int turn)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var spark = sparks[i];
                int age = turn - spark.born;
                if (age >= 7) { Destroy(spark.sprite.gameObject); sparks.RemoveAt(i); continue; }
                spark.sprite.sprite = session.Art.LightningSparks[age];
                spark.sprite.transform.SetPositionAndRotation(Position(spark.raw.x, spark.raw.z, spark.raw.y),
                    session.Rig.Camera.transform.rotation);
            }
        }

        private void RenderInsects(int live)
        {
            float fraction = session.RenderTurnFraction;
            int v = 0;
            for (int i = 0; i < live; i++)
            {
                ref var f = ref flies[i];
                float x = Mathf.Lerp(f.LastX, f.X, fraction) / 512f;
                float z = Mathf.Lerp(f.LastZ, f.Z, fraction) / 512f;
                Vector3 leader = Position(x, z, Mathf.Lerp(f.LastY, f.Y, fraction));
                for (int j = 0; j <= FriendsPerLeader; j++)
                {
                    var offset = j == 0 ? Vector2.zero : friends[i * FriendsPerLeader + j - 1];
                    var position = leader + new Vector3(offset.x, 0, offset.y);
                    vertices[v++] = position; vertices[v++] = position; vertices[v++] = position;
                }
            }
            insects.SetVertices(vertices);
            if (live != visibleLeaders)
            {
                insects.SetIndices(triangles, 0, v, MeshTopology.Triangles, 0, false);
                visibleLeaders = live;
            }
            insects.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (insects != null) Destroy(insects);
        }
    }
}
