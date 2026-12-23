using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class WalkingSpace
    {
        private static Vector2 HomesteadFacing(BuilderStep job)
        {
            var front=WallEntry.Front(job.Site.Orientation);
            var side=new Vector2(-front.y,front.x);
            return (-front+side*(job.Bench==3?.58f:job.Bench==4?-.53f:0)).normalized;
        }

        // A house promotion sends the entire crew to one logical exit and
        // routes the carriers across the footprint. Keep the gate passable,
        // show the real loads and hold the other workers at the joinery.
        private bool AtHomestead(ref Walker a,Vector2 d,Vector2 start)
        {
            ref var job=ref a.View.Passing.Job;
            var house=job.Renewal;
            var hut=job.Site;
            var person=a.Actor;
            var front=WallEntry.Front(hut.Orientation);
            var right=new Vector2(-front.y,front.x);
            int slot=Max(0,hut.Workers.IndexOf(person));
            int age=stamp-house.RenewalTurn;
            if(!job.OnSite && age<=1)
            {
                // Residents were all hidden inside the dwelling last turn.
                start=front*(.574f+.265f*(slot/2))+right*((slot%2==0?-1:1)*.188f);
                a.Start=start-d+a.Delta;
            }
            var action=person.WorkAction;
            bool returning=person.Residence==house && house.Complete;
            bool carrying=person.ShowingBundle || action==HutWorkAction.Carry;
            bool fetch=action is HutWorkAction.WalkToTree or HutWorkAction.Chop or HutWorkAction.LeaveForTimber;
            bool frame=action is HutWorkAction.EnterHouseToBuild or HutWorkAction.WalkToHammer or
                HutWorkAction.Build or HutWorkAction.WalkToWall;
            int done=stamp-house.TrimTurn;
            if(returning && job.Bench!=0 && done<2+job.Bench*4)
                frame=true;
            if(fetch || carrying)job.Bench=0;
            if(frame && job.Bench==0)
            {
                int busy=0;
                foreach(int i in constructing)
                {
                    ref var other=ref walkers[i].View.Passing.Job;
                    if(other.Renewal==house)busy|=1<<other.Bench;
                }
                for(int b=1;b<=4;b++)
                    if((busy&(1<<b))==0){job.Bench=b;break;}
                if(job.Bench==0)return false;
            }
            float along=Vector2.Dot(start,front);
            float across=Vector2.Dot(start,right);
            var goal=start;
            if(frame)
            {
                int side=(job.Bench&1)==1?-1:1;
                var xy=WallEntry.HomePost(house.Model,side);
                if(job.Bench>2)xy=new Vector2(.956f*side,side>0?.95f:.731f);
                job.Station=right*xy.x+front*xy.y;
                goal=along>1.205f ? front*1.088f+right*(side*.144f) : job.Station;
            }
            else if(returning)
            {
                // Stagger the last strokes, then pass under the lintel one
                // at a time instead of blinking straight into the interior.
                var lane=front*(Abs(across)>.112f && along>.48f?.659f:-.086f);
                goal=lane+right*(.033f*((job.Bench&1)==1?-1:1));
            }
            else if(fetch || carrying || action==HutWorkAction.WaitForWork)
            {
                if(fetch)
                {
                    var goalPoint=person.Source;
                    if(along<1.34f)goal=front*1.53f;
                    else if(goalPoint!=null && goalPoint==hut.DoorWood)
                    {
                        var axis=new Vector2(WorldMap.Near(goalPoint.X,hut.X)-hut.X,
                            WorldMap.Near(goalPoint.Z,hut.Z)-hut.Z);
                        goal=axis+right*((slot%2==0?-1:1)*.293f)+front*.209f;
                    }
                    else goal=d+a.Shift;
                }
                else
                {
                    // A load should arrive at the sill before the simulation
                    // consumes it. Approach through the gap between the posts.
                    goal=front*(along>1.353f?1.145f:.666f)+right*((slot%2==0?-1:1)*.092f);
                }
            }
            else if(age>2)goal=d+a.Shift;

            var next=Vector2.MoveTowards(start,goal,frame?.158f:.181f);
            job.BehindDoor=returning && !frame && Vector2.Dot(front,next)<.36f;
            if(frame && (next-job.Station).sqrMagnitude<.0025f)
            {
                job.Working=true;
                next=job.Station;
            }
            a.Shift=next-d;
            return true;
        }
    }
}
