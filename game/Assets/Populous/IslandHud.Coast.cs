using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    // The seals share a transparent sheet. Unlike the plate the ink is tinted
    // at draw time, including the glyph on the actual targeting cursor.
    internal static class CoastArt
    {
        private static Texture2D seals;
        internal static int Rune(int id) => id switch
        {
            13=>12, 16=>13, 14=>14, 10=>15, 8=>16, 4=>17, 11=>18, 15=>19,
            12=>20, 3=>21, 7=>22, 5=>23, 6=>24, 19=>25, 2=>26, 17=>27,
            9=>42, 18=>43, 20=>44, 21=>45, _=>1
        };

        internal static void Seal(Rect r,int index,Color ink,float part=1)
        {
            if(!Painting || part<=0 || r.width<=0 || r.height<=0 || ink.a<=0)return;
            if(!seals)seals=Resources.Load<Texture2D>("CoastSeals");
            const float u=.125f, trim=1.5f/1536;
            var uv=new Rect((index%8)*u+trim,(7-index/8)*u+trim,(u-2*trim)*part,u-2*trim);
            var old=GUI.color;
            GUI.color=ink;
            GUI.DrawTextureWithTexCoords(r,seals,uv);
            GUI.color=old;
        }
    }

    internal sealed partial class IslandHud
    {
        // Keep the short teaching islands' separate objective controls. The
        // island battle uses the 198 by 720 layout from the village study.
        private bool Coastal=>Modern && game.Sim?.IsFourTribeMatch==true;
        private Texture2D coastPanel;
        private static float RailHeight=>Screen.height/Scale/720;
        private static float RailScale=>Mathf.Min(RailHeight,Screen.width/Scale*.207f/198);
        private static float RailEdge=>RailScale*198;
        internal static float RailFraction=>RailEdge*Scale/Screen.width;
        private int CurrentTurnsPerSecond=>Room==null?IslandSimulation.TicksPerSecond:ShoreLobby.TurnsPerSecond(Room.Lobby.Speed);
        private int ClockTurnsPerSecond=>Room==null?IslandSimulation.TicksPerSecond:ShoreLobby.NormalTurnsPerSecond;
        private static Rect Rail(float x,float y,float w,float h)=>
            new(x*RailScale,y*RailHeight,w*RailScale,h*RailHeight);

        private static Rect ShamanFace=>Rail(60,173,53,51);
        internal bool GuardPortrait(Vector2 pixel)=>Coastal && (game.CanEscort || game.CanRallyToShaman) &&
            !game.Sim.SkirmishEnded && ShamanFace.Contains(pixel/Scale);

        private static readonly int[] CoastRunes={13,16,14,10,8,4,11,15,12,3,7,5,6,19,2,17};
        private static readonly int[] RareRunes={9,20,21,18};
        private static readonly int[] ActivitySeals={33,34,36,37,35,38,39};
        private static readonly FollowerGroup[] Activities={
            FollowerGroup.Selected,FollowerGroup.Idle,FollowerGroup.Fighting,FollowerGroup.InBuildings,
            FollowerGroup.Working,FollowerGroup.InBoats,FollowerGroup.InBalloons};
        private static readonly string[] ActivityNames={"Selected","Idle","Fighting","In huts","Working","In boats","In balloons"};
        private static readonly string[] Ledgers={"Build","Spells","Tribe"};
        private static readonly Color Fired=Tone(0x391d11),Bone=Tone(0xffe9aa),Burnished=Tone(0xdba45a);

        private static void Stamp(Rect cell,int glyph,float size,bool pale=false,float alpha=1)
        {
            if(!Painting)return;
            Rect mark=Centre(cell.center,size);
            mark.y+=1.22f*RailScale;
            CoastArt.Seal(mark,glyph,Fade(pale?Fired:Bone,alpha*.9f));
            mark.y-=1.22f*RailScale;
            CoastArt.Seal(mark,glyph,Fade(pale?Bone:Fired,alpha));
        }

        private static void Plate(Rect r,bool active,bool dim=false,bool bright=false)
        {
            if(!Painting)return;
            bool hot=Hot(r);
            int frame=active?50:dim&&!hot?51:hot||bright?49:48;
            CoastArt.Seal(r,frame,Color.white);
            if(hot || active)Rim(In(r,2),Fade(Shine,hot?.86f:.63f),1.1f);
        }

        private SimUnit panelOwner;
        private int panelCount;
        internal float RosterLeftEdge => Coastal ? RailEdge*Scale : PixelWidth;

        // Clicking within the ledger changes the selection without navigating
        // away from it. Direct selections on the island still open their tools.
        private void KeepLedgerOpen()
        {
            panelCount=game.SelectionCount;
            panelOwner=panelCount==0?null:game.SelectedUnit;
        }

        internal void ShowOrdersForSelection(bool force=false)
        {
            if(!Coastal || game.SelectionBox.HasValue)return;
            int n=game.SelectionCount;
            var primary=n>0?game.SelectedUnit:null;
            if(!force && panelOwner==primary && panelCount==n)return;
            panelOwner=primary;
            panelCount=n;
            if(primary==null || !force && (game.PlacingHut||game.Targeting))return;
            if(primary.Role!=UnitRole.Shaman && primary.Role!=UnitRole.Brave)return;
            BuildingsOpen=primary.Role==UnitRole.Brave;
            followersOpen=false;
        }

        private void DrawCoast(float w,float h)
        {
            ShowOrdersForSelection();
            if(!coastPanel)coastPanel=Resources.Load<Texture2D>("CoastPanel");
            Tint(Rail(0,0,198,720),coastPanel,Color.white);
            DrawSunCompass(h);
            if(Spectating && game.Sim.OnShores)
            {
                DrawSpectatorRail();
                DrawClock(w);
                return;
            }
            game.GetSelectedRoles(selectedRoles);
            int tab=followersOpen?2:BuildingsOpen?0:1;
            for(int i=0;i<3;i++)
            {
                var b=Rail(2.8f+i*64.2f,131,64.2f,37);
                bool on=i==tab;
                CoastArt.Seal(b,on||Hot(b)?49:50,Color.white);
                Stamp(b,i,27*RailScale,!on&&!Hot(b));
                if(!QueryHit(b,71+i) && Click(b))OpenInfernoTab(i);
                Tip(b,Ledgers[i],i==0?"Choose a plan for your builders.":i==1?
                    "Right-click a spell to start or pause charging.":"Select followers by their current activity.");
            }
            DrawCoastStatus();
            if(followersOpen) DrawCoastPeople();
            else if(BuildingsOpen) DrawCoastPlans();
            else DrawCoastSpells();
            DrawClock(w);
            DrawCompanies();
        }

        private void DrawCoastStatus()
        {
            var sim=game.Sim;
            Rect globe=Rail(5,175,49,44);
            CoastArt.Seal(globe,60,Color.white);
            if(Click(globe))nearbyFollowers=!nearbyFollowers;
            if(nearbyFollowers)
            {
                Rim(In(globe,4*RailScale),Bone,1.5f*RailScale);
                var tab=Rail(8,204,43,14);
                Box(tab,Fade(Fired,.95f));
                paint.Label(tab,"Here",12*RailScale,Bone);
            }
            if(Hot(globe))Rim(In(globe,2),Shine);
            Tip(globe,nearbyFollowers?"On screen":"Whole island",
                nearbyFollowers?"Click to count and select across the island.":"Click to count and select only the followers on screen.",
                "Enter for world view");
            bool alive=sim.MyShaman.IsAlive;
            var face=ShamanFace;
            if(sim.OnShores)
            {
                paint.Face(face,sim.MyShaman,sim);
                if(!alive)Box(face,Fade(Fired,.54f));
            }
            else paint.Art(face,paint.Faces,0,alive?1:.49f);
            if(game.IsSelected(0)||Hot(face))Rim(face,Shine,1.8f);
            if(game.FlagSite?.Construction.RallyToShaman==true)
                DrawFlag(new Vector2(face.xMax-13*RailScale,face.yMax-4*RailScale),.55f*RailScale);
            if(!QueryHit(face,PersonArticle(UnitRole.Shaman)))
            {
                if(RightPressed(face))
                {
                    if(game.CanRallyToShaman)game.RallyToShaman();
                    else if(game.CanEscort)game.GuardSelectedShaman();
                    else if(alive)game.FocusShaman();
                }
                else if(Click(face,alive))game.Select(0);
            }
            if(!game.CanRallyToShaman)
                Tip(face,"Shaman",alive?HealthText(sim.MyShaman):"Waiting to return.",
                    game.CanEscort?"Right-click to guard the Shaman":"Click to select    /    Right-click to centre");
            var help=Rail(121,171,20,17);
            Stamp(help,40,13*RailScale,true);
            if(Click(help))BeginQuery();
            Tip(help,"Inspect","Choose a spell, person or building for help.");
            var life=Rail(124,189,14,33);
            if(alive)
            {
                float t=Mathf.Clamp01(game.HealthOf(sim.MyShaman).Life/(float)Mathf.Max(1,sim.MyShaman.MaxLife));
                var bar=life;bar.yMin=Mathf.Lerp(bar.yMax,bar.y,t);
                Box(bar,Tone(0x4997c7));
                Box(new Rect(bar.x,bar.y,bar.width,1.6f),Bone);
            }
            Tip(life,"Shaman health",alive?HealthText(sim.MyShaman):"Waiting to return.");
            var spy=game.SelectedSpy();
            if(sim.OnShores)DrawShoreFlags(spy);
            else for(int i=1;i<=3;i++)
            {
                var tribe=(Tribe)i;
                int n=game.TribePopulation(tribe);
                var slot=ReportFlag(tribe);
                var flag=sim.TribeDefeated(tribe)?Ash:Standards[i];
                Box(slot,Color.Lerp(Fired,flag,Hot(slot)?.96f:.72f));
                Box(new Rect(slot.x,slot.y,slot.width,2.5f),Fade(Bone,.32f));
                if(spy!=null)
                {
                    bool changing=spy.DisguiseReady>sim.TickNumber && spy.IntendedDisguise==tribe;
                    bool wearing=!changing && spy.DisplayTribe==tribe;
                    if(wearing || changing || Hot(slot))Rim(slot,Shine,1.4f);
                    int left=spy.DisguiseReady-sim.TickNumber;
                    string caption=changing?Mathf.CeilToInt(left/(float)CurrentTurnsPerSecond)+"s":wearing?"On":"Wear";
                    paint.Label(In(slot,-2),caption,11.5f*RailScale,Bone);
                    if(changing)
                        Box(new Rect(slot.x,slot.yMax-2.5f,slot.width*Mathf.Clamp01(1-(float)left/SimUnit.MaskDuration),2.5f),Shine);
                    if(!QueryActive && RightPressed(slot))game.DisguiseSelectedSpies(game.Sim.Viewer);
                    else if(Click(slot,!QueryActive))game.DisguiseSelectedSpies(tribe);
                    Tip(slot,tribe+" disguise",changing?"Changing colours. You can keep moving.":
                        wearing?$"Dressed as a {spy.DisguiseRole}.":"Wear a Brave’s outfit. Right-click a follower to copy their outfit instead.",
                        "Right-click to remove the disguise");
                }
                else
                {
                    paint.Label(In(slot,-2),n.ToString(),11.5f*RailScale,Bone);
                    if(Click(slot))ShowLevelStatus=true;
                    Tip(slot,tribe.ToString(),sim.TribeDefeated(tribe)?"Tribe defeated":n+" on the island","Click for the score    [F5]");
                }
            }
            int population=sim.MyLivingCount,capacity=sim.HousingCapacity(game.Sim.Viewer);
            var housing=Rail(4,232,18,55);
            float fill=Mathf.Clamp01(population/(float)Mathf.Max(1,capacity));
            CoastArt.Seal(Rail(8,269-32*fill,10,32*fill),54,Color.white);
            int shown=nearbyFollowers?game.FollowerCount(null,FollowerGroup.All,true):population;
            paint.Label(Rail(3,271,20,16),shown.ToString(),(shown>99?10:12)*RailScale,Bone);
            ReadFollowerButton(housing,null,FollowerGroup.All);
            Tip(housing,nearbyFollowers?shown+" on screen":"Housing",population+" of "+capacity+" beds occupied.",
                nearbyFollowers?"Shift + click to select everyone on screen":"Shift + click to select all followers");
            for(int i=0;i<5;i++)
            {
                var role=(UnitRole)(i+1);
                int n=game.FollowerCount(role,FollowerGroup.All,nearbyFollowers);
                Rect cell=Rail(22.8f+i*34.4f,233.5f,32.2f,53.1f);
                bool selected=selectedRoles[i+1]>0;
                if(selected||Hot(cell))
                {
                    Box(cell,Fade(Burnished,selected?.33f:.21f));
                    Rim(cell,selected?Shine:Burnished,1.2f);
                }
                var figure=cell;
                figure.height*=.66f;
                CoastArt.Seal(Centre(figure.center,32*RailScale),28+i,Fade(Color.white,n>0?1:.43f));
                var label=cell;label.yMin=figure.yMax;
                paint.Label(label,n.ToString(),14*RailScale,n>0?Bone:Burnished);
                ReadFollowerButton(cell,role,FollowerGroup.All,true);
                if(Hot(cell))Tip(cell,Roles[i+1],nearbyFollowers?"Gather from the screen.":"Gather from the whole island.",
                    "Ctrl for five    /    Shift for all    /    Right-click to find");
            }
            DrawMana();
        }

        // The fill compares the next payment to the lit spells' target.
        // A full idle dial is an invitation to turn a spell on.
        private void DrawMana()
        {
            var sim=game.Sim;
            var (income,slots,_,budget,_)=sim.SpellChargeRate();
            var (pending,first,rate)=sim.PendingShamanMana;
            bool rush=sim.OnShores && pending>0 && !sim.SkirmishEnded;
            // A spell's individual ideal time can be met by a few workers.
            // Keep the income scale fixed when players change spells or stop charging.
            int hz=CurrentTurnsPerSecond;
            int PerSecond(int pulse)=>Mathf.RoundToInt(hz*.25f*pulse);
            var r=Rail(7,291,184,12);
            bool resting=slots==0 && (income>0 || rush) && !sim.SkirmishEnded;
            float ratio=IslandSimulation.IncomeGauge(income);
            var filled=r;
            filled.width*=ratio;
            CoastArt.Seal(filled,53,Color.white,ratio);
            if(resting || rush)
            {
                float clock=Time.unscaledTime;
                float pulse=.5f+.5f*Mathf.Sin(clock*3.5f);
                Color glow=rush?Shine:Tone(0x9ff6ff);
                Box(filled,Fade(glow,.15f+.24f*pulse));
                Box(new Rect(filled.x,filled.y,filled.width,1.5f*RailScale),Fade(White,.5f+.45f*pulse));
                float t=Mathf.Repeat(clock*(rush?.69f:.33f),1);
                float width=filled.width*.31f;
                var glint=new Rect(filled.x+t*(filled.width-width),r.y,width,r.height);
                Tint(glint,paint.Glint,Fade(White,.82f*Mathf.Sin(t*Mathf.PI)));
            }
            if(ratio>0)Box(new Rect(filled.xMax-1.8f,r.y,1.8f,r.height),Bone);
            DrawManaTransfer(r);
            if(!Hot(r))return;
            if(rush)
            {
                int remaining=(sim.ShamanRushRemaining*4+hz-1)/hz;
                Tip(r,"Shaman surge",pending.ToString("N0")+" bonus mana left. "+
                    (slots==0?"Reserved until a spell can charge.":$"About {remaining}s left at +{PerSecond(rate):N0} per second."),
                    slots==0?"No spells charging.":$"{slots} charging    /    {PerSecond(income):N0} regular mana per second");
            }
            else if(pending>0 && !sim.SkirmishEnded)
            {
                int seconds=Mathf.CeilToInt((first-sim.TickNumber)/(float)hz);
                string arrival=seconds>0 ? $"Arrives in {seconds/60}:{seconds%60:00}." : "Arriving now.";
                Tip(r,"Rival Shaman",pending.ToString("N0")+" mana remaining.  "+arrival,
                    slots==0?"No spells charging.":$"{slots} charging    /    {PerSecond(income):N0} regular mana per second");
            }
            else Tip(r,$"Mana income    ·    {PerSecond(income):N0} / s",
                slots>0?$"{PerSecond(budget):N0} / s for {slots} charging. Training uses {PerSecond(income-budget):N0} / s.":
                    "No spells charging. Right-click a spell to start.",
                "Full bar equals a Shaman and 48 working Braves. More people still help.");
        }

        private void DrawManaTransfer(Rect bar)
        {
            if(!Painting)return;
            var sim=game.Sim;
            var (pending,first,_)=sim.PendingShamanMana;
            float now=sim.TickNumber+game.RenderTurnFraction;
            float since=now-sim.LastShamanManaUse;
            bool flowing=sim.LastShamanManaUse>=0 && since<6;
            if(!flowing && (pending==0 || sim.SkirmishEnded))return;
            float size=bar.height;
            var source=new Vector2(bar.xMax-.73f*size,bar.center.y);
            if(pending>0 && !sim.SkirmishEnded)
            {
                float beat=.54f+.31f*Mathf.Cos(now*.28f);
                Tint(Centre(source,size*2.9f),paint.Falloff,Fade(Shine,beat));
                paint.Jewel(source,size*.95f,Shine);
            }
            if(!flowing)return;
            float fade=Mathf.Clamp01(1-since/6);
            float elapsed=now-first;
            if(elapsed<0)return;
            // A short stream follows the bar, out of the way of the world.
            // Discarded installments never light up the bar.
            for(int i=0;i<8;i++)
            {
                float t=elapsed*.091f-i*.127f;
                if(t<0)continue;
                t=Mathf.Repeat(t,1);
                float a=fade*Mathf.Sin(t*Mathf.PI);
                Vector2 p=source-new Vector2(t*(bar.width-size*1.47f),Mathf.Sin(t*8+i*3)*size*.56f*a);
                Tint(Centre(p,2.1f*size),paint.Falloff,Fade(Mana,a*.8f));
                Tint(Centre(p,.42f*size),paint.Gem,Fade(i%3==0?Shine:White,a));
            }
        }

        internal static int PlanSlot(int model) => System.Array.IndexOf(BuildButtons,model);

        private void DrawCoastPlans()
        {
            for(int i=0;i<BuildButtons.Length;i++)
            {
                int model=BuildButtons[i];
                var r=Rail(i==8?51.25f:3.5f+(i%2)*95.6f,310+(i/2)*81,95.6f,80.5f);
                bool on=game.PlacingHut && game.SettlementModel==model;
                Plate(r,on);
                Stamp(r,3+i,59*RailScale,on);
                if(!QueryActive && RightPressed(r))FindBuilding(model);
                if(!QueryHit(r,BuildingArticle(model)) && Click(r))
                {
                    if(ShiftHeld)
                        game.SendSelectedToNearestSettlement(model);
                    else game.SelectSettlementPlan(model);
                }
                Tip(r,StructureNames[i],StructureTips[i],model==13?"Choose the plan, then press Tab to find a site.":"Shift + click to assign    /    Right-click to find");
            }
            DrawShoreGuide();
        }

        private void DrawCoastSpells()
        {
            bool standard=game.Sim.OnShores ? !game.Sim.Shores.Training : game.VillageOpening || !game.BonusSpellRules;
            int extra=0;
            if(!standard)foreach(int id in RareRunes)
                if(game.Sim.SpellCapacity(id)>0 && !BonusLocked(id,game.Sim.SpellShots(id)))extra++;
            bool skipGifts=game.Sim.OnShores && !game.Sim.Shores.Map.Totems;
            float pitch=skipGifts?80.7f:extra>0?57.7f:67.25f;
            for(int j=skipGifts?2:0;j<CoastRunes.Length;j++)
            {
                float x=j<2?j+.5f:j>=14?j-13:(j-2)%3;
                float y=j<2?0:(skipGifts?0:1)+(j-2)/3;
                DrawAbility(Rail(3.6f+x*63.6f,310+y*pitch,63.6f,pitch),CoastRunes[j]);
            }
            if(standard)
            {
                if(!BonusLocked(9,game.Sim.SpellShots(9)))DrawAbility(Rail(3.6f,310+pitch*(skipGifts?4:5),63.6f,pitch),9);
                return;
            }
            if(extra==0)return;
            int slot=0;
            foreach(int id in RareRunes)
            {
                if(game.Sim.SpellCapacity(id)<=0 || BonusLocked(id,game.Sim.SpellShots(id)))continue;
                float step=191f/Mathf.Max(3,extra);
                DrawAbility(Rail(99-step*extra*.5f+step*slot,310+pitch*6,step,pitch),id);
                slot++;
            }
        }

        private void DrawCoastAbility(Rect r,int id,int shots,int cap,bool armed,bool ready,bool charging,bool locked,bool flexible)
        {
            Plate(r,armed,locked,charging&&!locked);
            bool gathering=charging && shots<cap;
            float s=Mathf.Min(r.width,r.height);
            var icon=r;icon.y+=.012f*r.height;
            Stamp(icon,CoastArt.Rune(id),s*.61f,armed,locked?.46f:ready||Hot(r)||charging?1:.74f);
            int pips=Mathf.Clamp(cap,1,6);
            float step=Mathf.Min(s*.186f,(r.width-11)/pips);
            for(int i=0;i<pips;i++)
            {
                float x=r.center.x+(i-(pips-1)*.5f)*step;
                var point=new Vector2(x,r.y+r.height*.151f);
                CoastArt.Seal(Centre(point,s*.129f),i<shots?52:55,Color.white);
            }
            if(locked)CoastArt.Seal(Centre(r.center,s*.29f),46,Bone);
            if(flexible)
            {
                var (mana,cost)=game.Sim.SpellChargeBalance(id);
                float fraction=cost>0?Mathf.Clamp01((float)mana/cost):0;
                var bar=new Rect(r.x+.158f*r.width,r.y+.823f*r.height,.696f*r.width,s*.094f);
                DrawCharge(bar,id,fraction,charging,shots>=cap);
            }
            ReadyFlash(r,id,shots);
            if(refusedAbility==id && Time.unscaledTime<refusedUntil)
                Rim(In(r,3),Fade(Fire,(refusedUntil-Time.unscaledTime)/.42f),2);
            if(!Hot(r))return;
            string state=locked?"Locked":!game.Sim.MyShaman.IsAlive?"Shaman fallen":
                !flexible?shots>0?"Single use":"Spent":gathering?ChargeStatus(id):
                shots>=cap?charging?"Full":"Full, recharge off":"On hold";
            string help=locked?"Available in bonus spell modes.":flexible?
                "Right-click to toggle charging    /    Ctrl + right-click to focus":
                "This spell cannot recharge.";
            Tip(r,$"{SpellTitle(id)}    {shots}/{cap}     {state}",SpellTips[id],help);
        }

        private void DrawCoastPeople()
        {
            for(int j=0;j<Activities.Length;j++)
            {
                var group=Activities[j];
                for(int i=0;i<6;i++)
                {
                    UnitRole? role=i==0?null:(UnitRole)i;
                    int n=game.FollowerCount(role,group,nearbyFollowers);
                    var tile=Rail(3.25f+i*31.91f,311+j*57.63f,32.2f,57.4f);
                    Plate(tile,i==0,n==0);
                    var face=tile;
                    face.height*=.65f;
                    if(i==0)Stamp(face,ActivitySeals[j],22.3f*RailScale,true);
                    else if(n>0)CoastArt.Seal(Centre(face.center,28.5f*RailScale),27+i,Color.white);
                    var label=tile;
                    label.yMin=face.yMax-2;
                    label.yMax-=3;
                    if(i==0||n>0)paint.Label(label,n.ToString(),13*RailScale,i==0?Bone:Fired);
                    ReadFollowerButton(tile,role,group);
                    if(Hot(tile))
                    {
                        Tip(tile,(i==0?"All followers":Roles[i])+"    /    "+ActivityNames[j],
                            group==FollowerGroup.Selected?"Click to remove one follower.":"Click again to add another follower.",
                            "Ctrl for five    /    Shift for all    /    Right-click to find");
                    }
                }
            }
        }
    }
}
