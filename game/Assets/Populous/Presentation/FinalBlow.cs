using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Removing a target from a battle frees its formation slot immediately.
    // Finish the last gesture visually. Never give a fallen actor another turn,
    // collision, selection hit or command.
    internal struct FinalBlow
    {
        private SimUnit opponent,fallen;
        private int windUp,duration,drop;
        internal float Contact {get;private set;}
        internal SimUnit Opponent=>opponent;
        private CombatAction attack;
        private Vector2 axis;
        private bool brief,sunk;
        internal float Fade {get;private set;}
        internal float Rise {get;private set;}

        internal void Begin(SimUnit actor,SimUnit victim,float hit)
        {
            opponent=victim;
            windUp=actor.CombatActionTurn;
            duration=actor.CombatActionDuration;
            attack=actor.CombatAction;
            Contact=hit;
            axis=new Vector2(WorldMap.Near(victim.X,actor.X)-actor.X,WorldMap.Near(victim.Z,actor.Z)-actor.Z).normalized;
        }

        internal void Incoming(float hit) => Contact=Max(hit,Contact);

        internal void Fall(SimUnit unit,int tick,bool shortBattle)
        {
            if(unit.IsGhost || unit.IsInsideHut && !unit.InGuardTower || unit.WaterSoul)return;
            fallen=unit;
            brief=shortBattle;
            sunk=false;
            int impact=Contact>=tick && Contact<=tick+4?RoundToInt(Contact):tick;
            drop=Max(impact,brief?unit.RetireTurn:unit.SoulStart);
        }

        internal void Present(SimUnit unit,WorldMap map,float turn,ref int spirit,ref bool present)
        {
            Rise=Fade=0;
            if(!unit.IsAlive && unit.SwampDeath>=0 && !unit.IsGhost &&
                (unit.SoulStart<0 || turn<unit.SoulStart+132))
            {
                // The soul will still rise on its own turn. A casualty must
                // not reappear prone on the pool after it has disappeared.
                float sinking=turn-unit.SwampDeath;
                present=sinking<12;
                spirit=unit.Role==UnitRole.Shaman ? 616 : 416;
                Rise=-1.11f*SmoothStep(0,1,InverseLerp(.0f,11.6f,sinking));
                Fade=SmoothStep(0,1,InverseLerp(6,12,sinking));
                return;
            }
            if(fallen!=unit || unit.IsAlive)
            {
                fallen=null;
                return;
            }
            if(!brief && (unit.SoulStart<0 || unit.WaterSoul || unit.SoulStart>drop))return;
            bool caster=unit.Role==UnitRole.Shaman;
            float age=turn-drop;
            if(age<0)
            {
                present=true;
                spirit=-1;
            }
            else if(brief && (sunk || map.SurfaceHeight(unit.X,unit.Z)<.018f))
            {
                // Small battles have no delayed soul system. A person lost
                // over the water sinks through the surface instead of lying
                // prone on top of it.
                sunk=true;
                if(age<11)
                {
                    spirit=caster?616:416;
                    Rise=-.99f*SmoothStep(0,1,InverseLerp(.06f,11,age));
                    Fade=SmoothStep(0,1,InverseLerp(4,11,age));
                }
            }
            else if(age<4)spirit=caster?680:304;
            else if(brief)
            {
                if(age<10)spirit=caster?352:312;
                else if(age<24)
                {
                    spirit=caster?360:320;
                    Rise=1.26f*Pow(InverseLerp(12,24,age),1.36f);
                    Fade=SmoothStep(0,1,InverseLerp(15,24,age));
                }
            }
            present|=spirit>=0;
        }

        internal CombatAction ContinueSwing(SimUnit actor,float turn,CombatAction current,
            ref Vector2 facing,ref float phase)
        {
            if(opponent==null || opponent.IsAlive || turn<windUp || turn>=windUp+duration ||
                current!=CombatAction.Idle || actor.IsMoving || actor.InCombat ||
                actor.IsAirborne || actor.GroundShoved || actor.Boat!=null)return current;
            facing=axis;
            phase=MeleeStance.StrikePhase(actor.Role,attack,Clamp01((turn-windUp)/duration),
                RoundToInt(Contact)-windUp,duration);
            return attack;
        }
    }
}
