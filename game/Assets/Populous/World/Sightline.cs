using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Match IslandCraft.Ceiling on the CPU. A close camera looks past the
    // foreground eaves. The building at the point of interest stays intact.
    internal static class Sightline
    {
        static readonly int Corridor=Shader.PropertyToID("_Sightline");
        static readonly int Extent=Shader.PropertyToID("_SightAmount");
        static Vector2 centre,direction;
        static float amount,slope,ground,align;
        static readonly int Eye=Shader.PropertyToID("_SightEye");

        // At strategy scale leave an empty street intact. The radius is
        // deliberately small to keep a moving crowd from opening every roof.
        static float ClearStreet(IslandSimulation sim)
        {
            float nearest=1.18f*1.18f;
            void Consider(SimUnit unit)
            {
                if(!unit.IsAlive || unit.IsInsideHut || (unit.Tribe!=sim.Viewer && unit.IsInvisible))return;
                float dx=WorldMap.Near(unit.X,centre.x)-centre.x;
                if(dx*dx>=nearest)return;
                float dz=WorldMap.Near(unit.Z,centre.y)-centre.y;
                nearest=Min(nearest,dx*dx+dz*dz);
            }
            Consider(sim.MyShaman);
            for(int i=0;i<sim.MyPeopleCount && nearest>.25f;i++)Consider(sim.MyPeople[i]);
            for(int i=0;i<sim.OtherPeople.Count && nearest>.25f;i++)Consider(sim.OtherPeople[i]);
            return SmoothStep(0,1,InverseLerp(1.18f,.5f,Sqrt(nearest)));
        }

        internal static void Set(Vector2 focus,float level,Vector3 eye,float distance,IslandSimulation residents,bool fullScenery)
        {
            centre=focus;
            var plane=focus-new Vector2(eye.x,eye.z);
            direction=plane.normalized;
            ground=level;
            slope=Clamp((eye.y-level)/Max(1,plane.magnitude),.15f,1.7f);
            // Open a sightline only in a close view with somebody to reveal.
            // At play distance the through-canopy silhouette keeps selected
            // followers readable without cutting the tower or the temple in half.
            float keep=fullScenery || distance>=12.4f || residents==null ? 0 :
                ClearStreet(residents)*SmoothStep(0,1,InverseLerp(12.4f,9.4f,distance));
            align=keep;
            Shader.SetGlobalVector(Eye,new Vector4(ground,slope,align,0));
            amount=IslandHud.Modern?keep*SmoothStep(0,1,InverseLerp(10.8f,7.3f,distance)):0;
            Shader.SetGlobalVector(Corridor,new Vector4(focus.x,focus.y,direction.x,direction.y));
            Shader.SetGlobalFloat(Extent,amount);
        }

        private static float Ceiling(Vector3 pivot,Vector3 hit)
        {
            Vector2 toFocus=centre-new Vector2(pivot.x,pivot.z);
            float along=Vector2.Dot(toFocus,direction);
            float side=Abs(toFocus.x*direction.y-toFocus.y*direction.x);
            float area=SmoothStep(0,1,InverseLerp(.22f,.79f,along))*
                (1-SmoothStep(0,1,InverseLerp(1.21f,2.74f,side-along*.14f)));
            float limit=pivot.y+.067f+.109f*Max(0,along)+6.3f*(1-amount*area);
            // A corner or a projecting balcony can cross the view even if the
            // building's centre is off to one side. Protect the central strip
            // up to the ground sightline, except on a centred building.
            Vector2 d=centre-new Vector2(hit.x,hit.z);
            float depth=Vector2.Dot(d,direction);
            float span=Abs(d.x*direction.y-d.y*direction.x);
            // A wall *behind* the person being followed can project a corner
            // forward. Leave its facade intact while cutting nearer eaves.
            float strength=align*SmoothStep(0,1,InverseLerp(-.61f,-.17f,along))*
                SmoothStep(0,1,InverseLerp(.52f,1.03f,toFocus.magnitude))*
                SmoothStep(0,1,InverseLerp(.012f,.156f,depth));
            float feather=Max(0,span-.67f);
            return Min(limit,ground+Max(.068f,(depth-.205f)*slope)+6.3f*(1-strength)+feather*feather*2.3f);
        }

        internal static bool AboveCut(Vector3 pivot,Vector3 point) =>
            IslandHud.Modern && align>0 && point.y>Ceiling(pivot,point);

        internal static bool Occludes(in RaycastHit hit) => AboveCut(hit.collider.transform.position,hit.point);
    }
}
