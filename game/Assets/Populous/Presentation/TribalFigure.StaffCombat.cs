using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Grip positions are in the same world units as the spacing between
        // combatants. Keep the staff rigid and solve the free hand onto it.
        private void GripStaff(Vector3 grip,Vector3 direction,float support,Vector3 aim=default,float lockOn=0)
        {
            var staff=bones[(int)Joint.RightEquipment];
            ReachAcross(Joint.RightArm,grip,new Vector3(.9f,-.65f,-.14f),1);
            Rotate(Joint.RightHand,-13,4,9);
            // The mask studies have different shoulder widths. Resolve the
            // direction before the character's non-uniform scale is applied.
            if(lockOn>0)
            {
                var hand=Quaternion.Inverse(transform.rotation)*(staff.position-transform.position);
                direction=Vector3.Slerp(direction.normalized,(aim-hand).normalized,lockOn);
            }
            var scale=transform.localScale;
            var shaft=new Vector3(direction.x/scale.x,direction.y/scale.y,direction.z/scale.z).normalized;
            staff.rotation=transform.rotation*Quaternion.FromToRotation(Vector3.up,shaft);
            if(support<=0)return;
            var second=staff.TransformPoint(0,-.234f,0);
            var left=Quaternion.Inverse(transform.rotation)*(second-transform.position);
            ReachAcross(Joint.LeftArm,left,new Vector3(-.85f,-.73f,.03f),support);
            Rotate(Joint.LeftHand,-13*support,-7*support,-16*support);
        }

        private void StaffExchange(CharacterPose action,float u,float turn)
        {
            bool shove=action==CharacterPose.Push;
            bool swing=action==CharacterPose.Punch;
            bool overhead=action==CharacterPose.Kick;
            float ready=action==CharacterPose.Idle ? Duel.Prepare : 0;
            float wind=Gesture(u,0,.202f,.224f,.421f);
            float thrust=Gesture(u,.187f,.456f,.494f,.827f);
            float drive=shove?thrust:thrust*.67f;
            float carry=Gesture(u,.456f,.646f,.674f,.99f);
            float lean=drive+carry*.45f;
            float breath=Sin(turn*.51f+offset*6.28f);
            float gather=ready*.55f+wind;
            float twist=14+gather*(swing?35:16)-thrust*(swing?49:18)-carry*(swing?43:15);
            float bend=8-(overhead?21:9)*gather+drive*(overhead?34:14)+carry*10+2*breath;
            float reach=Duel.Reach>.02f ? Duel.Reach : .378f;
            float height=Duel.Height>.02f ? Duel.Height : .351f;
            float load=.037f+(overhead?-.021f:.069f)*gather+.035f*drive+carry*.042f;
            float shift=.012f-.096f*gather+drive*(shove?.155f:.084f)+carry*.065f;
            float roll=2*breath-8*gather+10*carry;
            float check=Duel.Recoil*(1-.61f*thrust);
            bend-=13*check;
            roll+=7*check;
            twist-=11*check;
            shift-=.035f*check;
            load+=.045f*check;
            bones[0].localPosition=rests[0]+new Vector3(.049f*gather-.049f*lean,-load+.009f*breath,shift);
            Rotate(Joint.Hip,5*lean,twist*.35f,roll*.25f);
            Rotate(Joint.Chest,bend,twist*.65f,roll*.75f);
            Rotate(Joint.Head,-.73f*bend-16*check,-.81f*twist+13*check,-roll*.70f);
            Rotate(Joint.LeftArm,-22-29*gather+14*drive,0,-13-34*drive);
            Rotate(Joint.LeftElbow,-58-15*gather+31*drive);
            Rotate(Joint.RightArm,-23,0,26);
            Rotate(Joint.RightElbow,-53);
            float heel=.064f*drive+.036f*carry;
            float stride=Gesture(u,.097f,.351f,.673f,.987f);
            float lift=Gesture(u,.107f,.208f,.222f,.354f)+.56f*Gesture(u,.665f,.829f,.863f,.989f);
            Plant(new Step(-.14f,Sole+.047f*lift,.104f+.079f*stride,-9*lift,-12),
                new Step(.151f,Sole+heel,-.117f+.47f*heel,heel*502,21-14*drive));

            // Diagonal guard. In all three exchanges the hands stay on
            // the shaft. Only the lead hand releases during a wide cut.
            var grip=new Vector3(.103f,.465f+.012f*breath,.151f);
            var direction=new Vector3(.73f,.72f,.093f).normalized;
            grip+=new Vector3(.01f,.009f,-.043f)*ready;
            var aim=new Vector3(.008f,height+(overhead?.057f:.009f),reach-.081f);
            float support=1,lockOn=0;
            if(shove)
            {
                // Brace across the body and step through the opponent's
                // chest with the space between the hands.
                grip=Vector3.Lerp(grip,new Vector3(.113f,.445f,.072f),wind);
                grip=Vector3.Lerp(grip,new Vector3(.069f,height+.038f,reach-.09f),thrust);
                direction=Vector3.Slerp(direction,new Vector3(.76f,.69f,.16f),thrust);
                grip+=new Vector3(-.028f,.026f,.025f)*carry;
            }
            else if(swing || overhead)
            {
                // The two charges start from different sides of the
                // silhouette. Ease through the point of contact, letting
                // the wrist follow the staff into the recovery.
                float cock=Ease(.004f,.212f,u);
                float cut=Ease(.193f,.477f,u);
                float follow=Ease(.46f,.682f,u);
                float recover=Ease(.652f,1,u);
                var windGrip=overhead ? new Vector3(.14f,.707f,.033f) : new Vector3(.273f,.502f,-.065f);
                var windAxis=overhead ? new Vector3(.018f,.776f,-.634f) : new Vector3(.893f,.376f,-.238f);
                var strikeGrip=overhead ? new Vector3(.073f,height+.246f,reach-.307f) :
                    new Vector3(.194f,height+.118f,reach-.27f);
                var exitGrip=overhead ? new Vector3(-.023f,.294f,.208f) : new Vector3(-.035f,.404f,.205f);
                var exitAxis=overhead ? new Vector3(-.412f,-.701f,.577f) : new Vector3(-.926f,.149f,.344f);
                var reset=Vector3.Lerp(grip,overhead?new Vector3(.19f,.391f,.19f):new Vector3(.09f,.507f,.212f),
                    Gesture(u,.628f,.774f,.795f,.991f));
                grip=Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(grip,windGrip,cock),strikeGrip,cut),exitGrip,follow),reset,recover);
                var hitAxis=(aim-strikeGrip).normalized;
                var axis=Vector3.Slerp(direction,windAxis,cock);
                if(overhead)
                {
                    // Use the upright arc. A direct slerp between the
                    // loaded and downward positions can sweep sideways.
                    var high=new Vector3(.07f,.55f,.88f).normalized;
                    axis=Vector3.Slerp(axis,high,Ease(.186f,.337f,u));
                    axis=Vector3.Slerp(axis,hitAxis,Ease(.315f,.473f,u));
                }
                else axis=Vector3.Slerp(axis,hitAxis,cut);
                axis=Vector3.Slerp(axis,exitAxis,follow);
                var highGuard=overhead ? new Vector3(.67f,.13f,.74f) : new Vector3(-.15f,.94f,.305f);
                axis=Vector3.Slerp(axis,highGuard,Ease(.667f,.831f,u));
                direction=Vector3.Slerp(axis,direction,Ease(.806f,1,u));
                support=1-Gesture(u,.018f,.169f,.82f,.984f);
                lockOn=Gesture(u,.36f,.458f,.474f,.556f);
            }
            GripStaff(grip,direction,support,aim,lockOn);
            if(casterLook!=CasterLook.Standard)FollowStep(-15-21*lean,8+17*lean);
        }
    }
}
