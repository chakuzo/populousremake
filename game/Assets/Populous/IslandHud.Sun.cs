using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        internal static readonly bool Modern=Array.IndexOf(Environment.GetCommandLineArgs(),"--classic-ui")<0;
        private SunPaint paint;
        private const float DeckWidth=554, DeckHeight=180, WingWidth=184, Gap=9;
        private static Rect DeckRect(float w,float h)=>new((w-DeckWidth)*.5f,h-DeckHeight+2,DeckWidth,DeckHeight);
        private Rect CompassRect(float h)=>Coastal?Rail(-1.2f,-2.8f,200.4f,137.6f):new(43,h-192,147,147);
        private static Rect LeftWing(Rect r)=>new(r.x-WingWidth-Gap,r.y+12,WingWidth,r.height-12);
        private static Rect RightWing(Rect r)=>new(r.xMax+Gap,r.y+12,WingWidth,r.height-12);
        private string sunTitle,sunDescription,sunHelp;
        private Rect sunTipSource;
        private static Vector2 HudPointer
        {
            get
            {
                var mouse=Mouse.current;
                return mouse==null ? Event.current?.mousePosition ?? Vector2.zero : GuiPixel(mouse.position.ReadValue(),Scale);
            }
        }
        private static bool Hot(Rect r) => GUI.enabled && r.Contains(HudPointer);
        private void Tip(Rect r,string title,string description,string help=null)
        {
            if (!Hot(r))return;
            sunTipSource=r;sunTitle=title;sunDescription=description;sunHelp=help;
        }

        private bool SunContains(Vector2 p,float w,float h)
        {
            var deck=DeckRect(w,h);
            if(Coastal)
            {
                if(p.x<=RailEdge || new Rect(w-243,0,243,53).Contains(p) || OrdersRect(w,h).Contains(p))return true;
            }
            else if (deck.Contains(p) || LeftWing(deck).Contains(p) || RightWing(deck).Contains(p) ||
                (p-CompassRect(h).center).sqrMagnitude<101*101 || new Rect(6,h-63,220,61).Contains(p) ||
                new Rect(w-243,0,243,58).Contains(p) || new Rect(0,0,250,60).Contains(p) ||
                new Rect(w/2-157,0,314,52).Contains(p) || OrdersRect(w,h).Contains(p)) return true;
            if(!resultDismissed && game.Sim.SkirmishEnded && SunResult(w,h).Contains(p) || OverRival(p,w))return true;
            if (!game.Sim.IsFourTribeMatch) return false;
            if(OverEvents(p))return true;
            return CompanyContains(p) || InspectionContains(p,w,h);
        }

        private void DrawSunCourt(float w,float h,float scale)
        {
            paint??=new SunPaint();
            if (shownIsland!=game.Sim)
            {
                shownIsland=game.Sim;
                Array.Fill(lastShots,-1);
                Array.Clear(chargeLight,0,chargeLight.Length);
                Array.Clear(payments,0,payments.Length);
            }
            if(Painting)Array.Clear(spellHomes,0,spellHomes.Length);
            var previous=GUI.enabled;
            GUI.enabled=previous && !DialogOpen;
            sunTitle=sunDescription=sunHelp=null;
            var deck=DeckRect(w,h);
            if (ViewingWorld)
            {
                DrawSunWorld(w,h);
                GUI.enabled=previous;
                return;
            }
            if (!WorldView && !DialogOpen)
            {
                DrawCommandFeedback(w,h,scale);
                if (game.Sim.IsFourTribeMatch)
                {
                    DrawSunInspections(w,h);
                }
                else DrawMarkers();
                DrawRival(w);
            }
            if(Coastal)DrawCoast(w,h);
            else
            {
                Tint(new Rect(0,h-175,w,175),paint.Shade,Tone(0x02060c,.73f));
                DrawSunHeader(w,h);
                paint.Court(deck);
                DrawSunCompass(h);
                game.GetSelectedRoles(selectedRoles);
                DrawCompanies();
                DrawSunSelection(LeftWing(deck));
                DrawSunDeck(deck);
                DrawSunCompany(RightWing(deck));
            }
            DrawSunOrders(w,h);
            if(Painting && !DialogOpen && !game.SelectionBox.HasValue && game.Sim.IsFourTribeMatch &&
                game.SelectionCount>0 && !game.Targeting && !game.PlacingHut)
                DrawQueuedOrders(w,h,scale);
            DrawSunBlessings(w,h,deck);
            if (Coastal)
            {
                DrawIslandEvents();
                DrawSoulTransfers(w);
            }
            if (!DialogOpen && game.SelectionBox is Rect drag)
            {
                DrawMarquee(drag,scale);
                sunTitle=null;
            }
            GUI.enabled=previous;
        }

        private void DrawSunTooltip(float w,float h)
        {
            if (string.IsNullOrEmpty(sunTitle) || DraggingMap || game.CameraOwnsPointer)return;
            float width=444, height=sunHelp!=null?108:79;
            float ceiling=InspectionOpen && CanInspect ? SurveyCard(w,h).y-8 : h-177;
            float y=sunTipSource.y>h*.5f ? Mathf.Min(ceiling,sunTipSource.y-9)-height : sunTipSource.yMax+10;
            var r=new Rect(Mathf.Clamp(sunTipSource.center.x-width/2,14,w-width-14),Mathf.Clamp(y,12,h-height-12),width,height);
            if(sunTipSource.y>52 && sunTipSource.yMax<h-240 &&
                (sunTipSource.xMax<85 || sunTipSource.x>w-85))
            {
                r.x=sunTipSource.xMax<85 ? sunTipSource.xMax+12 : sunTipSource.x-12-r.width;
                r.y=Mathf.Clamp(sunTipSource.center.y-height*.5f,48,h-height-180);
            }
            if(Coastal && sunTipSource.x<RailEdge)
            {
                r.x=RailEdge+12;
                r.y=Mathf.Clamp(sunTipSource.center.y-height*.5f,10,h-height-10);
            }
            paint.Plaque(r,20,true);
            paint.Label(new Rect(r.x+17,r.y+8,r.width-30,29),sunTitle,19,Shine,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(r.x+17,r.y+37,r.width-32,27),sunDescription,15,White,TextAnchor.MiddleLeft);
            if (sunHelp!=null)
                paint.Label(new Rect(r.x+17,r.y+63,r.width-32,26),sunHelp,14,Silver,TextAnchor.MiddleLeft);
        }

        private void SunNotice(float w,float h,string text,Color? color)
        {
            if (text==null || !string.IsNullOrEmpty(sunTitle))return;
            float width=Mathf.Clamp(text.Length*8.4f+68,194,w-200);
            var r=new Rect((w-width)*.5f,InspectionOpen && CanInspect ? h-367 : h-213,width,35);
            Tint(new Rect(r.x-40,r.y-8,r.width+80,r.height+16),paint.Glint,Tone(0x020408,.95f));
            Box(r,Tone(0x0c1620,.9f));
            Tint(new Rect(r.x,r.yMax-1,r.width,2),paint.Glint,color??Shine);
            paint.Jewel(new Vector2(r.x+13,r.center.y),8,color??Shine);
            paint.Jewel(new Vector2(r.xMax-13,r.center.y),8,color??Shine);
            paint.Label(In(r,2),text,15,White);
        }

        private bool SunKey(Rect r,string word,bool on=false,bool active=true,float size=14)
        {
            bool hot=Hot(r) && active;
            bool pressed=Pressing(hot);
            paint.Plate(r,Warmth(r,hot),pressed,!active,on);
            var labelRect=r;
            if(pressed)labelRect.y+=1.5f;
            paint.Label(labelRect,word,size,!active?Ash:on||hot?Shine:White);
            return Click(r,active);
        }

        private static readonly Color[] Standards={Tone(0x62aaff),Tone(0xff664e),Tone(0xffce48),Tone(0x71de8c),
            Tone(0xc894ff),Tone(0xff9435),Tone(0x38e7da),Tone(0xfff8e0)};
        internal static Color TribeInk(Tribe tribe)=>(uint)tribe<Standards.Length ? Standards[(int)tribe] : Silver;

        private void DrawSunHeader(float w,float h)
        {
            var sim=game.Sim;
            var info=new Rect(-3,-3,244,51);
            paint.Plaque(info,16);
            paint.Emblem(new Rect(4,1,44,42));
            string place=IslandTitle(game.CurrentIsland);
            paint.Label(new Rect(51,2,107,38),place,21,White,TextAnchor.MiddleLeft,true);
            int count=sim.MyLivingCount+(sim.MyShaman.IsAlive?1:0);
            string head=sim.IsFourTribeMatch?$"{sim.MyLivingCount} / {sim.HousingCapacity(game.Sim.Viewer)}":count.ToString();
            paint.Jewel(new Vector2(157,22),10,ChartInk(sim.Viewer));
            paint.Label(new Rect(166,2,66,38),head,16,Silver);
            if (sim.IsFourTribeMatch)
            {
                ReadFollowerButton(info,null,FollowerGroup.All);
                Tip(info,"Housing","Followers and current housing capacity.","Shift + click to select all followers");
                var score=new Rect(w*.5f-137,-4,274,44);
                paint.Frieze(new Rect(w*.5f-182,-11,364,56));
                for(int i=0;i<4;i++)
                {
                    var tribe=(Tribe)i;
                    int population=game.TribePopulation(tribe);
                    Color tint=population==0?Ash:ChartInk(tribe);
                    var r=new Rect(score.x+5+66*i,0,65,36);
                    if(Hot(r))Box(r,Fade(tint,.12f));
                    paint.Orb(new Vector2(r.x+15,17),15,tint);
                    paint.Label(new Rect(r.x+23,0,39,34),population.ToString(),16,population==0?Ash:White);
                    if (i>0) Box(new Rect(r.x,6,1,21),Fade(Metal,.65f));
                    Tip(r,tribe==game.Sim.Viewer?"Your tribe":tribe.ToString(),sim.TribeDefeated(tribe)?"Tribe defeated":population==0?"No one in play":population==1?"One person on the island":population+" people on the island","Click for match statistics    [F5]");
                    if(Click(r))ShowLevelStatus=true;
                }
            }
            else if(sim.IsSkirmish)DrawSunObjective(w);
            else if(SunKey(new Rect(w*.5f-78,6,156,35),game.IsNetworkGuest?"Guest":game.IsNetworkHost?"Hosting":"LAN co-op"))
                ShowNetwork=true;

            DrawClock(w);
        }

        private void DrawClock(float w)
        {
            var sim=game.Sim;
            float start=w-232;
            if(Coastal)AmberBorder(new Rect(start-3,-7,244,51));
            else paint.Plaque(new Rect(start-3,-7,244,56),16);
            bool Key(Rect r,string text,bool on=false,bool enabled=true)=>
                Coastal?CoastKey(r,text,on,enabled):SunKey(r,text,on,enabled);
            int secs=sim.MatchTime/ClockTurnsPerSecond;
            paint.Label(new Rect(start+4,2,72,38),game.MatchPaused?"Paused":$"{secs/60:00}:{secs%60:00}",16,game.MatchPaused?Shine:White);
            var pause=new Rect(start+78,5,40,34);
            if (Key(pause,"",game.MatchPaused,game.CanPause)) game.ToggleSoloPause();
            if (game.MatchPaused)
            {
                for (int j=0;j<11;j++) Box(new Rect(pause.center.x-4+j,pause.center.y-7+j*.64f,1.5f,14-j*1.28f),Shine);
            }
            else for(int i=0;i<2;i++) Box(new Rect(pause.center.x-5+i*7,pause.center.y-6,3.7f,12),game.CanPause?Coastal?Fired:White:Ash);
            Tip(pause,"Pause",Room==null?"Press P to pause or resume solo play.":"The host can pause the match with P.");
            var guide=new Rect(start+121,5,33,34);
            if (Key(guide,"?",QueryActive))
            {
                if (sim.IsFourTribeMatch) BeginQuery();
                else ShowControls=true;
            }
            Tip(guide,"Help","Inspect a person, building or ability.","F1 opens the guide");
            if(Key(new Rect(start+157,5,68,34),"Menu"))
            {
                OpenSystemMenu();
            }
        }
    }
}
