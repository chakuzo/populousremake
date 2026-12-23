using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // One trajectory for the mesh, shaken leaves, root ball and landing.
    // Sample the recorded path of the funnel, even after it changes course.
    internal readonly struct FlyingCrown
    {
        internal readonly Vector2 Cell;
        internal readonly float Lift,Age,Power;
        internal readonly Quaternion Turn;

        internal FlyingCrown(Uprooting tree,float now)
        {
            Age=Max(0,now-tree.Start);
            float rise=Clamp01((Age-1)/ (Uprooting.Release-1));
            float fall=Clamp01((Age-Uprooting.Release)/(Uprooting.Impact-Uprooting.Release));
            float lift=SmoothStep(0,1,rise)*.62f+.38f*rise;
            var root=new Vector2(tree.Tree.X,tree.Tree.Z);
            float tick=Min(tree.Start+Uprooting.Release,now);
            int at=FloorToInt(tick);
            var a=tree.Storm.WindAt(at-1);
            var b=tree.Storm.WindAt(at);
            var hub=new Vector2(Lerp(WorldMap.Near(a.x,root.x),WorldMap.Near(b.x,root.x),tick-at),
                Lerp(WorldMap.Near(a.z,root.y),WorldMap.Near(b.z,root.y),tick-at));
            float angle=tree.Angle+rise*(3.7f+1.48f*rise);
            var radial=new Vector2(Cos(angle),Sin(angle));
            var tangent=new Vector2(-radial.y,radial.x);
            float throwLength=3.4f+.98f*Cos(tree.Angle*3);
            Cell=Vector2.Lerp(root,hub+radial*(.52f+.55f*rise),SmoothStep(0,1,rise))+
                (tangent*throwLength+radial*.77f)*fall*(1.2f-.2f*fall);
            // Leave on the tangent, with a shallow initial rise. Collapse
            // the crown along the ground and kick soil up on first contact.
            float height=3.35f+.37f*Cos(tree.Angle);
            Lift=height*lift*(1-fall*fall)+1.05f*fall*(1-fall)+
                .27f*Sin(Clamp01((Age-Uprooting.Impact)/4)*PI);
            float bank=SmoothStep(0,1,Clamp01(Age/7));
            float tilt=94*bank+46*Sin(rise*PI)+360*fall-9*Sin(fall*PI);
            Turn=Quaternion.AngleAxis(-angle*Rad2Deg,Vector3.up)*
                Quaternion.AngleAxis(tilt,Vector3.right)*
                Quaternion.AngleAxis(angle*Rad2Deg+rise*142+fall*106,Vector3.up);
            Power=1-SmoothStep(0,1,Clamp01((Age-Uprooting.Impact)/6));
        }
    }

    internal sealed partial class WorldScenery
    {
        private static readonly int Gust=Shader.PropertyToID("_Gust"), GustFrom=Shader.PropertyToID("_GustFrom");
        private readonly List<MeshFilter> thrownTrees=new();
        private int shownTrees;
        private readonly List<Transform> swaying=new();
        private int gustTurn=-1;

        internal void BuffetTrees(IslandSimulation sim,WorldLandscape landscape,float now)
        {
            // Wind at the crown is strongest just outside the eye. Only
            // update nearby renderers, once per turn. Colliders stay rooted.
            if (gustTurn!=sim.TickNumber)
            {
                gustTurn=sim.TickNumber;
                swaying.Clear();
                foreach (var storm in sim.Hazards)
                {
                    int age=gustTurn-storm.Cast.ImpactTurn;
                    if (storm.Cast.Model!=4 || storm.Finished || age<0 || age>=216) continue;
                    float power=Clamp01((age+2)*.3f)*Clamp01((216-age)*.0625f);
                    foreach (var pair in standing)
                    {
                        var tree=pair.Key;
                        if (tree.TreeScale==0) continue;
                        float dx=WorldMap.Near(storm.X,tree.X)-tree.X;
                        if (Abs(dx)>3.5f) continue;
                        float dz=WorldMap.Near(storm.Z,tree.Z)-tree.Z;
                        float distance=Sqrt(dx*dx+dz*dz);
                        if(distance>3.5f || swaying.Contains(pair.Value)) continue;
                        float amp=power*(1-SmoothStep(0,1,distance/3.5f))/
                            Max(.62f,distance);
                        Bend(pair.Value,Gust,new Vector4((dx+.76f*dz)*amp,
                            (dz-.76f*dx)*amp,0,1),now);
                        swaying.Add(pair.Value);
                    }
                }
            }

            int count=0;
            foreach (var t in sim.Uprooted)
            {
                if (!standing.TryGetValue(t.Tree,out var source)) continue;
                var motion=new FlyingCrown(t,now);
                if (motion.Power<=0) continue;
                if (count==thrownTrees.Count)
                {
                    var go=new GameObject("Windthrow");
                    go.transform.SetParent(source.parent,false);
                    go.AddComponent<MeshRenderer>().sharedMaterial=mobilePaint;
                    thrownTrees.Add(go.AddComponent<MeshFilter>());
                }
                var filter=thrownTrees[count++];
                if (!filter.gameObject.activeSelf) filter.gameObject.SetActive(true);
                var mesh=source.GetComponent<MeshFilter>().sharedMesh;
                if (filter.sharedMesh!=mesh) filter.sharedMesh=mesh;
                float x=WorldMap.Near(motion.Cell.x,landscape.Focus.x);
                float z=WorldMap.Near(motion.Cell.y,landscape.Focus.y);
                var p=new Vector3(x,landscape.DisplayHeight(x,z)+motion.Lift,z);
                var tr=filter.transform;
                tr.SetPositionAndRotation(p,motion.Turn*source.rotation);
                tr.localScale=source.localScale*motion.Power;
            }
            for(int i=count;i<shownTrees;i++) thrownTrees[i].gameObject.SetActive(false);
            shownTrees=count;
        }
    }
}
