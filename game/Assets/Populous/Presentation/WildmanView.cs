using UnityEngine;

namespace PopulousRemake
{
    // EE wildmen use their own draw sequences with no tribe garments (owner 8).
    internal sealed class WildmanView : MonoBehaviour
    {
        private WildPerson wild;
        private SpriteRenderer figure;
        private IslandSession session;
        private Camera eye;
        private TribalFigure model;
        private GroundStride stride;
        private FlightPath flight;
        private Vector2 previous;
        private int snapshot=-1;
        private Vector2 stance;
        private int bankSample=-1;
        private Vector2 bank;
        private float last=-100;

        internal TribalFigure Drinking => wild.Activity==WildActivity.Drink && wild.IsWild &&
            wild.PresentedDraw is 24 or 32 && model && model.gameObject.activeInHierarchy?model:null;

        private Vector2 FieldPosition(Vector2 here,ref Vector2 facing,ref int draw,float turn,WalkingSpace space)
        {
            Vector2 target=Vector2.zero;
            float dt=turn-last;
            last=turn;
            if(wild.Body.IsAirborne || wild.Body.GroundShoved)
            {
                stance=Vector2.zero;
                return here;
            }
            float move=1-Mathf.Exp(-Mathf.Max(0,dt)*1.11f);
            if(wild.Activity==WildActivity.Drink)
            {
                if(bankSample<0 || turn-bankSample>=7 || turn<bankSample)
                {
                    var axis=facing.normalized;
                    float reach=session.Waterline(here,axis);
                    bank=axis*Mathf.Clamp(reach-.152f,-.089f,.476f);
                    bankSample=(int)turn;
                }
                target=bank;
            }
            else if(wild.Activity==WildActivity.Eat)
                target=-facing.normalized*.236f;
            else if(wild.Activity==WildActivity.SeekTree && wild.Tree!=null)
            {
                var d=new Vector2(WorldMap.Near(wild.Tree.X,here.x)-here.x,WorldMap.Near(wild.Tree.Z,here.y)-here.y);
                target=-d.normalized*Mathf.Clamp(.471f-d.magnitude,0,.26f);
            }
            else bankSample=-1;
            Vector2 clear=space.KeepClear(here+target,here+stance)-here;
            if(dt<0 || dt>3)stance=clear;
            else
            {
                float gain=(target-clear).sqrMagnitude>.0001f?1-Mathf.Exp(-dt*2.56f):move;
                Vector2 step=Vector2.ClampMagnitude((clear-stance)*gain,.186f*Mathf.Max(0,dt));
                stance+=step;
                if(draw==8 && step.sqrMagnitude>.0004f*dt*dt)
                {
                    facing=step.normalized;
                    draw=0;
                }
            }
            stance=space.PassWorkers(here+stance,turn-Mathf.Floor(turn))-here;
            return here+stance;
        }

        // Wild behaviour also moves people inside the turn, after the
        // environment can throw them. Capture the body's true start first.
        internal void Remember()
        {
            if(!wild.IsWild && wild.Body.LightningDraw<0)return;
            snapshot=session.Sim.TickNumber;
            previous=new Vector2(wild.X,wild.Z);
            flight.Remember(session,wild.Body);
        }

        internal static WildmanView Create(Transform parent, IslandSession session, WildPerson person)
        {
            var t=new GameObject("Wildman").transform;
            t.SetParent(parent,false);
            var view=t.gameObject.AddComponent<WildmanView>();
            view.wild=person; view.session=session;
            view.figure=t.gameObject.AddComponent<SpriteRenderer>();
            view.figure.spriteSortPoint=SpriteSortPoint.Pivot;
            return view;
        }

