using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        // The object points are divided by 512 when the tower mesh is created.
        // Native smoke spawns at floor+752 and the occupant stands at floor+480.
        // Scale that fraction to the actual canopy of each tribe's tower mesh.
        private static readonly Vector3[] TowerChimneys =
        {
            new(3,1238,143),new(4,1166,25),new(-5,1180,-116),new(3,1282,66)
        };
        private readonly List<(SpriteRenderer column,SpriteRenderer puff)> towerSmoke=new();

        private Vector3 TowerFixturePoint(DwellingSite tower,float fraction)
        {
            if(IslandHud.Modern) return WorldPoint(tower.X,tower.Z)+Vector3.up*(fraction<1 ? IslandCraft.WatchFloor : IslandCraft.TowerFlue.y);
            var peak=TowerChimneys[(int)tower.Tribe];
            var offset=new Vector3(peak.x-76,peak.y*fraction,peak.z-20)/512f;
            return WorldPoint(tower.X,tower.Z)+Quaternion.Euler(0,tower.Orientation*90f,0)*offset;
        }

        private void PresentTowerSmoke()
        {
            if (IslandHud.Modern) return;
            int index=0;
            foreach(var site in Sim.Dwellings)
            {
                if (site.Garrison==null) continue;
                if (index==towerSmoke.Count || !towerSmoke[index].column)
                {
                    SpriteRenderer Smoke(string title)
                    {
                        var sprite=new GameObject(title).AddComponent<SpriteRenderer>();
                        sprite.transform.SetParent(island.transform,false);
                        return sprite;
                    }
                    var fresh=(Smoke("Occupied tower chimney"),Smoke("Chimney puff"));
                    if (index==towerSmoke.Count) towerSmoke.Add(fresh);
                    else towerSmoke[index]=fresh;
                }
                var (column,puff)=towerSmoke[index++];
                var source=TowerFixturePoint(site,1);
                var rotation=Rig.Camera.transform.rotation;
                int turn=Sim.TickNumber;
                column.enabled=true;
                column.sprite=Art.TowerSmoke[(turn/4)&15];
                column.transform.SetPositionAndRotation(source,rotation);
                int age=(turn+site.X+site.Z)&127;
                puff.enabled=age<15;
                if (puff.enabled)
                {
                    puff.sprite=Art.TowerPuff[age];
                    puff.transform.SetPositionAndRotation(source+Vector3.up*(age*.015f),rotation);
                }
            }
            for(;index<towerSmoke.Count;index++)
                if(towerSmoke[index].column) towerSmoke[index].column.enabled=towerSmoke[index].puff.enabled=false;
        }
    }
}
