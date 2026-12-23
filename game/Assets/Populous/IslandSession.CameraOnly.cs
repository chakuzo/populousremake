using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal bool CameraOnly { get; private set; }

        private bool ReadCameraOnly(Keyboard keys,bool available)
        {
            if(!IslandHud.Modern || IsReferenceRun)return false;
            if(reviewStop>=0)return ReadBuildingTour(keys);
            if(CameraOnly && (hud.DialogOpen || hud.WorldView || hud.QueryActive ||
                keys?.escapeKey.wasPressedThisFrame==true || keys?.f10Key.wasPressedThisFrame==true))
            {
                ShowInterface();
                return true;
            }
            if(!CameraOnly && (!available || keys?.f10Key.wasPressedThisFrame!=true || !Application.isFocused))return false;
            if(!CameraOnly)
            {
                CancelTargeting();
                ReleasePointer();
                UpdateHover(Vector2.zero,false);
                CameraOnly=Rig.KeepForeground=true;
            }
            if(Application.isFocused)
            {
                if(Cursor.visible)Cursor.visible=false;
                if(keys?.pKey.wasPressedThisFrame==true)ToggleSoloPause();
                if(!ArenaView && keys?.spaceKey.isPressed==true && !waitForSpaceRelease &&
                    SelectionCount>0 && SelectedUnit.IsAlive)followingSelected=true;
            }
            return true;
        }

        private void ShowInterface()
        {
            if(!CameraOnly)return;
            CameraOnly=Rig.KeepForeground=false;
            Cursor.visible=true;
            ReleasePointer();
        }
    }
}
