using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        internal bool QueryActive { get; private set; }
        private bool BookOpen => articleId >= 0;
        private int articleId = -1, articleFrame, layoutArticle = -1;
        private float bookOffset, pageHeight, layoutWidth;
        private OriginalEncyclopaedia book;
        private string bookFolder;
        private OriginalEncyclopaedia.Page article;
        private readonly Stack<(int id,float offset)> articleHistory = new();
        private readonly List<(Rect rect,string text,int link,int gauge,bool bold)> bookLines = new();
        private static float LineStep => Modern?29:20;

        private void ResetBook()
        {
            articleId=-1;
            archiveMode=false;
            QueryActive=false;
            articleHistory.Clear();
        }

        private void BeginQuery()
        {
            game.CancelTargeting();
            game.StopCameraFollow();
            QueryActive=true;
        }

        internal void OpenArticle(int id,bool remember=true,float offset=0)
        {
            if(Modern && game.Sim?.IsFourTribeMatch==true)HoldMenuPause();
            if (remember && BookOpen && articleId!=id) articleHistory.Push((articleId,bookOffset));
            QueryActive=false;
            articleId=id;
            articleFrame=Time.frameCount;
            bookOffset=offset;
            layoutArticle=-1;
            article=LoadEnglishBook()?.Get(id);
        }

        private OriginalEncyclopaedia LoadEnglishBook()
        {
            if (bookFolder!=game.Folder || book==null)
            {
                bookFolder=game.Folder;
                book=null;
                try { book=new OriginalEncyclopaedia(bookFolder); }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
                { Debug.LogWarning("Encyclopaedia: "+e.Message); }
            }
            return book;
        }

        internal static int BuildingArticle(int model) => model switch
        {
            1 or 2 or 3 => 13, 4 => 14, 5 => 16, 6 => 17, 7 => 15, 8 => 18,
            13 or 14 => 19, 15 or 16 => 20, 17 => 21, _ => 12
        };

        internal static int PersonArticle(UnitRole role) => role switch
        {
            UnitRole.Shaman=>40,UnitRole.Brave=>41,UnitRole.Warrior=>42,UnitRole.Firewarrior=>43,
            UnitRole.Preacher=>44,UnitRole.Spy=>45,_=>39
        };

        private static int SpellArticle(IslandSpell spell) => spell switch
        {
            IslandSpell.Blast=>23,IslandSpell.Convert=>24,IslandSpell.GhostArmy=>25,IslandSpell.Swarm=>26,
            IslandSpell.Invisibility=>27,IslandSpell.LandBridge=>28,IslandSpell.Lightning=>29,IslandSpell.Hypnotism=>30,
            IslandSpell.Whirlwind=>31,IslandSpell.Swamp=>32,IslandSpell.Flatten=>33,IslandSpell.Earthquake=>34,
            IslandSpell.Erosion=>35,IslandSpell.Firestorm=>36,IslandSpell.AngelOfDeath=>37,IslandSpell.Volcano=>38,
            IslandSpell.MagicalShield=>59,IslandSpell.Teleport=>60,IslandSpell.Bloodlust=>61,IslandSpell.Armageddon=>62,
            _=>22
        };

        private bool QueryHit(Rect rect,int page)
        {
            if (!QueryActive || !GUI.enabled || !rect.Contains(Event.current.mousePosition)) return false;
            var e=Event.current;
            if (e.type==EventType.MouseDown && e.button<=1)
            {
                if (e.button==0) OpenArticle(page);
                else QueryActive=false;
                e.Use();
            }
            return true;
        }

        private void LayoutBook(float width)
        {
            if (articleId==layoutArticle && width==layoutWidth) return;
            layoutArticle=articleId; layoutWidth=width;
            bookLines.Clear();
            float x=0, y=0;
            foreach (var word in article.Words)
            {
                if (word.Text=="\n") { x=0; y+=LineStep; continue; }
                float w=word.Gauge>=0 ? 150 : Modern?paint.Measure(word.Text,18):game.Art.BookWidth(word.Text);
                float gap=word.SpaceBefore && x>0 ? (Modern?5:game.Art.BookWidth(" ")) : 0;
                if (x>0 && x+gap+w>width) { x=0; y+=LineStep; gap=0; }
                int last=bookLines.Count-1;
                if (last>=0 && x>0 && word.Gauge<0)
                {
                    var run=bookLines[last];
                    if (run.gauge<0 && run.link==word.Link && run.bold==word.Bold)
                    {
                        run.rect.width+=gap+w;
                        run.text+=(gap>0 ? " " : "")+word.Text;
                        bookLines[last]=run;
                        x+=gap+w;
                        continue;
                    }
                }
                x+=gap;
                bookLines.Add((new Rect(x,y,w,LineStep),word.Text,word.Link,word.Gauge,word.Bold));
                x+=w;
            }
            pageHeight=y+LineStep;
        }

        private void DrawEncyclopaedia(float width,float height)
        {
            if(Modern) {DrawSunGuide(width,height);return;}
            var frame=new Rect(0,0,Mathf.Min(605,width-28),Mathf.Min(480,height-40));
            frame.center=new Vector2(width*.5f,height*.5f);
            Fill(frame,RuneGold);
            DrawPanelStone(Inset(frame,2),700);
            var title=new Rect(frame.x+10,frame.y+8,frame.width-20,33);
            DrawButtonFrame(title,true,false);
            Inscription(Inset(title,3),article?.Title ?? "Populous Encyclopaedia",true);
            var paper=new Rect(frame.x+12,title.yMax+7,frame.width-24,frame.height-105);
            Fill(paper,RuneShade);
            Fill(Inset(paper,2),new Color32(45,25,17,255));
            var body=new Rect(paper.x+11,paper.y+6,paper.width-36,paper.height-12);
            var e=Event.current;
            if (e.type==EventType.MouseDown && Time.frameCount==articleFrame) e.Use();
            if (article!=null)
            {
                LayoutBook(body.width);
                float max=Mathf.Max(0,pageHeight-body.height);
                if (e.type==EventType.ScrollWheel && paper.Contains(e.mousePosition))
                { bookOffset+=e.delta.y*LineStep; e.Use(); }
                if (e.type==EventType.KeyDown)
                {
                    if (e.keyCode==KeyCode.PageDown) { bookOffset+=body.height-LineStep; e.Use(); }
                    else if (e.keyCode==KeyCode.PageUp) { bookOffset-=body.height-LineStep; e.Use(); }
                    else if (e.keyCode==KeyCode.Home) { bookOffset=0; e.Use(); }
                    else if (e.keyCode==KeyCode.End) { bookOffset=max; e.Use(); }
                }
                bookOffset=Mathf.Clamp(bookOffset,0,max);
                if (max>0)
                    bookOffset=GUI.VerticalScrollbar(new Rect(paper.xMax-20,body.y,16,body.height),bookOffset,body.height,0,pageHeight);
                int destination=-1;
                GUI.BeginGroup(body);
                var ink=GUI.color;
                foreach (var run in bookLines)
                {
                    var r=run.rect;
                    r.y-=bookOffset;
                    if (r.yMax<=0 || r.y>=body.height) continue;
                    if (run.gauge>=0)
                    {
                        var bar=new Rect(r.x,r.y+5,r.width,10);
                        Fill(bar,RuneShade); Fill(Inset(bar,1),Color.black);
                        Fill(new Rect(bar.x+1,bar.y+1,(bar.width-2)*Mathf.Clamp01(run.gauge/20f),bar.height-2),ChargeBlue);
                        continue;
                    }
                    bool linked=run.link>=0, hover=linked && r.Contains(e.mousePosition);
                    if (linked && GUI.Button(r,GUIContent.none,GUIStyle.none)) destination=run.link;
                    GUI.color=linked ? (hover ? Color.white : new Color(.79f,.91f,1f)) :
                        run.bold ? Color.white : new Color(.92f,.91f,.86f);
                    if (!game.Art.DrawBookText(r,run.text)) Text(r,run.text,15,Paper,run.bold);
                    GUI.color=ink;
                    if (linked) Fill(new Rect(r.x,r.yMax-2,r.width,1),hover ? RuneLight : RuneShade);
                }
                GUI.EndGroup();
                if (destination>=0) OpenArticle(destination);
            }
            else Text(body,"The English help text could not be read from the selected Enhanced Edition folder.",16,Paper,false,true);
            float y=frame.yMax-40;
            if (BookButton(new Rect(frame.x+12,y,106,29),"Back",articleHistory.Count>0))
            {
                var previous=articleHistory.Pop();
                OpenArticle(previous.id,false,previous.offset);
            }
            if (BookButton(new Rect(frame.center.x-70,y,140,29),"Contents",articleId!=0)) OpenArticle(0);
            if (BookButton(new Rect(frame.xMax-118,y,106,29),"Close",true)) ResetBook();
        }

        private bool BookButton(Rect rect,string name,bool available)
        {
            bool click=PanelButton(rect,false,available);
            Inscription(Inset(rect,3),name,true);
            return click;
        }
    }

    public sealed partial class IslandSession
    {
        private int QueryWorld()
        {
            if (hoveredFollower.HasValue) return IslandHud.PersonArticle(UnitAt(hoveredFollower.Value).Role);
            if (hoveredEnemy!=null) return IslandHud.PersonArticle(hoveredEnemy.Role);
            if (PointedSettlement!=null) return IslandHud.BuildingArticle(PointedSettlement.Model);
            if (HoveredEnemyBuilding!=null) return IslandHud.BuildingArticle(HoveredEnemyBuilding.Model);
            if (hoveredBoat!=null) return hoveredBoat.IsBalloon ? 11 : 10;
            if (pointedWood!=null) return 3;
            if (hoveredSite.HasValue) return hoveredSite==WorshipSite.Vault ? 7 : 6;
            if (!HoverCell.HasValue) return 2;
            var cell=HoverCell.Value;
            bool Near(float x,float z) => Mathf.Abs(GridRoutes.Delta(cell.x,x,Map.Size))<1.2f &&
                Mathf.Abs(GridRoutes.Delta(cell.y,z,Map.Size))<1.2f;
            foreach (var p in Sim.Wildmen) if (p.IsWild && Near(p.X,p.Z)) return 9;
            foreach (var site in Sim.Dwellings)
                if (site.Walls?.Destroyed != true && Near(site.X,site.Z)) return IslandHud.BuildingArticle(site.Model);
            if (Near(Map.ShamanSpawn.x,Map.ShamanSpawn.y)) return 5;
            return GridRoutes.WalkHeight(Map,cell.x,cell.y)<=Map.WaterHeight ? 4 : 2;
        }
    }
}
