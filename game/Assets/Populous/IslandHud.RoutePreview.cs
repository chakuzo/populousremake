using System;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private static readonly Color32 RouteBlue = new Color32(152, 218, 255, 255);
        private readonly Texture2D routeReticles;

        internal bool TryRoutePreviewMinimap(Vector2 screenPoint, out Vector2Int cell)
        {
            cell = default;
            if (DialogOpen || DraggingMap || renderedMap != game.Map) return false;
            Vector2 point = new Vector2(screenPoint.x, Screen.height - screenPoint.y) / Scale;
            Vector2 offset = ChartOffset(point,MapRect,MapSpan);
            if (offset.sqrMagnitude >= MapSpan * MapSpan * MapRadiusSquared) return false;
            cell = game.MinimapCell(RadarTarget(offset));
            return true;
        }

        private static (int tile, Color32 color, string text) PreviewStyle(RoutePreviewState state) => state switch
        {
            RoutePreviewState.Reachable => (0, RouteBlue, "Route available"),
            RoutePreviewState.Waiting => (1, OrderGold, "Would wait for a route"),
            RoutePreviewState.Water => (2, RallyWater, "Water · Choose dry ground"),
            RoutePreviewState.AlreadyThere => (3, (Color32)Jade, "Already here"),
            _ => (-1, default, null)
        };

        private void DrawRouteReticle(Vector2 point, float size)
        {
            int tile = PreviewStyle(game.PreviewState).tile;
            GUI.DrawTextureWithTexCoords(new Rect(point.x - size / 2, point.y - size / 2, size, size),
                routeReticles, new Rect(tile * .25f, 0, .25f, 1));
        }

        private static Texture2D MakeRouteReticles()
        {
            const int size = 17, columns = 4;
            var texture = new Texture2D(size * columns, size, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size * columns];
            var states = new[] { RoutePreviewState.Reachable, RoutePreviewState.Waiting, RoutePreviewState.Water, RoutePreviewState.AlreadyThere };
            foreach (var state in states)
            {
                var style = PreviewStyle(state);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int dx = x - size / 2, dy = y - size / 2;
                    int index = y * size * columns + style.tile * size + x;
                    if (Stroke(dx, dy, state)) pixels[index] = style.color;
                    else if (Stroke(dx - 1, dy, state) || Stroke(dx + 1, dy, state) ||
                             Stroke(dx, dy - 1, state) || Stroke(dx, dy + 1, state))
                        pixels[index] = (Color32)Dark;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;

            static bool Stroke(int x, int y, RoutePreviewState state)
            {
                int ax = Math.Abs(x), ay = Math.Abs(y);
                if (Math.Max(ax, ay) == 6 && Math.Min(ax, ay) >= 3) return true;
                return state switch
                {
                    RoutePreviewState.Reachable => x >= -4 && x <= -1 && y == -x - 3 ||
                                                   x >= -1 && x <= 4 && y == x - 1,
                    RoutePreviewState.Waiting => ax == 2 && ay <= 3,
                    RoutePreviewState.Water => ax == ay && ax <= 3,
                    RoutePreviewState.AlreadyThere => ax + ay == 3 || ax + ay == 0,
                    _ => false
                };
            }
        }
    }
}
