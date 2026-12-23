using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        internal bool ShowLevelStatus;
        private static readonly string[] StatusLabels={
            "Fights Won","Fights Lost","Enemy Tribes Destroyed","Enemy Followers Killed",
            "Enemy Buildings Destroyed","Enemy Shaman Kills","Own Followers Lost",
            "Own Buildings Destroyed","Own Shaman Deaths","Vaults of Knowledge Raided"
        };
        private static readonly int[] StatusRows={-83,-65,-40,-22,-4,14,39,57,75,100};

        private void DrawLevelStatus()
        {
            if (!ShowLevelStatus || DialogOpen || game.ArenaView) return;
            int x=Screen.width/2, y=Screen.height/2;
            float pixel=1/Scale;
            var tint=GUI.color;
            GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*.36f);
            DrawPanelStone(new Rect((x-191)*pixel,(y-182)*pixel,382*pixel,364*pixel),700);
            GUI.color=tint;

            var book=LoadEnglishBook();
            string Name(int id,string fallback) => book?.Hint(id) ?? fallback;
            void Line(string text,int left,int top,bool center=false)
            {
                if (center) left-=game.Art.NarrativeWidth(text)/2;
                var area=new Rect(left*pixel,top*pixel,380*pixel,19*pixel);
                if (!game.Art.DrawStatusText(area,text,pixel)) Text(area,text,15,Paper);
            }

            Line("23 : "+Name(714,"Inferno"),x,y-171,true);
            Line(Name(287,"Player")+" 1.",x,y-153,true);
            int status=game.Sim.SkirmishEnded ? (game.Sim.SkirmishWon ? 736 : 737) : 738;
            Line(Name(735,"Level Status")+": "+Name(status,status==736 ? "Completed" : status==737 ? "Failed" : "On Going"),x,y-135,true);
            Line(Name(740,"Time Taken"),x-175,y-108);
            Line(":",x+85,y-108);
            int seconds=game.Sim.TickNumber/ClockTurnsPerSecond;
            Line($"{seconds/3600:D2}:{seconds/60%60:D2}:{seconds%60:D2}",x+142,y-108,true);
            for (int i=0;i<StatusRows.Length;i++)
            {
                int row=y+StatusRows[i];
                Line(Name(741+i,StatusLabels[i]),x-175,row);
                Line(":",x+85,row);
                Line(game.Sim.LevelCount(game.Sim.Viewer,(LevelStat)i).ToString(),x+139,row,true);
            }
        }
    }

    public sealed partial class IslandSession
    {
        private float? statusKeyDown;
        private bool panningWithStatusKey;

        private bool ReadStatusShortcut(Keyboard keys,bool active)
        {
            if (!active || !Sim.IsFourTribeMatch || keys==null)
            {
                statusKeyDown=null;
                return false;
            }
            // In the modern layout, S stops orders and F5 opens the ledger.
            if(IslandHud.Modern)
            {
                if(keys.f5Key.wasPressedThisFrame)hud.ShowLevelStatus=!hud.ShowLevelStatus;
                return false;
            }
            if (keys.sKey.wasPressedThisFrame)
            {
                statusKeyDown=Time.unscaledTime;
                panningWithStatusKey=false;
            }
            if (statusKeyDown is not float pressedAt) return false;
            if (Time.unscaledTime-pressedAt>=.18f || keys.aKey.isPressed || keys.dKey.isPressed || keys.wKey.isPressed ||
                keys.leftArrowKey.isPressed || keys.rightArrowKey.isPressed || keys.ctrlKey.isPressed ||
                keys.shiftKey.isPressed || keys.altKey.isPressed)
                panningWithStatusKey=true;
            if (keys.sKey.wasReleasedThisFrame)
            {
                if (!panningWithStatusKey) hud.ShowLevelStatus=!hud.ShowLevelStatus;
                statusKeyDown=null;
            }
            return !panningWithStatusKey;
        }
    }
}
