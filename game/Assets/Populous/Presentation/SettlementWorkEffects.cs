using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class SettlementWorkEffects : MonoBehaviour
    {
        private const int Capacity = 96;

        private struct Particle
        {
            internal HutWorkAction action;
            internal int born;
            internal float lifetime, variation;
            internal Vector2 origin, travel;
        }

        private struct Vertex
        {
            internal Vector3 position;
            internal Color32 colour;
            internal Vector3 mark;
        }

        private readonly Particle[] particles = new Particle[Capacity];
        private readonly Vertex[] vertices = new Vertex[Capacity * 4];
        private int activeCount;
        private IslandSession session;
        private IslandSimulation simulation;
        private Mesh mesh;
        private Material material;
        private MeshRenderer display;

        internal static SettlementWorkEffects Create(IslandSession owner, Transform parent)
        {
            var root = new GameObject("Settlement work impacts");
            root.transform.SetParent(parent, false);
            var effects = root.AddComponent<SettlementWorkEffects>();
            effects.Initialize(owner);
            return effects;
        }

        private void Initialize(IslandSession owner)
        {
            session = owner;
            simulation = owner.Sim;
            mesh = new Mesh { name = "Settlement work particles" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
            var indices = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int n = i * 6, v = i * 4;
                indices[n] = v; indices[n + 1] = v + 1; indices[n + 2] = v + 2;
                indices[n + 3] = v + 2; indices[n + 4] = v + 1; indices[n + 5] = v + 3;
            }
            mesh.SetTriangles(indices, 0, false);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("SettlementWork")) { name = "Wood splinters and earth dust" };
            display = gameObject.AddComponent<MeshRenderer>();
            display.sharedMaterial = material;
            display.shadowCastingMode = ShadowCastingMode.Off;
            display.receiveShadows = false;
            display.enabled = false;
            simulation.HutWorkSound += Emit;
        }

        private void Emit(SimUnit unit, HutWorkAction action)
        {
            if (!session.CanPauseSolo || unit.HutOrder == null || !unit.IsAlive || unit.WorkAction != action) return;
            bool dust = action == HutWorkAction.Stomp;
            bool chopping = action == HutWorkAction.Chop;
            if(!dust && IslandHud.Modern && session.ModelledSkirmish)return;
            if ((!dust && !chopping && action != HutWorkAction.Build) ||
                (chopping && unit.Source?.IsLoose != false)) return;

            Vector2 facing = new(unit.FacingX, unit.FacingZ);
            Vector2 origin = new Vector2(unit.X, unit.Z) + facing * (dust ? .04f : chopping ? .17f : .28f);
            int turn = simulation.TickNumber;
            // Vary strikes without consuming gameplay randomness. Map coordinates stay wrapped only at draw time.
            float seed = Mathf.Repeat((turn & 255) * .618034f + unit.X * .317f + unit.Z * .193f, 1);
            int count = chopping ? 5 : 4;
            for (int i = 0; i < count && activeCount < Capacity; i++)
            {
                float variation = Mathf.Repeat(seed + i * .414214f, 1);
                float angle = 2 * Mathf.PI * (seed + i / (float)count);
                Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle));
                particles[activeCount++] = new Particle
                {
                    born = turn, action = action, variation = variation,
                    lifetime = (dust ? .59f : chopping ? .46f : .36f) + .17f * variation,
                    origin = origin + radial * (dust ? .12f : .04f),
                    travel = radial * ((chopping ? .57f : dust ? .42f : .33f) + .22f * variation)
                };
            }
        }

        internal void Present(float turnFraction)
        {
            if (activeCount == 0) return;
            if (!session.CanPauseSolo) activeCount = 0;
            Transform camera = session.Rig.Camera.transform;
            int live = 0;
            var bounds = new Bounds();
            for (int i = 0; i < activeCount; i++)
            {
                var particle = particles[i];
                float age = (simulation.TickNumber - particle.born + turnFraction) / IslandSimulation.TicksPerSecond;
                float t = age / particle.lifetime;
                if (t < 0 || t >= 1) continue;
                particles[live] = particle;
                bool dust = particle.action == HutWorkAction.Stomp;
                bool chopping = particle.action == HutWorkAction.Chop;
                float spread = dust ? 1 - (1 - t) * (1 - t) : t;
                Vector2 pos = particle.origin + particle.travel * spread;
                Vector3 center = session.WorldPoint(pos.x, pos.y);
                float arc = 4 * t * (1 - t);
                float variation = particle.variation;
                Vector3 wide, tall;
                Color32 colour;
                if (dust)
                {
                    float radius = (.12f + .14f * t) * (.85f + .35f * variation);
                    center.y += .055f + .12f * arc;
                    wide = camera.right * radius;
                    tall = camera.up * (.68f * radius);
                    colour = new Color32(218, 184, 137, (byte)(165 * (1 - t) * (1 - t * t)));
                }
                else
                {
                    center.y += .03f + (1 - t) * (chopping ? .28f : .21f) + arc * (.17f + .22f * variation);
                    // A splinter tumbles about its own horizontal flight direction.
                    float spin = variation * 6.28f + t * (4.5f + 4f * variation);
                    Vector2 radial = particle.travel.normalized;
                    Vector3 axis = new(radial.x * Mathf.Cos(spin), Mathf.Sin(spin), radial.y * Mathf.Cos(spin));
                    float length = (chopping ? .117f : .092f) * (.8f + .45f * variation);
                    wide = axis * length;
                    tall = Vector3.Cross(camera.forward, axis).normalized * length * .42f;
                    colour = chopping ? new Color32(236, 192, 127, 255) : new Color32(217, 164, 109, 255);
                    colour.a = (byte)(255 * Mathf.Clamp01(4 * (1 - t)));
                }
                int v = live * 4;
                float shape = dust ? 1f : 0f;
                SetVertex(v,     center - wide - tall, -1, -1, shape, colour);
                SetVertex(v + 1, center + wide - tall,  1, -1, shape, colour);
                SetVertex(v + 2, center - wide + tall, -1,  1, shape, colour);
                SetVertex(v + 3, center + wide + tall,  1,  1, shape, colour);
                if (live == 0) bounds = new Bounds(center, Vector3.zero);
                else bounds.Encapsulate(center);
                live++;
            }
            activeCount = live;
            if (display.enabled != (live > 0)) display.enabled = live > 0;
            if (live == 0) return;
            bounds.Expand(.8f);
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            mesh.SetVertexBufferData(vertices, 0, 0, live * 4, 0, flags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, live * 6) { bounds = bounds, vertexCount = live * 4 }, flags);
            mesh.bounds = bounds;
        }

        private void SetVertex(int i, Vector3 position, float x, float y, float shape, Color32 colour)
        {
            vertices[i].position = position;
            vertices[i].colour = colour;
            vertices[i].mark = new Vector3(x, y, shape);
        }

        private void OnDestroy()
        {
            if (simulation != null) simulation.HutWorkSound -= Emit;
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
