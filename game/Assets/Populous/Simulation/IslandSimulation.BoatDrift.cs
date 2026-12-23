using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private static readonly (int x,int z)[] driftSearch=CreateDriftSearch();

        private static (int x,int z)[] CreateDriftSearch()
        {
            // The original circular map search visits a whole integer-distance
            // ring clockwise from +Z before looking at the next ring.
            var cells=new List<(int x,int z,int ring,double angle)>();
            for (int z=-16;z<=16;z++)
            for (int x=-16;x<=16;x++)
            {
                int ring=(int)Math.Sqrt(x*x+z*z);
                if (ring>16) continue;
                double angle=Math.Atan2(x,z);
                if (angle<0) angle+=Math.PI*2;
                cells.Add((x,z,ring,angle));
            }
            cells.Sort((a,b)=>a.ring==b.ring ? a.angle.CompareTo(b.angle) : a.ring.CompareTo(b.ring));
            return cells.ConvertAll(p=>(p.x,p.z)).ToArray();
        }

        internal int FindDriftShore(int x,int z,bool balloon=false)
        {
            foreach (var offset in driftSearch)
            {
                int cx=GridRoutes.Wrap(x+offset.x,world.Size);
                int cz=GridRoutes.Wrap(z+offset.z,world.Size);
                bool coast=balloon ? !TerrainSurface.OpenSeaCell(world,cx,cz) : TerrainSurface.BoatLandingCell(world,cx,cz);
                if (coast) return cz*world.Size+cx;
            }
            return -1;
        }

        private void ChooseDriftCourse(SimBoat boat,int cx,int cz)
        {
            int shore=FindDriftShore(cx,cz,boat.IsBalloon);
            // The balloon can reach its coastal tile before the centre. On its
            // next search there it tries a short random course until moored.
            if (shore>=0 && (!boat.IsBalloon || shore!=cz*world.Size+cx))
            {
                bool arrived=shore==cz*world.Size+cx;
                boat.DriftX=arrived ? boat.X : shore%world.Size;
                boat.DriftZ=arrived ? boat.Z : shore/world.Size;
                boat.DriftNextSearch=TickNumber+65;
            }
            else
            {
                var offset=LandBridgeFlight.OffsetAtAngle(combatRandom.Next(2048),4096);
                boat.DriftX=GridRoutes.Wrap(boat.X+offset.x/512f,world.Size);
                boat.DriftZ=GridRoutes.Wrap(boat.Z+offset.z/512f,world.Size);
                boat.DriftNextSearch=TickNumber+33;
            }
        }

        private void NudgeMooredBalloon(SimBoat boat,int x,int z)
        {
            int dx=(int)Math.Round(GridRoutes.Delta(boat.X,x,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(boat.Z,z,world.Size)*512);
            if (dx*dx+dz*dz<=144)
            {
                boat.X=x;
                boat.Z=z;
                return;
            }
            var step=LandBridgeFlight.OffsetInDirection(dx,dz,12);
            boat.X=GridRoutes.Wrap(boat.X+step.x/512f,world.Size);
            boat.Z=GridRoutes.Wrap(boat.Z+step.z/512f,world.Size);
        }

        private bool AdvanceDriftingBoat(SimBoat boat)
        {
            if(boat.Pickup is {} boarder)
            {
                // An island cut in two must not leave an unreachable boat
                // reserved for a stranded walker indefinitely.
                if(boarder.BoardingBoat==boat && boarder.IsAlive && (TickNumber&31)==0 &&
                    !CanReachCell(boarder,boarder.BoardX,boarder.BoardZ))
                {
                    boarder.BoardingBoat=null;
                    boarder.Stop();
                }
                if(!boat.Stranded && !boat.IsThrown && boat.Passengers.Count==0 &&
                    boarder.IsAlive && boarder.BoardingBoat==boat && !boarder.IsDrowning)
                {
                    boat.DriftSince=-1;
                    if(boat.Route!=null)AdvanceVoyage(boat);
                    if(boat.IsBalloon)UpdateBalloonHeight(boat);
                    return true;
                }
                boat.Pickup=null;
                if(boat.Passengers.Count==0){boat.Route=null;boat.Speed=0;}
            }
            if (boat.Stranded || boat.IsThrown || boat.Passengers.Count>0)
            {
                boat.DriftSince=-1;
                return false;
            }
            int x=GridRoutes.Nearest(boat.X,world.Size),z=GridRoutes.Nearest(boat.Z,world.Size);
            if (boat.DriftSince<0)
            {
                bool open=TerrainSurface.OpenSeaCell(world,x,z);
                if (boat.IsBalloon && TickNumber>boat.LaunchTurn && (TickNumber-boat.BalloonDriftTurn)%32==0)
                {
                    if (!open) NudgeMooredBalloon(boat,x,z);
                    else if (boat.BalloonDriftTurn>0 && TickNumber<=boat.BalloonDriftTurn)
                    {
                        int shore=FindDriftShore(x,z,balloon:true);
                        if (shore>=0) NudgeMooredBalloon(boat,shore%world.Size,shore/world.Size);
                    }
                }
                if (!open || boat.IsBalloon && TickNumber<boat.BalloonDriftTurn) return false;
                boat.DriftSince=TickNumber;
                boat.DriftNextSearch=TickNumber+1;
                boat.Route=null;
                boat.Landing.Clear();
                return false;
            }
            // Two turns separate navigation legs. A newly abandoned boat loses
            // one point on each of those first two turns before drifting restores it.
            if (TickNumber==boat.DriftNextSearch-1) return true;
            if (TickNumber==boat.DriftNextSearch)
            {
                ChooseDriftCourse(boat,x,z);
                return TickNumber>boat.DriftSince+1;
            }
            int dx=(int)Math.Round(GridRoutes.Delta(boat.X,boat.DriftX,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(boat.Z,boat.DriftZ,world.Size)*512);
            var step=LandBridgeFlight.OffsetInDirection(dx,dz,8);
            boat.X=GridRoutes.Wrap(boat.X+step.x/512f,world.Size);
            boat.Z=GridRoutes.Wrap(boat.Z+step.z/512f,world.Size);
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if (length>0) { boat.FacingX=dx/length;boat.FacingZ=dz/length; }
            int ax=Math.Abs(dx),az=Math.Abs(dz);
            bool close=boat.IsBalloon ? Math.Max(ax,az)<88 : Math.Max(ax,az)+Math.Min(ax,az)/2<128;
            if (close)
            {
                boat.DriftSince=-1;
                return false;
            }
            boat.Life=5000;
            return true;
        }
    }
}
