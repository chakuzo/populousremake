using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed partial class TimberStockpiles : MonoBehaviour
    {
        private const int WoodPerLoad = 100;
        private const int MeshTiers = 6;
        // The mesh is shared by carried, loose, stored and windblown loads.
        // Body-scale rigs must compensate for their own local scale.
        internal const float BundleSize=.413f;
        internal static float DropAngle(int x,int z)=>(x*41+z*23)%150+15;
        internal static Vector3 BundleScale=>new(.927f*BundleSize,.842f*BundleSize,BundleSize);

        private readonly List<WoodSource> loose = new();
        private readonly Dictionary<Vector2Int, int> amounts = new();
        private readonly List<Pile> pool = new();
        private readonly Mesh[,] meshes = new Mesh[2, MeshTiers];
        private WorldLandscape landscape;
        private Material material;
        private int scanned, visible;
        private WoodSource lastSource;
        private Vector2 lastFocus;

        private sealed class Pile
        {
            internal MeshFilter filter;
            internal MeshCollider pick;
            internal Vector2 anchor;
            internal float heading;
            internal bool animated;
        }

        internal static TimberStockpiles Create(WorldLandscape terrain, CharacterArt art)
        {
            var root = new GameObject("Settlement timber");
            root.transform.SetParent(terrain.transform, false);
            var view = root.AddComponent<TimberStockpiles>();
            view.landscape = terrain;
            view.art = art;
            return view;
        }

        internal void Present(IslandSimulation sim,float fraction)
        {
            // Opening trees are never loose. Only inspect appended sources after the first pass.
            var sources = sim.WoodSources;
            if (scanned > sources.Count || (scanned > 0 && sources[scanned - 1] != lastSource))
            {
                loose.Clear();
                scanned = 0;
            }
            for (; scanned < sources.Count; scanned++)
            {
                lastSource = sources[scanned];
                if (lastSource.IsLoose && lastSource.Wood > 0) loose.Add(lastSource);
            }

            amounts.Clear();
            if (worldCamera == null) worldCamera = Camera.main;
            bool originalPiles = !IslandHud.Modern && sim.IsFourTribeMatch && art != null && art.LooseTimber && worldCamera != null;
            int airborne = 0;
            for (int i = loose.Count - 1; i >= 0; i--)
            {
                var source = loose[i];
                if (source.Wood <= 0)
                {
                    loose.RemoveAt(i);
                    continue;
                }
                if (source.Flight != null)
                {
                    if (originalPiles)
                        ShowSprite(airbornePiles, airborne++, "Windborne wood pile", art.LooseTimber,
                            WindPosition(source.Flight, fraction));
                    else if(IslandHud.Modern) Tumble(airborne++,source.Flight,fraction,false);
                    continue;
                }
                var cell = new Vector2Int(source.X, source.Z);
                amounts.TryGetValue(cell, out int atCell);
                amounts[cell] = atCell + source.Wood;
            }
            if(IslandHud.Modern)
            {
                foreach(var twig in sim.WindBranches)
                    if (!twig.SnappedTrunk) Tumble(airborne++,twig,fraction,true);
                for(int i=airborne;i<liveDebris;i++)debris[i].gameObject.SetActive(false);
                liveDebris=airborne;
            }
            else
            {
                HideUnused(airbornePiles, airborne, ref visibleAirborne);
                PresentBranches(sim.WindBranches,fraction);
            }
            bool moved = !lastFocus.Equals(landscape.Focus);
            lastFocus = landscape.Focus;
            int count = 0, grounded = 0;
            foreach (var pile in amounts)
            {
                if (originalPiles)
                {
                    ShowGroundedTimber(grounded++, pile.Key);
                    continue;
                }
                float angle = DropAngle(pile.Key.x,pile.Key.y);
                Show(count++, pile.Key, angle, pile.Value, false, moved);
            }
            HideUnused(groundedPiles, grounded, ref visibleGrounded);
            var huts = sim.TrainingHuts;
            for (int i = 0; i < huts.Count; i++)
            {
                var hut = huts[i];
                if (hut.Complete) continue;
                // The foundation consumes the first load. Later stages consume two loads each.
                int spent = hut.Stage < 0 ? 0 : Mathf.Max(WoodPerLoad, hut.Stage * 2 * WoodPerLoad);
                int waiting = hut.Wood - spent;
                if (waiting <= 0) continue;
                float yaw = hut.Orientation * 90f;
                var flank = Quaternion.Euler(0, yaw, 0) * new Vector3(1.21f, 0, 1.76f);
                Show(count++, new Vector2(hut.X + flank.x, hut.Z + flank.z), yaw, waiting, true, moved);
            }
            foreach (var site in sim.Dwellings)
            {
                var hut=site.Construction;
                if (hut.DoorWood is WoodSource store && store.Wood>0)
                    Show(count++,new Vector2(store.X,store.Z),hut.Orientation*90f,store.Wood,true,moved);
                if (site.Walls!=null || hut.Wood<=0) continue;
                int spent=hut.Stage<0 ? 0 : Mathf.Max(WoodPerLoad,hut.Stage*2*WoodPerLoad);
                if (hut.Wood<=spent) continue;
                var flank=Quaternion.Euler(0,hut.Orientation*90f,0)*new Vector3(1.21f,0,1.76f);
                Show(count++,new Vector2(hut.X+flank.x,hut.Z+flank.z),hut.Orientation*90f,hut.Wood-spent,true,moved);
            }
            for (int i = count; i < visible; i++) pool[i].filter.gameObject.SetActive(false);
            visible = count;
        }

        private void Show(int index, Vector2 anchor, float heading, int wood, bool stored, bool moved)
        {
            int loads = (wood - 1) / WoodPerLoad + 1;
            int tier = Mathf.Min(loads, MeshTiers);
            int kind = stored ? 1 : 0;
            Mesh mesh = meshes[kind, tier - 1] ??= new TimberGeometry().Build(tier, stored);
            if (index == pool.Count)
            {
                var item = new GameObject();
                item.transform.SetParent(transform, false);
                var renderer = item.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Roundwood;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                pool.Add(new Pile { filter = item.AddComponent<MeshFilter>(), pick=item.AddComponent<MeshCollider>() });
            }
            var pile = pool[index];
            var filter = pile.filter;
            // Even an exceptionally large pile remains clear of the adjacent doorway and plan.
            float scale = loads <= MeshTiers ? 1f : 1f + .12f * (1f - 1f / (loads - MeshTiers + 1));
            var extent=IslandHud.Modern ? BundleScale*scale : Vector3.one*scale;
            bool changed = filter.sharedMesh != mesh || !pile.anchor.Equals(anchor) || pile.heading != heading ||
                !filter.gameObject.activeSelf || filter.transform.localScale.x != extent.x;
            if (changed)
            {
                filter.sharedMesh = mesh;
                pile.pick.enabled=!stored;
                pile.pick.sharedMesh=stored ? null : mesh;
                filter.gameObject.name = stored ? "Construction timber" : "Dropped timber";
                filter.transform.localScale = extent;
                pile.anchor = anchor;
                pile.heading = heading;
                filter.gameObject.SetActive(true);
            }
            if (changed || moved || pile.animated) Place(pile);
        }

        internal WoodSource PickLoose(Ray ray,ref float distance)
        {
            WoodSource result = PickGroundedTimber(ray, ref distance);
            for(int i=0;i<visible;i++)
            {
                var pile=pool[i];
                if (!pile.pick.enabled || !pile.pick.Raycast(ray,out var hit,distance)) continue;
                foreach (var source in loose)
                    if (source.Flight==null && source.Wood>=100 && source.X==pile.anchor.x && source.Z==pile.anchor.y)
                    {
                        distance=hit.distance;
                        result=source;
                        break;
                    }
            }
            return result;
        }

        internal void PlaceVisible()
        {
            for (int i = 0; i < visible; i++) Place(pool[i]);
        }

        private void Place(Pile pile)
        {
            Vector2 focus = landscape.Focus;
            float x = WorldMap.Near(pile.anchor.x, focus.x), z = WorldMap.Near(pile.anchor.y, focus.y);
            // Sample under the bundle rather than using the hut's plane; its outer flank can be on a bank.
            float sample = IslandHud.Modern ? .143f : .32f;
            bool animated = false;
            float dx = SupportHeight(x + sample, z, ref animated) - SupportHeight(x - sample, z, ref animated);
            float dz = SupportHeight(x, z + sample, ref animated) - SupportHeight(x, z - sample, ref animated);
            var normal = new Vector3(-dx, 2 * sample, -dz).normalized;
            var slope = Quaternion.FromToRotation(Vector3.up, normal);
            var point = new Vector3(x, SupportHeight(x, z, ref animated) + (IslandHud.Modern ? -.001f : .012f), z);
            pile.filter.transform.SetPositionAndRotation(point, slope * Quaternion.Euler(0, pile.heading, 0));
            pile.animated = animated;
        }

        private float SupportHeight(float x, float z, ref bool animated)
        {
            var quad = landscape.ReadSurfaceQuad(Mathf.FloorToInt(x - TerrainSurface.VertexOffset),
                Mathf.FloorToInt(z - TerrainSurface.VertexOffset));
            animated |= quad.Animated;
            return landscape.HeightOnQuad(x, z, quad);
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
            if (twigShape != null) Destroy(twigShape);
        }

        internal static Mesh CarriedBundle() => new TimberGeometry().Build(1,false);

        private sealed class TimberGeometry
        {
            private readonly List<Vector3> positions = new();
            private readonly List<Vector3> normals = new();
            private readonly List<Vector4> grain = new();
            private readonly List<int> indices = new();

            internal Mesh Build(int tier, bool stored)
            {
                const float radius = .099f;
                if (stored)
                {
                    float rail = .23f + .035f * tier;
                    AddLog(new Vector3(0, .042f, .27f), 90, rail, .042f, 0, false);
                    AddLog(new Vector3(0, .042f, -.27f), 90, rail, .042f, .3f, false);
                }
                int logs = 2 * tier;
                int bottom = Mathf.CeilToInt((Mathf.Sqrt(8 * logs + 1) - 1) * .5f);
                int index = 0;
                for (int row = 0; index < logs; row++)
                {
                    int width = bottom - row;
                    for (int column = 0; column < width && index < logs; column++, index++)
                    {
                        float seed = Mathf.Repeat(.38f + .618034f * index, 1);
                        float x = (column - (width - 1) * .5f) * 1.93f * radius;
                        float y = radius + row * 1.70f * radius + (stored ? .075f : 0);
                        float z = (seed - .5f) * (stored ? .065f : .14f);
                        float yaw = stored ? 0 : (seed - .5f) * 17;
                        AddLog(new Vector3(x, y, z), yaw, .39f + .09f * seed, radius, seed, stored);
                    }
                }
                return Finish((stored ? "Stacked roundwood " : "Loose roundwood ") + tier);
            }

            internal Mesh Branch()
            {
                AddLog(Vector3.zero,0,.42f,.053f,.50f,false);
                AddLog(new(.112f,.016f,.121f),51,.168f,.031f,.76f,false);
                AddLog(new(-.091f,-.01f,.185f),-27,.201f,.022f,.63f,false);
                return Finish("Forked branch");
            }

            private Mesh Finish(string label)
            {
                var mesh = new Mesh { name=label };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, grain);
                mesh.SetTriangles(indices, 0);
                return mesh;
            }

            private void AddLog(Vector3 centre, float yaw, float halfLength, float radius, float seed, bool banded)
            {
                const int sides = 8;
                var rotation = Quaternion.Euler(0, yaw, 0);
                var axis = rotation * Vector3.forward;
                var side = rotation * Vector3.right;
                var near = centre - axis * halfLength;
                var far = centre + axis * halfLength;
                for (int i = 0; i < sides; i++)
                {
                    float a = 2 * Mathf.PI * (i + seed * .3f) / sides;
                    float b = a + 2 * Mathf.PI / sides;
                    var uvA = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var uvB = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                    Vector3 ra = (side * uvA.x + Vector3.up * uvA.y) * radius;
                    Vector3 rb = (side * uvB.x + Vector3.up * uvB.y) * radius;
                    Vector3 normal = (ra + rb).normalized;
                    float type = banded ? 1 : 0, v0 = i / (float)sides, v1 = (i + 1) / (float)sides;
                    int n = positions.Count;
                    Vertex(near + ra, normal, new Vector4(0, v0, type, seed));
                    Vertex(near + rb, normal, new Vector4(0, v1, type, seed));
                    Vertex(far + ra * .91f, normal, new Vector4(1, v0, type, seed));
                    Vertex(far + rb * .91f, normal, new Vector4(1, v1, type, seed));
                    Triangle(n, n + 1, n + 2); Triangle(n + 2, n + 1, n + 3);
                    var uvCentre = new Vector4(0, 0, -1, seed);
                    var capA = new Vector4(uvA.x, uvA.y, -1, seed);
                    var capB = new Vector4(uvB.x, uvB.y, -1, seed);
                    Vertex(near, -axis, uvCentre); Vertex(near + rb, -axis, capB); Vertex(near + ra, -axis, capA);
                    Vertex(far, axis, uvCentre); Vertex(far + ra * .91f, axis, capA); Vertex(far + rb * .91f, axis, capB);
                    Triangle(n + 4, n + 5, n + 6); Triangle(n + 7, n + 8, n + 9);
                }
            }

            private void Vertex(Vector3 point, Vector3 normal, Vector4 uv)
            {
                positions.Add(point);
                normals.Add(normal);
                grain.Add(uv);
            }

            private void Triangle(int a, int b, int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }
        }
    }
}
