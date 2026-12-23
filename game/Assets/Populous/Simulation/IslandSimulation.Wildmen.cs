using System;

namespace PopulousRemake
{
    internal enum WildActivity { Spawn, Rest, Roam, SeekTree, Eat, SeekWater, Drink, Watch }

    public sealed partial class IslandSimulation
    {
        private void Wander(WildPerson p)
        {
            if (p.Activity==WildActivity.Spawn)
            {
                p.Activity=WildActivity.Rest;
                StepWild(p,p.Speed);
                return;
            }
            if (p.Activity==WildActivity.Rest || p.Activity==WildActivity.Roam)
            {
                if (((TickNumber+p.FrameOffset)&3)==0)
                {
                    p.Hunger=Math.Max(0,p.Hunger-1);
                    p.Thirst=Math.Max(0,p.Thirst-1);
                }
                if (TickNumber>=p.ObserveAgain && ((TickNumber+p.FrameOffset)&31)==0 && TryWildWatch(p))
                    return;
                if (TickNumber>=p.NextChoice && (p.Hunger==0 || p.Thirst==0))
                {
                    p.NextChoice=TickNumber+16;
                    if (p.Hunger==0 ? TryWildTree(p) : TryWildShore(p)) return;
                }
            }
            if (TickNumber>=p.ChangesAt)
            {
                if (p.Activity==WildActivity.Rest || p.Activity==WildActivity.Eat ||
                    p.Activity==WildActivity.Drink || p.Activity==WildActivity.Watch)
                    BeginWildRoam(p);
                else
                    RestWild(p,wildRandom.Next(35,101));
                return;
            }
            if (p.Activity==WildActivity.Drink && TickNumber>=p.NextSip)
            {
                p.Draw=p.Draw==32 ? 24 : 32;
                p.PoseTurn=TickNumber;
                p.NextSip=TickNumber+wildRandom.Next(8,20);
            }
            if (p.Route!=null) WalkWildRoute(p);
        }

        private void RestWild(WildPerson p,int turns)
        {
            p.Activity=WildActivity.Rest;
            p.Draw=8;
            p.Route=null;
            p.Tree=null;
            p.ChangesAt=TickNumber+turns;
            p.PoseTurn=TickNumber;
        }

        private bool TryWildWatch(WildPerson p)
        {
            // The original TargetIdx usually points to another Wildman. A nearby
            // tribesperson can also draw their attention.
            float best=2.25f,faceX=p.X,faceZ=p.Z;
            bool found=false;
            void Consider(float x,float z)
            {
                float distance=CellDistance(p.X,p.Z,x,z);
                if (distance<=0 || distance>=best) return;
                found=true;
                best=distance;faceX=x;faceZ=z;
            }
            foreach (var other in wildmen)
                if (other!=p && other.IsWild) Consider(other.X,other.Z);
            void ConsiderUnit(SimUnit unit)
            {
                if (unit.IsAlive && !unit.IsInsideHut && !unit.IsAirborne) Consider(unit.X,unit.Z);
            }
            ConsiderUnit(Shaman);
            foreach (var unit in braves) ConsiderUnit(unit);
            foreach (var unit in enemies) ConsiderUnit(unit);
            p.ObserveAgain=TickNumber+wildRandom.Next(120,300);
            if (!found) return false;
            RestWild(p,wildRandom.Next(90,195));
            p.Activity=WildActivity.Watch;
            FaceWild(p,faceX,faceZ);
            return true;
        }

        private void BeginWildRoam(WildPerson p)
        {
            int x=GridRoutes.Nearest(p.X,world.Size),z=GridRoutes.Nearest(p.Z,world.Size);
            for (int i=0;i<3;i++)
            {
                int dx=wildRandom.Next(-5,6),dz=wildRandom.Next(-5,6);
                if ((dx!=0 || dz!=0) && SetWildRoute(p,WildActivity.Roam,x+dx,z+dz,0,0)) return;
            }
            RestWild(p,16);
        }

        private bool TryWildTree(WildPerson p)
        {
            WoodSource tree=null;
            float best=144;
            foreach (var source in woodSources)
            {
                if (source.IsLoose || source.Wood<100) continue;
                float distance=CellDistance(p.X,p.Z,source.X,source.Z);
                if (distance<best) {tree=source;best=distance;}
            }
            if (tree==null) return false;
            double angle=wildRandom.NextDouble()*2*Math.PI;
            if (!SetWildRoute(p,WildActivity.SeekTree,tree.X,tree.Z,
                .22f*(float)Math.Cos(angle),.22f*(float)Math.Sin(angle))) return false;
            p.Tree=tree;
            return true;
        }

