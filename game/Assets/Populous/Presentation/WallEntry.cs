using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // The first two attackers take the door jambs. Others can keep working
    // on the perimeter. Distances are in the space of the wall pivot, which
    // differs from the plan centre for buildings with a forecourt.
    internal struct WallEntry
    {
        private enum Step { Around, Through, AtPost, Enter, Indoors, Return }
        private Step step;
        private Vector2 gate, aisle, threshold, inside, post;
        private float since;
        private int lane;
        internal bool Active=>lane!=0;
        internal bool PastGate=>step!=Step.Around;
        internal bool Inside=>step==Step.Indoors;
        internal Vector2 Gate=>gate;
        internal Vector2 StrikeDirection { get; private set; }

        internal static Vector2 Front(int orientation) => orientation switch
        {
            1=>Vector2.left, 2=>Vector2.up, 3=>Vector2.right, _=>Vector2.down
        };

        internal static Vector2 HomePost(int level,int side)
        {
            float porch=.665f+.053f*(level-1);
            if(side>0 && level>1)porch+=.307f;
            return new Vector2(side>0 && level>1?.551f:.449f*side,porch);
        }

        internal static WallEntry TryDoor(DakiniBuilding wall,int side)
        {
            if(side==0 || wall.Settlement==null || wall.Settlement.Stage<1)return default;
            var foot=wall.Model switch
            {
                1 or 2 or 3=>HomePost(wall.Model,side),
                5=>new Vector2(.595f*side,1.94f),
                6=>new Vector2(.416f*side,1.03f),
                7=>new Vector2(side>0?.435f:-.64f,1.393f),
                8=>new Vector2(.368f*side-.045f,.842f),
                _=>Vector2.zero
            };
            if(foot==Vector2.zero)return default;
            var f=Front(wall.Settlement.Orientation);
            var r=new Vector2(-f.y,f.x);
            var centre=wall.Model==8?-.045f:0;
            float distance=WallStance.Rim(wall,Atan2(f.y,f.x)*Rad2Deg).magnitude;
            var d=r*(centre+side*.085f);
            return new WallEntry
            {
                lane=side, gate=f*(distance+.022f)+d,
                aisle=f*Min(distance,foot.y+.256f)+d,
                post=f*foot.y+r*foot.x,
                threshold=f*(wall.Model is 2 or 3 && side>0?.63f:foot.y-.043f)+d,
                inside=d-f*.06f,
                StrikeDirection=(-f-r*side*.186f).normalized
            };
        }

        internal bool Advance(ref Vector2 body,float time,float stride,SimUnit person)
        {
            // Follow real changes in the attacker's work order. A short
            // exterior bout ends on a shuffle. A long bout has a time cap.
            Vector2 to;
            switch(step)
            {
                case Step.Around:
                    step=Step.Through;
                    to=aisle;
                    break;
                case Step.Through:
                    to=aisle;
                    break;
                case Step.AtPost:
                    if(time-since<(lane<0?20:29) || person.HittingBuilding && time-since<40)return false;
                    step=Step.Enter;
                    to=threshold;
                    break;
                case Step.Enter:
                    to=threshold;
                    break;
                case Step.Indoors:
                    if(time-since<(lane<0?16:13) || person.HittingBuilding && time-since<23)return false;
                    step=Step.Return;
                    to=threshold;
                    break;
                default:to=threshold;break;
            }
            var end=step==Step.Enter?inside:post;
            if((body-to).sqrMagnitude<.00001f || Vector2.Dot(body-to,end-to)>0)to=end;
            body=Vector2.MoveTowards(body,to,stride);
            if((body-end).sqrMagnitude>.00001f)return true;
            step=step==Step.Enter?Step.Indoors:Step.AtPost;
            since=time;
            return false;
        }

        internal Vector2 Depart(Vector2 body,float stride)
        {
            if(Vector2.Dot(body-threshold,gate-threshold)<0)
                return Vector2.MoveTowards(body,threshold,stride);
            return Vector2.MoveTowards(body,gate,stride);
        }
    }
}
