namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal bool CanEscort => Sim.MyShaman.IsAlive && !Targeting && !AimingAdvance &&
            !PlacingHut && !ChoosingRallyPoint && SelectionCount>(IsSelected(0)?1:0);

        private bool OnlyRole(UnitRole role)
        {
            if(SelectionCount==0)return false;
            foreach(int i in selectedIndices)
            {
                var unit=UnitAt(i);
                if(unit.Role!=role || unit.IsGhost)return false;
            }
            return true;
        }

        private SimUnit AppearanceTarget()
        {
            if(!Sim.IsFourTribeMatch || !OnlyRole(UnitRole.Spy))return null;
            var model=hoveringGuard?hoveredEnemy:hoveredFollower is int i && !IsSelected(i)?UnitAt(i):null;
            return model?.Role==UnitRole.Shaman?null:model;
        }

        private PointerState RoleCursor(SimUnit person)
        {
            if(!IslandHud.Modern)return PointerState.Attack;
            if(OnlyRole(UnitRole.Preacher))
            {
                if(IslandSimulation.PriestCanFight(person))return PointerState.Attack;
                return person?.Role is UnitRole.Shaman or UnitRole.Preacher ? PointerState.MoveBlocked : PointerState.Preach;
            }
            if(OnlyRole(UnitRole.Spy))
            {
                if(person==null)return PointerState.Ignite;
                if(person.Role!=UnitRole.Shaman)return PointerState.Mask;
            }
            return PointerState.Attack;
        }

        internal void GuardSelectedShaman()
        {
            if (Targeting || AimingAdvance || PlacingHut || ChoosingRallyPoint) return;
            int followersSelected = 0;
            int assigned = 0;
            foreach (int index in selectedIndices)
            {
                var person = UnitAt(index);
                if (person == null || person.Role == UnitRole.Shaman) continue;
                followersSelected++;
                if (Sim.Orders.OrderGuardShaman(person, Sim.MyShaman)) assigned++;
            }
            if (followersSelected == 0)
            {
                if (Sim.Orders.ReleaseShamanGuards(Sim.MyShaman) > 0) Message("Shaman guards released.");
            }
            else if (assigned > 0)
            {
                Signal(new UnityEngine.Vector2(Sim.MyShaman.X,Sim.MyShaman.Z),OrderFlash.Work);
                Message(assigned == 1 ? "Guarding the Shaman." : $"{assigned} followers guarding the Shaman.", forSelection: true);
            }
        }
    }
}
