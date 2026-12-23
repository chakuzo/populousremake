using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        internal VesselMotion Crossing;
        internal float LandingPhase=-1;
        internal int Seat;
        private GameObject paddle;
        private float stroke,dip,feather;
        private const float Grip=.183f;

        private void Balance(CharacterPose pose,int draw)
        {
            if(Crossing==null)return;
            // A caster and a lookout can still face their targets. Leave a
            // rower's entire skeleton in the boat frame, including through a turn.
            if(draw==408 || draw==424 && pose!=CharacterPose.Cast)
            {
                transform.rotation=Crossing.Frame.rotation;
                facingAngle=transform.localEulerAngles.y;
                lean=0;
            }
        }

        private void Lookout(float time)
        {
            var path=Crossing;
            float sway=Sin(time*2.41f+offset*6),look=Sin(time*1.27f+3*offset);
            int side=Seat==0?-1:1;
            float roll=path.Heel*4.1f;
            if(shaman)
            {
                ReadTrack(TrialMovement.Clip.Idle,0);
                bones[(int)Joint.Chest].localRotation*=Quaternion.Euler(2*sway,4*look,roll);
                bones[(int)Joint.Head].localRotation*=Quaternion.Euler(2-3*sway,14*look,-sway);
                bones[(int)Joint.RightArm].localRotation*=Quaternion.Euler(-4*sway,3*look,-2*sway);
                return;
            }

            // Bend the knees under acceleration. Reach for the rail on
            // the outside of the basket while the free arm counterbalances.
            bones[0].localPosition=rests[0]+new Vector3(.012f*look,-.032f-.034f*Abs(path.Surge),0);
            Rotate(Joint.Hip,0,0,roll*.32f);
            Rotate(Joint.Chest,6+2*sway+path.Surge*11,side*13+8*look,roll-4*side);
            Rotate(Joint.Head,5+5*look,side*11+13*sway,-2*side);
            Rotate(Joint.LeftArm,-14,0,-12);
            Rotate(Joint.RightArm,-10,0,13);
            Rotate(Joint.LeftElbow,-23-5*look);
            Rotate(Joint.RightElbow,-24+3*sway);
            Plant(new(-.122f,Sole,side*.067f,0,-9),new(.12f,Sole,-side*.062f,0,12),terrain:false);
            ReachAcross(side<0?Joint.LeftArm:Joint.RightArm,new Vector3(.201f*side,.296f,.034f+.016f*side),
                new Vector3(.8f*side,0,-1),1);
        }

        private void StepAshore(float t)
        {
            // Draw one knee up and counterbalance with the opposite arm.
            // The leading foot reaches out first, then the knees absorb the
            // landing before handing back to the walking or fighting pose.
            float lift=Sin(PI*t),reach=SmoothStep(0,1,InverseLerp(.29f,.78f,t));
            float bend=1-SmoothStep(0,1,InverseLerp(0,.31f,t));
            float contact=SmoothStep(0,1,InverseLerp(.74f,1,t));
            int side=(Seat&1)==0 ? 1 : -1;
            float crouch=.102f*bend+.075f*contact;
            if(shaman)ReadTrack(TrialMovement.Clip.Idle,0);
            bones[0].localPosition=rests[0]+new Vector3(.023f*lift*side,-crouch,.018f*lift);
            Rotate(Joint.Hip,3*lift,9*side*lift,2*side*lift);
            Rotate(Joint.Chest,7+17*bend+11*contact,-18*side*lift,-8*side*lift);
            Rotate(Joint.Head,-6-8*bend-6*contact,9*side*lift,5*side*lift);
            Rotate(Joint.LeftArm,-11-19*side*lift,0,-21-39*lift);
            Rotate(Joint.LeftElbow,-26-12*lift);
            Rotate(Joint.RightArm,shaman?-25:-11+19*side*lift,0,18+(shaman?16:37)*lift);
            Rotate(Joint.RightElbow,shaman?-44:-29-9*lift);
            Step Ankle(int leg)
            {
                bool lead=leg==side;
                float forward=lead ? .066f+.11f*lift+.035f*reach : -.05f-.1f*lift;
                float height=Sole+(lead ? .121f*(1-.68f*reach) : .078f)*lift;
                return new Step(.107f*leg,height,forward,(lead?-11:23)*lift,leg*8);
            }
            Plant(Ankle(-1),Ankle(1),terrain:false);
        }

        private void Row(float time)
        {
            var path=Crossing;
            if(path.Hull.IsBalloon){ Lookout(time);return; }
            int side=path.Side(Seat);
            float thrust=SmoothStep(0,1,path.Effort);
            // The bow sets the catch. Each pair follows slightly later. Lift
            // the blade and twist it flat on the return through the air.
            stroke=Repeat((path.Clock-path.Hull.LaunchTurn)/13.8f+(Seat-4)*.009f,1);
            float u=stroke*2*PI;
            float sweep=Cos(u)*thrust;
            float reach=Cos(u+.34f)*thrust;
            float breath=Sin(time*2.3f+offset*5.51f);
            dip=SmoothStep(0,1,InverseLerp(-.81f,.37f,Sin(u+.05f)))*thrust;
            feather=(1-dip)*(42+29*thrust)*side;
            float pace=path.Surge*6;
            var hip=bones[0];
            hip.localPosition=new Vector3(side*.009f,.193f+.009f*dip,-.003f);
            Rotate(Joint.Hip,2,side*(3-5*reach),0);
            Rotate(Joint.Chest,6+15*reach+4*dip+pace+breath,side*(8-20*reach),
                -side*(6+7*dip)+3.1f*path.Heel);
            Rotate(Joint.Head,-3-9*reach,-side*(7-16*reach)+6*breath,side*(6+3*dip));
            // Ankle targets are on the floorboard, below the seat.
            float floor=Sole-(VesselMotion.Thwart-.172f)/BodyScale;
            Plant(new(-.109f,floor,.2f+.028f*side,0,-7),new(.109f,floor,.2f-.028f*side,0,7),terrain:false);
            Rotate(Joint.LeftArm,-39,0,-23);
            Rotate(Joint.RightArm,-39,0,23);
            Rotate(Joint.LeftElbow,-58);
            Rotate(Joint.RightElbow,-58);
            var upper=side==1?Joint.LeftArm:Joint.RightArm;
            var lower=side==1?Joint.RightArm:Joint.LeftArm;
            // Aim the top and bottom grips along a single rigid shaft.
            // Project the pair into the common reach of both shoulders.
            float pull=side*path.Heel;
            float slope=.485f+.304f*dip+.039f*pull-.116f*thrust*(1-dip);
            float rake=.598f*sweep-.138f;
            Vector3 axis=new Vector3(side,-slope,rake).normalized;
            Vector3 hand=new(.018f*side+.006f*side*dip,.322f+.026f*dip+.009f*breath,.089f-.023f*sweep);
            var a=Quaternion.Inverse(transform.rotation)*(bones[(int)upper].position-transform.position);
            var b=Quaternion.Inverse(transform.rotation)*(bones[(int)lower].position-transform.position)-axis*Grip;
            float limit=.296f*BodyScale;
            for(int k=0;k<3;k++)
            {
                hand=a+Vector3.ClampMagnitude(hand-a,limit);
                hand=b+Vector3.ClampMagnitude(hand-b,limit);
            }
            ReachAcross(upper,hand,new Vector3(-side,-.71f,.13f),1);
            ReachAcross(lower,hand+axis*Grip,new Vector3(side,-.42f,-1),1);
        }

        private void ShowPaddle(int draw)
        {
            bool use=draw==408 && Crossing!=null && !Crossing.Hull.IsBalloon;
            if(!use)
            {
                if(paddle && paddle.activeSelf)paddle.SetActive(false);
                return;
            }
            if(!paddle)
            {
                if(!assets.Paddle)assets.Paddle=CarvePaddle();
                paddle=WorkProp("Carved paddle",Joint.Hip,assets.Paddle,assets.Paint,Vector3.zero);
                paddle.transform.SetParent(transform,false);
                paddle.transform.localScale=Vector3.one/BodyScale;
            }
            if(!paddle.activeSelf)paddle.SetActive(true);
            int side=Crossing.Side(Seat);
            var grip=bones[(int)(side==1?Joint.LeftHand:Joint.RightHand)];
            var shaft=bones[(int)(side==1?Joint.RightHand:Joint.LeftHand)];
            Vector3 axis=(shaft.position-grip.position).normalized;
            var rot=Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward,axis),axis);
            paddle.transform.SetPositionAndRotation(grip.position,rot*Quaternion.Euler(0,feather,0));
            grip.rotation=rot*Quaternion.Euler(0,side*68,side*88);
            shaft.rotation=rot*Quaternion.Euler(0,-side*42,-side*36);
        }

        private static Mesh CarvePaddle()
        {
            var v=new List<Vector3>();
            var c=new List<Color32>();
            var t=new List<int>();
            const int count=8;
            void Ring(float h,float w,float d,int colour)
            {
                int start=v.Count;
                for(int i=0;i<count;i++)
                {
                    float a=2*PI*i/count;
                    v.Add(new Vector3(Cos(a)*w,h,Sin(a)*d));
                    c.Add(Ink(colour));
                    if(start==0)continue;
                    int first=start+i,second=start+(i+1)%count;
                    t.Add(first-count);t.Add(first);t.Add(second-count);
                    t.Add(first);t.Add(second);t.Add(second-count);
                }
            }
            Ring(-.046f,0,0,0x81512b);
            Ring(-.041f,.033f,.015f,0xae7244);
            Ring(-.023f,.032f,.017f,0xedd485);
            Ring(-.014f,.014f,.013f,0x946230);
            Ring(.042f,.014f,.014f,0x815432);
            Ring(.218f,.013f,.013f,0x805529);
            Ring(.227f,.017f,.017f,0xe0ad59);
            Ring(.248f,.017f,.017f,0xe7bc71);
            Ring(.254f,.014f,.014f,0x935f37);
            Ring(.764f,.016f,.015f,0xb77b42);
            Ring(.803f,.02f,.016f,0x694327);
            Ring(.842f,.042f,.017f,0xd99a4e);
            Ring(.886f,.073f,.017f,0xda9147);
            Ring(.897f,.074f,.017f,0xf7d993);
            Ring(.905f,.075f,.018f,0x754127);
            Ring(.94f,.079f,.017f,0x89522d);
            Ring(.948f,.08f,.017f,0xf7d993);
            Ring(.961f,.079f,.016f,0xb7713f);
            Ring(1.087f,.067f,.012f,0x95542c);
            Ring(1.127f,.042f,.009f,0xd89c48);
            Ring(1.138f,0,0,0x734129);
            var mesh=new Mesh {name="Inlaid paddle"};
            mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0);mesh.RecalculateNormals();
            return mesh;
        }
    }
}
