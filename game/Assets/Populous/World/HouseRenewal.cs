using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        private List<HouseRenewal.Piece> assembly;
        private bool dismantling;
        private int beam;

        internal Mesh PrepareRenewal(int level,int tribe,int variant,int previous,int next,List<HouseRenewal.Piece> motions)
        {
            // Both sets of reeds use exactly the seed of the shared finished
            // building. The sill and the enclosed yard remain in place.
            assembly=motions;
            dismantling=true;
            stream=(uint)previous|1;
            lowest=1; highest=4; workshop=true;
            family=tribe; style=variant;
            dye=Clan(family); braid=ClanShadow(family);
            dye.a=braid.a=231;
            Home(level-1);
            dismantling=false;
            stream=(uint)next|1;
            lowest=0;
            Home(level);
            highest=6;
            RoofCarpentry(level);
            assembly=null;
            return Build("Raising a household");
        }

        private void MovingPart(int start,int size,int layer)
        {
            if(layer==0)return;
            var min=points[start];
            var max=min;
            for(int i=start+1;i<start+size;i++)
            {
                min=Vector3.Min(min,points[i]);
                max=Vector3.Max(max,points[i]);
            }
            var centre=(min+max)*.5f;
            var radial=centre-North*.203f;
            radial.y=0;
            float wave=.5f+.5f*Sin(Atan2(radial.z,radial.x)-.75f);
            assembly.Add(new HouseRenewal.Piece
            {
                Start=start, Count=size, Layer=dismantling?-layer:layer,
                Centre=centre, Axis=Vector3.Cross(Up,radial.normalized),
                Stagger=layer==3 ? Clamp01((centre.y-.67f)*.803f+.23f*wave):
                    layer==5 ? beam++/10f : wave, Base=min.y
            });
        }

        private void RoofCarpentry(int level)
        {
            var p=North*.203f;
            float eave=WallHeight(level)-.083f;
            float span=.658f+level*.086f;
            float high=RoofHeight(level)-.085f;
            float depth=.519f+level*.053f;
            for(int i=0;i<5;i++)
            {
                var x=(i-2)*.476f;
                var sill=p+East*(x*span);
                var cap=p+East*(x*(.358f+.107f*level))+Up*high;
                for(int side=-1;side<=1;side+=2)
                {
                    var basePoint=sill+North*(depth*.918f*side);
                    var knee=basePoint+Up*eave;
                    Part(5,()=>
                    {
                        if(side>0 || i!=2)
                            Beam(basePoint+Up*.229f,knee,.036f,.031f,Trunk,6);
                        Beam(knee,cap,.042f,.031f,Rib,6);
                        if(side==1)
                            Strut(knee,knee-North*depth*1.836f,.027f,Cedar);
                        Binding(knee,Vector3.Lerp(knee,cap,.095f),.046f,Cord);
                    });
                }
            }
            Part(6,()=>
            {
                var top=p+Up*high;
                Beam(top-East*.612f,top+East*.612f,.051f,.047f,Rib,7);
                // Lash a short ladder to the rear scaffold.
                var foot=p+North*1.002f+East*.288f;
                var edge=foot+Up*1.079f-North*.427f;
                for(int i=-1;i<=1;i+=2)Beam(foot+East*(.157f*i),edge+East*(.157f*i),.026f,.022f,Cedar,6);
                for(int i=1;i<7;i++)
                {
                    var rung=Vector3.Lerp(foot,edge,i*.143f);
                    Beam(rung-East*.172f,rung+East*.172f,.021f,.023f,Rib,6);
                }
            });
        }
    }

    // One temporary draw, independent of the click collider. No per-frame
    // allocations and no moving vertices on a finished or merely damaged hut.
    internal sealed class HouseRenewal
    {
        internal struct Piece
        {
            internal int Start,Count,Layer;
            internal Vector3 Centre,Axis;
            internal float Stagger,Base,Last;
        }

        internal readonly DwellingSite Site;
        internal readonly int Began;
        internal readonly Mesh Skin;
        internal float Age { get; private set; }
        internal bool Shown=>Skin;
        private readonly Vector3[] rest,posed,normal,aim;
        private readonly Piece[] pieces;
        private float prior=float.NegativeInfinity;

        internal HouseRenewal(DwellingSite site,int previous,int next,int clan)
        {
            Site=site;
            Began=site.RenewalTurn;
            var list=new List<Piece>();
            Skin=new IslandCraft().PrepareRenewal(site.Model,clan,site.HouseVariant,previous,next,list);
            Skin.MarkDynamic();
            rest=Skin.vertices;
            normal=Skin.normals;
            posed=(Vector3[])rest.Clone();
            aim=(Vector3[])normal.Clone();
            pieces=list.ToArray();
            for(int i=0;i<pieces.Length;i++)pieces[i].Last=1;
        }

        private static float Ramp(float t,float start,float length)=>SmoothStep(0,1,(t-start)/length);

        internal void Pose(float time)
        {
            if(time==prior)return;
            prior=time;
            Age=time-Began;
            float walls=Site.UpperTurn<0?-100:time-Site.UpperTurn;
            float roof=Site.ThatchTurn<0?-100:time-Site.ThatchTurn;
            float crown=Site.TrimTurn<0?-100:time-Site.TrimTurn;
            // A big crew can deliver two loads on successive turns. Give
            // the plaster a short head start and keep the rafters underneath.
            roof=Min(roof,walls-3.5f);
            crown=Min(crown,roof-5.6f);
            bool dirty=false;
            for(int i=0;i<pieces.Length;i++)
            {
                ref var p=ref pieces[i];
                float amt=p.Layer switch
                {
                    -4=>1-Ramp(Age,0,5),
                    -3=>1-Ramp(Age,(1-p.Stagger)*6,5.5f),
                    -2=>1-Ramp(Age,4+p.Stagger*3,6),
                    -1=>1-Ramp(Age,8,2.8f),
                    1=>Ramp(Age,4.2f,4.3f),
                    2=>Ramp(walls,p.Stagger*1.88f,5.2f),
                    3=>Ramp(roof,p.Stagger*7.8f,4.65f),
                    4=>Ramp(crown,3+p.Stagger*2,4.25f),
                    5=>Ramp(Age,7+p.Stagger*14f,6.4f)*(1-Ramp(roof,9,3.8f)),
                    _=>Ramp(Age,16,7)*(1-Ramp(roof,7,4))
                };
                if(amt==p.Last)continue;
                p.Last=amt;
                dirty=true;
                int end=p.Start+p.Count;
                if(amt<=0)
                {
                    for(int j=p.Start;j<end;j++)posed[j]=p.Centre;
                    continue;
                }
                bool reeds=Abs(p.Layer)==3;
                float lift=reeds?.13f*Sin(PI*amt):0;
                var pivot=p.Centre;
                pivot.y=p.Layer is 5 or 6?.233f:p.Base;
                var turn=reeds && p.Axis.sqrMagnitude>.1f?Quaternion.AngleAxis((1-amt)*-51,p.Axis):Quaternion.identity;
                var rise=Vector3.up*lift;
                for(int j=p.Start;j<end;j++)
                {
                    var delta=rest[j]-pivot;
                    if(reeds)delta*=amt;
                    else delta.y*=amt;
                    posed[j]=pivot+rise+turn*delta;
                    aim[j]=turn*normal[j];
                }
            }
            if(!dirty)return;
            Skin.SetVertices(posed);
            Skin.SetNormals(aim);
            Skin.bounds=new Bounds(new Vector3(0,.812f,0),new Vector3(3.1f,2.84f,3.1f));
        }
    }
}
