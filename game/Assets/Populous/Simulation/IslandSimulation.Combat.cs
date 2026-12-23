using System;

namespace PopulousRemake
{
    public enum CombatAction { Idle, Push, Punch, Kick, Flinch, Pushed }

    public sealed partial class SimUnit
    {
        public int Life { get; internal set; }
        public int MaxLife { get; private set; }
        public bool IsAlive => Life > 0;
        internal int NominalLife => Role switch
        {
            UnitRole.Shaman => 2000, UnitRole.Warrior => 1800, UnitRole.Preacher => 1100,
            UnitRole.Firewarrior => 700, UnitRole.Spy => 600, UnitRole.Wildman => 32, _ => 1000
        };
        public bool IsDying { get; internal set; }
        public bool InCombat { get; internal set; }
        public SimUnit AttackTarget { get; internal set; }
        public CombatAction CombatAction { get; internal set; }
        public int CombatActionTurn { get; internal set; }
        internal int OpeningShoveTurn = -1;
        private CombatAction finishedAction;
        internal CombatAction DrawnAction(int turn)
        {
            if (CombatAction==CombatAction.Flinch && turn<CombatActionTurn) return CombatAction.Idle;
            return CombatAction==CombatAction.Idle && PoseEnds==turn ? finishedAction : CombatAction;
        }
        internal bool ShowingOpeningShove(int turn) => OpeningShoveTurn>=0 && CombatActionTurn==OpeningShoveTurn &&
            DrawnAction(turn)==CombatAction.Push;
        internal void FinishCombatAction()
        {
            finishedAction=CombatAction==CombatAction.Pushed || CombatAction==CombatAction.Flinch && Role==UnitRole.Shaman
                ? CombatAction.Idle : CombatAction;
            CombatAction=CombatAction.Idle;
        }
        public int CombatActionDuration => CombatAction == CombatAction.Idle ? 0 : PoseEnds - CombatActionTurn;
        internal int LifeRecovery => Role switch
        {
            UnitRole.Shaman => 32,
            UnitRole.Warrior or UnitRole.Firewarrior => 6,
            _ => 4
        };

        internal Tribe? FatalAttacker;
        internal bool HasAttackOrder, ClosingWithinCell;
        internal bool OpeningPush, DefendingMelee;
        internal int NextStrike, ContactAfter, PoseEnds, RetireTurn;
        internal int MeleeDamage
        {
            get
            {
                int fullHealthDamage = Role == UnitRole.Warrior ? 360 : 60;
                return Math.Max(32, fullHealthDamage * Life / MaxLife)*(IsBloodlusted ? 3 : 1);
            }
        }

        internal void SetLife(int maximum)
        {
            if (!IsAlive)
            {
                HasSpecialAttacker=false;
                // A fatal throw need not finish with a landing. The next
                // life starts on the ground, even if the old body did not.
                ClearAirMotion();
                GroundVelocityX=GroundVelocityZ=0;
            }
            Life = MaxLife = maximum;
            DrownStart=SoulStart=-1;
            FatalAttacker=null;
            WaterSoul=false;
            IsDying = false;
        }
    }

    public sealed partial class IslandSimulation
    {
        public SimUnit VaultGuard { get; private set; }
        public event Action<SimUnit, CombatAction> CombatActionFinished;
        public event Action<SimUnit> UnitDied;
        // Keep the force of an overkill hit separate from the health it actually removed.
        internal event Action<SimUnit,int,bool,int> PersonHurt;
        // A presentation cue only. Combat still resolves immediately and the
        // original completion event remains available to sprite playback.
        internal event Action<SimUnit,SimUnit,int,int> MeleeStrike;
        public event Action ShamanReincarnated;
        public int? ShamanReturnTurn
        {
            get
            {
                if(Viewer==Tribe.Blue)return shamanReturnTurn>TickNumber && LivingBraveCount>0 ? shamanReturnTurn : (int?)null;
                int at=tribalReturn[(int)Viewer];
                return at>TickNumber && TribePopulation(Viewer)>0 ? at : (int?)null;
            }
        }
        private int guardX, guardZ;
        private float shamanHomeX, shamanHomeZ;
        private int shamanReturnTurn = -1;
        private readonly int[] lastTribeDeath = {-1000,-1000,-1000,-1000};
        internal bool FlashTribeIcon(Tribe tribe) => TickNumber-lastTribeDeath[(int)tribe]<24 && (TickNumber&4)==0;
        private Random combatRandom;
        private Random warriorLifeRandom = new Random(4753);
        private const int DefaultWarriorLife = 1800;
        // Melee spacing in the observed incoming-contact frames was 75..178 raw units.
        private const float ContactRange = 200f / 512;

