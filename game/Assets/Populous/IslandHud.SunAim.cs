using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private bool DrawSunTargetStatus(float w,float h)
        {
            if(game.SelectionBox.HasValue)return false;
            if(QueryActive)
            {
                SunNotice(w,h,"Click a person, building or spell to inspect   /   Esc to cancel",Mana);
                return true;
            }
            if(game.AimingAdvance || game.QuickAdvance && game.HoverCell.HasValue)
            {
                bool queue=Keyboard.current?.shiftKey.isPressed==true;
                string action=game.AimingAdvance?"Right-click a destination    /    Esc to cancel":"Right-click a destination";
                SunNotice(w,h,(queue?"Queue attack move":"Attack move")+"    \u00b7    "+action,Shine);
                return true;
            }
            if(game.PlacingHut && game.HoveredHutPlacement is HutPlacementAssessment site)
            {
                int id=game.Sim.IsFourTribeMatch?game.SettlementModel:7;
                int slot=PlanSlot(id);
                string structure=slot<0?"Plan":StructureNames[slot];
                bool ok=site.BlockedCells==0;
                string action=ok?id==13?"Click to build    /    Space to rotate":"Click to place":
                    id==13 && game.Slipway==null?"Extend your land to a low beach    /    Tab to check":
                    (site.Reasons&HutPlacementReason.Scorched)!=0?"Scorched land needs time to recover":
                    id==13?"Choose a low beach    /    Tab to find a site":PlacementHint().title;
                SunNotice(w,h,structure+"    \u00b7    "+action,ok?Life:Fire);
                return true;
            }
            if(game.Targeting && game.HoveredCastTarget is IslandSimulation.CastTarget target)
            {
                // The armed icon already identifies a legal cast. Reserve
                // the banner for a change of action or a blocked target.
                if(target==IslandSimulation.CastTarget.Available)return true;
                var caster=game.Sim.MyShaman;
                bool approach=target==IslandSimulation.CastTarget.OutOfRange && game.Sim.CanApproachSpell(caster);
                bool immediate=game.AutoCastSpells ^ (Keyboard.current?.altKey.isPressed==true);
                string verb=caster.Boat is {} ship ? ship.IsBalloon ? "Fly" : "Sail" : caster.InGuardTower ? "Leave tower and walk" : "Walk";
                string text=approach?verb+(immediate?" into range and cast":" into range"):
                    target==IslandSimulation.CastTarget.OutOfRange?"Out of range":game.Sim.IsShamanCasting?"Already casting":"Cannot cast here";
                SunNotice(w,h,SpellTitle((int)game.ArmedSpell)+"    \u00b7    "+text,approach?Mana:Fire);
                return true;
            }
            if(game.AimedMarsh is WorldLandscape.Pool pool)
            {
                bool yours=pool.Hazard.Cast.Owner==game.Sim.Viewer;
                string action=yours?"Shift + right-click to drain":"Keep people clear";
                string left=pool.Hazard.Remaining==1?"1 capture left":$"{pool.Hazard.Remaining} captures left";
                SunNotice(w,h,$"Swamp  \u00b7  {left}    /    {action}",Fire);
                return true;
            }
            if(!string.IsNullOrEmpty(game.Notice) && !game.ShowNoticeInWorld)
            {
                // Moving groups already have a ground cue. Retain messages with
                // useful decisions such as a queued cast or an unstaffed plan.
                if(game.Notice.StartsWith("Moving into ") || game.Notice.StartsWith("Plan placed") ||
                    game.Notice.StartsWith("Hut plan") || game.Notice.StartsWith("Choose ") ||
                    game.Notice.StartsWith("Move the Shaman") || game.Notice.EndsWith("unavailable."))
                {
                    SunNotice(w,h,game.Notice,Shine);
                    return true;
                }
            }
            return false;
        }
    }
}
