using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class FlattenCast
    {
        internal readonly Tribe Owner;
        internal readonly int StartTurn;
        internal int ImpactTurn=>StartTurn+Flight.ReleaseTurn;
        internal readonly float X, Z;
        internal readonly LandBridgeFlight Flight;
        internal int Altitude { get; private set; }
        private readonly int[,] trailAltitudes = new int[15,32];

        internal (float x,float z) RayPoint(int ray,int step)
        {
            // The remainder of the ten-cell sweep is distributed over the last five strides.
            int radius=341*step+Math.Max(0,step-10);
            var raw=LandBridgeFlight.OffsetAtAngle((ray*64+step*91)&2047,radius);
            return (X+raw.x/512f,Z+raw.z/512f);
        }

        internal int TrailAltitude(int ray,int emissionAge) => trailAltitudes[emissionAge-1,ray];

        internal FlattenCast(IPlayfield land, SimUnit shaman, float x, float z, int turn)
        {
            Owner = shaman.Tribe;
            StartTurn = turn;
            X = GridRoutes.Wrap(x, land.Size);
            Z = GridRoutes.Wrap(z, land.Size);
            Flight=new LandBridgeFlight(land,shaman,X,Z,TerrainSurface.SpellAltitude(land,X,Z));

        }

        internal bool AdvanceGround(IPlayfield land, int turn, HashSet<int> sweptVertices = null)
        {
            int age = turn - ImpactTurn;
            if (age == 0) Altitude = TerrainSurface.SpellAltitude(land,X,Z);
            if (age <= 0 || age > 15) return false;
            bool changed = false;
            int cx = GridRoutes.Nearest(X,land.Size), cz = GridRoutes.Nearest(Z,land.Size);
            int rawX=(int)Math.Round(GridRoutes.Delta(cx,X,land.Size)*512);
            int rawZ=(int)Math.Round(GridRoutes.Delta(cz,Z,land.Size)*512);
            int radius=341*age+39;
            int target=Math.Max(land.WaterHeight+1,Altitude);
            for (int dz = -3; dz <= 3; dz++)
            for (int dx = -3; dx <= 3; dx++)
            {
                if (Math.Abs(dx) == 3 && Math.Abs(dz) == 3) continue;
                int ix = GridRoutes.Wrap(cx+dx,land.Size), iz = GridRoutes.Wrap(cz+dz,land.Size);
                int vx=dx*512-256-rawX, vz=dz*512-256-rawZ;
                if (vx*vx+vz*vz>radius*radius) continue;
                sweptVertices?.Add(iz*land.Size+ix);
                int before=land.GetHeight(ix,iz), height=before;
                // The vertical strip through the cast cell is visited twice in the original.
                int passes=dx==0 && dz>=0 && dz<=2 ? 2 : 1;
                for (int visit=0;visit<passes;visit++)
                {
                    int step=(target-height)/(16-age);
                    if (step!=0) height=Math.Clamp(height+step,0,1024);
                }
                if (before==height) continue;
                land.SetHeight(ix,iz,height);
                changed=true;
            }
            for (int dz=-4;dz<=4;dz++)
            for (int dx=-4;dx<=4;dx++) changed |= TerrainSurface.RefreshCoast(land,cx+dx,cz+dz);
            for (int ray=0;ray<32;ray++)
            {
                var position=RayPoint(ray,Math.Max(0,age-2));
                trailAltitudes[age-1,ray]=TerrainSurface.SpellAltitude(land,position.x,position.z);
            }
            return changed;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<FlattenCast> flattenCasts = new List<FlattenCast>();
        private int lastFlattenTurn { get=>Book.Flatten; set=>Book.Flatten=value; }
        internal event Action<FlattenCast> FlattenStarted;
        internal float FlattenRange => CurrentSpellRange(16);
        internal int FlattenCastAge => TickNumber - lastFlattenTurn < CastingTurns ? TickNumber - lastFlattenTurn : -1;

        internal CastTarget CheckFlattenTarget(float x,float z)
        {
            if (!IsFourTribeMatch || SkirmishEnded || !Leader.IsAlive || Leader.IsAirborne || Leader.GroundShoved ||
                IsShamanCasting || SpellShots(15) <= Book.Reserved[15] ||
                float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z)) return CastTarget.Blocked;
            float dx = GridRoutes.Delta(Leader.X,x,world.Size), dz = GridRoutes.Delta(Leader.Z,z,world.Size);
            return dx*dx + dz*dz <= FlattenRange*FlattenRange ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastFlatten(float x,float z)
        {
            if (CheckFlattenTarget(x,z) != CastTarget.Available) return false;
            BeginMobileCast(Leader,x,z);
            Book.Reserved[15]++;
            lastFlattenTurn = TickNumber;
            var cast = new FlattenCast(world,Leader,x,z,TickNumber);
            FollowDeck(Leader,cast.Flight,cast.X,cast.Z);
            flattenCasts.Add(cast);
            ReportCast(Leader,15,x,z);
            FlattenStarted?.Invoke(cast);
            return true;
        }

        private bool AdvanceFlatten()
        {
            bool changed = false;
            for (int i = flattenCasts.Count-1; i >= 0; i--)
            {
                var cast = flattenCasts[i];
                if (TickNumber == cast.ImpactTurn)
                {
                    DeliverShot(cast.Owner,15);
                }
                changed |= cast.AdvanceGround(world,TickNumber,disturbedVertices);
                if (TickNumber == cast.ImpactTurn+15) flattenCasts.RemoveAt(i);
            }
            return changed;
        }

        private readonly int[] homeAltitudes = new int[4];

        // Each band of the four reincarnation platforms sets its vertices on the same opening turn.
        private bool RaiseTribalPlatforms()
        {
            if (computerOpenings == null || TickNumber < 17 || TickNumber > 24) return false;
            int band = TickNumber switch { 17 => 2, 20 => 10, 21 => 18, 23 => 26, 24 => 34, _ => -1 };
            if (band < 0) return false;
            bool changed = false;
            for (int i = 0; i < tribalHomes.Length; i++)
            {
                if(!ActiveTribe((Tribe)i))continue;
                var home = tribalHomes[i];
                int cx = GridRoutes.Nearest(home.x,world.Size), cz = GridRoutes.Nearest(home.z,world.Size);
                if (TickNumber == 17)
                {
                    int sum = 0;
                    for (int z = -2; z <= 3; z++)
                    for (int x = -2; x <= 3; x++)
                    {
                        if ((z == -2 || z == 3) && (x == -2 || x == 3)) continue;
                        sum += world.GetHeight(GridRoutes.Wrap(cx+x,world.Size),GridRoutes.Wrap(cz+z,world.Size));
                    }
                    int height = sum / 32;
                    homeAltitudes[i] = Math.Max(64,((height+31)/64)*64);
                }
                for (int z = -2; z <= 3; z++)
                for (int x = -2; x <= 3; x++)
                {
                    int dx = 2*x-1, dz = 2*z-1;
                    if (dx*dx + dz*dz != band) continue;
                    int ix = GridRoutes.Wrap(cx+x,world.Size), iz = GridRoutes.Wrap(cz+z,world.Size);
                    if (world.GetHeight(ix,iz) == homeAltitudes[i]) continue;
                    world.SetHeight(ix,iz,homeAltitudes[i]);
                    changed = true;
                }
            }
            return changed;
        }
    }
}
