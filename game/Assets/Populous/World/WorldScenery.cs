using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    /// <summary>Reads the installed game's object, face, point and indexed texture banks.</summary>
    internal sealed partial class WorldScenery
    {
        const int ObjectBytes = 54;
        const int FaceBytes = 60;
        const int PointBytes = 6;
        const int AtlasWidth = 256;
        const int AtlasHeight = 1024;
        const int TileSize = 32;
        const int LastCutoutMip = 3;
        readonly float[] cutoutLimits = new float[AtlasWidth * AtlasHeight / (TileSize * TileSize)];
        readonly List<(Transform Transform, Vector2 Cell, DakiniView Building, int Tree)> instances = new();
        readonly List<Transform> trees = new();
        readonly List<int> treeScales = new();
        private IReadOnlyList<WoodSource> orchard;
        private float orchardTurn;
        readonly List<(MeshCollider Collider, Vector2Int Cell)> worshipSites = new List<(MeshCollider, Vector2Int)>();
        readonly List<(MeshCollider Collider, Vector2Int Cell)> homeHuts = new();
        bool colliderPositionsChanged;
        internal readonly List<(Transform Transform, Vector2 Cell, int Start, int Sink, int Owner)> pillars = new();
        readonly Mesh[] vaultMeshes = new Mesh[4];
        readonly Mesh[,] vaultDoor = new Mesh[2, 11];
        readonly Mesh[] headPoses = new Mesh[18];
        Monument bridgeHead, lightningHead, firestormHead, angelHead, volcanoHead, vault;
        Material brazierMaterial;
        internal Material FlameMaterial => brazierMaterial;
        private float openingTurn;
        private float arenaPillarAge=-1;

        sealed class Monument
        {
            readonly MeshFilter filter;
            readonly MeshCollider collider;
            readonly Vector2 position;
            int depth;

            internal Monument(MeshFilter filter, MeshCollider collider, Vector2 position)
            {
                this.filter = filter;
                this.collider = collider;
                this.position = position;
            }

            internal MeshFilter Filter => filter;
            internal Vector3 Tip(float restHeight) =>
                filter.transform.TransformPoint(Vector3.up*restHeight);

            internal bool Update(Mesh mesh, int newDepth, bool removed)
            {
                bool visible = !removed;
                bool changed = depth != newDepth || filter.gameObject.activeSelf != visible;
                depth = newDepth;
                if (mesh != null && filter.sharedMesh != mesh)
                {
                    filter.sharedMesh = mesh;
                    collider.sharedMesh = mesh;
                    changed = true;
                }
                if (filter.gameObject.activeSelf != visible) filter.gameObject.SetActive(visible);
                return changed;
            }

            internal void Place(Vector2 focus, WorldLandscape landscape)
            {
                if (!filter.gameObject.activeSelf) return;
                float x = WorldMap.Near(position.x, focus.x), z = WorldMap.Near(position.y, focus.y);
                filter.transform.position = new Vector3(x, landscape.DisplayHeight(x, z) - depth * WorldMap.HeightScale, z);
            }
        }

        private readonly ShoreRules roster;
        private int Banner(int seat)=>roster!=null && (uint)seat<ShoreRules.Seats ? roster[seat].Clan : seat;

        public WorldScenery(Transform parent, WorldMap map, string directory, List<Object> resources)
        {
            roster=map.Roster;
            if(IslandHud.Modern)
            {
                carving=new Material(Resources.Load<Shader>("IslandCraft")){name="Painted island props"};
                carving.SetTexture("_Orchard",Resources.Load<Texture2D>("SunOrchard"));
                carving.SetTexture("_Workshop",Resources.Load<Texture2D>("CoastThatch"));
                carving.SetTexture("_StoneInk",Resources.Load<Texture2D>("CoastEarth"));
                mobilePaint=new Material(carving){name="Carved vessels"};
                resources.Add(mobilePaint);
                carving.SetFloat("_Shelter",1);
                resources.Add(carving);
            }
            string bank = map.ObjectBank.ToString();
            string folder = Path.Combine(directory, "objects");
            byte[] objects = File.ReadAllBytes(Path.Combine(folder, $"objs0-{bank}.dat"));
            byte[] faces = File.ReadAllBytes(Path.Combine(folder, $"facs0-{bank}.dat"));
            byte[] points = File.ReadAllBytes(Path.Combine(folder, $"pnts0-{bank}.dat"));
            string shapesPath=Path.Combine(folder,"SHAPES.DAT");
            buildingShapes=File.Exists(shapesPath) ? File.ReadAllBytes(shapesPath) : System.Array.Empty<byte>();
            var atlas = ReadAtlas(Path.Combine(directory, "data"), map.LandscapeSet, cutoutLimits);
            resources.Add(atlas);
            var material = new Material(Resources.Load<Shader>("WorldScenery")) { name = "World 1 scenery" };
            material.SetTexture("_Atlas", atlas);
            resources.Add(material);
            brazierMaterial = LoadBraziers(Path.Combine(directory, "data"), map.LandscapeSet, resources);
            LoadTrainingHutArt(parent, material, resources, objects, faces, points);
            var meshes = new Dictionary<int, Mesh>();
            Mesh LoadMesh(int id)
            {
                if (!meshes.TryGetValue(id, out Mesh mesh))
                {
                    mesh = ReadMesh(id, objects, faces, points);
                    meshes.Add(id, mesh);
                    resources.Add(mesh);
                }
                return mesh;
            }
            foreach (WorldMap.LevelObject item in map.Objects)
            {
                int id = ModelIndex(item);
                if (id < 0) continue;
                Mesh artwork=IslandHud.Modern?NativeSite(item,resources):null;
                var mesh = artwork?artwork:LoadMesh(id);
                var instance = new GameObject(mesh.name);
                instance.transform.SetParent(parent, false);
                instance.transform.localRotation = Quaternion.Euler(0, item.Angle, 0);
                var filter = instance.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = instance.AddComponent<MeshRenderer>();
                if (artwork)
                {
                    // Statues are interaction targets in their own right. A foreground
                    // cut through the eyes or jaw makes the statue impossible to read.
                    renderer.sharedMaterial=item.Type==5 && item.Model is 9 or 12 ||
                        item.Type==2 && item.Model==18 ? mobilePaint : carving;
                    footings.Add((instance.transform,item.Type==2?item.Model:-item.Model));
                    if(item.Type==5 && (item.Model is >=1 and <=6 or 12))
                        Posts.Add((instance.transform,item.Position,item.Model==12));
                }
                else if (mesh.subMeshCount>1) renderer.sharedMaterials=new[]{material,brazierMaterial};
                else renderer.sharedMaterial=material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                if (item.Type == 2 && item.Owner == 0 && item.Model == 1)
                {
                    var walls = instance.AddComponent<MeshCollider>();
                    walls.sharedMesh = mesh;
                    homeHuts.Add((walls, item.Cell));
                }
                DakiniView building=null;
                if (item.Type == 2 && (item.Model==19 || item.Owner == 1 && (item.Model == 3 || item.Model == 7)))
                    building=AddDakiniView(item.Cell,filter,id,objects,faces,points,resources,item.Model,item.Owner);
                bool isHead = item.Type == 5 && item.Model == 9 &&
                    (item.Cell == map.LandBridgeHead || item.Cell == map.LightningHead || item.Cell==map.FirestormHead ||
                     item.Cell==map.AngelHead || item.Cell==map.VolcanoHead);
                bool isVault = item.Type == 2 && item.Model == 18 && item.Cell == map.WarriorVault;
                if (isHead || isVault)
                {
                    var collider = instance.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh;
                    worshipSites.Add((collider, item.Cell));
                    if (isVault)
                    {
                        if(!artwork)
                        {
                            // World 1's bank 0 MORPH group 9 contains objects 190..193.
                            // These are the raised door, open interior, closed door and spent Vault.
                            for (int i = 0; i < vaultMeshes.Length; i++) vaultMeshes[i] = LoadMesh(190 + i);
                            for (int direction = 0; direction < 2; direction++)
                            for (int frame = 0; frame < 11; frame++)
                            {
                                int from = direction == 0 ? 192 : 191, to = direction == 0 ? 191 : 193;
                                var pose = ReadMesh(190, objects, faces, points, poseFrom: from, poseTo: to, blend: frame / 10f);
                                vaultDoor[direction, frame] = pose;
                                resources.Add(pose);
                            }
                            renderer.sharedMaterials = new[] { material, brazierMaterial };
                        }
                        // Resting position from EE's instantiated building at raw (767,-1294).
                        var position = (Vector2)item.Cell + new Vector2(-1, -14) / 512f;
                        vault = new Monument(filter, collider, position);
                        if (artwork) HouseOfWisdom(map,item.Cell,resources);
                        continue;
                    }
                    if (artwork)
                        for(int j=0;j<headPoses.Length;j++) headPoses[j]=artwork;
                    if (headPoses[0] == null)
                    {
                        // MORPH group 1 records (83,84,9,0,8), then (84,83,9,9,17).
                        // Neither endpoint appears on two consecutive turns in the rendered original.
                        for (int i = 0; i < headPoses.Length; i++)
                        {
                            bool returning=i>=9;
                            headPoses[i] = ReadMesh(82, objects, faces, points,
                                poseFrom: returning ? 84 : 83, poseTo: returning ? 83 : 84, headFrame: i%9);
                            resources.Add(headPoses[i]);
                        }
                    }
                    var monument = new Monument(filter, collider, item.Position);
                    if(artwork)
                    {
                        // The island paths approach along the western or southern
                        // arc. Turn the model so the jaw faces the congregation.
                        instance.transform.localRotation=Quaternion.Euler(0,item.Cell==map.FirestormHead?-90:
                            item.Cell==map.AngelHead?206:item.Cell==map.VolcanoHead?154:180,0);
                        Oracle(monument,resources);
                    }
                    if (item.Cell==map.FirestormHead)
                    {
                        // Projected bounds and face light from eight views of the live Inferno monument.
                        instance.transform.localScale=Vector3.one*1.17f;
                        var light=new MaterialPropertyBlock();
                        light.SetVector("_SurfaceLight",new Vector4(.140f,.024f,.150f,.317f));
                        renderer.SetPropertyBlock(light);
                        firestormHead=monument;
                    }
                    else if(item.Cell==map.AngelHead)angelHead=monument;
                    else if(item.Cell==map.VolcanoHead)volcanoHead=monument;
                    else if (item.Cell == map.LightningHead) lightningHead = monument;
                    else bridgeHead = monument;
                    continue;
                }
                int treeIndex=-1;
                if (item.Type==5 && item.Model>=1 && item.Model<=6)
                {
                    // Inferno shades the ground under the tree through its landscape
                    // palette. A second mesh-cast silhouette duplicates that shadow.
                    if (!artwork && map.LandscapeSet == 'u') renderer.shadowCastingMode = ShadowCastingMode.Off;
                    var treeCollider=instance.AddComponent<MeshCollider>();
                    treeCollider.sharedMesh=mesh;
                    treeIndex=trees.Count;
                    timberTrees.Add(treeCollider,treeIndex);
                    trees.Add(instance.transform);
                    treeScales.Add(-1);
                }
                if (item.AppearTurn == 0) instances.Add((instance.transform,item.Position,building,treeIndex));
                else pillars.Add((instance.transform, item.Position, item.AppearTurn,
                    7-item.Owner+8*((item.AppearTurn-37)/2),item.Owner));
            }
        }

        internal void SetTrees(IReadOnlyList<WoodSource> sources,Vector2 focus,WorldLandscape landscape,float turn)
        {
            if(IslandHud.Modern)
            {
                BindOrchard(sources);
                orchard=sources;
                orchardTurn=turn;
            }
            ReleaseBranches(turn);
            // Level scenery and the initial simulation wood sources use the same object order.
            for (int i=0;i<trees.Count && i<sources.Count;i++)
            {
                var tree=trees[i];
                var source=sources[i];
                if (source.IsLoose) break;
                landscape.SetTreeShadow(i,source);
                int scale=source.TreeScale;
                // A wind-stripped canopy loses leaves in the air. Do not pop
                // it through several sapling sizes before the roots tear free.
                if (IslandHud.Modern && scale>0 && turn-source.WindBite<15)
                    scale=Mathf.Max(scale,source.WindCrown);
                bool resized=treeScales[i]!=scale;
                if (resized)
                {
                    if(IslandHud.Modern)SetCrown(tree,treeScales[i],scale,turn);
                    else tree.localScale=Vector3.one*(scale/160f);
                    treeScales[i]=scale;
                    colliderPositionsChanged=true;
                    tree.gameObject.SetActive(scale>0);
                }
                if (scale<=0) continue;
                PlaceTree(tree,source,focus,landscape,turn,resized);
            }
        }

        private void PlaceTree(Transform tree,WoodSource source,Vector2 focus,WorldLandscape landscape,float turn,bool refresh)
        {
            float x=WorldMap.Near(source.X,focus.x),z=WorldMap.Near(source.Z,focus.y);
            var position=tree.position;
            if (!refresh && position.x==x && position.z==z && source.SinkTurn<0 && !source.Burning) return;
            float depth=source.SinkTurn<0 ? 0 : Mathf.Clamp(turn-source.SinkTurn,0,32)*16*WorldMap.HeightScale;
            tree.position=new Vector3(x,landscape.DisplayHeight(x,z)-depth,z);
            colliderPositionsChanged=true;
        }

        public void Place(Vector2 focus, WorldLandscape landscape)
        {
            foreach (var instance in instances)
            {
                // A focus or terrain refresh can run after SetTrees. Keep the
                // current trunk and sink depth instead of restoring the level prop.
                if(instance.Tree>=0 && orchard!=null && instance.Tree<orchard.Count && !orchard[instance.Tree].IsLoose)
                {
                    if(treeScales[instance.Tree]>0)
                        PlaceTree(instance.Transform,orchard[instance.Tree],focus,landscape,orchardTurn,true);
                    continue;
                }
                float x = WorldMap.Near(instance.Cell.x, focus.x);
                float z = WorldMap.Near(instance.Cell.y, focus.y);
                instance.Transform.position = new Vector3(x,landscape.DisplayAltitude(x,z,instance.Building?.Site?.FoundationAltitude),z);
            }
            colliderPositionsChanged = true;
            PlacePillars(focus, landscape);
            firestormHead?.Place(focus,landscape);
            angelHead?.Place(focus,landscape);
            volcanoHead?.Place(focus,landscape);
            bridgeHead?.Place(focus, landscape);
            lightningHead?.Place(focus, landscape);
            vault?.Place(focus, landscape);
            PlaceTrainingHuts(focus, landscape);
        }

        private Monument ShrineFor(WorshipSite site)=>site switch
        {
            WorshipSite.Angel=>angelHead,WorshipSite.Volcano=>volcanoHead,
            WorshipSite.Firestorm=>firestormHead,WorshipSite.Lightning=>lightningHead,
            WorshipSite.Vault=>vault,_=>bridgeHead
        };

        internal Vector3 HeadTip(WorshipSite site)
        {
            var monument=ShrineFor(site);
            return monument.Tip(headPoses[0].bounds.max.y);
        }

        internal bool TryPickWorshipSite(Ray ray, out Vector2Int cell, out float distance) =>
            PickSite(worshipSites, ray, out cell, out distance);

        internal bool TryPickHomeHut(Ray ray, out Vector2Int cell, out float distance) =>
            PickSite(homeHuts, ray, out cell, out distance);

        private bool PickSite(List<(MeshCollider Collider, Vector2Int Cell)> sites, Ray ray, out Vector2Int cell, out float distance)
        {
            if (colliderPositionsChanged)
            {
                Physics.SyncTransforms();
                colliderPositionsChanged = false;
            }
            bool found = false;
            cell = default;
            distance = 150f;
            foreach (var site in sites)
            {
                if (!site.Collider.gameObject.activeInHierarchy) continue;
                if (!site.Collider.Raycast(ray, out RaycastHit hit, distance) ||
                    sites!=worshipSites && Sightline.Occludes(hit)) continue;
                distance = hit.distance;
                cell = site.Cell;
                found = true;
            }
            return found;
        }

        internal void SetWorshipState(IslandSimulation sim, Vector2 focus, WorldLandscape landscape,float fraction)
        {
            brazierMaterial.SetFloat("_FlameFrame", sim.TickNumber % 9);
            void UpdateHead(Monument monument, StoneHead head)
            {
                if (monument == null) return;
                if(IslandHud.Modern)AnimateOracle(monument,head,sim.TickNumber+fraction);
                int pose=sim.TickNumber%headPoses.Length;
                if (monument.Update(headPoses[pose], head?.SinkDepth ?? 0, head?.Removed == true))
                {
                    monument.Place(focus, landscape);
                    colliderPositionsChanged = true;
                }
            }
            UpdateHead(firestormHead,sim.FirestormHead);
            UpdateHead(angelHead,sim.AngelHead);
            UpdateHead(volcanoHead,sim.VolcanoHead);
            UpdateHead(bridgeHead, sim.Head);
            UpdateHead(lightningHead, sim.LightningHead);
            var state = sim.Vault;
            if (IslandHud.Modern) AnimateArchive(state,sim.TickNumber+fraction,fraction);
            var shape = IslandHud.Modern ? null : state?.DrawNumber == 152 ? vaultDoor[state.ClosingDoor ? 1 : 0, Mathf.Clamp((state.DoorAge + 2) / 4, 0, 10)] :
                vaultMeshes[(state?.DrawNumber ?? 154) - 152];
            if (vault?.Update(shape,
                state?.SinkDepth ?? 0, state?.Removed == true) == true)
            {
                vault.Place(focus, landscape);
                colliderPositionsChanged = true;
            }
        }

        internal void SetPillarTurn(int turn,int arenaAge,Vector2 focus,WorldLandscape landscape,float alpha)
        {
            float fraction=IslandHud.Modern?alpha:0;
            float next=Mathf.Min(turn+(turn>=37?fraction:0),67);
            float sink=arenaAge<0?-1:Mathf.Min(arenaAge+fraction,95);
            if (next==openingTurn && sink==arenaPillarAge) return;
            openingTurn=next;
            arenaPillarAge=sink;
            PlacePillars(focus, landscape);
        }

        private void PlacePillars(Vector2 focus, WorldLandscape landscape)
        {
            foreach (var p in pillars)
            {
                float age=openingTurn-p.Start;
                float sinking=Mathf.Max(0,arenaPillarAge-p.Sink+1);
                bool visible=age>=0 && sinking<32;
                if(p.Transform.gameObject.activeSelf!=visible)p.Transform.gameObject.SetActive(visible);
                if (!visible) continue;
                float x = WorldMap.Near(p.Cell.x, focus.x), z = WorldMap.Near(p.Cell.y, focus.y);
                float buried=(Mathf.Max(0,15-age)*16+sinking*8)*WorldMap.HeightScale;
                if(IslandHud.Modern)
                {
                    // The carved cap is taller than the old column. Begin
                    // below the floor and ease the last few inches into place.
                    buried=Mathf.SmoothStep(1.18f,0,age/15f)+Mathf.SmoothStep(0,1.18f,sinking/32f);
                }
                p.Transform.position = new Vector3(x, landscape.DisplayHeight(x, z) - buried, z);
            }
        }

        // Bank 0's complete World 1 scenery, matched by mesh points and material tile IDs.
        static int ModelIndex(WorldMap.LevelObject item)
        {
            if (item.Type == 5)
                return item.Model == 12 ? 30 : item.Model == 9 ? 82 : 12 + item.Model;
            if (item.Model >= 1 && item.Model <= 3 && item.Owner < 4)
                return 169 + item.Owner * 3 + item.Model - 1;
            if (item.Model == 7 && item.Owner == 1) return 142;
            if (item.Model == 4 && item.Owner < 4) return 117+item.Owner;
            if (item.Model == 18) return 192;
            if (item.Model == 19) return 94;
            return -1;
        }

        static Texture2DArray ReadAtlas(string folder, char set, float[] cutoutLimits)
        {
            var ids = File.ReadAllBytes(Path.Combine(folder, $"bl320-{set}.dat"));
            var palette = File.ReadAllBytes(Path.Combine(folder, $"pal0-{set}.dat"));
            if (ids.Length != AtlasWidth * AtlasHeight || palette.Length != 1024)
                throw new InvalidDataException("Unexpected scenery atlas or palette size.");
            var colours = new Color32[256];
            var premultiplied = new Color[256];
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < colours.Length; i++)
            {
                int p = 4 * i;
                byte r = palette[p], g = palette[p + 1], b = palette[p + 2];
                bool transparent = i == 0 || (r == 255 && g == 0 && b == 255);
                colours[i] = transparent ? default : new Color32(r, g, b, 255);
                Color colour = colours[i];
                premultiplied[i] = linear ? colour.linear : colour;
            }
            const int columns = AtlasWidth / TileSize;
            const int layers = columns * (AtlasHeight / TileSize);
            var atlas = new Texture2DArray(TileSize, TileSize, layers, TextureFormat.RGBA32, true)
            {
                name = "World 1 building and scenery blocks",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            var pixels = new Color32[TileSize * TileSize];
            var source = new Color[pixels.Length];
            var mask = new float[pixels.Length];
            var samplers = new CoverageSampler[LastCutoutMip + 1];
            for (int level = 0; level < samplers.Length; level++)
                samplers[level] = new CoverageSampler(TileSize >> level, level == 0 ? 64 : 32);
            var levels = new Color32[atlas.mipmapCount][];
            for (int level = 1; level < levels.Length; level++)
                levels[level] = new Color32[(TileSize >> level) * (TileSize >> level)];
            for (int tile = 0; tile < layers; tile++)
            {
                int origin = tile / columns * TileSize * AtlasWidth + tile % columns * TileSize;
                int opaque = 0;
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    int at = y * TileSize + x;
                    int id = ids[origin + y * AtlasWidth + x];
                    pixels[at] = colours[id];
                    source[at] = premultiplied[id];
                    mask[at] = source[at].a;
                    if (pixels[at].a != 0) opaque++;
                }
                atlas.SetPixels32(pixels, tile, 0);
                bool cutout = opaque > 0 && opaque < pixels.Length;
                float coverage = cutout ? samplers[0].Measure(mask) : 0f;
                int lastAlphaMip = LastCutoutMip;
                for (int level = 1; level < levels.Length; level++)
                {
                    int size = TileSize >> level;
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int start = y * size * 4 + x * 2;
                        Color mean = (source[start] + source[start + 1] +
                            source[start + size * 2] + source[start + size * 2 + 1]) * .25f;
                        source[y * size + x] = mean;
                    }
                    float cutoff = .5f;
                    if (cutout && level <= lastAlphaMip)
                    {
                        cutoff = samplers[level].Fit(source, mask, coverage, out float error);
                        // A nearly uniform mip can only draw the whole face or erase it.
                        // Use the previous level's patterned alpha when this one cannot represent the holes.
                        if (error > Mathf.Max(.012f, .2f * Mathf.Min(coverage, 1f - coverage)))
                            lastAlphaMip = level - 1;
                    }
                    for (int i = 0; i < size * size; i++)
                    {
                        Color c = source[i];
                        if (c.a > 0f && c.a < 1f)
                        {
                            float alpha = RemapCoverage(c.a, cutoff);
                            c *= alpha / c.a;
                            c.a = alpha;
                        }
                        levels[level][i] = linear ? c.gamma : c;
                    }
                    atlas.SetPixels32(levels[level], tile, level);
                }
                if (cutoutLimits != null) cutoutLimits[tile] = opaque == pixels.Length ? -1 : LastCutoutMip - lastAlphaMip;
            }
            atlas.Apply(false, true);
            return atlas;
        }

        static float RemapCoverage(float alpha, float cutoff)
        {
            return alpha * (1f - cutoff) / (alpha * (1f - cutoff) + (1f - alpha) * cutoff);
        }

        sealed class CoverageSampler
        {
            readonly int size;
            readonly int[] sampleStart;
            readonly float[] blend;

            internal CoverageSampler(int size, int samples)
            {
                this.size = size;
                sampleStart = new int[size + 1];
                blend = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    float uv = (.5f + (i + .5f) * (TileSize - 1) / samples) / TileSize;
                    float at = Mathf.Clamp(uv * size - .5f, 0f, size - 1);
                    int cell = (int)at;
                    sampleStart[cell + 1]++;
                    blend[i] = at - cell;
                }
                for (int cell = 0; cell < size; cell++)
                    sampleStart[cell + 1] += sampleStart[cell];
            }

            internal float Measure(float[] mask)
            {
                int covered = 0;
                for (int y = 0; y < size; y++)
                {
                    int bottom = size * y, top = size * Mathf.Min(y + 1, size - 1);
                    int yStart = sampleStart[y], yEnd = sampleStart[y + 1];
                    for (int x = 0; x < size; x++)
                    {
                        int right = Mathf.Min(x + 1, size - 1);
                        float a = mask[bottom + x], b = mask[bottom + right];
                        float c = mask[top + x], d = mask[top + right];
                        int xStart = sampleStart[x], xEnd = sampleStart[x + 1];
                        // Bilinear samples between four solid or four empty corners have
                        // the same cutoff result. Only the boundary needs individual tests.
                        if (a >= .5f && b >= .5f && c >= .5f && d >= .5f)
                            covered += (xEnd - xStart) * (yEnd - yStart);
                        else if (a >= .5f || b >= .5f || c >= .5f || d >= .5f)
                        {
                            for (int sx = xStart; sx < xEnd; sx++)
                            {
                                float lo = Mathf.LerpUnclamped(a, b, blend[sx]);
                                float hi = Mathf.LerpUnclamped(c, d, blend[sx]);
                                for (int sy = yStart; sy < yEnd; sy++)
                                    if (Mathf.LerpUnclamped(lo, hi, blend[sy]) >= .5f) covered++;
                            }
                        }
                    }
                }
                return covered / (float)(blend.Length * blend.Length);
            }

            internal float Fit(Color[] source, float[] mask, float target, out float error)
            {
                // The shader clips after bilinear interpolation. Calibrating texel centers alone
                // substantially underestimates the area lost between sparse opaque strokes.
                float low = 0f, high = 1f, best = .5f;
                error = float.MaxValue;
                for (int i = 0; i < 9; i++)
                {
                    float cutoff = (low + high) * .5f;
                    for (int j = 0; j < size * size; j++)
                    {
                        float alpha = source[j].a;
                        mask[j] = alpha == 0f || alpha == 1f ? alpha :
                            Mathf.Round(RemapCoverage(alpha, cutoff) * 255f) / 255f;
                    }
                    float coverage = Measure(mask);
                    float delta = Mathf.Abs(coverage - target);
                    if (delta < error) { error = delta; best = cutoff; }
                    if (delta <= .001f) break;
                    if (coverage < target) high = cutoff;
                    else low = cutoff;
                }
                return best;
            }
        }

        Mesh ReadMesh(int id, byte[] objects, byte[] faces, byte[] points, int constructionStage = 4,
                      int poseFrom = -1, int poseTo = -1, float blend = 0, List<int> fragmentCorners = null, int headFrame = -1, bool allFragments = false)
        {
            int record = id * ObjectBytes;
            if (record + ObjectBytes > objects.Length)
                throw new InvalidDataException($"Object {id} is absent from the scenery bank.");
            // Object records use one-based starts and exclusive ends. Face vertex
            // indices are zero-based and relative to this object's first point.
            int startFace = Int32(objects, record + 16) - 1;
            int endFace = Int32(objects, record + 20) - 1;
            int startPoint = Int32(objects, record + 24) - 1;
            int endPoint = Int32(objects, record + 28) - 1;
            if (startFace < 0 || endFace <= startFace || endFace > faces.Length / FaceBytes ||
                startPoint < 0 || endPoint <= startPoint || endPoint > points.Length / PointBytes)
                throw new InvalidDataException($"Invalid face or point range for scenery object {id}.");

            var verts = new List<Vector3>();
            var uvs = new List<Vector4>();
            var indices = new List<int>();
            var flames = new List<int>();
            int from = poseFrom < 0 ? startPoint : Int32(objects, poseFrom * ObjectBytes + 24) - 1;
            int to = poseTo < 0 ? from : Int32(objects, poseTo * ObjectBytes + 24) - 1;
            for (int face = startFace; face < endFace; face++)
            {
                int b = face * FaceBytes;
                int corners = faces[b + 6];
                if (corners != 3 && corners != 4) continue;
                int tile = faces[b + 2];
                int stageBit = 1 << constructionStage;
                int stageMask = faces[b + 59];
                if (constructionStage < 4 && (stageMask & stageBit) == 0) continue;
                bool scaffold = constructionStage < 4 && (stageMask & (stageBit << 4)) != 0;
                if (fragmentCorners != null)
                {
                    int nextBit = stageBit >> 1;
                    if (!allFragments && !scaffold && (stageMask & nextBit) != 0 && (stageMask & (nextBit << 4)) == 0) continue;
                    fragmentCorners.Add(corners);
                }
                if (scaffold) tile = 250;
                int first = verts.Count;
                for (int j = 0; j < corners; j++)
                {
                    int index = startPoint + (ushort)Int16(faces, b + 40 + j * 2);
                    if (index >= endPoint)
                        throw new InvalidDataException($"Invalid vertex index for scenery object {id}.");
                    Vector3 position = ReadPoint(from + index - startPoint);
                    if (headFrame>=0)
                    {
                        Vector3 other=ReadPoint(to+index-startPoint);
                        var nativeDelta=Vector3Int.RoundToInt((other-position)*512);
                        var step=nativeDelta*headFrame/9;
                        position+=(Vector3)step/512f;
                    }
                    else if (from != to)
                        position = Vector3.Lerp(position, ReadPoint(to + index - startPoint), blend);
                    verts.Add(position);
                    // 16.16 UVs run from 0 to 32 across a single 32x32 tile.
                    float u = Mathf.Clamp(Int32(faces, b + 8 + j * 8) / 65536f, 0.5f, 31.5f);
                    float v = Mathf.Clamp(Int32(faces, b + 12 + j * 8) / 65536f, 0.5f, 31.5f);
                    uvs.Add(new Vector4(u / TileSize, v / TileSize, tile, cutoutLimits[tile]));
                }
                // ANIBL tile 92 on a type-32 face marks an animated brazier in
                // the Temple, Firewarrior school, Vault, guard post and scenery.
                var surface = tile == 92 && faces[b + 7] == 32 ? flames : indices;
                surface.Add(first);
                surface.Add(first + 1);
                surface.Add(first + 2);
                if (corners == 4)
                {
                    surface.Add(first);
                    surface.Add(first + 2);
                    surface.Add(first + 3);
                }
            }
            var mesh = new Mesh { name = $"Scenery {id}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = flames.Count == 0 ? 1 : 2;
            mesh.SetTriangles(indices, 0);
            if (flames.Count > 0) mesh.SetTriangles(flames, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            Vector3 ReadPoint(int index)
            {
                int p = index * PointBytes;
                return new Vector3(Int16(points, p), Int16(points, p + 2), Int16(points, p + 4)) / 512f;
            }
        }

        static short Int16(byte[] b, int i) => (short)(b[i] | b[i + 1] << 8);
        static int Int32(byte[] b, int i) => b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24;
    }
}
