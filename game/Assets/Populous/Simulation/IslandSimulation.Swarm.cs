using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class SwarmCast
    {
        internal const int Duration = 200;
        internal readonly Tribe Owner;
        internal readonly int StartTurn;
        internal readonly float SourceX, SourceZ;
        internal float TargetX { get; private set; }
        internal float TargetZ { get; private set; }
        internal readonly LandBridgeFlight Flight;
        internal int ImpactTurn => StartTurn + Flight.ReleaseTurn;
        internal int EndTurn => Dispersed ? 0 : ImpactTurn + Duration;
        internal bool Dispersed;
        internal float X, Z;
        internal int Altitude;
        internal double Heading;
        private int headingAge;
        internal int ChangeHeadingAt { get=>ImpactTurn+headingAge; set=>headingAge=value-ImpactTurn; }
        internal readonly HashSet<DakiniBuilding> Visited = new HashSet<DakiniBuilding>();
        internal DakiniBuilding Entering;
        internal int LeaveBuildingAt;

        internal SwarmCast(IPlayfield world, int turn, SimUnit caster, float x, float z, Random random)
        {
            Owner=caster.Tribe;
            StartTurn = turn;
            SourceX = caster.X;
            SourceZ = caster.Z;
            float dx = GridRoutes.Delta(SourceX, x, world.Size), dz = GridRoutes.Delta(SourceZ, z, world.Size);
            TargetX = X = GridRoutes.Wrap(SourceX + dx, world.Size);
            TargetZ = Z = GridRoutes.Wrap(SourceZ + dz, world.Size);
            int ground = TerrainSurface.SpellAltitude(world, X, Z);
            Flight=new LandBridgeFlight(world,caster,TargetX,TargetZ,ground);
            Altitude = ground + 200;
            Heading = Math.Atan2(dx, dz) - Math.PI / 4;
            ChangeHeadingAt = ImpactTurn + 2 + random.Next(32);
        }

        internal void Deflect(IPlayfield world,float dx,float dz)
        {
            Flight.Deflect(TargetX,TargetZ,dx,dz);
            TargetX=X=GridRoutes.Wrap(TargetX+dx,world.Size);
            TargetZ=Z=GridRoutes.Wrap(TargetZ+dz,world.Size);
            Altitude=TerrainSurface.SpellAltitude(world,X,Z)+200;
            Heading=Math.Atan2(dx,dz)-Math.PI/4;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SwarmCast> swarms = new List<SwarmCast>();
        private Random swarmRandom;
        private int? lastSwarm { get=>Book.Swarm; set=>Book.Swarm=value; }
        internal IReadOnlyList<SwarmCast> ActiveSwarms => swarms;
        internal int SwarmCharges { get=>Book.Ready[5]; private set=>Book.Ready[5]=value; }
        internal float SwarmRange => CurrentSpellRange(24);
        internal bool IsSwarmCasting => lastSwarm.HasValue && TickNumber - lastSwarm.Value < CastingTurns;
        internal int SwarmCastAge => IsSwarmCasting ? TickNumber - lastSwarm.Value : -1;
        internal event Action<SwarmCast> SwarmStarted;

        internal CastTarget CheckSwarmTarget(float x, float z)
        {
            if (!IsSkirmish || SkirmishEnded || !Leader.IsAlive || Leader.CannotCastFromBody ||
                IsShamanCasting || SwarmCharges <= Book.Reserved[5]) return CastTarget.Blocked;
            float dx = GridRoutes.Delta(Leader.X, x, world.Size), dz = GridRoutes.Delta(Leader.Z, z, world.Size);
            float squared = dx * dx + dz * dz;
            if (float.IsNaN(squared)) return CastTarget.Blocked;
            float range = SwarmRange;
            return squared <= range * range ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastSwarm(float x, float z)
        {
            if (CheckSwarmTarget(x, z) != CastTarget.Available) return false;
            lastSwarm=TickNumber;
            Book.Reserved[5]++;
            BeginSwarm(Leader,x,z);
            return true;
        }

        private void BeginSwarm(SimUnit caster,float x,float z)
        {
            BeginMobileCast(caster,x,z);
            var cast=new SwarmCast(world,TickNumber,caster,x,z,swarmRandom);
            FollowDeck(caster,cast.Flight,cast.TargetX,cast.TargetZ);
            swarms.Add(cast);
            ReportCast(caster,5,x,z);
            SwarmStarted?.Invoke(cast);
        }

        private void AdvanceSwarm()
        {
            for (int i = swarms.Count - 1; i >= 0; i--)
            {
                var cast = swarms[i];
                int age = TickNumber - cast.ImpactTurn;
                if (age >= SwarmCast.Duration)
                {
                    swarms.RemoveAt(i);
                    continue;
                }
                if (age < 0) continue;
                if (age == 0)
                {
                    if (TryShieldDeflection(cast.Owner,cast.TargetX,cast.TargetZ,out var direction))
                    {
                        cast.Deflect(world,direction.dx,direction.dz);
                        continue;
                    }
                    DeliverShot(cast.Owner,5);
                    continue;
                }
                // EE stings the occupied cells before moving the controller.
                if ((age - 1) % 8 == 0)
                {
                    foreach(var rival in enemies) if(!Allied(rival.Tribe,cast.Owner)) StingIfPresent(cast,rival);
                    foreach(var p in wildmen) StingIfPresent(cast,p.Body);
                    if(!Allied(cast.Owner,Tribe.Blue)) foreach(var ally in braves) StingIfPresent(cast,ally);
                }
                MoveSwarm(cast, age);
            }
        }

        private void StingIfPresent(SwarmCast cast, SimUnit unit)
        {
            if (!unit.IsAlive || unit.IsShielded || unit.IsAirborne || unit.IsInsideHut || unit.Role == UnitRole.Shaman) return;
            int dx = (int)GridRoutes.Delta(GridRoutes.Nearest(cast.X, world.Size), GridRoutes.Nearest(unit.X, world.Size), world.Size);
            int dz = (int)GridRoutes.Delta(GridRoutes.Nearest(cast.Z, world.Size), GridRoutes.Nearest(unit.Z, world.Size), world.Size);
            // EE's eight-cell walk includes the centre and skips its immediate west neighbour.
            if (Math.Abs(dx) > 1 || Math.Abs(dz) > 1 || dx == -1 && dz == 0) return;
            DamagePerson(unit, 100, attacker:cast.Owner);
            if (!unit.IsAlive) return;
            BeginPanic(unit,cast.X,cast.Z);
            FleeVehicle(unit);
        }

        private void MoveSwarm(SwarmCast cast, int age)
        {
            if (cast.Entering != null)
            {
                var site = cast.Entering;
                if (site.Destroyed || cast.LeaveBuildingAt > 0 && TickNumber >= cast.LeaveBuildingAt)
                {
                    cast.Entering = null;
                    cast.LeaveBuildingAt = 0;
                    cast.ChangeHeadingAt = TickNumber;
                }
                else if (cast.LeaveBuildingAt > 0) return;
                else
                {
                    float dx = GridRoutes.Delta(cast.X, site.EntranceX, world.Size);
                    float dz = GridRoutes.Delta(cast.Z, site.EntranceZ, world.Size);
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) < 112f / 512)
                    {
                        cast.LeaveBuildingAt = TickNumber + 40 + swarmRandom.Next(40);
                        return;
                    }
                    cast.Heading = Math.Atan2(dx, dz);
                }
            }
            if (cast.Entering == null)
            {
                float dx = GridRoutes.Delta(cast.X, cast.TargetX, world.Size), dz = GridRoutes.Delta(cast.Z, cast.TargetZ, world.Size);
                bool turnBack = dx * dx + dz * dz > 36;
                if (turnBack || TickNumber >= cast.ChangeHeadingAt)
                {
                    cast.Heading = turnBack ? Math.Atan2(dx, dz) + (swarmRandom.NextDouble() - .5) * Math.PI / 8 :
                        swarmRandom.NextDouble() * 2 * Math.PI;
                    cast.ChangeHeadingAt = TickNumber + 1 + swarmRandom.Next(32);
                }
                if (age % 64 == 9)
                {
                    float nearest = float.MaxValue;
                    foreach (var site in dakiniBuildings)
                    {
                        if (site.Destroyed || cast.Visited.Contains(site)) continue;
                        float bx = GridRoutes.Delta(cast.TargetX, site.X, world.Size), bz = GridRoutes.Delta(cast.TargetZ, site.Z, world.Size);
                        float distance = bx * bx + bz * bz;
                        if (Math.Max(Math.Abs(bx), Math.Abs(bz)) <= 6 && distance < nearest)
                        {
                            nearest = distance;
                            cast.Entering = site;
                        }
                    }
                    if (cast.Entering != null) cast.Visited.Add(cast.Entering);
                }
            }
            cast.X = GridRoutes.Wrap(cast.X + (float)Math.Floor(80 * Math.Sin(cast.Heading)) / 512f, world.Size);
            cast.Z = GridRoutes.Wrap(cast.Z + (float)Math.Floor(80 * Math.Cos(cast.Heading)) / 512f, world.Size);
            cast.Altitude = TerrainSurface.SpellAltitude(world, cast.X, cast.Z) + 200;
        }

        private void ClearSwarm()
        {
            foreach (var enemy in enemies) enemy.PanicUntil = 0;
            swarms.Clear();
            lastSwarm = null;
            Book.Reserved[5] = 0;
            SwarmCharges = 0;
        }
    }
}
