using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal enum OrderFlash { Move, Strike, Work, Magic, Denied }

    public sealed partial class IslandSession
    {
        // Presentation only. The simulation and saved orders still use the wrapped target cell.
        internal readonly (Vector2 aim, OrderFlash kind, float until)[] Flashes=new (Vector2, OrderFlash, float)[6];
        internal const float AcknowledgeSeconds=.62f;
        private int flashHead;
        private void Signal(Vector2 aim,OrderFlash kind)
        {
            if (!IslandHud.Modern) return;
            if(kind==OrderFlash.Denied) PlayButton(ButtonNote.Reject);
            if (kind is OrderFlash.Move or OrderFlash.Denied && pointedGround.HasValue &&
                (pointedGround.Value-aim).sqrMagnitude<=.55f) aim=pointedGround.Value;
            Flashes[flashHead]=(aim,kind,Time.unscaledTime+AcknowledgeSeconds);
            flashHead=(flashHead+1)%Flashes.Length;
        }
    }

    internal sealed partial class IslandHud
    {
        private int previewCount;
        private static readonly Color NewSelection=Tone(0xffec9a), CommandGreen=Tone(0xa7ff7c), StrikeRed=Tone(0xff5339);
        private static Vector2 GuiPixel(Vector3 v,float s) => new(v.x/s,(Screen.height-v.y)/s);

        private void DrawFlag(Vector2 basePoint,float factor)
        {
            var ink=ChartInk(game.Sim.Viewer);
            var top=basePoint-Vector2.up*(factor*34);
            Line(basePoint,top,Obsidian,4.8f*factor);
            Line(basePoint,top,Gilt,2.1f*factor);
            paint.Jewel(top,5*factor,Shine);
            float time=Time.unscaledTime*4.2f;
            for(int x=1;x<=21;x++)
            {
                float offset=3+Mathf.Sin(x*.24f-time)*(x*.09f);
                var a=top+new Vector2(x,offset)*factor;
                var b=a+Vector2.up*((14-.53f*x)*factor);
                Line(a-Vector2.up*factor,b+Vector2.up*factor,Obsidian,2.1f*factor);
                Line(a,b,Gilt,1.9f*factor);
                if(x<18)Line(a+Vector2.up*factor,b-Vector2.up*factor,ink,1.7f*factor);
            }
            paint.Jewel(basePoint,6*factor,Shine);
        }

        private void DrawCommandFeedback(float w,float h,float s)
        {
            if (!Painting)return;
            if(game.RallyMarker is {} flag && !WorldView)
            {
                var pt=game.Rig.Camera.WorldToScreenPoint(game.WorldPoint(flag.x,flag.z));
                if(pt.z>0)DrawFlag(GuiPixel(pt,s)+(game.RallyHut.RallyToShaman ? new Vector2(19,-4) : Vector2.zero),1);
            }
            if(game.InspectedSettlement is {} site && game.TrySettlementRoof(site,out var roof))
            {
                var cap=GuiPixel(roof,s);
                float width=site.Model==4?54:77;
                var bar=new Rect(cap.x-width*.5f,cap.y-11,width,6);
                Box(In(bar,-2),Obsidian);
                Box(bar,Gilt);
                Box(In(bar,1),Shell);
                float amount=site.Complete || site.IsGuardPost ? Integrity(site) :
                    site.Wood/(float)Mathf.Max(1,site.Construction.RequiredWood);
                var fill=In(bar,1);
                fill.width*=Mathf.Clamp01(amount);
                Box(fill,site.Complete?game.Sim.Allied(game.Sim.Viewer,site.Tribe)?Life:Fire:Shine);
                var tip=new Vector2(cap.x,bar.y-4);
                Line(tip,tip+new Vector2(-6,-5),Shine,2.5f);
                Line(tip,tip+new Vector2(6,-5),Shine,2.5f);
            }
            bool dragging=game.SelectionBox.HasValue;
            bool add=dragging && game.ExtendSelection;
            previewCount=add?game.SelectionCount:0;
            void Marker(int index,bool enemy)
            {
                bool preview=false,pointed=false;
                Rect box=default;
                bool picked=!enemy && game.IsSelected(index);
                var person=enemy?game.Sim.OtherPeople[index]:game.UnitAt(index);
                var status=game.HealthOf(person);
                bool pinned=enemy && person==rival && CanInspect && game.VisibleRival(person);
                bool recent=pinned || status.Hold>0 && !dragging && person.Boat==null;
                if (!enemy && game.SelectionBox is Rect drag && game.InsideSelection(index,drag,out box))
                {
                    preview=true;
                    if(!add || !picked)previewCount++;
                }
                else if(!game.TryFollowerMarker(index,enemy,out box,out pointed,recent))return;
                var foot=game.UnitFoot(index,enemy);
                if(foot.z<=0)return;
                Vector2 p=GuiPixel(foot,s);
                if(p.x<0 || p.x>w || p.y<0 || p.y>h+32) return;
                bool hostile=enemy && !game.Sim.Allied(game.Sim.Viewer,person.DisplayTribe);
                Color c=enemy?hostile?StrikeRed:Life:preview?NewSelection:picked?Shine:White;
                float alpha=dragging&&!preview&&!add?.35f:1;
                if(recent && !pinned && !picked && !pointed)alpha*=status.Hold;
                if (person.Boat==null && !preview && !picked && pointed)
                {
                    float rad=Mathf.Clamp((box.height/s)*.36f,10,40);
                    var ring=new Rect(p.x-rad,p.y-rad*.48f,rad*2,rad*.96f);
                    Tint(In(ring,-1.5f),paint.Edge,Fade(Obsidian,.87f*alpha));
                    Tint(ring,paint.Disk,Fade(c,(preview?.21f:.075f)*alpha));
                    Tint(ring,paint.Edge,Fade(c,alpha));
                }
                bool hero=person.Role==UnitRole.Shaman;
                float wide=Mathf.Clamp(box.height/s*.74f,hero?36:27,hero?65:53);
                var top=new Vector2(p.x,(Screen.height-box.yMax)/s-(hero?9:7));
                var bar=new Rect(top.x-wide*.5f,top.y,wide,hero?6:4.75f);
                float max=Mathf.Max(person.MaxLife,1);
                Box(In(bar,-.95f),Fade(Obsidian,alpha));
                Box(bar,Fade(hero?Gilt:Metal,alpha));
                Box(In(bar,.55f),Fade(Shell,alpha));
                var fill=In(bar,.95f);
                float width=fill.width;
                if(status.Before>status.Life)
                {
                    fill.width=width*Mathf.Clamp01(status.Before/max);
                    Box(fill,Fade(Color.Lerp(Shine,White,status.Pulse),alpha));
                }
                fill.width=width*Mathf.Clamp01(status.Life/max);
                Box(fill,Fade(Color.Lerp(hostile?Fire:Life,White,status.Pulse*.56f),alpha));
                if(hero)
                    for(int i=1;i<4;i++)
                        Box(new Rect(fill.x+width*i*.25f,fill.y,.9f,fill.height),Fade(Obsidian,.65f*alpha));
                if (preview || pointed || pinned)
                {
                    var tip=top-Vector2.up*3;
                    Line(tip,tip+new Vector2(-4,-4),c,2);
                    Line(tip,tip+new Vector2(4,-4),c,2);
                }
            }
            for(int i=0;i<=game.Sim.MyPeopleCount;i++)Marker(i,false);
            if(!dragging) for(int i=0;i<game.Sim.OtherPeople.Count;i++)Marker(i,true);
            if(!dragging && game.Sim.Angels.Count!=0)DrawFlyingMarkers(w,h,s);
            foreach(var pulse in game.Flashes)
            {
                float remain=pulse.until-Time.unscaledTime;
                if(remain<=0)continue;
                var world=game.WorldPoint(pulse.aim.x,pulse.aim.y);
                var screen=game.Rig.Camera.WorldToScreenPoint(world);
                if(screen.z<=0)continue;
                DrawPulse(GuiPixel(screen,s),pulse.kind,1-remain/IslandSession.AcknowledgeSeconds);
            }
        }

        private static Color FlashColour(OrderFlash signal) => signal switch {
            OrderFlash.Work=>Shine,OrderFlash.Magic=>Tone(0xc7a5ff),
            OrderFlash.Strike or OrderFlash.Denied=>StrikeRed,_=>CommandGreen };

        private void DrawPulse(Vector2 p,OrderFlash signal,float t)
        {
            bool invalid=signal==OrderFlash.Denied;
            Color tint=FlashColour(signal);
            float a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1,t));
            float r=8+27*(1-(1-t)*(1-t));
            Rect ripple=new(p.x-r,p.y-.55f*r,2*r,1.1f*r);
            Tint(In(ripple,-1.3f),paint.Edge,Fade(Obsidian,(1-t)*.75f));
            Tint(ripple,paint.Edge,Fade(tint,1-t));
            Tint(Centre(p,38),paint.Falloff,Fade(tint,.68f*a));
            if(invalid)
            {
                paint.Refused(p+Vector2.right*(Mathf.Sin(t*27)*3*(1-t)),35+4*Mathf.Sin(t*6),Fade(tint,a));
                return;
            }
            float fade=Mathf.InverseLerp(.68f,1,t);
            float inwards=10+20*Mathf.Pow(1-t,6)+2.1f*Mathf.Sin(4*t*Mathf.PI)+6*fade;
            for(int i=0;i<4;i++)
            {
                Vector2 forward=i switch {0=>Vector2.right,1=>Vector2.up*.74f,2=>Vector2.left,_=>Vector2.down*.74f};
                var tip=p+forward*inwards;
                Tint(Centre(tip,27),paint.Falloff,Fade(tint,.58f*a));
                paint.Arrow(tip,i,24-8*fade,Fade(tint,a));
            }
            Tint(Centre(p,5+2*a),paint.Gem,Fade(White,a));
        }

        private void DrawMarquee(Rect drag,float s)
        {
            if (!Painting)return;
            var r=new Rect(drag.x/s,(Screen.height-drag.yMax)/s,drag.width/s,drag.height/s);
            float t=Mathf.Max(1.6f,1.9f/s);
            Box(r,Tone(0xffde74,.135f));
            Rim(In(r,-t*.67f),Tone(0x081210,.85f),t*2);
            Rim(r,Tone(0xffeaab,.92f),t);
            float length=Mathf.Min(19,r.width*.44f,r.height*.44f);
            for (int i=0;i<4;i++)
            {
                bool left=i%2==0, top=i<2;
                var corner=new Vector2(left?r.x:r.xMax,top?r.y:r.yMax);
                Line(corner,corner+Vector2.right*(left?length:-length),White,t+1.5f);
                Line(corner,corner+Vector2.up*(top?length:-length),White,t+1.5f);
                Tint(Centre(corner,7),paint.Gem,Shine);
            }
            var mouse=HudPointer;
            var tag=new Rect(Mathf.Clamp(mouse.x+18,4,Screen.width/s-54),Mathf.Clamp(mouse.y+14,4,Screen.height/s-34),48,27);
            Box(tag,Tone(0x0a141e,.94f));
            Rim(tag,Shine);
            paint.Jewel(new Vector2(tag.x+10,tag.center.y),9,previewCount>0?Shine:Ash);
            paint.Label(new Rect(tag.x+12,tag.y,32,27),previewCount.ToString(),15,White);
        }
    }
}
