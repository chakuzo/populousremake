using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Keep short, local changes of weight separate from orders and collision.
    // Only walkers yield space. Someone praying, working or fighting never
    // gets dragged off their spot by a passing column.
    internal partial struct PassingStep
    {
        private Vector2 from,to,step;
        private SimUnit owner;
        private bool atPile;
        private int stamp;

        internal Vector2 Begin(SimUnit person,int turn)
        {
            bool continuing=owner==person && turn==stamp+1;
            if(!continuing || person.WorkAction!=HutWorkAction.Carry || person.InCombat || person.SetDownTurn>0)Leaving=null;
            else if(Tree!=null)Leaving=Tree;
            if(!continuing || person.Source!=Tree || person.WorkAction is not (HutWorkAction.WalkToTree or HutWorkAction.Chop))
                Tree=null;
            Unloading=person.ShowingBundle && !person.AtBuilding && !person.InCombat || continuing && Unloading &&
                !person.IsMoving && !person.InCombat && !person.AtBuilding &&
                person.WorkAction==HutWorkAction.None && to.sqrMagnitude>.0001f;
            atPile=person.SetDownTurn>0 || continuing && atPile && Unloading &&
                !person.IsMoving && !person.HasDestination && !person.IsPrayingToShaman &&
                person.AttackTarget==null && person.WorkAction==HutWorkAction.None;
            if(!continuing)Job=default;
            from=continuing?to:default;
            owner=person;
            stamp=turn;
            return from;
        }

        internal void End(Vector2 target,Vector2 stride) { to=target; step=stride; }
        internal bool Stepping(SimUnit person,int turn) =>
            owner==person && turn>=stamp && turn<=stamp+1 && person.RelocatedTurn!=turn &&
            (from.sqrMagnitude>.0001f || to.sqrMagnitude>.0001f);

        internal void Apply(SimUnit person,int turn,float alpha,ref Vector2 position,ref Vector2 facing)
        {
            if(owner!=person || stamp!=turn)return;
            if(Job.OnSite)
            {
                Job.Pose(person,to,alpha,ref position,ref facing);
                return;
            }
            position+=Vector2.LerpUnclamped(from,to,alpha);
            if(atPile || person.WorkAction==HutWorkAction.Chop && person.Source!=null)
            {
                int x=atPile ? person.TimberX : person.Source.X;
                int z=atPile ? person.TimberZ : person.Source.Z;
                Vector2 aim=new(WorldMap.Near(x,position.x)-position.x, WorldMap.Near(z,position.y)-position.y);
                if(aim.sqrMagnitude>.0001f)facing=aim.normalized;
                return;
            }
            if(!person.IsMoving || facing.sqrMagnitude<.0001f)return;
            var change=to-from;
            if(change.sqrMagnitude>.00001f)
            {
                var velocity=step+change;
                if(step.sqrMagnitude>.0001f && velocity.sqrMagnitude>.00025f)
                    facing=Vector2.Lerp(facing.normalized,velocity.normalized,.86f).normalized;
            }
        }
    }

    internal sealed partial class WalkingSpace
    {
        private struct Walker
        {
            public SimUnit Actor;
            public PopulousCharacterView View;
            public int Link,X,Z;
            public Vector2 Step,Start,Shift,Bypass,Delta;
            public bool Mobile,NearPost,Harvest,Leaving;
        }
        private readonly System.Collections.Generic.List<(DakiniBuilding wall,Vector2 pivot)> borders=new();
        private Walker[] walkers=new Walker[64];
        private int count;
        private readonly int[] head=new int[WorldMap.Width*WorldMap.Width];
        private IslandSimulation sim;
        private int stamp=-1;
        private static int Size=>WorldMap.Width;
        private const float Limit=.268f,Detour=.374f;

        internal void Prepare(IslandSession game,WorldLandscape island,PopulousCharacterView[] tribe,Vector2[] before,
            PopulousCharacterView[] rivals,Vector2[] otherBefore)
        {
            if(sim==game.Sim && stamp==sim.TickNumber)return;
            if(sim!=game.Sim)posts=null;
            sim=game.Sim;
            if(!sim.ArmageddonActive)IndexPosts(island);
            else {plots.Clear();workers.Clear();}
            stamp=sim.TickNumber;
            borders.Clear();
            var buildings=sim.RaisedBuildings;
            for(int i=0;i<buildings.Count;i++)
            {
                var site=buildings[i];
                if(!site.Destroyed && site.Stage>0)borders.Add((site,island.WallPivot(site)));
            }
            int capacity=1+sim.MyPeopleCount+sim.OtherPeople.Count;
            if(capacity>walkers.Length)System.Array.Resize(ref walkers,Max(capacity,walkers.Length*2));
            for(int i=0;i<=sim.MyPeopleCount;i++)Add(tribe[i],game.UnitAt(i),before[i]);
            for(int i=0;i<sim.OtherPeople.Count;i++)Add(rivals[i],sim.OtherPeople[i],otherBefore[i]);

            PlaceGatherers(game.Map);
            for(int pass=0;pass<3;pass++)
            for(int i=0;i<count;i++)
            {
                ref var a=ref walkers[i];
                if(!a.Mobile)continue;
                // Only the 3x3 neighbourhood can overlap a shoulder.
                for(int z=a.Z-1;z<=a.Z+1;z++)
                for(int x=a.X-1;x<=a.X+1;x++)
                {
                    int index=Cell(x,z);
                    for(int j=head[index]-1;j>=0;j=walkers[j].Link)
                    {
                        ref var b=ref walkers[j];
                        if(i==j || (b.Mobile && j<i) || a.Actor.Tribe!=b.Actor.Tribe)continue;
                        if(!a.Leaving && !b.Leaving)Separate(ref a,ref b);
                    }
                }
            }
            for(int i=0;i<count;i++)
            {
                ref var a=ref walkers[i];
                a.Shift=Constrain(game.Map,ref a);
            }
            if(!sim.ArmageddonActive)
            {
                SettleFeet(game.Map);
                PlaceBuilders(game.Map);
            }
            for(int i=0;i<count;i++)
            {
                ref var a=ref walkers[i];
                head[Cell(a.X,a.Z)]=0;
                a.View.Passing.End(a.Shift,a.Step);
                a=default;
            }
            count=0;
        }

        private static int Cell(int x,int z) => GridRoutes.Wrap(z,Size)*Size+GridRoutes.Wrap(x,Size);

        private void Add(PopulousCharacterView view,SimUnit actor,Vector2 before)
        {
            if(!actor.IsAlive || actor.IsInsideHut || actor.Boat!=null || actor.IsAirborne ||
                actor.GroundShoved || actor.IsDrowning || actor.RelocatedTurn==stamp ||
                actor.ArenaArrival>stamp)
            {
                view.Passing=default;
                return;
            }
            ref var a=ref walkers[count];
            a.Actor=actor;
            a.View=view;
            a.X=GridRoutes.Nearest(actor.X,Size);
            a.Z=GridRoutes.Nearest(actor.Z,Size);
            int cell=Cell(a.X,a.Z);
            a.Link=head[cell]-1;
            head[cell]=++count;

            var step=new Vector2(WorldMap.Near(actor.X,before.x)-before.x,WorldMap.Near(actor.Z,before.y)-before.y);
            a.Mobile=step.sqrMagnitude is >.000001f and <.123f && !actor.InCombat &&
                !actor.AtBuilding && actor.AttackTarget==null && actor.IsMoving && !actor.IsPrayingToShaman;
            a.Delta=step;
            a.Step=a.Mobile?step:default;
            a.Start=view.Passing.Begin(actor,stamp);
            a.Shift=a.Mobile?a.Start*.84f:Vector2.zero;
            if(!sim.ArmageddonActive)PassPosts(ref a);
        }

        private static void Separate(ref Walker a,ref Walker b)
        {
            Vector2 gap=new(WorldMap.Near(a.Actor.X,b.Actor.X)-b.Actor.X,WorldMap.Near(a.Actor.Z,b.Actor.Z)-b.Actor.Z);
            if(gap.sqrMagnitude>1.3f)return;
            gap+=a.Shift-b.Shift;
            var velocity=a.Step-b.Step;
            float speed=velocity.sqrMagnitude;
            // Look just beyond the next footfall. Two people walking straight
            // at each other should already be passing shoulder to shoulder.
            if(speed>.00001f)
                gap+=velocity*Clamp(-Vector2.Dot(gap,velocity)/speed,0,1.6f);
            float span=a.Actor.Role==UnitRole.Shaman || b.Actor.Role==UnitRole.Shaman?.397f:.364f;
            float distance=gap.magnitude;
            if(distance>=span)return;

            Vector2 course=(speed>.0025f?velocity:a.Step).normalized;
            Vector2 side=new(-course.y,course.x);
            float across=Vector2.Dot(gap,side);
            if(across<-.002f)side=-side;
            Vector2 away=distance>.001f?gap/distance:side;
            // A faster runner should overtake a slower one instead of stalling.
            if(Abs(across)<distance*.58f && Vector2.Dot(gap,velocity)<=.001f)
                away=(side+away*.39f).normalized;
            var push=away*((span-distance)*(b.Mobile?.5f:1));
            // Passing someone at rest takes a full sidestep. With two
            // walkers the change of position is shared between them.
            a.Shift=a.Bypass+Vector2.ClampMagnitude(a.Shift+push-a.Bypass,b.Mobile?Limit:Detour);
            if(b.Mobile)b.Shift=b.Bypass+Vector2.ClampMagnitude(b.Shift-push-b.Bypass,Limit);
        }

        // A legal diagonal between two grid cells can skim a projecting
        // corner. Give walkers the same clearance as a person at the wall.
        // Do not push a builder, trainee or returning resident off a doorway.
        private bool ClearCorner(ref Walker a)
        {
            var person=a.Actor;
            if(!a.Mobile || person.BuildingTarget!=null || person.HutOrder!=null ||
                person.DepartingSchool!=null || person.DoorStep)return false;
            bool adjusted=false;
            foreach(var (wall,pivot) in borders)
            {
                float x=WorldMap.Near(person.X,pivot.x)-pivot.x+a.Shift.x;
                if(Abs(x)>3)continue;
                float z=WorldMap.Near(person.Z,pivot.y)-pivot.y+a.Shift.y;
                if(Abs(z)>3)continue;
                float distance=Sqrt(x*x+z*z);
                float reach=WallStance.Rim(wall,Atan2(z,x)*Rad2Deg).magnitude-.043f;
                if(distance>=reach || distance<reach*.49f)continue;
                a.Shift=Vector2.ClampMagnitude(a.Shift+new Vector2(x,z)*((reach-distance)/distance),.658f);
                adjusted=true;
            }
            return adjusted;
        }

        private Vector2 Constrain(WorldMap map,ref Walker a)
        {
            bool corner=ClearCorner(ref a);
            bool passing=a.Bypass.sqrMagnitude>.0001f;
            var shift=a.Leaving?a.Shift:
                Vector2.MoveTowards(a.Start,a.Shift,a.Harvest?.204f:corner?.181f:passing?.156f:a.Mobile?.108f:.074f);
            if(a.NearPost)ClearPosts(ref a,ref shift);
            return CheckGround(map,ref a,shift);
        }

        private static Vector2 CheckGround(WorldMap map,ref Walker a,Vector2 shift)
        {
            if(shift.sqrMagnitude<.000001f)return Vector2.zero;
            // Do not lean over an impassable edge, wall or steep shoreline.
            float h=map.SurfaceHeight(a.Actor.X,a.Actor.Z);
            for(int i=0;i<3;i++,shift*=.5f)
            {
                float x=a.Actor.X+shift.x,z=a.Actor.Z+shift.y;
                int cx=GridRoutes.Nearest(x,Size),cz=GridRoutes.Nearest(z,Size);
                if((cx!=a.X || cz!=a.Z) && !GridRoutes.CanTraverse(map,a.X,a.Z,cx,cz))continue;
                float next=map.SurfaceHeight(x,z);
                float rise=a.NearPost ? Max(.093f,.04f+.46f*shift.magnitude) : .093f;
                if(next>.004f && Abs(next-h)<rise)return shift;
            }
            return Vector2.zero;
        }
    }
}
