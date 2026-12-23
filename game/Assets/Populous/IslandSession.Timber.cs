using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private WoodSource pointedWood;

        private bool SelectedTimberWorker()
        {
            foreach (int index in selectedIndices)
            {
                var unit=UnitAt(index);
                if (unit.IsAlive && !unit.IsGhost && !unit.IsInsideHut && unit.Boat==null && (unit.Role==UnitRole.Brave || unit.Role==UnitRole.Spy))
                    return true;
            }
            return false;
        }

        private void OrderPointedTimber()
        {
            int ordered=0, spies=0;
            var cell=new Vector2Int(pointedWood.X,pointedWood.Z);
            foreach(int index in selectedIndices)
            {
                var unit=UnitAt(index);
                if (unit.Role==UnitRole.Spy)
                {
                    if (!Sim.Orders.OrderBurnTimber(unit,pointedWood)) continue;
                    spies++;
                }
                else if (!Sim.Orders.OrderGatherWood(unit,pointedWood)) continue;
                if (ordered++==0) followers[index].AcknowledgeMove(cell);
            }
            if (ordered==0) return;
            OrderCell=cell;OrderTime=Time.unscaledTime;
            Signal(cell,OrderFlash.Work);
            if (spies>0) Debug.Log($"{spies} selected Spies ordered to burn timber at {cell}.");
            if (ordered>spies) Debug.Log($"{ordered-spies} selected Braves ordered to collect {(pointedWood.IsLoose ? "loose timber" : "wood from a tree")} at {cell}.");
        }
    }
}
