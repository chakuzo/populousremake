using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        internal Vector3 ContactPoint(CombatAction action)
        {
            if(shaman && action is CombatAction.Punch or CombatAction.Kick)return StaffLight;
            if(shaman && action==CombatAction.Push)
                return bones[(int)Joint.RightEquipment].TransformPoint(0,-.113f,0);
            if(action==CombatAction.Kick)
                return bones[(int)Joint.RightFoot].TransformPoint(.01f,-.022f,.109f);
            var hand=bones[(int)Joint.RightHand].position;
            if(action==CombatAction.Push) hand=(hand+bones[(int)Joint.LeftHand].position)*.5f;
            return hand+transform.forward*.037f;
        }

        // The authored path supplies the wind-up and the follow-through. Meet
        // the other silhouette for a few frames without stretching a limb.
        private void Connect(CharacterPose pose,float u)
        {
            bool pushing=pose==CharacterPose.Push,kicking=pose==CharacterPose.Kick;
            if(!pushing && !kicking && pose!=CharacterPose.Punch)return;
            float weight=kicking?Gesture(u,.302f,.422f,.48f,.635f):
                pushing?Gesture(u,.218f,.449f,.545f,.812f):Gesture(u,.198f,.356f,.421f,.645f);
            if(weight<=.001f)return;
            float d=Duel.Reach>.01f?Duel.Reach:BodyScale*.614f;
            float h=Duel.Height>.01f?Duel.Height:BodyScale*.62f;
            if(kicking)
            {
                // Fold up first. Set the heel close to the belt and point
                // the toe clear of the ground during extension.
                var target=new Vector3(.003f,h-.107f,d-.102f);
                ReachAcross(Joint.RightLeg,target,new Vector3(.19f,1,.13f),weight);
                var foot=bones[(int)Joint.RightFoot];
                foot.rotation=Quaternion.Slerp(foot.rotation,transform.rotation*Quaternion.Euler(-43,-6,4),weight);
                return;
            }
            if(pushing)
            {
                var spot=new Vector3(.066f,h+.017f,d-.067f);
                ReachAcross(Joint.RightArm,spot,new Vector3(.9f,-.62f,0),weight);
                spot.x=-spot.x;
                spot.y-=.016f;
                ReachAcross(Joint.LeftArm,spot,new Vector3(-1,-.77f,0),weight);
            }
            else
            {
                var target=new Vector3(.007f+.057f*Clamp((.38f-u)*6,-1,1),h+.023f,d-.074f);
                ReachAcross(Joint.RightArm,target,new Vector3(.56f,-.88f,-.05f),weight);
                if(role!=UnitRole.Warrior)Rotate(Joint.RightHand,3*weight,-8*weight,-10*weight);
            }
        }

        private Vector3 lastContact;
        internal void MeetOpponent(TribalFigure other,CombatAction action,float age)
        {
            bool kick=!shaman && action==CombatAction.Kick;
            var origin=transform.position;
            var chest=other.bones[(int)Joint.Chest].position;
            var spot=kick ? Vector3.Lerp(other.bones[0].position,chest,.48f) :
                chest+Vector3.up*(shaman && action==CombatAction.Kick?.045f:.012f);
            // Do not chase a defender that is already being driven back.
            Vector3 target=spot-transform.forward*.065f;
            if(age<=0 || (target-lastContact).sqrMagnitude>.18f)lastContact=target;
            else target=lastContact;
            var point=ContactPoint(action);
            var error=target-point;
            if(error.sqrMagnitude>.25f)return;
            var amount=Gesture(age,-1.5f,-.08f,.05f,1.15f);
            var offset=Vector3.ClampMagnitude(error,.109f)*amount;
            var local=Quaternion.Inverse(transform.rotation);
            if(shaman)
            {
                var staff=bones[(int)Joint.RightEquipment];
                var hand=bones[(int)Joint.RightHand].position;
                var axis=local*(StaffLight-staff.position).normalized;
                bool push=action==CombatAction.Push;
                var grip=local*(hand-origin+offset*(push?1:.67f));
                GripStaff(grip,axis,push?1:0,local*(point+offset-origin),push?0:amount);
            }
            else if(kick)
            {
                var foot=bones[(int)Joint.RightFoot];
                var angle=foot.rotation;
                ReachAcross(Joint.RightLeg,local*(foot.position-origin+offset),new Vector3(.19f,1,.13f),amount);
                foot.rotation=angle;
            }
            else
            {
                void Adjust(Joint arm,Joint hand,int side)
                {
                    var at=local*(bones[(int)hand].position-origin+offset);
                    ReachAcross(arm,at,new Vector3(.65f*side,-.82f,-.03f),amount);
                }
                Adjust(Joint.RightArm,Joint.RightHand,1);
                if(action==CombatAction.Push)Adjust(Joint.LeftArm,Joint.LeftHand,-1);
            }
        }

        private void ProtectFace(CharacterPose pose,float u,float turn)
        {
            float push=pose==CharacterPose.Push?Gesture(u,.022f,.21f,.73f,.95f):0;
            float jab=pose==CharacterPose.Punch?Gesture(u,.052f,.244f,.6f,.839f):0;
            float knee=pose==CharacterPose.Kick?Gesture(u,.031f,.224f,.63f,.85f):0;
            bool warrior=role==UnitRole.Warrior;
            float bounce=Sin(turn*.73f+offset*6.28f);
            var lead=BodyScale*new Vector3(-.118f-.061f*knee,.75f+.017f*bounce-.095f*jab,
                .221f-.101f*jab+.046f*knee);
            var rear=BodyScale*new Vector3(.119f,.728f-.026f*bounce,.157f-.061f*Duel.Prepare);
            if(warrior)lead+=new Vector3(-.024f,-.063f,.023f);
            ReachAcross(Joint.LeftArm,lead,new Vector3(-.41f,-1,-.09f),1-push);
            ReachAcross(Joint.RightArm,rear,new Vector3(.49f,-1,-.13f),
                (1-push)*(1-jab)*(1-knee)*(warrior?.62f:1));
        }

        private void ReachAcross(Joint start,Vector3 target,Vector3 pole,float mix)
        {
            int i=(int)start;
            var socket=bones[i];
            var hinge=bones[i+1];
            var end=bones[i+2];
            var goal=transform.position+transform.rotation*target;
            var axis=goal-socket.position;
            float distance=axis.magnitude;
            if(distance<.001f)return;
            axis/=distance;
            float upper=(hinge.position-socket.position).magnitude;
            float lower=(end.position-hinge.position).magnitude;
            float length=Clamp(distance,Abs(upper-lower)+.009f,upper+lower-.001f);
            float along=(length*length+upper*upper-lower*lower)/(length*2);
            var bend=Vector3.ProjectOnPlane(transform.rotation*pole,axis).normalized;
            var arm=axis*along+bend*Sqrt(Max(0,upper*upper-along*along));
            var first=socket.localRotation;
            var second=hinge.localRotation;
            socket.rotation=Quaternion.FromToRotation(hinge.position-socket.position,arm)*socket.rotation;
            hinge.rotation=Quaternion.FromToRotation(end.position-hinge.position,axis*length-arm)*hinge.rotation;
            socket.localRotation=Quaternion.SlerpUnclamped(first,socket.localRotation,mix);
            hinge.localRotation=Quaternion.SlerpUnclamped(second,hinge.localRotation,mix);
        }
    }
}
