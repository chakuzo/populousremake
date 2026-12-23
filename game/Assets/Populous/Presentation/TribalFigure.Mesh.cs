using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // A horizontal cross-section. Its offsets are relative to its articulation.
        private readonly struct Section
        {
            internal readonly float Height, Width, Depth, X, Z;
            internal Section(float height, float width, float depth, float x = 0, float z = 0)
            {
                Height = height; Width = width; Depth = depth; X = x; Z = z;
            }
        }
        private static Section S(float y, float rx, float rz, float x = 0, float z = 0) => new Section(y,rx,rz,x,z);
        private static Color32 Ink(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private sealed partial class Carver
        {
            private readonly TribalFigure rig;
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly List<BoneWeight> weights = new List<BoneWeight>();
            private readonly List<int> indices = new List<int>();
            internal Carver(TribalFigure rig) { this.rig = rig; }

            // Flat faces give cheekbones, hands and folded cloth a readable plane at game zoom.
            internal void Face(Joint j, Color32 c, Vector3 a, Vector3 b, Vector3 d, Vector3? e = null)
            {
                int start = points.Count;
                Add(j,c,a); Add(j,c,b); Add(j,c,d);
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                if (e.HasValue)
                {
                    Add(j,c,e.Value);
                    indices.Add(start); indices.Add(start+2); indices.Add(start+3);
                }
            }

            private void Add(Joint j, Color32 tint, Vector3 local)
            {
                int i = (int)j;
                if (rig.hasBounds[i]) rig.jointBounds[i].Encapsulate(local);
                else { rig.jointBounds[i] = new Bounds(local,Vector3.zero); rig.hasBounds[i] = true; }
                points.Add(rig.rests[i]+local);
                colors.Add(tint);
                weights.Add(new BoneWeight { boneIndex0 = i, weight0 = 1 });
            }

            private static Vector3 On(Section s, int k, int count)
            {
                float a = (k+.5f)*Mathf.PI*2/count;
                return new Vector3(s.X+Mathf.Sin(a)*s.Width, s.Height, s.Z+Mathf.Cos(a)*s.Depth);
            }

            internal void Loft(Joint j, Color32 tint, int sides, params Section[] stack)
            {
                for (int i=0; i<sides; i++)
                {
                    for (int q=0; q<stack.Length-1; q++)
                        Face(j,tint,On(stack[q],i,sides),On(stack[q],i+1,sides),On(stack[q+1],i+1,sides),On(stack[q+1],i,sides));
                    var bottom = stack[0]; var top = stack[stack.Length-1];
                    Face(j,tint,new Vector3(bottom.X,bottom.Height,bottom.Z),On(bottom,i+1,sides),On(bottom,i,sides));
                    Face(j,tint,new Vector3(top.X,top.Height,top.Z),On(top,i,sides),On(top,i+1,sides));
                }
            }

            internal void Ball(Joint j, Color32 tint, float x,float y,float z,float w,float h,float d,int sides=8)
            {
                Loft(j,tint,sides,S(y-h,w*.45f,d*.42f,x,z),S(y-h*.41f,w*.91f,d*.9f,x,z),
                    S(y+h*.25f,w,d,x,z),S(y+h*.78f,w*.7f,d*.68f,x,z),S(y+h,w*.28f,d*.25f,x,z));
            }

            internal void Panel(Joint j, Color32 tint, Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                // Cloth and paint can be seen from either side as the wearer turns.
                Face(j,tint,a,b,c,d);
                Face(j,tint,d,c,b,a);
            }

            internal void Feather(Joint j, Vector3 root, Vector3 tip, float width, Color32 dark, Color32 light)
            {
                Vector3 axis = tip-root;
                Vector3 side = new Vector3(axis.y,-axis.x,0).normalized * width;
                Vector3 shoulder = root+axis*.43f;
                Vector3 ridge = shoulder + Vector3.forward * (width*.47f);
                Vector3 left = shoulder-side, right = shoulder+side;
                // The folded vanes and their back faces remain solid around an orbiting camera.
                Face(j,dark,root,ridge,left); Face(j,dark,ridge,tip,left);
                Face(j,light,root,right,ridge); Face(j,light,right,tip,ridge);
                Face(j,dark,root,left,tip,right);
            }

            internal Mesh Finish()
            {
                var mesh = new Mesh { name = rig.shaman ? "Shaman with reed crown" : rig.role.ToString() };
                mesh.SetVertices(points); mesh.SetColors(colors); mesh.boneWeights = weights.ToArray();
                rig.triangles = indices.ToArray();
                mesh.SetTriangles(indices,0);
                var bind = new Matrix4x4[rig.bones.Length];
                for (int i=0; i<bind.Length; i++) bind[i] = Matrix4x4.Translate(-rig.rests[i]);
                mesh.bindposes = bind;
                if (rig.preacher) AddMouthShape(mesh);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                if(IslandHud.Modern)SmoothSeams(mesh,points,colors);
                return mesh;
            }
        }

        private Mesh MakeMesh(int tribe)
        {
            var m = new Carver(this);
            var skinTone = Ink(shaman ? 0xb9764f : tribe==8 ? 0xb26742 : 0xc17f54);
            var lip = Ink(0x895139);
            var hair = Ink(0x2e2523);
            var hairLight = Ink(0x46382d);
            var hide = Ink(0x694432);
            var ochre = Ink(0xc58a45);
            var bone = Ink(0xe9cb8c);
            var (cloth, highlight, shadow) = tribe switch
            {
                1 => (0xb63837, 0xe55c47, 0x742c30),
                2 => (0xd9a126, 0xf5d463, 0x795526),
                3 => (0x3d8655, 0x77ba78, 0x28563d),
                8 => (0x946344,0xcdab5d,0x422817),
                _ => (0x246dc5, 0x64b4f2, 0x173d75)
            };
            var team = Ink(cloth); var bright = Ink(highlight); var trim = Ink(shadow);
            float chest = shaman ? .138f : brave ? .147f : firewarrior || preacher || spy ? .163f : .183f;
            m.Loft(Joint.Hip,skinTone,10,S(-.07f,.104f,.079f), S(.002f,.13f,.089f), S(.095f,.101f,.072f));
            m.Loft(Joint.Chest,skinTone,10,S(-.073f,.099f,.072f),S(-.025f,.106f,.079f),
                S(.048f,chest*.93f,.103f,0,.006f), S(.105f,chest,.103f,0,.009f),
                S(.15f,chest*.88f,.078f),S(.174f,.06f,.053f));
            m.Loft(Joint.Chest, skinTone,8,S(.135f,.053f,.047f),S(.209f,.048f,.049f,0,.006f));
            m.Loft(Joint.Hip,shaman || brave ? team : Ink(0x748059),12,S(-.075f,.134f,.091f),S(-.009f,.138f,.095f),
                S(.033f,.122f,.085f),S(.048f,.108f,.081f));
            m.Loft(Joint.Hip,brave ? trim : hide,12,S(.008f,.141f,.101f),S(.031f,.131f,.092f));
            if (!brave) m.Loft(Joint.Hip,ochre,12,S(.023f,.138f,.097f),S(.033f,.131f,.094f));
            for (int front=-1; front<=1; front+=2)
            {
                float f=front;
                // The tribe-coloured hanging panel is visible from the front and the rear.
                float hem = shaman ? -.264f : brave ? -.157f : -.201f;
                m.Panel(Joint.Hip,team,new Vector3(-.078f,.028f,f*.093f),new Vector3(.072f,.028f,f*.093f),
                    new Vector3(.041f,hem,f*.118f),new Vector3(-.056f,hem+.019f,f*.12f));
                m.Panel(Joint.Hip,bright,new Vector3(-.061f,hem+.058f,f*.119f),new Vector3(.049f,hem+.045f,f*.119f),
                    new Vector3(.047f,hem+.028f,f*.121f),new Vector3(-.059f,hem+.043f,f*.121f));
            }
            if (!brave) m.Ball(Joint.Hip, bone,0,.02f,.097f,.023f,.017f,.012f);
            if (shaman)
            {
                // A broad woven gorget slopes from her collarbone across the chest and shoulders.
                m.Loft(Joint.Chest,trim,10,S(.002f,.124f,.103f,0,.005f),S(.077f,.15f,.111f,0,.006f),S(.111f,.157f,.113f,0,.006f),S(.159f,.078f,.067f));
                m.Loft(Joint.Chest,team,10,S(.018f,.131f,.107f,0,.006f),S(.083f,.155f,.114f,0,.007f),S(.118f,.151f,.114f,0,.005f),S(.159f,.079f,.069f));
                m.Loft(Joint.Chest,ochre,10,S(.136f,.117f,.094f),S(.151f,.094f,.082f));
                m.Ball(Joint.Chest,bone,0,.099f,.111f,.029f,.034f,.011f,6);
            }
            else if (role==UnitRole.Warrior)
            {
                // The Warrior's diagonal tie meets the broad waist panel.
                m.Panel(Joint.Chest,hide,new Vector3(-.13f,.151f,.061f),new Vector3(-.107f,.162f,.071f),
                    new Vector3(.017f,.073f,.112f),new Vector3(-.005f,.054f,.11f));
                m.Panel(Joint.Chest,hide,new Vector3(-.005f,.054f,.11f),new Vector3(.017f,.073f,.112f),
                    new Vector3(.099f,-.032f,.055f),new Vector3(.084f,-.052f,.061f));
                m.Panel(Joint.Chest,hide,new Vector3(-.145f,.147f,-.052f),new Vector3(-.113f,.166f,-.059f),
                    new Vector3(.014f,.072f,-.103f),new Vector3(-.012f,.048f,-.102f));
                m.Panel(Joint.Chest,hide,new Vector3(-.012f,.048f,-.102f),new Vector3(.014f,.072f,-.103f),
                    new Vector3(.1f,-.033f,-.059f),new Vector3(.08f,-.052f,-.06f));
                m.Ball(Joint.Chest,ochre,-.067f,.118f,.103f,.014f,.017f,.009f);
            }

            // Broad temple, separate nose plane and a tapered jaw retain the face at closer zoom.
            m.Loft(Joint.Head,skinTone,10,S(.001f,.04f,.039f,0,.018f),S(.021f,.061f,.061f,0,.023f),
                S(.065f,.082f,.08f,0,.014f),S(.104f,.084f,.078f,0,.008f),S(.146f,.071f,.067f),S(.168f,.048f,.048f));
            m.Ball(Joint.Head,skinTone,0,.058f,.089f,.019f,.028f,.026f,6);
            if (preacher) m.SculptSpeakingMouth();
            else m.Ball(Joint.Head,lip,0,.031f,.083f,.028f,.005f,.005f,6);
            for (int side=-1; side<=1; side+=2)
            {
                float x = side;
                m.Ball(Joint.Head,skinTone,x*.08f,.072f,.003f,.018f,.026f,.019f);
                m.Ball(Joint.Head,hair,x*.036f,.081f,.087f,.019f,.005f,.005f,6);
                m.Ball(Joint.Head,hairLight,x*.033f,.095f,.083f,.026f,.006f,.006f,6);
                if (shaman)
                {
                    m.Ball(Joint.Head,hair,x*.071f,.021f,-.015f,.027f,.095f,.032f);
                    m.Ball(Joint.Head,bone,x*.088f,.046f,.013f,.013f,.021f,.016f);
                }
            }
            m.Loft(Joint.Head,hair,10,S(.10f,.083f,.075f,0,-.005f),S(.137f,.088f,.082f,0,-.009f),
                S(.168f,.074f,.071f,0,-.01f),S(.183f,.038f,.046f,0,-.008f));
            m.Ball(Joint.Head,hairLight,0,.091f,-.066f,.073f,shaman ? .101f : .061f,.057f);
            if (shaman) ShamanHeaddress(m,tribe,team,bright,trim,ochre,bone);
            else if (firewarrior) FirewarriorHelmet(m);
            else if (preacher) PreacherClothing(m);
            else if (spy) SpyClothing(m);
            else if (brave)
            {
                // Long, dark hair at the nape leaves the Brave’s forehead and shoulders bare.
                m.Loft(Joint.Head,hair,8,S(-.040f,.058f,.029f,0,-.067f),S(.035f,.080f,.040f,0,-.059f),
                    S(.110f,.082f,.054f,0,-.043f));
            }
            else
            {
                m.Loft(Joint.Head,team,10,S(.115f,.087f,.084f,0,-.003f),S(.13f,.09f,.085f,0,-.004f));
                m.Feather(Joint.Head,new Vector3(.021f,.133f,-.061f),new Vector3(.068f,.012f,-.115f),.015f,trim,team);
            }
            foreach (int side in new[] { -1,1 })
                Limbs(m,side,skinTone,team,bright,hide,ochre);
            if (shaman) ShamanStaff(m);
            if (role==UnitRole.Warrior) WarriorGear(m);
            if (preacher) MakeSermonBook(m);
            if (spy || brave) MakeFireStarter(m);
            if (firewarrior)
            {
                FirewarriorPalm(m,Joint.LeftEquipment,-1);
                FirewarriorPalm(m,Joint.RightEquipment,1);
            }
            if(IslandHud.Modern)Dress(m,tribe,team,trim,bright);
            return m.Finish();
        }

        private static void WarriorGear(Carver m)
        {
            // Role layer 2 in the original idle and attack frames shows a curved
            // pale blade on the right and a round guard on the opposite hand.
            Vector3 hilt=new(.005f,-.014f,.017f), edge=new(.007f,.081f,.226f), tip=new(.006f,.159f,.349f);
            Vector3 root=hilt+new Vector3(0,.022f,.036f);
            Vector3 spine=edge+new Vector3(0,.039f,-.02f);
            Vector3 ridge=edge+new Vector3(.016f,.014f,-.012f);
            Vector3 other=ridge-Vector3.right*.029f;
            var steel=Ink(0x8f9a85);var bright=Ink(0xb8bca2);var shade=Ink(0x647364);
            m.Panel(Joint.RightEquipment,Ink(0x674c35),new(-.013f,-.041f,-.019f),new(.015f,-.042f,-.02f),
                root+new Vector3(.011f,0,0),root-new Vector3(.011f,0,0));
            m.Face(Joint.RightEquipment,bright,root,ridge,tip);
            m.Face(Joint.RightEquipment,steel,root,tip,other);
            m.Panel(Joint.RightEquipment,shade,root,spine,tip,ridge);
            m.Panel(Joint.RightEquipment,steel,root,other,tip,spine);

            Vector3 centre=new(-.035f,.041f,.057f), outward=new(-.75f,.04f,.66f), across=new(.66f,0,.75f);
            Vector3 rim(int i)
            {
                float angle=i*Mathf.PI/5;
                return centre+across*(.106f*Mathf.Cos(angle))+Vector3.up*(.123f*Mathf.Sin(angle));
            }
            for (int i=0;i<10;i++)
            {
                Vector3 a=rim(i),b=rim(i+1), hub=centre+outward*.035f;
                m.Face(Joint.LeftEquipment,Ink(i%3==0 ? 0x889783 : 0x75826d),hub,a,b);
                m.Face(Joint.LeftEquipment,Ink(0x594d3d),centre-outward*.012f,b,a);
                m.Panel(Joint.LeftEquipment,Ink(0xa7a98a),a,b,Vector3.Lerp(b,hub,.09f),Vector3.Lerp(a,hub,.09f));
            }
        }

        private static void Crown(Carver m, Color32 team, Color32 bright, Color32 trim, Color32 ochre, Color32 bone)
        {
            var straw = Ink(0xc5b075); var shade = Ink(0x716849);
            // The original has a swept golden half-disc framing a tribe-coloured cap.
            for (int i=-8; i<=8; i++)
            {
                float angle = i * Mathf.Deg2Rad * 13f;
                float dx = Mathf.Sin(angle), dy = Mathf.Cos(angle);
                Vector3 root = new Vector3(dx*.074f,.136f+dy*.052f,-.049f);
                Vector3 tip = new Vector3(dx*(.298f + .009f*(i&1)),.077f+dy*(.234f-.012f*(i&1)),-.131f+.027f*dy);
                m.Feather(Joint.Head,root,tip,.049f, i%2==0 ? ochre : shade, i%2==0 ? bone : straw);
                Vector3 rear = root-Vector3.forward*.014f;
                m.Feather(Joint.Head,rear,Vector3.Lerp(root,tip,.63f)-Vector3.forward*.009f,.031f,trim,team);
                m.Feather(Joint.Head,root+Vector3.forward*.012f,Vector3.Lerp(root,tip,.62f)+Vector3.forward*.009f,
                    .021f, trim, i%2==0 ? team : bright);
            }
            m.Loft(Joint.Head,team,10,S(.118f,.092f,.087f),S(.157f,.088f,.084f),S(.196f,.054f,.054f));
            m.Loft(Joint.Head,ochre,10,S(.114f,.094f,.089f),S(.123f,.096f,.091f));
            m.Ball(Joint.Head,bone,0,.136f,.085f,.019f,.022f,.011f,6);
        }

        private void Limbs(Carver m,int side, Color32 flesh, Color32 team, Color32 bright,Color32 hide,Color32 ochre)
        {
            bool l = side < 0;
            float f=side, bulk=shaman ? .88f : brave ? .82f : firewarrior || preacher || spy ? .96f : 1.1f;
            Joint arm=l ? Joint.LeftArm : Joint.RightArm, elbow=l ? Joint.LeftElbow : Joint.RightElbow;
            Joint hand=l ? Joint.LeftHand : Joint.RightHand, thigh=l ? Joint.LeftLeg : Joint.RightLeg;
            Joint knee=l ? Joint.LeftKnee : Joint.RightKnee, foot=l ? Joint.LeftFoot : Joint.RightFoot;
            m.Loft(arm,flesh,8,S(-.165f,.036f*bulk,.037f,f*.045f,-.016f),S(-.104f,.047f*bulk,.052f,f*.031f,-.01f),
                S(-.052f,.061f*bulk,.062f,f*.019f),S(.002f,.062f*bulk,.065f),S(.034f,.04f*bulk,.047f,-f*.01f));
            if (!brave && !preacher && !spy) m.Loft(arm,team,8,S(-.081f,.058f*bulk,.061f,f*.024f,-.002f),S(-.059f,.062f*bulk,.063f,f*.021f));
            m.Loft(elbow,flesh,8,S(-.14f,.028f,.032f,f*.012f,.032f),S(-.077f,.038f*bulk,.045f,f*.01f,.013f),
                S(-.031f,.045f*bulk,.046f,f*.004f),S(.016f,.033f*bulk,.038f));
            if (!brave && !spy) m.Loft(elbow,shaman ? ochre : hide,8,S(-.123f,.033f,.036f,f*.01f,.027f),S(-.077f,.041f*bulk,.047f,f*.01f,.013f));
            if (!brave && !spy) m.Loft(elbow,shaman ? bright : ochre,8,S(-.093f,.04f*bulk,.044f,f*.011f,.019f),S(-.087f,.041f*bulk,.045f,f*.01f,.016f));
            m.Ball(hand,flesh,0,-.019f,.004f,.032f*bulk,.044f,.039f*bulk);
            m.Ball(hand,flesh,-f*.019f,-.018f,.026f,.02f,.023f,.022f);
            m.Loft(thigh,shaman ? flesh : Ink(0x677256),8,S(-.201f,.044f,.046f,f*.018f,.022f),
                S(-.125f,.055f,.068f,f*.015f,.013f),S(-.049f,.071f,.08f,f*.007f),S(.029f,.068f,.074f));
            m.Loft(knee,shaman ? flesh : Ink(0x58624b),8,S(-.203f,.03f,.034f,f*.012f,-.028f),S(-.125f,.04f,.045f,f*.01f,-.018f),
                S(-.069f,.051f,.06f,f*.005f,-.01f),S(-.012f,.045f,.051f),S(.017f,.04f,.045f));
            if (!brave && !spy) m.Loft(knee,shaman ? ochre : team,8,S(-.172f,.036f,.039f,f*.011f,-.023f),
                S(-.118f,.044f,.049f,f*.01f,-.016f));
            m.Loft(foot,hide,8,S(-.076f,.042f,.085f,0,.03f),S(-.061f,.046f,.09f,0,.032f),
                S(-.034f,.045f,.067f,0,.025f),S(.005f,.03f,.037f));
            m.Loft(foot,flesh,8,S(-.061f,.042f,.066f,0,.045f),S(-.043f,.043f,.065f,0,.045f),
                S(-.037f,.033f,.037f,0,.044f));
        }
    }
}
