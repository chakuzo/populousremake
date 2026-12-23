using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private Texture2D maskSheet;
        private int campSource=-1,campOver=-1,campRevision;
        private Vector2 campPress,campPoint;
        private bool campMoved;
        private ShoreRoom campRoom;
        private bool MovingCamp=>campSource>=0 && campMoved;

        private void ClanMask(Vector2 p,float diameter,int clan,bool local=false,bool lit=false)
        {
            if(!Painting)return;
            if(!maskSheet)maskSheet=Resources.Load<Texture2D>("CoastMasks");
            Color ink=Standards[clan];
            if(lit || local)
            {
                Tint(Centre(p,diameter*1.45f),paint.Falloff,Fade(lit?Shine:ink,.78f));
                Tint(Centre(p,diameter+5),paint.Circle,lit?White:Shine);
            }
            if(local)Tint(Centre(p,diameter+7),paint.Disk,Shine);
            Tint(Centre(p,diameter+2),paint.Disk,Obsidian);
            Tint(Centre(p,diameter),paint.Disk,ink);
            Tint(Centre(p,diameter-5),paint.Disk,Color.Lerp(Obsidian,ink,.16f));
            if(maskSheet)GUI.DrawTextureWithTexCoords(Centre(p,diameter*.99f),maskSheet,Cell(clan,4,2,.012f));
        }

        private void FreeCamp(Vector2 p,bool lit)
        {
            Color ink=lit?Shine:Tone(0xbfc8cb);
            if(lit)Tint(Centre(p,52),paint.Falloff,Fade(Shine,.85f));
            Tint(Centre(p,30),paint.Disk,Tone(0x060b12,.84f));
            Tint(Centre(p,28),paint.Edge,ink);
            Box(new Rect(p.x-6,p.y-1,12,2),ink);
            Box(new Rect(p.x-1,p.y-6,2,12),ink);
        }

        private static Vector2 RoomMark(Vector2 center,ShoreMap map,(int x,int z) cell)=>
            center+new Vector2(cell.x-map.Centre,map.Centre-cell.z)*(296f/map.Size);

        // The roster is ordered by fixed locations. Hit-test both views
        // against the same positions, even during a cross-panel drag.
        private int OverCamp(float x,float y,Vector2 p,bool grab)
        {
            var draft=Room.Lobby;
            Vector2 origin=new(x+1098.5f,y+317);
            int target=-1;
            float best=24*24;
            for(int n=0;n<draft.Map.Capacity;n++)
            {
                int camp=draft.CampAtRow(n);
                int id=draft.AtCamp(camp);
                var row=new Rect(x+26,y+181+n*48,796,46);
                if(row.Contains(p))
                {
                    if(!grab)return id;
                    float u=p.x-row.x;
                    var seat=draft.Seats[id];
                    // Leave room for the controller, tribe and team selectors.
                    if(u>=68 && u<247 && Room.IsHost && (seat.Player!=ShorePlayer.Human || Room.Watching && id==0))return -1;
                    if(seat.Active && (u>=247 && u<650 || u>=748))return -1;
                    return id;
                }
                float d=(RoomMark(origin,draft.Map,draft.Map.Camp(camp))-p).sqrMagnitude;
                if(d<best){best=d;target=id;}
            }
            return target;
        }

        private void ClearCampDrag()
        {
            campSource=campOver=-1;
            campMoved=false;
            campRoom=null;
        }

        private void CampInput(float x,float y,bool modal)
        {
            var e=Event.current;
            var draft=Room.Lobby;
            int control=GUIUtility.GetControlID(0x6301c,FocusType.Passive);
            if(modal || draft.Restoring || !GUI.enabled || e.rawType==EventType.MouseLeaveWindow ||
                campSource>=0 && (campRoom!=Room || campRevision!=draft.Revision ||
                    GUIUtility.hotControl!=control || draft.Ready(Room.Local)))
                ClearCampDrag();
            if(campSource<0 && GUIUtility.hotControl==control)GUIUtility.hotControl=0;
            if(modal || draft.Restoring || !GUI.enabled)return;
            if(e.type is EventType.MouseDown or EventType.MouseDrag or EventType.MouseUp)campPoint=e.mousePosition;
            campOver=OverCamp(x,y,campSource>=0 ? campPoint : HudPointer,false);
            if(campSource<0)
            {
                if(e.type!=EventType.MouseDown || e.button!=0 || GUIUtility.hotControl!=0)return;
                int source=OverCamp(x,y,e.mousePosition,true);
                if(source<0)return;
                if(draft.Seats[source].Active ? !draft.CanEdit(Room.Local,source) :
                    !draft.CanPick(Room.Local,Room.Local,ShorePick.Camp,draft.Seats[source].Start))return;
                GUI.FocusControl(null);
                campSource=source;
                campRevision=draft.Revision;
                campRoom=Room;
                campPress=e.mousePosition;
                campMoved=false;
                GUIUtility.hotControl=control;
                e.Use();
                return;
            }
            if(e.type==EventType.MouseDown && e.button==1)
            {
                ClearCampDrag();
                GUIUtility.hotControl=0;
                e.Use();
                return;
            }
            if(e.button!=0 || e.type is not (EventType.MouseDrag or EventType.MouseUp))return;
            campMoved|=(e.mousePosition-campPress).sqrMagnitude>25 && draft.Seats[campSource].Active;
            if(e.type==EventType.MouseUp)
            {
                int end=OverCamp(x,y,e.mousePosition,false);
                int from=campMoved?campSource:Room.Local;
                bool click=end==campSource && !draft.Seats[campSource].Active;
                bool commit=campMoved || click;
                GUIUtility.hotControl=0;
                ClearCampDrag();
                if(commit && end>=0 && draft.CanPick(Room.Local,from,ShorePick.Camp,draft.Seats[end].Start))
                {
                    Room.Pick(from,ShorePick.Camp,draft.Seats[end].Start);
                    game.PlayButton(ButtonNote.On);
                }
                else if(commit && end!=from)game.PlayButton(ButtonNote.Reject);
            }
            e.Use();
        }

        private bool CampHighlight(int i)=>campOver==i && (!MovingCamp ||
            Room.Lobby.CanPick(Room.Local,campSource,ShorePick.Camp,Room.Lobby.Seats[i].Start));

        private void CarryCamp()
        {
            if(!MovingCamp || !Painting)return;
            int clan=Room.Lobby.Seats[campSource].Clan;
            ClanMask(campPoint+new Vector2(0,-29),48,clan,false,true);
        }
    }
}
