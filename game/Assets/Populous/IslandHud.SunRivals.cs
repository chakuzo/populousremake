using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private SimUnit pressedRival;

        internal bool VisibleRival(SimUnit other)
        {
            if(other==null || !other.IsAlive || other.IsInsideHut || other.IsInvisible || other.Tribe==Sim.Viewer ||
                other.DisplayTribe==Sim.Viewer || other.DisplayTribe==Tribe.Neutral)return false;
            for(int i=0;i<Sim.OtherPeople.Count;i++)if(Sim.OtherPeople[i]==other)return true;
            return false;
        }

        internal void VisitRival(SimUnit target)
        {
            if(!VisibleRival(target))return;
            StopCameraFollow();
            FocusUnit(target);
        }

        internal void ChallengeRival(SimUnit target)
        {
            if(!VisibleRival(target))return;
            var keys=Keyboard.current;
            if(Sim.IsFourTribeMatch && SelectionCount>0 && SelectedBoat==null &&
                (keys?.ctrlKey.isPressed==true || keys?.shiftKey.isPressed==true))
                IssueQueued(new FollowerCommand(FollowerAction.Opponent,target:target),keys.shiftKey.isPressed,
                    new Vector2Int(WrapCell(target.X),WrapCell(target.Z)));
            else AttackRival(target);
        }
    }

    internal sealed partial class IslandHud
    {
        private SimUnit rival;
        internal bool ObservingRival => rival!=null;
        private static Rect RivalRect(float w) => new(w-420,69,336,105);
        private bool OverRival(Vector2 p,float w) => CanInspect && rival!=null && RivalRect(w).Contains(p);

        internal void InspectRival(SimUnit unit)
        {
            if(!game.VisibleRival(unit))return;
            ForgetInspectedPerson();
            game.CloseSettlementInspection();
            rival=unit;
            game.PlayButton();
        }

        private string RivalName(SimUnit unit) =>
            (game.Sim.OnShores ? ShoreRules.Colour((int)game.Sim.BannerFor(unit.DisplayTribe)) : unit.DisplayTribe.ToString())+" "+
            unit.DisplayRole(game.Sim.Viewer)+(game.Sim.Allied(game.Sim.Viewer,unit.DisplayTribe)?"  ·  Ally":"");

        private void DrawRival(float w)
        {
            if(rival==null)return;
            if(!game.VisibleRival(rival) || game.Sim.SkirmishEnded)
            {
                rival=null;
                return;
            }
            if(!CanInspect)return;
            var r=RivalRect(w);
            var reading=game.HealthOf(rival);
            var ink=ChartInk(rival.DisplayTribe);
            var face=new Rect(r.x+13,r.y+14,76,76);
            var title=new Rect(r.x+99,r.y+10,192,29);
            var close=new Rect(r.xMax-43,r.y+12,31,30);
            paint.Plaque(r,21);
            paint.Face(In(face,4),rival,game.Sim);
            paint.Setting(face,Hot(face)?Shine:ink);
            paint.Label(title,RivalName(rival),18,White,TextAnchor.MiddleLeft,true);
            var hp=new Rect(title.x,r.y+46,211,8);
            paint.Bar(hp,reading.Life/(float)Mathf.Max(1,rival.MaxLife),game.Sim.Allied(game.Sim.Viewer,rival.DisplayTribe)?Life:Fire);
            paint.Label(new Rect(hp.x,r.y+58,117,29),HealthText(rival),15,White,TextAnchor.MiddleLeft);
            if(SunKey(close,"\u00d7",false,true,18)){rival=null;return;}
            if(!StatusIcons(new Rect(hp.x+118,r.y+57,95,28),rival))
            {
                string state=rival.IsAirborne?"Airborne":rival.InCombat?"Fighting":rival.HittingBuilding?"Attacking":
                    rival.Boat!=null?"Aboard":rival.IsMoving?"Moving":"Idle";
                paint.Label(new Rect(hp.x+112,r.y+58,99,28),state,15,Silver,TextAnchor.MiddleRight);
            }
            bool ally=game.Sim.Allied(game.Sim.Viewer,rival.DisplayTribe);
            if(!ally && RightPressed(r))game.ChallengeRival(rival);
            if(!QueryHit(face,PersonArticle(rival.DisplayRole(game.Sim.Viewer))) && Click(face))
                game.VisitRival(rival);
            if(ally)Tip(face,RivalName(rival),"Click the portrait to find your ally.");
            else Tip(face,RivalName(rival),"Click the portrait to find this rival.",
                game.SelectionCount>0?"Right-click this panel to attack.":"Select a group to attack.");
        }
    }
}
