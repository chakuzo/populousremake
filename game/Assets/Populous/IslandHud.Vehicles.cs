using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private bool VehiclePanelBounds(out SimBoat vessel,out Rect box)
        {
            vessel=game.InspectedBoat;
            box=default;
            if (vessel==null || DialogOpen || WorldView || !game.TryVesselAnchor(vessel,out var anchor)) return false;
            float scale=Scale, left=InfernoWidth*scale;
            if (anchor.x<left || anchor.x>Screen.width || anchor.y<0 || anchor.y>Screen.height) return false;
            int width=vessel.Capacity*21+27;
            float x=Mathf.Clamp(Mathf.Round(anchor.x-width*.5f),left,Screen.width-width);
            float y=Mathf.Max(0,Mathf.Round(Screen.height-anchor.y)-68);
            box=new Rect(x/scale,y/scale,width/scale,34/scale);
            return true;
        }

        internal bool VehiclePanelContains(Vector2 screenPoint)
        {
            if (Modern || !VehiclePanelBounds(out _,out var box)) return false;
            return box.Contains(new Vector2(screenPoint.x,Screen.height-screenPoint.y)/Scale);
        }

        private void DrawVehiclePanel()
        {
            if (!VehiclePanelBounds(out var vessel,out var box)) return;
            float p=1/Scale;
            DrawInfoTether(box,p);
            DrawInfoGauge(new Rect(box.x,box.y,box.width,6*p),vessel.Life/5000f,new Color32(47,171,99,255),p);
            float top=box.y+6*p;
            int occupant=0;
            for (int i=0;i<vessel.Capacity;i++)
            {
                var cell=new Rect(box.x+i*21*p,top,21*p,28*p);
                DrawInfoFrame(cell,p);
                if (occupant>=vessel.Passengers.Count || vessel.Passengers[occupant].VehicleSeat!=i) continue;
                var person=vessel.Passengers[occupant++];
                var icon=game.Art.PanelTile(OccupantTile(person.Role));
                if (icon) GUI.DrawTexture(new Rect(cell.x+p,cell.y+p,icon.width*p,icon.height*p),icon);
                if (cell.Contains(Event.current.mousePosition)) controlTip=person.Role.ToString();
                if (!QueryHit(cell,PersonArticle(person.Role)) && GUI.Button(cell,GUIContent.none,GUIStyle.none))
                    game.SelectPassenger(person);
                if (!QueryActive && RightPressed(cell)) game.ReleaseFromSeat(person);
            }
            var action=new Rect(box.xMax-27*p,top,27*p,28*p);
            DrawInfoFrame(action,p);
            bool ready=game.Sim.CanReleaseCrew(vessel);
            bool hover=action.Contains(Event.current.mousePosition);
            var exit=game.Art.PanelTile(ready && hover ? (GUIUtility.hotControl!=0 ? 62 : 61) : 60);
            var previous=GUI.color;
            if (!ready) GUI.color=new Color(previous.r,previous.g,previous.b,previous.a*.5f);
            if (exit) GUI.DrawTexture(new Rect(action.x+3*p,action.y+3*p,23*p,23*p),exit);
            GUI.color=previous;
            if (hover) controlTip="Disembark";
            int article=vessel.IsBalloon ? 11 : 10;
            if (!QueryHit(action,article) && ready && GUI.Button(action,GUIContent.none,GUIStyle.none))
                game.Sim.Orders.OrderReleaseCrew(vessel,true);
        }
    }

    public sealed partial class IslandSession
    {
        internal bool TryVesselAnchor(SimBoat vessel,out Vector3 screen)
        {
            screen=default;
            if (!landscape.TryVesselAnchor(vessel,out var world)) return false;
            screen=Rig.Camera.WorldToScreenPoint(world);
            return screen.z>0;
        }
    }
}
