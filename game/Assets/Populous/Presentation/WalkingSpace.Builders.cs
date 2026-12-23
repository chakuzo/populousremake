using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal partial struct PassingStep
    {
        internal BuilderStep Job;
    }

    // A house order has a single delivery point, occasionally underneath the
    // floor. Give each visible worker an approach, a place at the exterior
    // and a walk around the finished wall. Never change a waypoint or a timer.
    internal struct BuilderStep
    {
        internal TrainingHut Site;
        internal DwellingSite Renewal;
        internal int Bench;
        internal Vector2 Station,Stride,Face,Previous;
        internal bool OnSite,Working,Waiting,BehindDoor;
        internal void Pose(SimUnit who,Vector2 shift,float alpha,ref Vector2 feet,ref Vector2 facing)
        {
            float t=1-alpha;
            Vector2 end=new(WorldMap.Near(who.X,feet.x),WorldMap.Near(who.Z,feet.y));
            var tangent=Vector2.ClampMagnitude(Previous-Stride,Stride.magnitude);
            feet=end+shift-Stride*t+tangent*(alpha*t*t);
            if(Face.sqrMagnitude>.0001f)facing=Face;
        }

        internal void Action(ref CharacterPose pose,ref HutWorkAction action)
        {
            if(!OnSite)return;
            bool walking=Stride.sqrMagnitude>.000324f;
            pose=walking?CharacterPose.Walk:CharacterPose.Idle;
            if(Working && !walking)action=HutWorkAction.Build;
            else if(action==HutWorkAction.Build || walking && action is HutWorkAction.Stomp or HutWorkAction.Chop)
                action=HutWorkAction.None;
        }
    }

    internal sealed partial class WalkingSpace
    {
        private readonly List<int> constructing=new();
        private readonly HashSet<TrainingHut> repairCrews=new();
        private readonly Dictionary<TrainingHut,DwellingSite> renewals=new();

        private static float Bearing(Vector2 v)=>Atan2(v.y,v.x)*Rad2Deg;
        private static Vector2 Edge(TrainingHut site,Vector2 radial)=>
            WallOutline.Rim(site.PlanModel,site.Orientation,Bearing(radial));

        private static Vector2 Pivot(TrainingHut hut)
        {
            Vector3 p=WorldScenery.PlanPivot(hut.PlanModel,hut.Orientation)+
                Quaternion.Euler(0,hut.Orientation*90f,0)*WallOutline.Origin(hut.PlanModel);
            return new Vector2(hut.X+p.x,hut.Z+p.z);
        }

        // A bystander may keep watching from a point which becomes the new
        // hearth. Step back before the timbers go up, leaving the inner
        // lane to the crew. Use the built outline when the crew disperses.
        private readonly List<(TrainingHut site,Vector2 centre)> plots=new();
        private readonly List<(Vector2 foot,Vector2 stride)> workers=new();
        internal Vector2 KeepClear(Vector2 at,Vector2 here)
        {
            Vector2 p=at;
            foreach(var (site,centre) in plots)
            {
                float x=WorldMap.Near(p.x,centre.x)-centre.x;
                if(Abs(x)>3)continue;
                float y=WorldMap.Near(p.y,centre.y)-centre.y;
                if(Abs(y)>3)continue;
                var d=new Vector2(x,y);
                var rim=Edge(site,d);
                float room=rim.magnitude+(site.WorkerCount>0?1.06f:.051f);
                if(d.sqrMagnitude<room*room)p+=rim.normalized*room-d;
            }
            // Give a crossing carrier room as well as the occupied spot at
            // the wall. Once a path is chosen keep to the same side of it.
            foreach(var (foot,stride) in workers)
            {
                float x=WorldMap.Near(foot.x,p.x)-p.x;
                if(Abs(x)>1.5f)continue;
                float z=WorldMap.Near(foot.y,p.y)-p.y;
                if(Abs(z)>1.5f)continue;
                var toWorker=new Vector2(x,z);
                float ahead=Clamp(-Vector2.Dot(stride,toWorker)/Max(.001f,stride.sqrMagnitude),-.8f,2.03f);
                var d=-toWorker-stride*ahead;
                const float gap=.563f;
                if(d.sqrMagnitude>gap*gap)continue;
                var before=d+(here-p);
                Vector2 direction=d.normalized;
                if(before.sqrMagnitude>.014f && Vector2.Dot(before,d)<.024f)
                    direction=before.normalized;
                if(direction.sqrMagnitude<.01f)direction=Vector2.right;
                p+=direction*gap-d;
            }
            return p;
        }

        // While a spectator is taking the sidestep, a moving simulation
        // waypoint can cross the same spot. Check the interpolated bodies,
        // including between the two ticks at the ends of that stride.
        internal Vector2 PassWorkers(Vector2 position,float t)
        {
            for(int pass=0;pass<3;pass++)
            {
                bool changed=false;
                foreach(var (foot,stride) in workers)
                {
                    var p=foot-stride*(1-t);
                    float x=position.x-WorldMap.Near(p.x,position.x);
                    if(Abs(x)>.36f)continue;
                    float z=position.y-WorldMap.Near(p.y,position.y);
                    float d=x*x+z*z;
                    if(d>=.36f*.36f)continue;
                    position+=d>.00001f?new Vector2(x,z)*(.36f/Sqrt(d)-1):Vector2.right*.36f;
                    changed=true;
                }
                if(!changed)break;
            }
            if(plots.Count>0)
                foreach(var (site,centre) in plots)
                {
                    if(site.Stage<0)continue;
                    float x=WorldMap.Near(position.x,centre.x)-centre.x;
                    if(Abs(x)>3)continue;
                    float y=WorldMap.Near(position.y,centre.y)-centre.y;
                    if(Abs(y)>3)continue;
                    var d=new Vector2(x,y);
                    var edge=Edge(site,d);
                    if(d.sqrMagnitude<edge.sqrMagnitude)position+=edge-d;
                }
            return position;
        }

        private bool Clearing(TrainingHut hut)=>hut.Stage<0 && hut.FoundationReadyTurn>=0 &&
            hut.FoundationReadyTurn-stamp<=22;

        private void PlaceBuilders(WorldMap map)
        {
            workers.Clear();
            plots.Clear();
            repairCrews.Clear();
            renewals.Clear();
            var training=sim.TrainingHuts;
            for(int i=0;i<training.Count;i++)
            {
                var hut=training[i];
                if(hut.Stage>=0 || hut.WorkerCount>0)plots.Add((hut,Pivot(hut)));
            }
            var village=sim.Dwellings;
            for(int i=0;i<village.Count;i++)
            {
                var site=village[i];
                if(site.Renewing(stamp))renewals[site.Construction]=site;
                if(site.RepairDelay>0 && site.WorkerCount>0 && !site.Complete && !site.Dismantling)
                    repairCrews.Add(site.Construction);
                if(site.Stage>=0 || site.WorkerCount>0)plots.Add((site.Construction,Pivot(site.Construction)));
            }
            constructing.Clear();
            for(int i=0;i<count;i++)
            {
                ref var a=ref walkers[i];
                ref var job=ref a.View.Passing.Job;
                var p=a.Actor;
                var site=p.HutOrder;
                bool goingHome=job.Renewal!=null && job.Renewal==p.Residence && job.Renewal.Complete &&
                    stamp-job.Renewal.TrimTurn<64;
                if(p.InCombat || p.IsPanicking || p.HasAttackOrder || p.GuardedShaman!=null || p.AtBuilding || p.AttackTarget!=null || p.IsPrayingToShaman ||
                    p.WorkAction is HutWorkAction.Train or HutWorkAction.Queue || p.WorkAction==HutWorkAction.EnterHome && !goingHome)
                {
                    job=default;
                    continue;
                }
                if(goingHome)site=job.Site;
                else if(site==null || !site.Workers.Contains(p))
                {
                    // Walk off a station when an order is cancelled mid-job.
                    if(!job.OnSite || a.Start.sqrMagnitude<.0004f && (p.IsMoving || p.HasDestination ||
                        p.WorkAction!=HutWorkAction.None || job.Site.Stage<0))
                    {
                        job=default;
                        continue;
                    }
                    site=job.Site;
                }
                if(site!=job.Site)job=new BuilderStep {Site=site};
                if(!goingHome)
                {
                    if(p.HutOrder==site && site.Workers.Contains(p))renewals.TryGetValue(site,out job.Renewal);
                    else job.Renewal=null;
                    if(job.Renewal==null)job.Bench=0;
                }
                var centre=Pivot(site);
                var d=Delta(ref a,centre);
                if(d.sqrMagnitude>16 && (!job.OnSite || a.Start.sqrMagnitude<.5f))
                {
                    job=default;
                    continue;
                }
                constructing.Add(i);
                bool strike=p.WorkAction is HutWorkAction.WalkToHammer or HutWorkAction.EnterHouseToBuild or
                    HutWorkAction.Build or HutWorkAction.WalkToWall;
                bool waiting=p.WorkAction==HutWorkAction.WaitForWork && repairCrews.Contains(site);
                if((!strike && !waiting) || waiting!=job.Waiting || site.Stage<0)job.Station=default;
                job.Waiting=waiting;
                job.Working=false;
                job.BehindDoor=false;
                job.Face=default;
            }
            if(constructing.Count==0)return;
            foreach(int i in constructing)
            {
                ref var a=ref walkers[i];
                ref var job=ref a.View.Passing.Job;
                var site=job.Site;
                var centre=Pivot(site);
                var d=Delta(ref a,centre);
                var start=d+a.Start-a.Delta;
                if(job.Renewal!=null && AtHomestead(ref a,d,start))continue;
                if(Clearing(site))
                {
                    var edge=Edge(site,start)*1.051f;
                    var target=d+a.Shift;
                    if(target.sqrMagnitude<edge.sqrMagnitude)target=edge;
                    a.Shift=Vector2.MoveTowards(start,target,.143f)-d;
                }
                else if(a.Harvest || a.Leaving)
                {
                    if(site.Stage>=0)
                    {
                        var edge=Edge(site,d+a.Shift);
                        if((d+a.Shift).sqrMagnitude<edge.sqrMagnitude)a.Shift=edge-d;
                    }
                }
                else if(site.Stage>=0)
                    WorkOnWall(map,i,ref a,centre,d,start);
                else
                    a.Shift=Vector2.MoveTowards(a.Start-a.Delta,a.Shift,.195f);
            }
            SpaceCrew(map);
            foreach(int i in constructing)
            {
                ref var a=ref walkers[i];
                ref var job=ref a.View.Passing.Job;
                job.Previous=job.Stride;
                job.Stride=a.Delta+a.Shift-a.Start;
                job.OnSite=true;
                workers.Add((new Vector2(a.Actor.X,a.Actor.Z)+a.Shift,job.Stride));
                if(a.Actor.WorkAction==HutWorkAction.Chop && a.Actor.Source is {} trunk)
                    job.Face=-(Delta(ref a,new Vector2(trunk.X,trunk.Z))+a.Shift).normalized;
                else if(job.Stride.sqrMagnitude>.000324f)
                    job.Face=job.Stride.normalized;
                else if(job.Working || job.Waiting)
                    job.Face=job.Renewal!=null ? HomesteadFacing(job) : -job.Station.normalized;
            }
        }

        private Vector2 FindStation(WorldMap map,int index,TrainingHut site,Vector2 pivot,Vector2 start,float setback=0)
        {
            Vector2 choice=default;
            float bearing=Bearing(start),best=-100;
            for(int j=0;j<=72;j++)
            {
                float angle=bearing+((j&1)==0?1:-1)*5*((j+1)/2);
                var foot=WallOutline.Rim(site.PlanModel,site.Orientation,angle);
                if(setback>0)foot+=foot.normalized*setback;
                float space=setback>0?.672f:site.IsDwelling?.531f:.452f;
                float room=space*space;
                foreach(int other in constructing)
                {
                    if(index==other)continue;
                    ref var b=ref walkers[other];
                    ref var next=ref b.View.Passing.Job;
                    if(next.Site!=site)continue;
                    var spot=next.Station;
                    if(spot.sqrMagnitude<.001f)continue;
                    room=Min(room,(spot-foot).sqrMagnitude);
                }
                var at=pivot+foot;
                float score=room-.0028f*j;
                // The launch ramp is deliberately graded to one height unit
                // above the waterline. It is usable footing for the builders.
                if(map.SurfaceHeight(at.x,at.y)<(site.IsBoatyard?.002f:.026f))score-=1;
                if(setback>0)
                {
                    foreach(var (other,centre) in plots)
                    {
                        if(other==site)continue;
                        Vector2 offset=new(WorldMap.Near(at.x,centre.x)-centre.x,WorldMap.Near(at.y,centre.y)-centre.y);
                        if(offset.sqrMagnitude>9)continue;
                        if(offset.sqrMagnitude<Edge(other,offset).sqrMagnitude){score-=1;break;}
                    }
                }
                if(best>=score)continue;
                choice=foot;
                best=score;
                if(room>=space*space && score>0)break;
            }
            return choice;
        }

        private void WorkOnWall(WorldMap map,int index,ref Walker a,Vector2 centre,Vector2 d,Vector2 start)
        {
            ref var job=ref a.View.Passing.Job;
            var hut=job.Site;
            var action=a.Actor.WorkAction;
            float gap=start.magnitude-Edge(hut,start).magnitude;
            bool strike=action is HutWorkAction.Build or HutWorkAction.WalkToHammer ||
                action==HutWorkAction.EnterHouseToBuild && d.sqrMagnitude<.82f ||
                action==HutWorkAction.WalkToWall && !hut.IsDwelling && hut.Stage>0 && gap<.58f;
            var goal=d+Vector2.ClampMagnitude(a.Shift,.46f);
            if(a.Start.sqrMagnitude>.25f && gap<.36f)
                goal=d;
            if(action==HutWorkAction.None && !a.Actor.IsMoving && !a.Actor.HasDestination &&
                a.Delta.sqrMagnitude<.00001f && gap>=0)
                goal=start;
            if(job.Waiting)
            {
                // While the fire clears keep the doorway free and leave
                // each repairer a distinct place to stand.
                if(job.Station.sqrMagnitude<.001f)
                {
                    int slot=Max(0,hut.Workers.IndexOf(a.Actor));
                    var door=new Vector2(WorldMap.Near(hut.ApproachX,centre.x)-centre.x,
                        WorldMap.Near(hut.ApproachZ,centre.y)-centre.y);
                    float offset=(slot%2==0?1:-1)*(17+slot/2*22);
                    float direction=(Bearing(door)+offset)*Deg2Rad;
                    float setback=.157f+.143f*(slot%3);
                    job.Station=FindStation(map,index,hut,centre,new Vector2(Cos(direction),Sin(direction)),setback);
                }
                goal=job.Station;
            }
            else if(strike || job.Station.sqrMagnitude>.001f)
            {
                strike=true;
                if(job.Station.sqrMagnitude<.001f)
                {
                    Vector2 aim;
                    if(hut.IsDwelling && (sim.OnShores || a.Actor.Tribe==Tribe.Blue) && hut.TimberPoint is {} centrePoint)
                    {
                        // Stagger along the two sides of the house. This
                        // keeps a worker close to the delivery point as the
                        // internal task moves back and forth over the floor.
                        var point=new Vector2(WorldMap.Near(centrePoint.x,centre.x)-centre.x,
                            WorldMap.Near(centrePoint.z,centre.y)-centre.y);
                        aim=point.normalized+start.normalized*.88f;
                    }
                    else
                    {
                        // The assigned entrance may be around the corner from
                        // this worker's most recent trip to fetch timber.
                        var door=new Vector2(WorldMap.Near(hut.ApproachX,centre.x)-centre.x,
                            WorldMap.Near(hut.ApproachZ,centre.y)-centre.y);
                        int indexAtDoor=hut.Workers.IndexOf(a.Actor);
                        int rows=(hut.WorkerCount+2)/3;
                        float side=(indexAtDoor%3-1)*rows+indexAtDoor/3-(rows-1)*.5f;
                        side*=Sign(hut.ApproachX==hut.X?-door.y:door.x);
                        float radius=Max(.51f,Edge(hut,door).magnitude);
                        var bearing=Bearing(door)*Deg2Rad+side*2*Asin(.246f/radius);
                        aim=new Vector2(Cos(bearing),Sin(bearing));
                    }
                    job.Station=FindStation(map,index,hut,centre,aim);
                }
                goal=job.Station;
            }
            else if(action==HutWorkAction.LeaveBuiltHouse)
                goal=new Vector2(WorldMap.Near(hut.ExitX,centre.x)-centre.x,WorldMap.Near(hut.ExitZ,centre.y)-centre.y);
            else if(action==HutWorkAction.StepAsideAtDoor)
                goal=new Vector2(WorldMap.Near(a.Actor.WallX,centre.x)-centre.x,WorldMap.Near(a.Actor.WallZ,centre.y)-centre.y);
            else if(goal.sqrMagnitude<Edge(hut,goal).sqrMagnitude && gap<.31f)
            {
                if(action==HutWorkAction.LeaveForTimber || a.Actor.HasDestination && action!=HutWorkAction.Carry)
                {
                    var exit=new Vector2(WorldMap.Near(a.Actor.GoalX,centre.x)-centre.x,WorldMap.Near(a.Actor.GoalZ,centre.y)-centre.y);
                    goal=Edge(hut,exit)*1.09f;
                }
                else goal=Edge(hut,start);
            }

            float speed=strike?.159f:.195f;
            if(a.Actor.HutOrder!=hut && gap>.37f)
                speed+=Min(.071f,(goal-start).magnitude*.054f);
            float span=Max(start.magnitude,.35f);
            float angle=Bearing(start),turn=DeltaAngle(angle,Bearing(goal));
            if(Abs(turn)*Deg2Rad*span>speed && gap<.68f)
            {
                // A carrier passing behind someone at the wall takes the
                // outer lane, then steps in toward the frame.
                var edge=WallOutline.Rim(hut.PlanModel,hut.Orientation,angle+Sign(turn)*speed*Rad2Deg/span);
                float extra=Min(.486f,Abs(turn)*Deg2Rad*span*.65f);
                float distance=Max(edge.magnitude+extra,Abs(turn)>44?0:goal.magnitude);
                goal=edge.normalized*distance;
            }
            var next=Vector2.MoveTowards(start,goal,speed);
            var boundary=Edge(hut,next);
            if(next.sqrMagnitude<boundary.sqrMagnitude)next=boundary;
            if(strike && (next-job.Station).sqrMagnitude<.0025f)
            {
                job.Working=true;
                next=job.Station;
            }
            a.Shift=next-d;
        }

        private void SpaceCrew(WorldMap map)
        {
            for(int pass=0;pass<6;pass++)
            {
                bool changed=false;
                for(int i=0;i<constructing.Count;i++)
                {
                    ref var a=ref walkers[constructing[i]];
                    ref var job=ref a.View.Passing.Job;
                    for(int j=0;j<i;j++)
                    {
                        ref var b=ref walkers[constructing[j]];
                        ref var other=ref b.View.Passing.Job;
                        if(job.Site!=other.Site || job.BehindDoor || other.BehindDoor)continue;
                        Vector2 delta=Delta(ref a,new Vector2(b.Actor.X,b.Actor.Z));
                        var end=delta+a.Shift-b.Shift;
                        var begin=delta+a.Start-b.Start-a.Delta+b.Delta;
                        var stride=end-begin;
                        var contact=begin+stride*Clamp01(-Vector2.Dot(begin,stride)/Max(.0001f,stride.sqrMagnitude));
                        const float spacing=.379f;
                        if(contact.sqrMagnitude>spacing*spacing && end.sqrMagnitude>spacing*spacing)continue;
                        if(Vector2.Dot(begin,end)<0 || end.sqrMagnitude<.00001f)
                            end=begin.sqrMagnitude>.0001f?begin:Vector2.right;
                        bool shiftA=!job.Working,shiftB=!other.Working;
                        if(!shiftA && !shiftB)continue;
                        float room=spacing-Vector2.Dot(delta+a.Shift-b.Shift,end.normalized);
                        if(room<.0001f)continue;
                        var push=end.normalized*(room*(shiftA && shiftB?.5f:1));
                        if(shiftA)ShiftWorker(map,ref a,push);
                        if(shiftB)ShiftWorker(map,ref b,-push);
                        changed=true;
                    }
                }
                if(!changed)return;
            }
        }

        private void ShiftWorker(WorldMap map,ref Walker a,Vector2 amount)
        {
            var site=a.View.Passing.Job.Site;
            var start=a.Start-a.Delta;
            var move=Vector2.MoveTowards(start,a.Shift+amount,.222f);
            if(a.View.Passing.Job.Renewal!=null)
            {
                if(map.SurfaceHeight(a.Actor.X+move.x,a.Actor.Z+move.y)>.019f)a.Shift=move;
                return;
            }
            if(Clearing(site)){a.Shift=move;return;}
            if(site.Stage<0)
            {
                var offset=Vector2.MoveTowards(start,Vector2.ClampMagnitude(move,.79f),.222f);
                if(map.SurfaceHeight(a.Actor.X+offset.x,a.Actor.Z+offset.y)>.019f)a.Shift=offset;
                return;
            }
            var d=Delta(ref a,Pivot(site));
            var edge=Edge(site,d+move);
            a.Shift=(d+move).sqrMagnitude<edge.sqrMagnitude?edge-d:move;
        }
    }
}
