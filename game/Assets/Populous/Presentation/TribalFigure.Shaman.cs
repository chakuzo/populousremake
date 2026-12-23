using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private static void ShamanHeaddress(Carver m,int tribe,Color32 team,Color32 bright,Color32 trim,Color32 ochre,Color32 bone)
        {
            if (tribe==0)
            {
                Crown(m,team,bright,trim,ochre,bone);
                return;
            }
            var bark=Ink(0x433427);
            if (tribe==1)
            {
                // Dakini. Two pairs of wide horn-like ribs cross the red cylindrical cap.
                m.Loft(Joint.Head,bark,10,S(.104f,.101f,.084f),S(.202f,.099f,.079f));
                m.Loft(Joint.Head,team,10,S(.147f,.105f,.085f),S(.20f,.090f,.077f),S(.227f,.065f,.064f));
                m.Loft(Joint.Head,bright,10,S(.134f,.108f,.089f),S(.146f,.109f,.09f));
                for (int side=-1;side<=1;side+=2)
                {
                    float x=side;
                    CrestRib(m,new(.056f*x,.171f,-.012f),new(.233f*x,.259f,-.026f),new(.336f*x,.255f,-.035f),.036f,bone,Ink(0x9c9268));
                    CrestRib(m,new(.064f*x,.160f,-.014f),new(.254f*x,.134f,-.035f),new(.431f*x,.01f,-.050f),.039f,Ink(0xae9f6f),Ink(0x766d50));
                    CrestRib(m,new(.060f*x,.154f,-.036f),new(.203f*x,.090f,-.064f),new(.276f*x,.039f,-.081f),.022f,Ink(0x8e8059),bark);
                }
            }
            else if (tribe==2)
            {
                // Chumara. A copper sun with two lateral rays and an upright stepped finial.
                var bronze=Ink(0x88521e);var worn=Ink(0xb88337);var dark=Ink(0x5a3528);
                m.Loft(Joint.Head,dark,10,S(.102f,.108f,.092f),S(.155f,.143f,.10f),S(.211f,.118f,.095f),S(.236f,.073f,.069f));
                m.Loft(Joint.Head,bronze,10,S(.143f,.148f,.105f),S(.163f,.145f,.103f));
                m.Loft(Joint.Head,worn,8,S(.208f,.107f,.092f),S(.223f,.088f,.08f));
                foreach (int side in new[]{-1,1})
                {
                    float x=side;
                    CrestRib(m,new(.10f*x,.162f,-.018f),new(.228f*x,.188f,-.026f),new(.338f*x,.181f,-.037f),.051f,bronze,dark);
                    CrestRib(m,new(.077f*x,.214f,-.019f),new(.154f*x,.284f,-.030f),new(.207f*x,.333f,-.038f),.043f,worn,dark);
                }
                m.Loft(Joint.Head,bronze,6,S(.221f,.060f,.052f),S(.272f,.049f,.049f),S(.296f,.065f,.055f),S(.31f,.038f,.037f),S(.408f,.015f,.020f));
                m.Loft(Joint.Head,worn,6,S(.278f,.060f,.052f),S(.298f,.063f,.055f));
            }
            else
            {
                // Matak. A tall, deep, rounded hood drops over the nape, with narrow green side panels.
                var shade=Ink(0x433725);var fur=Ink(0x735e42);var top=Ink(0x958052);var green=Ink(0x557031);
                m.Loft(Joint.Head,shade,10,S(-.157f,.106f,.057f,0,-.065f),S(.043f,.121f,.073f,0,-.057f),S(.149f,.142f,.119f,0,-.023f));
                m.Loft(Joint.Head,fur,12,S(.097f,.148f,.134f,0,-.023f),S(.205f,.147f,.131f,0,-.027f),S(.288f,.105f,.10f,0,-.033f),S(.315f,.047f,.066f,0,-.033f));
                m.Loft(Joint.Head,green,8,S(.283f,.054f,.077f,0,-.021f),S(.322f,.033f,.058f,0,-.024f),S(.329f,.013f,.034f,0,-.029f));
                for (int side=-1;side<=1;side+=2)
                {
                    float x=side;
                    m.Panel(Joint.Head,green,new(x*.124f,.126f,.064f),new(x*.092f,.127f,.099f),new(x*.084f,-.146f,.056f),new(x*.110f,-.107f,.043f));
                    m.Feather(Joint.Head,new(x*.023f,.307f,-.067f),new(x*.109f,.185f,-.133f),.027f,fur,top);
                }
            }
        }

        private static void CrestRib(Carver m,Vector3 root,Vector3 elbow,Vector3 tip,float thickness,Color32 light,Color32 shadow)
        {
            Vector3 width=Vector3.Cross((tip-root).normalized,Vector3.forward)*thickness;
            Vector3 ridge=elbow+Vector3.forward*thickness*.65f;
            m.Panel(Joint.Head,light,root+width*.45f,elbow+width*.55f,tip,ridge);
            m.Panel(Joint.Head,shadow,root-width*.45f,ridge,tip,elbow-width*.55f);
        }

        private static void ShamanStaff(Carver m)
        {
            // Across the four tribe drawings the short dark shaft spans the closed right hand.
            m.Loft(Joint.RightEquipment,Ink(0x32261f),7,S(-.253f,.008f,.009f),S(-.212f,.014f,.017f),
                S(.037f,.019f,.017f),S(.211f,.014f,.014f),S(.258f,.021f,.018f),S(.281f,.010f,.009f));
            m.Loft(Joint.RightEquipment,Ink(0x956842),7,S(-.045f,.019f,.019f),S(.036f,.021f,.020f));
        }

        // Vertical displacement is measured from the bottom of the body in draw 520.
        private static readonly float[] CastLift={0,0,.035f,.142f,.21f,.29f,.325f,.325f,.29f,.21f,-.257f,-.13f};
        private static readonly float[] CastReach={0,.23f,.94f,1,1,1,1,1,1,.98f,.98f,.4f};

        private static float CastValue(float[] values,int frame,float fraction)
        {
            frame%=values.Length;
            int next=(frame+1)%values.Length;
            return Mathf.Lerp(values[frame],values[next],Mathf.SmoothStep(0,1,fraction));
        }

        private void PoseShamanHands(CharacterPose pose,int draw,int frame,float fraction,float voyageFrame)
        {
            var stick=bones[(int)Joint.RightEquipment];
            bool departed=draw is 352 or 360 || draw==680 && frame>=5;
            stick.localScale=departed ? Vector3.zero : Vector3.one;
            if (departed) return;
            Vector3 axis=new(.48f,.34f,-.80f);
            if (pose==CharacterPose.Cast && draw<0 && frame>=0)
            {
                float reach=CastValue(CastReach,frame,fraction);
                float lift=CastValue(CastLift,frame,fraction);
                float bend=frame==10 ? .095f*(1-fraction) : 0;
                var right=Vector3.Lerp(new(.226f,.52f,.10f),new(.470f,.752f,.045f),reach);
                var left=Vector3.Lerp(new(-.142f,.56f,.101f),new(-.469f,.76f,.037f),reach);
                PlaceHand(false,right+Vector3.up*(lift-bend));PlaceHand(true,left+Vector3.up*(lift-bend));
                float upright=frame<=1 ? reach : frame<=8 ? 1 : frame==9 ? 1-fraction : 0;
                axis=Vector3.Slerp(axis,Vector3.up,upright);
            }
            else if (pose==CharacterPose.Idle && draw<0 || draw==424)
            {
                float phase=voyageFrame<0 ? Mathf.Max(0,frame) : voyageFrame;
                axis.x+=.19f*Mathf.Sin(Mathf.Repeat(phase,5)*Mathf.PI*.4f);
                PlaceHand(true,new(-.144f,.565f,.095f));PlaceHand(false,new(.227f,.512f,.101f));
            }
            else
            {
                // Other actions keep their authored arm swing and carry the grip with the wrist.
                stick.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
                return;
            }
            stick.rotation=transform.rotation*Quaternion.FromToRotation(Vector3.up,axis.normalized);
        }
    }
}
