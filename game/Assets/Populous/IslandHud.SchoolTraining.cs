using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private bool SchoolPanelBounds(DwellingSite site,out Rect box)
        {
            box=default;
            var pupil=site.Construction.Trainee;
            if (site.Tribe!=game.Sim.Viewer || pupil==null || pupil.WorkActionTurn>=game.Sim.TickNumber ||
                site==game.InspectedSettlement || site==game.PointedBuildingInfo || site==heldStatusSite || !game.TrySettlementRoof(site,out var roof)) return false;
            float scale=Scale;
            float x=Mathf.Round(roof.x)-24, y=Mathf.Round(Screen.height-roof.y)-74;
            if (x<InfernoWidth*scale || x+48>Screen.width || y<0 || y+74>Screen.height) return false;
            box=new Rect(x/scale,y/scale,48/scale,40/scale);
            return true;
        }

        private bool SchoolPanelContains(Vector2 point)
        {
            if (DialogOpen || WorldView) return false;
            foreach (var site in game.Sim.Dwellings)
                if (SchoolPanelBounds(site,out var box) && box.Contains(point)) return true;
            return false;
        }

        private static int OccupantTile(UnitRole role) => role switch
        {
            UnitRole.Warrior=>76, UnitRole.Preacher=>77, UnitRole.Spy=>78,
            UnitRole.Firewarrior=>79, UnitRole.Shaman=>80, _=>75
        };

        private static void DrawInfoFrame(Rect area,float p)
        {
            Fill(area,new Color32(134,46,27,255));
            Fill(new Rect(area.x,area.y,area.width-p,area.height-p),new Color32(223,151,115,255));
            Fill(Inset(area,p),new Color32(191,111,23,255));
        }

        private static void DrawInfoGauge(Rect area,float fraction,Color32 color,float p)
        {
            DrawInfoFrame(area,p);
            int width=Mathf.RoundToInt(area.width/p)-2;
            void Band(float start,float length,Color32 paint) =>
                Fill(new Rect(area.x+(1+start)*p,area.y+p,length*p,3*p),paint);
            int first=width*14/46,second=width*15/46;
            Band(0,first,new Color32(251,215,95,255));
            Band(first,second,new Color32(219,179,63,255));
            Band(first+second,width*3/46,new Color32(191,147,39,255));
            Band(0,Mathf.FloorToInt(width*Mathf.Clamp01(fraction)),color);
        }

        private void DrawInfoTether(Rect box,float p)
        {
            var tail=game.Art.PanelTile(52);
            if (!tail) return;
            var tint=GUI.color;
            GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*.65f);
            GUI.DrawTexture(new Rect(box.center.x-8*p,box.yMax,16*p,34*p),tail);
            GUI.color=tint;
        }

        private void DrawSchoolTraining()
        {
            foreach (var site in game.Sim.Dwellings)
            {
                if (!SchoolPanelBounds(site,out var box)) continue;
                var pupil=site.Construction.Trainee;
                float p=1/Scale;
                Rect Part(float x,float y,float w,float h) => new Rect(box.x+x*p,box.y+y*p,w*p,h*p);
                DrawInfoTether(box,p);
                DrawInfoGauge(Part(0,0,48,6),(float)site.Construction.TrainingMana/site.TrainingCost,new Color32(103,111,223,255),p);
                DrawInfoGauge(Part(0,6,48,6),site.Walls==null ? 1 : (float)site.Walls.Durability/site.Walls.MaxDurability,new Color32(47,171,99,255),p);
                var person=Part(0,12,21,28);
                var action=Part(21,12,27,28);
                DrawInfoFrame(person,p);
                DrawInfoFrame(action,p);
                var portrait=game.Art.PanelTile(OccupantTile(pupil.Role));
                if (portrait) GUI.DrawTexture(Part(1,13,portrait.width,portrait.height),portrait);
                bool hover=action.Contains(Event.current.mousePosition);
                var dismantle=game.Art.PanelTile(hover ? (GUIUtility.hotControl!=0 ? 51 : 50) : 49);
                if (dismantle) GUI.DrawTexture(Part(24,15,23,23),dismantle);
                if (hover) controlTip="Dismantle building";
                if (person.Contains(Event.current.mousePosition)) controlTip=pupil.Role.ToString();
                if (!QueryHit(person,PersonArticle(pupil.Role)) && GUI.Button(person,GUIContent.none,GUIStyle.none))
                    game.SelectSettlementPeople(site,pupil,false,false);
                if (!QueryActive && RightPressed(person)) game.ReleaseFromSeat(pupil);
                if (!QueryHit(action,BuildingArticle(site.Model)) && GUI.Button(action,GUIContent.none,GUIStyle.none))
                    game.ToggleSettlementDismantling(site);
            }
        }
    }
}
