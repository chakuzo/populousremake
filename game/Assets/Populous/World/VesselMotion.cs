using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private readonly Dictionary<SimBoat,VesselMotion> voyages=new();

        // Occupants, collider and spray can be presented in either order.
        // Advance the common heading and roll only once per rendered instant.
        internal VesselMotion Crossing(SimBoat hull,float fraction,float clock,Vector2 focus)
        {
            if(!voyages.TryGetValue(hull,out var path))
                voyages.Add(hull,path=new VesselMotion(hull));
            path.Resolve(fraction,clock,focus,this);
            return path;
        }
    }

    internal sealed class VesselMotion
    {
        internal const float Thwart=.262f,Spacing=.383f;
        internal readonly SimBoat Hull;
        internal Pose Frame { get; private set; }
        internal float Effort { get; private set; }
        internal float Heel { get; private set; }
        internal float Surge { get; private set; }
        internal float Clock { get; private set; }=-100;
        private float yaw,yawRate,speed;
        private Vector2 atFocus;

        internal VesselMotion(SimBoat hull)=>Hull=hull;
        internal void Resolve(float fraction,float clock,Vector2 focus,WorldLandscape landscape)
        {
            if(clock==Clock && focus==atFocus)return;
            var hull=Hull;
            float dx=GridRoutes.Delta(hull.PreviousX,hull.X,WorldMap.Width);
            float dz=GridRoutes.Delta(hull.PreviousZ,hull.Z,WorldMap.Width);
            float x=WorldMap.Near(hull.PreviousX+dx*fraction,focus.x);
            float z=WorldMap.Near(hull.PreviousZ+dz*fraction,focus.y);
            float lift=Lerp(hull.PreviousAirHeight,hull.AirHeight,fraction)*WorldMap.HeightScale;
            float heading=Atan2(hull.FacingX,hull.FacingZ)*Rad2Deg;
            float dt=(clock-Clock)/IslandSimulation.TicksPerSecond;
            bool driving=hull.Route!=null && !hull.IsThrown && !hull.Stranded;
            float travel=Clamp01(Sqrt(dx*dx+dz*dz)*4.8f);
            if(dt<0 || dt>.54f)
            {
                yaw=heading;
                yawRate=Heel=Surge=0;
                Effort=driving?1:0;
                speed=travel;
            }
            else if(dt>0)
            {
                float max=hull.IsBalloon?238:321;
                yaw=SmoothDampAngle(yaw,heading,ref yawRate,hull.IsBalloon?.218f:.153f,max,dt);
                Effort=MoveTowards(Effort,driving?1:0,dt*(driving?4.3f:2.61f));
                float force=1-Exp(-dt*6.12f);
                Heel=Lerp(Heel,Clamp(yawRate/max,-1,1),force);
                Surge=Lerp(Surge,Clamp((travel-speed)*2.1f,-1,1),force);
                speed=Lerp(speed,travel,force);
            }
            Clock=clock;
            atFocus=focus;
            float phase=clock*.244f+hull.LaunchTurn*.49f+hull.CollisionPhase;
            float bob=hull.Stranded?0:hull.IsBalloon?.041f:.029f;
            float undulation=Sin(phase)+.18f*Sin(phase*1.78f);
            var at=new Vector3(x,landscape.DisplayHeight(x,z)+lift+bob*undulation,z);
            float bank=Sin(phase*.74f)*bob*53-Heel*(hull.IsBalloon?5.3f:4.3f);
            float pitch=Cos(phase)*bob*36+Surge*(hull.IsBalloon?7.1f:-3.65f);
            Frame=new Pose(at,Quaternion.Euler(pitch,yaw,bank));
        }

        internal int Side(int seat)=>(seat&1)==0?1:-1;

        internal Vector3 Seat(int seat)
        {
            if(Hull.IsBalloon)return new Vector3(seat==0?-.166f:.166f,.222f,0);
            int row=seat-2;
            return new Vector3(Side(seat)*(.154f-row*row*.008f),Thwart,row*Spacing);
        }

        internal Vector3 Passenger(int seat)=>Frame.position+Frame.rotation*Seat(seat);

        internal Vector3 StepAshore(int seat,Vector3 beach,float t)
        {
            // Render from the actual bench. Coordinates of riders in the
            // simulation occupy a much smaller area than the modelled hull.
            var start=Passenger(seat);
            start.x=WorldMap.Near(start.x,beach.x);
            start.z=WorldMap.Near(start.z,beach.z);
            float travel=SmoothStep(0,1,t);
            var point=Vector3.Lerp(start,beach,travel);
            float spread=4*t*(1-t);
            float arc=Hull.IsBalloon ? .12f : .2f+.055f*Abs(seat-2);
            point.y=Lerp(start.y,beach.y,t)+arc*spread;
            return point+Frame.rotation*Vector3.right*(Side(seat)*.11f*spread);
        }
    }
}
