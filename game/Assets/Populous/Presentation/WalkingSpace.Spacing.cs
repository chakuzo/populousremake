using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class WalkingSpace
    {
        // An obstacle and a neighbour may each rule out the same step. Check
        // the actual footfalls once more after going around the stone. Keep
        // a gap when two carriers are sent to the very same pile of logs.
        private void SettleFeet(WorldMap map)
        {
            for(int pass=0;pass<4;pass++)
            {
                bool changed=false;
                for(int i=0;i<count;i++)
                {
                    ref var a=ref walkers[i];
                    if(!a.NearPost && a.Actor.WoodCarrying<=0 && !a.View.Passing.Unloading)continue;
                    for(int z=a.Z-1;z<=a.Z+1;z++)
                    for(int x=a.X-1;x<=a.X+1;x++)
                    for(int j=head[Cell(x,z)]-1;j>=0;j=walkers[j].Link)
                    {
                        ref var b=ref walkers[j];
                        if(i==j || a.Actor.Tribe!=b.Actor.Tribe)continue;
                        var delta=Delta(ref a,new Vector2(b.Actor.X,b.Actor.Z));
                        Vector2 finish=delta+a.Shift-b.Shift;
                        float squared=finish.sqrMagnitude;
                        const float space=.358f;
                        if(squared>=space*space)continue;
                        bool left=a.Mobile || a.View.Passing.Unloading;
                        bool right=b.Mobile || b.View.Passing.Unloading;
                        if(!left && !right)continue;
                        Vector2 start=delta-a.Delta+b.Delta+a.Start-b.Start;
                        if(squared<.001f || Vector2.Dot(start,finish)<0)
                            finish=start.sqrMagnitude>.0001f?start:Vector2.up;
                        float amount=(space-Sqrt(squared))*(left && right?.5f:1);
                        Vector2 push=finish.normalized*amount;
                        if(left)MakeRoom(map,ref a,push);
                        if(right)MakeRoom(map,ref b,-push);
                        changed=true;
                    }
                }
                if(!changed)break;
            }
        }

        private void MakeRoom(WorldMap map,ref Walker a,Vector2 push)
        {
            var next=Vector2.ClampMagnitude(a.Shift+push,a.Leaving?1.05f:a.NearPost?.817f:.427f);
            if(a.NearPost)ClearPosts(ref a,ref next);
            var travel=a.Delta+next-a.Start;
            if(travel.sqrMagnitude>.305f*.305f)
                next=a.Start-a.Delta+travel.normalized*.305f;
            a.Shift=CheckGround(map,ref a,next);
        }
    }
}
