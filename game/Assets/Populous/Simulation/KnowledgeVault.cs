using System;

namespace PopulousRemake
{
    public sealed class KnowledgeVault
    {
        private enum Stage { Idle, Approach, Pray, Opening, Enter, Inside, Discovery, Exit, Closing, Depart }

        private readonly int size, entranceX, entranceZ;
        private readonly BuildingPlots plots;
        private readonly float inwardX, inwardZ;
        private Stage stage;
        private SimUnit visitor;
        private int stageTurn, rewardTurn = -1, closingTurn = -1;

        public int X { get; }
        public int Z { get; }
        public int Threshold { get; }
        public int Progress { get; private set; }
        public bool PlanUnlocked { get; private set; }
        public bool RewardPending => rewardTurn >= 0;
        internal int RewardTurn => rewardTurn;
        internal int? DiscoveryTurn => RewardPending ? rewardTurn - StoneHead.RewardDelay : (int?)null;
        public int DrawNumber { get; private set; } = 154;
        internal int DoorAge { get; private set; }
        internal bool ClosingDoor => closingTurn >= 0;
        public int SinkDepth { get; private set; }
        public bool Removed => SinkDepth >= 1000;

        internal KnowledgeVault(IPlayfield world, int x, int z, int threshold)
        {
            X = x;
            Z = z;
            Threshold = threshold;
            size = world.Size;
            plots = world.Buildings;
            int approachX = x, approachZ = z;
            if (!world.Buildings.Redirect(ref approachX, ref approachZ))
                throw new ArgumentException("The Vault requires its authored building entrance.", nameof(world));
            entranceX = approachX;
            entranceZ = approachZ;
            inwardX = GridRoutes.Delta(entranceX, X, size) / 2f;
            inwardZ = GridRoutes.Delta(entranceZ, Z, size) / 2f;
        }

        public bool HasOrder(SimUnit unit) => visitor != null && visitor == unit;
        public bool IsPraying(SimUnit unit) => HasOrder(unit) && (stage == Stage.Pray || stage == Stage.Opening);
        public bool IsStanding(SimUnit unit) => HasOrder(unit) && stage == Stage.Closing;
        internal bool IsInside(SimUnit unit) => HasOrder(unit) && stage >= Stage.Enter && stage <= Stage.Exit;

        internal bool Order(IslandSimulation sim, SimUnit unit)
        {
            if (HasOrder(unit)) return true;
            if (PlanUnlocked || RewardPending || !sim.OrderMove(unit, entranceX, entranceZ)) return false;
            visitor = unit;
            Begin(Stage.Approach, sim.TickNumber);
            return true;
        }

        internal void Cancel(SimUnit unit)
        {
            if (!HasOrder(unit)) return;
            visitor = null;
            stage = Stage.Idle;
        }

        private void Begin(Stage next, int turn)
        {
            stage = next;
            stageTurn = turn;
            if (next == Stage.Enter) DrawNumber = 153;
            if (next == Stage.Closing) closingTurn = turn;
        }

        internal bool AdvanceSinking(int turn)
        {
            if (closingTurn < 0 || Removed) return false;
            // Once the Shaman has walked back out, closing and sinking are
            // building states and continue even if she receives a new order.
            int age = turn - closingTurn;
            DoorAge = Math.Min(age, 40);
            if (age == 1) DrawNumber = 152;
            if (age == 40) DrawNumber = 155;
            if (age < 105) return false;
            SinkDepth += 6;
            if (Removed) plots.SetOccupied(X, Z, entranceX, entranceZ, false);
            return Removed;
        }

        internal void RestorePlot()
        {
            if (Removed) plots.SetOccupied(X, Z, entranceX, entranceZ, true);
        }

        // These movements follow the Vault command through the normally impassable building plot.
        private bool WalkTo(int x, int z, float step)
        {
            float dx = GridRoutes.Delta(visitor.X, x, size), dz = GridRoutes.Delta(visitor.Z, z, size);
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (distance > .0001f)
            {
                visitor.FacingX = dx / distance;
                visitor.FacingZ = dz / distance;
            }
            if (distance <= step)
            {
                visitor.X = GridRoutes.Wrap(x, size);
                visitor.Z = GridRoutes.Wrap(z, size);
                return true;
            }
            visitor.X = GridRoutes.Wrap(visitor.X + visitor.FacingX * step, size);
            visitor.Z = GridRoutes.Wrap(visitor.Z + visitor.FacingZ * step, size);
            return false;
        }

        internal void Tick(int turn)
        {
            if (turn == rewardTurn)
            {
                PlanUnlocked = true;
                rewardTurn = -1;
            }
            if (visitor != null && visitor.InCombat)
            {
                if (stage == Stage.Pray || stage == Stage.Opening) Begin(Stage.Approach, turn);
                if (turn % 4 == 0 && Progress > 0 && !RewardPending && !PlanUnlocked) Progress--;
                return;
            }
            if (stage == Stage.Approach && !visitor.HasDestination && WalkTo(entranceX, entranceZ, 65f / 512))
            {
                visitor.Stop();
                visitor.FacingX = inwardX;
                visitor.FacingZ = inwardZ;
                Begin(Stage.Pray, turn);
            }

            // The library's own trigger samples prayer every four turns. When
            // the Shaman leaves, partial prayer decays even if she returns later.
            if (turn % 4 == 0 && !PlanUnlocked && !RewardPending)
            {
                if (stage == Stage.Pray || stage == Stage.Opening)
                    Progress = Math.Min(Threshold, Progress + 1);
                else if (Progress > 0) Progress--;
            }

            int age = turn - stageTurn;
            switch (stage)
            {
                case Stage.Pray:
                    if (Progress == Threshold) Begin(Stage.Opening, turn);
                    break;
                case Stage.Opening:
                    DoorAge = age;
                    if (age == 1) DrawNumber = 152;
                    if (age == 40) Begin(Stage.Enter, turn);
                    break;
                case Stage.Enter:
                    if (age >= 2 && WalkTo(X, Z, 66f / 512)) Begin(Stage.Inside, turn);
                    break;
                case Stage.Inside:
                    if (age == 24)
                    {
                        // Native substate 6 flags the trigger. The next turn removes it,
                        // and the building permission arrives 82 turns after that.
                        rewardTurn = turn + 1 + StoneHead.RewardDelay;
                        Begin(Stage.Discovery, turn);
                    }
                    break;
                case Stage.Discovery:
                    if (age == 24) Begin(Stage.Exit, turn);
                    break;
                case Stage.Exit:
                    if (age >= 2 && WalkTo(entranceX, entranceZ, 72f / 512))
                    {
                        visitor.FacingX = inwardX;
                        visitor.FacingZ = inwardZ;
                        Begin(Stage.Closing, turn);
                    }
                    break;
                case Stage.Closing:
                    if (age == 40) Begin(Stage.Depart, turn);
                    break;
                case Stage.Depart:
                    int exitX = entranceX - (int)(2 * inwardX), exitZ = entranceZ - (int)(2 * inwardZ);
                    if (age >= 2 && WalkTo(exitX, exitZ, 72f / 512)) Cancel(visitor);
                    break;
            }
        }
    }
}
