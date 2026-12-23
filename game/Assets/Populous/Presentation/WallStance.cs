using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // A physical station on the perimeter outlasts the brief shuffles
    // between blows. The simulation owns the attack, its timing and damage.
    internal sealed class WallPositions
    {
        private readonly List<(SimUnit person,DakiniBuilding wall,Vector2 spot,int lane)> places=new();
        private IslandSimulation sim;
        private int turn=-1;

        internal void Begin(IslandSimulation world)
        {
            if(world==sim && turn==world.TickNumber)return;
            if(sim!=world || turn>world.TickNumber)places.Clear();
            sim=world;
            turn=world.TickNumber;
            for(int i=places.Count-1;i>=0;i--)
            {
                var (p,wall,_,_)=places[i];
                if(!p.IsAlive || p.BuildingTarget!=wall || p.Boat!=null || p.IsAirborne ||
                    p.InCombat || p.IsDrowning || wall.Destroyed)places.RemoveAt(i);
            }
        }

        internal void Release(SimUnit person)
        {
            for(int i=places.Count-1;i>=0;i--)
                if(places[i].person==person)places.RemoveAt(i);
        }

        internal Vector2 Reserve(SimUnit person,DakiniBuilding wall,WorldMap map,Vector2 centre,float bearing,
            out WallEntry entrance)
        {
            Release(person);
            bool left=true,right=true;
            foreach(var other in places)
                if(other.wall==wall)
                {
                    if(other.lane<0)left=false;
                    if(other.lane>0)right=false;
                }
            int lane=left?-1:right?1:0;
            entrance=WallEntry.TryDoor(wall,lane);
            if(entrance.Active)
            {
                var gate=centre+entrance.Gate;
                if(map.SurfaceHeight(gate.x,gate.y)>.035f)
                {
                    places.Add((person,wall,entrance.Gate,lane));
                    return entrance.Gate;
                }
                entrance=default;
            }
            // Consider both directions around the wall, beginning on the side
            // the person approached from. A blocked or crowded edge is a last
            // resort even if it would be the most direct route.
            float best=-100f;
            Vector2 choice=default;
            for(int i=0;i<=72;i++)
            {
                float heading=bearing+((i&1)==0?1:-1)*5*((i+1)/2);
                Vector2 spot=WallStance.Rim(wall,heading);
                float gap=.55f*.55f;
                foreach(var other in places)
                    if(other.wall==wall)gap=Min(gap,(spot-other.spot).sqrMagnitude);
                float score=gap;
                var foot=centre+spot;
                if(map.SurfaceHeight(foot.x,foot.y)<=.035f)score-=1;
                if(score>best)
                {
                    best=score;
                    choice=spot;
                    if(gap>=.55f*.55f && score>0)break;
                }
            }
            places.Add((person,wall,choice,0));
            return choice;
        }
    }

    internal struct WallStance
    {
        private DakiniBuilding wall;
        private SimUnit owner;
        private Vector2 offset,station,body;
        private WallEntry entry;
        internal bool Repositioning { get; private set; }
        internal bool Indoors=>entry.Inside;
        internal Vector2 StrikeDirection=>entry.Active?entry.StrikeDirection:-body.normalized;
        private float lastTime;
        private bool leaving;
        internal bool AtWall(SimUnit person,int turn) =>
            owner==person && (wall!=null || offset.sqrMagnitude>.001f) && person.IsAlive &&
            person.RelocatedTurn!=turn && Abs(lastTime-turn)<=2;

        private static float Angle(Vector2 v)=>Atan2(v.y,v.x)*Rad2Deg;

        internal static Vector2 Rim(DakiniBuilding target,float angle)=>WallOutline.Rim(target,angle);

        // Body and destination are relative to the same pivot. A chord to a
        // point on the opposite side would pass through the building. Take
        // short steps around the perimeter until the exit is in clear sight.
        private void WalkRim(Vector2 destination,float step,bool approaching)
        {
            float bearing=Angle(body),end=Angle(destination);
            float span=Max(.41f,body.magnitude);
            float angle=MoveTowardsAngle(bearing,end,step*Rad2Deg/span);
            var edge=Rim(wall,angle);
            float radius=Max(edge.magnitude,destination.magnitude);
            if(approaching)
            {
                // Walk past a neighbour's back before turning in to strike.
                float arc=Abs(DeltaAngle(bearing,end))*Deg2Rad*span;
                radius=Max(radius,edge.magnitude+Min(.49f,arc*.724f));
            }
            else if(Abs(DeltaAngle(bearing,end))>45)
                radius=edge.magnitude+.14f;
            var next=Vector2.MoveTowards(body,edge.normalized*radius,step);
            var guard=Rim(wall,Angle(next));
            body=next.sqrMagnitude<guard.sqrMagnitude?guard:next;
        }

        private void Leave(SimUnit person,Vector2 centre,float dt,ref Vector2 position,ref Vector2 facing)
        {
            Vector2 delta=position-centre;
            var edge=Rim(wall,Angle(delta));
            float step=dt*.202f;
            var before=body;
            bool inside=delta.sqrMagnitude<edge.sqrMagnitude;
            if(entry.PastGate)
            {
                body=entry.Depart(body,step);
                if((body-entry.Gate).sqrMagnitude<.00001f)entry=default;
            }
            else if(!inside)WalkRim(delta,step,false);
            else if(person.HasDestination)
            {
                Vector2 exit=new(WorldMap.Near(person.GoalX,centre.x)-centre.x,
                    WorldMap.Near(person.GoalZ,centre.y)-centre.y);
                if(exit.sqrMagnitude>.04f)
                    WalkRim(Rim(wall,Angle(exit)),step*.69f,false);
            }
            // A stop order retains the spot. The simulation's last work
            // coordinate may be several planks inside the visible house.
            offset=body-delta;
            position+=offset;
            if((body-before).sqrMagnitude>.0000001f && !person.InCombat)facing=(body-before).normalized;
            if(!inside && offset.sqrMagnitude<.000001f)wall=null;
        }

        internal void Apply(SimUnit person,WorldLandscape island,WorldMap map,WallPositions crew,
            float time,ref Vector2 position,ref Vector2 facing)
        {
            var target=person.BuildingTarget;
            bool blocked=!person.IsAlive || person.IsAirborne || person.IsDrowning ||
                person.Boat!=null || person.IsInsideHut || person.RelocatedTurn==FloorToInt(time);
            // A paused single step can sample a lower interpolation fraction
            // on this same turn. Do not throw away a reserved place.
            if(time<lastTime && lastTime-time<1)time=lastTime;
            float dt=time-lastTime;
            if(blocked || person!=owner || dt<0 || dt>4)
            {
                if(wall!=null)crew.Release(owner);
                this=default;
                if(blocked)return;
                dt=0;
                owner=person;
            }
            lastTime=time;
            Repositioning=false;
            if(person.DoorwayClashTurn>=0)
            {
                if(wall!=null)crew.Release(person);
                wall=null;
                entry=default;
                offset=Vector2.MoveTowards(offset,Vector2.zero,dt*.38f);
                position+=offset;
                return;
            }
            if(target==null || target.Destroyed || target.IsMarkedPlan || person.InCombat ||
                person.Role==UnitRole.Firewarrior || wall!=null && target!=wall && !person.AtBuilding)
            {
                if(wall!=null)
                {
                    if(!leaving)crew.Release(person);
                    leaving=true;
                    if(!wall.Destroyed && !person.InCombat && !person.GroundShoved)
                    {
                        var origin=island.WallPivot(wall);
                        var anchor=new Vector2(WorldMap.Near(origin.x,position.x),WorldMap.Near(origin.y,position.y));
                        if((anchor-position).sqrMagnitude<36)
                        {
                            Leave(person,anchor,dt,ref position,ref facing);
                            return;
                        }
                    }
                    wall=null;
                    entry=default;
                }
                offset=Vector2.MoveTowards(offset,Vector2.zero,dt*.22f);
                position+=offset;
                return;
            }

            var pivot=island.WallPivot(target);
            var centre=new Vector2(WorldMap.Near(pivot.x,position.x),WorldMap.Near(pivot.y,position.y));
            Vector2 delta=position-centre;
            float distance=delta.magnitude;
            if(distance>4 && !person.AtBuilding)
            {
                if(wall!=null)crew.Release(person);
                wall=null;
                entry=default;
                offset=default;
                return;
            }
            float direction=Angle(delta);
            float radius=Rim(target,direction).magnitude;
            if(radius<=0)return;
            if(wall!=target || leaving)
            {
                if(!person.AtBuilding && distance>radius+1.24f)return;
                if(wall==target)direction=Angle(body);
                else body=distance<radius?Rim(target,direction):delta;
                station=crew.Reserve(person,target,map,centre,direction,out entry);
                leaving=false;
                wall=target;
            }

            // Travel round a corner with a bounded step. Releasing the
            // position when an abstract work point crosses the wall radius
            // would teleport the attacker across a doorway in a single frame.
            float extra=person.AtBuilding?0:Max(0,distance-radius);
            var previous=body;
            if(entry.Active && (entry.PastGate || (body-station).sqrMagnitude<.017f && (person.AtBuilding || extra<.14f)))
                Repositioning=entry.Advance(ref body,time,dt*.156f,person);
            else
            {
                WalkRim(station+station.normalized*extra,dt*.194f,true);
                Repositioning=(station-body).sqrMagnitude>.042f || entry.Active;
            }
            offset=body-delta;
            position+=offset;
            if(!Repositioning)facing=StrikeDirection;
            else if((body-previous).sqrMagnitude>.0000001f)facing=(body-previous).normalized;
        }
    }
}
