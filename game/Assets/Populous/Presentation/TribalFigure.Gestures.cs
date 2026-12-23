using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Role actions use the same start and end turns as the simulation. Pose
        // the actor first, then attach props to the blended wrists for this frame.
        private float gestureStart, bookLift, bookShown, bookTurn, flameBend, flameRaised;

        private float gripL,gripR;

        private void GestureHands(CharacterPose pose,int draw,float prayer,float turn)
        {
            float left=91,right=91;
            if(Outside==WildActivity.Drink)left=right=37;
            else if(Outside==WildActivity.Eat){left=34;right=62;}
            else if(draw is 320 or 304 or 312 or 416 or 144)
                left=right=17;
            else if(draw is 160 or 168 or 176 or 184)
            {
                left=24;
                right=draw==168?33:6;
            }
            else if(draw==56 || draw<0 && pose==CharacterPose.Push)
                left=right=4;
            else if(draw<0 && pose==CharacterPose.Pray)
                left=right=29-24*prayer;
            else if(firewarrior || draw is 72 or 80 || GroundLoad)
                left=right=55;
            else if(role!=UnitRole.Warrior && draw<0 && pose==CharacterPose.Idle && !Duel.Guard)
                left=right=51+6*Mathf.Sin(turn*.187f+offset);
            float k=first?1:1-Mathf.Exp(-elapsed*22);
            gripL=Mathf.Lerp(gripL,left,k);
            gripR=Mathf.Lerp(gripR,right,k);
            bones[^1].localRotation=Quaternion.Euler(-gripL,0,0);
            bones[^2].localRotation=Quaternion.Euler(-gripR,0,0);
        }

        private void TellStory(int draw,float age,float time)
        {
            bool opening=draw==160;
            bool point=draw==176;
            bool raise=draw==184;
            float duration=point?10:18;
            float arm=point||raise?Gesture(age,.45f,3.8f,duration-2.4f,duration+.3f):0;
            float reach=point||raise?Gesture(age,.06f,2.1f,duration-1.6f,duration+.55f):0;
            float t=2.31f*time+offset*5;
            float sway=Mathf.Sin(t),breath=Mathf.Sin(3.3f*t);
            float lift=bookLift=raise?Gesture(age,4.1f,9.2f,14.6f,18.3f):0;
            bookTurn=4.1f*sway-12*lift;
            bookShown=opening?Ease(1.82f,5.3f,age):1;
            float read=opening?Ease(3.1f,7.9f,age):1;
            float dip=raise?Gesture(age,1.65f,4.5f,4.9f,8.4f):0;
            bones[0].localPosition=new Vector3(.012f*sway,.459f+.011f*lift-.047f*dip+.005f*breath,0);
            Rotate(Joint.Hip,0,4*sway);
            Rotate(Joint.Chest,5+11*dip-13*arm-3*lift+breath,-10*reach-5*sway,2.5f*reach+2*sway);
            Rotate(Joint.Head,-3+9*read-13*arm-14*lift+3*breath,-14*read+17*reach+8*sway,-2*sway);
            Plant(new(-.11f,Sole,.04f,0,-10),new(.12f,Sole,-.072f,0,9));
            // The left wrist carries the volume throughout. A lateral invitation
            // precedes the lifted right hand, then the volume turns out to the crowd.
            Vector3 left=Vector3.Lerp(new(-.269f,.53f,.023f),new(-.115f,.675f,.225f),read);
            left=Vector3.Lerp(left,new(-.299f,.974f,.055f),lift);
            left+=new Vector3(-.011f*breath,.015f*sway-.045f*dip,.009f*breath);
            Vector3 right=Vector3.Lerp(new(.249f,.54f,.052f),new(.093f,.676f,.234f),read);
            right=Vector3.Lerp(right,new(.397f,.693f,.074f),reach);
            right=Vector3.Lerp(right,new(.278f,.995f,.102f),arm);
            right+=new Vector3(.024f*sway,.016f*breath-.04f*dip,.009f*breath);
            PlaceHand(true,left);
            PlaceHand(false,right);
        }

        private void Book(int draw,float time)
        {
            bool open=draw is 160 or 168 or 176 or 184;
            var book=bones[(int)Joint.RightEquipment];
            book.localScale=open ? Vector3.one*bookShown : Vector3.zero;
            if(open)
            {
                var wrist=bones[(int)Joint.LeftHand];
                book.SetPositionAndRotation(wrist.position+transform.TransformVector(new Vector3(-.012f,.035f,.016f)),
                    transform.rotation*Quaternion.Euler(Mathf.Lerp(-46,56,bookLift),-5+bookTurn,Mathf.Lerp(-9,3,bookLift)));
            }
        }

        private void Kindling(float age)
        {
            float approach=Gesture(age,.1f,3.1f,19.8f,24);
            float kindle=Gesture(age,4,6.1f,7.6f,11.7f);
            float low=flameBend=Gesture(age,7.1f,12.2f,19.5f,24.4f);
            flameRaised=Gesture(age,5.17f,6.82f,20.78f,23.24f);
            float stroke=low*Mathf.Sin(1.42f*age);
            bones[0].localPosition=new Vector3(-.016f*low,.464f-.203f*low,.014f+.019f*low);
            Rotate(Joint.Hip,0,-11*low);
            Rotate(Joint.Chest,5+49*low-8*kindle+4*stroke,-7*low+3*stroke,6*low);
            Rotate(Joint.Head,-4+8*approach+13*kindle-7*low+4*stroke,6*low);
            Plant(new(-.135f,Sole,.139f,0,-11),new(.121f,Sole+.072f*low+.022f*low*(1-low),-.087f-.083f*low,51*low,16));
            var left=Vector3.Lerp(new(-.246f,.53f,.089f),new(-.047f,.624f,.196f),approach);
            var right=Vector3.Lerp(new(.231f,.519f,.094f),new(.059f,.62f,.194f),approach);
            left=Vector3.Lerp(left,new(-.218f,.73f,.185f),kindle);
            right=Vector3.Lerp(right,new(.052f,.704f,.223f),kindle);
            PlaceHand(true,Vector3.Lerp(left,new(-.29f,.276f,.184f),low));
            PlaceHand(false,Vector3.Lerp(right,new(.154f+.044f*stroke,.096f,.357f+.023f*stroke),low));
        }

        private void Tinder(int draw,float age)
        {
            var tinder=bones[(int)Joint.LeftEquipment];
            var flame=bones[(int)Joint.RightEquipment];
            bool active=draw==136;
            tinder.localScale=active?Vector3.one*Gesture(age,.8f,2.6f,20.3f,23.5f):Vector3.zero;
            flame.localScale=active?new Vector3(1,1+.124f*Mathf.Sin(3.8f*age),1)*flameRaised:Vector3.zero;
            if (active)
                flame.rotation=transform.rotation*Quaternion.Euler(10+33*flameBend,7,-14);
            if (!active && !tinderLit)return;
            var tip=flame.TransformPoint(0,.085f,0);
            fireProperties??=new MaterialPropertyBlock();
            fireProperties.SetVector("_TinderLight",new Vector4(tip.x,tip.y,tip.z,active?flameRaised:0));
            skin.SetPropertyBlock(fireProperties);
            tinderLit=active;
        }

        private void Struggle(float time,int draw)
        {
            float t=time*11+offset*6.28f;
            float l=Mathf.Sin(t),r=Mathf.Sin(t-2.41f);
            if(bodySpeed>.38f)Travel(draw,time);
            else
            {
                bones[0].localPosition=rests[0]+new Vector3(.017f*l,-.025f+.028f*Mathf.Cos(t),.006f);
                Rotate(Joint.LeftLeg,-21+27*l,0,-8);
                Rotate(Joint.RightLeg,-24+31*r,0,9);
                Rotate(Joint.LeftKnee,34-6*l);
                Rotate(Joint.RightKnee,38-9*r);
            }
            Rotate(Joint.Chest,-4+6*r,11*l,9*r);
            Rotate(Joint.Head,-9+8*l,-9*r);
            Rotate(Joint.LeftArm,-113+42*l,-10,-46+17*r);
            Rotate(Joint.RightArm,-108+41*r,8,47+21*l);
            Rotate(Joint.LeftElbow,-38-30*r);
            Rotate(Joint.RightElbow,-34-25*l);
        }

        private void ThrowFire(float age)
        {
            float fly=Gesture(age,-.08f,.62f,1.12f,3.77f);
            float recoil=Gesture(age,.82f,2.5f,2.78f,5.43f);
            float crouch=1-Ease(1.69f,5,age);
            bones[0].localPosition=new Vector3(-.024f*fly,.446f-.075f*crouch,.055f*fly-.07f*recoil);
            Rotate(Joint.Hip,-4*recoil,-4*fly);
            Rotate(Joint.Chest,9+13*fly-16*recoil,23*recoil-12*fly,-6*fly);
            Rotate(Joint.Head,-5-8*fly+9*recoil,-14*recoil+13*fly);
            Rotate(Joint.LeftArm,-31-68*fly-21*recoil,0,-23+14*fly-25*recoil);
            Rotate(Joint.RightArm,-29-76*fly-17*recoil,0,25-14*fly+21*recoil);
            Rotate(Joint.LeftElbow,-62+44*fly+15*recoil);
            Rotate(Joint.RightElbow,-65+55*fly-7*recoil);
            Plant(new(-.109f,Sole,.117f,0,-11),new(.137f,Sole,-.094f,0,18));
        }
    }
}
