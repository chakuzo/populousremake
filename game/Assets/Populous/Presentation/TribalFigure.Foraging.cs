using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        internal WildActivity Outside;
        private float watchStarted=-1;

        internal Vector3 CuppedHands => (bones[(int)Joint.LeftHand].position+bones[(int)Joint.RightHand].position)*.5f;
        internal float DrinkPhase { get; private set; }

        private void TakeWater(float age,float time)
        {
            // Sink into a squat. Dip both palms, bring them to the chin, tip
            // the head back to sip and lower the hands before reaching again.
            float cycle=DrinkPhase=Repeat(age/(21+offset*3),1);
            float sip=Gesture(cycle,.128f,.495f,.665f,.94f);
            float head=Gesture(cycle,.388f,.581f,.715f,.891f);
            float scoop=Gesture(cycle,.028f,.305f,.336f,.528f);
            float lean=Sin(time*3.61f+offset*6.28f);
            bones[0].localPosition=new Vector3(.012f*lean,.236f+.062f*sip,-.059f+.034f*scoop);
            Rotate(Joint.Hip,3,2*lean,0);
            Rotate(Joint.Chest,57-39*sip+1.36f*lean,2*lean);
            Rotate(Joint.Head,-17-14*head,2.74f*lean);
            Plant(new(-.153f,Sole,.129f,0,-22),new(.153f,Sole,-.097f,0,24));
            float z=.344f-.19f*sip+.115f*scoop;
            float y=.081f+.513f*sip+.026f*head;
            float width=.061f-.02f*sip;
            PlaceHand(true,new(-width,y+.008f,z));
            PlaceHand(false,new(width,y,z));
            Rotate(Joint.LeftHand,8-29*head,31,-61);
            Rotate(Joint.RightHand,8-29*head,-31,61);
        }

        private void EatFruit(float age,float time)
        {
            float cycle=Repeat(age/23,1);
            float pick=Gesture(cycle,0,.145f,.201f,.346f);
            float bite=Gesture(cycle,.268f,.48f,.589f,.81f);
            float taste=Gesture(cycle,.426f,.581f,.754f,.941f);
            float breath=Sin(time*2.1f+offset*6.28f);
            float chew=2.93f*Sin(21*time)*taste;
            bones[0].localPosition=new Vector3(.014f*breath+.023f*pick,.455f+.011f*pick-.014f*bite,.018f*pick);
            Rotate(Joint.Hip,1,4*breath-7*pick);
            Rotate(Joint.Chest,4+9*pick+5*bite,-5*breath-13*pick+7*bite,3.27f*breath);
            Rotate(Joint.Head,9-29*pick-7*taste+chew,13-12*bite,-2*breath);
            Plant(new(-.119f,Sole,.099f,0,-11),new(.113f,Sole,-.054f,0,6));
            PlaceHand(true,new(-.139f-.05f*pick,.514f+.062f*bite,.186f+.031f*pick));
            var hand=Vector3.Lerp(new(.149f,.553f,.233f),new(.186f,.938f,.341f),pick);
            var mouth=transform.InverseTransformPoint(bones[(int)Joint.Head].position)+new Vector3(.045f,.004f,.132f);
            PlaceHand(false,Vector3.Lerp(hand,mouth,bite));
            Rotate(Joint.LeftHand,0,22,-51);
            Rotate(Joint.RightHand,-12,14,45+18*bite);
        }

        private void LookAround(float time)
        {
            Rest(time);
            if(watchStarted<0 || time<watchStarted || first)watchStarted=time;
            float sweep=Sin(time*1.56f+offset*6.28f);
            float lift=Gesture(Repeat((time-watchStarted)/7.2f,1),.024f,.142f,.54f,.646f);
            Rotate(Joint.Chest,5+3*sweep,6*sweep-10*lift,2*sweep);
            Rotate(Joint.Head,-6+2.7f*sweep,13*sweep+7*lift);
            var hand=transform.InverseTransformPoint(bones[(int)Joint.Head].position)+new Vector3(.073f,.153f,.139f);
            PlaceHand(false,Vector3.Lerp(new(.239f,.373f,.066f),hand,lift));
            Rotate(Joint.RightHand,-3,31*lift,68*lift);
        }
    }
}
