using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            private readonly List<(float x,float z)> gathering=new();
            private int lookAgain;

            // Work in coordinates relative to the Shaman. The two ends of
            // the wrapped map can be inside a single conversion circle.
            private (float x,float z,int count) GatherPoint(float reach)
            {
                const float radius=WildConversion.Radius;
                int size=design.Size;
                gathering.Clear();
                foreach(var person in sim.wildmen)
                {
                    if(!person.IsWild || person.Body.IsDrowning || person.Body.IsAirborne)continue;
                    float x=GridRoutes.Delta(leader.X,person.X,size),z=GridRoutes.Delta(leader.Z,person.Z,size);
                    if(x*x+z*z>(reach+radius+1)*(reach+radius+1))continue;
                    // A cast that is still recruiting can catch another
                    // arrival. Avoid paying twice for the same group.
                    bool covered=false;
                    foreach(var cast in sim.conversions)
                    {
                        if(cast.Owner!=seat || sim.WildDistance(cast.X,cast.Z,person)>radius*radius)continue;
                        covered=true;
                        break;
                    }
                    if(covered)continue;
                    if(skill==2)
                    {
                        // Only the motion already visible to the player.
                        x+=GridRoutes.Delta(person.PreviousX,person.X,size)*10;
                        z+=GridRoutes.Delta(person.PreviousZ,person.Z,size)*10;
                    }
                    gathering.Add((x,z));
                }
                int most=0;
                float px=0,pz=0,best=0;
                void Score(float x,float z)
                {
                    float d=x*x+z*z;
                    if(d>reach*reach)
                    {
                        float scale=reach/(float)Math.Sqrt(d);
                        x*=scale;z*=scale;
                    }
                    int count=0;
                    float spread=0;
                    foreach(var p in gathering)
                    {
                        float dx=p.x-x,dz=p.z-z,r2=dx*dx+dz*dz;
                        if(r2>radius*radius)continue;
                        count++;
                        spread+=r2;
                    }
                    // Prefer the centre of a compact group to a grazing hit.
                    float score=spread+d*.018f;
                    if(count<most || count==most && score>=best)return;
                    px=x;pz=z;most=count;best=score;
                }
                for(int i=0;i<gathering.Count;i++)
                {
                    var a=gathering[i];
                    Score(a.x,a.z);
                    if(skill<2)continue;
                    for(int j=0;j<i;j++)
                    {
                        var b=gathering[j];
                        float dx=a.x-b.x,dz=a.z-b.z;
                        if(dx*dx+dz*dz<=4*radius*radius)Score((a.x+b.x)*.5f,(a.z+b.z)*.5f);
                    }
                }
                return (GridRoutes.Wrap(leader.X+px,size),GridRoutes.Wrap(leader.Z+pz,size),most);
            }

            private bool RecruitGroup()
            {
                if(turn<lookAgain)return false;
                var point=GatherPoint(sim.ConvertRange-.02f);
                if(point.count>0)return Attempt(17,point.x,point.z);
                lookAgain=turn+36;
                return false;
            }

            private bool ScoutForRecruits()
            {
                if(skill<2 || leader.InGuardTower || turn>3600 && townBraves>=10)return false;
                float range=sim.ConvertRange;
                var point=GatherPoint(range+7);
                if(point.count<2 || sim.CellDistance(leader.X,leader.Z,point.x,point.z)<=range*range)return false;
                float dx=GridRoutes.Delta(home.x,point.x,design.Size),dz=GridRoutes.Delta(home.z,point.z,design.Size);
                float distance=(float)Math.Sqrt(dx*dx+dz*dz);
                if(distance<range+1)return false;
                float approach=Math.Min(9,distance-range+2)/distance;
                int x=GridRoutes.Nearest(home.x+dx*approach,design.Size);
                int z=GridRoutes.Nearest(home.z+dz*approach,design.Size);
                return sim.CellDistance(leader.X,leader.Z,x,z)>1 && sim.CanReachCell(leader,x,z) &&
                    sim.OrderMove(leader,x,z);
            }
        }
    }
}
