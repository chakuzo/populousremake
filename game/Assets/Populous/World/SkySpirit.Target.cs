using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SkySpirit
    {
        private static readonly Vector3[] pins={
            new(.137f,-.016f,-.44f),new(.536f,-.134f,-.99f),
            new(1.188f,-.112f,-.918f),new(1.802f,-.063f,-.742f),
            new(2.287f,-.016f,-.395f),new(2.552f,.041f,.147f)
        };
        internal static Vector3 WingEnd(int side,int j)
        {
            var p=pins[j];
            p.x*=side;
            return p;
        }

        // Pick on the posed skeleton. A single box would turn the stretch
        // of empty ground behind each downstroke into an airborne target.
        internal float Intersect(Ray ray,float limit)
        {
            float hit=float.PositiveInfinity;
            float cut=Min(limit+.08f,hit);
            if(!Ball(Sternum,3.3f,false))return hit;
            float scale=joints[Chest].lossyScale.x;
            Ball(Sternum,.351f);
            Link(joints[Tail].position,joints[Throat].position,.26f);
            Link(joints[Throat].position,joints[Skull].position,.205f);
            Link(joints[Skull].position,Muzzle,.228f);
            for(int j=0;j<4;j++)
            {
                var tail=joints[Tail+j];
                var end=j<3?joints[Tail+j+1].position:tail.TransformPoint(Vector3.back*.601f);
                Link(tail.position,end,.181f-.027f*j);
            }
            for(int s=-1;s<=1;s+=2)
            {
                int arm=s<0?Left:Right;
                Vector3 shoulder=joints[arm].position,elbow=joints[arm+Elbow].position,wrist=joints[arm+Wrist].position;
                Link(shoulder,elbow,.148f);
                Link(elbow,wrist,.12f);
                FaceHit(shoulder,elbow,wrist);
                Vector3 last=default;
                for(int j=0;j<6;j++)
                {
                    int bone=j==0?Tail:j==1?arm+Elbow:j==2?arm+Wrist:(s<0?LeftTip:RightTip);
                    var tip=joints[bone].TransformPoint(WingEnd(s,j)-Rig[bone].point);
                    if(j==0)FaceHit(shoulder,wrist,tip);
                    else
                    {
                        var web=Vector3.Lerp((last+tip)*.5f,wrist,.145f);
                        FaceHit(wrist,last,web);
                        FaceHit(wrist,web,tip);
                    }
                    Link(wrist,tip,.072f);
                    last=tip;
                }
            }
            return hit;

            bool Ball(Vector3 centre,float radius,bool record=true)
            {
                Vector3 offset=centre-ray.origin;
                float depth=Vector3.Dot(offset,ray.direction);
                if(depth+radius<0 || depth-radius>cut)return false;
                float d2=radius*radius-(offset-depth*ray.direction).sqrMagnitude;
                if(d2<0)return false;
                if(record)hit=Min(hit,depth-Sqrt(d2));
                return true;
            }
            void Link(Vector3 a,Vector3 b,float radius)
            {
                radius=radius*scale+.028f;
                var v=b-a;
                var u=a-ray.origin;
                var d=ray.direction;
                var normal=v-Vector3.Dot(v,d)*d;
                float t=Clamp01(-Vector3.Dot(u,normal)/Max(.000001f,normal.sqrMagnitude));
                Ball(a+t*v,radius);
            }
            void FaceHit(Vector3 a,Vector3 b,Vector3 c)
            {
                Vector3 edge=b-a,cross=Vector3.Cross(ray.direction,c-a);
                float det=Vector3.Dot(edge,cross);
                if(Abs(det)<.000001f)return;
                var start=ray.origin-a;
                float u=Vector3.Dot(start,cross)/det;
                if(u<0 || u>1)return;
                var q=Vector3.Cross(start,edge);
                float v=Vector3.Dot(ray.direction,q)/det;
                if(v<0 || u+v>1)return;
                float z=Vector3.Dot(c-a,q)/det;
                if(z>0 && z<cut)hit=Min(hit,z);
            }
        }
    }
}