        public int LivingBraveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ActiveBraveCount; i++) if (braves[i].IsAlive && !braves[i].IsGhost) count++;
                return count;
            }
        }

        public void StartVaultGuard(int x, int z, int seed = 4752, int? shamanSpawnX = null, int? shamanSpawnZ = null)
        {
            combatRandom = new Random(seed);
            // Graduating a unit must not advance the existing deterministic guard fight.
            warriorLifeRandom = new Random(unchecked(seed + 1));
            guardX = GridRoutes.Wrap(x, world.Size);
            guardZ = GridRoutes.Wrap(z, world.Size);
            if (shamanSpawnX.HasValue) shamanHomeX = GridRoutes.Wrap(shamanSpawnX.Value, world.Size);
            if (shamanSpawnZ.HasValue) shamanHomeZ = GridRoutes.Wrap(shamanSpawnZ.Value, world.Size);
            VaultGuard = new SimUnit(UnitRole.Brave, guardX, guardZ, world.Size, Tribe.Dakini,this);
            enemies.Clear();
            enemies.Add(VaultGuard);
            LivingEnemies = enemies.Count;
            // The sampled EE starting values vary across runs (Braves 776..990,
            // Shamans 1550..1992). The original seeding and distribution are unverified.
            VaultGuard.SetLife(combatRandom.Next(768, 1024));
            Shaman.SetLife(RollShamanLife());
            foreach (var brave in braves) brave.SetLife(combatRandom.Next(768, 1024));
        }

        private int RollShamanLife() => combatRandom.Next(1536, 2048);
        internal int RollWarriorLife() => warriorLifeRandom.Next(3 * DefaultWarriorLife / 4, DefaultWarriorLife);

        private bool CanCommandUnit(SimUnit unit,bool allowBlastMove=false) => !SkirmishEnded && unit != null && unit.IsAlive &&
            !CommittedToEncounter(unit) &&
            (!unit.IsAirborne || unit.FallingWithGround || allowBlastMove && IsFourTribeMatch &&
             blastThrows.Exists(body=>body.Unit==unit && body.RetainsOrder && !body.DeckEjection)) && !unit.IsDrowning && !unit.Imprisoned &&
            (OnShores ? unit.Tribe==Commander && InRoster(unit) : unit == Shaman || braves.IndexOf(unit, 0, ActiveBraveCount) >= 0);

        public bool OrderAttack(SimUnit unit, SimUnit enemy)
        {
            if (!CanCommandUnit(unit) || enemy == null || !enemy.IsAlive || enemy.IsInvisible && !Allied(unit.Tribe,enemy.Tribe) ||
                unit.IsInsideHut || Vault?.IsInside(unit) == true ||
                Casting(unit)) return false;
            if (unit.Role==UnitRole.Spy && !unit.IsGhost && enemy.Role!=UnitRole.Shaman)
                return CopyFollower(unit,enemy);
            if (!Others.Contains(enemy) || Allied(unit.Tribe,enemy.Tribe)) return false;
            if(OnShores && enemy.InGuardTower && unit.Role is UnitRole.Warrior or UnitRole.Brave or UnitRole.Shaman)
                return BeginBuildingAttack(unit,enemy.Residence.Walls,areaOrder:true);
            if (BeginRelief(unit,enemy)) return true;
            if (unit.Role==UnitRole.Preacher && !unit.IsGhost && !PriestCanFight(enemy))
                return Preachable(enemy) && OrderPreach(unit,enemy.X,enemy.Z,enemy);
            if (enemy.IsDisguised) UnmaskSpy(enemy);
            if (!StartPersonAttack(unit, enemy)) return false;
            if (ResumeAfterPanic) unit.PanicUntil=0;
            // An explicit attack replaces the interrupted roof order, even when
            // the selected target is the same resident already facing the raider.
            unit.InterruptedMarch=null;
            ClearSettlementInterruption(unit);
            unit.GuardedShaman = null;
            unit.EscortTarget = null;
            unit.EscortStepping = false;
            return true;
        }

        internal bool OrderTribalAttack(SimUnit unit, SimUnit enemy)
        {
            if (!IsFourTribeMatch || (SkirmishEnded && !ArmageddonActive) || unit == null || enemy == null || !unit.IsAlive || !enemy.IsAlive ||
                unit.IsAirborne || unit.IsDrowning || enemy.IsDrowning || unit.IsInsideHut || enemy.IsInsideHut || enemy.IsInvisible || Allied(unit.Tribe,enemy.Tribe) ||
                unit.IsDisguised || enemy.IsDisguised || !InRoster(unit) || !InRoster(enemy) || Casting(unit) || CommittedToEncounter(unit)) return false;
            if (unit.Role==UnitRole.Preacher && (!OnShores || !PriestCanFight(enemy)) &&
                (unit.SermonStart>=0 || TickNumber<unit.ResumeSermonsAt || TickNumber<unit.StaggeredUntil))return false;
            return StartPersonAttack(unit, enemy);
        }

        private bool StartPersonAttack(SimUnit unit, SimUnit enemy)
        {
            if (unit.Boat!=null) return OrderVesselAttack(unit,enemy);
            bool spy = !unit.IsGhost && unit.Role == UnitRole.Spy;
            bool accepted;
            if (spy && enemy.Role == UnitRole.Spy && enemy.DisguiseTribe == unit.Tribe)
                accepted = OrderInterrogate(unit, enemy);
            else if (IsFourTribeMatch && !unit.IsGhost && unit.Role == UnitRole.Preacher && !PriestCanFight(enemy))
                accepted = Preachable(enemy) && OrderPreach(unit,enemy.X,enemy.Z,enemy);
            else if (!unit.IsGhost && unit.Role == UnitRole.Firewarrior)
            {
                accepted = OrderFirewarriorAttack(unit, enemy);
                if (accepted) CancelPreaching(unit);
            }
            else
            {
                if (spy)
                {
                    CancelSabotage(unit);
                    UnmaskSpy(unit);
                }
                CancelPreaching(unit);
                accepted = StartWalkingAttack(unit, enemy);
            }
            if (accepted) unit.DefendingMelee = false;
            return accepted;
        }

        private bool StartWalkingAttack(SimUnit unit, SimUnit enemy)
        {
            if (unit.HasAttackOrder && unit.AttackTarget == enemy) return true;
            if (unit.TribalFight != null && unit.AttackTarget != null && unit.AttackTarget != enemy)
                unit.TribalFight.Leave(unit);
            if (unit.BuildingTarget != null || (unit.InCombat && unit.AttackTarget != enemy)) CancelAttack(unit);
            CancelHutOrder(unit);
            CancelWorship(unit);
            unit.IsPrayingToShaman = false;
            unit.HoldFromRecruitment = false;
            unit.SkyTarget=null;
            unit.AttackTarget = enemy;
            unit.HasAttackOrder = true;
            unit.OpeningPush = IsSkirmish;
            if (!unit.InCombat) Chase(unit, enemy);
            return true;
        }

        private void CancelAttack(SimUnit unit)
        {
            bool wasInCombat=unit.InCombat;
            unit.TribalFight?.Leave(unit);
            ClearBuildingAttack(unit);
            if (wasInCombat)
            {
                // EE accepted a ground order mid-fight, then the guard closed again.
                unit.ContactAfter = TickNumber + 3;
                if (VaultGuard?.AttackTarget == unit) EndMelee(VaultGuard);
            }
            EndMelee(unit);
            unit.HasAttackOrder = false;
            unit.SkyTarget=null;
            unit.AutoVolley = false;
            unit.DefendingMelee = false;
            unit.AttackTarget = null;
        }

        internal static void EndMelee(SimUnit unit)
        {
            unit.InCombat = false;
            unit.SwingTarget=null;
            unit.ClosingWithinCell = false;
            unit.CombatAction = CombatAction.Idle;
            unit.PoseEnds = 0;
        }

        private void ClearVaultGuard()
        {
            for (int i = -1; i < braves.Count; i++)
            {
                var unit = i < 0 ? Shaman : braves[i];
                if (unit.HasAttackOrder || unit.InCombat || !unit.IsAlive) unit.Stop();
                CancelAttack(unit);
                unit.SetLife(unit.MaxLife);
                unit.ContactAfter = 0;
            }
            VaultGuard = null;
            enemies.Clear();
            LivingEnemies = 0;
            IsSkirmish = SkirmishEnded = false;
            resultTurn=null;
            shamanReturnTurn = -1;
        }

        private float DistanceSquared(SimUnit a, SimUnit b)
        {
            float dx = GridRoutes.Delta(a.X, b.X, world.Size), dz = GridRoutes.Delta(a.Z, b.Z, world.Size);
            return dx * dx + dz * dz;
        }

        private void Chase(SimUnit unit, SimUnit target, bool advance = false)
        {
            if(unit.HoldingGround)
            {
                // The stance prevents pursuit, not knockback or damage.
                unit.Stop();
                Face(unit,target.X,target.Z);
                return;
            }
            if (GridRoutes.Nearest(unit.X, world.Size) == GridRoutes.Nearest(target.X, world.Size) &&
                GridRoutes.Nearest(unit.Z, world.Size) == GridRoutes.Nearest(target.Z, world.Size))
            {
                // Grid orders stop at the cell centre. An attack must still close the
                // remaining distance to a target standing near the opposite corner.
                unit.Stop();
                float distance = (float)Math.Sqrt(DistanceSquared(unit, target));
                if (advance && distance > ContactRange)
                {
                    unit.ClosingWithinCell = true;
                    Face(unit, target.X, target.Z);
                    float step = Math.Min(distance - ContactRange / 2, (unit.Role == UnitRole.Shaman ? 64.5f : 78f) / 512f);
                    unit.RecordGroundStep(step*unit.FacingX,step*unit.FacingZ);
                    unit.X = GridRoutes.Wrap(unit.X + step * unit.FacingX, world.Size);
                    unit.Z = GridRoutes.Wrap(unit.Z + step * unit.FacingZ, world.Size);
                }
                return;
            }
            SetMoveGoal(unit, GridRoutes.Nearest(target.X, world.Size), GridRoutes.Nearest(target.Z, world.Size));
        }

        private bool Reachable(SimUnit a, SimUnit b)
        {
            int x = GridRoutes.Nearest(a.X, world.Size), z = GridRoutes.Nearest(a.Z, world.Size);
            int tx = GridRoutes.Nearest(b.X, world.Size), tz = GridRoutes.Nearest(b.Z, world.Size);
            world.Buildings.Redirect(ref x, ref z);
            world.Buildings.Redirect(ref tx, ref tz);
            return GridRoutes.Find(world, x, z, tx, tz) != null;
        }

        private SimUnit ClosestVisitor()
        {
            float closest = float.MaxValue;
            int gx = GridRoutes.Nearest(VaultGuard.X, world.Size), gz = GridRoutes.Nearest(VaultGuard.Z, world.Size);
            SimUnit choice = null;
            for (int i = -1; i < ActiveBraveCount; i++)
            {
                var unit = i < 0 ? Shaman : braves[i];
                if (!unit.IsAlive || unit.IsInsideHut || Vault?.IsInside(unit) == true) continue;
                int ux = GridRoutes.Nearest(unit.X, world.Size), uz = GridRoutes.Nearest(unit.Z, world.Size);
                if (Math.Abs(GridRoutes.Delta(gx, ux, world.Size)) > 2 ||
                    Math.Abs(GridRoutes.Delta(gz, uz, world.Size)) > 2) continue;
                float squared = DistanceSquared(VaultGuard, unit);
                if (squared > closest || !Reachable(VaultGuard, unit)) continue;
                closest = squared;
                choice = unit;
            }
            return choice;
        }

        private void PrepareGuardOrders()
        {
            // With a surviving tribe the World 1 Shaman returned at the reincarnation
            // site exactly 468 turns after fatal melee damage in two independent EE runs.
            if (TickNumber == shamanReturnTurn && LivingBraveCount > 0)
            {
                shamanReturnTurn = -1;
                Shaman.Stop();
                Shaman.X = shamanHomeX;
                Shaman.Z = shamanHomeZ;
                Shaman.FacingX = 0;
                Shaman.FacingZ = 1;
                Shaman.SetLife(RollShamanLife());
                if(Viewer==Tribe.Blue)ShamanReincarnated?.Invoke();
            }
            foreach (var enemy in enemies)
            {
                AdvancePose(enemy);
                if (IsFourTribeMatch) PreparePursuit(enemy);
            }
            for (int i = -1; i < ActiveBraveCount; i++)
            {
                var unit = i < 0 ? Shaman : braves[i];
                AdvancePose(unit);
                PreparePursuit(unit);
            }
            if (VaultGuard == null || !VaultGuard.IsAlive || VaultGuard.InCombat) return;
            var target = VaultGuard.AttackTarget;
            if (target == null || !target.IsAlive || target.IsInsideHut || Vault?.IsInside(target) == true)
                target = TickNumber % 4 == 2 ? ClosestVisitor() : null;
            VaultGuard.AttackTarget = target;
            if (target == null) SetMoveGoal(VaultGuard, guardX, guardZ);
            else Chase(VaultGuard, target, true);
        }

        private void PreparePursuit(SimUnit unit)
        {
            if (unit.Relief is ReliefStage.Approach or ReliefStage.Enter && ApproachRaidedBuilding(unit)) return;
            if (ResolveDoorwayFight(unit)) return;
            if (!unit.HasAttackOrder || unit.SkyTarget!=null || unit.BuildingTarget != null || HoldingPlayerCast(unit)) return;
            var target = unit.AttackTarget;
            if (IsFourTribeMatch && (target == null || !target.IsAlive || target.IsInsideHut || Allied(target.Tribe,unit.Tribe)))
            {
                CancelAttack(unit);
                unit.Stop();
                return;
            }
            if (unit.TribalFight!=null && target!=null && DistanceSquared(unit,target)>2.25f)
                unit.TribalFight.Leave(unit);
            if (unit.OrderSuspended) return;
            if (unit.HoldingGround && target!=null && !unit.AutoVolley && !unit.InCombat &&
                DistanceSquared(unit,target)>ContactRange*ContactRange)
            {
                CancelAttack(unit);
                return;
            }
            if (unit.IsGhost && target?.TribalFight is {Formed:true} fight && !unit.IsAirborne && !unit.GroundShoved)
            {
                if (GhostReachedFight(unit,fight)) unit.Stop();
                else Chase(unit,fight.Underdog,true);
                return;
            }
            if (target?.TribalFight != null && !unit.IsAirborne && !unit.GroundShoved &&
                DistanceSquared(unit,target) <= 1 && (target.TribalFight.Formed || unit.TribalFight == null))
            {
                unit.Stop();
                return;
            }
            if ((unit.Role != UnitRole.Firewarrior || unit.DefendingMelee || unit.IsGhost) && !unit.InCombat && !unit.IsAirborne && !unit.GroundShoved &&
                TickNumber >= unit.ContactAfter && target?.IsAlive == true && !target.IsAirborne)
                Chase(unit, target, true);
        }

        private void AdvancePose(SimUnit unit)
        {
            if (IsFourTribeMatch && unit.FailedRouteNeedsFooting(TickNumber)) TryFailedSlopeStep(unit);
            AdvanceGroundBurn(unit);
            if (unit.GroundContactTurn >= 0 && TickNumber > unit.GroundContactTurn)
            {
                int damage = unit.LandingDamage;
                Tribe? attacker = unit.LandingAttacker;
                bool sliding = unit.GroundShoved;
                unit.ClearAirMotion();
                unit.GroundShoved = sliding;
                if (damage > 0)
                {
                    ApplyBlow(unit,damage,attacker);
                    if (sliding && !unit.IsAlive) CarryBlastCasualty(unit);
                }
            }
            unit.ClosingWithinCell = false;
            if (unit.IsDying && TickNumber >= unit.RetireTurn)
            {
                unit.IsDying=false;
                if (unit.InGuardTower)
                {
                    unit.Sheltered=false;
                    CancelHutOrder(unit);
                }
            }
            if (unit.PoseEnds != TickNumber) return;
            var action = unit.CombatAction;
            unit.FinishCombatAction();
            if (action == CombatAction.Push || action == CombatAction.Punch || action == CombatAction.Kick)
                CombatActionFinished?.Invoke(unit, action);
        }

        private void BeginMelee(SimUnit unit, SimUnit opponent)
        {
            // The person may already belong to the new fight when a roof assault
            // is interrupted. Finishing the old building order preserves that membership.
            if (unit.BuildingTarget!=null) ClearBuildingAttack(unit);
            RevealFollower(unit);
            unit.InCombat = true;
            unit.AttackTarget = opponent;
            unit.IsPrayingToShaman = false;
            unit.NextStrike = Math.Max(unit.NextStrike,TickNumber + (unit.OpeningPush ? 1 : combatRandom.Next(2, 7)));
            Face(unit, opponent.X, opponent.Z);
        }

        private void AdvanceGuardEncounter(bool terrainChanged)
        {
            var guard = VaultGuard;
            if (guard == null) return;
            if (guard.IsAlive && !guard.InCombat)
                guard.Advance(world, UnitRole.Brave, TickNumber, terrainChanged);

            SimUnit struckBlue = null;
            int blueDamage = 0, guardDamage = 0;
            for (int i = -1; i < ActiveBraveCount && guard.IsAlive; i++)
            {
                var blue = i < 0 ? Shaman : braves[i];
                if (!blue.IsAlive || TickNumber < blue.ContactAfter || Casting(blue) ||
                    blue.IsInsideHut || Vault?.IsInside(blue) == true) continue;
                if (!blue.InCombat && DistanceSquared(blue, guard) <= ContactRange * ContactRange &&
                    Reachable(guard, blue))
                {
                    BeginMelee(blue, guard);
                    if (!guard.InCombat) BeginMelee(guard, blue);
                }
                if (!blue.InCombat) continue;
                if (!guard.InCombat) BeginMelee(guard, blue);
                if (TickNumber >= blue.NextStrike)
                {
                    int damage=Strike(blue);
                    guardDamage+=damage;
                    MeleeStrike?.Invoke(blue,guard,damage,0);
                }
                if (guard.AttackTarget == blue && TickNumber >= guard.NextStrike)
                {
                    struckBlue = blue;
                    blueDamage = Strike(guard);
                    MeleeStrike?.Invoke(guard,blue,blueDamage,0);
                }
            }

            // Both opponents' attacks use their life at the start of the turn, even
            // on a simultaneous hit or an eighth-turn healing tick.
            if (TickNumber % 8 == 0)
            {
                Recover(guard);
                Recover(Shaman);
                for (int i = 0; i < ActiveBraveCount; i++) Recover(braves[i]);
            }
            if (blueDamage > 0) ApplyBlow(struckBlue, blueDamage,melee:true);
            if (guardDamage > 0) ApplyBlow(guard, guardDamage,melee:true);
        }

        private int Strike(SimUnit attacker, CombatAction? required = null)
        {
            // Attack choices and spacing vary in native runs. The seed keeps this
            // approximation reproducible without baking a recorded fight into play.
            var action = required ?? (CombatAction)combatRandom.Next((int)CombatAction.Push, (int)CombatAction.Kick + 1);
            attacker.CombatAction = action;
            attacker.CombatActionTurn = TickNumber;
            int duration = attacker.Role == UnitRole.Shaman ? (action == CombatAction.Kick ? 4 : 3) :
                (action == CombatAction.Push ? 5 : 6);
            attacker.PoseEnds = TickNumber + duration;
            int interval = combatRandom.Next(7, 9);
            if (combatRandom.Next(2) == 0) interval += combatRandom.Next(7, 9);
            attacker.NextStrike = TickNumber + interval;
            return attacker.MeleeDamage;
        }

        private void Recover(SimUnit unit)
        {
            if (!unit.IsAlive || unit.Life>=unit.MaxLife || IsSkirmish && unit.TribalFight!=null) return;
            // An injured person resumes the eight-turn recovery pulse once
            // their involuntary flight and ground slide have both finished.
            if (unit.IsAirborne || unit.GroundShoved)
            {
                foreach (var push in pushes)
                    if (push.Victim==unit && (push.Falling || push.Sliding)) return;
                foreach (var body in blastThrows)
                    if (body.Unit==unit && body.WalkAfterLandingX<0 && !body.FleeingExit && !body.GroundedExit)
                        return;
            }
            unit.Life+=unit.LifeRecovery;
        }

        private void ApplyBlow(SimUnit unit, int damage, Tribe? attacker=null,bool melee=false)
        {
            ApplyPersonDamage(unit,damage,1,attacker,keepTowerSeat:false,melee:melee);
            if (!unit.IsAlive || unit.CombatAction != CombatAction.Idle) return;
            unit.CombatAction = CombatAction.Flinch;
            unit.CombatActionTurn = TickNumber;
            unit.PoseEnds = TickNumber + (unit.Role == UnitRole.Shaman ? 7 : 6);
            if (IsFourTribeMatch) unit.NextStrike = Math.Max(unit.NextStrike, unit.PoseEnds + 1);
        }

        internal void DamagePerson(SimUnit unit, int damage, int dyingTurns = 1, Tribe? attacker=null) =>
            ApplyPersonDamage(unit,damage,dyingTurns,attacker,keepTowerSeat:false);

        private void ApplyPersonDamage(SimUnit unit,int damage,int dyingTurns,Tribe? attacker,bool keepTowerSeat,
            bool countFightWin=true,bool melee=false)
        {
            if (unit == null || !unit.IsAlive || damage <= 0) return;
            if (unit.IsGhost) dyingTurns=Math.Min(dyingTurns,1);
            int previousLife=unit.Life;
            unit.Life = Math.Max(0, unit.Life - damage);
            if(OnShores && unit.Role==UnitRole.Preacher && !unit.IsGhost)BreakConcentration(unit);
            PersonHurt?.Invoke(unit,damage,melee,previousLife);
            if (unit.IsAlive) return;
            // A dead Wildman leaves the map without a tribe soul, mana award or tribe notification.
            if (unit.Role==UnitRole.Wildman) return;
            if (IsFourTribeMatch && !unit.IsGhost && unit.Tribe!=Tribe.Blue && attacker==Tribe.Blue)
                lossesToBlue[(int)unit.Tribe]++;
            if (!unit.IsGhost) lastTribeDeath[(int)unit.Tribe]=TickNumber;
            CountPersonLoss(unit,attacker,countFightWin);
            unit.FatalAttacker=attacker;
            int returnDelay=ScheduleSoul(unit);
            if (IsFourTribeMatch && !unit.IsGhost)
                populationRemovalTurn[(int)unit.Tribe]=Math.Max(populationRemovalTurn[(int)unit.Tribe],unit.SoulStart+1);
            unit.SwampDeath=-1;
            unit.IsDying = !unit.IsGhost || dyingTurns>0;
            ClearBuildingAttack(unit);
            unit.RetireTurn = TickNumber + Math.Max(1, dyingTurns);
            unit.IsPrayingToShaman = false;
            if (!keepTowerSeat) CancelHutOrder(unit);
            CancelWorship(unit);
            unit.Stop();
            unit.TribalFight?.Leave(unit);
            EndMelee(unit);
            unit.AttackTarget = null;
            unit.HasAttackOrder = false;
            if (!ArmageddonActive && unit == Shaman && (VaultGuard != null || IsFourTribeMatch)) shamanReturnTurn = TickNumber + returnDelay;
            else if (!ArmageddonActive && IsFourTribeMatch && !unit.IsGhost && unit.Role == UnitRole.Shaman && unit.Tribe != Tribe.Blue)
                tribalReturn[(int)unit.Tribe] = TickNumber + returnDelay;
            if (enemies.Contains(unit))
            {
                if (!unit.IsGhost) LivingEnemies--;
                for (int i = -1; i < ActiveBraveCount; i++)
                    ReleaseDeadTarget(i < 0 ? Shaman : braves[i], unit);
            }
            if (IsFourTribeMatch)
                foreach (var enemy in enemies) ReleaseDeadTarget(enemy, unit);
            else if (VaultGuard?.AttackTarget == unit)
            {
                EndMelee(VaultGuard);
                VaultGuard.AttackTarget = null;
                VaultGuard.Stop();
            }
            UnitDied?.Invoke(unit);
        }

        private void ReleaseDeadTarget(SimUnit survivor, SimUnit lost)
        {
            if (survivor.AttackTarget != lost || TurnToAnotherFighter(survivor,lost)) return;
            if (survivor.HasAttackOrder) survivor.Stop();
            survivor.TribalFight?.Leave(survivor);
            EndMelee(survivor);
            survivor.AttackTarget = null;
            survivor.HasAttackOrder = false;
            survivor.DefendingMelee = false;
        }
    }
}
