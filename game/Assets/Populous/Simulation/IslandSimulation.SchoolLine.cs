using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    // A queue is a route starting just to the side of the door. Ranks are
    // distances along it, so advancing never swaps two sides of the building.
    internal sealed class SchoolLine
    {
        private readonly List<(int x,int z)> path=new();
        private uint plots,ground;
        private bool deadEnd;
        private const float Spacing=.405f;
        private const int Samples=40;
        private int cursor;
        private readonly List<(float x,float z,int viaX,int viaZ)> places=new();

        internal bool Place(IPlayfield world,TrainingHut hut,int rank,out float x,out float z,
            out float faceX,out float faceZ,out int viaX,out int viaZ)
        {
            uint revision=(world as ICellNavigation)?.FootingRevision ?? 0;
            int size=world.Size;
            if (path.Count==0 || plots!=world.Buildings.Revision || ground!=revision)
            {
                plots=world.Buildings.Revision;
                ground=revision;
                path.Clear();
                int a=hut.ApproachX,b=hut.ApproachZ;
                // The little pavilion's off-centre plan can leave an extra
                // square between its approach and the near side of the door.
                if(hut.PlanModel==6)
                {
                    var (dx,dz)=TrainingHut.Facing(hut.Orientation,true);
                    int u=GridRoutes.Wrap(a-dx,size),v=GridRoutes.Wrap(b-dz,size);
                    if(GridRoutes.CanTraverse(world,a,b,u,v) && GridRoutes.CanTraverse(world,u,v,a,b))
                        (a,b)=(u,v);
                }
                path.Add((a,b));
                places.Clear();
                var door=BesideWall(hut,GridRoutes.Delta(hut.X,a,size),GridRoutes.Delta(hut.Z,b,size),true);
                places.Add((door.x,door.z,a,b));
                cursor=0;
                deadEnd=false;
            }
            // The walking route stays on dry, two-way cells. Sample the actual
            // wall inside that route only when a new rank is needed. Spacing
            // is measured shoulder to shoulder, including around corners.
            x=z=faceX=faceZ=viaX=viaZ=0;
            while(places.Count<=rank)
            {
                int leg=cursor/Samples;
                if(path.Count<=leg+1 && (deadEnd || !Extend(world,hut)))
                {
                    deadEnd=true;
                    return false;
                }
                float t=(++cursor-leg*Samples)/(float)Samples;
                var a=path[leg];var b=path[leg+1];
                float u=GridRoutes.Delta(hut.X,a.x,size)+t*GridRoutes.Delta(a.x,b.x,size);
                float v=GridRoutes.Delta(hut.Z,a.z,size)+t*GridRoutes.Delta(a.z,b.z,size);
                var p=BesideWall(hut,u,v,false);
                var last=places[places.Count-1];
                float dx=p.x-last.x,dz=p.z-last.z;
                float gap=places.Count==1?.56f:Spacing;
                if(dx*dx+dz*dz<gap*gap)continue;
                // An inset on the corner of a reserved plot is fine for
                // this school. Never borrow a neighbour's plot or the sea.
                int px=GridRoutes.Nearest(hut.X+p.x,size),pz=GridRoutes.Nearest(hut.Z+p.z,size);
                if(GridRoutes.WalkHeight(world,px,pz)<=world.WaterHeight+1 ||
                    world.Buildings.Contains(px,pz) && !hut.OccupiesPlot(px,pz,size))continue;
                var via=t<.5f?a:b;
                places.Add((p.x,p.z,via.x,via.z));
            }
            var target=places[rank];
            var ahead=places[rank-1];
            x=GridRoutes.Wrap(hut.X+target.x,size);
            z=GridRoutes.Wrap(hut.Z+target.z,size);
            faceX=GridRoutes.Wrap(hut.X+ahead.x,size);
            faceZ=GridRoutes.Wrap(hut.Z+ahead.z,size);
            viaX=target.viaX;
            viaZ=target.viaZ;
            return true;
        }

        // Stand just beyond the walls and posts of the four IslandCraft
        // schools. Only the innermost circuit follows the architecture.
        private static (float x,float z) BesideWall(TrainingHut hut,float x,float z,bool door)
        {
            int model=hut.PlanModel;
            if(!SchoolDoorways.Has(model))return (x,z);
            var (fx,fz)=TrainingHut.Facing(hut.Orientation,true);
            float cx=model==6?.5f:0,cz=cx;
            float side=-(x-cx)*fz+(z-cz)*fx,front=(x-cx)*fx+(z-cz)*fz;
            float centre=model==8?.375f:0;
            float depth=model==5?.415f:model==8?.5f:0;
            float u=side-centre,v=front-depth;
            if(door)u=model==7?-.19f:0;
            if(model==8)
            {
                // The Fire Warrior courtyard has a rectangular palisade
                // with chamfered corners and two braziers at the gate.
                if(Math.Abs(u) > 2.625f || Math.Abs(v)>2.5f)return (x,z);
                u=Math.Clamp(u,-2.06f,2.06f);
                v=Math.Clamp(v,-1.94f,1.99f);
                float bevel=Math.Max(0,(Math.Abs(u)+Math.Abs(v)-3.55f)*.5f);
                u-=Math.Sign(u)*bevel;
                v-=Math.Sign(v)*bevel;
            }
            else
            {
                float half=model==6?1.5f:2;
                if(Math.Abs(u)>half || Math.Abs(v)>(model==5?2.585f:half))return (x,z);
                float radius=model==5?1.96f:model==6?1.25f:1.61f;
                float scale=radius/(float)Math.Sqrt(u*u+v*v);
                u*=scale;v*=scale;
                // Leave room for the Temple's west storeroom.
                if(model==5 && u<0)
                    u-=.63f*Math.Clamp((1.22f-Math.Abs(v-.06f))/.60f,0,1);
            }
            side=u+centre;front=v+depth;
            return (cx-side*fz+front*fx,cz+side*fx+front*fz);
        }

        private bool Extend(IPlayfield world,TrainingHut hut)
        {
            int size=world.Size;
            var (x,z)=path[path.Count-1];
            var (dx,dz)=TrainingHut.Facing(hut.Orientation,hut.PlanModel!=0);
            if(path.Count>1)
            {
                var last=path[path.Count-2];
                dx=(int)GridRoutes.Delta(last.x,x,size);
                dz=(int)GridRoutes.Delta(last.z,z,size);
            }
            // Stay on the first navigable ring around the actual footprint.
            // At the door, start opposite the side used by departing graduates.
            // Follow the wall around the back, spilling onto outer rings only
            // after a full circuit or an obstruction such as another building.
            int best=int.MaxValue;
            (int x,int z) choice=default;
            var box=hut.Ground;
            if(path.Count==1){Consider(dz,-dx,0);Consider(-dz,dx,1);Consider(dx,dz,2);Consider(-dx,-dz,3);}
            else {Consider(dx,dz,0);Consider(dz,-dx,1);Consider(-dz,dx,2);}
            if(best==int.MaxValue)return false;
            path.Add(choice);
            return true;

            void Consider(int sx,int sz,int preference)
            {
                int a=GridRoutes.Wrap(x+sx,size),b=GridRoutes.Wrap(z+sz,size);
                if(world.Buildings.Contains(a,b) || path.Contains((a,b)) ||
                    !GridRoutes.CanTraverse(world,x,z,a,b) || !GridRoutes.CanTraverse(world,a,b,x,z))return;
                int ux=(int)GridRoutes.Delta(hut.X,a,size)-box.left,uz=(int)GridRoutes.Delta(hut.Z,b,size)-box.top;
                int ring=Math.Max(Math.Max(-ux,ux-box.width+2),Math.Max(-uz,uz-box.depth+2));
                if(ring<1)return;
                int score=8*ring+preference;
                if(path.Count==1 && preference==0)score=0;
                if(score<best){best=score;choice=(a,b);}
            }
        }
    }

    public sealed partial class IslandSimulation
    {
        private void WaitOutsideSchool(TrainingHut hut,SimUnit unit,int rank,SimUnit preceding)
        {
            unit.AtSchoolFront=false;
            hut.WaitingLine??=new SchoolLine();
            if (!hut.WaitingLine.Place(world,hut,rank,out float x,out float z,out float aheadX,out float aheadZ,
                out int tx,out int tz))
            {
                // A fully enclosed approach has no more legal waiting places.
                // Keep the tail at rest until a rank opens up.
                if (unit.HasDestination) unit.Stop();
                unit.DoorStep=false;
                return;
            }
            int size=world.Size;
            int px=GridRoutes.Nearest(unit.X,size),pz=GridRoutes.Nearest(unit.Z,size);
            // A round wall sits inside a square reservation. Approach via
            // the outside lane, then take the last short step up to the wall.
            // Ranks shifting one place can stay on the curve.
            float gap=CellDistance(unit.X,unit.Z,x,z);
            if((px!=tx || pz!=tz) && gap>.6f*.6f && (!unit.DoorStep || gap>1.7f*1.7f))
            {
                unit.DoorStep=false;
                SetMoveGoal(unit,tx,tz);
                return;
            }
            if (unit.HasDestination) unit.Stop();
            float dx=GridRoutes.Delta(unit.X,x,size),dz=GridRoutes.Delta(unit.Z,z,size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            // Let the next person start once the preceding pupil has
            // vacated the spot. A long line ripples forward from the door.
            if (preceding!=null && distance>.32f && distance<.56f &&
                CellDistance(preceding.X,preceding.Z,x,z)<.28f*.28f)
            {
                unit.DoorStep=false;
                Face(unit,preceding.X,preceding.Z);
                return;
            }
            unit.DoorStep=distance>.001f;
            if (!unit.DoorStep)
            {
                unit.AtSchoolFront=rank==1 && SchoolDoorways.Has(hut.PlanModel);
                Face(unit,aheadX,aheadZ);
                return;
            }
            unit.FacingX=dx/distance;
            unit.FacingZ=dz/distance;
            float stride=Math.Min(.085f,distance);
            unit.X=GridRoutes.Wrap(unit.X+stride*unit.FacingX,size);
            unit.Z=GridRoutes.Wrap(unit.Z+stride*unit.FacingZ,size);
        }
    }
}