        internal void Present(float fraction,WalkingSpace space)
        {
            var body=wild.Body;
            bool solid=IslandHud.Modern && session.ModelledSkirmish;
            float age=body.SwampDeath<0?float.PositiveInfinity:session.Sim.TickNumber+fraction-body.SwampDeath;
            if (!wild.IsWild && body.LightningDraw<0 && !(solid && age<12))
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (eye==null) eye=Camera.main;
            if (eye==null) return;
            Vector3 forward=eye.transform.forward;
            var toward=new Vector2(forward.x,forward.z).normalized;
            var right=new Vector2(toward.y,-toward.x);
            var dir=new Vector2(wild.FacingX,wild.FacingZ);
            float angle=Mathf.Atan2(Vector2.Dot(dir,right),-Vector2.Dot(dir,toward));
            int direction=Mathf.RoundToInt(angle*4f/Mathf.PI)&7;
            int turn=session.Sim.TickNumber;
            int draw=wild.PresentedDraw;
            int phase=draw==8 ? (turn/2+wild.FrameOffset) : Mathf.Max(0,turn-wild.PoseTurn);
            float x=wild.PreviousX + GridRoutes.Delta(wild.PreviousX,wild.X,session.Map.Size)*fraction;
            float z=wild.PreviousZ + GridRoutes.Delta(wild.PreviousZ,wild.Z,session.Map.Size)*fraction;
            float height=Mathf.Max(wild.Body.LightningBodyHeight,wild.Body.AirHeight)*WorldMap.HeightScale;
            if(solid)
            {
                figure.enabled=false;
                var from=snapshot==turn-1 && snapshot>=0 ? previous : new Vector2(wild.PreviousX,wild.PreviousZ);
                var here=new Vector2(Mathf.Lerp(from.x,WorldMap.Near(wild.X,from.x),fraction),
                    Mathf.Lerp(from.y,WorldMap.Near(wild.Z,from.y),fraction));
                stride.Apply(body,from,turn,fraction,ref here);
                here=FieldPosition(here,ref dir,ref draw,turn+fraction,space);
                var ground=session.WorldPoint(here.x,here.y)+Vector3.up*height;
                flight.Sample(session,body,from,fraction,ref ground,ref dir);
                if(age<12 || body.IsDrowning)
                {
                    draw=416;
                    ground.y+=age<12 ? -1.11f*Mathf.SmoothStep(0,1,age/11.6f) :
                        body.SpiritHeight(turn,fraction)*WorldMap.HeightScale;
                }
                else if(body.GroundFire!=null)draw=416;
                else if(draw==248 || flight.Tumble)draw=152;
                transform.SetPositionAndRotation(ground,Quaternion.identity);
                var p=eye.WorldToViewportPoint(ground);
                bool visible=p.z>0 && p.x>-.22f && p.x<1.22f && p.y>-.28f && p.y<1.14f;
                if(model && model.gameObject.activeSelf!=visible)model.gameObject.SetActive(visible);
                if(!visible)return;
                if(!model)model=TribalFigure.Create(transform,UnitRole.Brave,(int)Tribe.Neutral);
                model.Flight=flight;
                model.Outside=wild.Activity;
                // A drink is one continuous action, including the return to the water.
                int motion=draw is 0 or 8?-1:draw is 24 or 32?32:draw;
                model.Present(dir,draw==0?CharacterPose.Walk:CharacterPose.Idle,0,motion,turn+fraction,phase);
                return;
            }
            if(model && model.gameObject.activeSelf)model.gameObject.SetActive(false);
            figure.enabled=true;
            var frame=session.Art.GetFrame(false, draw==0 ? CharacterPose.Walk : CharacterPose.Idle, direction,0,-1,
                out bool mirror,out _, Tribe.Neutral, draw, UnitRole.Wildman, phase);
            figure.sprite=frame.Sprite; figure.flipX=mirror;
            transform.SetPositionAndRotation(session.WorldPoint(x,z)+Vector3.up*height+(Vector3.up*1.75f-forward*1.5f)/CharacterArt.PixelsPerCell,
                eye.transform.rotation);
        }
    }
}
