using System.Collections.Generic;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private const int ReportLimit=96, AlertRows=6;
        private sealed class ReportRow
        {
            internal IslandReport Item;
            internal bool Hidden;
        }

        private readonly List<ReportRow> reports=new(ReportLimit);
        private int historyOffset;
        internal bool EventsOpen=>historyOffset>0;
        internal void CloseEvents()=>historyOffset=0;
        private void ResetReports()
        {
            CloseEvents();
            reports.Clear();
        }

        private Rect ReportFlag(Tribe tribe)
        {
            int i=(int)tribe;
            if(Spectating && game.Sim.OnShores)return Rail(12,182+i*59,40,40);
            if(game.Sim.OnShores)return Rail(147.5f+(i%2)*22,171+(i/2)*13,21,12);
            return i==0?Rail(60,173,53,51):Rail(148.5f,173.4f+18.7f*(i-1),41,12);
        }

        internal void RememberReport(IslandReport item)
        {
            // A single brawl can be split into several fights as people land.
            // Keep separate encounters, without filling the rail with duplicates.
            if(item.Kind==IslandEvent.Fight)
                foreach(var row in reports)
                {
                    var old=row.Item;
                    if(item.Turn-old.Turn>96)break;
                    if(old.Kind!=item.Kind || old.Owner!=item.Owner)continue;
                    float dx=GridRoutes.Delta(old.X,item.X,game.Map.Size);
                    float dz=GridRoutes.Delta(old.Z,item.Z,game.Map.Size);
                    if(dx*dx+dz*dz<36)return;
                }
            if(reports.Count==ReportLimit)reports.RemoveAt(ReportLimit-1);
            reports.Insert(0,new ReportRow { Item=item });
            if(historyOffset>0)historyOffset=Mathf.Min(historyOffset+1,reports.Count-1);
            game.NotifyIslandEvent();
        }

        // Newest at the foot of the sidebar. Older icons scroll in place.
        private static Rect EventRect(int i)
        {
            float s=RailScale;
            return new Rect(RailEdge+5*s,Screen.height/Scale-(49+46*i)*s,43*s,43*s);
        }

        private bool OverEvents(Vector2 p)
        {
            if(!Coastal || reports.Count==0)return false;
            int slot=0;
            for(int i=historyOffset;i<reports.Count && slot<AlertRows;i++)
                if(!reports[i].Hidden && EventRect(slot++).Contains(p))return true;
            return false;
        }

        private int LastHistoryOffset()
        {
            int count=0;
            for(int i=reports.Count-1;i>=0;i--)
                if(!reports[i].Hidden && ++count==AlertRows)return i;
            return 0;
        }

        private void DrawIslandEvents()
        {
            ScanIslandNotices();
            var e=Event.current;
            if(GUI.enabled && e.type==EventType.ScrollWheel && OverEvents(HudPointer))
            {
                int dir=e.delta.y<0?1:-1;
                int stop=LastHistoryOffset();
                do historyOffset+=dir;
                while(historyOffset>0 && historyOffset<stop && reports[historyOffset].Hidden);
                historyOffset=Mathf.Clamp(historyOffset,0,stop);
                e.Use();
            }
            int slot=0;
            for(int i=historyOffset;i<reports.Count && slot<AlertRows;i++)
                if(!reports[i].Hidden && DrawEvent(reports[i],slot++))break;
            if(!Painting || slot==0)return;
            if(historyOffset>0)paint.Jewel(new Vector2(EventRect(0).center.x,EventRect(0).yMax+2*RailScale),5*RailScale,Shine);
            if(reports.Count>slot && historyOffset<LastHistoryOffset())
                paint.Jewel(new Vector2(EventRect(slot-1).center.x,EventRect(slot-1).y-3*RailScale),5*RailScale,Gilt);
        }

        private bool DrawEvent(ReportRow row,int slot)
        {
            var r=EventRect(slot);
            var item=row.Item;
            if(RightPressed(r)){row.Hidden=true;historyOffset=Mathf.Min(historyOffset,LastHistoryOffset());return true;}
            if(Click(r))
            {
                game.CancelTargeting();
                VisitMapLocation(new Vector2(item.X,item.Z));
                CloseEvents();
                return true;
            }
            if(!Painting)return false;
            float s=RailScale;
            float age=game.Sim.TickNumber+game.RenderTurnFraction-item.Turn;
            bool hot=Hot(r);
            float visible=hot || EventsOpen ? 1:Mathf.Lerp(1,.74f,Mathf.InverseLerp(104,126,age));
            var owner=ChartInk(item.Owner);
            if(!EventsOpen && !hot)r.y-=17*s*(1-Mathf.SmoothStep(0,1,age/2));
            Color Ink(Color color)=>Fade(color,visible);
            if(hot)Tint(In(r,-13*s),paint.Falloff,Shine);
            CoastArt.Seal(r,hot?49:50,Ink(White));
            var mark=In(r,6*s);
            mark.y-=2*s;
            var symbol=Ink(hot?Fired:Shine);
            if(item.Spell!=0)
            {
                CoastArt.Seal(In(mark,1.5f*s),CoastArt.Rune(item.Spell),symbol);
                if(item.Kind==IslandEvent.Totem)paint.Jewel(new Vector2(r.xMax-5*s,r.y+6*s),10*s,Ink(White));
            }
            else if(item.Kind==IslandEvent.Shaman)
            {
                paint.LeaderPortrait(mark,game.Sim.BannerFor(item.Owner),visible);
                var a=new Vector2(mark.x,mark.yMax);
                var b=new Vector2(mark.xMax,mark.y);
                Line(a,b,Ink(Obsidian),5*s);
                Line(a,b,Ink(Fire),2.8f*s);
                if(item.Victor is Tribe victor)paint.Jewel(b,12*s,Ink(ChartInk(victor)));
            }
            else if(item.Kind==IslandEvent.Defeat)
            {
                CoastArt.Seal(In(mark,3*s),0,Ink(owner));
                var d=new Vector2(12,12)*s;
                Line(mark.center-d,mark.center+d,symbol,2.6f*s);
                d.x=-d.x;
                Line(mark.center-d,mark.center+d,symbol,2.6f*s);
            }
            else CoastArt.Seal(In(mark,2*s),item.Kind==IslandEvent.Prayer?40:36,symbol);
            var band=new Rect(r.x+5*s,r.yMax-9*s,r.width-10*s,5*s);
            Box(In(band,-s),Ink(Obsidian));
            Box(band,Ink(owner));
            Box(new Rect(band.x,band.y,band.width,s),Ink(Color.Lerp(owner,White,.55f)));
            return false;
        }
    }
}
