using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // A paid plan must remain recognisable and selectable before anybody
        // brings timber. Keep the gap in the rope facing the actual entrance.
        internal Mesh Survey(int model,int tribe)
        {
            workshop=true;
            int left=0,right=0,front=0,back=0;
            BuildingPlots.VisitFootprint(model,0,(x,z)=>
            {
                left=Mathf.Min(left,x);right=Mathf.Max(right,x);
                front=Mathf.Max(front,z);back=Mathf.Min(back,z);
            });
            float cx=(left+right)*.5f,cz=(back+front)*.5f;
            float dx=(right-left)*.5f+.39f,dz=(front-back)*.5f+.39f;
            var cloth=Clan(tribe);
            Vector3 Post(float x,float z,bool tall=false)
            {
                var p=new Vector3(x,0,z);
                var cap=p+Vector3.up*(tall?.88f:.44f);
                Beam(p-Vector3.up*.29f,cap,.057f,.051f,Cedar,6);
                Beam(cap,cap+Vector3.up*.048f,.054f,.045f,Oak,6);
                Beam(cap-Vector3.up*.088f,cap-Vector3.up*.012f,.059f,.059f,Gold);
                if(tall)
                {
                    var a=cap-Vector3.up*.025f;
                    var b=a+new Vector3(.41f,-.06f,.06f);
                    var c=b+new Vector3(.14f,.01f,-.095f);
                    var d=new Vector3(.02f,-.25f,0);
                    Quad(a,b,b+d,a+d,cloth,Tone(cloth,.69f));
                    Tri(b,c,b+d*.43f,cloth);
                    Tri(b+d*.43f,c+d,b+d,cloth);
                    var mark=a+new Vector3(.16f,-.139f,.023f);
                    Lump(mark,new Vector3(.072f,.078f,.019f),Cream,4,.03f);
                }
                return p+Vector3.up*.31f;
            }
            void Rope(Vector3 a, Vector3 b)
            {
                var mid=(a+b)*.5f-Vector3.up*.077f;
                Beam(a,mid,.022f,.023f,C(0xd6a965),5);
                Beam(mid,b,.023f,.022f,C(0xeacc91),5);
            }
            var p0=Post(-dx,dz,true);var p1=Post(dx,dz);
            var p2=Post(dx,-dz);var p3=Post(-dx,-dz);
            Rope(p1,p2);Rope(p2,p3);Rope(p3,p0);
            if(dx>.8f)
            {
                Rope(p0,Post(-.42f,dz));
                Rope(p1,Post(.42f,dz));
            }
            for(int i=0;i<3;i++)
            {
                var p=new Vector3(-dx*.64f,.061f+i*.061f,-dz*.63f+i*.096f);
                Beam(p,p+new Vector3(.7f,.008f,.031f),.073f,.066f,i==2?Oak:Cedar,6);
            }
            // The Spy hut's fixed half-cell offset is applied once by HousePivot.
            // For every rotation the entrance faces the worker approach cell.
            var pivot=model==6?Vector3.zero:new Vector3(cx,0,cz);
            var facing=TrainingHut.PlanApproach(model,0);
            TransformPart(0,pivot,facing.z<0?Quaternion.Euler(0,180,0):Quaternion.identity,Vector3.one);
            return Build("Marked building site");
        }
    }

    internal sealed partial class WorldScenery
    {
        internal Mesh PlanBuilding(int model,Tribe owner) => Village(model,(int)owner,0,4);
        internal static Vector3 PlanPivot(int model,int orientation) => HousePivot(model,orientation);
    }

    public sealed partial class WorldLandscape
    {
        internal Mesh PlanBuilding(int model,Tribe owner) => scenery.PlanBuilding(model,owner);
    }

    public sealed partial class IslandSession
    {
        internal Mesh PlanBuilding(int model) => landscape.PlanBuilding(model,Sim.Viewer);
    }
}
