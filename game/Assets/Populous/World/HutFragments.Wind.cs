using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class HutFragments
    {
        private SpellHazard wind;

        // Follow the actual turning centre of the spell. Sample its history
        // in the local frame of this hut, including across the world seam.
        private Vector3 Eye(int turn,Vector3 origin,Quaternion inverse)
        {
            var (x,z)=wind.WindAt(turn);
            return inverse*new Vector3(WorldMap.Near(x,origin.x)-origin.x,0,WorldMap.Near(z,origin.z)-origin.z);
        }

        private Vector3 Wake(float time,Vector3 origin,Quaternion inverse)
        {
            int turn=FloorToInt(time);
            var from=Eye(released+turn-1,origin,inverse);
            var to=Eye(released+turn,origin,inverse);
            return Vector3.LerpUnclamped(from,to,time-turn);
        }

        private void Spiral(float time,Vector3 origin,Quaternion rotation)
        {
            if(time>48){Stop();return;}
            var inverse=Quaternion.Inverse(rotation);
            var foot=Wake(0,origin,inverse);
            var eye=Wake(time,origin,inverse);
            bool active=false;
            for(int i=0;i<faces.Length;i++)
            {
                ref Face face=ref faces[i];
                var group=current.Groups[i];
                // Long joists lag behind the reed panels. The leading edge
                // tears first, before the back of the building is picked up.
                float seed=(face.Rise-32)/32f;
                float mass=face.TimberMass;
                var radial=face.Center-foot;
                radial.y=0;
                float radius=radial.magnitude;
                float delay=Min(3.6f,seed*1.7f+.82f*radius+.51f*mass);
                float t=Max(0,time-delay);
                float hold=(10+8*seed)*(1-.56f*mass);
                float lift=Min(t,hold);
                float u=lift/hold;
                float caught=SmoothStep(0,1,Min(1,lift*.225f));
                float rate=.34f+.082f*seed-.062f*mass;
                float arc=rate*(lift-1.54f*(1-Exp(-lift*.65f)));
                float a=Atan2(radial.z,radial.x)+arc;
                var ray=new Vector3(Cos(a),0,Sin(a));
                var tangent=new Vector3(-ray.z,0,ray.x);
                float orbit=.531f+seed*.31f+u*u*.565f;
                float h=(1.65f+seed*1.92f)*(1-.695f*mass)*u*(1.33f-.33f*u);
                float fall=t-lift;
                var axis=fall>0?Wake(delay+hold,origin,inverse):eye;
                var center=Vector3.LerpUnclamped(foot,axis,caught)+ray*Lerp(radius,orbit,caught)+
                    Vector3.up*(face.Center.y+h);
                float scale=1;
                if(fall>0)
                {
                    // Peel away tangentially with the storm's momentum, then
                    // decelerate in the air and fall under gravity.
                    var course=axis-Wake(delay+hold-1,origin,inverse);
                    var v=Vector3.ClampMagnitude(tangent*(orbit*rate)+course*.77f+ray*.091f,.494f);
                    center+=v*((1-Exp(-fall*.065f))/.065f)*(1-.62f*mass)+Vector3.up*(fall*(.116f-fall*.0278f));
                    scale=SmoothStep(0,1,Clamp01((center.y+.077f)*2.86f));
                }
                bool landed=center.y<-.075f && fall>0;
                var spin=Quaternion.Euler(face.Spin*(t*(.434f-.21f*mass)+.62f*caught)-
                    Vector3.up*(arc*Rad2Deg));
                // The earthen floor subsides under the dust.
                if(face.Foundation)
                {
                    float settle=SmoothStep(0,1,time/5);
                    center=face.Center-Vector3.up*(settle*.69f);
                    spin=Quaternion.identity;
                    scale=1-settle;
                    landed=settle>=1;
                }
                active|=!landed;
                for(int j=group.Start;j<group.Start+group.Count;j++)
                {
                    // Flat pigment on a post or wall cannot fly off as
                    // a separate sheet when the support comes apart.
                    bool lost=painted!=null && current==original && painted[j] && time>1.3f;
                    current.Posed[j]=landed || lost?Vector3.zero:center+spin*((current.Rest[j]-face.Center)*scale);
                    current.PosedNormals[j]=spin*current.Normals[j];
                }
            }
            if(!active){Stop();return;}
            current.Mesh.SetVertices(current.Posed);
            current.Mesh.SetNormals(current.PosedNormals);
            current.Mesh.RecalculateBounds();
            root.SetPositionAndRotation(origin,rotation);
        }
    }
}
