using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape : MonoBehaviour
    {
        const int ChunkSize = 16;
        static int Chunks => WorldMap.Width / ChunkSize;
        const int VertexStride = ChunkSize + 1;
        const int HeightStride = VertexStride + 2; // One extra sample on each side for normals.
        internal const float Curvature = 0.01f;
        // The sea uses animated displacements from its own byte table.
        private const float WaveHeightScale = .005f;
        readonly Mesh[] chunks = new Mesh[Chunks * Chunks];
        readonly Transform[] chunkTransforms = new Transform[Chunks * Chunks];
        readonly bool[] dirtyChunks = new bool[Chunks * Chunks];
        readonly bool[] dirtyCells = new bool[WorldMap.Width * WorldMap.Width];
        readonly int[] dirtyCellIndices = new int[WorldMap.Width * WorldMap.Width];
        int dirtyCellCount;
        // Mesh setters copy these buffers. A landscape can reuse one set across all chunk uploads.
        readonly int[] chunkHeights = new int[HeightStride * HeightStride];
        readonly Vector3[] chunkVertices = new Vector3[Points];
        readonly Vector3[] chunkNormals = new Vector3[Points];
        readonly Vector2[] openingHeights = new Vector2[Points];
        readonly int[] chunkIndices = new int[ChunkSize * ChunkSize * 12];
        readonly bool[] crossDiagonals = new bool[WorldMap.Width * WorldMap.Width];
        readonly Color32[] cellColours = new Color32[WorldMap.Width * WorldMap.Width];
        readonly byte[] bridgeMask = new byte[WorldMap.Width * WorldMap.Width];
        readonly List<(int x, int z)> bridgeVertices = new List<(int, int)>();
        readonly List<Object> resources = new List<Object>();
        WorldMap map;
        WorldScenery scenery;
        TimberStockpiles timber;
        BridgeShoreWash shoreWash;
        bool washTagsDirty;
        float displayedWashTime = -1;
        Material terrain;
        Texture2D terrainCells, bridgeFootprint;
        byte[] waveField;
        int waterTurn;
        float waterBlend;
        // At most four earned Lightning charges can be in flight on the island.
        const int StrikeGlowTurns = 7;
        readonly List<(Vector2 point, int turn)> strikes = new List<(Vector2, int)>(StoneHead.MaximumCharges);
        readonly Vector4[] strikeLights = new Vector4[StoneHead.MaximumCharges];
        static readonly int StrikeLightData = Shader.PropertyToID("_StrikeLights");
        static readonly int StrikeLightCount = Shader.PropertyToID("_StrikeLightCount");
        int strikeLightCount;
        static readonly int BlastLight = Shader.PropertyToID("_BlastLight");
        BlastShot litBlast;
        static readonly int SunTime = Shader.PropertyToID("_SunTime");
        static readonly int WaterTurn = Shader.PropertyToID("_WaterTurn");
        static readonly int WaterBlend = Shader.PropertyToID("_WaterBlend");
        static readonly int WaterTime = Shader.PropertyToID("_WaterTime");
        static readonly int ShoreWashTime = Shader.PropertyToID("_ShoreWashTime");
        static readonly int CastReach = Shader.PropertyToID("_CastReach");
        static readonly int CastAim = Shader.PropertyToID("_CastAim");
        bool showingReach;
        Vector2 focus;
        internal Vector2 Focus => focus;
        internal bool HasPendingSurfaceEdits => dirtyCellCount != 0;
        internal SkySpirit Spirit(SummonedAngel actor)=>scenery?.Spirit(actor);
        internal Mesh DiscoveryHut => scenery.DiscoveryHut;
        internal Material DiscoverySurface => scenery.DiscoverySurface;
        bool positioned;

        public void Initialize(WorldMap world, string gameDirectory, ushort[] initialHeights = null)
        {
            map = world;
            terrain = new Material(Resources.Load<Shader>("WorldLandscape")) { name = "World 1 landscape" };
            resources.Add(terrain);
            LoadLandscapeTextures(Path.Combine(gameDirectory, "data"));
            if(IslandHud.Modern) { MakeShore(); StartRelief(); }
            shoreWash = new BridgeShoreWash(map, SetWashTag);
            terrain.SetFloat(ShoreWashTime, -1);
            terrain.SetInteger(StrikeLightCount, 0);
            terrain.SetFloat("_Curvature", Curvature);
            terrain.SetFloat("_WaveHeightScale", WaveHeightScale);

            for (int z = 0; z < Chunks; z++)
            for (int x = 0; x < Chunks; x++)
            {
                int i = z * Chunks + x;
                GameObject chunk = new GameObject($"Terrain {x},{z}");
                chunk.transform.SetParent(transform, false);
                chunkTransforms[i] = chunk.transform;
                Mesh mesh = chunks[i] = new Mesh { name = chunk.name };
                resources.Add(mesh);
                mesh.MarkDynamic();
                UpdateChunk(i, recordOpeningHeights: true, initialHeights);
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                var render = chunk.AddComponent<MeshRenderer>();
                render.sharedMaterial = terrain;
                render.shadowCastingMode = ShadowCastingMode.Off;
            }
            if(IslandHud.Modern)PaintIsland();
            scenery = new WorldScenery(transform, map, gameDirectory, resources);
            map.HeightChanged += MarkChanged;
            SetFocus(map.ShamanSpawn);
        }

        public void SetFocus(Vector2 centre)
        {
            if (positioned && focus.Equals(centre)) return;
            positioned = true;
            focus = centre;
            terrain.SetVector("_WorldFocus", new Vector4(centre.x, centre.y, map.Size, 0));
            for (int i = 0; i < chunkTransforms.Length; i++)
            {
                float x = (i % Chunks) * ChunkSize + ChunkSize * 0.5f;
                float z = (i / Chunks) * ChunkSize + ChunkSize * 0.5f;
                chunkTransforms[i].position = new Vector3(
                    WorldMap.Near(x, centre.x) - ChunkSize * 0.5f, 0,
                    WorldMap.Near(z, centre.y) - ChunkSize * 0.5f);
            }
            scenery.Place(centre, this);
            if(soil)BendGarden();
        }

        internal void ShowCastReach(Vector2 caster, float radius, Vector2 aim, IslandSimulation.CastTarget? hovered,
            int spell)
        {
            bool landBridge=spell==12;
            if(IslandHud.Modern) SetAimShape(spell,hovered);
            terrain.SetVector(CastReach, new Vector4(caster.x, caster.y, radius, map.Size));
            float state = !hovered.HasValue ? 0 : hovered == IslandSimulation.CastTarget.Available ? 1 : -1;
            bool showFootprint = landBridge && hovered == IslandSimulation.CastTarget.Available;
            if (showFootprint) UpdateBridgeFootprint(caster, aim);
            terrain.SetVector(CastAim, new Vector4(aim.x, aim.y, state, showFootprint ? 1 : 0));
            showingReach = true;
        }

        void UpdateBridgeFootprint(Vector2 caster, Vector2 aim)
        {
            int previousCount = bridgeVertices.Count;
            RisingBridge.FillFootprint(map.Size, caster.x, caster.y, aim.x, aim.y, bridgeVertices);
            // Pointer motion and ocean waves can change the hit position within the same span.
            // Upload only when the set of targeted vertices actually changes.
            if (bridgeVertices.Count == previousCount)
            {
                bool unchanged = true;
                foreach (var point in bridgeVertices)
                {
                    if (bridgeMask[point.z * map.Size + point.x] != 0) continue;
                    unchanged = false;
                    break;
                }
                if (unchanged) return;
            }
            System.Array.Clear(bridgeMask, 0, bridgeMask.Length);
            foreach (var point in bridgeVertices)
                bridgeMask[point.z * map.Size + point.x] = 255;
            bridgeFootprint.SetPixelData(bridgeMask, 0);
            bridgeFootprint.Apply(false, false);
        }

        internal void HideCastReach()
        {
            if (!showingReach) return;
            terrain.SetVector(CastReach, Vector4.zero);
            terrain.SetVector(CastAim, Vector4.zero);
            showingReach = false;
        }

        internal void SetDakiniHutStyle(bool modelled) => scenery?.SetDakiniHutStyle(modelled);

        internal IslandSimulation Residents { get; private set; }

        internal void SetSimulationTurn(IslandSimulation sim, float turnFraction, TrainingHut highlightedHut, CharacterArt art, Quaternion cameraRotation)
        {
            Residents = sim;
            int turn = sim.TickNumber;
            if(IslandHud.Modern)
            {
                Rise(turn,turnFraction);
                terrain.SetFloat(TideBlend,turnFraction);
                Shader.SetGlobalFloat(SunTime,(turn+turnFraction)/IslandSimulation.TicksPerSecond);
                if(sim.ArmageddonActive)UpdateArenaFloor(sim,turnFraction);
            }
            waterTurn = turn & 255;
            waterBlend = turnFraction;
            terrain.SetInteger(WaterTurn, waterTurn);
            terrain.SetFloat(WaterBlend, waterBlend);
            SetWashTime(shoreWash.TimeAt(turn, turnFraction));
            UpdateStrikeLight(turn, turnFraction);
            // The shader's ripples complete whole cycles over 256 seconds.
            const int ripplePeriod = 256 * IslandSimulation.TicksPerSecond;
            terrain.SetFloat(WaterTime, ((turn % ripplePeriod) + waterBlend) / IslandSimulation.TicksPerSecond);
            scenery.SetPillarTurn(turn,sim.ArenaAge,focus,this,turnFraction);
            scenery.SetWorshipState(sim, focus, this,turnFraction);
            scenery.SetDakiniBuildings(sim.DakiniBuildings,turn,turnFraction,this);
            UpdatePlanLight(sim);
            scenery.SetTrainingHuts(sim.TrainingHuts, highlightedHut, focus, this);
            // The journey's builders also work from the level's standing trees.
            if (IslandHud.Modern && !sim.IsFourTribeMatch && sim.WoodSources.Count>0)
                scenery.SetTrees(sim.WoodSources,focus,this,turn+turnFraction);
            if (sim.IsFourTribeMatch)
            {
                UpdateFaultGround(sim,turn,turnFraction);
                if(IslandHud.Modern)TrackPools(sim,turn);
                scenery.SetTrees(sim.WoodSources,focus,this,turn+turnFraction);
                if (IslandHud.Modern) scenery.BuffetTrees(sim,this,turn+turnFraction);
                scenery.SetVillageSites(sim, focus, this,turn+turnFraction);
                scenery.PresentVillageDebris(sim.RaisedBuildings,focus,this,turn,turnFraction);
                scenery.SetBoats(sim.Boats,focus,this,turn,turnFraction);
                scenery.SetAngels(sim.Angels,focus,this,turn,turnFraction,art,cameraRotation);
            }
            if (timber == null && (sim.Head != null || sim.IsFourTribeMatch)) timber = TimberStockpiles.Create(this, art);
            if(IslandHud.Modern)PaintFootings(sim);
            timber?.Present(sim,turnFraction);
        }

        internal void LightStrike(float x, float z, int turn)
        {
            strikes.Add((new Vector2(x, z), turn));
        }

        internal void LightBlast(BlastShot shot, float x, float z, float strength)
        {
            if (strength == 0f && litBlast != shot) return;
            if (litBlast != null && litBlast.StartTurn > shot.StartTurn) return;
            litBlast = strength > 0f ? shot : null;
            terrain.SetVector(BlastLight, new Vector4(x, z, strength, 0));
        }

        void UpdateStrikeLight(int turn, float fraction)
        {
            if (strikes.Count == 0) return;
            int count = 0;
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                var strike = strikes[i];
                float age = (turn - strike.turn + fraction) / StrikeGlowTurns;
                if (age >= 1)
                {
                    strikes.RemoveAt(i);
                    continue;
                }
                if (count < strikeLights.Length)
                    strikeLights[count++] = new Vector4(strike.point.x, strike.point.y, age, 0);
            }
            if (count > 0) terrain.SetVectorArray(StrikeLightData, strikeLights);
            if (count == strikeLightCount) return;
            strikeLightCount = count;
            terrain.SetInteger(StrikeLightCount, count);
        }

        internal float DisplayAltitude(float x,float z,int? altitude)
        {
            float ground=DisplayHeight(x,z);
            return altitude.HasValue ? ground-map.SurfaceHeight(x,z)+altitude.Value*WorldMap.HeightScale : ground;
        }

        public float DisplayHeight(float x, float z) => SurfaceLevel(x,z,false);
        internal float FramingHeight(float x,float z) => SurfaceLevel(x,z,true);

        private float SurfaceLevel(float x,float z,bool calm)
        {
            int ix = Mathf.FloorToInt(x - TerrainSurface.VertexOffset);
            int iz = Mathf.FloorToInt(z - TerrainSurface.VertexOffset);
            var quad = ReadSurfaceQuad(ix,iz,calm);
            return HeightOnQuad(x,z,quad);
        }

        internal readonly struct SurfaceQuad
        {
            internal readonly float A, B, C, D;
            internal readonly bool Cross, Animated;
            internal readonly float Centre;

            internal SurfaceQuad(float a, float b, float c, float d, bool cross, bool animated, float centre)
            {
                A = a; B = b; C = c; D = d;
                Cross = cross; Animated = animated; Centre=centre;
            }
        }

        internal SurfaceQuad ReadSurfaceQuad(int x, int z, bool calm=false)
        {
            int a = map.GetHeight(x, z), b = map.GetHeight(x + 1, z);
            int c = map.GetHeight(x, z + 1), d = map.GetHeight(x + 1, z + 1);
            bool cross = TerrainSurface.UsesCrossDiagonal(a, b, c, d);
            bool animated = false;
            float ha = DisplayAltitude(x, z, a, ref animated,calm), hb = DisplayAltitude(x + 1, z, b, ref animated,calm);
            float hc = DisplayAltitude(x, z + 1, c, ref animated,calm), hd = DisplayAltitude(x + 1, z + 1, d, ref animated,calm);
            return new SurfaceQuad(ha, hb, hc, hd, cross, animated, CentreChange(x,z,cross));
        }

        internal float HeightOnQuad(float x, float z, in SurfaceQuad quad)
        {
            float dx = WorldMap.Near(x, focus.x) - focus.x;
            float dz = WorldMap.Near(z, focus.y) - focus.y;
            float u = Mathf.Repeat(x - TerrainSurface.VertexOffset, 1);
            float v = Mathf.Repeat(z - TerrainSurface.VertexOffset, 1);
            // Interpolate the vertex bend across the same triangles the GPU draws.
            float curve = Curvature * (dx * dx + dz * dz + u * (1f-u) + v * (1f-v));
            float height = TerrainSurface.Interpolate(quad.A, quad.B, quad.C, quad.D, u, v, quad.Cross);
            if(quad.Centre!=0)height+=quad.Centre*2f*Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
            return height - curve;
        }

        // Keep a picked surface point on its camera ray as the eye moves. Changing focus bends
        // the ground, so a horizontal correction calculated against a flat plane would drift.
        internal bool TryFocusForZoom(Vector2 anchor, Vector3 eyeOffset, Vector3 ray, out Vector2 centre)
        {
            centre = focus;
            anchor = new Vector2(WorldMap.Near(anchor.x, focus.x), WorldMap.Near(anchor.y, focus.y));
            Vector2 relative = anchor - focus;
            double unbentHeight = DisplayHeight(anchor.x, anchor.y) + Curvature *
                ((double)relative.x * relative.x + (double)relative.y * relative.y);
            double eyeX = eyeOffset.x, eyeZ = eyeOffset.z, rayX = ray.x, rayZ = ray.z;

            // At depth t the anchor is eyeXZ + t * rayXZ from the new focus. Intersect the
            // ray with height = unbentHeight - Curvature * squared distance from that focus.
            double a = Curvature * (rayX * rayX + rayZ * rayZ);
            double b = ray.y + 2 * Curvature * (eyeX * rayX + eyeZ * rayZ);
            double c = eyeOffset.y + Curvature * (eyeX * eyeX + eyeZ * eyeZ) - unbentHeight;
            double depth;
            if (a == 0)
            {
                if (b == 0) return false;
                depth = -c / b;
            }
            else
            {
                double discriminant = b * b - 4 * a * c;
                if (discriminant < 0) return false; // The point has crossed the curved horizon.
                double slope = ray.y + 2 * Curvature * (relative.x * rayX + relative.y * rayZ);
                double root = System.Math.Sqrt(discriminant) * (slope > 0 ? 1 : -1);
                // Use the conjugate when subtracting two nearly equal values on a steep ray.
                depth = b * root > 0 ? -2 * c / (b + root) : (root - b) / (2 * a);
            }
            if (!(depth > 0)) return false;
            double x = anchor.x - eyeX - depth * rayX, z = anchor.y - eyeZ - depth * rayZ;
            if (!(System.Math.Abs(x) <= float.MaxValue && System.Math.Abs(z) <= float.MaxValue)) return false;
            centre = new Vector2((float)x, (float)z);
            return true;
        }

        float DisplayAltitude(int x, int z, int ground, ref bool animated,bool calm)
        {
            int vertex = VertexId(x, z);
            if(difference>0)
            {
                ref var r=ref relief[vertex];
                if(r.Stamp==reliefStamp && (!r.Sea || !r.WasSea))
                {
                    animated=true;
                    float height=r.Sea ? Surf(x,z) : ground*WorldMap.HeightScale;
                    return Mathf.LerpUnclamped(height,Before(x,z),difference);
                }
            }
            if (cellColours[vertex].a != 0) return ground * WorldMap.HeightScale;
            animated = true;
            // The sum of two wave samples is shifted right by three. Use
            // its mid-level for the orbit pivot, keeping shoreline triangles,
            // terrain spells and the globe bend identical to normal picking.
            return calm ? 31.5f*WaveHeightScale : Surf(x,z);
        }

        private float Surf(int x,int z)
        {
            int offset = WaveOffset(x, z);
            float current = WaveHeight(offset, waterTurn) * WaveHeightScale;
            float next = WaveHeight(offset, (waterTurn + 1) & 255) * WaveHeightScale;
            return Mathf.LerpUnclamped(current, next, waterBlend);
        }

        int WaveOffset(int x, int z) => (GridRoutes.Wrap(z, map.Size) * 256 + GridRoutes.Wrap(x, map.Size)) * 16;

        int WaveHeight(int offset, int turn)
        {
            int a = waveField[(offset + 257 * turn) & 65535];
            int b = waveField[(offset - 257 * turn + 76) & 65535];
            return (a + b) >> 3;
        }

        internal bool HitStoneHead(Ray ray) => TryPickWorshipSite(ray, out var cell) && cell == map.LandBridgeHead;

        // All objects under one pointer share the same terrain occluder. Independent
        // probes (such as camera or reference queries) can still supply a fresh ray.
        private float GroundDistance(Ray ray) =>
            TryPick(ray, out var ground) ? Vector3.Distance(ray.origin, ground) : float.PositiveInfinity;

        internal bool CanSeeActor(Ray ray, float depth, float? groundDistance = null)
        {
            if (depth <= 0) return false;
            if (scenery.PickDakiniBuilding(ray, depth - .15f, out _) != null) return false;
            if (scenery.TryPickHomeHut(ray, out _, out float wall) && wall < depth - .15f) return false;
            if (scenery.TryPickWorshipSite(ray, out _, out float distance) && distance < depth - .15f) return false;
            if (scenery.TryPickTrainingHut(ray, out _, out distance) && distance < depth - .15f) return false;
            return (groundDistance ?? GroundDistance(ray)) >= depth - .15f;
        }

        internal Vector3 HeadTip(WorshipSite site) => scenery.HeadTip(site);
        internal Material FlameMaterial => scenery.FlameMaterial;
        internal (int x,int z,int scale)[] RoofEmitters(DakiniBuilding site,int model) => scenery.RoofEmitters(site,model);
        internal TrainingHut PickVillageSite(Ray ray,float distance,out bool onStructure,float limit) =>
            scenery.PickVillageSite(ray,Mathf.Min(distance+.05f,limit),out onStructure);
        internal Transform VillageFrame(int index,TrainingHut hut)=>scenery.VillageFrame(index,hut);
        internal bool TryVillageRoof(TrainingHut hut,out Vector3 point) => scenery.TryVillageRoof(hut,out point);

        internal DakiniBuilding PickDakiniBuilding(Ray ray, float groundDistance, out Vector3 roof,bool includeGround) =>
            scenery.PickDakiniBuilding(ray,groundDistance,out roof,includeGround);

        internal bool TryPickHomeHut(Ray ray, float groundDistance, out Vector2Int cell) =>
            scenery.TryPickHomeHut(ray, out cell, out float distance) && distance <= groundDistance;

        internal bool TryPickWorshipSite(Ray ray, out Vector2Int cell, float? groundDistance = null)
        {
            if (!scenery.TryPickWorshipSite(ray, out cell, out float distance)) return false;
            return (groundDistance ?? GroundDistance(ray)) >= distance;
        }

        internal bool TryPickTrainingHut(Ray ray, out Vector2Int cell, float? groundDistance = null)
        {
            if (!scenery.TryPickTrainingHut(ray, out cell, out float distance)) return false;
            return (groundDistance ?? GroundDistance(ray)) >= distance;
        }

        public bool TryPick(Ray ray, out Vector3 location)
        {
            location = default;
            Vector3 origin = ray.origin, direction = ray.direction;
            double enter = 0, limit = 150;
            if (!ClipPickAxis(origin.x, direction.x, focus.x, ref enter, ref limit) ||
                !ClipPickAxis(origin.z, direction.z, focus.y, ref enter, ref limit)) return false;

            double startX = origin.x - (double)TerrainSurface.VertexOffset;
            double startZ = origin.z - (double)TerrainSurface.VertexOffset;
            int x = (int)System.Math.Floor(startX + direction.x * enter);
            int z = (int)System.Math.Floor(startZ + direction.z * enter);
            int stepX = System.Math.Sign(direction.x), stepZ = System.Math.Sign(direction.z);
            double strideX = stepX == 0 ? double.PositiveInfinity : 1.0 / System.Math.Abs(direction.x);
            double strideZ = stepZ == 0 ? double.PositiveInfinity : 1.0 / System.Math.Abs(direction.z);
            double edgeX = stepX == 0 ? strideX : (x + (stepX > 0 ? 1 : 0) - startX) / direction.x;
            double edgeZ = stepZ == 0 ? strideZ : (z + (stepZ > 0 ? 1 : 0) - startZ) / direction.z;

            while (enter <= limit)
            {
                double exit = System.Math.Min(limit, System.Math.Min(edgeX, edgeZ));
                var quad = ReadSurfaceQuad(x, z);
                double u0 = startX - x, v0 = startZ - z;
                float left = x + TerrainSurface.VertexOffset - focus.x, right = x + 1 + TerrainSurface.VertexOffset - focus.x;
                float near = z + TerrainSurface.VertexOffset - focus.y, far = z + 1 + TerrainSurface.VertexOffset - focus.y;
                // The shader bends each vertex in float before the triangle is drawn.
                double a = quad.A - Curvature * (left * left + near * near);
                double b = quad.B - Curvature * (right * right + near * near);
                double c = quad.C - Curvature * (left * left + far * far);
                double d = quad.D - Curvature * (right * right + far * far);
                double slopeX = b - a, slopeZ = c - a, fold = d - c - slopeX;
                double Clearance(double t)
                {
                    double u = u0 + direction.x * t, v = v0 + direction.z * t;
                    // Start on the ABC plane and fold it along the diagonal to reach vertex D.
                    double weight = quad.Cross ? System.Math.Max(0, u + v - 1) : System.Math.Min(u, v);
                    double height=a + slopeX * u + slopeZ * v + fold * weight;
                    if(quad.Centre!=0)height+=quad.Centre*2*System.Math.Min(System.Math.Min(u,1-u),System.Math.Min(v,1-v));
                    return origin.y + direction.y * t - height;
                }

                double from = enter, to = exit;
                double above = Clearance(from);
                // A point taken from a rendered triangle can differ by a few float ulps from
                // the analytic height. Recognize that initial contact even for a ray pointing up.
                if (from == 0 && above <= 0.00001 + 2e-7 * System.Math.Abs(origin.y) &&
                    InsidePickWindow(origin.x, origin.z))
                {
                    location = origin;
                    return true;
                }
                // A grazing ray can cross one triangle and emerge from the next before reaching a cell edge.
                double Break(bool cross)
                {
                    double rate = cross ? (double)direction.x + direction.z : (double)direction.x - direction.z;
                    return rate==0 ? double.PositiveInfinity : (cross ? 1 - u0 - v0 : v0 - u0) / rate;
                }
                double first=Break(quad.Cross);
                double second=quad.Centre==0 ? double.PositiveInfinity:Break(!quad.Cross);
                if(second<first)(first,second)=(second,first);
                for(int split=0;split<2;split++)
                {
                    double diagonal=split==0?first:second;
                    if(diagonal>=to)break;
                    if(diagonal<=from)continue;
                    double middleGap=Clearance(diagonal);
                    if(HitTerrainFace(ray,from,diagonal,above,middleGap,out location))return true;
                    from=diagonal;
                    above=middleGap;
                }
                if (HitTerrainFace(ray, from, to, above, Clearance(to), out location)) return true;
                if (exit >= limit) break;
                if (edgeX <= exit) { x += stepX; edgeX += strideX; }
                if (edgeZ <= exit) { z += stepZ; edgeZ += strideZ; }
                enter = exit;
            }
            return false;
        }

        bool HitTerrainFace(Ray ray, double start, double end, double startGap, double endGap, out Vector3 location)
        {
            location = default;
            // Only the upward face is visible. Entering the window below the terrain is not a surface hit.
            if (startGap < 0 || endGap > 0) return false;
            double t = startGap == 0 ? start : start + (end - start) * startGap / (startGap - endGap);
            if (!InsidePickWindow(ray.origin.x + t * ray.direction.x, ray.origin.z + t * ray.direction.z)) return false;
            location = ray.GetPoint((float)t);
            return true;
        }

        bool InsidePickWindow(double x, double z) =>
            System.Math.Abs(x - focus.x) < 57 && System.Math.Abs(z - focus.y) < 57;

        static bool ClipPickAxis(float origin, float direction, float centre, ref double enter, ref double limit)
        {
            // Chunks wrap by their centres. At some camera positions the last drawn vertex lies
            // just inside the 57-cell picking window.
            double firstChunk = System.Math.Ceiling((centre - WorldMap.Width * .5 - ChunkSize * .5) / ChunkSize);
            double firstVertex = firstChunk * ChunkSize + TerrainSurface.VertexOffset;
            double min = System.Math.Max(firstVertex, centre - 57.0);
            double max = System.Math.Min(firstVertex + WorldMap.Width, centre + 57.0);
            if (direction == 0) return origin >= min && origin <= max && System.Math.Abs((double)origin - centre) < 57;
            double a = (min - origin) / direction, b = (max - origin) / direction;
            enter = System.Math.Max(enter, System.Math.Min(a, b));
            limit = System.Math.Min(limit, System.Math.Max(a, b));
            return enter <= limit;
        }

        void LoadLandscapeTextures(string folder)
        {
            Texture2D Lookup(string property, int width, int height, TextureFormat format)
            {
                var texture = new Texture2D(width, height, format, false, true)
                {
                    name = property, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point
                };
                resources.Add(texture);
                terrain.SetTexture(property, texture);
                return texture;
            }

            waveField = File.ReadAllBytes(Path.Combine(folder, "watdisp.dat"));
            if (waveField.Length != 65536) throw new InvalidDataException("Unexpected landscape file size: watdisp.dat");
            var water = Lookup("_WaterWaves", 256, 256, TextureFormat.R8);
            water.LoadRawTextureData(waveField);
            water.Apply(false, true);

            if (map.LandscapeSet == 'u') { LoadNativeGround(folder, map.LandscapeSet); lavaFolder=folder; }
            terrainCells = Lookup("_TerrainCells", WorldMap.Width, WorldMap.Width, TextureFormat.RGBA32);
            bridgeFootprint = Lookup("_BridgeFootprint", map.Size, map.Size, TextureFormat.R8);
            bridgeFootprint.filterMode = FilterMode.Bilinear;
            planLight = Lookup("_PlanLight", map.Size, map.Size, TextureFormat.R8);
            planLight.filterMode = FilterMode.Bilinear;
            for (int z = 0; z < WorldMap.Width; z++)
            for (int x = 0; x < WorldMap.Width; x++)
                cellColours[z * WorldMap.Width + x] = TerrainCell(x, z);
            UploadCells();
        }

        Color32 TerrainCell(int x, int z)
        {
            int height = map.GetHeight(x, z);
            if (nativeCorners != null) nativeCornerData[z * WorldMap.Width + x] = NativeLightAndSlope(x,z);
            bool touchesLand = height > map.WaterHeight || TerrainSurface.HasGroundNearby(map, x, z);
            int altitude = touchesLand ? Mathf.Min(height + 150, 1022) : 75;
            byte wash = cellColours[z * WorldMap.Width + x].b;
            return new Color32((byte)(altitude & 255), (byte)(altitude >> 8), wash, touchesLand ? (byte)255 : (byte)0);
        }

        internal void RecordBridgeWash(int turn, IReadOnlyList<(int vertex, int altitude)> emissions) =>
            shoreWash.Observe(turn, emissions);

        internal void ClearBridgeWash()
        {
            shoreWash?.Clear();
            if(littoral)
            {
                foreach(var wave in fronts)flowing[wave.i]=false;
                fronts.Clear();
                stillWater=refreshShore=true;
            }
            SetWashTime(-1);
        }

        void SetWashTime(float value)
        {
            if (displayedWashTime == value) return;
            displayedWashTime = value;
            terrain.SetFloat(ShoreWashTime, value);
        }

        void SetWashTag(int index, byte tag)
        {
            cellColours[index].b = tag;
            washTagsDirty = true;
        }

        void UploadCells()
        {
            terrainCells.SetPixels32(cellColours);
            terrainCells.Apply(false, false);
            if (nativeCorners != null)
            {
                nativeCorners.SetPixels32(nativeCornerData);
                nativeCorners.Apply(false,false);
            }
            washTagsDirty = false;
        }

        void UpdateIndices(int chunk, bool firstUpload)
        {
            bool changed = firstUpload;
            int quad = chunk * ChunkSize * ChunkSize;
            int next = 0;
            for (int z = 0; z < ChunkSize; z++)
            for (int x = 0; x < ChunkSize; x++)
            {
                int sample = (z + 1) * HeightStride + x + 1;
                bool cross = TerrainSurface.UsesCrossDiagonal(chunkHeights[sample], chunkHeights[sample + 1],
                    chunkHeights[sample + HeightStride], chunkHeights[sample + HeightStride + 1]);
                int vx=(chunk%Chunks)*ChunkSize+x,vz=(chunk/Chunks)*ChunkSize+z;
                bool pivot=Pivot(vx,vz,cross);
                changed |= cross!=crossDiagonals[quad] || folded[quad]!=pivot;
                folded[quad]=pivot;
                crossDiagonals[quad++] = cross;
                int a = z * VertexStride + x;
                int b = a + VertexStride;
                if(pivot)
                {
                    int m=Corners+z*ChunkSize+x;
                    int l=cross?a+1:a,r=cross?b:b+1;
                    chunkVertices[m]=(chunkVertices[l]+chunkVertices[r])*.5f;
                    chunkNormals[m]=(chunkNormals[l]+chunkNormals[r]).normalized;
                    int j=cross?a:a+1,k=cross?b+1:b;
                    motion[m]=new Vector4((motion[j].x+motion[k].x)*.5f,
                        (motion[j].y+motion[k].y)*.5f,(motion[j].z+motion[k].z)*.5f,reliefStamp);
                    chunkIndices[next++]=a; chunkIndices[next++]=b; chunkIndices[next++]=m;
                    chunkIndices[next++]=b; chunkIndices[next++]=b+1; chunkIndices[next++]=m;
                    chunkIndices[next++]=b+1; chunkIndices[next++]=a+1; chunkIndices[next++]=m;
                    chunkIndices[next++]=a+1; chunkIndices[next++]=a; chunkIndices[next++]=m;
                    continue;
                }
                chunkIndices[next++] = a; chunkIndices[next++] = b; chunkIndices[next++] = cross ? a + 1 : b + 1;
                chunkIndices[next++] = cross ? b : a; chunkIndices[next++] = b + 1; chunkIndices[next++] = a + 1;
            }
            if (changed) chunks[chunk].SetIndices(chunkIndices,0,next,MeshTopology.Triangles,0,false);
        }

        void MarkChanged(int x, int z)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cell = VertexId(x + dx, z + dz);
                if (dirtyCells[cell]) continue;
                dirtyCells[cell] = true;
                dirtyCellIndices[dirtyCellCount++] = cell;
            }
            // Neighboring normals and the duplicate vertices shared by chunks need the same edit.
            // The four-cell interval on either axis touches at most two chunks, even across the seam.
            int left = GridRoutes.Wrap(x - 2, map.Size) / ChunkSize, right = GridRoutes.Wrap(x + 1, map.Size) / ChunkSize;
            int near = GridRoutes.Wrap(z - 2, map.Size) / ChunkSize * Chunks, far = GridRoutes.Wrap(z + 1, map.Size) / ChunkSize * Chunks;
            dirtyChunks[near + left] = dirtyChunks[near + right] = true;
            dirtyChunks[far + left] = dirtyChunks[far + right] = true;
        }

        void LateUpdate()
        {
            if(soil)Regrow();
            if (dirtyCellCount == 0)
            {
                if(littoral)
                {
                    if(stillWater)ReadShore();
                    else if(Residents!=null)AdvanceFoam(Residents.TickNumber);
                }
                if (washTagsDirty) UploadCells();
                if(settling)scenery.Place(focus,this);
                return;
            }
            for (int i = 0; i < dirtyCellCount; i++)
            {
                int index = dirtyCellIndices[i];
                cellColours[index] = TerrainCell(index % WorldMap.Width, index / WorldMap.Width);
                if(littoral)
                {
                    hills[index]=HillVertex(index%map.Size,index/map.Size);
                    TrackCoast(index);
                }
                dirtyCells[index] = false;
            }
            dirtyCellCount = 0;
            if(littoral)UploadHills();
            if(refreshShore)ReadShore();
            else if(littoral && Residents!=null)AdvanceFoam(Residents.TickNumber);
            UploadCells();
            for (int i = 0; i < dirtyChunks.Length; i++)
            {
                if (!dirtyChunks[i]) continue;
                UpdateChunk(i);
                if(soil)sow[i]=true;
                dirtyChunks[i] = false;
            }
            scenery.Place(focus, this);
            timber?.PlaceVisible();
        }

        void UpdateChunk(int i, bool recordOpeningHeights = false, ushort[] initialHeights = null)
        {
            int x0 = i % Chunks * ChunkSize, z0 = i / Chunks * ChunkSize;
            for (int z = 0; z < HeightStride; z++)
            for (int x = 0; x < HeightStride; x++)
                chunkHeights[z * HeightStride + x] = map.GetHeight(x0 + x - 1, z0 + z - 1);

            float highest = 0;
            for (int z = 0; z <= ChunkSize; z++)
            for (int x = 0; x <= ChunkSize; x++)
            {
                int n = z * VertexStride + x;
                int sample = (z + 1) * HeightStride + x + 1;
                float height = chunkHeights[sample] * WorldMap.HeightScale;
                chunkVertices[n] = new Vector3(x + TerrainSurface.VertexOffset, height, z + TerrainSurface.VertexOffset);
                highest = Mathf.Max(highest, height);
                if(relief!=null && !recordOpeningHeights)
                {
                    motion[n]=ReliefAt(x0+x,z0+z);
                    highest=Mathf.Max(highest,motion[n].x);
                }
                chunkNormals[n] = new Vector3(
                    (chunkHeights[sample - 1] - chunkHeights[sample + 1]) * WorldMap.HeightScale,
                    2f, (chunkHeights[sample - HeightStride] - chunkHeights[sample + HeightStride]) * WorldMap.HeightScale).normalized;
            }
            Mesh mesh = chunks[i];
            if(!recordOpeningHeights)UpdateIndices(i,false);
            mesh.SetVertices(chunkVertices,0,Points,MeshUpdateFlags.DontRecalculateBounds);
            mesh.normals = chunkNormals;
            if(relief!=null)mesh.SetUVs(1,motion);
            if (recordOpeningHeights)
            {
                // UV0 retains the opening surface when a spell or a LAN snapshot moves the vertices.
                for (int z = 0; z <= ChunkSize; z++)
                for (int x = 0; x <= ChunkSize; x++)
                {
                    int n = z * VertexStride + x;
                    openingHeights[n].x = initialHeights == null ? chunkVertices[n].y :
                        initialHeights[((z0 + z) % map.Size) * map.Size + (x0 + x) % map.Size] * WorldMap.HeightScale;
                }
                for(int z=0;z<ChunkSize;z++)
                for(int x=0;x<ChunkSize;x++)
                {
                    int a=z*VertexStride+x,b=a+VertexStride;
                    openingHeights[Corners+z*ChunkSize+x]=new Vector2(
                        (openingHeights[a].x+openingHeights[a+1].x+openingHeights[b].x+openingHeights[b+1].x)*.25f,1);
                }
                mesh.uv = openingHeights;
                UpdateIndices(i,true);
            }
            // The furthest wrapped chunk vertex can be 72 cells from the focus on either axis.
            const float maxCurve = 2 * 72 * 72 * Curvature;
            chunks[i].bounds = new Bounds(new Vector3(8 + TerrainSurface.VertexOffset, (highest - maxCurve) / 2,
                8 + TerrainSurface.VertexOffset),
                new Vector3(16.1f, highest + maxCurve + 0.1f, 16.1f));
        }

        void OnDestroy()
        {
            if (map != null) map.HeightChanged -= MarkChanged;
            foreach (Object asset in resources) if (asset) Destroy(asset);
        }
    }
}
