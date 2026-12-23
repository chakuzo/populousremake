using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal class WindFlight
    {
        internal float X,Z,PreviousX,PreviousZ;
        internal int Altitude,PreviousAltitude,Age;

        internal void BeginTurn()
        {
            PreviousX=X; PreviousZ=Z; PreviousAltitude=Altitude;
            Age++;
        }
        private int speedX,speedY,speedZ;

        internal void Throw(double angle)
        {
            speedX=(int)Math.Round(406*Math.Cos(angle));
            speedZ=(int)Math.Round(406*Math.Sin(angle));
            speedY=396;
        }

        internal bool Advance(IPlayfield world)
        {
            float nextX=GridRoutes.Wrap(X+speedX/512f,world.Size);
            float nextZ=GridRoutes.Wrap(Z+speedZ/512f,world.Size);
            int ground=TerrainSurface.SpellAltitude(world,nextX,nextZ);
            int nextAltitude=Altitude+speedY;
            if (nextAltitude<=ground && speedY<=0)
            {
                float fraction=Math.Min(1,Math.Max(0,(Altitude-ground)/(float)-speedY));
                X=GridRoutes.Wrap(X+fraction*speedX/512f,world.Size);
                Z=GridRoutes.Wrap(Z+fraction*speedZ/512f,world.Size);
                Altitude=TerrainSurface.SpellAltitude(world,X,Z);
                return false;
            }
            X=nextX;Z=nextZ;Altitude=nextAltitude;
            speedX-=Math.Sign(speedX)*Math.Min(4,Math.Abs(speedX));
            speedZ-=Math.Sign(speedZ)*Math.Min(4,Math.Abs(speedZ));
            speedY-=128;
            return true;
        }
    }

    internal sealed class WindBranch : WindFlight
    {
        internal bool SnappedTrunk;
        internal float OriginHeight;
    }

    internal readonly struct Uprooting
    {
        internal const int Release=16,Impact=29,Lifetime=38;
        internal readonly WoodSource Tree;
        internal readonly SpellHazard Storm;
        internal readonly int Start;
        internal readonly float Angle;
        internal Uprooting(WoodSource tree,SpellHazard storm,int start,double angle)
        {
            Tree=tree; Storm=storm; Start=start; Angle=(float)angle;
        }
    }

    internal sealed class WindTimber : WindFlight
    {
        internal SpellHazard Vortex;
        internal int ReleaseAge;
        internal double Angle;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<WindBranch> windBranches=new();
        private readonly List<Uprooting> uprooted=new();
        internal IReadOnlyList<Uprooting> Uprooted=>uprooted;
        private readonly List<WoodSource> flyingPiles=new();
        internal IReadOnlyList<WindBranch> WindBranches=>windBranches;

        private void TakeWindTimber(SpellHazard wind)
        {
            int x=GridRoutes.Nearest(wind.X,world.Size),z=GridRoutes.Nearest(wind.Z,world.Size);
            for (int i=woodSources.Count-1;i>=0;i--)
            {
                var wood=woodSources[i];
                if (wood.X!=x || wood.Z!=z || wood.Wood<100 || wood.Unavailable) continue;
                var random=wind.TimberRandom;
                if (!wood.IsLoose && random.Next(3)!=0) continue;
                double angle=random.NextDouble()*Math.PI*2;
                int ground=TerrainSurface.SpellAltitude(world,x,z);
                if (wood.IsLoose)
                {
                    ReleaseTimberCollectors(wood);
                    wood.Flight=new WindTimber { X=x,Z=z,Altitude=ground,PreviousX=x,PreviousZ=z,PreviousAltitude=ground,Vortex=wind,
                        ReleaseAge=random.Next(16,20),Angle=angle };
                    flyingPiles.Add(wood);
                    continue;
                }
                var branch=new WindBranch { X=x,Z=z,Altitude=ground,PreviousX=x,PreviousZ=z,PreviousAltitude=ground };
                if (TickNumber-wood.WindBite>=15) wood.WindCrown=wood.TreeScale;
                wood.WindBite=TickNumber;
                branch.OriginHeight=.5f+.43f*wood.WindCrown/160f;
                branch.Throw(angle);
                windBranches.Add(branch);
                wood.Wood-=100;
                if (wood.Wood<100)
                {
                    wood.Wood=0;
                    wood.SaplingTurn=TickNumber+4000;
                    branch.SnappedTrunk=true;
                    uprooted.Add(new Uprooting(wood,wind,TickNumber,angle));
                }
                if (wood.Reserved>wood.Wood) ReleaseTimberCollectors(wood);
            }
        }

        private void AdvanceWindTimber()
        {
            for (int i=uprooted.Count-1;i>=0;i--)
                if (TickNumber-uprooted[i].Start>=Uprooting.Lifetime) uprooted.RemoveAt(i);
            for (int i=windBranches.Count-1;i>=0;i--)
            {
                var branch=windBranches[i];
                branch.BeginTurn();
                if (!branch.Advance(world)) windBranches.RemoveAt(i);
            }
            for (int i=flyingPiles.Count-1;i>=0;i--)
            {
                var wood=flyingPiles[i];
                var flight=wood.Flight;
                flight.BeginTurn();
                var wind=flight.Vortex;
                if (wind!=null)
                {
                    double angle=flight.Angle+flight.Age*.76;
                    if (flight.Age<flight.ReleaseAge && !wind.Finished)
                    {
                        float radius=(100+flight.Age*12)/512f;
                        flight.X=GridRoutes.Wrap(wind.X+radius*(float)Math.Cos(angle),world.Size);
                        flight.Z=GridRoutes.Wrap(wind.Z+radius*(float)Math.Sin(angle),world.Size);
                        flight.Altitude=TerrainSurface.SpellAltitude(world,wind.X,wind.Z)+flight.Age*76;
                        continue;
                    }
                    flight.Vortex=null;
                    flight.Throw(angle);
                }
                if (flight.Advance(world)) continue;
                wood.X=GridRoutes.Nearest(flight.X,world.Size);
                wood.Z=GridRoutes.Nearest(flight.Z,world.Size);
                wood.Flight=null;
                if (AllSeaAt(wood.X,wood.Z)) wood.SinkTurn=TickNumber;
                flyingPiles.RemoveAt(i);
            }
        }
    }
}
