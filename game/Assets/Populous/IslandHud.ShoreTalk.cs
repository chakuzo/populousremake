using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private string shoreText="";
        private bool speaking,teamSpeech,selectSpeech;
        private int shoreLogOffset;
        private double showPingUntil;
        private ShorePulse latestMark;

        internal bool ReadShoreKeys(Keyboard keys)
        {
            if(!Application.isFocused || keys==null)return speaking;
            if(speaking)
            {
                if(keys.escapeKey.wasPressedThisFrame)
                {
                    speaking=false;
                    shoreText="";
                }
                else if(keys.tabKey.wasPressedThisFrame)teamSpeech=!teamSpeech;
                return true;
            }
            if(DialogOpen || ViewingWorld || QueryActive || game.CameraOnly)return false;
            if(Room.Online && keys.tKey.wasPressedThisFrame && !keys.altKey.isPressed && !keys.ctrlKey.isPressed)
            {
                speaking=selectSpeech=true;
                teamSpeech=keys.shiftKey.isPressed;
                shoreLogOffset=0;
                game.CancelDragForChat();
                return true;
            }
            if(keys.f4Key.wasPressedThisFrame && showPingUntil>0)
            {
                game.StopCameraFollow();
                game.Rig.VisitLocation(new Vector2Int(latestMark.X,latestMark.Z));
                return true;
            }
            return false;
        }

        internal void ShoreBell(ShorePulse mark)
        {
            latestMark=mark;
            showPingUntil=mark.Time+3.5;
            game.PlayButton(ButtonNote.On);
        }
        private void PaintPings(Rect radar)
        {
            if(Room==null)return;
            foreach(var pulse in Room.Pulses)
            {
                if(!MapPoint(radar,pulse.X,pulse.Z,out var p))continue;
                float age=(float)(Time.realtimeSinceStartupAsDouble-pulse.Time);
                Color ink=SeatInk(pulse.Author);
                float opacity=Mathf.Clamp01(4-age);
                Tint(Centre(p,11),paint.Gem,Obsidian);
                Tint(Centre(p,8),paint.Gem,Fade(ink,opacity));
                Tint(Centre(p,13+27*Mathf.Repeat(age*1.5f,1)),paint.Circle,Fade(Shine,opacity));
            }
        }

        private readonly struct ChatRow
        {
            internal readonly ShoreLine Line;
            internal readonly string From,Text;
            internal readonly float Indent,Length;
            internal ChatRow(ShoreLine line,string name,string text,float indent,float length)
            { Line=line;From=name;Text=text;Indent=indent;Length=length; }
        }
        private readonly List<ChatRow> shoreRows=new();
        private int shoreLogRevision=-1;
        private float shoreLogWidth,shoreLogScale;

        // The room stores complete messages. Cache their wrapped lines at
        // the actual pixel size of the font, including long unbroken words.
        private void LayoutChat(float width)
        {
            float scale=Mathf.Max(.01f,GUI.matrix.m00);
            if(Room.MessageRevision==shoreLogRevision && shoreLogWidth==width && shoreLogScale==scale)return;
            int size=Mathf.Max(8,Mathf.RoundToInt(scale*16));
            float Size(string text)=>paint.Measure(text,size)/scale;
            int old=shoreRows.Count;
            shoreRows.Clear();
            foreach(var line in Room.Messages)
            {
                string name=line.Author<0?"":(line.Team?"[Team]  ":"")+line.Name;
                float indent=name.Length==0?0:Mathf.Min(width*.54f,Size(name)+12);
                int first=shoreRows.Count;
                float longest=0;
                string tail=line.Text;
                while(tail.Length>0)
                {
                    int n=tail.Length;
                    float available=width-indent-8;
                    if(Size(tail)>available)
                    {
                        int lo=1,hi=n;
                        while(hi-lo>1)
                        {
                            int mid=(hi+lo)/2;
                            if(Size(tail.Substring(0,mid))<=available)lo=mid;
                            else hi=mid;
                        }
                        int blank=tail.LastIndexOf(' ',lo);
                        n=blank>0?blank:lo;
                    }
                    string portion=tail.Substring(0,n);
                    longest=Mathf.Max(longest,indent+Size(portion));
                    shoreRows.Add(new ChatRow(line,name,portion,indent,longest));
                    name="";
                    tail=tail.Substring(n).TrimStart();
                }
                for(int j=first;j<shoreRows.Count-1;j++)
                {
                    var row=shoreRows[j];
                    shoreRows[j]=new ChatRow(line,row.From,row.Text,row.Indent,longest);
                }
            }
            if(shoreLogOffset>0)shoreLogOffset+=Math.Max(0,shoreRows.Count-old);
            shoreLogRevision=Room.MessageRevision;
            shoreLogWidth=width;
            shoreLogScale=scale;
        }

        private Color SeatInk(int seat)=>Standards[Room.Rules?[seat].Clan ?? Room.Lobby.Seats[seat].Clan];
        private Color ShoreInk(int seat)=>Color.Lerp(SeatInk(seat),White,.38f);

        private void ShoreHistory(Rect r,bool fading=false)
        {
            if(Room.Messages.Count==0)return;
            var input=Event.current;
            if(!fading && input.type==EventType.ScrollWheel && r.Contains(HudPointer))
            {
                shoreLogOffset-=Math.Sign(input.delta.y);
                input.Use();
            }
            if(!Painting)return;
            LayoutChat(r.width);
            int lines=Mathf.FloorToInt(r.height/23);
            shoreLogOffset=Mathf.Clamp(shoreLogOffset,0,Math.Max(0,shoreRows.Count-lines));
            int last=shoreRows.Count-1-(fading?0:shoreLogOffset);
            int shown=0;
            for(int j=last;j>=0 && shown<lines;j--)
            {
                var row=shoreRows[j];
                var line=row.Line;
                if(fading && Time.realtimeSinceStartupAsDouble-line.Time>8)break;
                float next=r.yMax-(shown+1)*23;
                bool system=line.Author<0;
                Color ink=system?Shine:ShoreInk(line.Author);
                if(fading)
                {
                    float width=Mathf.Clamp(row.Length+32,218,r.width+26);
                    Box(new Rect(r.x-13,next,width,23),Tone(0x050c19,.82f));
                    Box(new Rect(r.x-14,next,3,23),ink);
                }
                if(row.From.Length>0)
                    paint.Label(new Rect(r.x,next,row.Indent,23),row.From,16,ink,TextAnchor.MiddleLeft);
                paint.Label(new Rect(r.x+row.Indent,next,r.width-row.Indent,23),row.Text,16,
                    system?Shine:White,TextAnchor.MiddleLeft);
                shown++;
            }
        }

        private void ShoreEntry(Rect r,bool inMatch)
        {
            var input=Event.current;
            bool submit=input.type==EventType.KeyDown && input.keyCode is KeyCode.Return or KeyCode.KeypadEnter &&
                (inMatch || GUI.GetNameOfFocusedControl()=="shore-log") && GUI.enabled;
            if(submit)input.Use();
            if(inMatch)
            {
                if(SunKey(new Rect(r.x,r.y,84,r.height),teamSpeech?"Team":"All",teamSpeech,true,16))
                {
                    teamSpeech=!teamSpeech;selectSpeech=true;
                }
                r.xMin+=92;
            }
            shoreText=EditSunField(new Rect(r.x,r.y,r.width-96,r.height),"shore-log",shoreText,ShoreRoom.ChatLimit,ref selectSpeech);
            if(shoreText.Length==0 && GUI.GetNameOfFocusedControl()!="shore-log")
                paint.Label(new Rect(r.x+12,r.y,r.width-132,r.height),"Message the room",16,Ash,TextAnchor.MiddleLeft);
            if(SunKey(new Rect(r.xMax-87,r.y,87,r.height),"Send",false,true,16) || submit)
            {
                Room.Chat(shoreText,inMatch && teamSpeech);
                shoreText="";
                shoreLogOffset=0;
                if(inMatch){speaking=false;GUI.FocusControl(null);}
                else selectSpeech=true;
            }
        }

        private void DrawRoomChat(Rect r)
        {
            ShoreHistory(new Rect(r.x,r.y,r.width,93));
            ShoreEntry(new Rect(r.x,r.yMax-40,r.width,40),false);
        }

        private void DrawShoreHud(float w,float h)
        {
            if(Room==null || game.Sim==null || ViewingWorld || DialogOpen && !speaking)return;
            float mid=(w+RailEdge)*.5f;
            bool behind=Room.CatchingUp;
            var sim=game.Sim;
            bool returning=Room.Online && sim.StewardOf(sim.Viewer)!=ShorePlayer.Human && !sim.TribeDefeated(sim.Viewer);
            string status=Room.Reconnecting?"Connection lost. Rejoining…":
                behind?"Synchronising   ·   "+Room.Backlog+" turns":
                Room.Paused?Room.IsHost?"Paused    ·    P to resume":"Match paused by host":
                returning?"Catching up with your tribe…":null;
            if(status!=null)
            {
                var notice=new Rect(mid-240,game.ArenaView?118:16,480,40);
                paint.Plaque(notice,13);
                paint.Label(notice,status,18,Room.Reconnecting?Fire:Shine);
            }
            if(!Room.Online)return;
            float left=RailEdge+28;
            if(!speaking)
            {
                ShoreHistory(new Rect(left,h-218,775,96),true);
                return;
            }
            var log=new Rect(left,h-311,785,264);
            paint.Plaque(log,22);
            paint.Label(new Rect(log.x+20,log.y+10,740,28),"Tab switches channel     ·     Enter sends     ·     Esc cancels",15,Shine,TextAnchor.MiddleLeft);
            ShoreHistory(new Rect(log.x+20,log.y+38,740,161));
            ShoreEntry(new Rect(log.x+18,log.yMax-59,747,41),true);
        }
    }

    public sealed partial class IslandSession
    {
        internal void CancelDragForChat()
        {
            StopCameraFollow();
            CancelSelectionDrag();
            Rig.CancelPointerGestures();
            hud.CancelMapDrag();
        }
    }
}
