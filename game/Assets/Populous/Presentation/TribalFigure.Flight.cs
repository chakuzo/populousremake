using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private bool flyingPose,inJaws;

        private void HeldAloft(float turn)
        {
            float cycle=turn*.89f+offset*6.28f;
            float swing=Sin(cycle*.62f),kick=Sin(cycle),pull=Cos(cycle*.72f);
            bones[0].localPosition=rests[0];
            Rotate(Joint.Hip,-24+13*swing,72+14*pull,-9+8*kick);
            Rotate(Joint.Chest,17-9*swing,-19+12*pull,-13*kick);
            Rotate(Joint.Head,-21+8*pull,-11-14*kick,18*swing);
            Rotate(Joint.LeftArm,-106-26*kick,15,-53-20*pull);
            Rotate(Joint.RightArm,-68+33*kick,-21,49+12*swing);
            Rotate(Joint.LeftElbow,-39-24*pull);
            Rotate(Joint.RightElbow,-48+21*pull);
            Rotate(Joint.LeftLeg,-22-31*kick,0,-21-9*swing);
            Rotate(Joint.RightLeg,-19+34*kick,0,16-8*swing);
            Rotate(Joint.LeftKnee,44+24*Cos(cycle));
            Rotate(Joint.RightKnee,39-26*Cos(cycle));
            Rotate(Joint.LeftFoot,15-14*kick);
            Rotate(Joint.RightFoot,19+8*kick);
        }

        // Sling the upper body back first. Knees fold as the fighter turns
        // in flight. Ease toward the heels, then break the fall on one hand.
        // On a slope the slide can leave the ground again.
        private void Toss()
        {
            float age=Flight.Age;
            float height=Flight.Height/BodyScale;
            float settle=Flight.Skid<0 ? 0 : Ease(.04f,1.18f,Flight.Skid);
            float lift=Ease(.012f,.292f,height);
            float tumble=Ease(.09f,.82f,height);
            float high=Ease(.5f,1.8f,height);
            float dropping=Ease(-.12f,.37f,Flight.Fall);
            float approach=1-lift;
            float reach=approach*(1-settle);
            float phase=age*.83f+offset*6.28f;
            float sway=Sin(phase);
            float speed=Clamp01(Flight.Speed*2.38f);
            float skid=Flight.Skid<0 ? 0 : Max(0,Flight.Skid-1);
            float slide=settle*(1-.69f*Ease(2.08f,7.12f,skid));
            float bounce=Gesture(skid/4,.01f,.19f,.26f,.77f);
            float tuck=(.31f+.35f*dropping+.23f*Sin(phase-.6f))*tumble;
            float flip=high*Sin(age*.46f)*21;
            float side=offset<.5f?-1:1;
            float swing=side*slide;
            float roll=side*(10*tumble+19*sway*high+12*slide+5*bounce);
            float stretch=17*lift+31*tumble;
            float turn=26*Sin(phase*.73f)*lift+13*roll/10;
            float tilt=-12-51*lift-14*tumble+flip;
            float dip=.25f*slide+.032f*bounce+.047f*reach;
            bones[0].localPosition=rests[0]+new Vector3(.071f*swing,-dip,-.096f*slide-.032f*tumble);
            Rotate(Joint.Hip,tilt,turn,roll);
            Rotate(Joint.Chest,2+29*tuck-17*slide,turn*-.63f,-roll*.5f);
            Rotate(Joint.Head,9+22*slide-21*reach+11*sway*tumble,-turn*.4f,-roll*.25f);
            // Open, reach for balance, brace. Keep the prop hand to the
            // outside of the head on the landing side.
            float catchL=Max(0,-swing),catchR=Max(0,swing);
            Rotate(Joint.LeftArm,-73-52*lift+28*sway*tumble+91*slide+13*catchL,0,-32-26*lift+13*catchL);
            Rotate(Joint.RightArm,-61-48*lift-28*sway*tumble+79*slide+14*catchR,0,39+22*lift-16*catchR);
            Rotate(Joint.LeftElbow,-23-25*tuck-31*catchR);
            Rotate(Joint.RightElbow,-29-13*lift-29*catchL);
            float a=-28-38*tuck-16*sway*tumble+11*lift;
            float b=-9-66*tuck+25*sway*tumble;
            Rotate(Joint.LeftLeg,a,0,-11);
            Rotate(Joint.RightLeg,b,0,10);
            Rotate(Joint.LeftKnee,43+21*tuck+11*sway);
            Rotate(Joint.RightKnee,24+stretch-11*sway);
            Rotate(Joint.LeftFoot,8+12*sway);
            Rotate(Joint.RightFoot,9-8*sway);

            // Transfer weight onto the trailing foot at touchdown. Preserve
            // the knee path through the transition from free to planted feet.
            if(approach>0)
            {
                var l=bones[9].localRotation;var r=bones[12].localRotation;
                var lk=bones[10].localRotation;var rk=bones[13].localRotation;
                var lf=bones[11].localRotation;var rf=bones[14].localRotation;
                float drag=slide*(.125f+.042f*speed);
                float scuff=slide*Sin(2.26f*skid)*.026f;
                float reachL=Max(0,scuff),reachR=Max(0,-scuff);
                Plant(new(-.134f,Sole+.008f+.011f*slide+reachL,.073f+drag+scuff,-9-9*slide,-16),
                    new(.129f,Sole+.008f+.013f*slide+reachR,-.044f+drag*1.26f-scuff,-7-11*slide,17));
                void FadeLimb(int id,Quaternion rotation)
                {
                    bones[id].localRotation=Quaternion.SlerpUnclamped(rotation,bones[id].localRotation,approach);
                }
                FadeLimb(9,l);FadeLimb(10,lk);FadeLimb(11,lf);
                FadeLimb(12,r);FadeLimb(13,rk);FadeLimb(14,rf);
                if(slide>.02f)
                {
                    ConnectPalm(-1,catchL);
                    ConnectPalm(1,catchR);
                    void ConnectPalm(int sign,float weight)
                    {
                        if(weight>.002f)
                            ReachAcross(sign<0?Joint.LeftArm:Joint.RightArm,
                                new Vector3(.16f*sign,.043f,-.156f),new Vector3(.42f*sign,0,-1),weight);
                    }
                }
            }
            if(shaman)
            {
                bones[(int)Joint.RightEquipment].rotation=transform.rotation*
                    Quaternion.Euler(21*lift+46*slide,-23-92*slide,-38-24*tumble-29*slide);
                if(casterLook!=CasterLook.Standard)FollowStep(Min(a,-74*slide),Max(b,54*slide));
            }
        }
    }
}
