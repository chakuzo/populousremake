using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldMap
    {
        // Rendering can look up the chosen clan without changing the owner
        // indices used for paths, spells, local control and AI.
        internal ShoreRules Roster { get; private set; }
        internal Vector2Int? AngelHead { get; private set; }
        internal Vector2Int? VolcanoHead { get; private set; }

        internal Vector2Int? MonumentCell(WorshipSite site) => site switch
        {
            WorshipSite.Angel => AngelHead,
            WorshipSite.Volcano => VolcanoHead,
            WorshipSite.Firestorm => FirestormHead,
            WorshipSite.Lightning => LightningHead,
            WorshipSite.Vault => WarriorVault,
            _ => LandBridgeHead
        };

        // Only the starting camera and the field guide use the viewer's
        // point of origin. Terrain, scenery, simulation and orders always
        // use the same world coordinates and canonical tribe numbers.
        internal static WorldMap Shores(EightShores plan,ShoreRules rules,int viewer)
        {
            static Vector2Int Cell((int x,int z) p)=>new Vector2Int(p.x,p.z);
            var map=new WorldMap(plan.Size)
            {
                LandscapeSet='u', ObjectBank=0, cellNavigation=true,Roster=rules,
                ShamanSpawn=Cell(rules.Map.Camp(rules[viewer].Start)),
                AngelHead=rules.Map.Totems?Cell(rules.Map.Shrine(EightShores.Angel)):null,
                VolcanoHead=rules.Map.Totems?Cell(rules.Map.Shrine(EightShores.Volcano)):null
            };
            plan.Raise(map);
            map.HutPlacement=new TrainingHutPlacement(map);
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                if(!rules[i].Active)continue;
                int slot=rules[i].Start;
                var home=Cell(rules.Map.Camp(slot));
                map.AddReincarnationStones(home,(Tribe)i);
                if(i!=viewer)map.Opponents.Add(((Tribe)i,UnitRole.Shaman,home.x,home.y));
                for(int b=0;b<EightShores.StartingBraves;b++)
                {
                    var p=rules.Map.Brave(slot,b);
                    if(i==viewer)map.braves.Add(Cell(p));
                    else map.Opponents.Add(((Tribe)i,UnitRole.Brave,p.x,p.z));
                }
            }
            foreach(var tree in plan.Groves)
            {
                map.Trees.Add((tree.x,tree.z,400));
                map.Objects.Add(new LevelObject(5,tree.kind,(int)Tribe.Neutral,new Vector2(tree.x,tree.z),
                    (tree.x*97+tree.z*29)%360));
                map.HutPlacement.AddLevelObject(5,tree.kind,8,tree.x,tree.z);
            }
            foreach(var wild in plan.Wanderers)map.Wildmen.Add(wild);
            if(!rules.Map.Totems)return map;
            foreach(int model in new[]{EightShores.Angel,EightShores.Volcano})
            {
                var p=Cell(rules.Map.Shrine(model));
                map.heads.Add(p);
                map.Objects.Add(new LevelObject(5,9,8,p,180));
                map.worshipTriggers.Add(p,new WorshipTrigger(IslandSimulation.TotemCapacity,IslandSimulation.TotemPulses(model),1,0));
                map.HutPlacement.AddLevelObject(5,9,8,p.x,p.y);
            }
            return map;
        }
    }
}
