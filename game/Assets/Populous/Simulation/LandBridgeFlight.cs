using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class LandBridgeFlight
    {
        internal const int ShotStartTurn = 6;
        public const int EarliestRelease = ShotStartTurn + 1;
        internal const int ShoreLaunch = 4;
        private readonly int itemsPerTurn = 20;
        internal readonly int Windup = ShotStartTurn;
        private const int Speed = 70;
        private const int ArrivalRadius = 108;
        private static readonly int[] Sine = new int[2048];
        private static readonly int[] Arctangent = new int[257];
        private readonly List<(float x, float z, int altitude)> path = new List<(float, float, int)>();
        private readonly int targetAltitude;
        private List<(int start,int offset,int end)> previousLegs;
        private int legStart=ShotStartTurn,legOffset;
        internal (float x,float z,int altitude) LaunchPoint => path[legOffset];
        internal bool IsDeflected => legOffset!=0;
        internal int LegStart => legStart;
        internal int TargetAltitude => targetAltitude;
        public int ReleaseTurn => legStart+(path.Count-legOffset+itemsPerTurn-1)/itemsPerTurn;

        static LandBridgeFlight()
        {
            for (int i = 0; i < Sine.Length; i++)
                Sine[i] = (int)(Math.Sin(i * Math.PI / 1024) * 65536);
            for (int i = 0; i < Arctangent.Length; i++)
                Arctangent[i] = (int)(Math.Atan(i / 256.0) * 1024 / Math.PI);
        }

        internal static int Heading(int x, int z)
        {
            int ax = Math.Abs(x), az = Math.Abs(z);
            if (ax + az == 0) return 0;
            int angle = ax > az ? 512 - Arctangent[az * 256 / ax] : Arctangent[ax * 256 / az];
            if (z < 0) angle = 1024 - angle;
            return (x < 0 ? -angle : angle) & 2047;
        }

        // Both spells create the same native shot model. Lightning aims this shot into the sky.
        internal static (int x, int z) OffsetInDirection(int x, int z, int length)
        {
            return OffsetAtAngle(Heading(x,z),length);
        }

        internal static (int x,int z) OffsetAtAngle(int angle,int length)
        {
            return (length * Sine[angle] >> 16, length * Sine[(angle + 512) & 2047] >> 16);
        }

        internal static (int x, int y, int z) StepToward(int dx, int dy, int dz, int speed)
        {
            int yaw = Heading(dx, dz);
            int pitch = Heading(Math.Max(Math.Abs(dx), Math.Abs(dz)), 2 * dy);
            int horizontal = speed * Sine[pitch] >> 16;
            return (horizontal * Sine[yaw] >> 16,
                (speed / 2) * Sine[(pitch + 512) & 2047] >> 16,
                horizontal * Sine[(yaw + 512) & 2047] >> 16);
        }

        public LandBridgeFlight(float startX, float startZ, float dx, float dz, int casterAltitude,
                                int targetAltitude = 0)
        {
            this.targetAltitude=targetAltitude;
            TraceLeg(startX,startZ,dx,dz,casterAltitude);
        }

        internal LandBridgeFlight(IPlayfield world,SimUnit caster,float targetX,float targetZ,int targetAltitude)
        {
            this.targetAltitude=targetAltitude;
            if(caster.UsesShoreClock)
            {
                Windup=legStart=ShoreLaunch;
                itemsPerTurn=27;
            }
            AimFrom(world,caster,targetX,targetZ);
        }

        internal void AimFrom(IPlayfield world,SimUnit caster,float targetX,float targetZ)
        {
            path.Clear();
            float dx=GridRoutes.Delta(caster.X,targetX,world.Size),dz=GridRoutes.Delta(caster.Z,targetZ,world.Size);
            TraceLeg(caster.X,caster.Z,dx,dz,TerrainSurface.ProjectileOriginHeight(world,caster));
        }

        internal void Deflect(float x,float z,float dx,float dz)
        {
            // The new shot leaves the first target at its original aimed altitude.
            // Its first batch of sparks is emitted on the following turn.
            previousLegs??=new List<(int,int,int)>();
            previousLegs.Add((legStart,legOffset,path.Count));
            legStart=ReleaseTurn;
            legOffset=path.Count;
            TraceLeg(x,z,dx,dz,targetAltitude);
        }

        private void TraceLeg(float startX,float startZ,float dx,float dz,int casterAltitude)
        {
            int targetX = (int)Math.Round(dx * 512), targetZ = (int)Math.Round(dz * 512);
            int x = 0, z = 0, y = casterAltitude + 96;
            while (true)
            {
                path.Add((startX + x / 512f, startZ + z / 512f, y));
                int remainingX = targetX - x, remainingZ = targetZ - z;
                int horizontal = Math.Max(Math.Abs(remainingX), Math.Abs(remainingZ));
                int remainingY = targetAltitude - y;
                if (horizontal < ArrivalRadius && Math.Abs(remainingY) < ArrivalRadius)
                    break;
                var step = StepToward(remainingX, remainingY, remainingZ, Speed);
                x += step.x;
                y += step.y;
                z += step.z;
            }
        }

        public void Emit(int age, Action<float, float, int> particle)
        {
            if (particle == null || age <= Windup) return;
            int start=legStart,offset=legOffset,limit=path.Count;
            if (age<=legStart && previousLegs!=null)
            {
                for (int i=previousLegs.Count-1;i>=0;i--)
                {
                    if (age<=previousLegs[i].start) continue;
                    (start,offset,limit)=previousLegs[i];
                    break;
                }
            }
            int first=offset+(age-start-1)*itemsPerTurn;
            int end=Math.Min(first+itemsPerTurn,limit);
            for (int i = first; i < end; i++)
            {
                var point = path[i];
                particle(point.x, point.z, point.altitude);
            }
        }
    }
}
