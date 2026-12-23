using System;
using UnityEngine;
using static PopulousRemake.SunPaint;
using MapChoice = PopulousRemake.IslandSession.SoloMap;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private Texture2D dawn;
        private int practiceChoice;
        private enum Opening { Standard, Bonus, Full, Village }
        private Opening chosenOpening;

        private static string IslandTitle(MapChoice map) => map switch
        {
            MapChoice.Inferno => "Inferno",
            MapChoice.Dakini => "Small battle",
            MapChoice.PrisonRescue => "Prison rescue",
            _ => "First crossing"
        };

        private void DrawDawn(float w,float h)
        {
            if (!Painting) return;
            if (!dawn) dawn=Resources.Load<Texture2D>("SunDawn");
            float t=Time.unscaledTime;
            float aspect=(float)dawn.width/dawn.height;
            float dw=Mathf.Max(w,h*aspect),dh=dw/aspect;
            float x=(w-dw)*.19f,y=(h-dh)*.26f;
            // Keep the figure's crest clear of the upper edge at cinema ratios.
            if(dh>h*1.065f)
            {
                x=0;y=0;dh=h;dw=dh*aspect;
                // Distribute the extra width over the unoccupied sea and sky.
                // Keep the sun, staff, houses and volcano at their natural scale.
                const float horizon=.533f;
                float edge=dw*horizon;
                GUI.DrawTextureWithTexCoords(new Rect(0,0,edge,dh),dawn,new Rect(0,0,horizon,1));
                GUI.DrawTextureWithTexCoords(new Rect(edge,0,w-edge,dh),dawn,new Rect(horizon,0,1-horizon,1));
            }
            else Tint(new Rect(x,y,dw,dh),dawn,Color.white);
            Tint(new Rect(0,0,w,h),paint.Shade,Tone(0x091323,.36f));
            Vector2 gem=new(x+dw*.261f,y+dh*.061f);
            Vector2 lamp=new(x+dw*.335f,y+dh*.465f);
            Tint(Centre(gem,100+Mathf.Sin(t*2)*13),paint.Falloff,Tone(0x8eefff,.56f));
            Tint(Centre(lamp,90+Mathf.Sin(t*3)*16),paint.Falloff,Tone(0xffd279,.6f));
            for(int i=0;i<56;i++)
            {
                float u=Mathf.Repeat(i*.619f+t*.011f,1);
                float v=Mathf.Repeat(.367f*i+t*(.039f+.004f*(i%7)),1);
                var p=lamp+new Vector2((u-.47f)*dw*.65f+Mathf.Sin(i*3+t)*21,(.6f-v)*dh*.74f);
                float a=Mathf.Sin(v*Mathf.PI)*Mathf.Sin(u*Mathf.PI);
                if(a<.1f)continue;
                float size=2.6f+1.4f*Mathf.Sin(i+t*2);
                Tint(Centre(p,7*size),paint.Falloff,Fade(Shine,a*.42f));
                Tint(Centre(p,size),paint.Gem,Fade(White,a));
            }
            // A soft vignette behind the lettering leaves the island visible.
            Tint(new Rect(.265f*w,-h*.5f,w*1.03f,2*h),paint.Falloff,Tone(0x050f20,.87f));
        }

        private void SunDivider(float x,float y,float half)
        {
            Tint(new Rect(x-half,y-2,2*half,5),paint.Glint,Shine);
            for(int i=-1;i<=1;i+=2)
                paint.Jewel(new Vector2(x+half*.55f*i,y),6,Shine);
            paint.Jewel(new Vector2(x,y),12,Shine);
        }

        private void DrawMast(float x,float top, string caption)
        {
            var title=new Rect(x-312,top+49,624,89);
            Tint(new Rect(x-416,top-26,832,240),paint.Falloff,Tone(0x030a15,.72f));
            paint.Emblem(new Rect(x-45,top-22,90,86));
            var runes=title;
            runes.y+=4;
            const string name="POPULOUS REMAKE";
            const int size=56;
            paint.Label(runes,name,size,Tone(0x2c170a),TextAnchor.MiddleCenter,true);
            runes.y-=2;
            paint.Label(runes,name,size,Tone(0xa4662d),TextAnchor.MiddleCenter,true,false);
            paint.Label(title,name,size,Tone(0xffe39d),TextAnchor.MiddleCenter,true,false);
            SunDivider(x,top+142,235);
            paint.Label(new Rect(x-280,top+151,560,34),caption,18,White);
        }

        private bool SunEntry(float x,float top,string text,bool primary=false,bool enabled=true,bool? focus=null)
        {
            var r=new Rect(x-185,top,370,50);
            bool hover=(focus??Hot(r)) && enabled;
            Color c=!enabled?Ash:hover||primary?Shine:White;
            if(primary)
            {
                paint.Frieze(new Rect(r.x-41,r.y-12,r.width+82,65));
                Tint(In(r,1),paint.Shade,Tone(0x905625,.38f));
            }
            else
            {
                Tint(new Rect(x-250,top-7,500,64),paint.Glint,Tone(0x021222,.89f));
                Tint(new Rect(x-192,top+49,384,2),paint.Glint,Fade(Gilt,.5f));
            }
            if(hover)
            {
                float pulse=3*Mathf.Sin(Time.unscaledTime*6);
                Tint(new Rect(x-217,top-4,434,58),paint.Glint,Fade(Shine,.26f));
                for(int i=-1;i<=1;i+=2)paint.Jewel(new Vector2(x+(134+pulse)*i,top+25),10,White);
            }
            paint.Label(r,text,primary?25:23,c,TextAnchor.MiddleCenter,true);
            return Click(r,enabled);
        }

        private Rect SunWindow(float x,float y,float w,float h,string caption,string line=null,bool seal=true)
        {
            var r=new Rect(x-w/2,y-h/2,w,h);
            Tint(In(r,-69),paint.Falloff,Tone(0x030810,.88f));
            paint.Plaque(r,40,true);
            if(seal)paint.Emblem(new Rect(r.center.x-37,r.y-47,74,70));
            paint.Label(new Rect(r.x+19,r.y+21,w-38,49),caption,31,Shine,TextAnchor.MiddleCenter,true);
            SunDivider(x,r.y+77,w*.43f);
            if(line!=null)paint.Label(new Rect(r.x+21,r.y+86,w-42,28),line,16,Silver);
            return r;
        }

        private void DrawSunMenu(float w,float h)
        {
            DrawDawn(w,h);
            float x=w*.745f, y=h*.51f;
            var page=systemPage;
            if(showInfernoMenu) {showInfernoMenu=false;OpenSystemMenu();page=systemPage;}
            if(page==SystemPage.Closed)
            {
                if(ShowModeSwitch)page=SystemPage.Map;
                if(ShowControls)page=SystemPage.Controls;
            }
            switch(page)
            {
                case SystemPage.Lan: DrawShoreEntrance(w,h); return;
                case SystemPage.Library: DrawShoreBook(x,y); return;
                case SystemPage.Training: DrawPractice(x,y); return;
                case SystemPage.Save:
                case SystemPage.Load: DrawSunSlots(x,y); return;
                case SystemPage.Map: DrawOriginalMaps(x,y); return;
                case SystemPage.Options:
                case SystemPage.Sound: DrawSunSettings(x,y);return;
                case SystemPage.Display: DrawSunDisplay(x,y);return;
                case SystemPage.SpellKeys: DrawSunBindings(x,y);return;
                case SystemPage.Controls: DrawSunControls(x,y);return;
                case SystemPage.MainMenu:
                case SystemPage.Restart:
                case SystemPage.Quit:
                    bool exit=page==SystemPage.Quit,home=page==SystemPage.MainMenu;
                    var confirm=SunWindow(x,y,514,232,exit?"Quit to desktop?":home?"Return to main menu?":"Restart this island?",
                        AtTitle?"Close Populous Remake and return to the desktop.":"You will lose any unsaved progress.");
                    if(SunKey(new Rect(confirm.x+34,confirm.y+143,212,53),"Cancel",false,true,19))
                        BackFromSystemMenu();
                    else if(SunKey(new Rect(confirm.xMax-246,confirm.y+143,212,53),exit?"Quit":home?"Main menu":"Restart",true,true,19))
                    {
                        CloseSystemMenu(true);
                        if(exit)Application.Quit();else if(home)game.ReturnToTitle();else game.Restart();
                    }
                    return;
            }
            if(AtTitle){DrawTitle(x,y);return;}
            if(Room!=null){DrawShoreMenu(x,y,w,h);return;}
            bool full=game.Sim.IsFourTribeMatch,solo=game.CanPauseSolo;
            bool ended=game.Sim.SkirmishEnded;
            string state=ended?(game.Sim.SkirmishWon?"Victory":"Defeat"):solo?"Paused":"Live";
            int seconds=game.Sim.MatchTime/ClockTurnsPerSecond;
            string place=IslandTitle(game.CurrentIsland);
            if(full && game.VillageOpening)place+="   /   Established village";
            else if(full && game.BonusSpellRules)place+=game.FullSpellbook?"   /   Full spellbook":"   /   Bonus spells";
            float top=y-(full?344:278);
            DrawMast(x,top,$"{place}     \u00b7     {state}     \u00b7     {seconds/60:00}:{seconds%60:00}");
            float row=top+207;
            bool Entry(string caption,bool primary=false,bool enabled=true)
            {
                bool result=SunEntry(x,row,caption,primary,enabled);
                row+=primary?71:55;
                return result;
            }
            if(Entry(ended?"View island":pausedForSystemMenu||!solo?"Resume":"Return to island",true))CloseSystemMenu(true);
            else if(!solo && Entry("Network")) {CloseSystemMenu(true);ShowNetwork=true;}
            else if(solo && full && Entry("Save match"))ChooseSystemSlot(true);
            else if(solo && full && Entry("Load game"))ChooseSystemSlot(false);
            else if(full && Entry("Field guide")) {systemPage=SystemPage.Closed;OpenArticle(0);}
            else if(Entry("Settings")) systemPage=SystemPage.Options;
            else if(Entry("Restart",false,!game.IsNetworkGuest))systemPage=SystemPage.Restart;
            else if(Entry("Main menu"))systemPage=SystemPage.MainMenu;
            else if(Entry("Quit game"))systemPage=SystemPage.Quit;
        }


        private static readonly (string label,string detail)[] Openings=
        {
            ("Standard","Build your village and earn spells through prayer."),
            ("Bonus spells","Add Ghost Army, Teleport, Bloodlust and Armageddon."),
            ("Full spellbook","Start with all 20 spells ready to cast."),
            ("Established village","Take command of a village that is already built.")
        };

        private static readonly (MapChoice? map,string label,string detail,int icon)[] Practice=
        {
            (null,"All spells","Try all 20 spells in a match with seven rivals.",14),
            (MapChoice.Journey,"First crossing","Learn to worship and build a land bridge.",9),
            (MapChoice.Dakini,"Small battle","Lead a landing party against the red tribe.",0),
            (MapChoice.PrisonRescue,"Prison rescue","Break the cage and free your Shaman.",-1)
        };

        private bool MenuChoice(Rect row,string label,string detail,bool selected,Texture icons=null,int icon=0)
        {
            bool hot=Hot(row);
            paint.Plaque(row,21,selected||hot,!selected&&!hot);
            if(selected)Tint(In(row,6),paint.Shade,Tone(0x875514,.56f));
            if(icons)
            {
                var badge=new Rect(row.x+16,row.center.y-32,64,64);
                paint.Art(In(badge,4),icons,icon,selected?1:.89f);
                paint.Setting(badge,selected?Color.white:Silver);
            }
            float left=icons?94:24;
            paint.Label(new Rect(row.x+left,row.center.y-34,row.width-left-40,37),label,21,
                selected?Shine:White,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(row.x+left,row.center.y+1,row.width-left-37,32),detail,15,Silver,TextAnchor.MiddleLeft);
            if(selected)paint.Jewel(new Vector2(row.xMax-25,row.center.y),12,Shine);
            return Click(row);
        }

        private void DrawOriginalMaps(float x,float y)
        {
            var r=SunWindow(x,y,626,688,"Original maps");
            var badge=new Rect(r.x+38,r.y+98,80,80);
            paint.Art(In(badge,4),paint.Spells,14,1);
            paint.Setting(badge,White);
            paint.Label(new Rect(r.x+135,r.y+94,420,44),"Inferno",29,White,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(r.x+135,r.y+137,450,36),"Defeat three rival tribes on the same island.",17,Silver,TextAnchor.MiddleLeft);
            SunDivider(x,r.y+196,243);
            paint.Label(new Rect(x-285,r.y+205,570,32),slotMessage??"Choose your starting rules",17,slotMessage==null?White:Shine);
            for(int i=0;i<Openings.Length;i++)
            {
                var item=Openings[i];
                if(MenuChoice(new Rect(r.x+31,r.y+243+87*i,r.width-62,81),item.label,item.detail,(int)chosenOpening==i))
                {
                    chosenOpening=(Opening)i;
                    slotMessage=null;
                }
            }
            if(SunKey(new Rect(r.x+31,r.yMax-78,168,48),"Back",false,true,18))
            {
                if(!BackFromSystemMenu())ShowModeSwitch=false;
            }
            else if(SunKey(new Rect(r.xMax-326,r.yMax-78,295,48),"Play Inferno",true,true,19))
                BeginOriginalMap();
        }

        private void DrawPractice(float x,float y)
        {
            var r=SunWindow(x,y,626,645,"Training","Practise a skill or try a full spellbook.");
            for(int i=0;i<Practice.Length;i++)
            {
                var item=Practice[i];
                if(MenuChoice(new Rect(r.x+30,r.y+127+93*i,r.width-60,87),item.label,item.detail,
                    practiceChoice==i,item.icon<0?paint.Faces:paint.Spells,Mathf.Max(item.icon,0)))
                    practiceChoice=i;
            }
            var selected=Practice[practiceChoice].map;
            string hint=selected==MapChoice.Journey?"Choose LAN co-op on the island to practise with a friend.":
                selected==null?"You start with a village and can save or restart at any time.":"";
            paint.Label(new Rect(r.x+25,r.y+506,r.width-50,40),hint,16,Silver);
            if(SunKey(new Rect(r.x+30,r.yMax-79,160,49),"Back",false,true,18))BackFromSystemMenu();
            else if(SunKey(new Rect(r.xMax-332,r.yMax-79,302,49),"Start training",true,true,19))BeginPractice();
        }

        private GUIStyle sunField;
        private string EditSunField(Rect r,string control,string text,int limit,ref bool focus,bool secret=false)
        {
            Box(r,Tone(0x050a12));
            Rim(r,GUI.GetNameOfFocusedControl()==control?Shine:Metal,1.3f);
            if(sunField==null)
            {
                sunField=new GUIStyle(GUIStyle.none)
                {
                    fontSize=18,alignment=TextAnchor.MiddleLeft,
                    padding=new RectOffset(13,13,4,4),clipping=TextClipping.Clip
                };
                sunField.normal.textColor=sunField.focused.textColor=sunField.hover.textColor=sunField.active.textColor=White;
            }
            GUI.SetNextControlName(control);
            var style=GUI.skin.settings;
            var old=style.cursorColor;var oldSelection=style.selectionColor;
            style.cursorColor=Shine;style.selectionColor=Tone(0x275880);
            text=secret?GUI.PasswordField(r,text??string.Empty,'*',limit,sunField):
                GUI.TextField(r,text??string.Empty,limit,sunField);
            style.cursorColor=old;style.selectionColor=oldSelection;
            if(focus && Painting)
            {
                GUI.FocusControl(control);
                if(GUIUtility.keyboardControl!=0)
                    ((TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl)).SelectAll();
                focus=false;
            }
            return text;
        }
        private void DrawSunSlots(float x,float y)
        {
            bool save=systemPage==SystemPage.Save;
            int first=save?1:0;
            var r=SunWindow(x,y,AtTitle?646:556,676,save?"Save match":"Load game",AtTitle?null:"Inferno    /    Local saves");
            if(AtTitle && ChangeSaveTab(r,false))return;
            for(int i=first;i<slotList.Length;i++)
            {
                var row=new Rect(r.x+30,r.y+(AtTitle?146:123)+(i-first)*(AtTitle?43:46),r.width-60,AtTitle?40:42);
                var info=slotList[i];
                bool active=save||info.HasValue, hot=active && Hot(row), selected=i==systemSlot && active;
                if(Click(row) && active) {systemSlot=i; UpdateSlotName(save);}
                Box(row,selected?Tone(0x50402c):hot?Shell:Tone(0x080f19,.74f));
                if(hot||selected)Rim(row,selected?Gilt:Metal);
                paint.Label(new Rect(row.x+9,row.y,36,42),i==0?"Q":i.ToString("00"),14,selected?Shine:Gilt);
                string name=i==0?"Quicksave":info.HasValue?info.Value.name:"Empty slot";
                paint.Label(new Rect(row.x+52,row.y,row.width-190,42),name,17,selected?Shine:info.HasValue?White:Ash,TextAnchor.MiddleLeft);
                if(info.HasValue)
                    paint.Label(new Rect(row.xMax-139,row.y,124,42),$"Turn {info.Value.turn:N0}",15,Silver,TextAnchor.MiddleRight);
            }
            if(save)
            {
                paint.Label(new Rect(r.x+30,r.y+496,71,42),"Name",16,White,TextAnchor.MiddleLeft);
                slotName=EditSunField(new Rect(r.x+96,r.y+496,r.width-126,42),"inferno-slot-name",slotName,32,ref focusSlotName);
            }
            bool canConfirm=save?!string.IsNullOrWhiteSpace(slotName):slotList[systemSlot].HasValue;
            string hint=slotMessage??(save && slotList[systemSlot].HasValue?"This replaces the selected save.":
                !save && !canConfirm?"No saved games yet.":AtTitle?"Inferno    ·    Local saves":"");
            paint.Label(new Rect(r.x+27,r.y+542,r.width-54,46),hint,15,Shine,TextAnchor.MiddleCenter,false,true,true);
            if(SunKey(new Rect(r.x+30,r.yMax-80,211,49),"Back",false,true,18)) {BackFromSystemMenu();return;}
            var input=Event.current;
            // The title handles the key once in Update. Opening this page
            // with Enter must not load the first save in the same frame.
            bool enter=!AtTitle && input.type==EventType.KeyDown && input.keyCode is KeyCode.Return or KeyCode.KeypadEnter;
            if(enter)input.Use();
            if((SunKey(new Rect(r.xMax-280,r.yMax-80,250,49),save?"Save match":"Load game",true,canConfirm,18)||enter)&&canConfirm)
            {
                if(save)
                {
                    if(game.SaveInfernoSlot(systemSlot,slotName.Trim()))CloseSystemMenu(true);
                    else slotMessage=game.Notice;
                }
                else if(!game.LoadInfernoSlot(systemSlot))slotMessage=game.Notice;
            }
        }

        private void DrawSunLoading(float w,float h)
        {
            DrawDawn(w,h);
            var r=SunWindow(w*.745f,h*.51f,514,232,game.LoadTitle,game.LoadProgress);
            if(SunKey(new Rect(r.center.x-112,r.y+143,224,53),"Cancel load",false,true,18))game.CancelInfernoLoad();
        }

    }
}
