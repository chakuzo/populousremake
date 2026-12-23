using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Occupied hulls in the original carry their passengers through all three
        // impulses. The boat uses gravity 40. A balloon has a much lower speed cap.
        private void StrikeVehicleWave(float x,float z,float sourceX,float sourceZ,int age,FireDisasterCast storm=null)
        {
            foreach (var boat in boats)
            {
                if (boat.Life<=0 || storm!=null && CellDistance(sourceX,sourceZ,boat.X,boat.Z)>
                    FireDisasterCast.StormRadius*FireDisasterCast.StormRadius) continue;
                int cx=(int)GridRoutes.Delta(GridRoutes.Nearest(x,world.Size),GridRoutes.Nearest(boat.X,world.Size),world.Size);
                int cz=(int)GridRoutes.Delta(GridRoutes.Nearest(z,world.Size),GridRoutes.Nearest(boat.Z,world.Size),world.Size);
                if (!(age==0 ? InsideFirstBlastWave(cx,cz) : InsideBlastWave((Math.Abs(cx),Math.Abs(cz)),age))) continue;
                int dx=(int)Math.Round(GridRoutes.Delta(x,boat.X,world.Size)*512);
                int dz=(int)Math.Round(GridRoutes.Delta(z,boat.Z,world.Size)*512);
                int distance=(int)Math.Sqrt((double)dx*dx+(double)dz*dz);
                if (distance>=1280) continue;
                if (dx==0 && dz==0)
                {
                    dx=(int)Math.Round(GridRoutes.Delta(sourceX,x,world.Size)*512);
                    dz=(int)Math.Round(GridRoutes.Delta(sourceZ,z,world.Size)*512);
                    if (dx==0 && dz==0) dz=1;
                }
                int count=cx==0 && cz==0 ? 2 : 1;
                if (boat.Passengers.Count==0) boat.Life=Math.Max(0,boat.Life-50*count);
                int horizontal=140*(1280-distance)/1280;
                var direction=LandBridgeFlight.OffsetInDirection(dx,dz,horizontal);
                int limit=boat.IsBalloon ? 120 : 192;
                boat.ImpactX=Math.Max(-limit,Math.Min(limit,boat.ImpactX+direction.x*count));
                boat.ImpactZ=Math.Max(-limit,Math.Min(limit,boat.ImpactZ+direction.z*count));
                boat.ImpactY=Math.Min(boat.IsBalloon ? 64 : 512,boat.ImpactY+98*(1280-distance)/1280*count);
                if (!boat.IsThrown)
                    boat.ImpactAltitude=TerrainSurface.SpellAltitude(world,boat.X,boat.Z)+(int)boat.AirHeight;
                boat.IsThrown=true;
                boat.LastImpulse=TickNumber;
            }
        }

        private bool AdvanceVesselDecay(SimBoat boat)
        {
            if (boat.Gone) return true;
            if (!boat.IsBalloon && boat.Life>0)
            {
                bool dry=TerrainSurface.BoatOnLand(world,boat.X,boat.Z);
                if (dry && !boat.Stranded)
                {
                    StrandBoat(boat);
                    return true;
                }
                boat.Stranded=dry;
            }
            if (boat.Life>0 && AdvanceDriftingBoat(boat)) return true;
            if (boat.Passengers.Count>0)
            {
                boat.Life=5000;
                return false;
            }
            if (boat.Life>0 && boat.LaunchTurn!=TickNumber) boat.Life--;
            if (boat.Life>0) return false;
            if (boat.DyingSince<0)
            {
                boat.DyingSince=TickNumber;
                boat.IsThrown=false;
                boat.Route=null;
            }
            int age=TickNumber-boat.DyingSince;
            if (boat.Stranded)
            {
                if (age>0)
                {
                    boat.Gone=true;
                    var burst=new BlastShot(world,TickNumber,boat);
                    blastShots.Add(burst);
                    BlastStarted?.Invoke(burst);
                }
                return true;
            }
            if (age>0) boat.AirHeight+=boat.IsBalloon ? 80 : -8;
            boat.Gone=age>=(boat.IsBalloon ? 9 : 24);
            return true;
        }

        private void StrandBoat(SimBoat boat)
        {
            boat.Stranded=true;
            boat.Life=combatRandom.Next(160,288);
            boat.Route=null;
            boat.Speed=0;
            boat.Landing.Clear();
            int deckAltitude=TerrainSurface.SpellAltitude(world,boat.X,boat.Z)+(int)boat.PassengerHeight;
            for (int i=boat.Passengers.Count-1;i>=0;i--)
            {
                var rider=boat.Passengers[i];
                LeaveStruckVehicle(rider);
                ClearCurrentOrder(rider);
                rider.Stop();
                rider.IsAirborne=true;
                rider.AirDraw=rider.Role==UnitRole.Shaman ? 616 : 40;
                rider.AirHeight=Math.Max(0,deckAltitude-TerrainSurface.SpellAltitude(world,rider.X,rider.Z));
                blastThrows.Add(new BlastThrow
                {
                    Unit=rider,LaunchTurn=TickNumber,PulseTurn=-1,GroundedExit=true,
                    SpeedX=(int)Math.Round(boat.FacingX*160),SpeedZ=(int)Math.Round(boat.FacingZ*160),
                    SpeedY=60,Altitude=deckAltitude
                });
            }
        }

        private void LeaveStruckVehicle(SimUnit person)
        {
            var boat=person.Boat;
            if (boat==null) return;
            boat.Passengers.Remove(person);
            boat.Landing.Remove(person);
            person.Boat=null;
            person.BalloonDestination=null;
        }

        private void FleeVehicle(SimUnit person)
        {
            var boat=person.Boat;
            if (boat==null) return;
            LeaveStruckVehicle(person);
            person.IsAirborne=true;
            person.AirHeight=boat.PassengerHeight;
            person.AirDraw=416;
            var angle=person.PanicHeading;
            blastThrows.Add(new BlastThrow{Unit=person,LaunchTurn=TickNumber,PulseTurn=-1,FleeingExit=true,
                Altitude=TerrainSurface.SpellAltitude(world,person.X,person.Z)+(int)person.AirHeight,
                SpeedX=(int)(Math.Sin(angle)*160),SpeedZ=(int)(Math.Cos(angle)*160),SpeedY=60});
        }

        private void AdvanceThrownVehicles()
        {
            foreach (var boat in boats)
            {
                if (!boat.IsThrown) continue;
                boat.X=GridRoutes.Wrap(boat.X+boat.ImpactX/512f,world.Size);
                boat.Z=GridRoutes.Wrap(boat.Z+boat.ImpactZ/512f,world.Size);
                int ground=TerrainSurface.SpellAltitude(world,boat.X,boat.Z);
                int stepY=boat.ImpactY;
                if (boat.IsBalloon && boat.LastImpulse!=TickNumber)
                    stepY=boat.ImpactY=Math.Max(-96,boat.ImpactY-16);
                boat.ImpactAltitude=Math.Max(ground,boat.ImpactAltitude+stepY);
                boat.AirHeight=boat.ImpactAltitude-ground;
                // When a thrown boat beaches on land it loses 100 raw speed per turn.
                // The water landing keeps a longer slide with a loss of 18 per turn.
                int drag=boat.IsBalloon ? 8 : boat.AirHeight>0 ? 2 : ground>world.WaterHeight ? 100 : 18;
                boat.ImpactX=Friction(boat.ImpactX,drag);
                boat.ImpactZ=Friction(boat.ImpactZ,drag);
                if (boat.AirHeight==0) boat.ImpactY=0;
                else if (!boat.IsBalloon) boat.ImpactY=Math.Max(-512,boat.ImpactY-40);
                boat.IsThrown=boat.ImpactX!=0 || boat.ImpactY!=0 || boat.ImpactZ!=0 || boat.AirHeight>0;
                SetPassengerPositions(boat);
            }
        }
    }
}
