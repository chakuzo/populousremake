using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class TribalFight
    {
        internal readonly SimUnit Anchor;
        internal readonly Tribe Challengers;
        internal readonly List<SimUnit> Attackers = new List<SimUnit>(3);
        internal readonly List<SimUnit> Defenders = new List<SimUnit>(3);
        private readonly SimUnit[] waiting = new SimUnit[32];
        internal double Angle;
        internal int JoinedTurn;
        internal bool Formed;

        internal TribalFight(SimUnit attacker, SimUnit defender)
        {
            Anchor = defender;
            Challengers = attacker.Tribe;
            Attackers.Add(attacker);
            Defenders.Add(defender);
            attacker.TribalFight = defender.TribalFight = this;
        }

        internal SimUnit Underdog => Defenders.Count>1 && Attackers.Count==1 ? Attackers[0] : Anchor;

        internal bool Includes(Tribe tribe) => tribe == Challengers || tribe == Anchor.Tribe;

        internal Tribe? WinnerAfter(SimUnit lost,SimUnit simultaneousLoss=null)
        {
            bool Survivors(List<SimUnit> side)
            {
                foreach (var member in side)
                    if (member!=lost && member!=simultaneousLoss && member.IsAlive) return true;
                return false;
            }
            bool challengers=Survivors(Attackers),defenders=Survivors(Defenders);
            if (challengers==defenders) return null;
            return challengers ? Challengers : Anchor.Tribe;
        }

        internal double WaitingAngle(SimUnit person, SimUnit target, double arrival)
        {
            int nearest = (int)Math.Round(arrival*32/(2*Math.PI));
            int current = Array.IndexOf(waiting,person);
            if (current >= 0) return current*2*Math.PI/32;
            // Native waiting positions sit 448 units from the defender in steps of
            // 1/32 turn. Arrivals from the same direction occupy neighboring positions.
            for (int offset=0; offset<32; offset++)
            {
                int slot = (nearest + (offset%2==0 ? -offset/2 : (offset+1)/2) + 32) % 32;
                var occupant = waiting[slot];
                if (occupant != null && occupant.IsAlive && occupant.AttackTarget==target &&
                    occupant.TribalFight==null) continue;
                waiting[slot]=person;
                return slot*2*Math.PI/32;
            }
            return arrival;
        }

        internal void Leave(SimUnit unit)
        {
            Attackers.Remove(unit);
            Defenders.Remove(unit);
            Detach(unit);
            if (unit != Anchor && Attackers.Count > 0 && Defenders.Count > 0) return;
            foreach (var member in Attackers) Detach(member);
            foreach (var member in Defenders) Detach(member);
            Attackers.Clear();
            Defenders.Clear();
        }

        private static void Detach(SimUnit person)
        {
            person.TribalFight=null;
            if (person.InCombat) IslandSimulation.EndMelee(person);
        }
    }

    public sealed partial class SimUnit
    {
        internal TribalFight TribalFight;
    }

    public sealed partial class IslandSimulation
    {
        private bool GhostReachedFight(SimUnit person,TribalFight fight)
        {
            // Original arrivals crossed a square approximately 280 raw units
            // from the fight center on either axis, including diagonal approaches.
            const float radius=280f/512;
            var center=fight.Underdog;
            return Math.Abs(GridRoutes.Delta(center.X,person.X,world.Size))<=radius &&
                   Math.Abs(GridRoutes.Delta(center.Z,person.Z,world.Size))<=radius;
        }

        private bool DisperseFightingGhosts(SimUnit first,SimUnit second)
        {
            if (first.IsGhost) DamagePerson(first,first.Life,0);
            if (second.IsGhost) DamagePerson(second,second.Life,0);
            return first.IsGhost || second.IsGhost;
        }

        private bool OnSide(TribalFight fight,Tribe tribe) => Allied(tribe,fight.Anchor.Tribe) || Allied(tribe,fight.Challengers);

        private bool EnterTribalFight(SimUnit attacker, SimUnit target)
        {
            var fight = target.TribalFight;
            if (attacker.TribalFight != null) return attacker.TribalFight == fight;
            if (fight == null)
            {
                // An approaching third person waits for a close pair who already
                // have orders to strike each other. Keep their chosen opponents.
                var chosen=target.AttackTarget;
                if (target.OpeningPush && !target.DefendingMelee && target.Role is UnitRole.Warrior or UnitRole.Brave &&
                    chosen!=null && chosen!=attacker && chosen.HasAttackOrder && chosen.AttackTarget==target &&
                    chosen.IsAlive && !chosen.IsAirborne && !chosen.GroundShoved &&
                    DistanceSquared(target,chosen)<=ContactRange*ContactRange) return false;
                target.InterruptedMarch??=GroundMarch(target);
                if (attacker.DefendingMelee && target.AttackTarget == attacker && target.OpeningPush)
                {
                    new TribalFight(target, attacker){JoinedTurn=TickNumber};
                    return true;
                }
                // Stop both participants as soon as the attacker reaches the
                // defender. A walking target cannot drift out during windup.
                if (!target.InCombat && (target.Role!=UnitRole.Preacher || PriestCanFight(attacker)) &&
                    (target.AttackTarget!=attacker || !target.HasAttackOrder ||
                     target.Role==UnitRole.Firewarrior && !target.DefendingMelee))
                    DefendAgainst(target,attacker);
                target.Stop();
                attacker.Stop();
                new TribalFight(attacker, target){JoinedTurn=TickNumber};
                // The first pair meets before the arena takes its final shape.
                if (target.AttackTarget == attacker)
                {
                    target.OpeningPush = false;
                }
                return true;
            }
            if (!OnSide(fight,attacker.Tribe)) return false;
            if (!fight.Formed)
            {
                // Let the initial pair make contact before assigning flanking
                // slots. Two arrivals cannot launch the same defender twice.
                return false;
            }
            if (fight.JoinedTurn == TickNumber) return false;
            var side = Allied(attacker.Tribe,fight.Challengers) ? fight.Attackers : fight.Defenders;
            if (side.Count == 3) return false;
            side.Add(attacker);
            attacker.TribalFight = fight;
            attacker.OpeningPush = false;
            fight.JoinedTurn = TickNumber;
            return true;
        }

        private bool TakeFightingPosition(SimUnit person,SimUnit target)
        {
            var fight = person.TribalFight;
            if (person.SwingTarget!=null) return true;
            if (!fight.Formed)
            {
                if (person != fight.Attackers[0] || person.OpeningPush || target.GroundShoved ||
                    target.IsAirborne || person.CombatAction == CombatAction.Push) return true;
                // Illusions can complete the physical opening, then disappear as
                // the participants take their places. Two illusions disperse together.
                if (DisperseFightingGhosts(person,target)) return false;
                fight.Angle = Math.Atan2(GridRoutes.Delta(target.X,person.X,world.Size),
                                          GridRoutes.Delta(target.Z,person.Z,world.Size));
                fight.Formed = true;
                fight.JoinedTurn = TickNumber;
            }
            // A lone fighter is the center even when that person started the fight.
            // In the original the active opponents settle 180 raw units away.
            SimUnit center = fight.Anchor;
            var surrounding = fight.Attackers;
            double angle = fight.Angle;
            if (fight.Defenders.Count > 1 && fight.Attackers.Count > 1)
            {
                if (DistanceSquared(person,target) <= ContactRange*ContactRange) return true;
                center = target;
                angle = Math.Atan2(GridRoutes.Delta(target.X,person.X,world.Size),
                                   GridRoutes.Delta(target.Z,person.Z,world.Size));
            }
            else
            {
                if (fight.Defenders.Count > 1)
                {
                    center = fight.Attackers[0];
                    surrounding = fight.Defenders;
                    angle += Math.PI;
                }
                if (person == center)
                {
                    if (DistanceSquared(person,target)>ContactRange*ContactRange &&
                        world.Buildings.Contains(GridRoutes.Nearest(person.X,world.Size),GridRoutes.Nearest(person.Z,world.Size)))
                        return CloseAroundCorner(person,target);
                    return true;
                }
                int slot = surrounding.IndexOf(person);
                if (slot < 0) return true;
                if (surrounding.Count == 2) angle += (slot == 0 ? -1 : 1) * Math.PI/4;
                if (surrounding.Count == 3) angle += slot * 2*Math.PI/3;
            }
            float x = center.X+(float)Math.Sin(angle)*180/512;
            float z = center.Z+(float)Math.Cos(angle)*180/512;
            float dx = GridRoutes.Delta(person.X,x,world.Size), dz = GridRoutes.Delta(person.Z,z,world.Size);
            float distance = (float)Math.Sqrt(dx*dx+dz*dz);
            if (distance < .012f) { Face(person,target.X,target.Z); return true; }
            float step = Math.Min(distance,78/512f);
            float nextX = GridRoutes.Wrap(person.X+dx*step/distance,world.Size);
            float nextZ = GridRoutes.Wrap(person.Z+dz*step/distance,world.Size);
            if (!OpenFightGround(nextX,nextZ))
            {
                if (DistanceSquared(person,target)<=ContactRange*ContactRange) return true;
                return CloseAroundCorner(person,target);
            }
            person.RecordGroundStep(dx*step/distance,dz*step/distance);
            person.X=nextX; person.Z=nextZ;
            Face(person,target.X,target.Z);
            return distance <= step;
        }

        private bool OpenFightGround(float x,float z) =>
            TerrainSurface.SpellAltitude(world,x,z)>world.WaterHeight &&
            !world.Buildings.Contains(GridRoutes.Nearest(x,world.Size),GridRoutes.Nearest(z,world.Size));

        // A shove can put two opponents on adjacent faces of the same
        // building. The formation still owns their movement, but its ideal
        // point may be inside a wall. Slide along the free side to reconnect.
        private bool CloseAroundCorner(SimUnit person,SimUnit target)
        {
            float dx=GridRoutes.Delta(person.X,target.X,world.Size);
            float dz=GridRoutes.Delta(person.Z,target.Z,world.Size);
            float before=dx*dx+dz*dz;
            float amount=78f/512/(float)Math.Sqrt(before);
            float best=before;
            float moveX=0,moveZ=0;
            void Consider(float x,float z)
            {
                float gap=(dx-x)*(dx-x)+(dz-z)*(dz-z);
                if (gap>=best || !OpenFightGround(GridRoutes.Wrap(person.X+x,world.Size),
                    GridRoutes.Wrap(person.Z+z,world.Size))) return;
                best=gap;
                moveX=x; moveZ=z;
            }
            Consider(dx*amount,dz*amount);
            Consider(Math.Sign(dx)*Math.Min(Math.Abs(dx),78f/512),0);
            Consider(0,Math.Sign(dz)*Math.Min(Math.Abs(dz),78f/512));
            // A route back from knockback can cut a corner during its last
            // stride. Let the fighter step out of the cell already occupied,
            // never into the next solid cell or into water.
            if (best==before && OpenFightGround(target.X,target.Z))
            {
                int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
                float tx=GridRoutes.Wrap(person.X+dx*amount,world.Size);
                float tz=GridRoutes.Wrap(person.Z+dz*amount,world.Size);
                if (world.Buildings.Contains(x,z) && GridRoutes.Nearest(tx,world.Size)==x &&
                    GridRoutes.Nearest(tz,world.Size)==z && TerrainSurface.SpellAltitude(world,tx,tz)>world.WaterHeight)
                {
                    person.X=tx; person.Z=tz;
                    person.RecordGroundStep(dx*amount,dz*amount);
                    Face(person,target.X,target.Z);
                    return false;
                }
            }
            if (best<before)
            {
                person.RecordGroundStep(moveX,moveZ);
                person.X=GridRoutes.Wrap(person.X+moveX,world.Size);
                person.Z=GridRoutes.Wrap(person.Z+moveZ,world.Size);
                Face(person,target.X,target.Z);
            }
            return best<=ContactRange*ContactRange;
        }

        private bool TurnToAnotherFighter(SimUnit person,SimUnit previous)
        {
            var fight=person.TribalFight;
            if (fight==null) return false;
            var opponents = Allied(person.Tribe,fight.Challengers) ? fight.Defenders : fight.Attackers;
            foreach (var next in opponents)
            {
                if (next==previous || !next.IsAlive || next.IsAirborne || next.GroundShoved ||
                    person.Role==UnitRole.Preacher && !PriestCanFight(next) ||
                    DistanceSquared(person,next)>ContactRange*ContactRange) continue;
                person.AttackTarget=next;
                person.HasAttackOrder=true;
                person.OpeningPush=false;
                Face(person,next.X,next.Z);
                return true;
            }
            return false;
        }

        private void WaitForTribalFight(SimUnit person,SimUnit target)
        {
            if (target.TribalFight == null || person.TribalFight != null) return;
            // The fourth Warrior keeps his attack order and waits outside the three seats.
            if ((TickNumber & 3) == 2 && !OnSide(target.TribalFight,person.Tribe))
            {
                SimUnit other = null;
                float best = 9;
                int priority=3;
                void Try(SimUnit candidate)
                {
                    if (candidate == target || !candidate.IsAlive || Allied(candidate.Tribe,person.Tribe) ||
                        candidate.IsDisguised || candidate.IsInvisible || !CanAttend(candidate) ||
                        candidate.Boat != null || candidate.TribalFight != null ||
                        candidate.AttackTarget!=null && candidate.AttackTarget!=person &&
                        candidate.AttackTarget.AttackTarget==candidate && candidate.AttackTarget.IsAlive) return;
                    float d=DistanceSquared(person,candidate);
                    if (d>9) return;
                    int rank = candidate.AttackTarget==person ? 0 : Allied(candidate.Tribe,target.TribalFight.Challengers) ? 1 : 2;
                    if (rank<priority || rank==priority && d<best) { priority=rank; best=d; other=candidate; }
                }
                Try(Shaman);
                foreach (var candidate in braves) Try(candidate);
                foreach (var candidate in enemies) Try(candidate);
                if (other != null && Reachable(person,other))
                {
                    OrderTribalAttack(person,other);
                    if (other.HasAttackOrder && other.AttackTarget==target && other.TribalFight==null)
                        OrderTribalAttack(other,person);
                    return;
                }
            }
            float dx=GridRoutes.Delta(target.X,person.X,world.Size), dz=GridRoutes.Delta(target.Z,person.Z,world.Size);
            double arrival = dx==0 && dz==0 ? Math.Atan2(person.FacingX,person.FacingZ) : Math.Atan2(dx,dz);
            double angle = target.TribalFight.WaitingAngle(person,target,arrival);
            float tx=target.X+(float)Math.Sin(angle)*448/512, tz=target.Z+(float)Math.Cos(angle)*448/512;
            dx=GridRoutes.Delta(person.X,tx,world.Size); dz=GridRoutes.Delta(person.Z,tz,world.Size);
            float radius=(float)Math.Sqrt(dx*dx+dz*dz);
            if (radius>.003f)
            {
                float step=Math.Min(1,78/512f/radius);
                float nx=GridRoutes.Wrap(person.X+step*dx,world.Size);
                float nz=GridRoutes.Wrap(person.Z+step*dz,world.Size);
                if (TerrainSurface.SpellAltitude(world,nx,nz)>world.WaterHeight &&
                    !world.Buildings.Contains(GridRoutes.Nearest(nx,world.Size),GridRoutes.Nearest(nz,world.Size)))
                { person.X=nx;person.Z=nz; }
            }
            Face(person,target.X,target.Z);
        }
    }
}
