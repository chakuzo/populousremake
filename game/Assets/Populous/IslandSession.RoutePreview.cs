using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private WalkPreview walkPreview;
        private (SimUnit follower, Vector2Int cell, bool world, LanConnection connection)? pendingRouteHover;
        private double showRouteCheckAfter;
        internal bool PreviewingRoute { get; private set; }
        internal bool CheckingRoute => PreviewingRoute && pendingRouteHover.HasValue &&
            Time.unscaledTimeAsDouble > showRouteCheckAfter;
        internal RoutePreviewState PreviewState => PreviewingRoute ? walkPreview.State : RoutePreviewState.None;
        internal int PreviewStepCount => PreviewingRoute ? walkPreview.StepCount : 0;
        internal int PreviewStep(int index) => walkPreview.Step(index);
        internal Vector2Int PreviewDestination => PreviewState != RoutePreviewState.None ?
            new Vector2Int(walkPreview.Destination % Map.Size, walkPreview.Destination / Map.Size) : default;

        private void UpdateRoutePreview(Keyboard keys, Mouse mouse, Vector2 pointer, bool gameplayInput, bool overWorld)
        {
            var previousHover = pendingRouteHover;
            pendingRouteHover = null;
            PreviewingRoute = false;
            if (SelectionCount != 1 || !gameplayInput || !Application.isFocused || keys?.tKey.isPressed != true || mouse == null ||
                keys.shiftKey.isPressed || keys.altKey.isPressed || keys.ctrlKey.isPressed ||
                mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                CameraOwnsPointer || Targeting || PlacingHut || ChoosingRallyPoint ||
                !CanControl(Selected) || (IsNetworkGuest && (!PeerResponsive || pendingGuestMove.HasValue))) return;

            Vector2Int cell;
            if (overWorld)
            {
                if (aimingAtDragon || !HoverCell.HasValue || hoveredFollower.HasValue || hoveredSite.HasValue || hoveredHut != null || hoveringGuard)
                    return;
                cell = HoverCell.Value;
            }
            else if (!hud.TryRoutePreviewMinimap(pointer, out cell)) return;
            if (!Sim.CanPreviewWalk(SelectedUnit)) return;

            double now = Time.unscaledTimeAsDouble;
            walkPreview ??= new WalkPreview(Map);
            walkPreview.Update(Sim, SelectedUnit, cell.x, cell.y, Map.HeightRevision, now, IsNetworkGuest);
            PreviewingRoute = true;
            if (walkPreview.SearchPending)
            {
                pendingRouteHover = (SelectedUnit, cell, overWorld, link);
                if (pendingRouteHover != previousHover) showRouteCheckAfter = now + .20;
            }
        }
    }
}
