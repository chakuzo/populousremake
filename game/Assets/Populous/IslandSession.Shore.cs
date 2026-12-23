using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private Vector2Int? turnedPlot, suggestedSlipway;
        private int suggestedDirection;
        internal bool SurveyingShore => IslandHud.Modern && PlacingHut && SettlementModel==13 && Sim.IsFourTribeMatch;
        internal Vector2Int? Slipway => SurveyingShore ? suggestedSlipway : null;

        // Rotate in place. Keep the player's manual bearing until the
        // pointer leaves the plot. Never move a plan to a different cell.
        private void FaceShore(Vector2Int cell)
        {
            if(!SurveyingShore || cell==turnedPlot)return;
            turnedPlot=null;
            if(FindSlipwayBearing(cell,out int facing))hutOrientation=facing;
        }

        private bool FindSlipwayBearing(Vector2Int cell,out int facing)
        {
            for(int i=0;i<4;i++)
            {
                facing=(hutOrientation+i)&3;
                if(Sim.AssessSettlementPlan(Sim.Viewer,13,cell.x,cell.y,facing).BlockedCells==0)return true;
            }
            facing=0;
            return false;
        }

        // Run only when choosing a plan or requesting a site. Discard the
        // interior and open sea before testing territory and all four faces.
        private void LocateShore(Vector2Int centre)
        {
            suggestedSlipway=null;
            int size=Map.Size,best=int.MaxValue;
            for(int r=0;r<=size/2 && r*r<=best;r++)
            for(int dz=-r;dz<=r;dz++)
            for(int dx=-r;dx<=r;dx++)
            {
                if(Mathf.Abs(dx)!=r && Mathf.Abs(dz)!=r)continue;
                int distance=dx*dx+dz*dz;
                if(distance>=best)continue;
                int x=GridRoutes.Wrap(centre.x+dx,size),z=GridRoutes.Wrap(centre.y+dz,size);
                if(!TrainingHutPlacement.NearBeach(Map,x,z))continue;
                var candidate=new Vector2Int(x,z);
                if(!FindSlipwayBearing(candidate,out int facing))continue;
                suggestedSlipway=candidate;
                suggestedDirection=facing;
                best=distance;
            }
        }

        internal void FocusSlipway()
        {
            if(!SurveyingShore)return;
            LocateShore(MinimapCell(Rig.Focus));
            if(suggestedSlipway is not Vector2Int cell)
            {
                Message("No free shore. Extend the village toward a low beach.",showInWorld:true);
                return;
            }
            turnedPlot=null;
            hutOrientation=suggestedDirection;
            StopCameraFollow();
            Rig.VisitLocation(cell);
        }
    }

    internal sealed partial class IslandHud
    {
        private void DrawShoreGuide()
        {
            if(!game.SurveyingShore)return;
            var key=Rail(7,645,184,58);
            if(CoastKey(key,"Find shore    [Tab]"))game.FocusSlipway();
            Tip(key,"Find shore","Visit a low beach inside your territory.","The slipway turns to face the water. Space rotates it.");
            if(!Painting || game.Slipway is not Vector2Int spot || game.HoveredHutPlacement?.BlockedCells==0)return;
            var ground=game.WorldPoint(spot.x,spot.y);
            var screen=game.Rig.Camera.WorldToScreenPoint(ground);
            if(screen.z<=0)return;
            Vector2 point=GuiPixel(screen,Scale);
            if(point.x<RailEdge+52 || point.x>Screen.width/Scale-50 ||
                point.y<75 || point.y>Screen.height/Scale-50)return;
            CoastArt.Seal(Centre(point+Vector2.down,31),61,Obsidian);
            CoastArt.Seal(Centre(point,30),61,Bone);
            var label=new Rect(point.x-49,point.y-46,98,23);
            AmberBorder(label);
            paint.Label(label,"Boat site",13,Bone);
        }
    }
}
