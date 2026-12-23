using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal int PanicUntil, PanicChangeHeadingAt, PanicMoveFrom;
        internal double PanicHeading;
        internal bool IsPanicking => PanicUntil != 0 && IsAlive && !IsAirborne;
        internal bool OrderSuspended => IsPanicking && cellMap?.ResumeAfterPanic == true;
        internal int PanicDraw => IsPanicking ? Role==UnitRole.Wildman ? 0 : Role==UnitRole.Shaman ? 616 : 416 : -1;
    }

    internal sealed partial class DakiniBuilding
    {
        // Map squares containing a side flame, read from each facing's SHAPES.DAT
        // record. The centre is bit 12 of a five-by-five square, in row order.
        // All four tribes and all three tiers of each house family share the masks.
        private static readonly uint[,] SideFlameCells={
            {0x0031000, 0x0043000, 0x0003180, 0x0001840}, // Hut family 1
            {0x0023000, 0x0021080, 0x0023000, 0x0021000}, // Hut family 2
            {0x0021000, 0x0023000, 0x0001080, 0x0021800}, // Hut family 3
            {0x0001000, 0x0001000, 0x0001000, 0x0001000}, // Drum Tower
            {0x0060944, 0x0070160, 0x0A40980, 0x00D0240}, // Temple
            {0x0043000, 0x0023000, 0x0061000, 0x0063000}, // Spy Training Hut
            {0x0072900, 0x00621C0, 0x0060980, 0x0070940}, // Warrior Training Hut
            {0x00213C0, 0x0013882, 0x0078080, 0x0433100}, // Firewarrior Training Hut
            {0x0073800, 0x0063180, 0x00039C0, 0x00318C0}, // Boat Hut
            {0x0040B05, 0x0122442, 0x141A040, 0x0806A80}, // Balloon Hut
        };

        internal bool HasSideFlameAt(int x,int z,int size)
        {
            int dx=(int)GridRoutes.Delta(X,x,size),dz=(int)GridRoutes.Delta(Z,z,size);
            if (Math.Abs(dx)>2 || Math.Abs(dz)>2) return false;
            int row=Model switch
            {
                1 or 2 or 3 => Settlement?.HouseVariant ?? 2,
                >=4 and <=8 => Model-1,
                13 or 14 => 8,
                15 or 16 => 9,
                _ => -1
            };
            if (row<0) return false;
            int facing=Settlement?.Orientation ?? (EntranceX!=X ?
                (GridRoutes.Delta(X,EntranceX,size)<0 ? 1 : 3) : GridRoutes.Delta(Z,EntranceZ,size)>0 ? 2 : 0);
            return (SideFlameCells[row,facing]&(1u<<(dx+2+(dz+2)*5)))!=0;
        }
    }

    public sealed partial class IslandSimulation
    {
        // Version-one journals cancelled walks on impact. Preserve that trajectory
        // when restoring a match played with the earlier rules.
        internal bool ResumeAfterPanic => IsFourTribeMatch;

        private void AdvancePanic()
        {
            void AdvanceFlee(SimUnit person)
            {
                if (person.PanicUntil==0) return;
                if (TickNumber>=person.PanicUntil || !person.IsAlive)
                {
                    person.PanicUntil=0;
                    if (ResumeAfterPanic && person.IsAlive && !person.IsDrowning && !person.IsAirborne &&
                        !person.GroundShoved && person.Boat==null && KeepsDisplacedOrder(person))
                        ReplanDisplacedOrder(person);
                }
                else if (TickNumber>=person.PanicMoveFrom && (!ResumeAfterPanic || person.LastForcedStep!=TickNumber) && !person.GroundShoved && !person.IsAirborne && !person.IsDrowning) RunFromThreat(person);
            }
            AdvanceFlee(Shaman);
            foreach(var wild in wildmen) AdvanceFlee(wild.Body);
            foreach(var rival in enemies) AdvanceFlee(rival);
            foreach(var ally in braves) AdvanceFlee(ally);
        }

        private void BeginPanic(SimUnit unit,float x,float z,int firstStepDelay=0)
        {
            unit.TribalFight?.Leave(unit);
            EndMelee(unit);
            for (int i = -1; i < ActiveBraveCount; i++)
            {
                var ally = i < 0 ? Shaman : braves[i];
                if (ally.InCombat && ally.AttackTarget == unit) EndMelee(ally);
            }
            if (ResumeAfterPanic && KeepsDisplacedOrder(unit)) SuspendDisplacedOrder(unit);
            else unit.Stop();
            unit.PanicUntil = TickNumber + 64;
            unit.PanicMoveFrom=TickNumber+firstStepDelay;
            float awayX = GridRoutes.Delta(x, unit.X, world.Size), awayZ = GridRoutes.Delta(z, unit.Z, world.Size);
            double bearing = awayX == 0 && awayZ == 0 ? swarmRandom.NextDouble() * 2 * Math.PI : Math.Atan2(awayX, awayZ);
            unit.PanicHeading = bearing + (swarmRandom.NextDouble() - .5) * Math.PI;
            unit.PanicChangeHeadingAt = TickNumber + 32 + swarmRandom.Next(32);
        }

        private void RunFromThreat(SimUnit unit)
        {
            if (TickNumber >= unit.PanicChangeHeadingAt)
            {
                unit.PanicHeading += (swarmRandom.NextDouble() - .5) * Math.PI;
                unit.PanicChangeHeadingAt = TickNumber + 32 + swarmRandom.Next(32);
            }
            const float step = 116f / 512;
            int cellX = GridRoutes.Nearest(unit.X, world.Size), cellZ = GridRoutes.Nearest(unit.Z, world.Size);
            // An authored defender can start inside a building plot. Use its ordinary exit.
            int exitX = cellX, exitZ = cellZ;
            bool leaving = world.Buildings.Redirect(ref exitX, ref exitZ);
            if (leaving) unit.PanicHeading = Math.Atan2(GridRoutes.Delta(unit.X, exitX, world.Size),
                                                       GridRoutes.Delta(unit.Z, exitZ, world.Size));
            for (int i = 0; i < 8; i++)
            {
                double heading = unit.PanicHeading + ((i + 1) / 2) * (i % 2 == 0 ? -1 : 1) * Math.PI / 4;
                float dx = (float)Math.Sin(heading), dz = (float)Math.Cos(heading);
                float x = GridRoutes.Wrap(unit.X + dx * step, world.Size), z = GridRoutes.Wrap(unit.Z + dz * step, world.Size);
                int toX = GridRoutes.Nearest(x, world.Size), toZ = GridRoutes.Nearest(z, world.Size);
                if (!leaving && (cellX != toX || cellZ != toZ) && !GridRoutes.CanTraverse(world, cellX, cellZ, toX, toZ)) continue;
                unit.X = x;
                unit.Z = z;
                unit.FacingX = dx;
                unit.FacingZ = dz;
                unit.PanicHeading = heading;
                break;
            }
        }

        private void FrightenBesideBurningRoof(DakiniBuilding roof)
        {
            void CheckFlame(SimUnit person)
            {
                if (person.Tribe!=roof.Owner || person.Role==UnitRole.Shaman || !person.IsAlive ||
                    person.IsInsideHut || person.IsAirborne || person.Boat!=null || person.IsDrowning) return;
                int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
                if (roof.HasSideFlameAt(x,z,world.Size)) BeginPanic(person,roof.X,roof.Z,firstStepDelay:2);
            }
            foreach (var person in braves) CheckFlame(person);
            foreach (var person in enemies) CheckFlame(person);
        }

        // An isolated fireball landing frightened five out of fifteen Wildmen in one cell.
        private readonly (SimUnit person,float squared)[] panicBystanders=new (SimUnit,float)[5];

        private void FrightenBystanders(float x,float z,Tribe caster,FireDisasterCast storm=null)
        {
            int count=0;
            const float area=FireDisasterCast.StormRadius*FireDisasterCast.StormRadius;
            bool angelDive=storm==null;
            void Consider(SimUnit person)
            {
                if (!person.IsAlive || person.IsInsideHut || person.Boat!=null || person.IsDrowning ||
                    person.AngelCarrier!=null || person.IsShielded || person.PanicUntil>TickNumber ||
                    Allied(person.Tribe,caster) && (angelDive || person.Role==UnitRole.Shaman)) return;
                float squared=CellDistance(x,z,person.X,person.Z);
                if (angelDive ? squared>=4 : squared>area ||
                    CellDistance(storm.X,storm.Z,person.X,person.Z)>area) return;
                int slot=count;
                while (slot>0 && panicBystanders[slot-1].squared>squared) slot--;
                if (slot==panicBystanders.Length) return;
                int last=Math.Min(count,panicBystanders.Length-1);
                for (int i=last;i>slot;i--) panicBystanders[i]=panicBystanders[i-1];
                panicBystanders[slot]=(person,squared);
                if (count<panicBystanders.Length) count++;
            }
            Consider(Shaman);
            foreach(var person in braves) Consider(person);
            foreach(var person in enemies) Consider(person);
            foreach(var wild in wildmen) Consider(wild.Body);
            for (int i=0;i<count;i++) BeginPanic(panicBystanders[i].person,x,z);
            Array.Clear(panicBystanders,0,count);
        }
    }
}
