using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal SimUnit GuardedShaman, EscortTarget;
        internal (float x,float z) EscortCenter;
        internal bool EscortStepping, AwaitShamanReturn;

        internal void StepIntoEscortPosition(IPlayfield field, float dx, float dz, float distance)
        {
            Stop();
            if (distance < 1f / 512) return;
            FacingX = dx / distance;
            FacingZ = dz / distance;
            float step = Math.Min(distance, WalkingStep(field, Role));
            X = GridRoutes.Wrap(X + FacingX * step, field.Size);
            Z = GridRoutes.Wrap(Z + FacingZ * step, field.Size);
            EscortStepping = true;
        }
    }

    public sealed partial class IslandSimulation
    {
        // Level 23, native command 30: equal angular intervals on a 200-world-unit circle.
        private const float EscortRadius = 200f / 512;
        // Let an escort finish closing from ordinary sight range. A runner
        // cannot lure the whole escort across the island.
        private const float EscortPursuit = 10f;
        private readonly List<SimUnit>[] escorts = new List<SimUnit>[4];
        private readonly int[] escortAngles = new int[4];

        internal bool OrderGuardShaman(SimUnit guard, SimUnit shaman) => AssignGuard(guard,shaman,false);

        private bool AssignGuard(SimUnit guard,SimUnit shaman,bool fromFlag)
        {
            if (!IsFourTribeMatch || SkirmishEnded || guard == null || shaman == null || guard.Role == UnitRole.Shaman ||
                shaman.Role != UnitRole.Shaman || guard.Tribe != shaman.Tribe || !guard.IsAlive || (!shaman.IsAlive && !fromFlag) ||
                !InRoster(guard) || !InRoster(shaman) || guard.IsInsideHut || guard.Boat != null ||
                guard.InCombat || CommittedToEncounter(guard) || guard.IsAirborne || guard.IsPanicking || guard.GroundShoved) return false;
            if (guard.GuardedShaman == shaman) return true;
            ClearCurrentOrder(guard);
            guard.Stop();
            guard.GuardedShaman = shaman;
            // A flag can dispatch a graduate while the leader is returning.
            // Existing escorts are still released normally on her next death.
            guard.AwaitShamanReturn = !shaman.IsAlive;
            var squad = escorts[(int)shaman.Tribe] ??= new List<SimUnit>();
            if (!squad.Contains(guard)) squad.Add(guard);
            return true;
        }

        internal int ReleaseShamanGuards(SimUnit shaman)
        {
            if (shaman == null || shaman.Role != UnitRole.Shaman) return 0;
            var squad = escorts[(int)shaman.Tribe];
            if (squad == null) return 0;
            int released = 0;
            foreach (var guard in squad)
            {
                if (guard.GuardedShaman != shaman) continue;
                guard.GuardedShaman = null;
                guard.EscortTarget = null;
                guard.EscortStepping = false;
                if (!guard.InCombat && !BoundToFight(guard) && guard.SermonStart<0)
                {
                    ClearCurrentOrder(guard);
                    guard.Stop();
                }
                released++;
            }
            if (released > 0) squad.Clear();
            return released;
        }

        private void AdvanceShamanGuards()
        {
            for (int tribe = 0; tribe < escorts.Length; tribe++)
            {
                var squad = escorts[tribe];
                if (squad == null || squad.Count == 0) continue;
                for (int i = squad.Count - 1; i >= 0; i--)
                {
                    var guard = squad[i];
                    var leader = guard.GuardedShaman;
                    guard.EscortStepping = false;
                    if (leader != null && guard.IsAlive && (leader.IsAlive || guard.AwaitShamanReturn) &&
                        guard.Tribe == (Tribe)tribe && leader.Tribe == guard.Tribe && !ArmageddonActive)
                    {
                        if(leader.IsAlive)guard.AwaitShamanReturn=false;
                        continue;
                    }
                    if (leader != null && leader.Tribe == (Tribe)tribe)
                    {
                        guard.GuardedShaman = null;
                        guard.EscortTarget = null;
                        if (!guard.InCombat && !guard.HasAttackOrder) guard.Stop();
                    }
                    squad.RemoveAt(i);
                }
                if (squad.Count == 0) continue;
                var shaman = squad[0].GuardedShaman;
                if(!shaman.IsAlive)continue;
                // This runs before movement. A fresh move order changes the
                // destination one tick before the Shaman leaves the spot.
                // Keep stepping until the centre actually starts moving.
                bool resting=OnShores ? shaman.EscortCenter==(shaman.X,shaman.Z) :
                    !shaman.HasDestination && !shaman.IsMoving;
                shaman.EscortCenter=(shaman.X,shaman.Z);
                if (resting && !shaman.InCombat && shaman.Boat == null)
                    escortAngles[tribe] = (escortAngles[tribe] + 1) & 2047;

                var attacker = FindEscortThreat(shaman);
                for (int i = 0; i < squad.Count; i++)
                {
                    var person = squad[i];
                    if (person.DepartingSchool!=null || person.IsAirborne || person.GroundShoved || person.IsPanicking || person.IsInsideHut ||
                        person.Boat != null || person.GroundBurnUntil >= TickNumber || person.ListeningTo != null) continue;
                    // The Shaman can leave without pulling a guard out of a
                    // formed fight or a Priest away from the listeners.
                    if (person.SermonStart>=0 || BoundToFight(person) || person.AfterFight!=null) continue;
                    var threat = person.EscortTarget;
                    if (threat != null && (!threat.IsAlive || threat.IsInsideHut || threat.IsDisguised || threat.IsInvisible ||
                        Allied(threat.Tribe,shaman.Tribe) || DistanceSquared(shaman, threat) > (OnShores ? EscortPursuit*EscortPursuit : 9f)))
                    {
                        person.EscortTarget = null;
                        if (person.AttackTarget == threat) { person.TribalFight?.Leave(person); CancelAttack(person); }
                        if (person.HasPreachOrder) CancelPreaching(person);
                    }
                    if (person.InCombat || person.HasAttackOrder || person.HasPreachOrder ||
                        person.SermonStart >= 0 || TickNumber < person.ContactAfter) continue;
                    if (attacker != null && Reachable(person, attacker) && OrderTribalAttack(person, attacker))
                    {
                        person.GuardedShaman = shaman;
                        person.EscortTarget = attacker;
                        continue;
                    }
                    float radius=EscortRadius;
                    int step=56,slot=i,capacity=squad.Count;
                    if (OnShores)
                    {
                        // Additional ranks do not squeeze the inner ring. Cover roughly
                        // the same distance on foot regardless of the turn radius.
                        int seats=8;
                        radius=.69f;
                        while (slot>=seats)
                        {
                            slot-=seats;
                            capacity-=seats;
                            seats+=6;
                            radius+=.50f;
                        }
                        capacity=Math.Min(capacity,seats);
                        step=WatchStep(radius);
                    }
                    int phase=(escortAngles[tribe]*step)&2047;
                    double angle=(phase/2048.0+(double)slot/capacity)*(2*Math.PI);
                    float dx=radius*(float)Math.Sin(angle),dz=radius*(float)Math.Cos(angle);
                    if (OnShores) FitGuardRing(shaman,ref dx,ref dz);
                    WalkToGuardPosition(person,shaman.X+dx,shaman.Z+dz);
                }
            }
        }

        // About .46 cells/s (two ordinary footfalls per second). The radius
        // determines angular speed, so outer ranks needn't run to keep up.
        private static int WatchStep(float radius)=>Math.Max(1,(int)Math.Round(12.5/radius));

        private void FitGuardRing(SimUnit leader,ref float dx,ref float dz)
        {
            // Keep the slot on the Shaman's side of a wall, cliff or channel.
            // Check every intervening cell before committing to an outer rank.
            int n=world.Size;
            int x=GridRoutes.Nearest(leader.X,n),z=GridRoutes.Nearest(leader.Z,n);
            int samples=(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dz))*3);
            for (int k=1;k<=samples;k++)
            {
                float t=(float)k/samples;
                int a=GridRoutes.Nearest(leader.X+t*dx,n),b=GridRoutes.Nearest(leader.Z+t*dz,n);
                if (x==a && z==b) continue;
                if (!GridRoutes.CanTraverse(world,x,z,a,b) || !GridRoutes.CanTraverse(world,a,b,x,z))
                {
                    float reach=(float)(k-1)/samples;
                    dx*=reach;
                    dz*=reach;
                    return;
                }
                x=a;z=b;
            }
        }

        private SimUnit FindEscortThreat(SimUnit shaman)
        {
            SimUnit nearest = null;
            // Squads changed to command 21 together at 1113 and 1144 raw on separate approaches.
            float best = 2.25f * 2.25f;
            void Consider(SimUnit enemy)
            {
                if (Allied(enemy.Tribe,shaman.Tribe) || enemy.IsDisguised || enemy.IsInvisible ||
                    !enemy.IsAlive || enemy.IsInsideHut || enemy.Boat != null || enemy.IsAirborne ||
                    (enemy.AttackTarget != shaman && shaman.AttackTarget != enemy)) return;
                float distance = DistanceSquared(shaman, enemy);
                if (distance > best) return;
                best = distance;
                nearest = enemy;
            }
            Consider(Shaman);
            foreach (var ally in braves) Consider(ally);
            foreach (var enemy in enemies) Consider(enemy);
            return nearest;
        }

        private void WalkToGuardPosition(SimUnit person, float x, float z)
        {
            int size = world.Size;
            int gx = GridRoutes.Nearest(x, size), gz = GridRoutes.Nearest(z, size);
            if (GridRoutes.WalkHeight(world, gx, gz) <= world.WaterHeight) { person.Stop(); return; }
            float dx = GridRoutes.Delta(person.X, x, size), dz = GridRoutes.Delta(person.Z, z, size);
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            int px = GridRoutes.Nearest(person.X, size), pz = GridRoutes.Nearest(person.Z, size);
            if (distance > 1f || world.Buildings.Contains(gx, gz) ||
                ((px != gx || pz != gz) && !GridRoutes.CanTraverse(world, px, pz, gx, gz)))
            {
                SetMoveGoal(person, gx, gz);
                return;
            }
            person.StepIntoEscortPosition(world, dx, dz, distance);
        }
    }
}
