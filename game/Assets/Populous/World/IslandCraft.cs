using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    // Low-poly solid forms with painted vertex gradients. Model authors work
    // in island cells. No per-petal, per-tile or per-plank GameObjects.
    internal sealed partial class IslandCraft
    {
        readonly List<Vector3> points=new(), normals=new();
        readonly List<Color32> paint=new();
        readonly List<int> faces=new();
        private uint stream;
        internal readonly static Vector3 Up=Vector3.up, East=Vector3.right, North=Vector3.forward;
        internal const float Tau=Mathf.PI*2;
        internal IslandCraft(int seed=1) { stream=(uint)seed|1; }
        internal float Rand(float a=0,float b=1)
        {
            stream^=stream<<13;stream^=stream>>17;stream^=stream<<5;
            return a+(stream>>8)*(1f/16777216f)*(b-a);
        }
        internal static Vector3 Around(float radians)=>new(Mathf.Cos(radians),0,Mathf.Sin(radians));
        internal static Color32 C(int code,byte style=255) =>
            new((byte)(code>>16),(byte)(code>>8),(byte)code,style);
        internal static Color32 Tone(Color32 c,float k)=>new(
            (byte)Mathf.Clamp(c.r*k,0,255),(byte)Mathf.Clamp(c.g*k,0,255),(byte)Mathf.Clamp(c.b*k,0,255),c.a);
        internal static Color32 Clan(int index)=>C(index switch {0=>0x206ac4,1=>0xe84c28,2=>0xf0ac23,3=>0x209852,
            4=>0x984ecf,5=>0xff8324,6=>0x13c2b3,7=>0xfff0cc,_=>0x967057});
        internal static Color32 ClanShadow(int index)=>C(index switch {0=>0x153e76,1=>0x892622,2=>0x995116,3=>0x185340,
            4=>0x4a246b,5=>0x963908,6=>0x096769,7=>0x94847b,_=>0x462e23});

        internal int Count=>points.Count;
        internal Mesh Build(string label,bool verticesOnly=false)
        {
            var mesh=new Mesh {name=label};
            if(points.Count>=65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(points);
            if(!verticesOnly) { mesh.SetNormals(normals);mesh.SetColors(paint); }
            if (workshop && !verticesOnly) PaintWood(mesh);
            else if(!verticesOnly)FinishLeaves(mesh);
            mesh.SetTriangles(faces,0);
            return mesh;
        }
        private void V(Vector3 p,Vector3 n,Color32 c)
        {
            points.Add(p);normals.Add(n);paint.Add(c);
        }
        private void Indices(int a,int b,int c)
        {
            faces.Add(a);faces.Add(b);faces.Add(c);
        }
        internal void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ca,Color32 cb,Color32 cc)
        {
            int i=Count;var n=Vector3.Cross(b-a,c-a).normalized;
            V(a,n,ca);V(b,n,cb);V(c,n,cc);Indices(i,i+1,i+2);
        }
        internal void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ink)=>Tri(a,b,c,ink,ink,ink);
        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 from,Color32 to)
        {
            int i=Count;var n=Vector3.Cross(b-a,d-a).normalized;
            V(a,n,from);V(b,n,from);V(c,n,to);V(d,n,to);Indices(i,i+1,i+2);Indices(i,i+2,i+3);
        }
        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 k)=>Quad(a,b,c,d,k,k);
        internal void Beam(Vector3 start,Vector3 end,float foot,float tip,Color32 color,int sides=7,float variation=.08f,bool seal=true)
        {
            var axis=(end-start).normalized;
            var right=Vector3.Cross(axis,Mathf.Abs(axis.z)<.95f ? North:Up).normalized;
            var ahead=Vector3.Cross(right,axis);
            for(int i=0;i<sides;i++)
            {
                float a=i*Tau/sides,b=(i+1)*Tau/sides;
                var u=right*Mathf.Cos(a)+ahead*Mathf.Sin(a);
                var v=right*Mathf.Cos(b)+ahead*Mathf.Sin(b);
                var s=start+u*foot;var t=start+v*foot;
                var x=end+u*tip;var y=end+v*tip;
                var ink=Tone(color,Rand(1-variation,1+variation));
                if(tip<=.0001f)Tri(s,end,t,ink);
                else Quad(t,s,x,y,Tone(ink,.86f),ink);
                if(!seal)continue;
                Tri(start,s,t,Tone(ink,.75f));
                if(tip>0)Tri(end,y,x,Tone(ink,1.04f));
            }
        }
        internal void Box(Vector3 center,Vector3 u,Vector3 v,Vector3 w,Color32 c)
        {
            void Side(Vector3 point,Vector3 a,Vector3 b,Color32 k)=>Quad(point-a-b,point+a-b,point+a+b,point-a+b,Tone(k,.9f),k);
            Side(center+u,v,w,c);Side(center-u,w,v,c);
            Side(center+v,w,u,Tone(c,1.08f));Side(center-v,u,w,Tone(c,.69f));
            Side(center+w,u,v,c);Side(center-w,v,u,c);
        }
        // Convex lumps use a staggered equator and unequal rings to keep
        // silhouettes from repeating, even when they share one mesh.
        internal void Lump(Vector3 center,Vector3 size,Color32 ink,int sides=7,float rough=.18f,Quaternion? tilt=null)
        {
            Quaternion rot=tilt??Quaternion.identity;
            var top=center+rot*new Vector3(.10f*size.x,size.y,-.05f*size.z);
            var basePoint=center+rot*new Vector3(-.12f*size.x,-size.y,.06f*size.z);
            float phase=Rand(0,Tau);
            Vector3 Point(int i,float angle,float level,float radius)
            {
                var d=Around(phase+angle+i*Tau/sides)*radius*Rand(1-rough,1+rough);
                d.y=level+Rand(-1,1)*rough;
                return center+rot*Vector3.Scale(d,size);
            }
            var p0=Point(0,0,-.52f,.75f);var q0=Point(0,1.6f/sides,.08f,1);var u0=Point(0,0,.66f,.77f);
            var p=p0;var q=q0;var u=u0;
            for(int i=1;i<=sides;i++)
            {
                var a=i==sides?p0:Point(i,0,-.52f,.75f);
                var b=i==sides?q0:Point(i,1.6f/sides,.08f,1);
                var c=i==sides?u0:Point(i,0,.66f,.77f);
                var dark=Tone(ink,Rand(.52f,.67f));var light=Tone(ink,Rand(.97f,1.12f));
                var middle=Tone(ink,Rand(.72f,.91f));
                Tri(p,a,basePoint,dark);
                Tri(p,q,a,dark,middle,dark); Tri(a,q,b,dark,middle,middle);
                Tri(q,u,c,middle,light,light);Tri(q,c,b,middle,light,middle);
                Tri(u,top,c,light,Tone(light,1.04f),light);
                p=a;q=b;u=c;
            }
        }
        internal void TransformPart(int start,Vector3 shift,Quaternion rotation,Vector3 size)
        {
            for(int i=start;i<points.Count;i++)
            {
                points[i]=shift+rotation*Vector3.Scale(points[i],size);
                normals[i]=rotation*normals[i];
            }
        }
    }
}
