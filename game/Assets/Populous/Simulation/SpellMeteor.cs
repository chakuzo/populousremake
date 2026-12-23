using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    // Teleport and Angel of Death both drop a meteor from absolute altitude 2048.
    // Ground-shock effects overlap and move the actual terrain underneath ordinary actors.
    internal sealed class SpellMeteor
    {
        internal readonly FollowerSpellCast Cast;
        internal readonly int StartTurn, ControllerAltitude;
        internal int BreakTurn { get; private set; } = int.MaxValue;
        internal readonly List<int> WaveTurns = new();
        internal struct Particle
        {
            internal float X,Z;
            internal int Altitude;
            internal bool Visible;
        }

        internal readonly Particle[] Orbs = new Particle[42];
        internal readonly Particle[] PreviousOrbs = new Particle[42];
        internal readonly int[] FrameOffsets = new int[42];
        internal Particle[] DepartureSmoke { get; private set; }
        internal (float X, float Z) Departure { get; private set; }
        private readonly (int x,int y,int z)[] velocities = new (int,int,int)[42];
        private readonly Random random;

        // Squared vertex distances on each of the seven rising rings.
        private static readonly int[] inner = {1,1,2,4,5,8,10};
        private static readonly int[] outer = {2,5,8,10,13,20,20};
        private readonly int cellX, cellZ;

        internal SpellMeteor(FollowerSpellCast cast,IPlayfield ground)
        {
            Cast=cast;
            StartTurn=cast.ImpactTurn;
            ControllerAltitude=Math.Max(cast.Flight.TargetAltitude,TerrainSurface.SpellAltitude(ground,cast.X,cast.Z));
            // Particle variation is local to this spell. Rendering and replay never consume the battle RNG.
            random=new Random(unchecked(StartTurn*397 + cast.Model*31 + (int)cast.Owner));
            for (int i=0;i<FrameOffsets.Length;i++) FrameOffsets[i]=random.Next(14);
            cellX=GridRoutes.Nearest(cast.X,ground.Size);
            cellZ=GridRoutes.Nearest(cast.Z,ground.Size);
        }

        internal static int ArrivalDelay(int model,int altitude)
        {
            int height=Math.Clamp(altitude,0,1024);
            // Teleport's measured timing changes at 208, 412, 616 and 820.
            if (model==21) return Math.Max(8,12-Math.Max(0,height-4)/204);
            // A fully lifted ring can remove the descending meteor a turn early.
            return 4+(2247-height)/256;
        }

        private static int Lift(int age,int squaredDistance)
        {
            if (age<1 || age>7) return 0;
            return squaredDistance>=inner[age-1] && squaredDistance<=outer[age-1] ? (8-age)*8 : 0;
        }

        internal void RecordDeparture(IPlayfield ground,SimUnit caster)
        {
            Departure=(caster.X,caster.Z);
            DepartureSmoke=new Particle[81];
            for (int i=0;i<DepartureSmoke.Length;i++)
            {
                float x=caster.X+random.Next(-256,256)/512f, z=caster.Z+random.Next(-256,256)/512f;
                DepartureSmoke[i]=new Particle { X=x,Z=z,Altitude=TerrainSurface.SpellAltitude(ground,x,z),Visible=true };
            }
        }

        private void AdvanceOrbs(IPlayfield ground,int turn)
        {
            int age=turn-StartTurn;
            if (age<2) return;
            Array.Copy(Orbs,PreviousOrbs,Orbs.Length);
            if (turn<=BreakTurn)
            {
                for (int i=0;i<Orbs.Length;i++)
                {
                    int polar=(i/7+1)*170;
                    int radius=LandBridgeFlight.OffsetAtAngle(polar,512).x;
                    int azimuth=(i%7*341+(age-3)*64)&2047;
                    var offset=LandBridgeFlight.OffsetAtAngle(azimuth,radius);
                    int lift=256+LandBridgeFlight.OffsetAtAngle(polar+1024,256).z;
                    Orbs[i]=age==2 ? new Particle { X=Cast.X,Z=Cast.Z,Altitude=2048,Visible=true } :
                        new Particle { X=Cast.X+offset.z/512f,Z=Cast.Z+offset.x/512f,
                            Altitude=2048-256*(age-1)+lift,Visible=true };
                    if (age==2) PreviousOrbs[i]=Orbs[i];
                }
                return;
            }
            for (int i=0;i<Orbs.Length;i++)
            {
                ref var orb=ref Orbs[i];
                if (!orb.Visible) continue;
                if (turn==BreakTurn+1)
                {
                    var offset=LandBridgeFlight.OffsetAtAngle(random.Next(2048),random.Next(96,224));
                    velocities[i]=(offset.x,random.Next(224,352),offset.z);
                }
                ref var speed=ref velocities[i];
                orb.X+=speed.x/512f;
                orb.Z+=speed.z/512f;
                orb.Altitude+=speed.y;
                speed.y-=32;
                orb.Visible=orb.Altitude>=TerrainSurface.SpellAltitude(ground,orb.X,orb.Z);
            }
        }

        internal bool Advance(IPlayfield ground,int turn)
        {
            bool changed=false;
            foreach(int start in WaveTurns)
            {
                int age=turn-start;
                if (age<1 || age>8) continue;
                for(int z=-4; z<=4; z++)
                for(int x=-4; x<=4; x++)
                {
                    int d=x*x+z*z;
                    int delta=Lift(age,d)-Lift(age-1,d);
                    if (delta==0) continue;
                    int ix=GridRoutes.Wrap(cellX+x,ground.Size), iz=GridRoutes.Wrap(cellZ+z,ground.Size);
                    int before=ground.GetHeight(ix,iz);
                    if (before==0) continue;
                    // Each change clips separately. Near the ceiling a ring can leave
                    // a small hollow when its downward stroke outlasts its upward one.
                    int after=Math.Clamp(before+delta,0,1024);
                    if (after==before) continue;
                    ground.SetHeight(ix,iz,after);
                    changed=true;
                }
            }
            int fallAge=turn-StartTurn-1;
            if (fallAge>=0 && BreakTurn==int.MaxValue)
            {
                int height=2048-fallAge*256;
                int depth=TerrainSurface.SpellAltitude(ground,Cast.X,Cast.Z)-height;
                if (depth>=512) BreakTurn=turn;
                else if (depth>=0) WaveTurns.Add(turn);
            }
            AdvanceOrbs(ground,turn);
            return changed;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SpellMeteor> spellMeteors = new();
        internal event Action<SpellMeteor> MeteorStarted;

        private void StartSpellMeteor(FollowerSpellCast cast)
        {
            cast.Meteor = new SpellMeteor(cast,world);
            spellMeteors.Add(cast.Meteor);
            MeteorStarted?.Invoke(cast.Meteor);
        }

        private bool AdvanceSpellMeteors()
        {
            bool changed=false;
            for (int i=spellMeteors.Count-1;i>=0;i--)
            {
                var meteor=spellMeteors[i];
                changed|=meteor.Advance(world,TickNumber);
                if (TickNumber-meteor.StartTurn>=48) spellMeteors.RemoveAt(i);
            }
            return changed;
        }
    }
}
