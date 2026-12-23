using System;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private enum ShoreChoice { None, Control, Team, Clan, Fill, Watch, Rate, Terrain, Size, Capacity }
        private ShoreChoice shoreChoices;
        private int shoreRow,choiceRevision;
        private Rect shoreButton;
        private static readonly string[] seating={"Closed","Open seat","Human","Easy AI","Medium AI","Hard AI","Brutal AI"};
        private static readonly string[] layouts={"Free-for-all","2 teams","3 teams","4 teams"};

        private void RoomHeading(Rect r,string title)
        {
            paint.Label(r,title,14,Shine,TextAnchor.MiddleLeft);
        }
        private void ShoreSelector(Rect r,string label,ShoreChoice choice,int seat=-1,bool enabled=true)
        {
            bool hover=enabled && Hot(r);
            if(enabled)
            {
                Box(r,hover?Tone(0x243746):Tone(0x080f19,.86f));
                Rim(r,hover || shoreChoices==choice && shoreRow==seat ? Shine : Tone(0x66573e));
                var arrow=r.center;
                arrow.x=r.xMax-17;
                Line(arrow+new Vector2(-4,-2),arrow+new Vector2(0,2),Shine,1.7f);
                Line(arrow+new Vector2(0,2),arrow+new Vector2(4,-2),Shine,1.7f);
            }
            bool clan=choice==ShoreChoice.Clan;
            float inset=clan?34:10;
            Color colour=enabled?White:Silver;
            if(clan)
            {
                Color ink=Standards[Room.Lobby.Seats[seat].Clan];
                paint.Jewel(new Vector2(r.x+17,r.center.y),18,ink);
                colour=Color.Lerp(ink,White,.36f);
            }
            paint.Label(new Rect(r.x+inset,r.y,r.width-inset-(enabled?24:2),r.height),label,17,
                hover?Shine:colour,TextAnchor.MiddleLeft);
            if(enabled && Click(r))
            {
                shoreChoices=choice;
                choiceRevision=Room.Lobby.Revision;
                shoreRow=seat;
                shoreButton=r;
                GUI.FocusControl(null);
            }
        }

        private void DrawShoreChoices(float screenHeight)
        {
            if(shoreChoices==ShoreChoice.None)return;
            bool player=shoreChoices==ShoreChoice.Control;
            int count=shoreChoices switch
            {
                ShoreChoice.Team=>9, ShoreChoice.Clan=>ShoreRules.Seats,
                ShoreChoice.Terrain=>ShoreMap.LayoutCount, ShoreChoice.Size=>ShoreMap.ScaleCount, ShoreChoice.Capacity=>3,
                ShoreChoice.Rate=>3, ShoreChoice.Fill or ShoreChoice.Watch=>seating.Length-(int)ShorePlayer.Easy,
                _=>seating.Length-(Room.Online?1:2)
            };
            float height=36*count+14,width=Math.Max(shoreButton.width,shoreChoices==ShoreChoice.Clan?242:152);
            float y=shoreButton.yMax+2;
            if(y+height>screenHeight-8)y=shoreButton.y-height-2;
            var list=new Rect(shoreButton.xMax-width,y,width,height);
            Box(In(list,-3),Obsidian);
            Box(list,Tone(0x17242f));
            Rim(list,Gilt,1.4f);
            if(Event.current.type==EventType.MouseDown && !list.Contains(Event.current.mousePosition))
            {
                Event.current.Use();shoreChoices=ShoreChoice.None;return;
            }
            for(int j=0;j<count;j++)
            {
                var slot=new Rect(list.x+5,y+7+j*36,width-10,36);
                int id=player ? j==0?0:Room.Online&&j==1?1:j+(Room.Online?1:2) : j;
                string word=shoreChoices switch
                {
                    ShoreChoice.Control=>seating[id],
                    ShoreChoice.Team=>ShoreLobby.TeamName(id),
                    ShoreChoice.Clan=>ShoreRules.Colour(id),
                    ShoreChoice.Rate=>ShoreLobby.SpeedName(id),
                    ShoreChoice.Terrain=>ShoreMap.Title((ShoreLayout)id),
                    ShoreChoice.Size=>Room.Lobby.Map.With(scale:(ShoreScale)id).SizeName,
                    ShoreChoice.Capacity=>(4+2*id)+" camps",
                    _=>seating[(int)ShorePlayer.Easy+j]
                };
                bool clan=shoreChoices==ShoreChoice.Clan;
                bool enabled=clan ? Room.Lobby.CanPick(Room.Local,shoreRow,ShorePick.Clan,id) :
                    shoreChoices!=ShoreChoice.Capacity || Room.Lobby.CanFit(4+2*id);
                bool hover=enabled && Hot(slot);
                if(hover)Box(slot,Fade(Gilt,.34f));
                if(clan)
                {
                    var owner=Room.Lobby.Seats[Room.Lobby.UsingClan(id)];
                    bool chosen=Room.Lobby.Seats[shoreRow].Clan==id;
                    if(chosen)Box(slot,Fade(Standards[id],.13f));
                    ClanMask(new Vector2(slot.x+20,slot.center.y),30,id);
                    paint.Label(new Rect(slot.x+44,slot.y,120,36),word,17,
                        enabled || chosen ? Color.Lerp(Standards[id],White,.32f) : Ash,TextAnchor.MiddleLeft);
                    string note=chosen?"Selected":!owner.Active?"":owner.Computer?"Swap":"Taken";
                    paint.Label(new Rect(slot.xMax-86,slot.y,75,36),note,14,chosen?Shine:enabled?Silver:Ash,TextAnchor.MiddleRight);
                }
                else paint.Label(new Rect(slot.x+12,slot.y,width-26,36),word,17,hover?Shine:enabled?White:Ash,TextAnchor.MiddleLeft);
                if(!Click(slot,enabled || clan && Room.Lobby.Seats[shoreRow].Clan==id))continue;
                switch(shoreChoices)
                {
                    case ShoreChoice.Control: Room.SetSlot(shoreRow,(ShorePlayer)id);break;
                    case ShoreChoice.Team: Room.Pick(shoreRow,ShorePick.Team,id);break;
                    case ShoreChoice.Clan: Room.Pick(shoreRow,ShorePick.Clan,id);break;
                    case ShoreChoice.Watch: Room.SetSoloControl((ShorePlayer)((int)ShorePlayer.Easy+j));break;
                    case ShoreChoice.Fill: Room.Fill((ShorePlayer)((int)ShorePlayer.Easy+j));break;
                    case ShoreChoice.Rate: Room.SetSpeed(id);break;
                    case ShoreChoice.Terrain: Room.SetMap(Room.Lobby.Map.With(layout:(ShoreLayout)id));break;
                    case ShoreChoice.Size: Room.SetMap(Room.Lobby.Map.With(scale:(ShoreScale)id));break;
                    case ShoreChoice.Capacity: Room.SetMap(Room.Lobby.Map.With(capacity:4+2*id));break;
                }
                shoreChoices=ShoreChoice.None;
                return;
            }
        }

        private void DrawRoom(float w,float h)
        {
            var table=Room;
            var draft=table.Lobby;
            float x=w*.5f-665,y=h*.5f-376;
            bool host=table.IsHost,lan=table.Online;
            if(shoreChoices!=ShoreChoice.None && choiceRevision!=draft.Revision)shoreChoices=ShoreChoice.None;
            bool modal=shoreChoices!=ShoreChoice.None || shoreConfirm!=ShoreConfirm.None;
            CampInput(x,y,modal);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && !modal;
            Box(new Rect(0,0,w,h),Tone(0x040c17,.67f));
            paint.Emblem(new Rect(x+3,y+2,71,66));
            paint.Label(new Rect(x+87,y-1,280,68),draft.Restoring?"Saved match":"Match setup",39,Shine,TextAnchor.MiddleLeft,true);
            int taken=0;
            foreach(var seat in draft.Seats)if(seat.Active)taken++;
            string summary=lan?(host?"LAN host":"LAN game")+(Room.Private?"  ·  Key":""):table.Watching?"Spectating":"Solo skirmish";
            paint.Label(new Rect(x+372,y+14,344,42),summary+"    ·    "+taken+" of "+draft.Map.Capacity+" tribes",18,Silver,TextAnchor.MiddleLeft);
            if(lan)
            {
                paint.Label(new Rect(x+602,y+14,410,42),table.Address,19,White,TextAnchor.MiddleRight);
                if(SunKey(new Rect(x+1026,y+13,139,43),copiedUntil>Time.unscaledTime?"Copied":"Copy address",false,true,16))
                    CopyRoomAddress();
            }
            if(!lan && !draft.Restoring && SunKey(new Rect(x+956,y+13,208,43),
                table.Watching?"Play my tribe":"Watch AI match",table.Watching,true,17))
                table.SetSoloControl(table.Watching?ShorePlayer.Human:ShorePlayer.Brutal);
            if(SunKey(new Rect(x+1179,y+13,148,43),lan?"Leave room":"Back",false,true,17))HarbourBack();
            paint.Plaque(new Rect(x,y+76,848,674),28,true);
            paint.Plaque(new Rect(x+867,y+76,463,674),28,true);
            float left=x+26;
            if(draft.Restoring)
            {
                paint.Label(new Rect(left,y+100,790,43),"Resume at "+ClockTime(draft.ResumeTurn)+
                    "     ·     Teams locked     ·     Computers cover absent players after resume.",17,Shine,TextAnchor.MiddleLeft);
            }
            else if(host)
            {
                for(int i=0;i<4;i++)
                    if(SunKey(new Rect(left+i*143,y+101,134,40),layouts[i],false,true,16))
                        table.Arrange(i==0?0:i+1);
                ShoreSelector(new Rect(x+615,y+101,202,40),"Fill empty seats",ShoreChoice.Fill);
            }
            else
            {
                paint.Label(new Rect(left,y+100,780,43),"Choose your tribe and team, then drag your mask onto a camp and ready up.",
                    17,White,TextAnchor.MiddleLeft);
            }
            RoomHeading(new Rect(left+12,y+148,230,33),"PLAYER");
            RoomHeading(new Rect(left+274,y+148,180,33),"TRIBE");
            RoomHeading(new Rect(left+498,y+148,134,33),"TEAM");
            paint.Label(new Rect(left+656,y+148,138,33),"STATUS",14,Shine);
            for(int i=0;i<draft.Map.Capacity;i++)DrawShoreSeat(i,left,y+181+i*48);
            if (draft.Map.Capacity<8)
            {
                float gap=y+181+draft.Map.Capacity*48;
                paint.Label(new Rect(left+12,gap+15,770,31),draft.Map.Name+"    ·    "+draft.Map.Size+
                    " × "+draft.Map.Size+"    ·    "+draft.Map.Capacity+" camps",19,Shine,TextAnchor.MiddleLeft);
                paint.Label(new Rect(left+12,gap+49,770,29),draft.Restoring?"Camp positions were saved with the match.":
                    !host?"The host can change the number of camps.":lan?"Choose Open seat to let another player join.":
                    "Change Camps above the map to make room for more opponents.",
                    17,Silver,TextAnchor.MiddleLeft);
            }
            Tint(new Rect(left,y+570,795,5),paint.Glint,Gilt);
            if(lan)
            {
                DrawRoomChat(new Rect(left+2,y+581,790,141));
                if(table.ListingUnavailable)
                    paint.Label(new Rect(x+732,y+56,430,24),"LAN listing unavailable. Share the address.",15,Shine,TextAnchor.MiddleRight);
            }
            else
            {
                paint.Label(new Rect(left+10,y+586,770,36),"Defeat the rival tribes",23,Shine,TextAnchor.MiddleLeft,true);
                paint.Label(new Rect(left+10,y+629,770,58),draft.Map.Totems?
                    "Build a village and train an army. Send three to six followers to worship at a totem for one cast of Death Angel or Volcano.":
                    "Build a village and train an army. With totems off, no tribe can cast Death Angel or Volcano.",
                    18,White,TextAnchor.UpperLeft,false,true,true);
                paint.Label(new Rect(left+10,y+686,770,30),table.Watching?
                    "Pick the computer for each camp. Click any mask during play to visit that tribe.":
                    "Choose the same team to play as allies. Leave teams set to None for a free-for-all.",16,Silver,TextAnchor.MiddleLeft);
            }
            DrawRoomMap(x+867,y);
            string blocker=UnappliedSeed?"Apply a map seed between 1 and 999999.":draft.Blocker();
            bool ready=draft.Ready(table.Local);
            string detail=host?blocker??(draft.Restoring?"Starts paused so everyone can catch up.":draft.Map.Hint):
                ready?"Waiting for the host to start.":"Ready up when you like the setup.";
            paint.Label(new Rect(x+887,y+602,423,45),detail,16,blocker==null||!host?Silver:Shine,TextAnchor.MiddleCenter,false,true,true);
            if(SunEntry(x+1098,y+665,host?draft.Restoring?"Restore match":table.Watching?"Watch match":"Start match":ready?"Not ready":"Ready",true,!host || blocker==null))
            {
                if(host)table.Start();
                else table.Ready(!ready);
                GUI.FocusControl(null);
                shoreText="";
            }
            GUI.enabled=enabled;
            if(modal && shoreChoices!=ShoreChoice.None)DrawShoreChoices(h);
            CarryCamp();
        }

        private void DrawShoreSeat(int rowNumber,float x,float y)
        {
            var draft=Room.Lobby;
            int i=draft.AtCamp(draft.CampAtRow(rowNumber));
            var seat=draft.Seats[i];
            bool local=Room.Local==i,human=seat.Player==ShorePlayer.Human,host=Room.IsHost;
            bool canChange=draft.CanEdit(Room.Local,i);
            bool over=CampHighlight(i);
            var row=new Rect(x,y,796,46);
            Color ink=Standards[seat.Clan];
            Box(row,local?Fade(ink,.17f):rowNumber%2==0?Tone(0x050b14,.5f):Tone(0x193242,.24f));
            if(over)
            {
                Box(row,Fade(Shine,MovingCamp?.18f:.055f));
                Rim(row,Fade(Shine,MovingCamp?.85f:.34f));
            }
            else if(local)Rim(row,Fade(ink,.65f));
            var dot=new Vector2(x+40,y+23);
            if(seat.Active)
            {
                if(canChange)
                    for(int d=0;d<6;d++)
                        Box(new Rect(x+6+d%2*4,y+17+d/2*5,2,2),over?Shine:Silver);
                ClanMask(dot,38,seat.Clan,local,over);
            }
            else FreeCamp(dot,over);
            bool watching=Room.Watching && i==0;
            if(watching)
                ShoreSelector(new Rect(x+70,y+5,169,36),seating[(int)draft.SoloControl],ShoreChoice.Watch,i);
            else if(human)
            {
                float size=Mathf.Clamp(18*173/Mathf.Max(1,paint.Measure(seat.Name,18)),12,18);
                paint.Label(new Rect(x+73,y,174,46),seat.Name,size,local?Shine:White,TextAnchor.MiddleLeft);
            }
            else
            {
                string caption=!Room.Online && !draft.Restoring && !seat.Active?"Add computer":seating[(int)seat.Player];
                ShoreSelector(new Rect(x+70,y+5,169,36),caption,ShoreChoice.Control,i,host && !draft.Restoring);
            }
            if(!seat.Active)
            {
                bool free=draft.CanPick(Room.Local,Room.Local,ShorePick.Camp,seat.Start);
                string hint=over && free ? MovingCamp?"Move here":"Take this camp" :
                    seat.Player==ShorePlayer.Open?"Open for LAN":"";
                paint.Label(new Rect(x+275,y,320,46),hint,16,over?Shine:Silver,TextAnchor.MiddleLeft);
                return;
            }
            ShoreSelector(new Rect(x+264,y+5,195,36),ShoreRules.Colour(seat.Clan),ShoreChoice.Clan,i,canChange);
            ShoreSelector(new Rect(x+488,y+5,146,36),ShoreLobby.TeamName(seat.Team),ShoreChoice.Team,i,canChange);
            bool remove=host && human && i>0 && (!draft.Restoring || draft.Present(i));
            string label=watching || !human?"Computer":!Room.Online?"You":!draft.Present(i)?"Away":local && i==0?"You  ·  Host":
                i==0?"Host":draft.Ready(i)?"Ready":local?"You":"Choosing";
            paint.Label(new Rect(x+656,y,remove?96:138,46),label,15,
                local?Shine:label=="Ready"?Color.Lerp(Life,White,.28f):Silver);
            if(remove && SunKey(new Rect(x+752,y+6,35,34),"×",false,true,20))
            {
                removeSeat=i;
                shoreConfirm=ShoreConfirm.Remove;
            }
        }
        private void CopyRoomAddress()
        {
            GUIUtility.systemCopyBuffer=Room.Address;
            copiedUntil=Time.unscaledTime+1.6f;
        }
    }
}
