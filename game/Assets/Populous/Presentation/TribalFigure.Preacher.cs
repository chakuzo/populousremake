using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private bool mouthOpen;

        private sealed partial class Carver
        {
            private int firstLip,lastLip;

            internal void SculptSpeakingMouth()
            {
                firstLip=points.Count;
                Ball(Joint.Head,Ink(0x573937),0,.031f,.092f,.032f,.0045f,.010f,6);
                lastLip=points.Count;
            }

            internal void AddMouthShape(Mesh mesh)
            {
                var delta=new Vector3[points.Count];
                float top=rig.rests[(int)Joint.Head].y+.0355f;
                for (int i=firstLip;i<lastLip;i++)
                    delta[i]=Vector3.down*(.032f*Mathf.Clamp01((top-points[i].y)/.009f));
                mesh.AddBlendShapeFrame("Speaking",100,delta,null,null);
            }
        }

        private static void PreacherClothing(Carver m)
        {
            // The peaked olive headdress has a diamond front and a sloping side.
            var dark=Ink(0x444e40); var olive=Ink(0x717f68); var light=Ink(0x93a089);
            m.Loft(Joint.Head,dark,8,S(.087f,.094f,.078f,0,.012f),S(.137f,.105f,.095f,0,.011f),
                S(.194f,.104f,.085f,0,.026f),S(.243f,.058f,.047f,0,.047f),S(.298f,.007f,.007f,0,.064f));
            var wool=Ink(0x52604f); var pink=Ink(0xd39aaa);
            m.Loft(Joint.Chest,wool,10,S(-.041f,.107f,.089f), S(-.014f,.113f,.094f),
                S(.049f,.158f,.113f,0,.005f),S(.106f,.17f,.114f,0,.007f),S(.147f,.135f,.087f));
            // A dark fall of hair covers the neck and most of the vest from behind.
            m.Loft(Joint.Head,Ink(0x282c28),8,S(-.173f,.057f,.032f,0,-.10f),S(-.092f,.082f,.047f,0,-.085f),
                S(.036f,.088f,.054f,0,-.068f),S(.121f,.079f,.059f,0,-.050f));
            Vector3 crown=new(0,.298f,.064f), brow=new(0,.104f,.108f), ridge=new(0,.198f,.12f);
            for (int side=-1;side<=1;side+=2)
            {
                float x=side;
                Vector3 corner=new(x*.110f,.187f,.053f);
                m.Face(Joint.Head,side<0 ? olive : light,brow,ridge,corner);
                m.Face(Joint.Head,side<0 ? light : olive,corner,ridge,crown);
                m.Face(Joint.Head,side<0 ? olive : light,corner,crown,ridge);
                m.Face(Joint.Head,side<0 ? light : olive,corner,ridge,brow);
                // A cropped olive vest leaves the pink edging and chest visible.
                m.Panel(Joint.Chest,Ink(0xb57550),new(0,.146f,.097f),new(x*.077f,.139f,.095f),
                    new(x*.051f,.074f,.121f),new(0,.025f,.118f));
                m.Panel(Joint.Chest,pink,new(x*.073f,.142f,.100f),new(x*.093f,.133f,.100f),
                    new(x*.022f,.024f,.122f),new(x*.006f,.023f,.123f));
                var shoulder=side<0 ? Joint.LeftArm : Joint.RightArm;
                m.Loft(shoulder,pink,8,S(-.081f,.066f,.069f,x*.020f),
                    S(-.052f,.069f,.072f,x*.017f),S(-.032f,.06f,.064f,x*.013f));
            }
        }

        private static void MakeSermonBook(Carver m)
        {
            // Original side and rear views reveal the brown cover; the raised
            // front view shows two pale olive leaves and a dark central crease.
            const Joint j=Joint.RightEquipment;
            var cover=Ink(0x644831); var edge=Ink(0x967b58); var shadow=Ink(0x596958); var lit=Ink(0x85937c);
            for (int side=-1;side<=1;side+=2)
            {
                float x=side;
                Vector3 a=new(0,-.009f,-.117f),b=new(x*.21f,.045f,-.123f);
                Vector3 c=new(x*.214f,.05f,.123f),d=new(0,-.008f,.117f);
                m.Panel(j,cover,a,b,c,d);
                Vector3 a1=new(0,.007f,-.11f),b1=new(x*.198f,.065f,-.11f);
                Vector3 c1=new(x*.202f,.070f,.111f),d1=new(0,.008f,.106f);
                m.Panel(j,edge,a,a1,b1,b); m.Panel(j,edge,b,b1,c1,c); m.Panel(j,edge,c,c1,d1,d);
                m.Panel(j,side<0 ? lit : shadow,a1,b1,c1,d1);
                Vector3 upper=Vector3.up*.002f;
                m.Panel(j,side<0 ? shadow : lit,a1+upper,Vector3.Lerp(a1,b1,.21f)+upper,
                    Vector3.Lerp(d1,c1,.21f)+upper,d1+upper);
            }
        }

        private void PoseSermonBook(int draw,int frame)
        {
            var book=bones[(int)Joint.RightEquipment];
            // Front and side book drawings alternate an open and closed mouth.
            // The overhead drawing uses the opposite phase after the book rises.
            bool openingMouth=draw switch
            {
                168 => (frame&1)==1,
                176 => frame is 1 or 3 or 5 or 7,
                184 => frame is 1 or 3 or 5 or 7 || frame>=8 && frame<=16 && (frame&1)==0,
                _ => false
            };
            if (openingMouth!=mouthOpen)
            {
                mouthOpen=openingMouth;
                skin.SetBlendShapeWeight(0,mouthOpen ? 100 : 0);
            }
            bool opening=draw==160;
            bool show=opening ? frame>=2 : draw is 168 or 176 or 184;
            book.localScale=show ? Vector3.one : Vector3.zero;
            if (!show)
            {
                if (opening && frame==1)
                {
                    PlaceHand(true,new(-.23f,.59f,.09f));
                    PlaceHand(false,new(.35f,.555f,.045f));
                }
                return;
            }

            // The book stays in his left hand. Draw 176 raises the empty right
            // hand; only the longer draw 184 lifts the book above the headdress.
            bool gesture=draw is 176 or 184;
            float point=gesture && frame>=2 && frame<=(draw==176 ? 9 : 17) ? 1 : 0;
            float raised=gesture && frame>=3 && frame<=(draw==176 ? 8 : 16) ? 1 : 0;
            float lift=draw!=184 ? 0 : frame is 7 or 16 ? .42f : frame is >=8 and <=15 ? 1 : 0;
            var left=new Vector3(-.095f,.68f,.237f);
            var right=Vector3.Lerp(new(.091f,.665f,.226f),new(.389f,.693f,.065f),point);
            right=Vector3.Lerp(right,new(.331f,.999f,.025f),raised);
            left=Vector3.Lerp(left,new(-.35f,.978f,.056f),lift);
            if (opening && frame==2)
            {
                left=new(-.407f,.720f,.07f);
                right=new(.368f,.583f,.04f);
            }
            PlaceHand(true,left);
            PlaceHand(false,right);
            // At chest level the front view sees the back cover. As he raises
            // the book he tips the pages out to the congregation.
            var wrist=bones[(int)Joint.LeftHand];
            book.SetPositionAndRotation(wrist.position+transform.TransformVector(new Vector3(-.020f,.031f,.016f)),
                transform.rotation*Quaternion.Euler(Mathf.Lerp(-58,55,lift),Mathf.Lerp(-7,-21,lift),Mathf.Lerp(-8,0,lift)));
        }

    }
}
