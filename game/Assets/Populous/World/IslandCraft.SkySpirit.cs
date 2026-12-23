using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static PopulousRemake.SkySpirit;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Everything from the teeth to the tail is one indexed skinned mesh.
        // Texture coordinates describe the surface at rest. No world-space
        // projection across the eyes, claws or independently flexing wings.
        internal Mesh Spirit()=>new Drake(this).Build();

        private sealed partial class Drake
        {
            private readonly IslandCraft mesh;
            private readonly List<BoneWeight> weights=new(22000);
            private readonly List<Vector4> surface=new(22000);
            private static readonly Color32 Garnet=C(0xac2620), Char=C(0x291b2c),
                Auburn=C(0x661b21), Marrow=C(0xffe8b8), Lava=C(0xfe7027),
                Bronze=C(0xbf542b), Dark=C(0x120e19), Brass=C(0xf8b051),
                Oxblood=C(0x47182a);
            // See SkySpirit.shader for the corresponding materials.
            private const int Scales=0, Bone=1, Sail=2, Lacquer=3, Coal=4,
                Heraldry=5, Eye=6, Hide=7, Gold=8, Scute=9;
            private static Vector3 At(int joint)=>Rig[joint].point;
            private static Color32 Mix(Color32 a,Color32 b,float amount)=>Color32.Lerp(a,b,amount);
            internal Drake(IslandCraft art)=>mesh=art;

            internal Mesh Build()
            {
                Spine();
                Crown();
                for(int s=-1;s<=1;s+=2)
                {
                    Claws(s,false);
                    Claws(s,true);
                    Wing(s);
                }
                var result=mesh.Build("Kilnwing");
                var bind=new Matrix4x4[Rig.Length];
                for(int i=0;i<bind.Length;i++)bind[i]=Matrix4x4.Translate(-At(i));
                result.SetUVs(0,surface);
                result.bindposes=bind;
                result.boneWeights=weights.ToArray();
                return result;
            }

            private static BoneWeight Weight(int a,int b,float blend)
            {
                float t=Clamp01(blend);
                if(t>.5f){(a,b)=(b,a);t=1-t;}
                return new BoneWeight { boneIndex0=a,boneIndex1=b,weight0=1-t,weight1=t };
            }

            private const int SpineRig=-1, NearWing=-2, FarWing=-3;
            private static BoneWeight Skin(Vector3 p,int joint)
            {
                if(joint>=0)return new BoneWeight { boneIndex0=joint,weight0=1 };
                if(joint==SpineRig)
                {
                    if(p.z>.43f)return Weight(Throat,Skull,InverseLerp(.47f,.64f,p.z));
                    if(p.z>.1f)return Weight(Chest,Throat,InverseLerp(.125f,.345f,p.z));
                    if(p.z>-.52f)return Weight(Chest,Tail,InverseLerp(-.19f,-.433f,p.z));
                    int next=p.z>-.92f?Tail+1:p.z>-1.32f?Tail+2:Tail+3;
                    float centre=At(next).z;
                    return Weight(next-1,next,InverseLerp(centre+.158f,centre-.158f,p.z));
                }
                int arm=joint==NearWing?Left:Right;
                float x=Abs(p.x);
                // Follow the bend in the elbow. The innermost membrane is
                // sewn to the flank and the base of the tail.
                float span=x-.13f*Min(p.z,0);
                if(x<.215f && p.z<-.21f)return Weight(Tail,arm,InverseLerp(.137f,.215f,x));
                if(span<.34f)return Weight(Chest,arm,InverseLerp(.15f,.34f,span));
                if(span<.72f)return Weight(arm,arm+Elbow,InverseLerp(.37f,.657f,span));
                if(span<1.39f)return Weight(arm+Elbow,arm+Wrist,InverseLerp(.745f,1.102f,span));
                return Weight(arm+Wrist,arm==Left?LeftTip:RightTip,InverseLerp(1.41f,1.876f,span));
            }

            private void Vertex(Vector3 p,Vector3 n,Color32 ink,int joint,float u,float v,int type,float detail=0)
            {
                mesh.V(p,n,ink);
                weights.Add(Skin(p,joint));
                surface.Add(new Vector4(u,v,type,detail));
            }
            private void Stitch(int index,int stride,bool reverse=false)
            {
                int other=index-stride;
                if(reverse) { mesh.Indices(other,index-1,other-1); mesh.Indices(other,index,index-1); }
                else { mesh.Indices(other,other-1,index-1); mesh.Indices(other,index-1,index); }
            }

            // Sections of a bent elliptical horn, muscle or raised scale.
            // Transport the cross section along the centreline to avoid twists.
            private void Sweep(int joint,int type,Vector3 a,Vector3 mid,Vector3 b,
                float start,float belly,float end,Color32 root,Color32 tip,
                int sides=9,int length=7,float thick=1,float facets=0)
            {
                Vector3 forward=(mid-a).normalized;
                Vector3 side=Vector3.Cross(Abs(forward.y)>.93f?North:Up,forward).normalized;
                for(int i=0;i<=length;i++)
                {
                    float t=(float)i/length,inv=1-t;
                    Vector3 line=Vector3.Lerp(mid-a,b-mid,t);
                    Vector3 axis=line.normalized;
                    side=(side-axis*Vector3.Dot(side,axis)).normalized;
                    var normal=Vector3.Cross(axis,side);
                    Vector3 centre=a*(inv*inv)+mid*(2*t*inv)+b*(t*t);
                    float radius=inv*inv*start+2*t*inv*belly+t*t*end;
                    float slope=Lerp(belly-start,end-belly,t)/Max(.0001f,line.magnitude);
                    var paint=Mix(root,tip,SmoothStep(0,1,t));
                    for(int j=0;j<=sides;j++)
                    {
                        float u=(float)j/sides;
                        float sx=Sin(u*Tau),sy=Cos(u*Tau);
                        float ridge=1+facets*Cos(3*u*Tau);
                        var p=centre+(side*sx+normal*(sy*thick))*(radius*ridge);
                        var n=(side*sx+normal*(sy/thick)-axis*slope).normalized;
                        Vertex(p,n,Tone(paint,.92f+.08f*sy),joint,u,t,type,radius);
                        if(i>0 && j>0)Stitch(mesh.Count-1,sides+1,true);
                    }
                }
            }

            private void Oval(int joint,int type,Vector3 at,Vector3 radius,Color32 below,Color32 above,
                float slant=0,int segments=12)
            {
                Quaternion tilt=Quaternion.AngleAxis(slant,East);
                for(int i=0;i<=8;i++)
                {
                    float t=i*.125f,angle=PI*(t-.5f),h=Sin(angle);
                    for(int j=0;j<=segments;j++)
                    {
                        float u=(float)j/segments;
                        Vector3 dir=Around(u*Tau)*Cos(angle)+Up*h;
                        Vector3 n=new Vector3(dir.x/radius.x,dir.y/radius.y,dir.z/radius.z);
                        Vertex(at+tilt*Vector3.Scale(dir,radius),tilt*n.normalized,
                            Mix(below,above,t),joint,u,t,type);
                        if(i>0 && j>0)Stitch(mesh.Count-1,segments+1,true);
                    }
                }
            }

            // Width and height follow different curves. A broad chest narrows
            // behind the shoulders, then runs unbroken into a whip-like tail.
            private static readonly Vector4[] knots={
                new(0,-.145f,-2.142f,.001f),new(.038f,-.182f,-1.90f,.032f),
                new(.062f,-.173f,-1.54f,.059f),new(.084f,-.127f,-1.137f,.090f),
                new(.107f,-.069f,-.747f,.108f),new(.163f,-.024f,-.388f,.155f),
                new(.211f,-.013f,-.223f,.210f),new(.243f,-.008f,-.084f,.243f),
                new(.288f,.016f,.096f,.268f),new(.245f,.038f,.204f,.225f),
                new(.173f,.092f,.305f,.175f),new(.141f,.166f,.416f,.153f),
                new(.121f,.221f,.529f,.126f),new(.115f,.244f,.629f,.113f),
                new(.063f,.247f,.722f,.064f)
            };
            private static Vector4 Section(float v)
            {
                int i=Clamp(FloorToInt(v),0,knots.Length-2);
                var a=knots[Max(0,i-1)];var b=knots[i];var c=knots[i+1];var d=knots[Min(knots.Length-1,i+2)];
                float t=Clamp01(v-i);
                return b+.5f*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
            }
            private static Vector3 SkinPoint(Vector4 k,float a)=>new(k.x*Sin(a),k.y+k.w*Cos(a),k.z);

            private void Spine()
            {
                const int sides=32;
                for(int i=0;i<=(knots.Length-1)*4;i++)
                {
                    float t=i*.25f;
                    var k=Section(t);
                    for(int j=0;j<=sides;j++)
                    {
                        float u=j/(float)sides,angle=(u-.5f)*Tau;
                        var p=SkinPoint(k,angle);
                        var dz=SkinPoint(Section(t+.01f),angle)-SkinPoint(Section(t-.01f),angle);
                        var n=Vector3.Cross(dz,new Vector3(Cos(angle)*k.x,-Sin(angle)*k.w,0)).normalized;
                        float y=Cos(angle);
                        var ink=Mix(Char,Garnet,InverseLerp(-.53f,.87f,y));
                        ink=Mix(ink,Auburn,SmoothStep(0,1,(y-.69f)*3.1f));
                        Vertex(p,n,ink,SpineRig,u*16,k.z*13,Scales,1);
                        if(i>0 && j>0)Stitch(mesh.Count-1,sides+1);
                    }
                }
                // Brass-lined keel armour and paired rows of swept shoulder plates.
                for(int i=0;i<23;i++)
                {
                    float t=2+i*.49f;
                    var k=Section(t);
                    float h=k.w,w=k.x;
                    var foot=SkinPoint(k,PI);
                    Oval(SpineRig,Scute,foot+Up*h*.133f,new Vector3(.691f*w,.216f*h,.041f+.255f*w),
                        Mix(Bronze,Brass,.48f),Auburn,-13,10);
                    var spine=SkinPoint(k,0);
                    float r=.045f+.62f*h;
                    if(t>10)r+=.054f;
                    Sweep(SpineRig,Bone,spine-Up*(h*.24f),spine+Up*r-North*(r*.26f),
                        spine+Up*r*.90f-North*r*1.1f,r*.288f,r*.298f,.001f,Oxblood,
                        Mix(Lava,Brass,Max(0,t-11)*.33f),8,6,.69f,.076f);
                    if(i<6)continue;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var x=East*sign;
                        for(int j=0;j<2;j++)
                        {
                            float a=.65f+j*.62f;
                            var p=SkinPoint(k,a*sign);
                            var outward=x*Sin(a)+Up*Cos(a);
                            Sweep(SpineRig,Lacquer,p-outward*w*.17f+North*.042f,
                                p+outward*w*.27f-North*.038f,p+outward*w*.19f-North*(w*.7f+.028f),
                                w*.207f,w*.404f,.001f,j==0?Garnet:Oxblood,j==0?Bronze:Garnet,8,4,.34f,.08f);
                        }
                    }
                }
                for(int s=-1;s<=1;s+=2)
                {
                    var a=At(Tail+3)-North*.092f;
                    var bend=a+East*(s*.211f)-North*.226f;
                    Sweep(Tail+3,Lacquer,a,bend,new Vector3(s*.145f,-.134f,-2.142f),
                        .024f,.131f,.001f,Auburn,Lava,10,8,.34f);
                    Sweep(Tail+3,Gold,a+Up*.018f,bend+Up*.052f,new Vector3(s*.145f,-.134f,-2.142f),
                        .018f,.012f,.001f,Bronze,Brass,7,7);
                }
            }
        }
    }
}
