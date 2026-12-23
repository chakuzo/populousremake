using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private const float InfernoWidth = 140;
        private bool showInfernoMenu, showNarrative, followersOpen, nearbyFollowers;
        private readonly List<string> narrativeLines=new();
        private int narrativeWidth;
        private string controlTip;
        private string previousTip;
        private float tipSince;
        private static readonly Color32 RuneGold = new Color32(231,179,63,255);
        private static readonly Color32 RuneLight = new Color32(251,215,95,255);
        private static readonly Color32 RuneShade = new Color32(159,93,25,255);
        private static readonly Color32 ChargeBlue = new Color32(103,111,223,255);
        private static readonly UnitRole[] FollowerButtons =
            {UnitRole.Brave, UnitRole.Warrior, UnitRole.Firewarrior, UnitRole.Preacher, UnitRole.Spy};
        private static readonly int[] BuildButtons={1,4,7,5,6,8,13,15,17};
        // Slots follow the spell silhouettes in the 800x600 Inferno framebuffer.
        // The first pair is centred. The network rune uses the spare slot in the bonus match.
        private static readonly int[,] InfernoRunes =
            {{13,16,0},{14,10,8},{4,11,15},{12,3,7},{5,6,19},{9,2,17}};

        private static readonly int[] BonusRunes = {18,20,21};
        private bool HasBonusRunes => game.BonusSpellRules || game.Sim.HeadShots(18)+game.Sim.HeadShots(20)+game.Sim.HeadShots(21)>0;

        // UI coordinates from the 640 by 480 reference. The spell grid scales with height.
        private const float RuneUnit=675f/480;
        private static float SnapRune(float value) => Mathf.Floor(value*RuneUnit*Scale)/Scale;
        private static Rect PanelRect(float x,float y,float w,float h) =>
            Rect.MinMaxRect(SnapRune(x+.01f),SnapRune(y+.01f),SnapRune(x+w+.01f),SnapRune(y+h+.01f));

        private Rect InfernoRuneRect(int row,int col)
        {
            float baseX=1.95f+32*col+(row==0 ? 16 : 0);
            float stride=HasBonusRunes ? 264f/7 : 44;
            float baseY=211.9f+row*stride;
            float left=SnapRune(baseX+(row==0 && col==1 ? .2f : 0)), top=SnapRune(baseY);
            return Rect.MinMaxRect(left,top,SnapRune(baseX+32)-1/Scale,SnapRune(baseY+stride)-1/Scale);
        }

        private static Rect InfernoBuildingRect(int slot)
        {
            float pixelScale=RuneUnit*Scale;
            int column=slot%2,row=slot/2;
            float x=Mathf.Floor(2.5f*pixelScale);
            float left=x+Mathf.Round(column*46*pixelScale);
            float right=x+Mathf.Round((column+1)*46*pixelScale);
            return Rect.MinMaxRect(left/Scale,SnapRune(206.9f+54*row),right/Scale,SnapRune(258.9f+54*row));
        }

        private static Rect InfernoMenuButton(float height)
        {
            float left=Mathf.Ceil(InfernoWidth*Scale);
            float top=Mathf.Floor((height-35)*Scale);
            float right=Mathf.Ceil((InfernoWidth+45)*Scale);
            // The 800-wide original has an odd-width tab, centred on a whole pixel.
            if (((int)left&1)!=0) right++;
            return Rect.MinMaxRect(left/Scale,top/Scale,right/Scale,height);
        }

        private sealed class IslandNotice
        {
            internal bool Worship;
            internal int Spell;
            internal TribalFight Battle;
            internal SimUnit Attacker, Defender;
            internal Tribe Enemy;
            internal Vector2 Position;
            internal readonly int FirstFrame=Time.frameCount;
            internal readonly float Appeared=Time.unscaledTime;
            private readonly float opened=Time.time;

            // Reports age during play, independently of simulation speed.
            // Enhanced Edition holds their timers while the island is paused.
            internal bool Expired => Time.time-opened>=(Spell>0 ? 10f : 2500f/60f);

            internal bool Tracks(TribalFight fight)
            {
                if (Battle==fight) return true;
                return fight.Anchor==Defender && fight.Attackers.Contains(Attacker) ||
                       fight.Anchor==Attacker && fight.Attackers.Contains(Defender);
            }
        }
        private readonly List<IslandNotice> islandNotices=new();
        private readonly List<IslandNotice> ongoingBattles=new();
        private readonly HashSet<TribalFight> currentBattles=new();
        private int lastNoticeScan=-1;
        private int previousWorshipTribes;

        private void ScanIslandNotices()
        {
            if (lastNoticeScan==game.Sim.TickNumber) return;
            lastNoticeScan=game.Sim.TickNumber;
            islandNotices.RemoveAll(notice=>notice.Expired);
            ScanWorshipNotice();
            currentBattles.Clear();
            for (int i=0;i<=game.Sim.MyPeopleCount;i++)
            {
                var fighter=game.UnitAt(i);
                var battle=fighter.TribalFight;
                if (!fighter.IsAlive || battle==null || !currentBattles.Add(battle)) continue;
                var anchor=battle.Anchor;
                var site=new Vector2(anchor.X,anchor.Z);
                IslandNotice previous=null;
                foreach (var active in ongoingBattles)
                    if (active.Tracks(battle)) {previous=active;break;}
                if (previous!=null)
                {
                    previous.Battle=battle;
                    previous.Position=site;
                    continue;
                }
                var report=new IslandNotice {Battle=battle,Attacker=battle.Attackers[0],Defender=anchor,
                    Position=site,Enemy=anchor.Tribe==game.Sim.Viewer ? battle.Challengers : anchor.Tribe};
                ongoingBattles.Add(report);
                var screen=game.Rig.Camera.WorldToScreenPoint(game.WorldPoint(site.x,site.y));
                if (screen.z<=0 || screen.x<PixelWidth || screen.x>=Screen.width || screen.y<0 || screen.y>=Screen.height)
                {
                    if(Coastal)RememberReport(new IslandReport(IslandEvent.Fight,game.Sim.TickNumber,report.Enemy,site.x,site.y));
                    else islandNotices.Add(report);
                }
            }
            for (int i=ongoingBattles.Count-1;i>=0;i--)
            {
                var notice=ongoingBattles[i];
                if (currentBattles.Contains(notice.Battle)) continue;
                // A shove can break the formation while the same two opponents
                // are still pursuing one another. It is still the same encounter.
                if (notice.Attacker.IsAlive && notice.Defender.IsAlive &&
                    (notice.Attacker.AttackTarget==notice.Defender || notice.Defender.AttackTarget==notice.Attacker)) continue;
                notice.Attacker=notice.Defender=null;
                notice.Battle=null;
                ongoingBattles.RemoveAt(i);
            }
        }

        private void ScanWorshipNotice()
        {
            var head=game.Sim.FirestormHead;
            int tribes=(head?.PrayingTribes ?? 0)&14;
            int arrived=tribes&~previousWorshipTribes;
            previousWorshipTribes=tribes;
            if (arrived==0 || islandNotices.Exists(notice=>notice.Worship)) return;
            // Separate groups praying at the same head share its report. The
            // colour records the first enemy worshipper, including a lone Brave.
            var tribe=(arrived&8)!=0 ? Tribe.Matak : (arrived&4)!=0 ? Tribe.Chumara : Tribe.Dakini;
            if(Coastal)RememberReport(new IslandReport(IslandEvent.Prayer,game.Sim.TickNumber,tribe,head.X,head.Z));
            else islandNotices.Add(new IslandNotice {Worship=true,Enemy=tribe,Position=new Vector2(head.X,head.Z)});
        }

        internal void ReportRivalSpell(Tribe owner,int model,float x,float z)
        {
            if (owner==game.Sim.Viewer || model is not (>=3 and <=5 or 7 or 8 or >=10 and <=16)) return;
            islandNotices.Add(new IslandNotice {Spell=model,Enemy=owner,Position=new Vector2(x,z)});
        }

        internal void VisitMapLocation(Vector2 target)
        {
            game.StopCameraFollow();
            if (WorldView) PanGlobe(target);
            else if(Coastal)game.Rig.Jump(target.x,target.y);
            else game.Rig.Center(target.x,target.y);
        }

        private Rect NoticeSlot(Rect menu,int index,float bottom)
        {
            float Top(int row) => Mathf.Ceil(Screen.height-(row+1)*36*Scale-row*.5f-.001f)/Scale;
            // Worship uses the taller raised-hands glyph and an even-height tab.
            float height=islandNotices[index].Worship ? 2*Mathf.Ceil(Screen.height*18f/480)/Scale :
                (index==0 ? menu.y : Top(index))-Top(index+1);
            return Rect.MinMaxRect(menu.x,bottom-height,menu.xMax,bottom);
        }

        private static Rect FallingNotice(Rect tab,IslandNotice notice)
        {
            int age=Mathf.Min(Time.frameCount-notice.FirstFrame,Mathf.FloorToInt((Time.unscaledTime-notice.Appeared)*60));
            if (age>=20 || tab.y<=0) return tab;
            // The original drops a new report from the top of the display and
            // rebounds once. Its per-frame acceleration scales with display height.
            float top=0, floor=tab.y*Scale, speed=Screen.width/40f+3, gravity=Screen.height/48f;
            for (int frame=0;frame<age;frame++)
            {
                top+=speed;
                if (top>=floor)
                {
                    top=floor;
                    speed*=-.25f;
                }
                speed+=gravity;
            }
            tab.y=Mathf.Round(top)/Scale;
            return tab;
        }

        private bool DrawMessageTab(Rect tab,IslandNotice notice=null)
        {
            bool report=notice!=null, worship=notice?.Worship==true;
            bool spell=notice?.Spell>0;
            bool hover=tab.Contains(Event.current.mousePosition);
            bool clicked=RuneButton(tab,false,true,null,
                article:spell ? SpellArticle((IslandSpell)notice.Spell) : worship ? 6 : report ? 65 : 0,frame:hover ? 996 : 1005);
            if (hover) worldControlHint=spell ? 957 : worship ? 959 : report ? 958 : 954;
            if (report)
            {
                // The strip sits three display pixels inside the sides. Its baseline
                // scales with the tab while its five-pixel depth stays fixed.
                int depth=worship ? Mathf.RoundToInt(Screen.height/120f) : 5;
                int offset=worship ? Mathf.RoundToInt(tab.height*Scale)-depth-3 : Mathf.RoundToInt(36*Scale*.92f)-depth;
                var strip=new Rect(tab.x+3/Scale,tab.y+offset/Scale,tab.width-6/Scale,depth/Scale);
                Color32 border=notice.Enemy switch {Tribe.Dakini=>new Color32(165,16,0,255),
                    Tribe.Matak=>new Color32(35,139,79,255),_=>new Color32(223,155,31,255)};
                Color32 fill=notice.Enemy switch {Tribe.Dakini=>new Color32(171,63,0,255),
                    Tribe.Matak=>new Color32(127,119,87,255),_=>border};
                Fill(strip,border);
                Fill(Inset(strip,1/Scale),fill);
            }
            var glyph=spell ? game.Art.GetSpellIcon((IslandSpell)notice.Spell,true,false) :
                game.Art.PanelTile(worship ? 172 : report ? 176 : 171);
            if (glyph)
            {
                float x=Mathf.Floor((tab.width*Scale-glyph.width)*.5f+.001f);
                float pixels=report && !worship ? Mathf.Floor(36*Scale+.001f) : tab.height*Scale;
                float y=Mathf.Floor((pixels-glyph.height-(report ? 0 : 1))*.5f+.001f);
                GUI.DrawTexture(new Rect(tab.x+x/Scale,tab.y+y/Scale,glyph.width/Scale,glyph.height/Scale),glyph);
            }
            var corner=report ? game.Art.PanelTile(177) : null;
            if (corner)
                GUI.DrawTexture(new Rect(tab.xMax-(corner.width+1)/Scale,tab.y,corner.width/Scale,corner.height/Scale),corner);
            return clicked;
        }

        private bool NoticeTabContains(Rect menu,Vector2 point)
        {
            if (point.x<menu.x || point.x>=menu.xMax || point.y>=menu.y) return false;
            float bottom=menu.y;
            for (int i=0;i<islandNotices.Count;i++)
            {
                var slot=NoticeSlot(menu,i,bottom);
                if (FallingNotice(slot,islandNotices[i]).Contains(point)) return true;
                bottom=slot.y;
            }
            return false;
        }

        private bool RuneButton(Rect rect, bool selected, bool enabled, string tip, bool spellFace = false, int article = 63, int frame = 0)
        {
            var screen = Event.current;
            if ((spellFace || frame!=0) && game.Art.PanelTile(821))
                game.Art.DrawRuneFrame(rect,frame!=0 ? frame : selected ? 839 : GUI.enabled && rect.Contains(screen.mousePosition) ? 830 : 821,Scale);
            else DrawButtonFrame(rect,selected,true,spellFace);
            if (rect.Contains(screen.mousePosition)) controlTip = tip;
            if (QueryHit(rect,article)) return false;
            return enabled && GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        internal void OpenInfernoTab(int index)
        {
            followersOpen=index==2;
            BuildingsOpen=index==0;
            game.CloseSettlementInspection();
            game.CancelTargeting();
        }

        private void DrawInfernoPanel(float height)
        {
            controlTip = null;
            worldControlHint=-1;
            DrawPanelStone(new Rect(0,0,InfernoWidth,height),706);
            DrawSideSection(109,94,706);
            DrawSideSection(203,height/RuneUnit-203,712);
            GUI.BeginGroup(new Rect(0,0,InfernoWidth,121));
            DrawMap(MapRect);
            if (MapRect.Contains(Event.current.mousePosition)) worldControlHint=753;
            GUI.EndGroup();
            for (int i=0; i<3; i++)
            {
                var tab=PanelRect(i==0 ? 0 : i==1 ? 31.5f : 63.5f,85.6f,i==1 ? 34 : 33.5f,27);
                bool active = i == 2 ? followersOpen : !followersOpen && (i == 0 ? BuildingsOpen : !BuildingsOpen);
                if (tab.Contains(Event.current.mousePosition)) worldControlHint=754+i;
                if (RuneButton(tab,active,true,null,article:71+i,frame:active ? 758 : 740))
                {
                    OpenInfernoTab(i);
                }
                var icon=game.Art.PanelTile(676+i*2+(tab.Contains(Event.current.mousePosition) ? 1 : 0));
                if (icon) GUI.DrawTexture(PanelRect(i==0 ? 4 : i==1 ? 36.5f : 69,90,icon.width,icon.height),icon);
            }
            float statusPixel=RuneUnit*Scale;
            float portraitWidth=Mathf.Floor(30*statusPixel);
            float portraitLeft=Mathf.Ceil(50*statusPixel)-Mathf.Floor(portraitWidth*.5f)-Mathf.Round(3.3f*statusPixel);
            var portrait=new Rect(portraitLeft/Scale,SnapRune(113.75f),portraitWidth/Scale,Mathf.Floor(35.5f*statusPixel)/Scale);
            int portraitFrame=portrait.Contains(Event.current.mousePosition) ? 722 : 713;
            if (!QueryActive && game.Sim.MyShaman.IsAlive && RightPressed(portrait)) game.FocusShaman();
            if (portrait.Contains(Event.current.mousePosition)) worldControlHint=759;
            if (RuneButton(portrait,game.IsSelected(0),game.Sim.MyShaman.IsAlive,null,article:67,frame:portraitFrame))
                game.Select(UnitRole.Shaman);
            Fill(new Rect(portrait.x+2/Scale,portrait.y+2/Scale,portrait.width-5/Scale,portrait.height-5/Scale),new Color32(11,15,11,255));
            if (game.Sim.MyShaman.IsAlive && Event.current.type==EventType.Repaint)
                game.DrawShamanPortrait(new Vector2(portrait.center.x-1/Scale,portrait.yMax-5/Scale),RuneUnit);
            var scope=PanelRect(5.65f,122,22.6f,17.75f);
            bool scopeHover=scope.Contains(Event.current.mousePosition);
            game.Art.DrawRuneFrame(scope,scopeHover ? 722 : 713,Scale);
            if (scopeHover) worldControlHint=758;
            if (!QueryHit(scope,66) && GUI.Button(scope,GUIContent.none,GUIStyle.none))
                nearbyFollowers = !nearbyFollowers;
            var globe = game.Art.PanelTile((nearbyFollowers ? 877 : 875)+(scopeHover ? 1 : 0));
            if (globe) GUI.DrawTexture(PanelRect(8.5f,122.8f,globe.width,globe.height),globe);
            var help=PanelRect(63.5f,113.75f,13,12);
            if (help.Contains(Event.current.mousePosition)) worldControlHint=965;
            if (RuneButton(help,QueryActive,true,null,article:68,frame:1005)) BeginQuery();
            GUI.DrawTexture(PanelRect(67.5f,116.5f,4,6),game.Art.PanelTile(105));
            var shamanLife=new Rect(SnapRune(63.5f),SnapRune(126),Mathf.Floor(10.5f*statusPixel)/Scale,Mathf.Floor(21.6f*statusPixel)/Scale);
            if (shamanLife.Contains(Event.current.mousePosition)) worldControlHint=968;
            QueryHit(shamanLife,67);
            DrawVerticalMeter(shamanLife,(float)game.Sim.MyShaman.Life/Mathf.Max(1,game.Sim.MyShaman.MaxLife),Color.white);
            DrawEnemyFlags();

            if (game.SelectionCount == 1 && game.SelectedUnit.InGuardTower)
            {
                var station = new Rect(3,216,130,46);
                if (RuneButton(station,false,true,"Order the selected guard outside"))
                    game.Sim.Orders.OrderExitTower(game.SelectedUnit);
                GUI.DrawTexture(new Rect(6,219,29,38),game.Art.GetPortrait(game.Selected),ScaleMode.ScaleToFit);
                Inscription(new Rect(37,221,92,35),"Leave tower",true);
            }
            else
            {
                int total=game.Sim.MyLivingCount;
                var population=new Rect(0,SnapRune(152.8f),Mathf.Floor(15*statusPixel)/Scale,Mathf.Floor(36*statusPixel)/Scale);
                ReadFollowerButton(population,null,FollowerGroup.All);
                game.Art.DrawRuneFrame(population,1005,Scale);
                var life=new Rect(population.x+4/Scale,population.y+4/Scale,population.width-8/Scale,population.height-16/Scale);
                int capacity=game.Sim.HousingCapacity(game.Sim.Viewer);
                int people=total+(game.Sim.MyShaman.IsAlive ? 1 : 0);
                float seconds=(game.Sim.TickNumber+game.RenderTurnFraction)/IslandSimulation.TicksPerSecond;
                float pulse=Mathf.Repeat(seconds,1f);
                bool fullWarning=people>=capacity && (seconds<5 || pulse>=.5f || ((int)(pulse*16)&1)==0);
                Color32 ink=fullWarning ? new Color32(255,37,0,255) : new Color32(47,171,99,255);
                DrawVerticalMeter(life,(float)people/capacity,ink,Color.white);
                int shown=nearbyFollowers ? game.FollowerCount(null,FollowerGroup.All,true) : total;
                game.Art.DrawFollowerCount(population,shown,Scale,nearbyFollowers);
                if (population.Contains(Event.current.mousePosition)) worldControlHint=761;
                for (int i=0; i<FollowerButtons.Length; i++)
                {
                    var role=FollowerButtons[i];
                    int owned=game.FollowerCount(role,FollowerGroup.All,false);
                    if (owned==0) continue;
                    int count=nearbyFollowers ? game.FollowerCount(role,FollowerGroup.All,true) : owned;
                    var button=Rect.MinMaxRect(SnapRune(15.5f+i*16.35f),population.y,
                        SnapRune(30.5f+i*16.35f),population.yMax);
                    game.Art.DrawRuneFrame(button,1005,Scale);
                    if (button.Contains(Event.current.mousePosition)) worldControlHint=762+i;
                    ReadFollowerButton(button,role,FollowerGroup.All);
                    var badge=game.Art.PanelTile(666+i*2+(button.Contains(Event.current.mousePosition) ? 1 : 0));
                    if (badge) GUI.DrawTexture(PanelRect(16.5f+i*16.35f,155,badge.width,badge.height),badge);
                    if (count>0) game.Art.DrawFollowerCount(button,count,Scale,nearbyFollowers);
                }
            }
            DrawChargeMeter(PanelRect(3.5f,190,92,12.7f));

            if (followersOpen) DrawFollowerTable();
            else if (BuildingsOpen)
            {
                for (int i=0; i<BuildButtons.Length; i++)
                {
                    int model=BuildButtons[i];
                    var rect=InfernoBuildingRect(i);
                    bool selected=game.PlacingHut && game.SettlementModel==model;
                    if (!QueryActive && RightPressed(rect)) FindBuilding(model);
                    int frame=selected ? 812 : rect.Contains(Event.current.mousePosition) ? 803 : 794;
                    if (rect.Contains(Event.current.mousePosition)) worldControlHint=768+i;
                    if (RuneButton(rect,selected,true,null,article:BuildingArticle(model),frame:frame))
                    {
                        if (Event.current.shift || UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed==true)
                            game.SendSelectedToNearestSettlement(model);
                        else game.SelectSettlementPlan(model);
                    }
                    var icon=game.Art.GetSettlementIcon(model,selected);
                    if (icon)
                    {
                        float width=Mathf.Round(icon.width*RuneUnit*Scale);
                        float heightPx=Mathf.Round(icon.height*RuneUnit*Scale);
                        var face=new Rect(rect.x+Mathf.Ceil((rect.width*Scale-width)*.5f-.001f)/Scale,
                            rect.y+Mathf.Ceil((rect.height*Scale-heightPx)*.5f-.001f)/Scale,width/Scale,heightPx/Scale);
                        GUI.DrawTexture(face,icon);
                    }
                }
            }
            else
            {
                for (int row=0; row<6; row++)
                for (int col=0; col<3; col++)
                {
                    int model=InfernoRunes[row,col];
                    if (model==0 || game.Sim.SpellCapacity(model)==0) continue;
                    if (model==9 && !game.BonusSpellRules && game.Sim.SpellShots(9)==0 && !game.Sim.IsChargingSpell(9)) continue;
                    var rect=InfernoRuneRect(row,col);
                    DrawInfernoRune(rect,(IslandSpell)model);
                }
                if (HasBonusRunes)
                    for (int i=0;i<BonusRunes.Length;i++)
                        if (game.Sim.HeadShots(BonusRunes[i])>0)
                            DrawInfernoRune(InfernoRuneRect(6,i),(IslandSpell)BonusRunes[i]);
            }
            var menu=InfernoMenuButton(height);
            ScanIslandNotices();
            float noticeBottom=menu.y;
            for (int i=0;i<islandNotices.Count;i++)
            {
                var slot=NoticeSlot(menu,i,noticeBottom);
                var tab=FallingNotice(slot,islandNotices[i]);
                if (tab.yMax<=0) break;
                if (!QueryActive && (Event.current.shift || UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed==true) && RightPressed(tab))
                {
                    islandNotices.RemoveAt(i--);
                    continue;
                }
                noticeBottom=slot.y;
                if (DrawMessageTab(tab,islandNotices[i])) VisitMapLocation(islandNotices[i].Position);
            }
            if (DrawMessageTab(menu))
            {
                HoldMenuPause();
                narrativeWidth=0;
                showNarrative=true;
            }
            if (!DialogOpen && !WorldView)
            {
                DrawHeadPrayer(game.Sim.FirestormHead,WorshipSite.Firestorm);
                DrawSchoolTraining();
                DrawBuildingQuery();
                DrawVehiclePanel();
                DrawPersonQuery();
            }
        }

        private void DrawVerticalMeter(Rect rect,float fraction,Color fillColour,Color? background=null)
        {
            game.Art.DrawRuneFrame(rect,1014,Scale);
            var inside=Inset(rect,2/Scale);
            Fill(inside,background ?? new Color32(11,15,11,255));
            float h=Mathf.Floor(inside.height*Scale*Mathf.Clamp01(fraction)+.0001f)/Scale;
            Fill(new Rect(inside.x,inside.yMax-h,inside.width,h),fillColour);
        }

        private static int SectionTop(float top) => Mathf.FloorToInt(top*RuneUnit*Scale+.51f);

        private void DrawSideSection(float top,float height,int material)
        {
            var rect=PanelRect(0,top,100,height);
            var stone=game.Art.PanelTile(material);
            if (!stone || Event.current.type!=EventType.Repaint) return;
            rect.yMin=SectionTop(top)/Scale;
            float repeats=rect.height*Scale/stone.height;
            GUI.DrawTextureWithTexCoords(rect,stone,new Rect(0,1-repeats,rect.width*Scale/stone.width,repeats));
            for (int i=0; i<5; i++)
            {
                var tile=game.Art.PanelTile(material-5+i);
                if (!tile) continue;
                float w=tile.width/Scale,h=tile.height/Scale;
                var area=i switch {
                    0=>new Rect(rect.x,rect.y,w,h), 1=>new Rect(rect.xMax-w,rect.y,w,h),
                    2=>new Rect(rect.x+8/Scale,rect.y,rect.width-16/Scale,h),
                    3=>new Rect(rect.x,rect.y+8/Scale,w,rect.height-8/Scale),
                    _=>new Rect(rect.xMax-w,rect.y+8/Scale,w,rect.height-8/Scale)};
                GUI.DrawTexture(area,tile);
            }
        }

        private void DrawInfernoRune(Rect rect,IslandSpell spell)
        {
            int model=(int)spell, shots=Charges(spell), cap=game.Sim.SpellCapacity(model);
            bool armed=game.Targeting && game.ArmedSpell==spell;
            bool ready=shots>0 && game.Sim.MyShaman.IsAlive && !game.Sim.SkirmishEnded;
            bool charging=game.Sim.IsChargingSpell(model);
            var input=Event.current;
            bool oneOff=model is 18 or 20 or 21;
            if (!QueryActive && !oneOff && GUI.enabled && input.type==EventType.MouseDown && input.button==1 && rect.Contains(input.mousePosition))
            {
                var keys=UnityEngine.InputSystem.Keyboard.current;
                if (input.control || keys?.ctrlKey.isPressed==true)
                    game.Sim.Orders.FocusSpellCharging(model);
                else if (input.shift || keys?.shiftKey.isPressed==true)
                    game.Sim.Orders.SetAllSpellCharging(!charging,game.BonusSpellRules || game.Sim.SpellShots(9)>0 || game.Sim.IsChargingSpell(9));
                else game.Sim.Orders.SetSpellCharging(model,!charging);
                input.Use();
            }
            if (rect.Contains(input.mousePosition))
                worldControlHint=model switch {18=>885,19=>830,20=>887,21=>886,_=>812+model};
            if (RuneButton(rect,armed,ready,null,spellFace:true,article:SpellArticle(spell)))
            {
                if (spell==IslandSpell.Lightning) game.ToggleLightning();
                else if (spell==IslandSpell.LandBridge) game.ToggleSpell();
                else game.ToggleSkirmishSpell(spell);
            }
            var glyph=game.Art.GetSpellIcon(spell,charging || shots>0,armed);
            float faceHeight=rect.height+1/Scale;
            float verticalUnit=faceHeight/44;
            float Pixel(float value) => Mathf.Round(value*Scale)/Scale;
            if (glyph)
            {
                var icon=new Rect(Pixel(rect.x+RuneUnit),Pixel(rect.y+9*verticalUnit),
                    Pixel(glyph.width*RuneUnit),Pixel(glyph.height*verticalUnit));
                GUI.DrawTexture(icon,glyph);
            }
            for (int i=0; i<cap; i++)
            {
                var gem=game.Art.PanelTile(i<shots ? 54 : 55);
                float step=cap<=2 ? 10 : 5;
                float start=cap==1 ? 12.5f : cap==4 ? 5 : 7.5f;
                var pip=new Rect(Pixel(rect.x+(start+i*step)*RuneUnit),Pixel(rect.y+2*verticalUnit),
                    Pixel(4*RuneUnit),Pixel(6*verticalUnit));
                if (gem) GUI.DrawTexture(pip,gem);
            }
            if (charging)
            {
                float Up(float value) => Mathf.Ceil(value*Scale-.001f)/Scale;
                var bar=Rect.MinMaxRect(rect.x+Up(2*RuneUnit),rect.y+Up(34*verticalUnit),
                    rect.xMax-Up(3*RuneUnit),rect.y+Up(39*verticalUnit));
                game.Art.DrawRuneFrame(bar,1014,Scale);
                if (Event.current.type==EventType.Repaint) DrawChargeBalance(Inset(bar,1/Scale),model);
            }
        }

        private void DrawChargeBalance(Rect inside,int model)
        {
            var (mana,cost)=game.Sim.SpellChargeBalance(model);
            int width=Mathf.RoundToInt(inside.width*Scale);
            if (width<=0 || cost<width) return;
            // The gold bands show progress between blue pixels. Each band
            // starts at the left edge and is partly covered by the next one.
            int step=cost/width, fine=step/width;
            int gold;
            if (fine>=width)
            {
                int smallest=fine/width;
                int units, faint;
                if (smallest>=width)
                {
                    int shade=mana%smallest*width/smallest;
                    Fill(new Rect(inside.x,inside.y,shade/Scale,inside.height),new Color32(191,147,39,255));
                    units=mana/smallest;
                    faint=units%width;
                    units/=width;
                }
                else
                {
                    units=mana/fine;
                    faint=mana%fine*width/fine;
                }
                Fill(new Rect(inside.x,inside.y,faint/Scale,inside.height),new Color32(219,179,63,255));
                gold=Mathf.Max(units%width,units/width%width);
            }
            else gold=mana%step*width/step;
            Fill(new Rect(inside.x,inside.y,gold/Scale,inside.height),new Color32(251,215,95,255));
            int blue=mana*width/cost;
            Fill(new Rect(inside.x,inside.y,blue/Scale,inside.height),ChargeBlue);
        }

        private void DrawInfernoTooltip(float width,float height)
        {
            string tip=controlTip;
            if (tip==null)
            {
                previousTip=null;
                DrawWorldHint();
                return;
            }
            lastWorldHint=-1;
            if (tip!=previousTip) { previousTip=tip; tipSince=Time.unscaledTime; }
            if (tip==null || Time.unscaledTime-tipSince<.35f) return;
            var lines=tip.Split('\n');
            var pointer=Event.current.mousePosition;
            var box=new Rect(Mathf.Clamp(pointer.x+12,4,width-172),Mathf.Clamp(pointer.y+21,4,height-38),168,lines.Length*15+6);
            Fill(box,RuneLight); Fill(Inset(box,1),new Color32(141,80,26,255));
            for (int i=0; i<lines.Length; i++) Inscription(new Rect(box.x+3,box.y+3+i*15,box.width-6,15),lines[i],true);
        }

        private void DrawNarrative()
        {
            float p=1/Scale;
            int viewLeft=Mathf.CeilToInt(InfernoWidth*Scale);
            int width=Mathf.Max(1,(Screen.width-viewLeft)*5/8);
            int left=(Screen.width+viewLeft-width)/2-1;
            int top=Screen.height/30;
            if (narrativeWidth!=width)
            {
                narrativeWidth=width;
                narrativeLines.Clear();
                string body=LoadEnglishBook()?.Hint(715);
                string line="";
                foreach (string word in (body ?? "The level narrative could not be read.").Split(' '))
                {
                    string next=line.Length==0 ? word : line+" "+word;
                    if (line.Length>0 && game.Art.NarrativeWidth(next)>width)
                    {
                        narrativeLines.Add(line);
                        next=word;
                    }
                    line=next;
                }
                narrativeLines.Add(line);
            }
            int textTop=top+24;
            int buttonY=textTop+narrativeLines.Count*19+22+Screen.height/40;
            var box=new Rect((left-32)*p,top*p,(width+64)*p,(buttonY-top+37)*p);
            var tint=GUI.color;
            GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*.35f);
            DrawPanelStone(box,700);
            GUI.color=tint;
            for (int i=0;i<narrativeLines.Count;i++)
            {
                var row=new Rect(left*p,(textTop+i*19)*p,width*p,19*p);
                if (!game.Art.DrawNarrativeLine(row,narrativeLines[i],p))
                    Text(row,narrativeLines[i],14,Paper);
            }
            var ok=new Rect(left*p,buttonY*p,64*p,26*p);
            bool close=RuneButton(ok,false,true,null,frame:ok.Contains(Event.current.mousePosition) ? 830 : 821);
            ok.y-=p;
            if (!game.Art.DrawVerdictLine(ok,"OK",p)) Inscription(ok,"OK",true);
            if (close) showNarrative=false;
        }

        private void DrawInfernoMenu(float width,float height)
        {
            var box=new Rect((width-230)/2,(height-255)/2,230,312);
            DrawPanelStone(box,700);
            Inscription(new Rect(box.x+10,box.y+6,210,22),"Quick menu",true);
            if (SystemButton(new Rect(box.x+10,box.y+32,210,27),"Resume")) showInfernoMenu=false;
            bool alreadyPaused=game.SoloPaused && !pausedForSystemMenu;
            if (SystemButton(new Rect(box.x+10,box.y+62,210,27),alreadyPaused?"Unpause":"Pause"))
            {
                if(alreadyPaused)game.ToggleSoloPause();
                else pausedForSystemMenu=false;
                showInfernoMenu=false;
            }
            if (SystemButton(new Rect(box.x+10,box.y+92,210,27),"Controls")) { showInfernoMenu=false; ShowControls=true; }
            if (SystemButton(new Rect(box.x+10,box.y+122,210,27),"Choose map")) { showInfernoMenu=false; ShowModeSwitch=true; }
            if (SystemButton(new Rect(box.x+10,box.y+152,210,27),"Restart Inferno"))
            {
                showInfernoMenu=false;
                OpenSystemMenu();
                systemPage=SystemPage.Restart;
            }
            if (SystemButton(new Rect(box.x+10,box.y+182,210,27),game.BonusSpellRules ? "New match · original spells" : "New match · bonus spells"))
            { showInfernoMenu=false; game.SwitchSoloMode(true,!game.BonusSpellRules); }
            if (SystemButton(new Rect(box.x+10,box.y+212,210,27),"Encyclopaedia")) { showInfernoMenu=false; OpenArticle(0); }
            DrawInfernoSaveButtons(box);
            if(SystemButton(new Rect(box.x+10,box.y+274,210,26),"Game menu  Esc"))
            {
                showInfernoMenu=false;
                OpenSystemMenu();
            }
        }
    }

    public sealed partial class IslandSession
    {
        internal int TribePopulation(Tribe tribe)
        {
            if (Sim.OnShores) return Sim.TribePopulation(tribe);
            if (tribe==Sim.Viewer) return Sim.MyLivingCount+(Sim.MyShaman.IsAlive ? 1 : 0);
            int count=0;
            foreach (var unit in Sim.OtherPeople) if (unit.Tribe==tribe && unit.IsAlive && !unit.IsGhost) count++;
            return count;
        }

    }
}
