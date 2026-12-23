using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private GameObject fruit;

        private void ShowFruit(int draw,float age)
        {
            float t=Repeat(age/23,1);
            float held=Outside==WildActivity.Eat && draw==16?
                Gesture(t,.121f,.183f,.513f,.66f):0;
            if(held>0 && !fruit)
            {
                if(!assets.Mango)assets.Mango=Mango();
                fruit=WorkProp("Foraged fruit",Joint.RightHand,assets.Mango,assets.Paint,Vector3.zero);
            }
            if(!fruit)return;
            if(fruit.activeSelf!=(held>.001f))fruit.SetActive(held>.001f);
            if(!fruit.activeSelf)return;
            var hand=bones[(int)Joint.RightHand];
            var arm=bones[(int)Joint.RightElbow];
            var tip=hand.position+(hand.position-arm.position).normalized*(BodyScale*.021f);
            fruit.transform.SetPositionAndRotation(tip+transform.TransformVector(-.019f,.017f,.012f),
                transform.rotation*Quaternion.Euler(7,57*t,-25+21*t));
            fruit.transform.localScale=Vector3.one*held;
        }

        private static Mesh Mango()
        {
            var v=new List<Vector3>();
            var colours=new List<Color32>();
            var indices=new List<int>();
            void Ovoid(Vector3 centre,Vector3 radius,Color32 dark,Color32 light,float tilt)
            {
                const int n=10;
                var roll=Quaternion.Euler(0,0,tilt);
                for(int j=0;j<=6;j++)
                {
                    float t=j/6f;
                    for(int i=0;i<n;i++)
                    {
                        float a=PI*2*i/n;
                        var d=new Vector3(Cos(a)*Sin(t*PI),-Cos(t*PI),Sin(a)*Sin(t*PI));
                        int k=v.Count;
                        v.Add(centre+roll*Vector3.Scale(d,radius));
                        colours.Add(Color32.Lerp(dark,light,t+.18f*d.z));
                        if(j==0)continue;
                        int next=i==n-1?k-n+1:k+1;
                        indices.Add(k-n);indices.Add(k);indices.Add(next);
                        indices.Add(k-n);indices.Add(next);indices.Add(next-n);
                    }
                }
            }
            Ovoid(Vector3.zero,new(.059f,.074f,.053f),Ink(0xc73513),Ink(0xffdb43),8);
            Ovoid(new(.044f,.081f,0),new(.024f,.056f,.012f),Ink(0x215a30),Ink(0x96ba28),-69);
            var result=new Mesh{name="Ripe mango"};
            result.SetVertices(v);result.SetColors(colours);result.SetTriangles(indices,0);
            result.RecalculateNormals();return result;
        }
    }
}
