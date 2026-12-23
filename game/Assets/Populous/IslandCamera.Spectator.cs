using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCamera
    {
        internal int Watching { get; private set; } = -1;
        private SimUnit champion;
        private Vector2? spectatorAnchor;
        private Vector3 spectatorRay;
        private bool pullBack, findFighter;
        private const float PitRadius=7.95f;

        private void ClearSpectator()
        {
            Watching=-1;
            champion=null;
            spectatorAnchor=null;
            pullBack=findFighter=false;
        }

        private void Overview()
        {
            ClearSpectator();
            arenaZoomTarget=0;
            pullBack=true;
        }

        internal void WatchArmy(int side)
        {
            if(Watching==side){Overview();return;}
            ClearSpectator();
            Watching=side;
            findFighter=true;
        }

        internal void ReadArenaInput(Mouse mouse,Keyboard keys,Vector2 pointer,WorldLandscape land,bool useEdges)
        {
            if(!IslandHud.Modern || !ArenaView)return;
            float dt=Min(.067f,Time.unscaledDeltaTime);
            var edge=useEdges?ReadEdgeScroll(mouse,pointer,false):Vector2.zero;
            var move=new Vector3(edge.x,0,edge.y);
            if(keys!=null)
            {
                for(int i=0;i<land.Residents.TribeSlots;i++)
                    if(keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame && !land.Residents.ArenaFinished &&
                        land.Residents.TribePopulation((Tribe)i)>0)WatchArmy(i);
                if(TurnKeys(keys)!=0 || TiltKeys(keys)!=0)
                {
                    arenaStartHeading+=TurnKeys(keys)*65*dt;
                    TiltCamera(keys,dt);
                    spectatorAnchor=null;
                }
                if(keys.wKey.isPressed)move.z++;
                if(keys.sKey.isPressed)move.z--;
                if(keys.aKey.isPressed)move.x--;
                if(keys.dKey.isPressed)move.x++;
            }
            if(move.sqrMagnitude>0)
            {
                ClearSpectator();
                move=Quaternion.Euler(0,Heading,0)*Vector3.ClampMagnitude(move,1);
                arenaOffset=Vector2.ClampMagnitude(arenaOffset+new Vector2(move.x,move.z)*(distance*.44f*dt),PitRadius);
            }
            if(keys?.homeKey.wasPressedThisFrame==true)Overview();
            if(mouse==null)return;
            if(mouse.middleButton.isPressed)
            {
                arenaStartHeading+=mouse.delta.ReadValue().x*.23f;
                spectatorAnchor=null;
            }
            float wheel=WheelSteps(mouse);
            if(wheel==0 || pointer.y>Screen.height-56*IslandHud.Scale || pointer.y<88*IslandHud.Scale)return;
            pullBack=false;
            arenaZoomTarget=Clamp(arenaZoomTarget-wheel*1.42f,-17,9);
            if(Watching>=0)return;
            var ray=Camera.ScreenPointToRay(pointer);
            spectatorAnchor=land.TryPick(ray,out Vector3 hit)?new Vector2(hit.x,hit.z):null;
            spectatorRay=Camera.transform.InverseTransformDirection(ray.direction);
        }

        // Arrivals are staggered. Prefer the Shaman, then a living combatant.
        // Keep the same subject between hits, even during a fall or a knockback.
        private SimUnit FindFighter(IslandSimulation sim)
        {
            var ranks=sim.ArenaRanks;
            bool Here(SimUnit u)=>u!=null && u.IsAlive && u.ArenaArrival<=sim.TickNumber &&
                u.ArenaArrival>=0 && !u.IsGhost && (int)u.Tribe==Watching;
            if(Here(champion))return champion;
            if(Here(ranks.Shamans[Watching]))return ranks.Shamans[Watching];
            SimUnit best=null;
            float score=float.PositiveInfinity;
            foreach(var row in ranks.Followers[Watching])
            {
                var p=row.person;
                if(!Here(p))continue;
                float x=WorldMap.Near(p.X,Focus.x)-Focus.x,z=WorldMap.Near(p.Z,Focus.y)-Focus.y;
                float value=x*x+z*z+(p.InCombat?0:256);
                if(value<score){score=value;best=p;}
            }
            return best;
        }

        internal void FrameSpectator(IslandSimulation sim,WorldLandscape land,float alpha)
        {
            float dt=Min(.067f,Time.unscaledDeltaTime);
            var (x,z)=sim.ArenaCenter;
            if(Watching>=0)
            {
                champion=FindFighter(sim);
                if(sim.ArenaFinished || champion==null && !sim.ArmiesForming)Overview();
                else if(champion!=null)
                {
                    if(findFighter)
                    {
                        float span=9.3f+2.42f*SmoothStep(1,0,InverseLerp(-3,-175,sim.ArenaCountdown));
                        arenaZoomTarget=Min(arenaZoomTarget,Clamp(span-(distance-arenaZoom),-17,0));
                        findFighter=false;
                    }
                    Vector2 at=new(WorldMap.Near(champion.X,x)-x,WorldMap.Near(champion.Z,z)-z);
                    // A Shaman starts above the ranks, on the lip. Aim a little
                    // inside that ledge so the formation fits beneath the HUD.
                    float frame=6.12f+.56f*(1-InverseLerp(5.55f,10.2f,distance));
                    arenaOffset=Vector2.Lerp(arenaOffset,Vector2.ClampMagnitude(at,frame),1-Exp(-8*dt));
                }
            }
            if(pullBack)
            {
                arenaOffset=Vector2.Lerp(arenaOffset,Vector2.zero,1-Exp(-12*dt));
                if(arenaOffset.sqrMagnitude<.000001f)
                {
                    pullBack=false;
                    arenaOffset=Vector2.zero;
                }
            }
            float delta=arenaZoomTarget-arenaZoom;
            float next=Abs(delta)<.0003f?arenaZoomTarget:Lerp(arenaZoom,arenaZoomTarget,1-Exp(-12*dt));
            float overview=ArenaOverview(sim.ArenaAge+alpha,sim.ArenaCountdown-alpha);
            distance=targetDistance=Max(5.55f,overview+next);
            arenaZoom=next;
            if(spectatorAnchor is Vector2 point)
            {
                var rotation=Quaternion.Euler(Pitch,Heading,0);
                var eye=Vector3.up*OrbitHeight-rotation*Vector3.forward*distance;
                if(land.TryFocusForZoom(point,eye,rotation*spectatorRay,out Vector2 centre))
                {
                    var offset=new Vector2(WorldMap.Near(centre.x,x)-x,WorldMap.Near(centre.y,z)-z);
                    arenaOffset=Vector2.ClampMagnitude(offset,PitRadius);
                }
                if(arenaZoom==arenaZoomTarget)spectatorAnchor=null;
            }
            Center(x+arenaOffset.x,z+arenaOffset.y);
        }
    }
}
