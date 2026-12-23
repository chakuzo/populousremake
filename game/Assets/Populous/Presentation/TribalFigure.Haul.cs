using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private float pickupEnd=-100;

        // The handoff on the ground takes nine turns. Let the legs absorb the
        // weight before the arms extend and release the ends of the bundle.
        private void Haul(float turn,int draw)
        {
            if(GroundLoad)pickupEnd=turn+2.81f;
            float t=GroundLoad ? 1 : LowerLoad>0 ? LowerLoad : Clamp01((pickupEnd-turn)/2.81f);
            float bend=Ease(.124f,.872f,t);
            if(draw==72)Travel(draw,turn/IslandSimulation.TicksPerSecond);
            else Carry(turn/IslandSimulation.TicksPerSecond);
            var hip=bones[0];
            float high=LoadRise();
            hip.localPosition=Vector3.Lerp(hip.localPosition,rests[0]+new Vector3(-.019f,-.201f+.41f*high,.014f),bend);
            Rotate(Joint.Chest,-5+(64-61*high)*bend,-5*bend,-3*bend);
            Rotate(Joint.Head,7-31*bend,3*bend);
            if(draw!=72)
                Plant(new Step(-.103f,Sole,.062f*bend,0,-11),new Step(.105f,Sole,-.052f*bend,0,14));
            if(GroundLoad)
            {
                PlaceHand(true,new(-.128f,.116f,.424f));
                PlaceHand(false,new(.118f,.117f,.424f));
            }
        }

        private float LoadRise()=>LowerLoad>0 ? Clamp((PutDown.y-transform.position.y)/BodyScale,-.069f,.278f):0;

        private Quaternion Landing(float yaw)
        {
            if(island==null)return Quaternion.Euler(0,yaw,0);
            const float s=.143f;
            var p=PutDown;
            float dx=island.WorldPoint(p.x+s,p.z).y-island.WorldPoint(p.x-s,p.z).y;
            float dz=island.WorldPoint(p.x,p.z+s).y-island.WorldPoint(p.x,p.z-s).y;
            var tilt=Quaternion.FromToRotation(Vector3.up,new Vector3(-dx,s*2,-dz).normalized);
            return tilt*Quaternion.Euler(0,yaw,0);
        }

        private void HoldTimber(float turn)
        {
            var root=bones[0].localPosition;
            float start=LowerLoad>0 ? LowerLoad : Clamp01((pickupEnd-turn)/2.81f);
            float set=Ease(.132f,.943f,start);
            float release=LowerLoad>0?Ease(.725f,.994f,start):0;
            // Log centres are above the mesh origin. Keep the wood across the
            // forearms even while the pelvis rotates on the planted foot.
            float sway=Sin(stepTime*PI*2);
            var load=new Vector3(root.x*.58f,root.y+.059f,.255f);
            load=Vector3.Lerp(load,new(.005f,.072f+.93f*LoadRise(),.427f),set);
            var reach=load+new Vector3(0,.003f,-.049f);
            PlaceHand(true,reach+new Vector3(-.135f,.014f,0));
            PlaceHand(false,reach+new Vector3(.129f,.013f,0));
            var here=transform.TransformPoint(load);
            var rot=transform.rotation*Quaternion.Euler(-2,90+2*sway,3*sway);
            if(release>0)
            {
                // Approach the nearest equivalent orientation. End-for-end
                // turns read as a flip as soon as the bundle hits the ground.
                float d=DeltaAngle(rot.eulerAngles.y,PileAngle);
                float yaw=PileAngle+(Abs(d)>90?180:0);
                here=Vector3.Lerp(here,PutDown,release)+Vector3.up*(.121f*release*(1-release));
                rot=Quaternion.Slerp(rot,Landing(yaw),release);
            }
            bundle.transform.SetPositionAndRotation(here,rot);
        }
    }
}
