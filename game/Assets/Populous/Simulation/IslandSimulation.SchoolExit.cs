using System;

namespace PopulousRemake
{
    internal static class SchoolDoorways
    {
        // get_building_centre_coord and get_building_entrance_coord, 512 units per cell.
        // Some doorways are off-axis and do not rotate symmetrically in the original.
        internal static readonly (int x,int z,int doorX,int doorZ)[,] Offsets =
        {
            { (0,-192,0,-1408), (-256,0,-1408,0), (0,256,0,1472), (192,0,1472,0) },
            { (256,256,256,-320), (256,256,-384,256), (256,320,256,896), (256,256,896,256) },
            { (0,640,-128,-832), (640,0,-832,192), (0,-576,128,896), (-576,0,896,-64) },
            { (192,-256,192,-1408), (-256,-256,-1344,-128), (-128,256,-128,1408), (256,192,1408,192) }
        };

        internal static bool Has(int model) => model >= 5 && model <= 8;

        internal static (int x,int z) Approach(int model,int orientation)
        {
            var direction=TrainingHut.Facing(orientation,true);
            int distance=model==5 || model==8 ? 3 : 2;
            return (direction.x*distance,direction.z*distance);
        }
    }

    public sealed partial class IslandSimulation
    {
        private void BeginSchoolExit(SimUnit graduate,DwellingSite site)
        {
            var hut=site.Construction;
            var outward=TrainingHut.Facing(hut.Orientation,true);
            int x=GridRoutes.Nearest(hut.SchoolOuterX-outward.z,world.Size);
            int z=GridRoutes.Nearest(hut.SchoolOuterZ+outward.x,world.Size);
            if (TryResolveRallyCell(x,z,out var stand))
            {
                SetMoveGoal(graduate,stand.x,stand.z);
                graduate.ArrivalCell=stand.z*world.Size+stand.x;
            }
            hut.LeavingPupil=graduate;
            graduate.DepartingSchool=hut;
            graduate.SchoolExitStart=TickNumber;
            graduate.SchoolExitWalking=false;
            graduate.FacingX=-outward.x;
            graduate.FacingZ=-outward.z;
        }
    }

    public sealed partial class SimUnit
    {
        internal TrainingHut DepartingSchool;
        internal int SchoolExitStart;
        internal bool SchoolExitWalking;

        // The graduate first turns towards the outside waiting point in 45-degree steps,
        // then walks through the actual door. A new move/rally replaces the final goal.
        private void AdvanceSchoolExit(IPlayfield world,int turn)
        {
            var hut=DepartingSchool;
            int age=turn-SchoolExitStart;
            if (age<=0) return;
            float dx=GridRoutes.Delta(X,hut.SchoolOuterX,world.Size);
            float dz=GridRoutes.Delta(Z,hut.SchoolOuterZ,world.Size);
            SchoolExitWalking=true;
            bool keepHeading=false;
            if (age<=5)
            {
                var outward=TrainingHut.Facing(hut.Orientation,true);
                // The path planner rounds the outside waiting point to a cell before the turn.
                int stageX=GridRoutes.Nearest(hut.SchoolOuterX-outward.z,world.Size);
                int stageZ=GridRoutes.Nearest(hut.SchoolOuterZ+outward.x,world.Size);
                double angle=Math.Atan2(GridRoutes.Delta(hut.ExitX,stageX,world.Size),
                                       GridRoutes.Delta(hut.ExitZ,stageZ,world.Size));
                double start=hut.Orientation*Math.PI/2;
                double delta=(angle-start+Math.PI*2)%(Math.PI*2);
                int pivot=(int)Math.Ceiling(delta/(Math.PI/4)-1e-7);
                if (age<=pivot+1)
                {
                    double heading=start+Math.Min(delta,age*Math.PI/4);
                    FacingX=(float)Math.Sin(heading);
                    FacingZ=(float)Math.Cos(heading);
                    if (age<=pivot) return;
                    keepHeading=true;
                }
            }
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance>.0001f)
            {
                if (!keepHeading) { FacingX=dx/distance; FacingZ=dz/distance; }
                float stride=WalkingStep(world,Role)*(Role==UnitRole.Spy ? 1f : .85f);
                if (distance>stride)
                {
                    X=GridRoutes.Wrap(X+dx/distance*stride,world.Size);
                    Z=GridRoutes.Wrap(Z+dz/distance*stride,world.Size);
                    return;
                }
            }
            X=hut.SchoolOuterX;
            Z=hut.SchoolOuterZ;
            hut.LeavingPupil=null;
            DepartingSchool=null;
            SchoolExitWalking=false;
            if (HasDestination) Plan(world,turn);
        }
    }
}
