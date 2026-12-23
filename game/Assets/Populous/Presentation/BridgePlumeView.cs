using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class BridgePlumeView : MonoBehaviour
    {
        // One bridge can cover many cells. Even its longest cast uses one draw.
        private const int Capacity = 512;
        private struct Plume
        {
            internal Vector2 origin, drift;
            internal int born;
            internal float lifetime, seed, dampness, strength;
        }

        private struct Vertex
        {
            internal Vector3 position;
            internal Vector2 uv;
            internal Vector4 plume;
        }

        private readonly Plume[] plumes = new Plume[Capacity];
        private readonly Vertex[] vertices = new Vertex[Capacity * 4];
        private int activeCount;
        private IslandSession session;
        private Mesh mesh;
        private Material material;
        private MeshRenderer display;

        internal static BridgePlumeView Create(IslandSession owner, Transform parent)
        {
            var root = new GameObject("Bridge plumes");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<BridgePlumeView>();
            view.Initialize(owner);
            return view;
        }

        private void Initialize(IslandSession owner)
        {
            session = owner;
            mesh = new Mesh { name = "Mist and dust from moving earth" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var triangles = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
                vertices[v].uv = new Vector2(-1, -1);
                vertices[v + 1].uv = new Vector2(1, -1);
                vertices[v + 2].uv = new Vector2(-1, 1);
                vertices[v + 3].uv = new Vector2(1, 1);
            }
            mesh.SetTriangles(triangles, 0, false);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("BridgePlume")) { name = "Airborne mist and soil" };
            display = gameObject.AddComponent<MeshRenderer>();
            display.sharedMaterial = material;
            display.shadowCastingMode = ShadowCastingMode.Off;
            display.receiveShadows = false;
            display.sortingOrder = -1;
            display.enabled = false;
        }

        private static uint Mix(uint bits)
        {
            bits ^= bits >> 16;
            bits *= 0x7feb352d;
            bits ^= bits >> 15;
            return bits * 0x846ca68b;
        }

        // Sample each vertex once in five turns, with a different phase for its neighbours.
        internal static bool Emits(int index, int turn) => (uint)(turn % 5) == Mix((uint)index + 1) % 5;

        internal void Add(int turn, int index, int oldHeight, int newHeight)
        {
            if (activeCount == Capacity)
            {
                // Several simulation turns can arrive before the next rendered frame.
                int expired = 0;
                while (expired < activeCount && turn - plumes[expired].born >= plumes[expired].lifetime) expired++;
                if (expired == 0) return;
                activeCount -= expired;
                System.Array.Copy(plumes, expired, plumes, 0, activeCount);
            }
            uint key = Mix((uint)index * 73856093u ^ (uint)turn * 19349663u);
            uint motion = Mix(key);
            float seed = (key >> 16) / 65535f;
            float xOffset = ((key & 255) / 255f - .5f) * .84f;
            float zOffset = (((key >> 8) & 255) / 255f - .5f) * .84f;
            float scatter = (motion & 65535) / 65535f;
            float angle = (motion >> 16) * (2 * Mathf.PI / 65536f);
            var wind = new Vector2(.27f, .12f);
            var drift = wind + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.21f + .29f * scatter);
            float dampness = Mathf.Clamp01(1f - (oldHeight - session.Map.WaterHeight) / 48f);
            plumes[activeCount++] = new Plume
            {
                born = turn, seed = seed, dampness = dampness,
                strength = IslandHud.Modern ? Mathf.Clamp(.19f+.08f*Mathf.Abs(newHeight-oldHeight),.22f,.69f) :
                    Mathf.Clamp01(.72f + .05f * Mathf.Abs(newHeight - oldHeight)),
                lifetime = 6.5f + 3f * scatter,
                origin = new Vector2(index % session.Map.Size + TerrainSurface.VertexOffset + xOffset,
                                     index / session.Map.Size + TerrainSurface.VertexOffset + zOffset),
                drift = drift
            };
        }

        internal void Clear()
        {
            activeCount = 0;
            display.enabled = false;
        }

        internal void Present(int turn, float fraction)
        {
            if (activeCount == 0) return;
            var camera = session.Rig.Camera.transform;
            Vector3 right = camera.right, up = camera.up;
            int live = 0;
            Bounds bounds = default;
            for (int i = 0; i < activeCount; i++)
            {
                var p = plumes[i];
                float age = (turn - p.born + fraction) / p.lifetime;
                if (age < 0 || age >= 1) continue;
                plumes[live] = p;
                Vector2 at = p.origin + p.drift * age;
                Vector3 center = session.WorldPoint(at.x, at.y);
                float lift=IslandHud.Modern?.26f:.54f;
                center.y += .055f + (lift + p.dampness * .32f + .19f * p.seed) * age;
                float width = (.19f + .10f * p.seed) * (1f + 1.15f * age);
                float height = width * (.75f + .36f * p.dampness + .25f * age);
                Vector3 across = right * width;
                Vector3 tall = (up + right * ((p.seed - .5f) * .40f)) * height;
                int v = live * 4;
                vertices[v].position = center - across - tall;
                vertices[v + 1].position = center + across - tall;
                vertices[v + 2].position = center - across + tall;
                vertices[v + 3].position = center + across + tall;
                var appearance = new Vector4(age, p.seed, p.dampness, p.strength);
                for (int j = v; j < v + 4; j++) vertices[j].plume = appearance;
                if (live == 0) bounds = new Bounds(center, Vector3.zero);
                else bounds.Encapsulate(center);
                live++;
            }
            activeCount = live;
            display.enabled = live > 0;
            if (live == 0) return;
            bounds.Expand(2f);
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            mesh.SetVertexBufferData(vertices, 0, 0, live * 4, 0, flags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, live * 6) { bounds = bounds, vertexCount = live * 4 }, flags);
            mesh.bounds = bounds;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
