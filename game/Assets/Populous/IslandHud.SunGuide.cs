using System;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private bool archiveMode;
        private readonly static string[] RolesAtWork=
        {
            "Lead your people, shape the island and cast spells. Select the Shaman's portrait to take command. Right-click the portrait with followers selected to have them guard her.",
            "Braves gather timber, build homes and worship at Stone Heads. Send a Brave to a finished school to train a specialist.",
            "Warriors fight at close range. Send them ahead of ranged defenders or order them to assault an enemy building.",
            "Firewarriors hurl fire from a distance. Right-click a dragon to focus their fire. Keep them behind Warriors or station them in a guard tower.",
            "Enemy followers kneel when a Preacher draws near. Several Preachers convert them faster. Preaching breaks invisibility. Right-click a suspected Spy to expose them.",
            "Right-click a follower to copy their outfit and colours. Shamans can’t be copied. Right-click an enemy building to set it on fire. Witnesses can expose you."
        };

        private int SelectedGuideTab()
        {
            if(archiveMode)return 4;
            if(articleId==72 || articleId is >=22 and <=38 or >=59 and <=62)return 1;
            if(articleId==71 || articleId is >=12 and <=21)return 2;
            if(articleId==73 || articleId is >=39 and <=45)return 3;
            return articleId==0?0:4;
        }

        private void DrawSunGuide(float w,float h)
        {
            var r=SunWindow(w/2,h*.516f,966,663,"Field guide");
            int section=SelectedGuideTab();
            var input=Event.current;
            if(input.type==EventType.MouseDown && Time.frameCount==articleFrame)input.Use();
            void Tab(int pos,string name,int page)
            {
                var tab=new Rect(r.x+34+pos*181,r.y+99,173,45);
                if(!SunKey(tab,name,section==pos,true,17))return;
                archiveMode=pos==4;
                OpenArticle(page);
            }
            Tab(0,"First steps",0);Tab(1,"Spells",22);Tab(2,"Buildings",12);Tab(3,"People",39);Tab(4,"Archive",0);
            var body=new Rect(r.x+43,r.y+170,r.width-86,381);
            if(section==4)DrawArchive(body);
            else if(section==0)DrawSunPrimer(body);
            else DrawSunGuideIcons(body,section);

            SunDivider(r.center.x,r.yMax-100,r.width*.46f);
            if(SunKey(new Rect(r.x+36,r.yMax-77,167,47),"Back",false,articleHistory.Count>0,17))
            {
                var prior=articleHistory.Pop();
                archiveMode=archiveMode && prior.id==0;
                OpenArticle(prior.id,false,prior.offset);
                return;
            }
            if(section==4)
                paint.Label(new Rect(r.x+216,r.yMax-77,537,47),"Original help text. Some controls differ in this build.",16,Silver);
            else if(SunKey(new Rect(r.center.x-121,r.yMax-77,242,47),"Inspect on island",false,true,17))
            {
                ResetBook();CloseSystemMenu(true);BeginQuery();
            }
            if(SunKey(new Rect(r.xMax-207,r.yMax-77,171,47),"Close   [Esc]",true,true,17))ResetBook();
        }

        private void DrawSunPrimer(Rect area)
        {
            void Row(int i,Texture icons,int icon,string title,string detail)
            {
                float top=area.y+96*i;
                var pic=new Rect(area.x+5,top+2,73,73);
                paint.Art(In(pic,5),icons,icon);paint.Setting(pic,Color.white);
                paint.Label(new Rect(area.x+99,top-2,762,31),title,21,Shine,TextAnchor.MiddleLeft,true);
                paint.Label(new Rect(area.x+99,top+30,762,54),detail,17,White,TextAnchor.UpperLeft,false,true,true);
            }
            Row(0,paint.Faces,1,"Take command",
                "Drag to select a group or double-click for one role. Right-click to order. Shift adds another order. A then right-click to fight along the route. S stops orders. H holds position.");
            Row(1,paint.Shrines,0,"Raise a village",
                "Select a Brave and choose a plan. Space turns the entrance. For a Boat Hut, press Tab to find a suitable shore. Click to place the plan. Right-click the finished hut with Braves to crew it.");
            Row(2,paint.Spells,1,"Prepare spells",
                "Right-click a spell to start or pause charging. Ctrl + right-click to focus mana on one spell. Left-click a ready spell, then click its target. Right-click the island to cancel.");
            Row(3,paint.Faces,2,"Win the island",
                "Train fighters, scout the shores and defeat the rival tribes. Press Enter for a world view or use the compass to visit a distant village. Press F9 to save your progress.");
        }

        private void DrawSunGuideIcons(Rect a,int section)
        {
            bool spells=section==1, buildings=section==2;
            int n=spells?PrimarySpells.Length:buildings?BuildButtons.Length:Roles.Length;
            int columns=spells?5:3;
            float step=spells?87:131, size=step-10;
            int Id(int i)=>spells?SpellArticle((IslandSpell)PrimarySpells[i]):buildings?BuildingArticle(BuildButtons[i]):PersonArticle((UnitRole)i);
            string Title(int i)=>spells?SpellTitle(PrimarySpells[i]):buildings?StructureNames[i]:Roles[i];
            int active=0;
            for(int i=0;i<n;i++)if(articleId==Id(i))active=i;
            for(int i=0;i<n;i++)
            {
                var tile=new Rect(a.x+7+step*(i%columns),a.y+5+step*(i/columns),size,size);
                bool selected=active==i,hot=Hot(tile);
                float v=selected||hot?1:.82f;
                if(spells)SpellPicture(In(tile,4),PrimarySpells[i],v);
                else paint.Art(In(tile,8),buildings?paint.Shrines:paint.Faces,i,v);
                if(!spells)paint.Setting(tile,selected?Color.white:Silver);
                else Rim(In(tile,1),selected?Shine:hot?White:Metal,selected?3:1.5f);
                if(selected)paint.Jewel(new Vector2(tile.center.x,tile.y+1),11,White);
                if(hot)paint.Label(new Rect(a.x,a.yMax-33,431,39),Title(i),17,Shine);
                if(Click(tile))OpenArticle(Id(i));
            }

            float left=a.x+473, width=a.width-483;
            string summary=spells?SpellTips[PrimarySpells[active]]:buildings?StructureTips[active]:RolesAtWork[active];
            paint.Label(new Rect(left,a.y,width,50),Title(active),29,Shine,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(left,a.y+59,width,132),summary,19,White,TextAnchor.UpperLeft,false,true,true);
            if(spells)
            {
                int id=PrimarySpells[active];
                int shots=game.Sim.SpellShots(id),capacity=AbilityLimit(id,shots);
                var (mana,cost)=game.Sim.SpellChargeBalance(id);
                string shortcut=Binding(id);
                void Value(float dy,string key,string value)
                {
                    paint.Label(new Rect(left,a.y+dy,195,32),key,17,Silver,TextAnchor.MiddleLeft);
                    paint.Label(new Rect(left+185,a.y+dy,width-185,32),value,18,White,TextAnchor.MiddleRight);
                }
                Value(131,"Casts ready",$"{shots} / {capacity}");
                if(id!=18)Value(171,"Current reach",$"{game.Sim.PlayerSpellRange(id):0.#} tiles");
                if(cost>0)
                {
                    Value(211,"Stored mana",$"{mana:N0} / {cost:N0}");
                    paint.Bar(new Rect(left,a.y+248,width,8),mana/(float)cost,Mana);
                }
                if(shortcut!=null)Value(268,"Shortcut",shortcut);
                string hint=BonusLocked(id,shots) ? "Choose Bonus spells or Full spellbook in Inferno.":
                    SingleUse(id) ? shots>0 ? "Single use. Cast once in this match." : "Already used in this match." :
                    game.Sim.IsChargingSpell(id)?"Charging is active.":"Right-click in the spell deck to charge.";
                paint.Label(new Rect(left,a.y+305,width,57),hint,17,Shine,TextAnchor.UpperLeft,false,true,true);
            }
            else
            {
                string hint=buildings?"Right-click a building in the Build tab to find it on the island. Shift + click to send a group to the nearest one.":
                    (UnitRole)active==UnitRole.Spy?"With a Spy selected, click a tribe flag to dress as a Brave, or right-click a flag to unmask. A direct enemy order can reveal your Spy.":
                "Open the Tribe tab to select people by occupation. Right-click a portrait to locate a member of that group.";
                paint.Label(new Rect(left,a.y+200,width,142),hint,17,Silver,TextAnchor.UpperLeft,false,true,true);
            }
            if(article!=null && Id(active)==articleId)
            {
                if(SunKey(new Rect(left,a.y+339,200,40),"Read archive",false,true,16))
                {
                    archiveMode=true;bookOffset=0;
                }
            }
        }


        private void DrawArchive(Rect area)
        {
            paint.Label(new Rect(area.x,area.y-6,area.width,40),article?.Title??"Archive",22,Shine,TextAnchor.MiddleLeft,true);
            if(article==null)
            {
                paint.Label(area,"Local archive unavailable. Use the guide tabs above.",18,White);
                return;
            }
            var body=new Rect(area.x,area.y+43,area.width-35,area.height-49);
            LayoutBook(body.width);
            float max=Mathf.Max(0,pageHeight-body.height);
            var input=Event.current;
            if(input.type==EventType.ScrollWheel && area.Contains(input.mousePosition))
            {
                bookOffset+=input.delta.y*LineStep;
                input.Use();
            }
            if(input.type==EventType.KeyDown)
            {
                switch(input.keyCode)
                {
                    case KeyCode.PageDown: bookOffset+=body.height-LineStep;input.Use();break;
                    case KeyCode.PageUp: bookOffset-=body.height-LineStep;input.Use();break;
                    case KeyCode.Home: bookOffset=0;input.Use();break;
                    case KeyCode.End: bookOffset=max;input.Use();break;
                }
            }
            bookOffset=Mathf.Clamp(bookOffset,0,max);
            if(max>0)
            {
                var slider=new Rect(area.xMax-24,body.y,24,body.height);
                bookOffset=GUI.VerticalSlider(slider,bookOffset,0,max,GUIStyle.none,GUIStyle.none);
                Box(new Rect(slider.x+10,slider.y,4,body.height),Shell);
                float visible=body.height*body.height/pageHeight;
                Box(new Rect(slider.x+8,slider.y+bookOffset/max*(body.height-visible),8,visible),Gilt);
            }
            int destination=-1;
            foreach(var run in bookLines)
            {
                var tile=run.rect;tile.x+=body.x;tile.y+=body.y-bookOffset;
                if(tile.y+2<body.y || tile.yMax-2>body.yMax)continue;
                if(run.gauge>=0)
                {
                    paint.Bar(new Rect(tile.x,tile.center.y-5,tile.width-5,10),run.gauge/20f,Mana);
                    continue;
                }
                bool link=run.link>=0;
                paint.Label(tile,run.text,18,link?Hot(tile)?Shine:Mana:run.bold?White:Silver,TextAnchor.MiddleLeft);
                if(link && Click(tile))destination=run.link;
            }
            if(destination>=0) { archiveMode=true;OpenArticle(destination); }
        }
    }
}
