using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Resolve just the posture and the small amount of space needed for the
    // visible bodies. Formation slots, contact range, blows and throws all
    // remain on their unmodified simulation coordinates.
    internal struct MeleeStance
    {
        private Vector2 offset,lastAxis;
        private float lastTurn,releaseTurn,braceUntil;
        private bool thrown;
        internal float Reach,Height,Prepare;
        internal bool Guard,Skidding;
        internal float SkidAge,Recoil;
        private float recoilWeight;
        private float recoilTurn;
        internal void React(float contact,SimUnit attacker,SimUnit person)
        {
            recoilTurn=contact;
            recoilWeight=attacker.Role==UnitRole.Warrior ? 1 : attacker.Role==UnitRole.Shaman ? .89f : .71f;
            lastAxis=new Vector2(WorldMap.Near(attacker.X,person.X)-person.X,WorldMap.Near(attacker.Z,person.Z)-person.Z).normalized;
            braceUntil=contact+13;
        }

        internal float Reaction(float turn,float phase,float end)
        {
            if(recoilTurn<=0 || turn-recoilTurn>6 || recoilTurn>=end)return phase;
            return .26f+.74f*InverseLerp(recoilTurn,end,turn);
        }

        // Time-warp each authored pose around the actual wind-up. If an
        // attack is interrupted before that turn, there is no hit event.
        internal static float StrikePhase(UnitRole role,CombatAction action,float phase,int delay,int duration)
        {
            if(delay<=0 || delay>=duration || action is not (CombatAction.Punch or CombatAction.Kick or CombatAction.Push))
                return phase;
            float key=role==UnitRole.Shaman ? .46f : action switch
            {
                CombatAction.Punch=>.38f, CombatAction.Kick=>.43f, _=>.46f
            };
            float hit=(float)delay/duration;
            return phase<hit ? key*phase/hit : Lerp(key,1,InverseLerp(hit,1,phase));
        }

        internal void Apply(SimUnit person,WorldMap map,float turn,ref Vector2 position,ref Vector2 facing)
        {
            var victim=person.AttackTarget;
            float dt=turn-lastTurn;
            bool reset=dt<0 || dt>5 || person.RelocatedTurn==FloorToInt(turn);
            if(reset)this=default;
            lastTurn=turn;
            bool delivered=person.ContactTurn>=0 && turn>=person.ContactTurn && turn-person.ContactTurn<2.75f;
            float lastReach=Reach,lastHeight=Height;
            Reach=Height=Prepare=0;
            float since=turn-recoilTurn;
            Recoil=recoilWeight*SmoothStep(0,1,since/.95f)*(1-SmoothStep(0,1,(since-.95f)/2.9f));
            Guard=false;
            Vector2 desired=Vector2.zero;
            bool free=person.IsAlive && !person.IsInsideHut && person.Boat==null && !person.IsDrowning;
            bool active=free && victim?.IsAlive==true && !person.IsAirborne && !person.GroundShoved &&
                person.DoorwayClashTurn<0 && victim.DoorwayClashTurn<0 &&
                person.Relief is not (ReliefStage.Approach or ReliefStage.Enter);
            var action=person.DrawnAction(FloorToInt(turn));
            bool striking=action is CombatAction.Punch or CombatAction.Kick or CombatAction.Push;
            if(active)
            {
                Vector2 delta=new(WorldMap.Near(victim.X,person.X)-person.X,WorldMap.Near(victim.Z,person.Z)-person.Z);
                float gap=delta.magnitude;
                if(gap<.69f && (person.InCombat || striking || person.HasAttackOrder))
                {
                    Vector2 axis=gap>.008f?delta/gap:facing.normalized;
                    bool close=person.InCombat || striking;
                    if(close || gap<.48f)
                    {
                        lastAxis=axis;
                        braceUntil=Max(braceUntil,turn+5.5f);
                        if(action is not (CombatAction.Flinch or CombatAction.Pushed))facing=axis;
                    }

                    // A group encircling a defender makes room on the outside.
                    // Two lone fighters share the short step back between them.
                    bool centre=person.TribalFight?.Anchor==person;
                    bool pair=person.TribalFight==null && victim.AttackTarget==person;
                    float size=person.Role==UnitRole.Shaman || victim.Role==UnitRole.Shaman?.378f:
                        person.Role==UnitRole.Warrior || victim.Role==UnitRole.Warrior?.367f:.352f;
                    float extra=Max(0,size-gap);
                    desired=-axis*Min(.174f,extra*(centre?0:pair?.5f:1));
                    Reach=Clamp(gap+extra,.31f,.46f);
                    Height=victim.Role==UnitRole.Shaman?.406f:victim.Role==UnitRole.Brave?.344f:.372f;
                    float slope=map.SurfaceHeight(victim.X,victim.Z)-map.SurfaceHeight(position.x,position.y);
                    Height+=Clamp(slope,-.12f,.105f);
                    Guard=close && gap<=.53f;
                    if(Guard && action==CombatAction.Idle)
                        Prepare=SmoothStep(0,1,InverseLerp(2.8f,.19f,person.NextStrike-turn));
                }
            }

            // The physical push can move the target out of the fight on
            // the very turn we draw contact. Finish at the original spot.
            if(delivered && lastReach>0)
            {
                Reach=lastReach;
                Height=lastHeight;
                if(lastAxis.sqrMagnitude>.5f && striking)facing=lastAxis;
                Guard=true;
            }

            // During the release the simulation's facing vector is a velocity.
            // Preserve the opponent's heading as the stance gives way to a skid.
            bool push=free && (person.GroundShoved || person.IsAirborne);
            if(push && !thrown && (action==CombatAction.Pushed || braceUntil>turn))
            {
                releaseTurn=Floor(turn);
                if(lastAxis.sqrMagnitude<.25f)lastAxis=-facing.normalized;
                thrown=true;
            }
            SkidAge=turn-releaseTurn;
            Skidding=push && thrown && SkidAge<4.4f && (person.GroundShoved || SkidAge<.93f);
            if(Skidding)facing=lastAxis;
            if(!push)
            {
                if(thrown && !active)braceUntil=Max(braceUntil,turn+11);
                if(free && !active && turn<braceUntil && !person.IsMoving)
                {
                    facing=lastAxis;
                    Guard=true;
                }
                thrown=false;
            }
            if(!free || person.IsAirborne)offset=default;
            else offset=reset?desired:Vector2.MoveTowards(offset,desired,Max(0,dt)*(desired.sqrMagnitude>0?.124f:.078f));
            position+=offset;
        }
    }
}
