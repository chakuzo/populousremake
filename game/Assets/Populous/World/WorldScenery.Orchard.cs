using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        internal Transform TapTrunk(WoodSource source,Vector3 direction,float turn) =>
            scenery.TapTrunk(source,direction,turn);
    }

    internal sealed partial class WorldScenery
    {
        private readonly Dictionary<WoodSource,Transform> standing=new();
        private WoodSource firstTree;

        private void BindOrchard(IReadOnlyList<WoodSource> sources)
        {
            if(sources.Count==0 || firstTree==sources[0])return;
            firstTree=sources[0];
            standing.Clear();
            gustTurn=-1;
            foreach(var entry in disturbed)entry.trunk.SetPropertyBlock(null);
            disturbed.Clear();
            // Reloads can replace the sources without replacing the scenery.
            for(int i=0;i<trees.Count && i<sources.Count && !sources[i].IsLoose;i++)
            {
                standing[sources[i]]=trees[i];
                treeScales[i]=-1;
            }
        }
        private readonly List<(Renderer trunk,float until)> disturbed=new();
        private MaterialPropertyBlock branches;
        private static readonly int Bough=Shader.PropertyToID("_Bough"), Crown=Shader.PropertyToID("_Crown");

        private void SetCrown(Transform tree,int before,int after,float turn)
        {
            if(after<=0)return;
            // Preserve headroom as the crown thins. A nearly exhausted
            // tree still has a standing trunk until the last bundle leaves.
            float f=after/160f;
            var size=new Vector3(.25f+.75f*f,.52f+.48f*f,.25f+.75f*f);
            if(before>after+5)
            {
                var old=tree.localScale;
                Bend(tree,Crown,new Vector4(old.x/size.x-1,old.y/size.y-1,0,1),turn);
            }
            tree.localScale=size;
        }

        internal Transform TapTrunk(WoodSource source,Vector3 direction,float turn)
        {
            if(!standing.TryGetValue(source,out var tree) || !tree.gameObject.activeSelf)return null;
            Bend(tree,Bough,new Vector4(direction.x*.061f,direction.z*.061f,0,1),turn);
            return tree;
        }

        private void Bend(Transform tree,int property,Vector4 data,float turn)
        {
            branches??=new MaterialPropertyBlock();
            var trunk=tree.GetComponent<Renderer>();
            trunk.GetPropertyBlock(branches);
            data.z=turn/IslandSimulation.TicksPerSecond;
            if(property==Gust)
            {
                var last=branches.GetVector(Gust);
                float elapsed=data.z-last.z;
                branches.SetVector(GustFrom,elapsed>=0 && elapsed<.21f ? last : Vector4.zero);
            }
            branches.SetVector(property,data);
            trunk.SetPropertyBlock(branches);
            for(int i=0;i<disturbed.Count;i++)
            {
                if(disturbed[i].trunk!=trunk)continue;
                disturbed[i]=(trunk,turn+10);
                return;
            }
            disturbed.Add((trunk,turn+10));
        }

        private void ReleaseBranches(float turn)
        {
            for(int i=disturbed.Count-1;i>=0;i--)
            {
                var entry=disturbed[i];
                if(turn<entry.until)continue;
                if(entry.trunk==lastLit)
                {
                    entry.trunk.GetPropertyBlock(branches);
                    branches.SetVector(Crown,Vector4.zero);
                    branches.SetVector(Bough,Vector4.zero);
                    branches.SetVector(Gust,Vector4.zero);
                    entry.trunk.SetPropertyBlock(branches);
                    priorInk=false;
                }
                else entry.trunk.SetPropertyBlock(null);
                disturbed.RemoveAt(i);
            }
        }
    }
}
