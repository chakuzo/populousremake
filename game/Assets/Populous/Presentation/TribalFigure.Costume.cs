using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Soften only exact joins in one paint section. Preserve hard seams
        // between leather, beadwork and exposed skin.
        private static void SmoothSeams(Mesh mesh,List<Vector3> vertices,List<Color32> colours)
        {
            var norms=mesh.normals;
            var joined=new Dictionary<(Vector3,Color32),Vector3>(vertices.Count/3);
            for(int i=0;i<norms.Length;i++)
            {
                var key=(vertices[i],colours[i]);
                joined.TryGetValue(key,out var sum);
                joined[key]=sum+norms[i];
            }
            for(int i=0;i<norms.Length;i++)
            {
                var sum=joined[(vertices[i],colours[i])];
                if(sum.sqrMagnitude>.02f && Vector3.Dot(sum,norms[i])>0)
                    norms[i]=Vector3.Lerp(norms[i],sum.normalized,.81f).normalized;
            }
            mesh.normals=norms;
        }

        private void Dress(Carver m,int tribe,Color32 team,Color32 trim,Color32 bright)
        {
            if(shaman)return;
            var pale=Ink(0xffda8d);var brass=Ink(0xd18a32);var leaf=Ink(0x85a63f);
            var cord=Ink(0x573529);var dark=Ink(0x231d21);
            if(tribe==8)
            {
                // Gatherers are recognisable before they join a settlement.
                m.Loft(Joint.Head,dark,12,S(.104f,.087f,.079f),S(.157f,.134f,.126f),
                    S(.21f,.109f,.103f),S(.244f,.046f,.047f));
                for(int i=0;i<10;i++)
                {
                    float a=i*Mathf.PI*.2f;
                    var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    m.Feather(Joint.Head,Vector3.up*.154f+radial*.066f,Vector3.up*(i%3==0?.249f:.198f)+radial*.164f,.044f,dark,Ink(0x402c28));
                }
                m.Loft(Joint.Head,leaf,11,S(.093f,.096f,.094f),S(.114f,.1f,.091f));
                return;
            }
            if(brave)
            {
                m.Loft(Joint.Head,trim,14,S(.099f,.092f,.089f,0,.002f),S(.14f,.094f,.091f));
                m.Loft(Joint.Head,team,14,S(.104f,.094f,.091f,0,.002f),S(.133f,.097f,.096f));
                m.Loft(Joint.Head,bright,14,S(.129f,.098f,.098f),S(.135f,.098f,.097f));
                m.Ball(Joint.Head,brass,0,.119f,.096f,.017f,.017f,.006f);
                m.Ball(Joint.Head,dark,0,.176f,-.053f,.052f,.045f,.05f);
                m.Ball(Joint.Head,cord,0,.203f,-.062f,.04f,.018f,.037f);
                m.Ball(Joint.Head,dark,0,.223f,-.072f,.047f,.031f,.04f);
                m.Loft(Joint.Hip,brass,12,S(.012f,.143f,.104f),S(.024f,.14f,.102f));
                // A broad fold remains legible when the group faces away.
                for(int s=-1;s<=1;s+=2)
                {
                    m.Panel(Joint.Chest,trim,new(-.143f,.149f,.069f*s),new(-.104f,.161f,.081f*s),
                        new(.115f,-.033f,.074f*s),new(.071f,-.05f,.088f*s));
                    m.Panel(Joint.Chest,team,new(-.127f,.155f,.085f*s),new(-.094f,.157f,.082f*s),
                        new(-.006f,.079f,.121f*s),new(-.036f,.052f,.12f*s));
                    m.Panel(Joint.Chest,team,new(-.036f,.052f,.12f*s),new(-.006f,.079f,.121f*s),
                        new(.111f,-.027f,.082f*s),new(.075f,-.046f,.091f*s));
                    m.Ball(Joint.Chest,brass,-.034f,.077f,.119f*s,.024f,.024f,.009f);
                    m.Ball(Joint.Chest,pale,-.034f,.077f,.128f*s,.012f,.012f,.005f);
                    var arm=s<0?Joint.LeftArm:Joint.RightArm;
                    m.Loft(arm,team,10,S(-.091f,.047f,.062f,s*.028f,-.009f),S(-.061f,.054f,.066f,s*.021f,-.005f));
                    m.Loft(arm,brass,10,S(-.087f,.048f,.063f,s*.026f,-.007f),S(-.079f,.051f,.066f,s*.025f,-.007f));
                    var wrist=s<0?Joint.LeftElbow:Joint.RightElbow;
                    m.Loft(wrist,cord,10,S(-.124f,.033f,.041f,.011f*s,.028f),S(-.084f,.036f,.048f,.01f*s,.019f));
                    m.Loft(wrist,brass,10,S(-.091f,.036f,.047f,.011f*s,.022f),S(-.085f,.037f,.048f,.01f*s,.02f));
                }
            }
            if(role==UnitRole.Warrior)
            {
                m.Loft(Joint.Head,trim,12,S(.12f,.093f,.091f),S(.155f,.092f,.09f,0,-.008f));
                for(int j=-3;j<=3;j++)
                    m.Feather(Joint.Head,new(j*.014f,.127f,-.032f),new(j*.043f,.305f-.025f*Mathf.Abs(j),-.104f),
                        .033f,team,j%2==0?bright:pale);
                m.Loft(Joint.Chest,trim,12,S(-.015f,.124f,.095f),S(.096f,.197f,.117f),S(.14f,.176f,.093f),S(.179f,.078f,.086f));
                m.Loft(Joint.Chest,team,12,S(.009f,.143f,.103f),S(.094f,.20f,.12f),S(.123f,.191f,.115f));
                m.Loft(Joint.Chest,brass,12,S(.118f,.195f,.118f),S(.137f,.19f,.105f));
                m.Ball(Joint.Chest,pale,0,.098f,.13f,.038f,.042f,.019f);
            }
        }
    }
}
