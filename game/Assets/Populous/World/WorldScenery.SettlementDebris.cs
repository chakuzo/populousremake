using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        // All source polygons of the three EE dwelling styles match these bank-0 objects.
        // Model 1, 2 or 3 selects the small, medium or large dwelling of each style and tribe.
        private static int VillageObject(int model,Tribe tribe,int variant) => model switch
        {
            4 => 117+(int)tribe,
            5 => 133+(int)tribe,
            6 => 129+(int)tribe,
            7 => 141+(int)tribe,
            8 => 137+(int)tribe,
            13 or 14 => 121+(int)tribe,
            15 or 16 => 125+(int)tribe,
            // Native guard beacon draw 7 in object bank 2 matches bank 0 object 0 byte for byte.
            17 => 0,
            _ => 145+12*variant+3*(int)tribe+model-1
        };

        private sealed class FallingSection
        {
            internal int ObjectId,Stage,X,Z,Orientation,Model;
            internal HutFragments Pieces;
            internal int? Altitude;
            internal bool WholeBuilding;
        }

        private readonly List<FallingSection> fallingSections=new();
        private int lastVillageLossTurn;

        internal void PresentVillageDebris(IReadOnlyList<DakiniBuilding> walls,Vector2 focus,WorldLandscape landscape,int turn,float fraction)
        {
            if (turn!=lastVillageLossTurn)
            {
                foreach (var wall in walls)
                {
                    if (wall.Settlement==null || wall.LastVisualLossTurn<=lastVillageLossTurn) continue;
                    if (wall.Destroyed && wall.LastVisualLossTurn==wall.Settlement.CollapseTurn)
                    {
                        if (turn-wall.LastVisualLossTurn<24)
                            StartSection(wall,wall.Settlement.CollapseStage,wall.LastVisualLossTurn,true);
                        continue;
                    }
                    for (int stage=0;stage<=4;stage++)
                    {
                        int loss=wall.StageLossTurn(stage);
                        if (loss>lastVillageLossTurn && loss>turn-(wall.LiftedBy(stage,loss)!=null?48:16))
                            StartSection(wall,stage,loss);
                    }
                }
                lastVillageLossTurn=turn;
            }
            foreach (var section in fallingSections)
            {
                if (!section.Pieces.InFlight) continue;
                float x=WorldMap.Near(section.X,focus.x),z=WorldMap.Near(section.Z,focus.y);
                var facing=Quaternion.Euler(0,90*section.Orientation,0);
                var anchor=new Vector3(x,landscape.DisplayAltitude(x,z,section.Altitude),z)+HousePivot(section.Model,section.Orientation);
                section.Pieces.Present(turn,fraction,anchor,facing,landscape);
            }
        }

        private void StartSection(DakiniBuilding wall,int stage,int turn,bool wholeBuilding=false)
        {
            int id=IslandHud.Modern ? VillageCode(wall.LastLostModel,(int)wall.Owner,wall.Settlement.HouseVariant)
                : VillageObject(wall.LastLostModel,wall.Owner,wall.Settlement.HouseVariant);
            var slot=fallingSections.Find(s=>s.ObjectId==id && s.Stage==stage && s.WholeBuilding==wholeBuilding && !s.Pieces.InFlight);
            if (slot==null)
            {
                var polygons=new List<int>();
                var mesh=IslandHud.Modern ? Village(wall.LastLostModel,(int)wall.Owner,wall.Settlement.HouseVariant,stage,polygons,wholeBuilding)
                    : ReadMesh(id,objectBank,faceBank,pointBank,stage,fragmentCorners:polygons,allFragments:wholeBuilding);
                mesh.name=$"Falling building {id}, stage {stage}";
                sceneryResources.Add(mesh);
                slot=new FallingSection{ObjectId=id,Model=wall.LastLostModel,Stage=stage,WholeBuilding=wholeBuilding,Pieces=new HutFragments(sceneryParent,VillagePaint,mesh,polygons,brazierMaterial)};
                fallingSections.Add(slot);
            }
            slot.Altitude=wall.Settlement.FoundationAltitude;
            slot.X=wall.X;
            slot.Z=wall.Z;
            slot.Orientation=wall.Settlement.Orientation;
            slot.Pieces.Release(turn,slot.X,slot.Z,IslandHud.Modern?wall.LiftedBy(stage,turn):null,IslandHud.Modern && wholeBuilding);
        }
    }
}
