using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal SimUnit SwingTarget;
        internal int StrikeDue = -1;
        internal CombatAction LastSwing;
        internal bool OpeningSwing;
        internal int ContactTurn = -1;
        internal int ContactDelay => StrikeDue - CombatActionTurn;
    }

    public sealed partial class IslandSimulation
    {
        // Apply the same order restrictions to AI assignments, commands
        // for individual roles and ordinary player movement.
        private bool CommittedToEncounter(SimUnit person) => person.ListeningTo!=null || BoundToFight(person);

        // Both sides of a formed fight are committed, including the short recoil
        // before they close again. Being thrown clear by a spell breaks contact.
        private bool BoundToFight(SimUnit person)
        {
            if (!IsSkirmish) return false;
            if (person.DoorwayClashTurn>=0) return true;
            var opponent=person.AttackTarget;
            if (opponent!=null && opponent.IsAlive && !Allied(person.Tribe,opponent.Tribe) &&
                (person.InCombat || person.TribalFight!=null ||
                    OnShores && person.HasAttackOrder && person.ContactAfter>0 && TickNumber<=person.ContactAfter+4 &&
                    !opponent.IsAirborne && !opponent.IsInsideHut) && DistanceSquared(person,opponent)<=2.25f)
                return true;
            if (person.TribalFight is not { } fight) return false;
            var others=Allied(fight.Challengers,person.Tribe) ? fight.Defenders : fight.Attackers;
            foreach (var other in others)
                if (other.IsAlive && other.AttackTarget==person && DistanceSquared(person,other)<=2.25f) return true;
            return false;
        }

        // Commit the move before the hit. The staff and body animation use
        // these same contact and recovery turns, including the opening shove.
        private void StrikeVillager(SimUnit attacker,SimUnit victim)
        {
            if (attacker.SwingTarget!=null || attacker.CombatAction!=CombatAction.Idle ||
                attacker.ListeningTo!=null || attacker.Role==UnitRole.Preacher && !PriestCanFight(victim)) return;
            bool opening=attacker.OpeningPush;
            if (!opening && DisperseFightingGhosts(attacker,victim)) return;
            var action=CombatAction.Push;
            if (!opening)
            {
                int roll=combatRandom.Next(10);
                action=roll<2 ? CombatAction.Push : roll<6 ? CombatAction.Punch : CombatAction.Kick;
                if (action==attacker.LastSwing)
                    action=action==CombatAction.Kick ? CombatAction.Punch : CombatAction.Kick;
            }
            bool staff=attacker.Role==UnitRole.Shaman;
            int impact=action==CombatAction.Kick ? 5 : staff || action==CombatAction.Push ? 4 : 3;
            int duration=impact+(staff || action==CombatAction.Kick ? 6 : 5);
            attacker.OpeningSwing=opening;
            attacker.OpeningPush=false;
            if (opening) attacker.OpeningShoveTurn=TickNumber;
            attacker.SwingTarget=victim;
            attacker.CombatAction=attacker.LastSwing=action;
            attacker.CombatActionTurn=TickNumber;
            attacker.StrikeDue=TickNumber+impact;
            attacker.PoseEnds=TickNumber+duration;
            attacker.NextStrike=attacker.PoseEnds+combatRandom.Next(3,8);
            Face(attacker,victim.X,victim.Z);
        }

        private void AdvanceClashes()
        {
            ResolveSwing(Shaman);
            foreach (var ally in braves) ResolveSwing(ally);
            foreach (var enemy in enemies) ResolveSwing(enemy);
        }

        private void ResolveSwing(SimUnit attacker)
        {
            if (attacker.SwingTarget is not { } victim || TickNumber<attacker.StrikeDue) return;
            attacker.SwingTarget=null;
            if (attacker.AttackTarget!=victim || !attacker.IsAlive || !victim.IsAlive ||
                !attacker.InCombat || attacker.IsAirborne || attacker.GroundShoved || attacker.IsPanicking ||
                victim.IsAirborne || victim.GroundShoved || victim.IsInsideHut || victim.IsDrowning ||
                attacker.IsDrowning || attacker.ListeningTo!=null || HoldingPlayerCast(attacker) ||
                attacker.CombatAction!=attacker.LastSwing || Allied(attacker.Tribe,victim.Tribe)) return;
            float reach=attacker.Role==UnitRole.Shaman ? .57f : .49f;
            if (DistanceSquared(attacker,victim)>reach*reach) return;
            Face(attacker,victim.X,victim.Z);
            bool opening=attacker.OpeningSwing;
            attacker.ContactTurn=TickNumber;
            var action=attacker.CombatAction;
            if (opening) MeleeStrike?.Invoke(attacker,victim,0,0);
            else
            {
                int strength=attacker.Role switch
                {
                    UnitRole.Warrior => 314, UnitRole.Shaman => 159,
                    UnitRole.Brave => 108, _ => 79
                };
                int weight=action==CombatAction.Push ? 72 : action==CombatAction.Kick ? 118 : 100;
                int effort=72 + 28*attacker.Life/attacker.MaxLife;
                int damage=strength*weight*effort/10000*(attacker.IsBloodlusted ? 3 : 1);
                ResolveFightBlow(attacker,victim,damage);
            }
            if (!victim.IsAlive || action!=CombatAction.Push) return;
            foreach (var pending in pushes) if (pending.Victim==victim) return;
            // Recoil follows the contact normal. Heavy fighters stand their ground
            // against a smaller attacker. No impulse is applied before contact.
            int power=attacker.Role==UnitRole.Warrior ? 134 : attacker.Role==UnitRole.Shaman ? 114 : 95;
            int mass=victim.Role==UnitRole.Warrior ? 128 : victim.Role==UnitRole.Shaman ? 112 : 100;
            int forward=(opening ? combatRandom.Next(128,169) : combatRandom.Next(56,93))*power/mass;
            int sideways=combatRandom.Next(-forward/4,forward/4+1);
            pushes.Add(new MeleePush {
                Attacker=attacker, Victim=victim, Opening=opening, Contact=TickNumber,
                StepX=(attacker.FacingX*forward-attacker.FacingZ*sideways)/512f,
                StepZ=(attacker.FacingZ*forward+attacker.FacingX*sideways)/512f
            });
        }

        private void ResolveFightBlow(SimUnit attacker,SimUnit victim,int damage)
        {
            MeleeStrike?.Invoke(attacker,victim,damage,0);
            if (damage<victim.Life)
            {
                ApplyBlow(victim,damage,attacker.Tribe,melee:true);
                return;
            }
            if (attacker.TribalFight is { } fight)
            {
                CountStat(fight.WinnerAfter(victim),LevelStat.FightsWon);
                CountStat(victim.Tribe,LevelStat.FightsLost);
            }
            ApplyPersonDamage(victim,damage,1,attacker.Tribe,keepTowerSeat:false,countFightWin:false,melee:true);
        }
    }
}
