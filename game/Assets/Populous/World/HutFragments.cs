using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    // Enhanced Edition creates an M_INTERNAL_OBJ_FACE for each detached wall, roof or scaffold face.
    // Each source polygon keeps its own centre and spin. They can share a single draw call here.
    internal sealed partial class HutFragments
    {
        private struct Face
        {
            internal Vector3 Center, Spin;
            internal Vector2 Drift;
            internal int Rise;
            internal float TimberMass;
            internal float RestHeight;
            internal bool Foundation;
        }

        private sealed class Surface
        {
            internal readonly Mesh Mesh;
            internal readonly (int Start, int Count)[] Groups;
            internal readonly Vector3[] Rest, Normals, Posed, PosedNormals;
            internal Surface(Mesh mesh, List<int> sizes)
            {
                Mesh = mesh;
                Mesh.MarkDynamic();
                Rest = mesh.vertices;
                Normals = mesh.normals;
                Posed = new Vector3[Rest.Length];
                PosedNormals = new Vector3[Rest.Length];
                Groups = new (int, int)[sizes.Count];
                for (int i = 0, start = 0; i < sizes.Count; start += sizes[i++])
                    Groups[i] = (start, sizes[i]);
            }
        }

        private readonly MeshFilter filter;
        private readonly MeshRenderer renderer;
        private readonly Material originalMaterial;
        private readonly Transform root;
        private readonly Face[] faces;
        private bool[] painted;
        private readonly Surface original;
        private Surface current, modelled;
        private int released = -1;
        private bool brokenFooting,measureGround;
        internal bool InFlight => released >= 0;

        internal HutFragments(Transform parent, Material material, Mesh mesh, List<int> corners, Material flame=null)
        {
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(parent, false);
            root = obj.transform;
            filter = obj.AddComponent<MeshFilter>();
            renderer = obj.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            originalMaterial = material;
            if (flame!=null && mesh.subMeshCount>1) renderer.sharedMaterials=new[]{material,flame};
            else renderer.sharedMaterial=material;
            current = original = new Surface(mesh, corners);
            faces = new Face[corners.Count];
            int start = 0;
            Color32[] tint=mesh.colors32;
            for (int i = 0; i < faces.Length; i++)
            {
                int count = corners[i];
                if(count==0)continue;
                var center = Vector3.zero;
                var bounds=new Bounds(original.Rest[start],Vector3.zero);
                for (int p = 0; p < count; p++)
                {
                    var vertex=original.Rest[start+p];
                    center+=vertex;
                    bounds.Encapsulate(vertex);
                    if(tint.Length==original.Rest.Length && tint[start+p].a==231)
                    {
                        painted??=new bool[tint.Length];
                        painted[start+p]=true;
                    }
                }
                var span=bounds.size;
                faces[i] = new Face
                {
                    Center = center / count,
                    Foundation=bounds.center.y<.21f && span.y<.56f && Mathf.Min(span.x,span.z)>1,
                    TimberMass=Mathf.Clamp01(Mathf.Max((span.magnitude-.66f)*.64f,count*.00069f))
                };
                start += count;
            }
            obj.SetActive(false);
        }

        internal void SetSurface(Material modelMaterial, List<Object> resources)
        {
            if (modelMaterial != null && modelled == null)
            {
                var sizes = new List<int>();
                var mesh = ModelledHut.Build(original.Mesh, original.Rest, sizes);
                resources.Add(mesh);
                modelled = new Surface(mesh, sizes);
            }
            current = modelMaterial == null ? original : modelled;
            filter.sharedMesh = current.Mesh;
            renderer.sharedMaterial = modelMaterial == null ? originalMaterial : modelMaterial;
        }

        internal void Release(int turn, int x, int z, SpellHazard gust=null,bool split=false)
        {
            released = turn;
            wind=gust;
            brokenFooting=measureGround=split && gust==null;
            var random = new System.Random(unchecked(turn * 113 + x * 512 + z));
            const float degrees = 360f / 2048;
            for (int i = 0; i < faces.Length; i++)
            {
                ref Face face = ref faces[i];
                float heading = random.Next(2048) * Mathf.PI / 1024;
                face.Drift = new Vector2(Mathf.Floor(30 * Mathf.Sin(heading)), Mathf.Floor(30 * Mathf.Cos(heading))) / 512;
                face.Rise = random.Next(32, 64);
                face.Spin = new Vector3(random.Next(171), random.Next(22), random.Next(22)) * degrees;
                if(brokenFooting)
                {
                    // Throw light thatch out past the posts. The sill drops
                    // almost in place, revealing the fault underneath it.
                    var outwards=new Vector2(face.Center.x,face.Center.z);
                    float lift=face.Foundation?.18f:1-.52f*face.TimberMass;
                    face.Drift=(outwards.normalized+.48f*face.Drift.normalized).normalized*
                        (lift*random.Next(49,98)/512f);
                    face.Rise=(int)(lift*random.Next(81,141));
                    face.Spin=new Vector3(random.Next(-24,25),random.Next(-12,13),random.Next(-28,29))*lift;
                }
            }
            root.gameObject.SetActive(true);
        }

        internal void Present(int turn, float fraction, Vector3 origin, Quaternion rotation,WorldLandscape ground=null)
        {
            if (released < 0) return;
            if(wind!=null)
            {
                Spiral(turn-released+fraction,origin,rotation);
                return;
            }
            int step = turn - released + 1;
            float age = step + fraction;
            bool inFlight = false;
            for (int i = 0; i < faces.Length; i++)
            {
                ref Face face = ref faces[i];
                // The original moves a face on its creation turn and subtracts 32 from vertical speed each turn.
                float height = step * (face.Rise - 16 * (step - 1)) + fraction * (face.Rise - 32 * step);
                // Native face-centre altitude relative to the hut is 5/8 of the model's raw vertex height.
                if(measureGround && ground!=null)
                {
                    var p=origin+rotation*(face.Center+new Vector3(face.Drift.x,0,face.Drift.y)*8);
                    face.RestHeight=Mathf.Clamp(ground.DisplayHeight(p.x,p.z)-origin.y,-2f,face.Center.y);
                }
                bool landed=brokenFooting ? face.Center.y+height*WorldMap.HeightScale<=face.RestHeight :
                    face.Center.y * (512f * 5 / 8) + height <= 0;
                inFlight |= !landed;
                var center = face.Center + new Vector3(face.Drift.x * age, height * WorldMap.HeightScale, face.Drift.y * age);
                var spin = Quaternion.Euler(face.Spin * age);
                var group = current.Groups[i];
                for (int p = group.Start; p < group.Start + group.Count; p++)
                {
                    current.Posed[p] = landed ? Vector3.zero : center + spin * (current.Rest[p] - face.Center);
                    current.PosedNormals[p] = spin * current.Normals[p];
                }
            }
            measureGround=false;
            if (!inFlight) { Stop(); return; }
            current.Mesh.SetVertices(current.Posed);
            current.Mesh.SetNormals(current.PosedNormals);
            root.SetPositionAndRotation(origin, rotation);
        }

        internal void Stop()
        {
            released = -1;
            wind=null;
            root.gameObject.SetActive(false);
        }
    }
}
