using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private int commandsInGesture;
        internal bool AimingAdvance { get; private set; }
        internal bool CanAdvance => IslandHud.Modern && Sim.IsFourTribeMatch && !Sim.SkirmishEnded &&
            !Sim.ArmageddonActive && (SelectionCount>0 && SelectedBoat==null ||
                Sim.OnShores && SelectedBoat?.Passengers.Count>0);
        internal bool QuickAdvance => Keyboard.current is {} keys && keys.altKey.isPressed &&
            !keys.ctrlKey.isPressed && !Targeting && !ChoosingRallyPoint && !PlacingHut && CanAdvance;

        internal bool CanHoldSelected
        {
            get
            {
                foreach(int index in selectedIndices)
                    if(Sim.CanHoldGround(UnitAt(index)))return true;
                return false;
            }
        }

        internal bool HoldingSelection
        {
            get
            {
                foreach(int index in selectedIndices)if(UnitAt(index).HoldingGround)return true;
                return false;
            }
        }

        internal void HoldSelected()
        {
            if(!CanHoldSelected)return;
            CancelSelectionDrag();
            CancelTargeting();
            int waiting=0;
            foreach(int index in selectedIndices)
                if(Sim.Orders.HoldGround(UnitAt(index)))waiting++;
            if(waiting==0)return;
            inspectedHut=null;
            OrderCell=null;
            PlayButton(ButtonNote.On);
            Message(waiting==1?"Holding position":waiting+" holding position",forSelection:true,showInWorld:true);
        }

        internal void ToggleAdvance()
        {
            bool start=CanAdvance && !AimingAdvance;
            CancelTargeting();
            CancelSelectionDrag();
            if(!start)return;
            AimingAdvance=true;
            if(SelectedBoat==null && !HasEmbarkedSelection)hud.CloseInspection();
            StopCameraFollow();
        }

        internal void AdvanceTo(Vector2Int cell,bool queue)
        {
            AimingAdvance=false;
            if(!CanAdvance)return;
            if(Sim.OnShores && SelectionCount==0 && SelectedBoat is {} vessel)
                AddCrewToSelection(vessel);
            commandsInGesture=0;
            IssueQueued(new FollowerCommand(FollowerAction.Advance,cell.x,cell.y),queue,cell);
        }

        private void ReadCommandGesture(bool gameplayInput,Keyboard keys)
        {
            if(AimingAdvance && (!gameplayInput || !CanAdvance || Targeting || PlacingHut || ChoosingRallyPoint))
                AimingAdvance=false;
            if (!gameplayInput || !Application.isFocused || keys?.ctrlKey.isPressed!=true || Targeting || PlacingHut)
                commandsInGesture=0;
        }

        internal WorldLandscape.Pool AimedMarsh
        {
            get
            {
                if(!IslandHud.Modern || !Sim.IsFourTribeMatch || Targeting || AimingAdvance || QuickAdvance || PlacingHut ||
                    ChoosingRallyPoint || !HoverCell.HasValue || pointedGround is not Vector2 aim)return null;
                int x=GridRoutes.Nearest(aim.x,Map.Size), z=GridRoutes.Nearest(aim.y,Map.Size);
                WorldLandscape.Pool other=null;
                var pools=Marshes;
                for(int i=0;i<pools.Count;i++)
                {
                    var p=pools[i];
                    if(p.Hazard.Finished || p.Hazard.RemovalOrdered ||
                        Mathf.Abs(GridRoutes.Delta(x,p.X,Map.Size))>1 ||
                        Mathf.Abs(GridRoutes.Delta(z,p.Z,Map.Size))>1)continue;
                    if(p.Hazard.Cast.Owner==Sim.Viewer)return p;
                    other=p;
                }
                return other;
            }
        }

        private bool TryDrainMarsh()
        {
            var pool=AimedMarsh;
            if(pool==null || pool.Hazard.Cast.Owner!=Sim.Viewer ||
                !Sim.Orders.RemoveSwamp(pool.X,pool.Z))return false;
            Signal(new Vector2Int(pool.X,pool.Z),OrderFlash.Work);
            PlayButton(ButtonNote.Off);
            Message("Swamp draining",showInWorld:true);
            return true;
        }

        private bool DraftWorldCommand(Keyboard keys,bool opponent)
        {
            bool extend=IslandHud.Modern && keys?.shiftKey.isPressed==true;
            if(AimingAdvance || QuickAdvance)
            {
                if(HoverCell is Vector2Int destination)AdvanceTo(destination,extend);
                return true;
            }
            if (!Sim.IsFourTribeMatch || (!extend && keys?.ctrlKey.isPressed!=true) || Targeting || PlacingHut ||
                ChoosingRallyPoint || SelectionCount==0 || SelectedBoat!=null) return false;
            FollowerCommand step;
            if (keys.altKey.isPressed && HoverCell is Vector2Int patrol)
                step=new FollowerCommand(FollowerAction.Patrol,patrol.x,patrol.y);
            else if (hoveredBoat!=null && hoveredBoat.CanEmbark(Sim.Viewer))
                step=new FollowerCommand(FollowerAction.Board,target:hoveredBoat);
            else if (IslandHud.Modern && AppearanceTarget() is {} model)
                step=new FollowerCommand(FollowerAction.Opponent,target:model);
            else if (hoveredFollower==0 && SelectionCount>(IsSelected(0) ? 1 : 0))
                step=new FollowerCommand(FollowerAction.Escort);
            else if (opponent && hoveredEnemy!=null && !PointingAtAlly)
                step=new FollowerCommand(FollowerAction.Opponent,target:hoveredEnemy);
            else if (HoveredEnemyBuilding!=null)
                step=new FollowerCommand(FollowerAction.Building,target:HoveredEnemyBuilding);
            else if (hoveredSite is WorshipSite worship)
                step=new FollowerCommand(FollowerAction.Worship,(int)worship);
            else if (PointedSettlement?.Tribe==Sim.Viewer)
                step=Sim.RaiderAt(PointedSettlement) is SimUnit raider ?
                    new FollowerCommand(FollowerAction.Opponent,target:raider) : FollowerCommand.AtSettlement(PointedSettlement);
            else if (pointedWood!=null && SelectedTimberWorker())
                step=new FollowerCommand(FollowerAction.Timber,target:pointedWood);
            else if (HoverCell is Vector2Int ground)
                step=new FollowerCommand(FollowerAction.Walk,ground.x,ground.y);
            else return false;
            return IssueQueued(step,extend,HoverCell);
        }

        internal float LastQueueChange { get; private set; }=-10;

        private bool IssueQueued(FollowerCommand step,bool extend,Vector2Int? cell)
        {
            if(!extend && commandsInGesture==FollowerCommandList.Capacity)
            {
                Message("Eight orders given. Release Ctrl to start a new list.",forSelection:true,showInWorld:IslandHud.Modern);
                if(cell.HasValue)Signal(cell.Value,OrderFlash.Denied);
                return true;
            }
            if(IslandHud.Modern && step.Action is FollowerAction.Walk or FollowerAction.Patrol or FollowerAction.Advance)
            {
                int x=step.X,z=step.Z;
                if(!Sim.TryMoveCell(ref x,ref z))
                {
                    if(cell.HasValue)Signal(cell.Value,OrderFlash.Denied);
                    Message("Choose a point on dry land.",forSelection:true,showInWorld:true);
                    return true;
                }
            }
            (int x,int z)[] goals=null;
            if(IslandHud.Modern && (step.Action is FollowerAction.Walk or FollowerAction.Advance) && SelectionCount>1 &&
                !HasEmbarkedSelection)
                goals=Sim.MarchGoals(selectedIndices.ConvertAll(UnitAt),step.X,step.Z,extend || commandsInGesture>0);
            int assigned=0,members=0;
            var command=new[]{step};
            foreach(int index in SelectedAttackers())
            {
                int i=members++;
                var person=UnitAt(index);
                if(goals!=null)command=new[]{new FollowerCommand(step.Action,goals[i].x,goals[i].z)};
                if(extend ? Sim.Orders.QueueAfterCurrent(person,command[0]) :
                    Sim.Orders.IssueCommandList(person,command,commandsInGesture>0))assigned++;
            }
            if(assigned>0)
            {
                if(!extend)commandsInGesture++;
                LastQueueChange=Time.unscaledTime;
                if(cell.HasValue)
                {
                    OrderCell=cell;
                    OrderTime=LastQueueChange;
                    Signal(cell.Value,step.Action switch
                    {
                        FollowerAction.Opponent or FollowerAction.Building or FollowerAction.Advance=>OrderFlash.Strike,
                        FollowerAction.Walk or FollowerAction.Patrol=>OrderFlash.Move,
                        _=>OrderFlash.Work
                    });
                }
                if(IslandHud.Modern)
                {
                    PlayButton();
                    if(assigned<members)
                        Message($"{assigned} of {members} accepted the order",forSelection:true,showInWorld:true);
                    else if(noticeForSelection)Notice=null;
                }
                else Message($"Order {commandsInGesture}/8 given.",forSelection:true);
            }
            else if(IslandHud.Modern)
            {
                if(cell.HasValue)Signal(cell.Value,OrderFlash.Denied);
                Message(SelectionCount>0 && SelectedUnit.CommandList?.Steps.Length>=FollowerCommandList.Capacity ?
                    "Order queue full" : step.Action==FollowerAction.Advance ? "No land route for this group" : "Cannot add that order",forSelection:true,showInWorld:true);
            }
            return true;
        }
    }
}
