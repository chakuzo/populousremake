using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class FollowerSelectionView : IDisposable
    {
        private static readonly int SelectionCenter = Shader.PropertyToID("_SelectionCenter");
        private static readonly int GroundNormal = Shader.PropertyToID("_SelectionGroundNormal");
        private readonly WorldLandscape landscape;
        private readonly WorldMap map;
        private readonly Material material;
        private readonly GameObject display;
        private readonly Mesh mesh;
        private readonly Vector3[] vertices = new Vector3[13];
        private readonly WorldLandscape.SurfaceQuad[] surface = new WorldLandscape.SurfaceQuad[9];
        private readonly int[] indices = new int[30];
        private Vector2 lastCenter, lastFocus;
        private float lastTorsoY;
        private Bounds patchBounds, renderBounds;
        private Vector2Int lastCell;
        private uint heightRevision;
        private int diagonalMask = -1;
        private bool animated, pendingSurfaceEdits;

        internal FollowerSelectionView(WorldLandscape landscape, WorldMap map)
        {
            this.landscape = landscape;
            this.map = map;
            display = new GameObject("Follower selection");
            display.transform.SetParent(landscape.transform, false);
            display.SetActive(false);
            mesh = new Mesh { name = "Selection terrain patch" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var uv = new Vector2[vertices.Length];
            uv[9] = new(-1,-1); uv[10] = new(1,-1); uv[11] = new(-1,1); uv[12] = new(1,1);
            mesh.uv = uv;
            indices[24] = 9; indices[25] = 11; indices[26] = 12;
            indices[27] = 9; indices[28] = 12; indices[29] = 10;
            material = new Material(Resources.Load<Shader>("FollowerSelection"));
            display.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = display.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private int state;
        private static readonly int Mood=Shader.PropertyToID("_Mood");
        internal void Show(Vector2 position, float torsoWorldY,bool preview=false)
        {
            int requested=IslandHud.Modern?(preview ? 2:1):0;
            if(requested!=state)
            {
                state=requested;
                material.SetFloat(Mood,state);
            }
            Vector2 focus = landscape.Focus;
            Vector2 center = new(WorldMap.Near(position.x, focus.x), WorldMap.Near(position.y, focus.y));
            bool first = diagonalMask < 0;
            bool moved = first || !center.Equals(lastCenter);
            if (moved || torsoWorldY != lastTorsoY)
            {
                material.SetVector(SelectionCenter, new Vector4(center.x, center.y, torsoWorldY, 0));
                lastCenter = center;
                lastTorsoY = torsoWorldY;
            }

            // Two terrain quads in each direction cover a half-cell around any point in this bin.
            Vector2Int cell = Vector2Int.FloorToInt(center);
            bool resample = first || cell != lastCell || heightRevision != map.HeightRevision || pendingSurfaceEdits;
            bool rebuild = resample || animated || !focus.Equals(lastFocus);
            if (rebuild)
            {
                UpdatePatch(cell, resample);
                lastFocus = focus;
                lastCell = cell;
                heightRevision = map.HeightRevision;
                // The landscape refreshes its water classification in LateUpdate after an edit.
                pendingSurfaceEdits = landscape.HasPendingSurfaceEdits;
            }
            if (rebuild || moved)
            {
                // Sample across the footprint to ease the cue as its owner crosses a creased triangle.
                Vector2 p = center - new Vector2(vertices[0].x, vertices[0].z);
                const float span = .30f;
                float dx = SampleHeight(p.x - span, p.y) - SampleHeight(p.x + span, p.y);
                float dz = SampleHeight(p.x, p.y - span) - SampleHeight(p.x, p.y + span);
                material.SetVector(GroundNormal, new Vector3(dx, 2 * span, dz).normalized);
            }
            // The torso quad turns in the shader. Its horizontal reach already fits inside the patch.
            if (rebuild || torsoWorldY + .4f > renderBounds.max.y || torsoWorldY - .4f < renderBounds.min.y)
            {
                renderBounds = patchBounds;
                renderBounds.Encapsulate(new Vector3(center.x, torsoWorldY + .5f, center.y));
                renderBounds.Encapsulate(new Vector3(center.x, torsoWorldY - .5f, center.y));
                mesh.bounds = renderBounds;
            }
            if (!display.activeSelf) display.SetActive(true);
        }

        private float SampleHeight(float x, float z)
        {
            int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
            int i = 3 * iz + ix;
            return TerrainSurface.Interpolate(vertices[i].y, vertices[i+1].y, vertices[i+3].y, vertices[i+4].y,
                x - ix, z - iz, surface[i].Cross);
        }

        private void UpdatePatch(Vector2Int cell, bool resample)
        {
            int diagonals = 0;
            animated = false;
            var bounds = new Bounds();
            for (int z = 0; z < 3; z++)
            for (int x = 0; x < 3; x++)
            {
                int i = 3 * z + x;
                int ix = cell.x + x, iz = cell.y + z;
                if (resample || surface[i].Animated) surface[i] = landscape.ReadSurfaceQuad(ix, iz);
                if (x < 2 && z < 2)
                {
                    animated |= surface[i].Animated;
                    if (surface[i].Cross) diagonals |= 1 << (2 * z + x);
                }
                float vx = ix + TerrainSurface.VertexOffset, vz = iz + TerrainSurface.VertexOffset;
                vertices[i] = new Vector3(vx, landscape.HeightOnQuad(vx, vz, surface[i]) + .012f, vz);
                if (i == 0) bounds = new Bounds(vertices[i], Vector3.zero);
                else bounds.Encapsulate(vertices[i]);
            }
            mesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
            if (diagonals != diagonalMask)
            {
                // Match the terrain mesh on both sides of a ridge, even when a spell flips its diagonal.
                for (int z = 0; z < 2; z++)
                for (int x = 0; x < 2; x++)
                {
                    int q = z * 2 + x, n = q * 6;
                    int a = 3 * z + x, b = a + 3;
                    bool cross = (diagonals & (1 << q)) != 0;
                    indices[n] = a; indices[n + 1] = b; indices[n + 2] = cross ? a + 1 : b + 1;
                    indices[n + 3] = cross ? b : a; indices[n + 4] = b + 1; indices[n + 5] = a + 1;
                }
                mesh.SetTriangles(indices, 0, false);
                diagonalMask = diagonals;
            }
            patchBounds = bounds;
        }

        internal void Hide()
        {
            if (display.activeSelf) display.SetActive(false);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(display);
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
        }
    }
}
