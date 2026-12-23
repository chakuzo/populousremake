using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private static readonly int[] PrimarySpells={2,3,5,17,12,7,6,19,4,11,10,15,14,8,16,13,9,18,20,21};
        private static readonly int[] BattleSpells={2,3,5,12};
        private static readonly string[] SpellTips={
            "","","Throw nearby people away from the hit.","Strike a point with a bolt from the sky.",
            "Sweep people and buildings into a vortex.","Scatter a group with stinging insects.",
            "Hide followers from the enemy.","Turn nearby enemies to your side for a time.",
            "Rain fire over an enemy settlement.","Summon decoys to draw enemy attention.",
            "Wear away the land and its foundations.","Sink anyone entering a patch of mire.",
            "Raise a strip of land across water.","Unleash a flying spirit on an enemy tribe.",
            "Split the earth beneath a settlement.","Level the terrain around a chosen point.",
            "Raise a peak and unleash rivers of lava.","Bring nearby wild people into your tribe.",
            "Bring every tribe to a final battle.","Protect nearby followers from magic.",
            "Drive your followers into a frenzy.","Transport your shaman to a chosen point."
        };
        private static readonly string[] StructureNames={"Hut","Guard tower","Warrior hut","Temple","Spy hut","Firewarrior hut","Boat hut","Balloon hut","Guard post"};
        private static readonly string[] StructureTips={
            "House your Braves and grow the tribe.","Garrison a follower or your shaman.","Train Braves to fight in close combat.",
            "Train Preachers to convert opponents.","Train Spies to infiltrate enemy settlements.","Train Firewarriors for ranged attacks.",
            "Use a low beach with dry land behind the slipway.","Make balloons for journeys over land and sea.","Mark a position for your patrols."};
        internal static string SpellTitle(int id) => id switch
        {
            9=>"Ghost Army",12=>"Land Bridge",13=>"Angel of Death",19=>"Magical Shield",
            _=>((IslandSpell)id).ToString()
        };
        private string Binding(int id)=>game.Shortcuts.Label(id);

        private void SpellPicture(Rect r,int id,float brightness)
        {
            int glyph=id switch {9=>9,18=>10,20=>11,21=>12,_=>-1};
            if (glyph>=0) paint.Art(r,paint.Shrines,glyph,brightness);
            else paint.Art(r,paint.Spells,id==19?15:id>9?id-3:id-2,brightness);
        }

        private void DrawSunDeck(Rect r)
        {
            if(game.Sim.Prison!=null && game.Sim.MyShaman.Imprisoned)
            {
                DrawSunRescue(r,game.Sim.Prison);
                return;
            }
            bool full=game.Sim.IsFourTribeMatch;
            int tab=followersOpen?2:BuildingsOpen?0:1;
            if (full)
            {
                void Tab(int i,int slot,string name,string key)
                {
                    var rect=new Rect(r.x+8+slot*179,r.y+9,178,34);
                    bool chosen=tab==i;
                    bool hot=Hot(rect);
                    float warmth=Warmth(rect,hot);
                    var shade=chosen ? Tone(0x96561f,.84f) : Tone(0x417999,warmth*.53f);
                    var ink=chosen || hot ? Shine : Silver;
                    if(chosen || warmth>0)
                    {
                        var lit=In(rect,1);
                        Tint(lit,paint.Shade,shade);
                        var stripe=new Rect(rect.x,rect.yMax-2,rect.width,4);
                        Tint(stripe,paint.Glint,Fade(chosen?Shine:Mana,chosen?1:warmth));
                    }
                    if(slot>0)Box(new Rect(rect.x,rect.y+7,1,21),Fade(Gilt,.44f));
                    var point=rect.center+Vector2.up*(Pressing(hot)?1.5f:0);
                    float distance=49+warmth*3;
                    if(chosen)
                    {
                        paint.Jewel(point-Vector2.right*distance,8,Shine);
                        paint.Jewel(point+Vector2.right*distance,8,Shine);
                    }
                    paint.Label(new Rect(point.x-48,point.y-17,96,34),name,19,ink,TextAnchor.MiddleCenter,true);
                    if (hot) paint.Label(new Rect(rect.xMax-42,rect.y,42,rect.height),key,11,White);
                    if (!QueryHit(rect,71+i) && Click(rect)) OpenInfernoTab(i);
                }
                Tab(1,0,"Spells","Home"); Tab(0,1,"Build","B"); Tab(2,2,"Tribe","PgUp");
            }
            else paint.Label(new Rect(r.x,r.y+9,r.width,31),game.Sim.IsSkirmish?"Spells":"Island journey",17,Shine,TextAnchor.MiddleCenter,true);
            if(full && followersOpen) { DrawSunGroups(r); return; }
            if(full && BuildingsOpen)
            {
                for (int i=0;i<BuildButtons.Length;i++)
                {
                    int model=BuildButtons[i];
                    var tile=new Rect(r.x+11+i*59.4f,r.y+60,55,56);
                    bool marked=game.PlacingHut && game.SettlementModel==model, hot=Hot(tile);
                    float warmth=Warmth(tile,hot);
                    var face=In(tile,Pressing(hot)?1:-warmth*1.5f);
                    paint.Art(In(face,1.4f),paint.Shrines,i,hot||marked?1:.88f);
                    paint.Bevel(face,marked||hot?Color.white:Silver);
                    if(marked || hot)Tint(new Rect(face.x,face.yMax-5,face.width,9),paint.Glint,Shine);
                    if (!QueryActive && RightPressed(tile))FindBuilding(model);
                    if(!QueryHit(tile,BuildingArticle(model)) && Click(tile))
                    {
                        if (ShiftHeld)game.SendSelectedToNearestSettlement(model);
                        else game.SelectSettlementPlan(model);
                    }
                    Tip(tile,StructureNames[i],StructureTips[i],"Shift + click to assign    \u00b7    Right-click to find");
                }
                string hint=game.PlacingHut?"Space to rotate    /    Ctrl + click to repeat    /    Right-click to cancel":"Choose a building to place a plan";
                paint.Label(new Rect(r.x+10,r.y+123,r.width-20,35),hint,14,Silver);
                return;
            }
            if (!full && !game.Sim.IsSkirmish) { DrawJourneyActions(r); return; }
            int count=0;
            var ids=full ? PrimarySpells : BattleSpells;
            bool Visible(int id) => !full || game.Sim.SpellCapacity(id)>0;
            foreach(int id in ids) if(Visible(id))count++;
            int cols=full ? Mathf.Max(8,(count+1)/2):4;
            float gap=full?5:16;
            float unit=full ? Mathf.Min(58,(r.width-16)/cols):90;
            float x0=r.center.x-cols*unit*.5f;
            int k=0;
            foreach(int id in ids)
            {
                if (!Visible(id))continue;
                float y=full ? r.y+47+(58-unit)*.95f : r.y+53;
                Rect tile=new(x0+unit*(k%cols)+gap*.5f,y+unit*(k/cols),unit-gap,unit-gap);
                DrawAbility(tile,id);
                k++;
            }
        }

        private int refusedAbility;
        private float refusedUntil;
        private static bool SingleUse(int id) => id is 18 or 20 or 21;
        private bool BonusLocked(int id,int shots) => (id==9 || SingleUse(id)) &&
            !game.BonusSpellRules && !game.Sim.OnShores && shots==0 && !game.Sim.IsChargingSpell(id);
        private int AbilityLimit(int id,int shots) =>
            SingleUse(id) ? Mathf.Max(1,shots) : game.Sim.SpellCapacity(id);

        private void DrawAbility(Rect r,int id)
        {
            var sim=game.Sim;
            var spell=(IslandSpell)id;
            if(sim.OnShores && ShoreRules.ShrineOnly(id)){DrawShoreRune(r,id);return;}
            int shots=Charges(spell),cap=sim.IsFourTribeMatch?AbilityLimit(id,shots):4;
            bool armed=game.Targeting && game.ArmedSpell==spell;
            bool ready=shots>0 && sim.MyShaman.IsAlive && !sim.SkirmishEnded;
            bool hot=Hot(r);
            bool charging=sim.IsFourTribeMatch && sim.IsChargingSpell(id);
            bool locked=sim.IsFourTribeMatch && BonusLocked(id,shots);
            bool flexible=sim.IsFourTribeMatch && !locked && !SingleUse(id);
            var input=Event.current;
            if(!QueryActive && hot && GUI.enabled && input.type==EventType.MouseDown &&
                (locked || !flexible && !ready))
            {
                refusedAbility=id;
                refusedUntil=Time.unscaledTime+.42f;
                if(input.button==1){game.PlayButton(ButtonNote.Reject);input.Use();}
            }
            if (!QueryActive && flexible && GUI.enabled && input.type==EventType.MouseDown && input.button==1 && hot)
            {
                bool focus=CtrlHeld;
                game.PlayButton(focus||!charging?ButtonNote.On:ButtonNote.Off);
                if(focus)sim.Orders.FocusSpellCharging(id);
                else if(ShiftHeld)
                    sim.Orders.SetAllSpellCharging(!charging,sim.OnShores || game.BonusSpellRules || sim.SpellShots(9)>0 || sim.IsChargingSpell(9));
                else sim.Orders.SetSpellCharging(id,!charging);
                input.Use();
            }
            if (!(sim.IsFourTribeMatch && QueryHit(r,SpellArticle(spell))) &&
                Click(r,ready||armed,armed?ButtonNote.Off:ButtonNote.On))
            {
                game.ChooseSpell(spell,false);
            }
            if (!Painting)return;
            if(Coastal)
            {
                DrawCoastAbility(r,id,shots,cap,armed,ready,charging,locked,flexible);
                return;
            }
            var (mana,cost)=sim.IsFourTribeMatch?sim.SpellChargeBalance(id):(0,0);
            float fraction=cost>0?Mathf.Clamp01((float)mana/cost):0;
            float warmth=Warmth(r,hot);
            float breathe=.5f+.5f*Mathf.Sin(Time.unscaledTime*5);
            float lift=armed?1.5f:Pressing(hot)?-1.2f:1.55f*warmth;
            var glass=In(r,-lift);
            float denied=refusedAbility==id?Mathf.Clamp01((refusedUntil-Time.unscaledTime)/.42f):0;
            glass.x+=1.72f*denied*Mathf.Sin(denied*28);
            Color frame=armed||hot ? Color.white : ready ? Tone(0xffedb8) : charging?Tone(0xa7eaff):Tone(0x868e9a);
            if (warmth>.01f || armed)
                Tint(In(glass,-11),paint.Falloff,Fade(Shine,armed?.86f:warmth*.67f));
            var face=In(glass,1);
            SpellPicture(face,id,hot||ready||armed?1:charging?.96f:locked?.49f:.812f);
            Tint(face,paint.Shade,Tone(0x060914,ready?.15f:.36f));
            bool gathering=charging && shots<cap;
            if (!ready && !hot)
            {
                // Rising water line reads as charging even before a shot exists.
                var veil=face;
                if(gathering)veil.height*=1-fraction;
                Box(veil,Fade(Deep,gathering?.38f:locked?.32f:.235f));
                if(gathering && fraction>.04f)
                    Tint(new Rect(face.x,veil.yMax-3,face.width,6),paint.Glint,Fade(Mana,.82f));
            }
            paint.Bevel(glass,Color.Lerp(frame,Fire,denied));
            if (armed||hot||ready || gathering)
            {
                var ink=armed || hot ? White : gathering ? Mana : Shine;
                float width=glass.width;
                Tint(new Rect(glass.x,glass.y-3,width,9),paint.Glint,Fade(ink,gathering?.66f+breathe*.34f:.87f));
                Tint(new Rect(glass.x,glass.yMax-4,width,7),paint.Glint,ink);
            }
            if(armed)
            {
                paint.Chevron(new Vector2(glass.center.x,glass.y-1-breathe*2),24,Color.white);
                paint.Jewel(new Vector2(glass.center.x,glass.yMax),8,White);
            }
            string key=Binding(id);
            if(key!=null)paint.Keymark(glass,key);
            ReadyFlash(glass,id,shots);
            if(locked)paint.LockAbility(glass,hot);
            if(shots>0)
                paint.Stock(new Vector2(glass.xMax-8,glass.y+8),shots);
            else if(gathering)
            {
                var point=new Vector2(glass.xMax-7,glass.y+7);
                Tint(Centre(point,20),paint.Falloff,Fade(Mana,.78f+breathe*.22f));
                paint.Jewel(point,11,Mana);
            }
            if(flexible)
                DrawCharge(new Rect(glass.x+8,glass.yMax-7,glass.width-13,5),id,fraction,charging,shots>=cap);
            if (hot)
            {
                if (locked)
                {
                    Tip(r,SpellTitle(id),"Unlocked with Bonus spells or Full spellbook.","Original maps   /   Inferno");
                    return;
                }
                string status=!flexible ? shots==0?"Spent":"Single use" : gathering?ChargeStatus(id):shots>=cap?"Full":"On hold";
                if(flexible && !charging && shots>=cap)status="Full, recharge off";
                if(sim.SkirmishEnded)status="Match over";
                else if(!sim.MyShaman.IsAlive)status="Shaman fallen";
                string text=sim.IsFourTribeMatch?$"{SpellTitle(id)}   {shots}/{cap}     {status}":$"{SpellTitle(id)}    {shots} shots";
                string guide=flexible?"Right-click to toggle    \u00b7    Ctrl + right-click to focus":"Click the spell, then choose a target.";
                if(gathering && shots==0)guide="Right-click to pause    \u00b7    Ctrl + right-click to focus";
                if(sim.IsFourTribeMatch && SingleUse(id) && shots==0)guide="Already cast this match. It cannot recharge.";
                Tip(r,text,SpellTips[id],guide);
            }
        }
    }
}
