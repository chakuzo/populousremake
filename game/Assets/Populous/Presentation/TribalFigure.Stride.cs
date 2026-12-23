using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Measure distance in standing heights. The bodies are narrower in Z
        // than Y, so convert again to model space for the foot targets only.
        // A full stride is the distance between two landings of the same foot.
        private float Sprint => Clamp01((bodySpeed-2.08f)/1.77f);
        internal static float Stride(float run,float fast) => Lerp(TrialMovement.WalkStride,1.334f+.73f*fast,run);
        private float StrideLength => Lerp(
            (Stride(running,Sprint)+.048f*(1-running)*Clamp01(bodySpeed-.31f))*(.975f+.05f*offset),
            Lerp(.630f,.834f,InverseLerp(.31f,1.08f,bodySpeed))*(.956f+.088f*offset),walking);

        private void Travel(int draw,float time)
        {
            float fast=Sprint;
            float length=StrideLength/ModelScale.z;
            // A watchful walk carries the weight on the planted foot for
            // more than half the cycle. Only faster strides get an air phase.
            float distance=Lerp(.419f,.388f+.027f*fast,running);
            float stance=Lerp(Min(.62f,distance/length),.582f,walking);
            float t=stepTime*2*PI;
            float swing=Cos(t+.67f),twist=Cos(t+.44f);
            float weight=Cos(t-stance*2.7f);
            // The pelvis is lowest as the standing foot passes underneath it.
            // The head travels a little less than the hips during the rebound.
            float air=.5f-.5f*Cos(2*(t-stance*2.74f));
            float height=.447f-.006f*running-.005f*fast+(.008f+.018f*running)*air;
            float surge=Clamp(bodySpeed-settledSpeed,-1,1.3f);
            float tilt=1.5f+5*running+1.7f*fast+1.6f*surge;
            float shift=Sin(t-.22f),pass=.5f-.5f*Cos(2*t-.57f);
            // On foot the body sinks onto the leading heel and rises as
            // it passes over the supporting leg. Transfer weight laterally.
            bones[0].localPosition=Vector3.Lerp(
                new Vector3((.009f-.002f*running)*weight,height,0),
                new Vector3(.019f*shift,.440f+.025f*pass,.005f*Sin(2*t-.4f)),walking);
            Rotate(Joint.Hip,Lerp(tilt,2.6f-pass,walking),
                Lerp(-(3.2f+4.8f*running)*twist,-6.8f*Cos(t-.03f),walking),
                Lerp(1.7f*weight-.5f*lean,3.2f*shift,walking));
            Plant(Footfall(-1,length,stance,fast),Footfall(1,length,stance,fast),striding:true);
            float bend=2+8*running+2.2f*fast+(.8f+1.6f*running)*air;
            float turn=(6.6f+9.4f*running)*Cos(t+.31f);
            // Let the eyes and leading shoulder anticipate a corner.
            if(walking>0)
            {
                float gaze=Sin(time*1.27f+offset*11);
                float shoulder=13.6f*Cos(t+.12f);
                float corner=walkTurn*.078f;
                Rotate(Joint.Chest,Lerp(bend+2*surge,2.5f+1.3f*Cos(2*t-.4f),walking),
                    Lerp(turn+.73f*lean,shoulder+corner,walking),
                    Lerp(-3.4f*weight-lean,-4.95f*shift-.49f*corner,walking));
                Rotate(Joint.Head,Lerp(2.2f-tilt-bend+1.1f*air-surge,-3.3f+1.4f*Sin(2*t-.19f),walking),
                    Lerp(-.46f*turn+lean*2,-.46f*shoulder+corner+8*gaze*gaze*gaze,walking),
                    Lerp(weight+lean,1.3f*shift+.27f*corner,walking));
            }
            else
            {
                Rotate(Joint.Chest,bend+2*surge,turn+.73f*lean,-3.4f*weight-lean);
                Rotate(Joint.Head,2.2f-tilt-bend+1.1f*air-surge,-.46f*turn+lean*2,weight+lean);
            }
            if(draw==72)Carry(time);
            else SwingArms(t,swing,air,fast);
            if(shaman && casterLook!=CasterLook.Standard)StrideCloth(t,twist,weight);
        }

        private void SwingArms(float t,float swing,float air,float fast)
        {
            // Swing against the *thigh*, which reverses before the opposite
            // foot lands. Absorb the next impact with a soft, bent elbow.
            bool shield=role==UnitRole.Warrior,brace=shield || preacher;
            float arc=(10+16*running+5*fast)*vigour;
            float pump=Cos(t+.34f);
            float opening=25+33*running+7*fast;
            float flex=(5+5*running)*pump;
            if(walking>0 && !shaman)
            {
                // The arm swings from the shoulder. The elbow folds on the
                // way forward and the loose hand follows a little later.
                float pendulum=Cos(t+.08f),handLag=Cos(t-.45f);
                float reach=18.6f*vigour*pendulum;
                float flexion=8.5f*Cos(t-.18f);
                Rotate(Joint.LeftArm,Lerp(-4-arc*swing*(brace?.32f:1),brace?-6-reach*.28f:3-reach,walking),
                    3,Lerp(-7-2*running,brace?-10:-3.1f-1.5f*pendulum,walking));
                Rotate(Joint.LeftElbow,Lerp(brace?-62-4*pump:-opening-flex,brace?-59-3*pendulum:-15-flexion,walking));
                Rotate(Joint.LeftHand,Lerp(4+3*pump,3+5*handLag,walking));
                Rotate(Joint.RightArm,Lerp(-4+arc*swing*(shield?.66f:1),shield?-7+reach*.56f:3+reach,walking),
                    -3,Lerp(7+2*running,shield?10:3.1f-1.5f*pendulum,walking));
                Rotate(Joint.RightElbow,Lerp(shield?-52+6*pump:-opening+flex,shield?-44+4*pendulum:-15+flexion,walking));
                Rotate(Joint.RightHand,Lerp(shield?37+5*pump:4-3*pump,shield?33-4*handLag:3-5*handLag,walking));
                return;
            }
            Rotate(Joint.LeftArm,-4-arc*swing*(brace?.32f:1),3,-7-2*running);
            Rotate(Joint.LeftElbow,brace?-62-4*pump:-opening-flex);
            Rotate(Joint.LeftHand,4+3*pump);

            if(!shaman)
            {
                Rotate(Joint.RightArm,-4+arc*swing*(shield?.66f:1),-3,7+2*running);
                Rotate(Joint.RightElbow,shield?-52+6*pump:-opening+flex);
                Rotate(Joint.RightHand,shield?37+5*pump:4-3*pump);
                return;
            }

            // Keep the grip beside the ribs and let the staff trail diagonally.
            // Cancel the wrist's rotation so the tip follows a shallow arc
            // independent of the angle of the elbow and the clan's mask.
            Rotate(Joint.RightArm,-7+arc*.47f*swing,-5,9.5f+1.6f*pump);
            Rotate(Joint.RightElbow,-43-8*running+3.4f*pump);
            Rotate(Joint.RightHand,-3,1,-3);
            var wrist=bones[(int)Joint.RightHand];
            float pitch=9+15*running+5*fast+4*Cos(t-.11f)+1.4f*air;
            bones[(int)Joint.RightEquipment].localRotation=Quaternion.Inverse(wrist.rotation)*
                transform.rotation*Quaternion.Euler(pitch,-6,-9+1.6f*pump);
        }

        private void StrideCloth(float t,float twist,float weight)
        {
            // Use the knees solved above, including slope and cornering.
            float Thigh(Joint leg)
            {
                var v=bones[(int)leg].localRotation*Vector3.down;
                return Atan2(-v.z,-v.y)*Rad2Deg;
            }
            float l=Thigh(Joint.LeftLeg),r=Thigh(Joint.RightLeg);
            float front=Clamp(Min(l,r)-3*running,-79,-5);
            float back=Clamp(Max(l,r)+7*running,4,49);
            float flutter=(2.1f+1.7f*running)*Sin(2*t-.64f);
            bones[FrontDrape].localRotation=Quaternion.Euler(front,2*twist,-2*weight);
            bones[BackDrape].localRotation=Quaternion.Euler(back,-2*twist,-2*weight);
            bones[FrontHem].localRotation=Quaternion.Euler(-.37f*front+flutter,0,weight);
            bones[BackHem].localRotation=Quaternion.Euler(-.29f*back-flutter+3*running,0,1.8f*weight);
            for(int i=FanLeft;i<=LocksRight;i++)
                bones[i].localRotation=Quaternion.Euler((i>=LocksLeft?1.05f:.42f)*flutter,0,-1.1f*twist);
        }

        // Cubic segment. Tangents are expressed per unit of swing phase,
        // allowing the ankle to leave and rejoin the ground at walking speed.
        private static float Shoe(float v,float a,float b,float x,float y,float m,float n)
        {
            float s=(v-a)/(b-a),q=1-s;
            return x+(y-x)*s*s*(3-2*s)+(b-a)*s*q*(q*m-s*n);
        }

        private static void Rock(float pitch,out float y,out float z)
        {
            float r=pitch*Deg2Rad;
            float pivot=pitch<0?-.055f:.111f;
            y=Sole*Cos(r)+pivot*Sin(r);
            z=pivot*(1-Cos(r))+Sole*Sin(r);
        }

        private Step WalkStep(int sign,float u,float length,float stance)
        {
            var foot=WalkTarget(sign,u,length,stance,out float pivot);
            ref var contact=ref (sign>0?ref rightSupport:ref leftSupport);
            return Support(foot,ref contact,u,stance,pivot);
        }

        private Step WalkTarget(int sign,float u,float length,float stance,out float pivot)
        {
            // Contact, load, mid-stance, heel lift and toe-off. The opposite
            // heel touches down before the toes of this foot leave the land.
            const float heel=-12.5f,toe=38;
            float x=sign*.059f;
            float reach=Min(.225f,.259f*length);
            float y,z,roll;
            if(u<stance)
            {
                float load=u/stance;
                roll=heel*(1-Ease(0,.165f,load))+toe*Ease(.57f,1,load);
                Rock(roll,out y,out pivot);
                z=reach-length*u+pivot;
            }
            else
            {
                // The knee folds before the ankle passes under the body.
                // The heel then swings ahead and starts drawing back by
                // touchdown, meeting the ground with no forward slip.
                float v=(u-stance)/(1-stance),slope=-length*(1-stance);
                Rock(toe,out float lift,out float behind);
                Rock(heel,out float land,out float ahead);
                float back=reach-length*stance+behind;
                float front=reach+ahead;
                float peak=front+.010f;
                z=v<.11f?Shoe(v,0,.11f,back,back-.012f,slope,0):
                    v<.53f?Shoe(v,.11f,.53f,back-.012f,.012f,0,.89f):
                    v<.88f?Shoe(v,.53f,.88f,.012f,peak,.89f,0):
                    Shoe(v,.88f,1,peak,front,0,slope);
                y=v<.21f?Shoe(v,0,.21f,lift,.177f,0,0):
                    v<.66f?Shoe(v,.21f,.66f,.177f,.104f,0,-.031f):
                    v<.85f?Shoe(v,.66f,.85f,.104f,.115f,-.031f,0):
                    Shoe(v,.85f,1,.115f,land,0,0);
                roll=Lerp(toe,49,Ease(0,.19f,v));
                roll=Lerp(roll,-16,Ease(.19f,.83f,v))+2.5f*Ease(.83f,1,v);
                Rock(roll,out float floor,out _);
                y=Max(y,floor);
                x+=sign*.017f*Sin(PI*v);
                pivot=behind*(1-Ease(0,.25f,v))+ahead*Ease(.81f,1,v);
            }
            // Place the heel along the arc. The shin and foot anticipate
            // where the hips will be in the middle of the next stance.
            float lead=Clamp(walkTurn*.25f,-19,19);
            x+=.74f*Sin(lead*Deg2Rad)*Max(0,z);
            return new Step(x,y,z,roll,sign*5+lead);
        }

        private Step Footfall(int sign,float length,float stance,float fast)
        {
            float u=Repeat(stepTime+(sign>0?0:.5f),1);
            float x=sign*(.085f-.02f*running);
            float start=.178f-.055f*running+.002f*fast;
            float land=-8+2*running+7*fast;
            float roll=25+9*running+6*fast;
            float y,z,pitch,pivot=0;
            if(walking>=1) return WalkStep(sign,u,length,stance);
            if(u<stance)
            {
                float load=u/stance;
                pitch=land*(1-Ease(0,.29f,load))+roll*Ease(.51f,1.11f,load);
                Rock(pitch,out y,out pivot);
                z=start-length*u+pivot;
            }
            else
            {
                // Fold the shin behind the runner first. Only then pass the
                // heel under the hips and reach forward for the next step.
                float v=(u-stance)/(1-stance);
                float speed=-length*(1-stance);
                float leave=roll*Ease(.51f,1.11f,1);
                Rock(leave,out float push,out float back);
                Rock(land,out float strike,out float front);
                float heel=-.214f-.063f*running-.019f*fast;
                float reach=.194f-.029f*running+.006f*fast;
                float pass=.056f+.02f*running;
                float through=.6f+.4f*running+.16f*fast;
                z=v<.183f?Shoe(v,0,.183f,start-length*stance+back,heel,speed*.65f,0):
                    v<.68f?Shoe(v,.183f,.68f,heel,pass,0,through):
                    v<.901f?Shoe(v,.68f,.901f,pass,reach,through,0):
                    Shoe(v,.901f,1,reach,start+front,0,speed);
                float rising=.130f+.056f*running+.028f*fast;
                float high=.121f+.115f*running+.055f*fast;
                float clear=.092f+.062f*running+.018f*fast;
                float rise=.08f+.32f*running;
                float fall=-.11f-.26f*running;
                y=v<.16f?Shoe(v,0,.16f,push,rising,.11f,rise):
                    v<.37f?Shoe(v,.16f,.37f,rising,high,rise,0):
                    v<.71f?Shoe(v,.37f,.71f,high,clear,0,fall):
                    v<.9f?Shoe(v,.71f,.9f,clear,.105f+.007f*fast,fall,-.17f):
                    Shoe(v,.9f,1,.105f+.007f*fast,strike,-.17f,0);
                float trail=26+39*running+9*fast;
                pitch=Lerp(leave,trail,Ease(0,.34f,v));
                pitch=Lerp(pitch,land-4,Ease(.34f,.846f,v))+4*Ease(.846f,1,v);
                Rock(pitch,out float floor,out _);
                y=Max(y,floor);
                x+=sign*.013f*Sin(PI*v);
            }
            ref var support=ref (sign>0?ref rightSupport:ref leftSupport);
            var foot=new Step(x,y,z,pitch,sign*(6-3*running));
            if(walking>0)
            {
                var contact=WalkTarget(sign,u,length,stance,out float rollOffset);
                foot=Transition(foot,contact,walking,0);
                pivot=Lerp(pivot,rollOffset,walking);
            }
            return Support(foot,ref support,u,stance,pivot);
        }
    }
}
