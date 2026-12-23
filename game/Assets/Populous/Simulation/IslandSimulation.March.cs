using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // A local player's marching order is translated into ordinary recorded
        // destinations before it reaches the simulation. Replays, computer
        // tribes, passengers and the network crossing retain their own rules.
        internal (int x,int z)[] MarchGoals(IReadOnlyList<SimUnit> group,int x,int z,bool follow)
        {
            int n=group.Count;
            if(n<2 || !IsFourTribeMatch || !TryResolveRallyCell(x,z,out var goal))return null;
            foreach(var p in group)
                if(p==null || p.Boat!=null || p.ManualTimber && p.WoodCarrying>0)return null;

            int size=world.Size;
            int origin=goal.z*size+goal.x;
            bool Marsh(int px,int pz)
            {
                foreach(var pool in hazards)
                {
                    if(pool.Cast.Model!=11 || pool.Finished || pool.RemovalOrdered)continue;
                    if(Math.Abs(GridRoutes.Delta(GridRoutes.Nearest(pool.X,size),px,size))<=1 &&
                       Math.Abs(GridRoutes.Delta(GridRoutes.Nearest(pool.Z,size),pz,size))<=1)return true;
                }
                return false;
            }
            // Honour a deliberate order into a pool. Never send the outside
            // ranks into an adjacent pool simply because the centre is dry.
            if(Marsh(goal.x,goal.z) || world.Buildings.Contains(goal.x,goal.z))return null;

            int reach=(int)Math.Ceiling(Math.Sqrt(n*.56));
            var sites=new List<(int cell,int radius,int order)>(n*2){(origin,0,0)};
            var touched=new HashSet<int>{origin};
            for(int read=0;read<sites.Count;read++)
            {
                int cell=sites[read].cell, cx=cell%size,cz=cell/size;
                foreach(var step in GroupMoveSteps)
                {
                    int nx=GridRoutes.Wrap(cx+step.x,size),nz=GridRoutes.Wrap(cz+step.z,size);
                    int other=nz*size+nx;
                    if(touched.Contains(other))continue;
                    int dx=(int)GridRoutes.Delta(goal.x,nx,size),dz=(int)GridRoutes.Delta(goal.z,nz,size);
                    if(Math.Max(Math.Abs(dx),Math.Abs(dz))>reach ||
                        !GridRoutes.CanTraverse(world,cx,cz,nx,nz) || !GridRoutes.CanTraverse(world,nx,nz,cx,cz) ||
                        Marsh(nx,nz))continue;
                    int rank=dx*dx+dz*dz;
                    // Take opposite points of a ring in pairs, so a group with
                    // fewer than nine members doesn't bunch up to one side.
                    bool opposite=dx<0 || dx==0 && dz<0;
                    int axis=opposite?-dz:dz;
                    int order=(axis+reach)*2+(opposite?1:0);
                    sites.Add((other,rank,order));
                    touched.Add(other);
                }
            }
            if(sites.Count<2)return null;
            sites.Sort((a,b)=>a.radius!=b.radius?a.radius-b.radius:a.order!=b.order?a.order-b.order:a.cell-b.cell);

            var spots=new (int x,int z)[n];
            var starts=new (float x,float z)[n];
            int captain=0;
            for(int i=0;i<n;i++)
            {
                // A narrow ridge may only have room for a few stations. Fill
                // a second rank there rather than spill onto disconnected land.
                int cell=sites[i%sites.Count].cell;
                spots[i]=(cell%size,cell/size);
                var p=group[i];
                if(p==Leader)captain=i;
                float sx=p.X,sz=p.Z;
                if(follow)
                {
                    var steps=p.CommandList?.Steps;
                    if(steps!=null && steps.Length>0 && steps[steps.Length-1].Action==FollowerAction.Walk)
                    {
                        sx=steps[steps.Length-1].X;sz=steps[steps.Length-1].Z;
                    }
                    else if(p.WalkingToPlayerDestination){sx=p.GoalX;sz=p.GoalZ;}
                }
                starts[i]=(GridRoutes.Delta(goal.x,sx,size),GridRoutes.Delta(goal.z,sz,size));
            }
            (spots[0],spots[captain])=(spots[captain],spots[0]);

            // Keep the Shaman (or lead follower) on the click. For everyone
            // else, exchanging two crossed paths reduces summed squared travel
            // exactly when these direction vectors have a negative dot product.
            // Bound the passes so a very large selection has a fixed cost.
            int passes=Math.Min(8,n);
            for(int pass=0;pass<passes;pass++)
            {
                bool improved=false;
                for(int i=0;i<n;i++)
                {
                    if(i==captain)continue;
                    for(int j=i+1;j<n;j++)
                    {
                        if(j==captain)continue;
                        float dx=GridRoutes.Delta(spots[i].x,spots[j].x,size);
                        float dz=GridRoutes.Delta(spots[i].z,spots[j].z,size);
                        if((starts[j].x-starts[i].x)*dx+(starts[j].z-starts[i].z)*dz>=-.0001f)continue;
                        (spots[i],spots[j])=(spots[j],spots[i]);
                        improved=true;
                    }
                }
                if(!improved)break;
            }
            return spots;
        }

        internal sealed partial class PlayerOrders
        {
            internal bool OrderMarch(IReadOnlyList<SimUnit> group,int x,int z,out int ordered)
            {
                var goals=sim.MarchGoals(group,x,z,false);
                if(goals==null)return TryOrderGroupMove(group,x,z,out ordered);
                ordered=0;
                for(int i=0;i<group.Count;i++)
                    if(OrderGroundMove(group[i],goals[i].x,goals[i].z))ordered++;
                return true;
            }
        }
    }
}
