using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private static Rect SunCancelJoin(float w,float h) => new(w*.5f-256,h*.5f+69,245,48);
        private bool focusAddress;

        private void DrawSunNetwork(float w,float h)
        {
            string pending=game.PendingJoinAddress;
            bool linked=game.IsNetworkHost||game.IsNetworkGuest;
            var r=SunWindow(w*.5f,h*.5f,584,440,"First crossing","Two players on the same local network");
            float left=r.x+36;
            var button=SunCancelJoin(w,h);
            var second=new Rect(button.x+267,button.y,button.width,button.height);
            paint.CrestIcon(new Rect(left,r.y+129,54,54),0,1,true);
            paint.CrestIcon(new Rect(r.center.x+11,r.y+129,54,54),1,1,true);
            paint.Label(new Rect(left+68,r.y+129,173,54),"Host   /   Shaman",18,White,TextAnchor.MiddleLeft);
            paint.Label(new Rect(r.center.x+80,r.y+129,184,54),"Guest   /   Brave",18,White,TextAnchor.MiddleLeft);
            string hint=null;
            if(pending!=null || linked)
            {
                string address=pending??game.HostInviteAddress;
                string state=game.NetworkStatus??string.Empty;
                if(address!=null && !state.Contains(address))state+="\n"+address;
                paint.Label(new Rect(left,r.y+191,512,90),state,18,White,TextAnchor.MiddleCenter,false,true,true);
                if(pending!=null)
                {
                    // The cancel control ID is reserved before the battlefield
                    // so a handshake cannot turn a release into another action.
                    paint.Plaque(button,16,Hot(button));
                    paint.Label(button,"Cancel join",17,Hot(button)?Shine:White);
                    hint=game.SoloPaused?"Your island is paused while connecting.":"Your island stays active while connecting.";
                }
                else
                {
                    if(SunKey(button,"Leave co-op",false,true,17))
                    {
                        if(game.IsNetworkGuest && game.LastJoinedAddress.Length>0)endpoint=game.LastJoinedAddress;
                        copiedAddressUntil=0;
                        game.LeaveNetwork();
                        ShowNetwork=false;
                    }
                    if(address!=null && SunKey(second,Time.unscaledTime<copiedAddressUntil?"Copied":"Copy address",true,true,17))
                    {
                        GUIUtility.systemCopyBuffer=address;
                        copiedAddressUntil=Time.unscaledTime+2;
                    }
                    hint="Your partner can move their own camera.";
                }
            }
            else
            {
                paint.Label(new Rect(left,r.y+192,510,31),"Host address    /    IPv4 or IPv4 with port",15,Silver,TextAnchor.MiddleLeft);
                endpoint=EditSunField(new Rect(left,r.y+227,512,43),"sun-endpoint",endpoint,64,ref focusAddress);
                if(SunKey(button,"Host on this PC",false,true,17))game.StartHost("");
                if(SunKey(second,"Join host",true,!string.IsNullOrWhiteSpace(endpoint),17))game.JoinHost(endpoint.Trim());
                hint=game.NetworkStatus=="Solo"?"Joining replaces your solo crossing.":game.NetworkStatus;
            }
            if(SunKey(new Rect(left,r.yMax-73,127,43),"Back",false,true,16))CloseDialogs();
            paint.Label(new Rect(left+145,r.yMax-87,365,70),hint,15,Silver,TextAnchor.MiddleRight,false,true,true);
        }

        private void DrawSunRoster(float w,float h)
        {
            int count=game.Sim.MyPeopleCount+1;
            int rows=Mathf.Min(8,count),pages=(count+rows-1)/rows;
            var r=SunWindow(w*.5f,h*.51f,728,234+rows*55,"Follower roster",
                game.IsNetworkHost||game.IsNetworkGuest?"Select your person or locate your ally.":"Select a row to find that person on the island.");
            var e=Event.current;
            if(e.type==EventType.ScrollWheel && r.Contains(e.mousePosition))
            {
                rosterPage+=e.delta.y>0?1:-1;
                e.Use();
            }
            rosterPage=Mathf.Clamp(rosterPage,0,pages-1);
            bool waiting=game.IsNetworkGuest && !game.PeerResponsive;
            int start=rosterPage*rows;
            for(int i=start;i<Mathf.Min(start+rows,count);i++)
            {
                var p=game.UnitAt(i);
                bool partner=!game.CanControl(p.Role),alive=p.IsAlive,selected=game.IsSelected(i);
                var row=new Rect(r.x+33,r.y+132+(i-start)*55,r.width-66,51);
                bool hot=Hot(row) && alive && !waiting;
                Box(row,hot?Shell:selected?Tone(0x343232):Tone(0x09111c,.69f));
                if(hot||selected)Rim(row,selected?Gilt:Metal);
                if(selected)Box(new Rect(row.x,row.y,3,51),Shine);
                paint.Label(new Rect(row.x+7,row.y,42,51),partner?"Ally":(i+1).ToString(),15,partner?Mana:Silver);
                var face=new Rect(row.x+53,row.y+4,43,43);
                paint.Art(face,paint.Faces,(int)p.Role,alive?1:.45f);
                Rim(face,selected?Shine:Metal);
                string name=i==0?"Shaman":$"{p.Role} {i}";
                paint.Label(new Rect(row.x+112,row.y,143,51),name,18,alive?White:Ash,TextAnchor.MiddleLeft,true);
                paint.Label(new Rect(row.x+263,row.y,262,51),waiting?"Waiting for host":game.FollowerActivity(i),
                    16,alive?Silver:Ash,TextAnchor.MiddleLeft);
                if(alive)
                {
                    float ratio=game.HealthOf(p).Life/(float)Mathf.Max(p.MaxLife,1);
                    var bar=new Rect(row.xMax-116,row.y+32,97,6);
                    paint.Label(new Rect(bar.x,row.y+3,bar.width,27),HealthText(p),14,Silver);
                    paint.Bar(bar,ratio,ratio>.5f?Life:ratio>.24f?Shine:Fire);
                }
                if(Click(row) && alive && !waiting && game.VisitRosterFollower(i))
                {
                    ShowRoster=false;
                    return;
                }
            }
            if(pages>1)
            {
                if(SunKey(new Rect(r.x+34,r.yMax-77,120,46),"Previous",false,rosterPage>0,16))rosterPage--;
                if(SunKey(new Rect(r.x+269,r.yMax-77,120,46),"Next",false,rosterPage+1<pages,16))rosterPage++;
                paint.Label(new Rect(r.x+154,r.yMax-77,115,46),$"{rosterPage+1} / {pages}",17,White);
            }
            if(SunKey(new Rect(r.xMax-224,r.yMax-77,190,46),"Close   [R]",false,true,17))ShowRoster=false;
        }

        private void DrawSunResults(float width,float height)
        {
            if(Room!=null){DrawShoreResults(width,height);return;}
            int seconds=game.Sim.MatchTime/ClockTurnsPerSecond;
            var r=SunWindow(width*.5f,height*.51f,788,670,"Match statistics",
                $"Inferno      \u00b7      {seconds/60:00}:{seconds%60:00}");
            for(int i=0;i<4;i++)
            {
                var tribe=(Tribe)i;
                float left=r.x+324+i*106;
                var top=new Rect(left,r.y+129,105,44);
                paint.Orb(new Vector2(top.center.x,top.y),15,Standards[i]);
                paint.Label(top,i==0?"Your tribe":tribe.ToString(),17,Standards[i]);
            }
            for(int i=-1;i<StatusLabels.Length;i++)
            {
                var row=new Rect(r.x+35,r.y+171+(i+1)*36,r.width-70,36);
                if((i&1)==1)Box(row,Fade(Shell,.52f));
                paint.Label(new Rect(row.x+15,row.y,267,36),i<0?"Population":StatusLabels[i],17,i<0?Shine:White,TextAnchor.MiddleLeft);
                for(int t=0;t<4;t++)
                {
                    int amount=i<0?game.TribePopulation((Tribe)t):game.Sim.LevelCount((Tribe)t,(LevelStat)i);
                    paint.Label(new Rect(r.x+324+106*t,row.y,105,36),amount.ToString(),17,i<0?Standards[t]:amount>0?White:Ash);
                }
            }
            if(SunKey(new Rect(r.xMax-245,r.yMax-74,210,46),"Close   [F5]",true,true,17))ShowLevelStatus=false;
        }
    }
}
