using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class WalkingRouteView : IDisposable
    {
        // A fan through the cell centre follows either diagonal used by the terrain.
        private static readonly Vector2[] Patch =
        {
            Vector2.zero, new(-.31f, -.31f), new(-.31f, .31f), new(.31f, .31f), new(.31f, -.31f)
        };
        private readonly Vector3[] vertices = new Vector3[SimUnit.MaxPreviewSteps * Patch.Length];
        private readonly Vector3[] markUV = new Vector3[SimUnit.MaxPreviewSteps * Patch.Length];
        private readonly int[] indices = new int[SimUnit.MaxPreviewSteps * 12];
        private readonly int[] steps = new int[SimUnit.MaxPreviewSteps];
        private readonly Vector2Int[] cells = new Vector2Int[SimUnit.MaxPreviewSteps];
        private readonly WorldLandscape.SurfaceQuad[] surfaces = new WorldLandscape.SurfaceQuad[SimUnit.MaxPreviewSteps];
        private readonly WorldLandscape landscape;
        private readonly GameObject display;
        private readonly Mesh mesh;
        private readonly Material material;
        private static readonly int Planning = Shader.PropertyToID("_Planning");
        private bool showingPreview;
        private int drawnCount;
        private uint heightRevision;
        private bool pendingSurfaceEdits, hasWaves;
        private Vector2 lastFocus, lastTerrainFocus, lastTravel, lastFacing;
        private float lastFirstOpacity;

        internal WalkingRouteView(WorldLandscape landscape)
        {
            this.landscape = landscape;
            display = new GameObject("Walking route");
            display.transform.SetParent(landscape.transform, false);
            display.SetActive(false);
            mesh = new Mesh { name = "Walking route marks" };
            mesh.MarkDynamic();
            material = new Material(Resources.Load<Shader>("WalkingRoute"));
            display.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = display.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            for (int i = 0; i < SimUnit.MaxPreviewSteps; i++)
            for (int side = 0; side < 4; side++)
            {
                int index = 12 * i + side * 3, centre = Patch.Length * i;
                indices[index] = centre;
                indices[index + 1] = centre + 1 + side;
                indices[index + 2] = centre + 1 + (side + 1) % 4;
            }
        }

        internal void Show(IslandSession game, SimUnit unit, Vector2 displayedPosition) =>
            Draw(game, unit, displayedPosition, false);

        internal void ShowPreview(IslandSession game, SimUnit unit, Vector2 displayedPosition) =>
            Draw(game, unit, displayedPosition, true);

        private void Draw(IslandSession game, SimUnit unit, Vector2 displayedPosition, bool preview)
        {
            int count = preview ? game.PreviewStepCount : unit.PreviewStepCount;
            if (count == 0) { Hide(); return; }

            int size = game.Map.Size;
            bool routeChanged = count != drawnCount;
            if (preview != showingPreview)
            {
                showingPreview = preview;
                material.SetFloat(Planning, preview ? 1f : 0f);
            }
            for (int i = 0; i < count; i++)
            {
                int step = preview ? game.PreviewStep(i) : unit.PreviewStep(i);
                if (routeChanged || steps[i] != step)
                {
                    steps[i] = step;
                    cells[i] = new Vector2Int(step % size, step / size);
                    routeChanged = true;
                }
            }

            Vector2 focus = game.Rig.Focus;
            bool refreshSurfaces = routeChanged || pendingSurfaceEdits || heightRevision != game.Map.HeightRevision;
            if (refreshSurfaces || hasWaves || !focus.Equals(lastFocus) || !landscape.Focus.Equals(lastTerrainFocus))
            {
                UpdateGeometry(count, focus, refreshSurfaces);
                heightRevision = game.Map.HeightRevision;
                // The rendered land/water classification follows height edits in LateUpdate.
                pendingSurfaceEdits = landscape.HasPendingSurfaceEdits;
                lastFocus = focus;
                lastTerrainFocus = landscape.Focus;
            }

            Vector2 travel = StepDirection(displayedPosition, cells[0], size);
            float firstOpacity = preview ? .94f : .94f * Mathf.InverseLerp(.10f, .50f, travel.magnitude);
            Vector2 facing = new(unit.FacingX, unit.FacingZ);
            if (routeChanged || firstOpacity != lastFirstOpacity || !facing.Equals(lastFacing) ||
                (count == 1 && !travel.Equals(lastTravel)))
            {
                UpdateMarks(count, size, travel, facing, firstOpacity);
                lastFirstOpacity = firstOpacity;
                lastTravel = travel;
                lastFacing = facing;
            }
            if (drawnCount != count)
            {
                mesh.SetTriangles(indices, 0, count * 12, 0, false);
                drawnCount = count;
            }
            if (!display.activeSelf) display.SetActive(true);
        }

        private void UpdateGeometry(int count, Vector2 focus, bool refreshSurfaces)
        {
            var bounds = new Bounds();
            hasWaves = false;
            for (int i = 0; i < count; i++)
            {
                Vector2Int cell = cells[i];
                // All five samples are inside this one terrain quad, even across the map seam.
                if (refreshSurfaces || surfaces[i].Animated)
                    surfaces[i] = landscape.ReadSurfaceQuad(cell.x, cell.y);
                hasWaves |= surfaces[i].Animated;
                float cx = WorldMap.Near(cell.x, focus.x), cz = WorldMap.Near(cell.y, focus.y);
                for (int j = 0; j < Patch.Length; j++)
                {
                    Vector2 offset = Patch[j];
                    float x = j == 0 ? cx : WorldMap.Near(cell.x + offset.x, focus.x);
                    float z = j == 0 ? cz : WorldMap.Near(cell.y + offset.y, focus.y);
                    float height = landscape.HeightOnQuad(x, z, surfaces[i]);
                    // Keep the patch together even on the far side of the wrapped world.
                    Vector3 point = new(cx + offset.x, height + .018f, cz + offset.y);
                    int vertex = Patch.Length * i + j;
                    vertices[vertex] = point;
                    if (vertex == 0) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                }
            }
            mesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = bounds;
        }

        private void UpdateMarks(int count, int size, Vector2 travel, Vector2 facing, float firstOpacity)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 forward = travel;
                if (i + 1 < count) forward = StepDirection(cells[i], cells[i + 1], size);
                else if (i > 0) forward = StepDirection(cells[i - 1], cells[i], size);
                if (forward.sqrMagnitude < .0001f) forward = facing;
                forward.Normalize();
                Vector2 right = new(forward.y, -forward.x);
                float opacity = i == 0 ? firstOpacity : .94f - .035f * i;
                for (int j = 0; j < Patch.Length; j++)
                {
                    var offset = Patch[j];
                    markUV[i * Patch.Length + j] = new Vector3(Vector2.Dot(offset, right), Vector2.Dot(offset, forward), opacity);
                }
            }
            mesh.SetUVs(0, markUV);
        }

        private static Vector2 StepDirection(Vector2 from, Vector2 to, int size) =>
            new(GridRoutes.Delta(from.x, to.x, size), GridRoutes.Delta(from.y, to.y, size));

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
