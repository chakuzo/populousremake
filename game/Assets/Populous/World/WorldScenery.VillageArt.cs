using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private Material VillagePaint => IslandHud.Modern ? carving : hutMaterial;
        private static int VillageCode(int model,int tribe,int style) => 10000+model*128+tribe*8+(style&7);
        private static int VillageSeed(int model,int tribe,int style) => unchecked(VillageCode(model,tribe,style)*19841+1021);

        private Mesh Village(int model,int tribe,int variant,int stage,List<int> fragments=null,bool all=false)
        {
            int code=VillageCode(model,tribe,variant);
            var key=(code,stage);
            if(fragments==null && villageMeshes.TryGetValue(key,out var cached)) return cached;
            var craft=new IslandCraft(VillageSeed(model,tribe,variant));
            int clan=Banner(tribe);
            var mesh=stage<0 ? craft.Survey(model,clan) : craft.Lodge(model,clan,variant,stage,fragments,all);
            if(fragments==null)
            {
                villageMeshes.Add(key,mesh);
                sceneryResources.Add(mesh);
            }
            return mesh;
        }

        private static Vector3 HousePivot(int model,int orientation)
        {
            if(!IslandHud.Modern) return Quaternion.Euler(0,90*orientation,0)*new Vector3(-76/512f,0,-20/512f);
            return model==6 ? new Vector3(.5f,0,.5f) : Vector3.zero;
        }
    }
}
