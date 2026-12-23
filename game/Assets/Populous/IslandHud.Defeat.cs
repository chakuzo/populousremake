using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private bool defeatOpen,resultDismissed;
        private float defeatedAt;
        private void SpectatorVisit(Rect row,Tribe tribe)
        {
            if(!Spectating)return;
            if(Painting && Hot(row))Rim(row,Shine,1);
            if(!Click(row))return;
            ShowLevelStatus=false;
            VisitMapLocation(TribeDestination(tribe,true));
        }

        private bool watchingSurvivors;
        private Vector2 TribeDestination(Tribe tribe,bool seekShaman)
        {
            var sim=game.Sim;
            SimUnit leader=null;
            if(seekShaman)
            {
                if(sim.OnShores || tribe==sim.Viewer)leader=sim.LeaderOf(tribe);
                else foreach(var rival in sim.Enemies)
                    if(rival.Tribe==tribe && rival.Role==UnitRole.Shaman && rival.IsAlive)
                    { leader=rival;break; }
            }
            if(leader is {IsAlive:true,IsDying:false})
            {
                if(leader.Boat is {} boat)return new Vector2(boat.X,boat.Z);
                if(leader.IsInsideHut && leader.HutOrder is {} hut)return new Vector2(hut.X,hut.Z);
                return new Vector2(leader.X,leader.Z);
            }
            var home=sim.TribalOrigin(tribe);
            return new Vector2(home.x,home.z);
        }
        internal bool Spectating
        {
            get=>watchingSurvivors || Room?.Watching==true;
            private set=>watchingSurvivors=value;
        }

        internal bool ReadDefeat(Keyboard keys)
        {
            if(!Modern || !game.Sim.IsFourTribeMatch || AtTitle || Spectating)return false;
            var sim=game.Sim;
            if(!defeatOpen)
            {
                // Do not take focus from a chat entry, save dialog, or the
                // replay that is rebuilding the island for a returning seat.
                if(DialogOpen || Room?.CatchingUp==true || Room?.Rebuilding==true ||
                    !sim.TribeDefeated(sim.Viewer) || sim.SkirmishEnded && sim.SkirmishWon)return false;
                game.StopGivingOrders();
                WorldView=globeDragging=false;
                journey=0;
                CloseEvents();
                ResetBook();
                defeatOpen=true;
                defeatedAt=Time.unscaledTime;
                game.PlayButton(ButtonNote.Off);
            }
            if(Application.isFocused && keys!=null && Time.unscaledTime-defeatedAt>.18f &&
                (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                keys.numpadEnterKey.wasPressedThisFrame))WatchSurvivors();
            return true;
        }

        private void WatchSurvivors()
        {
            defeatOpen=false;
            Spectating=true;
            resultDismissed=game.Sim.SkirmishEnded;
        }

        private void DrawDefeat(float w,float h)
        {
            var sim=game.Sim;
            float t=Mathf.Clamp01((Time.unscaledTime-defeatedAt)*2.7f);
            float rise=24*Mathf.Pow(1-t,3);
            float x=w*.5f,y=h*.49f+rise;
            bool ended=sim.SkirmishEnded;
            bool hasAllies=false;
            for(int i=0;i<sim.TribeSlots;i++)
                if((Tribe)i!=sim.Viewer && sim.ActiveTribe((Tribe)i) && !sim.TribeDefeated((Tribe)i) &&
                    sim.Allied(sim.Viewer,(Tribe)i))hasAllies=true;

            var r=new Rect(x-277,y-112,554,232);
            Color light=ended && sim.SkirmishWon ? Shine : Fire;
            if(Painting)
            {
                Tint(new Rect(0,0,w,h),paint.Shade,Tone(0x160503,.4f));
                Tint(new Rect(x-531,y-178,1062,356),paint.Glint,Tone(0x0a0404,.92f));
                Tint(Centre(new Vector2(x,y-98),287),paint.Falloff,Fade(light,.46f));
                paint.Plaque(r,33,true);
                paint.Frieze(new Rect(x-353,r.y-13,706,96));
                paint.Emblem(new Rect(x-45,r.y-72,90,86));
                paint.Label(new Rect(r.x,r.y+9,r.width,54),ended && sim.SkirmishWon?"Team victory":
                    hasAllies?"Your tribe has fallen":"Defeat",37,light,TextAnchor.MiddleCenter,true);
                string detail=ended ? sim.OnShores?WinnerName():"Your tribe has fallen":
                    hasAllies?"Your allies are still fighting.":"Your tribe has fallen. The battle continues.";
                paint.Label(new Rect(r.x+16,r.y+78,r.width-32,34),detail,19,White);
                paint.Label(new Rect(r.x+16,r.y+113,r.width-32,24),
                    (ended?"Final time   ":"Match time   ")+ClockTime(sim.MatchTime),15,Silver);
                SunDivider(x,r.y+147,225);
            }
            if(SunKey(new Rect(r.x+31,r.y+161,300,47),ended?"View island    [Enter]":"Spectate    [Enter]",true,true,18))
                WatchSurvivors();
            else if(SunKey(new Rect(r.x+342,r.y+161,181,47),"Statistics",false,true,17))
            {
                WatchSurvivors();
                ShowLevelStatus=true;
            }
        }

        private void DrawSpectatorRail()
        {
            var sim=game.Sim;
            float s=RailScale;
            var body=Rail(3,131,192,586);
            AmberBorder(body);
            Box(In(body,3),Tone(0x24190f,.94f));
            paint.Label(Rail(8,135,182,35),sim.SkirmishEnded?"Match over":"Spectating",19*s,Shine,TextAnchor.MiddleCenter,true);
            for(int i=0;i<sim.TribeSlots;i++)
            {
                var tribe=(Tribe)i;
                if(!sim.ActiveTribe(tribe))continue;
                var row=Rail(8,177+i*59,182,51);
                var flag=ReportFlag(tribe);
                bool dead=sim.TribeDefeated(tribe);
                bool hot=Hot(row);
                var ink=ChartInk(tribe);
                Box(row,hot?Tone(0x604326):Tone(0x372516));
                Rim(row,hot?Shine:Metal,s);
                var leader=sim.LeaderOf(tribe);
                Box(flag,Color.Lerp(Obsidian,ink,.72f));
                paint.Face(In(flag,2*s),leader,game.Sim);
                if(dead || !leader.IsAlive)Box(flag,Fade(Obsidian,dead?.72f:.47f));
                Rim(flag,dead?Metal:ink,s);
                string name=TribalName(tribe);
                int count=game.TribePopulation(tribe);
                int pixels=Mathf.Max(8,Mathf.RoundToInt(15*s*Scale));
                while(pixels>8 && paint.Measure(name,pixels)>121*s*Scale)pixels--;
                float size=pixels/Scale;
                paint.Label(Rail(58,180+i*59,129,23),name,size,dead?Ash:White,TextAnchor.MiddleLeft);
                string detail=dead?"Fallen":sim.SkirmishEnded && sim.Won(tribe)?"Winner":count+(count==1?" person":" people");
                if(Room.Watching && !dead && !sim.SkirmishEnded)
                    detail=sim.StewardOf(tribe)+"  ·  "+count;
                paint.Label(Rail(58,201+i*59,129,23),detail,13*s,dead?Ash:Color.Lerp(ink,White,.4f),TextAnchor.MiddleLeft);
                if(Click(row))
                {
                    VisitMapLocation(TribeDestination(tribe,true));
                }
            }
            if(CoastKey(Rail(10,658,178,43),"Statistics    [F5]"))ShowLevelStatus=true;
        }
    }

    public sealed partial class IslandSession
    {
        internal void StopGivingOrders()
        {
            ShowInterface();
            ReleasePointer();
            CancelTargeting();
            ClearSelection();
        }
    }
}
