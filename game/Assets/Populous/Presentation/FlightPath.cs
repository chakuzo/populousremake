using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // One physical turn can contain several impulses, a fall and a slide.
    // Interpolate between the two actual positions of the body, including all
    // the impulses. Extrapolating backwards by the final speed skips the first
    // part of the arc. The endpoints still belong entirely to the simulation.
    internal struct FlightPath
    {
        private bool previousThrow,currentThrow,previousAir,applied;
        private bool raised;
        private float above,previousHeight;
        private int captured,stamp,launch,touch;
        private SimUnit actor;
        private Vector3 displacement,incoming;
        private Vector2 oldFacing;
        internal float Speed,Age,Skid,Height,Fall;
        internal bool Tumble,Gripped;
        internal Vector3 Grip;
        private Vector3 gripDelta;
        private int heldAt;
        internal Vector3 Velocity=>applied ? displacement : Vector3.zero;

        internal void Carry(SkySpirit jaw,SimUnit unit,int turn,float fraction,ref Vector3 point,ref Vector2 facing)
        {
            if(jaw!=null)
            {
                heldAt=turn;
                Gripped=Tumble=true;
                Grip=jaw.Grip;
                float h=unit.Role==UnitRole.Shaman?.456f:.341f;
                Vector3 footing=Grip-Vector3.up*h;
                gripDelta=footing-point;
                point=footing;
                facing=new Vector2(-jaw.Face.x,-jaw.Face.z);
            }
            else if(unit==actor && heldAt>0 && turn>heldAt && turn-heldAt<=3 && Flying(unit))
            {
                // Bridge the difference between jaw and logical throw origin.
                point+=Vector3.ClampMagnitude(gripDelta,.97f)*SmoothStep(1,0,(turn-heldAt-1+fraction)/2.8f);
            }
        }

        private static bool Flying(SimUnit p)=>p.IsAirborne || p.GroundShoved ||
            p.LightningDraw>=0 || p.AirDraw>=0 || p.LightningBodyHeight>0 || p.AirHeight>0;

        internal void Remember(IslandSession session,SimUnit p)
        {
            int tick=session.Sim.TickNumber;
            if(actor!=p || stamp>tick || tick-stamp>1)
            {
                this=default;
                actor=p;
            }
            captured=tick;
            previousThrow=Flying(p);
            above=Elevation(session,p,out previousAir);
            previousHeight=previousThrow || above>.001f ? session.Map.SurfaceHeight(p.X,p.Z)+above:0;
            oldFacing=new Vector2(p.FacingX,p.FacingZ);
        }

        private static float Elevation(IslandSession session,SimUnit p,out bool flying)
        {
            float h=Max(p.Boat?.PassengerHeight??0,Max(p.LightningBodyHeight,p.AirHeight))*WorldMap.HeightScale;
            if(p.InGuardTower)h=480f*WorldMap.HeightScale;
            if(p.LightningDraw>=0 && session.Sim.TryBlastFlightPose(p,1,out var shock))
                h=Max(0,shock.altitude*WorldMap.HeightScale-session.Map.SurfaceHeight(p.X,p.Z));
            flying=p.IsAirborne || h>.014f;
            return Max(0,h);
        }

        internal bool Sample(IslandSession session,SimUnit p,Vector2 from,float t,ref Vector3 point,ref Vector2 facing)
        {
            Tumble=Gripped=false;
            int tick=session.Sim.TickNumber;
            if(actor!=p || captured!=tick-1 || p.Boat!=null || p.RelocatedTurn==tick ||
                p.InGuardTower || (!previousThrow && !Flying(p)))
            {
                applied=currentThrow=false;
                return false;
            }
            float h=Elevation(session,p,out bool flying);
            Vector3 delta=new(WorldMap.Near(p.X,from.x)-from.x,0,WorldMap.Near(p.Z,from.y)-from.y);
            if(delta.sqrMagnitude>9)return false;
            float y0=previousHeight!=0 ? previousHeight:session.Map.SurfaceHeight(from.x,from.y)+above;
            float y1=session.Map.SurfaceHeight(p.X,p.Z)+h;
            delta.y=y1-y0;
            if(!applied || stamp!=tick)
            {
                bool restart=!applied || tick!=stamp+1 || !currentThrow;
                incoming=restart?delta:displacement;
                displacement=delta;
                currentThrow=Flying(p);
                stamp=tick;
                applied=true;
                if(restart)
                {
                    raised=false;
                    launch=touch=tick;
                }
                if(flying && !raised)launch=tick;
                if(!flying && (raised || previousAir))touch=tick;
                raised=flying;
            }
            // Carry momentum around an apex without overshooting a reversal.
            float Join(float a,float b)=>a*b<=0?0:Clamp(a/b,.4f,1.55f)*b;
            var v=new Vector3(Join(incoming.x,delta.x),Join(incoming.y,delta.y),Join(incoming.z,delta.z));
            var step=delta*t+(v-delta)*(t*(1-t)*(1-t));
            float x=from.x+step.x,z=from.y+step.z;
            point=session.WorldPoint(x,z);
            float clearance=Max(0,y0+step.y-session.Map.SurfaceHeight(x,z));
            if(flying || previousAir)clearance+=.056f*t*(1-t);
            else clearance=Lerp(above,h,t);
            point.y+=clearance;
            if(oldFacing.sqrMagnitude>.25f && facing.sqrMagnitude>.25f)
            {
                float a=Atan2(oldFacing.x,oldFacing.y),b=Atan2(facing.x,facing.y);
                float angle=a+DeltaAngle(a*Rad2Deg,b*Rad2Deg)*Deg2Rad*t;
                facing=new Vector2(Sin(angle),Cos(angle));
            }
            Height=clearance;
            Speed=new Vector2(delta.x,delta.z).magnitude;
            Age=tick-launch+t;
            Skid=flying?-1:tick-touch+t;
            Fall=Clamp(-delta.y,-1,1);
            Tumble=flying || previousAir || p.GroundShoved;
            return true;
        }
    }
}
