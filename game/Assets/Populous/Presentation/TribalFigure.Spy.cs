using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private bool tinderLit;

        private static void SpyClothing(Carver m)
        {
            var black=Ink(0x222726); var fold=Ink(0x323d37); var edge=Ink(0x495248);
            // The hood opens around the face. Its peak slopes back, leaving the forehead
            // and the small triangle of bare chest visible even in the front drawing.
            Vector3 Hood(int i,int band)
            {
                float a=Mathf.Lerp(.56f,2*Mathf.PI-.56f,i/10f);
                float x=Mathf.Sin(a), z=Mathf.Cos(a);
                return band switch {
                    0 => new(x*.101f,-.042f+.075f*Mathf.Max(0,z),z*.09f-.012f),
                    1 => new(x*.111f,.112f,z*.106f-.008f),
                    2 => new(x*.081f,.177f,z*.082f-.021f),
                    _ => new(x*.027f,.229f,z*.038f-.057f)
                };
            }
            var peak=new Vector3(0,.255f,-.085f);
            for (int i=0;i<10;i++)
            {
                var tint=i==0 || i==9 ? edge : i%3==0 ? fold : black;
                for (int band=0;band<3;band++)
                    m.Face(Joint.Head,tint,Hood(i,band),Hood(i+1,band),Hood(i+1,band+1),Hood(i,band+1));
                m.Face(Joint.Head,tint,Hood(i,3),Hood(i+1,3),peak);
            }
            for (int band=1;band<3;band++)
                m.Face(Joint.Head,fold,Hood(10,band),Hood(0,band),Hood(0,band+1),Hood(10,band+1));
            m.Face(Joint.Head,black,Hood(10,3),Hood(0,3),peak);

            Vector3 Cloak(int i,int band)
            {
                float a=Mathf.Lerp(.40f,2*Mathf.PI-.40f,i/12f);
                float x=Mathf.Sin(a), z=Mathf.Cos(a);
                return band switch {
                    0 => new(x*(.157f+.013f*Mathf.Cos(4*a)),-.094f+.065f*Mathf.Max(0,z),z*.109f-.009f),
                    1 => new(x*.177f,.053f,z*.124f),
                    2 => new(x*.171f,.125f,z*.111f),
                    _ => new(x*.075f,.173f,z*.071f)
                };
            }
            for (int i=0;i<12;i++)
            {
                var tint=i==0 || i==11 ? edge : i%3==0 ? fold : black;
                for (int band=0;band<3;band++)
                    m.Face(Joint.Chest,tint,Cloak(i,band),Cloak(i+1,band),Cloak(i+1,band+1),Cloak(i,band+1));
            }
            for (int side=-1;side<=1;side+=2)
                m.Loft(side<0 ? Joint.LeftArm : Joint.RightArm,fold,8,
                    S(-.129f,.055f,.059f,side*.037f,-.009f),S(-.072f,.072f,.075f,side*.019f),
                    S(-.005f,.078f,.080f),S(.031f,.054f,.059f,-side*.010f));
        }

        private static void MakeFireStarter(Carver m)
        {
            // A dark red implement stays in the empty-looking hand opposite the flame.
            m.Ball(Joint.LeftEquipment,Ink(0x702b25),0,-.002f,.015f,.050f,.032f,.052f,6);
            m.Ball(Joint.LeftEquipment,Ink(0x98462e),0,.022f,.014f,.042f,.016f,.045f,6);
            m.Loft(Joint.RightEquipment,Ink(0x955136),6,S(-.069f,.017f,.019f),S(.012f,.021f,.021f));
            var orange=Ink(0xf99311); orange.a=0;
            var yellow=Ink(0xffda43); yellow.a=0;
            m.Loft(Joint.RightEquipment,orange,6,S(-.006f,.013f,.013f),S(.028f,.034f,.028f),
                S(.060f,.023f,.019f,.009f),S(.12f,.001f,.001f,.026f));
            m.Loft(Joint.RightEquipment,yellow,5,S(.008f,.016f,.017f,0,.010f),
                S(.032f,.024f,.023f,0,.014f),S(.075f,.002f,.002f,-.008f,.012f));
        }

        private void PoseFireStarter(int draw,int frame)
        {
            var tinder=bones[(int)Joint.LeftEquipment]; var flame=bones[(int)Joint.RightEquipment];
            bool light=draw==136 && frame>=3 && frame<=10;
            tinder.localScale=draw==136 && frame>=1 && frame<=10 ? Vector3.one : Vector3.zero;
            flame.localScale=light ? Vector3.one : Vector3.zero;
            if (!light && tinderLit)
            {
                fireProperties.SetVector("_TinderLight",Vector4.zero);
                skin.SetPropertyBlock(fireProperties);
                tinderLit=false;
            }
            if (draw!=136 || frame<1) return;
            // Frames 1â€“2 bring both hands together. The light reaches the face on 3,
            // then the right hand goes to ground level and holds there on frames 5â€“10.
            float crouch=frame==4 || frame==11 ? .41f : frame>=5 && frame<=10 ? 1 : 0;
            var hip=bones[(int)Joint.Hip];
            Rotate(Joint.Chest,8+38*crouch,-7*crouch,5*crouch);
            Rotate(Joint.Head,-5+6*crouch);
            Rotate(Joint.LeftLeg,-9-108*crouch,0,-4-12*crouch);
            Rotate(Joint.RightLeg,5-55*crouch,0,4+11*crouch);
            Rotate(Joint.LeftKnee,15+127*crouch); Rotate(Joint.RightKnee,7+146*crouch);
            Rotate(Joint.LeftFoot,-6-19*crouch); Rotate(Joint.RightFoot,-12-78*crouch);
            float feet=Mathf.Min(transform.InverseTransformPoint(bones[(int)Joint.LeftFoot].position).y,
                                 transform.InverseTransformPoint(bones[(int)Joint.RightFoot].position).y);
            hip.localPosition+=Vector3.up*(rests[(int)Joint.LeftFoot].y-feet);
            var restLeft=frame==3 ? new Vector3(-.22f,.72f,.19f) : new Vector3(-.09f,.62f,.19f);
            var restRight=frame==3 ? new Vector3(.055f,.69f,.23f) : new Vector3(.072f,.61f,.19f);
            PlaceHand(true,Vector3.Lerp(restLeft,new Vector3(-.286f,.35f,.117f),crouch));
            PlaceHand(false,Vector3.Lerp(restRight,new Vector3(.176f,.073f,.292f),crouch));
            flame.rotation=transform.rotation*Quaternion.Euler(10+16*crouch,0,-11);
            if (light)
            {
                var tip=flame.TransformPoint(0,.06f,0);
                fireProperties ??= new MaterialPropertyBlock();
                fireProperties.SetVector("_TinderLight",new Vector4(tip.x,tip.y,tip.z,1));
                skin.SetPropertyBlock(fireProperties);
                tinderLit=true;
            }
        }
    }
}
