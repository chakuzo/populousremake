using System;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private string TribalName(Tribe tribe)
        {
            if(Room?.Rules==null || !Room.Rules.Playing(tribe))return tribe.ToString();
            var seat=Room.Rules[tribe];
            return tribe==game.Sim.Viewer || seat.Computer ? ShoreRules.Colour(seat.Clan) : seat.Name;
        }

        private string ShoreSide(Tribe tribe)
        {
            if(Room?.Rules==null || !Room.Rules.Playing(tribe))return "";
            if(Room.Watching)return "Playing";
            if(tribe==game.Sim.Viewer)return "You";
            return game.Sim.Allied(tribe,game.Sim.Viewer)?"Ally":"Rival";
        }

        private string WinnerName()
        {
            int winner=game.Sim.WinningSide;
            if(winner<0)return "No surviving tribes";
            if(winner>=8 && (Room.Watching || Room.Rules[winner-8].Computer))
                return TribalName((Tribe)(winner-8))+" holds the island";
            return winner<8?"Team "+(winner+1)+" holds the island":Room.Rules[winner-8].Name+" holds the island";
        }

        private void DrawShoreFlags(SimUnit spy)
        {
            var sim=game.Sim;
            Box(Rail(146,170,46,54),Fired);
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                var tribe=(Tribe)i;
                bool you=sim.Viewer==tribe;
                bool active=sim.ActiveTribe(tribe);
                var r=ReportFlag(tribe);
                if(!active)
                {
                    Box(r,Fade(Obsidian,.65f));
                    continue;
                }
                bool gone=sim.TribeDefeated(tribe);
                bool taking=spy!=null && spy.DisguiseReady>sim.TickNumber && spy.IntendedDisguise==tribe;
                bool now=spy!=null && !taking && spy.DisplayTribe==tribe;
                bool hot=Hot(r);
                Color ink=SeatInk(i);
                Box(r,Color.Lerp(Obsidian,ink,gone?.16f:hot?.9f:.58f));
                Box(new Rect(r.x,r.y,r.width,2),ink);
                if(hot || spy==null && you || now || taking)Rim(r,Shine,1.3f);
                int count=game.TribePopulation(tribe);
                if(spy!=null)
                {
                    if(now)paint.Jewel(r.center,8*RailScale,White);
                    if(taking)Box(new Rect(r.x,r.yMax-3,r.width*(1-(float)(spy.DisguiseReady-sim.TickNumber)/SimUnit.MaskDuration),3),Shine);
                    if(!QueryActive && RightPressed(r))game.DisguiseSelectedSpies(sim.Viewer);
                    else if(Click(r,!QueryActive && !gone))game.DisguiseSelectedSpies(tribe);
                    Tip(r,TribalName(tribe)+"    ·    "+ShoreSide(tribe),you?"Remove your disguise.":
                        taking?"Changing colours.":now?$"Dressed as a {spy.DisguiseRole}.":
                            "Wear a Brave’s outfit. Right-click a follower to copy their outfit instead.","Right-click this flag to remove the disguise");
                }
                else
                {
                    paint.Label(In(r,-1),gone?"–":count.ToString(),(count>=100?9:10.5f)*RailScale,White);
                    if(Click(r))ShowLevelStatus=true;
                    Tip(r,TribalName(tribe)+"    ·    "+ShoreSide(tribe),gone?"Tribe defeated":count+" on the island",
                        "Click for match statistics    [F5]");
                }
            }
        }

        private void DrawShoreResults(float w,float h)
        {
            var sim=game.Sim;
            int seconds=sim.MatchTime/ClockTurnsPerSecond;
            string title=sim.SkirmishEnded?WinnerName():"Match statistics";
            var panel=SunWindow(w*.5f,h*.51f,1220,678,title,
                $"{MatchKind}    ·    {seconds/60:00}:{seconds%60:00}    ·    {ShoreLobby.SpeedName(Room.Lobby.Speed)} speed");
            if(Room.Observations!=null)
            {
                DrawReportTabs(panel);
                if(reportPage!=ReportPage.Battle)
                {
                    DrawObservationTable(panel);
                    return;
                }
            }
            // One row per active tribe. Keep the same order as the lobby.
            float x=panel.x+37,y=panel.y+128;
            void Label(float left,float width,string value,Color ink,int size=16,bool flush=false)=>
                paint.Label(new Rect(x+left,y,width,43),value,size,ink,flush?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter);
            Label(46,185,"Tribe",Shine,16,true);
            Label(236,83,"Team",Shine);
            Label(325,113,"Control",Shine);
            Label(444,89,"People",Shine);
            Label(538,119,"Fights won",Shine);
            Label(661,128,"Kills / losses",Shine);
            Label(795,128,"Huts razed",Shine);
            Label(930,107,"Shamans",Shine);
            Label(1040,98,"State",Shine);
            y+=45;
            for(int i=0;i<8;i++)
            {
                var tribe=(Tribe)i;
                var slot=Room.Rules[i];
                if(!slot.Active)continue;
                bool me=i==Room.Local && !Room.Watching,dead=sim.TribeDefeated(tribe);
                Color ink=SeatInk(i);
                var row=new Rect(x,y,1146,43);
                Box(row,me?Fade(ink,.19f):Fade(Shell,.53f));
                ClanMask(new Vector2(x+24,y+22),31,slot.Clan,me);
                string player=Room.Watching || slot.Computer?TribalName(tribe):slot.Name;
                Label(46,185,player,ShoreInk(i),paint.Measure(player,17)>180?14:17,true);
                Label(236,83,slot.Team==0?"FFA":slot.Team.ToString(),White);
                bool cpu=sim.StewardOf(tribe)!=ShorePlayer.Human;
                string control=cpu?sim.StewardOf(tribe)+" AI":me?"You":i==0?"Host":"Player";
                Label(325,113,control,Silver);
                Label(444,89,sim.TribePopulation(tribe).ToString(),ShoreInk(i),18);
                int N(LevelStat stat)=>sim.LevelCount(tribe,stat);
                Label(538,119,N(LevelStat.FightsWon).ToString(),White);
                Label(661,128,N(LevelStat.FollowersKilled)+" / "+N(LevelStat.FollowersLost),White);
                Label(795,128,N(LevelStat.BuildingsDestroyed).ToString(),White);
                Label(930,107,N(LevelStat.ShamanKills).ToString(),White);
                int latency=Room.Ping(i==0?Room.Local:i);
                string state=dead?"Fallen":sim.SkirmishEnded?sim.Won(tribe)?"Won":"Lost":
                    cpu || me?ShoreSide(tribe):!Room.Lobby.Present(i)?"Away":latency>0?latency+" ms":ShoreSide(tribe);
                Label(1040,98,state,dead?Ash:!Room.Watching && sim.Allied(sim.Viewer,tribe)?Color.Lerp(Life,White,.3f):White);
                SpectatorVisit(new Rect(x,y,1146,43),tribe);
                y+=47;
            }
            if(Room.Observations!=null)return;
            float end=panel.yMax-77;
            paint.Label(new Rect(x+2,end,782,48),Room.Online?
                "T   Chat      ·      Shift + T   Team      ·      Alt + click   Ping      ·      F4   Last ping":
                "The last surviving tribe or team wins.",17,Silver,TextAnchor.MiddleLeft);
            if(SunKey(new Rect(panel.xMax-245,end,210,46),"Close   [F5]",true,true,17))ShowLevelStatus=false;
        }
    }
}
