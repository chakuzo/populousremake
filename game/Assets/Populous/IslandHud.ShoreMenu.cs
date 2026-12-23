using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private enum ShoreConfirm { None, Remove, Surrender, Close, Leave, Reset, Restart }
        private ShoreConfirm shoreConfirm;
        private int removeSeat;
        private bool pausedOffline;
        private void DrawShoreConfirm(float width,float height)
        {
            float x=width*.5f,y=height*.5f;
            Box(new Rect(0,0,width,height),Tone(0x030b13,.72f));
            var (title,detail,button)=shoreConfirm switch
            {
                ShoreConfirm.Remove=>("Remove player?",Room.Lobby.Seats[removeSeat].Name+" will lose their seat.","Remove"),
                ShoreConfirm.Surrender=>("Surrender?","Your tribe will fall. You can stay to watch the match.","Surrender"),
                ShoreConfirm.Close=>("Close this room?","Everyone in the room will be disconnected.","Close room"),
                ShoreConfirm.Restart=>Room.Rules.Training?
                    ("Restart training?","All camps and spell charges will be reset.","Restart"):
                    ("Restart match?","Same map and teams. Unsaved progress will be lost.","Restart"),
                ShoreConfirm.Reset=>("Return to the lobby?","This ends the current match for everyone.","End match"),
                _=>("Leave the match?",Room.Online?"The computer will take over your tribe.":"Progress in this match will be lost.","Leave")
            };
            var r=SunWindow(x,y,560,228,title,detail);
            if(SunKey(new Rect(r.x+30,r.y+143,241,48),"Cancel",true,true,18))
                shoreConfirm=ShoreConfirm.None;
            else if(SunKey(new Rect(r.x+289,r.y+143,241,48),button,false,true,18))
            {
                var confirmed=shoreConfirm;
                shoreConfirm=ShoreConfirm.None;
                if(confirmed==ShoreConfirm.Remove)Room.Eject(removeSeat);
                else if(confirmed==ShoreConfirm.Surrender)
                {
                    CloseSystemMenu(true);
                    Room.Resign();
                }
                else if(confirmed==ShoreConfirm.Reset)game.ReturnToLobby();
                else if(confirmed==ShoreConfirm.Restart)game.RestartSkirmish();
                else game.ReturnToTitle();
            }
        }

        private void DrawShoreMenu(float x,float y,float w,float h)
        {
            if(savingShores){DrawShoreBook(x,y);return;}
            bool host=Room.IsHost,ended=game.Sim.SkirmishEnded,lan=Room.Online;
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && shoreConfirm==ShoreConfirm.None;
            float top=y-343;
            DrawMast(x,top,MatchKind+"    ·    "+(ended?"Match over":Room.Paused?"Paused":ClockTime(Room.Turn)));
            float row=top+211;
            bool Entry(string label,bool on=false,bool active=true)
            {
                bool hit=SunEntry(x,row,label,on,active);
                row+=on?66:53;
                return hit;
            }
            if(Entry(ended?"View island":"Return to match",true))CloseSystemMenu(true);
            if(!ended && host)
            {
                if(lan && SunKey(new Rect(x-182,row,160,40),Room.Paused?"Resume":"Pause",Room.Paused,true,17))
                    Room.TogglePause();
                if(SunKey(new Rect(x+(lan?-12:-182),row,lan?195:365,40),"Speed   ·   "+ShoreLobby.SpeedName(Room.Lobby.Speed),false,true,17))
                    Room.SetSpeed((Room.Lobby.Speed+1)%3);
                row+=49;
                if(Entry(Time.unscaledTime<savedUntil?"Saved to slot "+shoreSlot:"Save match",false,Room.SavingAllowed))
                {
                    OpenShoreBook(true);
                    GUI.enabled=enabled;
                    return;
                }
            }
            if(Entry("Match statistics"))
            {
                CloseSystemMenu(true);
                ShowLevelStatus=true;
            }
            if(Entry("Settings"))systemPage=SystemPage.Options;
            if(!ended && !Room.Watching && !game.Sim.TribeDefeated(game.Sim.Viewer) &&
                Entry("Surrender",false,pausedOffline || Room.CanPlay))shoreConfirm=ShoreConfirm.Surrender;
            if(Room.CanRestartSolo && Entry(Room.Rules.Training?"Restart training":"Restart match"))
            {
                if(ended)game.RestartSkirmish();
                else shoreConfirm=ShoreConfirm.Restart;
            }
            if(!Room.Rules.Training && host && Entry("Return to lobby"))
            {
                if(ended)game.ReturnToLobby();
                else shoreConfirm=ShoreConfirm.Reset;
            }
            if(Entry(lan?host?"Close room":"Leave match":"Main menu"))
            {
                if(ended && !(host && lan))game.ReturnToTitle();
                else shoreConfirm=host && lan?ShoreConfirm.Close:ShoreConfirm.Leave;
            }
            if(lan)
            {
                if(!host || ended)
                    paint.Label(new Rect(x-300,top+605,600,30),ended?"T   Chat     ·     Shift + T   Team":"Rejoin using the same name and address.",16,White);
                if(SunKey(new Rect(x-181,top+654,362,38),copiedUntil>Time.unscaledTime?"Address copied":"Copy   "+Room.Address,false,true,16))
                    CopyRoomAddress();
            }
            GUI.enabled=enabled;
            if(shoreConfirm!=ShoreConfirm.None)DrawShoreConfirm(w,h);
        }
    }
}