        private bool TryWildShore(WildPerson p)
        {
            // Sample a direction from dry ground. Native drink searches often fail
            // after one turn even when another bank of the island lies nearby.
            int cx=GridRoutes.Nearest(p.X,world.Size),cz=GridRoutes.Nearest(p.Z,world.Size);
            int side=wildRandom.Next(8);
            int dx=side==0 || side==4 ? 0 : side<4 ? 1 : -1;
            int dz=side==2 || side==6 ? 0 : side<2 || side>6 ? 1 : -1;
            for (int i=1;i<=10;i++)
            {
                int x=GridRoutes.Wrap(cx+dx*i,world.Size),z=GridRoutes.Wrap(cz+dz*i,world.Size);
                if (world.GetHeight(x,z)>world.WaterHeight+1) continue;
                float edge=dx!=0 && dz!=0 ? .35f : .49f;
                return SetWildRoute(p,WildActivity.SeekWater,x-dx,z-dz,dx*edge,dz*edge);
            }
            return false;
        }

        private bool SetWildRoute(WildPerson p,WildActivity activity,int x,int z,float offsetX,float offsetZ)
        {
            int size=world.Size;
            x=GridRoutes.Wrap(x,size);z=GridRoutes.Wrap(z,size);
            int startX=GridRoutes.Nearest(p.X,size),startZ=GridRoutes.Nearest(p.Z,size);
            if (GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight+1 || world.Buildings.Contains(x,z)) return false;
            var route=GridRoutes.Find(world,startX,startZ,x,z,128);
            if (route==null) return false;
            p.Route=route;
            p.NextCell=1;
            p.DestinationX=GridRoutes.Wrap(x+offsetX,size);
            p.DestinationZ=GridRoutes.Wrap(z+offsetZ,size);
            p.Activity=activity;
            p.Draw=0;
            p.Tree=null;
            p.PoseTurn=TickNumber;
            p.ChangesAt=TickNumber+(activity==WildActivity.Roam ? 64 : 128);
            return true;
        }

        private float FaceWild(WildPerson p,float x,float z)
        {
            float dx=GridRoutes.Delta(p.X,x,world.Size),dz=GridRoutes.Delta(p.Z,z,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance>.001f) {p.FacingX=dx/distance;p.FacingZ=dz/distance;}
            return distance;
        }

        private bool StepWild(WildPerson p,float step)
        {
            int size=world.Size;
            float x=GridRoutes.Wrap(p.X+p.FacingX*step,size),z=GridRoutes.Wrap(p.Z+p.FacingZ*step,size);
            if (!GridRoutes.CanTraverse(world,GridRoutes.Nearest(p.X,size),GridRoutes.Nearest(p.Z,size),
                GridRoutes.Nearest(x,size),GridRoutes.Nearest(z,size))) return false;
            p.X=x;p.Z=z;
            return true;
        }

        private void WalkWildRoute(WildPerson p)
        {
            int size=world.Size;
            bool last=p.NextCell>=p.Route.Count-1;
            int cell=p.Route[Math.Min(p.NextCell,p.Route.Count-1)];
            float x=last ? p.DestinationX : cell%size,z=last ? p.DestinationZ : cell/size;
            float distance=FaceWild(p,x,z);
            float step=Math.Min(distance,p.Speed);
            if (!StepWild(p,step))
            {
                RestWild(p,16);
                return;
            }
            if (distance>p.Speed) return;
            if (!last) {p.NextCell++;return;}
            var activity=p.Activity;
            var tree=p.Tree;
            RestWild(p,wildRandom.Next(49,101));
            if (activity==WildActivity.SeekTree && tree!=null && tree.Wood>=100)
            {
                FaceWild(p,tree.X,tree.Z);
                p.Activity=WildActivity.Eat;p.Draw=16;
                p.Hunger=wildRandom.Next(32,64);
            }
            else if (activity==WildActivity.SeekWater)
            {
                p.Activity=WildActivity.Drink;p.Draw=32;
                p.NextSip=TickNumber+25;
                p.Thirst=wildRandom.Next(29,58);
            }
        }
    }
}
