using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private readonly List<SimUnit> enemies = new List<SimUnit>();
        public IReadOnlyList<SimUnit> Enemies => enemies;
        public bool IsSkirmish { get; private set; }
        public bool SkirmishEnded { get; private set; }
        private int? resultTurn;
        internal int MatchTime => resultTurn ?? TickNumber;
        public int LivingEnemies { get; private set; }

        // Stage a blue landing party on the open northern shore of the Dakini village.
        // The four red villagers and their roles come from the installed level.
        internal static IslandSimulation CreateSkirmish(IPlayfield world,
            IReadOnlyList<(UnitRole role, int x, int z)> village, int seed,
            IEnumerable<(int model, int x, int z)> buildings = null)
        {
            if (village.Count == 0) throw new ArgumentException("No Dakini villagers found in World 1.");
            var sim = new IslandSimulation(world, 4, 7, new[] { (3f, 8f), (5f, 8f), (3f, 7f), (5f, 7f) });
            sim.combatRandom = new Random(seed);
            sim.swarmRandom = new Random(unchecked(seed + 2));
            sim.warriorLifeRandom = new Random(unchecked(seed + 1));
            sim.IsSkirmish = true;
            sim.Shaman.SetLife(sim.RollShamanLife());
            for (int i = 0; i < 2; i++)
            {
                var spawn = sim.braves[i];
                sim.braves[i] = new SimUnit(UnitRole.Warrior, spawn.X, spawn.Z, world.Size, Tribe.Blue, sim);
                sim.braves[i].SetLife(sim.RollWarriorLife());
            }
            foreach (var spawn in village)
            {
                var enemy = new SimUnit(spawn.role, spawn.x, spawn.z, world.Size, Tribe.Dakini, sim);
                enemy.SetLife(spawn.role == UnitRole.Shaman ? sim.RollShamanLife() :
                    spawn.role == UnitRole.Warrior ? sim.RollWarriorLife() : sim.combatRandom.Next(768, 1024));
                sim.Face(enemy, sim.Shaman.X, sim.Shaman.Z);
                sim.enemies.Add(enemy);
            }
            if (buildings != null) sim.StartBuildingAttacks(buildings, seed);
            sim.LivingEnemies = sim.enemies.Count;
            sim.SwarmCharges = sim.BlastCharges = sim.LandBridgeCharges = sim.LightningCharges = StoneHead.MaximumCharges;
            return sim;
        }

        private void AdvancePassiveEncounter()
        {
            if (IsFourTribeMatch)
            {
                AdvanceTribalEncounter();
                return;
            }
            for (int i = -1; i < ActiveBraveCount; i++)
            {
                var ally = i < 0 ? Shaman : braves[i];
                var enemy = ally.AttackTarget;
                if (ally.Role == UnitRole.Firewarrior || !ally.IsAlive || !ally.HasAttackOrder || enemy == null || !enemy.IsAlive ||
                    TickNumber < ally.ContactAfter) continue;
                if (ally.IsAirborne || ally.GroundShoved || enemy.IsAirborne || enemy.GroundShoved || enemy.IsPanicking)
                {
                    // Keep the attack order, but reacquire melee contact after the throw.
                    if (ally.InCombat) EndMelee(ally);
                    continue;
                }
                if (!ally.InCombat && DistanceSquared(ally, enemy) <= ContactRange * ContactRange && Reachable(ally, enemy))
                    BeginMelee(ally, enemy);
                if (ally.InCombat && TickNumber >= ally.NextStrike)
                {
                    bool exchange = !ally.OpeningPush;
                    StrikeVillager(ally, enemy);
                    if (exchange && ally.IsAlive && enemy.IsAlive && !enemy.InCombat)
                    {
                        BeginMelee(enemy, ally);
                        enemy.NextStrike = TickNumber;
                    }
                }
            }
            foreach (var defender in enemies)
            {
                if (!defender.InCombat) continue;
                var attacker = defender.AttackTarget;
                if (!defender.IsAlive || defender.IsAirborne || defender.GroundShoved ||
                    attacker == null || !attacker.IsAlive || !attacker.InCombat || attacker.AttackTarget != defender ||
                    attacker.GroundShoved || attacker.IsAirborne || DistanceSquared(attacker, defender) > ContactRange * ContactRange)
                {
                    EndMelee(defender);
                    defender.AttackTarget = null;
                    continue;
                }
                if (TickNumber >= defender.NextStrike) StrikeVillager(defender, attacker);
            }
            if (TickNumber % 8 == 0)
            {
                foreach (var enemy in enemies) Recover(enemy);
                Recover(Shaman);
                for (int i = 0; i < ActiveBraveCount; i++) Recover(braves[i]);
            }
            if ((Prison==null && LivingEnemies==0) || (!Shaman.IsAlive && LivingBraveCount==0)) SkirmishEnded=true;
        }

        private void AdvanceTribalEncounter()
        {
            if (computerOpenings != null && !ArmageddonActive)
                FindIdleTribalOpponents();
            AdvanceTribalMelee(Shaman);
            foreach (var ally in braves) AdvanceTribalMelee(ally);
            foreach (var rival in enemies) AdvanceTribalMelee(rival);
            if (TickNumber % 8 == 0)
            {
                Recover(Shaman);
                foreach (var ally in braves) Recover(ally);
                foreach (var rival in enemies) Recover(rival);
            }
            if (OnShores || computerOpenings!=null && computerOpenings.Length>0) return;
            if ((LivingEnemies == 0 && !TribeCanRecover(false)) ||
                (!Shaman.IsAlive && LivingBraveCount == 0 && !TribeCanRecover(true))) SkirmishEnded = true;
        }

        private void AdvanceTribalMelee(SimUnit attacker)
        {
            ReturnToShrine(attacker);
            if (attacker.ListeningTo!=null) return;
            if(attacker.Advancing)WatchAdvance(attacker);
            ResumeInterruptedMarch(attacker);
            var target = attacker.AttackTarget;
            if (attacker.Role==UnitRole.Preacher && !PriestCanFight(target)) return;
            if (attacker.Relief is ReliefStage.Approach or ReliefStage.Enter ||
                attacker.DoorwayClashTurn>=0 || target?.DoorwayClashTurn>=0 || !attacker.HasAttackOrder || !attacker.IsAlive || HoldingPlayerCast(attacker) || target == null || !target.IsAlive ||
                Allied(target.Tribe,attacker.Tribe) || (attacker.Role == UnitRole.Firewarrior && !attacker.IsGhost && !attacker.DefendingMelee) ||
                TickNumber < attacker.ContactAfter) return;
            if ((target.GroundShoved || target.IsAirborne) && TurnToAnotherFighter(attacker,target))
                target=attacker.AttackTarget;
            if (attacker.IsAirborne || attacker.GroundShoved || target.IsAirborne || target.GroundShoved ||
                target.IsInsideHut || attacker.IsPanicking || target.IsPanicking)
            {
                if (attacker.InCombat) EndMelee(attacker);
                return;
            }
            bool nearbyFight = target.TribalFight != null &&
                (target.TribalFight.Formed || attacker.TribalFight == null);
            // The first pair registers a fight while still closing. At this stage
            // the defending Firewarrior puts away the ranged attack.
            const float approachRange=320f/512;
            float distance=DistanceSquared(attacker,target);
            if (attacker.IsGhost && target.TribalFight is {Formed:true} fight)
            {
                if (GhostReachedFight(attacker,fight) && Reachable(attacker,fight.Underdog))
                    DamagePerson(attacker,attacker.Life,0);
                return;
            }
            float joinRange=nearbyFight ? 1f :
                target.Role==UnitRole.Firewarrior && !target.IsGhost ? approachRange : ContactRange;
            if (distance > joinRange*joinRange)
            {
                if (attacker.InCombat) EndMelee(attacker);
                return;
            }
            if (!attacker.InCombat && target.Role==UnitRole.Preacher && !target.IsGhost &&
                Preachable(attacker) && CanAttend(target) && target.Boat==null && !attacker.IsGhost)
            {
                AdvancePreacher(target);
                if (attacker.ListeningTo!=null || !attacker.HasAttackOrder) return;
            }
            if (!attacker.InCombat && !Reachable(attacker,target)) return;
            if (!EnterTribalFight(attacker,target))
            {
                if (attacker.InCombat) EndMelee(attacker);
                WaitForTribalFight(attacker,target);
                return;
            }
            if (!attacker.TribalFight.Formed && distance>ContactRange*ContactRange) return;
            if (!TakeFightingPosition(attacker,target) ||
                attacker.TribalFight.Formed && DistanceSquared(attacker,target) > ContactRange*ContactRange) return;
            if (!attacker.InCombat) BeginMelee(attacker,target);
            if (!attacker.TribalFight.Formed && !attacker.OpeningPush) return;
            if (TickNumber < attacker.NextStrike || attacker.CombatAction == CombatAction.Pushed ||
                (attacker.DefendingMelee && target.AttackTarget == attacker && target.OpeningPush)) return;
            StrikeVillager(attacker,target);
        }
    }
}
