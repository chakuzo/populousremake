using System;
using System.IO;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private static IslandSimulation CreatePrisonRescue(WorldMap map)
        {
            foreach (var item in map.Objects)
                if (item.Type==2 && item.Model==19 && item.Cell==map.ShamanSpawn && item.Owner<4)
                    return IslandSimulation.CreatePrisonRescue(map,item.Cell.x,item.Cell.y,(Tribe)item.Owner,Environment.TickCount);
            throw new InvalidDataException("The level is missing the prison holding the Blue Shaman.");
        }
    }
}
