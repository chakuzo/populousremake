using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private GameObject bundle, hatchet;
        internal bool Felling,GroundLoad,Joinery;
        internal float LowerLoad,PileAngle;
        internal Vector3 PutDown;
        internal float LastStroke { get; private set; } = -100;
        internal bool MalletHead(out Vector3 head)
        {
            head=default;
            if(!(Felling || Joinery) || !hatchet || !hatchet.activeInHierarchy)return false;
            head=hatchet.transform.TransformPoint(new Vector3(0,.206f,0));
            return true;
        }

        // A fresh task begins by lifting the tool. Each worker has a small
        // variation in tempo, including when the entire group starts together.
        private float ChopPhase(float turn,float workAge)
        {
            const float hit=.494f;
            float span=7.61f+.94f*offset;
            float t=workAge/span+.061f*offset;
            LastStroke=t<hit ? -100 : turn-Mathf.Repeat(t-hit,1)*span;
            return Mathf.Repeat(t,1);
        }

        private GameObject WorkProp(string label,Joint joint,Mesh mesh,Material paint,Vector3 position)
        {
            var prop=new GameObject(label);
            prop.transform.SetParent(bones[(int)joint],false);
            prop.transform.localPosition=position;
            prop.AddComponent<MeshFilter>().sharedMesh=mesh;
            prop.AddComponent<MeshRenderer>().sharedMaterial=paint;
            return prop;
        }

        private void ShowWorkProps(int draw)
        {
            bool carrying=draw==72 || draw==80;
            if (carrying && !bundle)
            {
                if (!assets.Load) assets.Load=TimberStockpiles.CarriedBundle();
                if (!assets.Timber) assets.Timber=new Material(Resources.Load<Shader>("Timber"));
                bundle=WorkProp("Carried timber",Joint.Chest,assets.Load,assets.Timber,new Vector3(0,-.013f,.174f));
                bundle.transform.localRotation=Quaternion.Euler(0,90,0);
                bundle.transform.localScale=IslandHud.Modern ? TimberStockpiles.BundleScale/BodyScale :
                    new Vector3(.58f,.49f,.61f);
            }
            if (bundle && bundle.activeSelf!=carrying) bundle.SetActive(carrying);
            bool equipped=draw==88 && !GroundLoad;
            if (equipped && !hatchet)
            {
                if (!assets.Hatchet) assets.Hatchet=MakeHatchet();
                hatchet=WorkProp("Stone tool",Joint.RightHand,assets.Hatchet,assets.Paint,new Vector3(0,-.015f,0));
            }
            if (hatchet && hatchet.activeSelf!=equipped)hatchet.SetActive(equipped);
        }

        private Quaternion toolSwing;
        private void Builder(float up,float down)
        {
            // The trailing hand cups the handle while the leading hand steers
            // the head. The model follows the wrist through the transition.
            float high=up*(1-down);
            Vector3 grip=Vector3.Lerp(new(.065f,.634f,.25f),new(.099f,.959f,.104f),high);
            grip=Vector3.Lerp(grip,new(.048f,.46f,.345f),down);
            toolSwing=Quaternion.Euler(26-74*high+96*down,-19*high-4*down,-33+12*down);
            var axis=toolSwing*Vector3.up;
            PlaceHand(false,grip+Vector3.up*.013f);
            PlaceHand(true,grip-.111f*axis-new Vector3(.023f,-.014f,.011f));
        }

        private static Mesh MakeHatchet()
        {
            var vertices=new List<Vector3>();
            var colours=new List<Color32>();
            var triangles=new List<int>();
            void RingSegment(Vector3 endA,Vector3 endB,Vector2 widthA,Vector2 widthB,Color32 colour)
            {
                Vector3 Point(Vector3 end,Vector2 width,int i)
                {
                    float angle=i*Mathf.PI/3;
                    return end+new Vector3(Mathf.Cos(angle)*width.x,0,Mathf.Sin(angle)*width.y);
                }
                for (int i=0;i<6;i++)
                {
                    int start=vertices.Count;
                    vertices.Add(Point(endA,widthA,i)); vertices.Add(Point(endB,widthB,i));
                    vertices.Add(Point(endB,widthB,i+1)); vertices.Add(Point(endA,widthA,i+1));
                    for (int k=0;k<4;k++) colours.Add(colour);
                    triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                }
            }
            if(IslandHud.Modern)
            {
                void Band(float low,float high,float r,float d,float endX,float endZ,int colour)
                {
                    RingSegment(new(0,low,0),new(0,high,0),new(r,d),new(endX,endZ),Ink(colour));
                }
                Band(-.164f,-.132f,.017f,.017f,.027f,.027f,0x734026);
                Band(-.132f,-.116f,.029f,.029f,.028f,.028f,0xf4bd5c);
                Band(-.116f,.174f,.021f,.021f,.016f,.016f,0x643a2a);
                for(int k=0;k<4;k++)
                    Band(.034f+k*.024f,.049f+k*.024f,.019f,.019f,.019f,.019f,0xd49743);
                Band(.127f,.151f,.022f,.022f,.043f,.044f,0xe2ac4b);
                Band(.151f,.177f,.044f,.088f,.063f,.114f,0x33414c);
                Band(.177f,.225f,.063f,.114f,.063f,.114f,0x6b8387);
                Band(.225f,.246f,.064f,.115f,.051f,.096f,0xb3c6ae);
                Band(.246f,.249f,.051f,.096f,0,0,0xb3c6ae);
                Band(.143f,.185f,.047f,.044f,.075f,.047f,0xad6525);
                Band(.185f,.225f,.075f,.047f,.075f,.047f,0xf8bd52);
                Band(.225f,.254f,.075f,.047f,.041f,.041f,0xf9de96);
                Band(.254f,.265f,.041f,.041f,0,0,0x2c715d);
            }
            else
            {
                var socket=new Vector3(0,.136f,.014f);
                RingSegment(new Vector3(0,-.046f,0),socket,new Vector2(.010f,.012f),new Vector2(.015f,.013f),Ink(0x785236));
                RingSegment(socket-new Vector3(0,.020f,0),socket+new Vector3(0,.010f,.022f),
                    new Vector2(.010f,.034f),new Vector2(.023f,.049f),Ink(0x586354));
                RingSegment(socket+new Vector3(0,.010f,.022f),socket+new Vector3(0,.048f,.034f),
                    new Vector2(.023f,.049f),new Vector2(.004f,.029f),Ink(0x828b73));
            }
            var mesh=new Mesh {name=IslandHud.Modern?"Builder's mallet":"Knapped stone tool"};
            mesh.SetVertices(vertices); mesh.SetColors(colours); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals();
            return mesh;
        }

        // The original work groups consist of four poses, advancing once per simulation turn.
        private static float WorkCurve(float frame,float a,float b,float c,float d)
        {
            float t=Mathf.Repeat(frame,4);
            float blend=Mathf.SmoothStep(0,1,t-Mathf.Floor(t));
            return t<1 ? Mathf.Lerp(a,b,blend) : t<2 ? Mathf.Lerp(b,c,blend) :
                t<3 ? Mathf.Lerp(c,d,blend) : Mathf.Lerp(d,a,blend);
        }
    }
}
