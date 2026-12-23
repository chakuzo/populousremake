using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal partial struct PassingStep
    {
        internal bool Unloading;
        internal WoodSource Tree,Leaving;
        internal Vector2 Station;
    }

    internal sealed partial class WalkingSpace
    {
        // One tree supplies up to four bundles. Give the first worker the
        // near side and keep each occupied spot until that worker departs.
        private struct Crew
        {
            public Vector2 First;
            public int Taken;
            public readonly Vector2 Direction(int index) => index switch
            {
                1=>new Vector2(-First.y,First.x),2=>-First,
                3=>new Vector2(First.y,-First.x),_=>First
            };
        }

        private readonly Dictionary<WoodSource,Crew> crews=new();
        private void PlaceGatherers(WorldMap map)
        {
            crews.Clear();
            for(int i=0;i<count;i++)
            {
                ref var passing=ref walkers[i].View.Passing;
                if(passing.Tree==null)continue;
                if(!crews.TryGetValue(passing.Tree,out var row))row.First=passing.Station;
                for(int j=0;j<4;j++)
                    if(Vector2.Dot(passing.Station,row.Direction(j))>.922f)row.Taken|=1<<j;
                crews[passing.Tree]=row;
            }
            for(int i=0;i<count;i++)
            {
                ref var a=ref walkers[i];
                var unit=a.Actor;
                if(a.View.Passing.Leaving!=null)
                {
                    CarryOut(ref a);
                    continue;
                }
                if(unit.WorkAction is not (HutWorkAction.WalkToTree or HutWorkAction.Chop) ||
                    unit.Source is not { IsLoose:false } tree || unit.InCombat || tree.TreeScale<=0)continue;
                Vector2 centre=new(tree.X,tree.Z);
                var d=Delta(ref a,centre);
                if(d.sqrMagnitude>1.32f)continue;
                ref var foot=ref a.View.Passing;
                Vector2 nose=d-a.Step+a.Start;
                var arrival=nose.sqrMagnitude<.001f?Vector2.right:nose.normalized;
                if(foot.Tree!=tree)
                {
                    if(!crews.TryGetValue(tree,out var row))row.First=arrival;
                    float best=-1000;
                    int slot=-1;
                    for(int j=0;j<4;j++)
                    {
                        if((row.Taken&(1<<j))!=0)continue;
                        var dir=row.Direction(j);
                        var p=centre+dir*.373f;
                        float h=map.SurfaceHeight(p.x,p.y);
                        if(h<=.004f)continue;
                        float score=Vector2.Dot(dir,arrival)-.61f*Abs(h-map.SurfaceHeight(centre.x,centre.y));
                        if(score>best){best=score;slot=j;}
                    }
                    if(slot<0)continue;
                    row.Taken|=1<<slot;
                    crews[tree]=row;
                    foot.Station=row.Direction(slot);
                    foot.Tree=tree;
                }

                var spot=foot.Station;
                float radius=.307f+.058f*tree.TreeScale/160;
                // Start rounding the trunk while there is still room.
                float turn=Clamp(Vector2.SignedAngle(arrival,spot),-32,32)*Deg2Rad;
                Vector2 radial=arrival*Cos(turn)+new Vector2(-arrival.y,arrival.x)*Sin(turn);
                float range=Max(radius,Min(d.magnitude,nose.magnitude)-.07f);
                a.Harvest=true;
                a.Shift=a.Bypass=Vector2.ClampMagnitude(radial*range-d,.78f);
            }
        }

        // A full bundle needs a wider arc on the way out. Back away from
        // the trunk first, then cross behind the adjacent working positions.
        private static void CarryOut(ref Walker a)
        {
            ref var foot=ref a.View.Passing;
            var source=foot.Leaving;
            var d=Delta(ref a,new Vector2(source.X,source.Z));
            float distance=d.magnitude;
            if(distance<.01f || distance>=1.47f)
            {
                if(distance>=1.47f)foot.Leaving=null;
                return;
            }
            var start=d-a.Delta+a.Start;
            float r=start.magnitude;
            var first=r>.09f ? start/r : foot.Station;
            float angle=Vector2.SignedAngle(first,d);
            float arc=Clamp(angle,-23,23)*Deg2Rad;
            var direction=first*Cos(arc)+new Vector2(-first.y,first.x)*Sin(arc);
            float radius=Min(r+.22f,Max(.73f,distance));
            var change=direction*radius-start;
            var next=start+Vector2.ClampMagnitude(change,.305f);
            a.Shift=Vector2.ClampMagnitude(next-d,1.05f);
            a.Leaving=a.NearPost=true;
            if(a.Shift.sqrMagnitude<.0001f && distance>.72f)foot.Leaving=null;
        }
    }
}
