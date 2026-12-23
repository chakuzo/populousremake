using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private bool CanPassAt(float x,float z) =>
            CanFloatAt(GridRoutes.Nearest(x,world.Size),GridRoutes.Nearest(z,world.Size)) &&
            (!OnShores || !TerrainSurface.BoatOnLand(world,x,z));

        private bool MovingBoatAt(SimBoat self,float x,float z)
        {
            // Both ordinary hulls use a separation radius of 384 raw units.
            // An idle hull or one already giving way leaves the channel open.
            const float clearance=.75f;
            foreach (var other in boats)
            {
                if (other==self || other.IsBalloon || other.Life<=0 || other.Speed<=1 || other.CollisionWait>0) continue;
                if (CellDistance(other.X,other.Z,x,z)<=clearance*clearance) return true;
            }
            return false;
        }

        private int PassingTurn(SimBoat boat,double heading,float nextX,float nextZ,float stride)
        {
            const double unit=Math.PI/1024;
            // Try successively wider headings on either side of the projected position.
            for (int i=1;i<=16;i++)
            {
                int offset=(i/2)*((i&1)==0 ? -128 : 128);
                double bearing=heading+offset*unit;
                float x=nextX+(float)Math.Sin(bearing)*stride,z=nextZ+(float)Math.Cos(bearing)*stride;
                if (!MovingBoatAt(boat,x,z) && CanPassAt(x,z))
                    return offset<0 ? -68 : 68;
            }
            return 68;
        }

        private bool AvoidMovingBoat(SimBoat hull,float forwardX,float forwardZ)
        {
            if (boats.Count<2 && hull.CollisionWait==0) return false;
            float stride=hull.Speed/512f;
            float x=GridRoutes.Wrap(hull.X+hull.FacingX*stride,world.Size);
            float z=GridRoutes.Wrap(hull.Z+hull.FacingZ*stride,world.Size);
            bool collision=MovingBoatAt(hull,x,z);
            if (!collision && hull.CollisionWait==0) return false;
            double heading=Math.Atan2(hull.FacingX,hull.FacingZ);
            if (collision)
            {
                if (hull.CollisionWait==0 || hull.CollisionTurn==0)
                {
                    bool nearPort=hull.LastBerth>=0 &&
                        CellDistance(hull.X,hull.Z,hull.LastBerth%world.Size,hull.LastBerth/world.Size)<=64;
                    hull.CollisionWait=(nearPort ? 38 : 12)+hull.CollisionPhase;
                    hull.CollisionTurn=PassingTurn(hull,heading,x,z,stride);
                    hull.Speed=hull.Speed*3/4;
                }
                heading+=hull.CollisionTurn*Math.PI/1024;
            }
            else
            {
                hull.CollisionTurn=0;
                double difference=Math.Atan2(forwardX,forwardZ)-heading;
                difference=Math.Atan2(Math.Sin(difference),Math.Cos(difference));
                double limit=Math.Max(17*Math.PI/1024,Math.Abs(difference)*7/32);
                heading+=Math.Sign(difference)*Math.Min(Math.Abs(difference),limit);
            }
            if (CanPassAt(x,z))
            {
                hull.X=x;
                hull.Z=z;
            }
            hull.FacingX=(float)Math.Sin(heading);
            hull.FacingZ=(float)Math.Cos(heading);
            return true;
        }
    }
}
