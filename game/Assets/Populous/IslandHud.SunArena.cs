using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private string ArenaName(int seat)=>game.Sim.OnShores
            ? ShoreRules.Colour((int)game.Sim.BannerFor((Tribe)seat))
            : seat==0?"Your tribe":((Tribe)seat).ToString();
        private readonly int[] armySizes=new int[ShoreRules.Seats];
        private IslandSimulation arenaIsland;
        private IslandSimulation previousResult;
        private float resultTime;

        private void DrawArena(float width,float height)
        {
            var sim=game.Sim;
            if(arenaIsland!=sim)
            {
                arenaIsland=sim;
                var ranks=sim.ArenaRanks;
                for(int i=0;i<sim.TribeSlots;i++)
                    armySizes[i]=ranks.Followers[i].Count+(ranks.Shamans[i]==null?0:1);
            }
            float age=sim.ArenaAge+game.RenderTurnFraction;
            float left=sim.ArenaCountdown-game.RenderTurnFraction;
            bool prior=GUI.enabled;
            GUI.enabled=prior && !DialogOpen;

            // Put the standings in the letterbox edge rather than covering
            // the fighters. The bars show the share of each original army left.
            float mid=width*.5f;
            paint.Frieze(new Rect(mid-422,-15,844,sim.OnShores?134:85));
            for(int i=0;i<sim.TribeSlots;i++)
            {
                int n=game.TribePopulation((Tribe)i);
                armySizes[i]=Mathf.Max(n,armySizes[i]);
                var cell=new Rect(mid-292+i%4*146,4+46*(i/4),145,46);
                Color hue=n>0?Standards[(int)sim.BannerFor((Tribe)i)]:Ash;
                bool follow=game.Rig.Watching==i;
                if(follow || Hot(cell))Tint(cell,paint.Shade,Fade(hue,follow?.39f:.21f));
                if(Click(cell,n>0 && !sim.ArenaFinished))game.Rig.WatchArmy(i);
                paint.Orb(new Vector2(cell.x+14,cell.y+17),14,hue);
                paint.Label(new Rect(cell.x+26,cell.y,82,33),ArenaName(i),15,n>0?White:Ash,TextAnchor.MiddleLeft);
                paint.Label(new Rect(cell.x+102,cell.y-1,33,33),n.ToString(),19,hue,TextAnchor.MiddleCenter,true);
                paint.Bar(new Rect(cell.x+8,cell.y+34,123,5),n/(float)Mathf.Max(1,armySizes[i]),follow?White:hue);
                if((i&3)>0)Box(new Rect(cell.x-4,cell.y+4,1,32),Fade(Gilt,.56f));
            }
            if(SunKey(new Rect(14,12,145,38),"Statistics    [F5]"))ShowLevelStatus=true;
            if(SunKey(new Rect(width-221,12,103,38),game.MatchPaused?"Resume":"Pause",game.MatchPaused,game.CanPause))
                game.ToggleSoloPause();
            if(SunKey(new Rect(width-111,12,96,38),"Menu"))OpenSystemMenu();

            if(sim.ArenaFinished && sim.SkirmishEnded)
            {
                GUI.enabled=prior;
                return;
            }
            bool outOfPlay=sim.SkirmishEnded && !sim.SkirmishWon;
            float unfold=1-Mathf.Pow(1-Mathf.Clamp01(age/8),3);
            float rise=height-92+96*(1-unfold);
            string status=age<115 ? "Armageddon" : left>0 ? "Gathering the tribes" :
                outOfPlay ? "Your tribe has fallen" : "Final battle";
            string detail=age<115 ? "The arena rises" :
                left>0 ? $"Battle begins in  {Mathf.CeilToInt(left/CurrentTurnsPerSecond)}s" :
                "Click a tribe to follow    /    Home to reset";
            if(game.Rig.Watching>=0)
            {
                status="Following " + (!sim.OnShores && game.Rig.Watching==0?"your tribe":ArenaName(game.Rig.Watching));
                detail=left>0 ? $"Battle in {Mathf.CeilToInt(left/CurrentTurnsPerSecond)}s    /    Home to reset" :
                    "Scroll to zoom    /    Home to reset";
            }
            paint.Frieze(new Rect(mid-235,rise-5,470,98));
            paint.Label(new Rect(mid-185,rise+11,370,35),status,24,outOfPlay?Fire:Shine,TextAnchor.MiddleCenter,true);
            paint.Label(new Rect(mid-180,rise+45,360,28),detail,15,White);
            if(left>0)
            {
                float portion=age/Mathf.Max(age+left,1);
                paint.Bar(new Rect(mid-111,rise+71,222,3),portion,Shine);
            }
            GUI.enabled=prior;
        }

        private static Rect SunResult(float w,float h) => new(w*.5f-247,h-353,494,144);

        private void DrawSunVerdict(float w,float h)
        {
            if(resultDismissed || game.ArenaView && !game.Sim.ArenaFinished)return;
            var sim=game.Sim;
            if(previousResult!=sim)
            {
                previousResult=sim;
                resultTime=Time.unscaledTime;
                game.PlayButton(sim.SkirmishWon?ButtonNote.On:ButtonNote.Off);
            }
            float u=Mathf.Clamp01((Time.unscaledTime-resultTime)*2.3f);
            float ease=1-Mathf.Pow(1-u,3);
            var r=SunResult(w,h);
            if(game.ArenaView)r.y=h-197;
            r.y+=24*(1-ease);
            bool win=sim.SkirmishWon;
            bool observing=Room?.Watching==true;
            Color hue=observing || win?Shine:Fire;
            float mid=r.center.x;
            if(Painting)
            {
                Tint(new Rect(mid-436,r.y-41,872,231),paint.Glint,Tone(0x02050b,.94f));
                Tint(Centre(new Vector2(mid,r.y+10),151+44*ease),paint.Falloff,Fade(hue,.73f));
                paint.Plaque(r,28,true);
                paint.Frieze(new Rect(mid-317,r.y-16,634,85));
                paint.Emblem(new Rect(mid-33,r.y-49,66,61));
                paint.Label(new Rect(mid-205,r.y+6,410,48),sim.OnShores && sim.WinningSide==-1?"Draw":observing?"Match over":win?"Victory":"Defeat",32,hue,TextAnchor.MiddleCenter,true);
                int seconds=sim.MatchTime/ClockTurnsPerSecond;
                string result=sim.OnShores?WinnerName():win ? "You hold the island" : "Your tribe has fallen";
                if(game.ArenaView)
                {
                    int survivor=-1;
                    for(int i=0;i<sim.TribeSlots;i++)if(game.TribePopulation((Tribe)i)>0)survivor=i;
                    if(survivor>=0)result=ArenaName(survivor)+" holds the arena";
                }
                paint.Label(new Rect(r.x+23,r.y+59,r.width-46,28),
                    $"{result}     \u00b7     {seconds/60:00}:{seconds%60:00}",16,White);
            }
            bool full=sim.IsFourTribeMatch;
            if(full && SunKey(new Rect(r.xMax-44,r.y+11,31,32),"×",false,true,18))resultDismissed=true;
            if(full && SunKey(new Rect(mid-215,r.y+92,205,37),"Statistics    [F5]",false,true,16))ShowLevelStatus=true;
            if(SunKey(new Rect(full?mid+10:mid-102,r.y+92,205,37),"Menu    [Esc]",true,true,16))OpenSystemMenu();
        }
    }
}
