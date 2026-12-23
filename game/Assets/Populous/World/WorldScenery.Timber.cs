using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private readonly Dictionary<Collider,int> timberTrees = new();
        private readonly RaycastHit[] timberHits = new RaycastHit[32];

        internal WoodSource PickTree(Ray ray,IReadOnlyList<WoodSource> sources,ref float distance)
        {
            if (colliderPositionsChanged) { Physics.SyncTransforms(); colliderPositionsChanged=false; }
            WoodSource best=null;
            int count=Physics.RaycastNonAlloc(ray,timberHits,Mathf.Min(150,distance));
            for(int i=0;i<count;i++)
            {
                var hit=timberHits[i];
                if (hit.distance>=distance || !timberTrees.TryGetValue(hit.collider,out int index) || index>=sources.Count || Sightline.Occludes(hit)) continue;
                var source=sources[index];
                if (source.IsLoose || source.Wood<100) continue;
                distance=hit.distance;best=source;
            }
            return best;
        }
    }

    public sealed partial class WorldLandscape
    {
        internal WoodSource PickTimber(Ray ray,IslandSimulation simulation,ref float distance)
        {
            var tree=scenery.PickTree(ray,simulation.WoodSources,ref distance);
            return timber?.PickLoose(ray,ref distance) ?? tree;
        }
    }
}
