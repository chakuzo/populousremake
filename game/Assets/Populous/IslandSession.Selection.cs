using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        // The first member is the primary follower for camera and sidebar actions.
        private readonly List<int> selectedIndices = new();
        private readonly List<int> previousSelection = new();
        private int[][] numberedGroups = new int[InfernoJournal.GroupCount][];
        private Vector2? selectionAnchor;
        private int? pressedFollower;
        private TrainingHut pressedHut;
        private SimBoat hoveredBoat, pressedBoat;
        private SimBoat selectedBoat;
        internal SimBoat SelectedBoat { get => selectedBoat?.Life>0 && selectedBoat.Tribe==Sim.Viewer &&
            (SelectionCount==0 || SelectionCount==1 && SelectedUnit.Boat==selectedBoat) ? selectedBoat : null; private set => selectedBoat=value; }
        private SimBoat inspectedBoat;
        private SimBoat dismissedFleet;
        private readonly List<SimBoat> fleet = new();
        internal bool HasEmbarkedSelection
        {
            get
            {
                if(Sim?.OnShores!=true)return false;
                foreach(int i in selectedIndices)if(i<=Sim.MyPeopleCount && UnitAt(i).Boat!=null)return true;
                return false;
            }
        }

        internal IReadOnlyList<SimBoat> SelectedFleet
        {
            get
            {
                fleet.Clear();
                if(Sim?.OnShores!=true || SelectionCount==0)return fleet;
                foreach(int i in selectedIndices)
                {
                    if(i>Sim.MyPeopleCount)continue;
                    var boat=UnitAt(i).Boat;
                    if(boat?.Life>0 && boat.Tribe==Sim.Viewer && !fleet.Contains(boat))fleet.Add(boat);
                }
                if(fleet.Count>0 && fleet[0]==dismissedFleet)fleet.Clear();
                return fleet;
            }
        }

        private void AddCrewToSelection(SimBoat boat)
        {
            var previous=SelectedBoat;
            RememberSelection();
            if(SelectionCount==0)ClearSelection();
            for(int i=0;i<=Sim.MyPeopleCount;i++)
            {
                var p=UnitAt(i);
                if(p.Boat!=null && (p.Boat==previous || p.Boat==boat) && !IsSelected(i) &&
                    p.IsAlive && CanControl(p.Role))selectedIndices.Add(i);
            }
            if(SelectionCount==0)return;
            selectedIndex=selectedIndices[0];
            SelectedBoat=inspectedBoat=null;
            UpdateFollowerSelection();
        }

        internal bool ReleaseFromSeat(SimUnit person)
        {
            if(person==null || person.Tribe!=Sim.Viewer)return false;
            if(person.Boat is {} ship)return Sim.Orders.OrderLeaveVehicle(ship,person);
            if(person.InGuardTower)return Sim.Orders.OrderExitTower(person);
            if(!person.IsInsideHut)return false;
            foreach(var site in Sim.Dwellings)
                if(site.Construction==person.HutOrder)return ReleaseSettlementOccupant(site,person);
            return false;
        }

        internal SimBoat InspectedBoat => inspectedBoat?.Life>0 && inspectedBoat.Tribe==Sim.Viewer ? inspectedBoat : null;

        internal void InspectBoat(SimBoat boat)
        {
            ClearSelection();
            CancelTargeting();
            inspectedBoat=boat;
            SelectedBoat=boat;
        }

        internal DwellingSite PointedSettlement { get; private set; }
        internal Rect? SelectionBox { get; private set; }
        internal int SelectionCount => selectedIndices.Count;
        internal bool IsSelected(int index) => selectedIndices.Contains(index);
        internal bool IsPointedFollower(int index) => hoveredFollower==index;

        internal bool TryInspectedPersonBounds(int index,SimUnit person,out Rect bounds)
        {
            bounds=default;
            return index>=0 && index<=Sim.MyPeopleCount && UnitAt(index)==person && person.IsAlive && !person.IsInsideHut &&
                   CanSeeFollower(followers[index]) && followers[index].TryGetScreenBounds(Rig.Camera,out bounds);
        }

        internal bool TryFollowerMarker(int index, bool enemy, out Rect screenBounds, out bool pointed, bool recent=false)
        {
            screenBounds = default;
            var unit = enemy ? Sim.OtherPeople[index] : UnitAt(index);
            pointed = enemy ? unit == hoveredEnemy : hoveredFollower == index;
            // A finishing animation may show the last fraction of the bar.
            // This is a drawing query only and never makes a body selectable.
            if (unit.IsInsideHut || !recent && (!unit.IsAlive || !pointed && (enemy || !IsSelected(index))))return false;
            if (recent && !pointed && enemy && (unit.IsInvisible || unit.DisplayTribe==Sim.Viewer))return false;
            var view = enemy ? enemyViews[index] : followers[index];
            return view.TryGetScreenBounds(Rig.Camera, out screenBounds) && CanSeeFollower(view);
        }

        internal bool PointingAtHome { get; private set; }
        internal string PointedSiteName => hoveredSite == WorshipSite.Vault ? "Vault of Knowledge" :
            hoveredSite==WorshipSite.Angel ? "Death Angel totem" : hoveredSite==WorshipSite.Volcano ? "Volcano totem" :
            hoveredSite.HasValue ? "Stone Head" : hoveredHut != null ? "Warrior Training Hut" : PointingAtHome ? "Hut" : null;
        private static float SelectionPadding => Mathf.Max(9f, 12f * IslandHud.Scale);

        private bool CanSeeFollower(PopulousCharacterView view)
        {
            var point = Rig.Camera.WorldToScreenPoint(view.AimPoint);
            if (point.z <= 0) return false;
            var ray = Rig.Camera.ScreenPointToRay(point);
            return landscape.CanSeeActor(ray, Vector3.Dot(view.AimPoint - ray.origin, ray.direction));
        }

        private void BeginSelectionDrag(Vector2 pointer)
        {
            selectionAnchor = pointer;
            SelectionBox = null;
            pressedFollower = hoveredFollower;
            pressedRival = IslandHud.Modern && !pressedFollower.HasValue && VisibleRival(hoveredEnemy) ? hoveredEnemy : null;
            pressedHut = hoveredHut;
            pressedSettlement = PointedSettlement;
            pressedBoat = hoveredBoat;
        }

        private void CancelSelectionDrag()
        {
            selectionAnchor = null;
            SelectionBox = null;
            pressedFollower = null;
            pressedRival = null;
            pressedHut = null;
            pressedSettlement = null;
            pressedBoat = null;
        }

        private void ReadSelectionDrag(Vector2 pointer, bool overWorld, bool released)
        {
            Vector2 anchor = selectionAnchor.Value;
            float threshold = Mathf.Max(5f, 6f * IslandHud.Scale);
            if (SelectionBox.HasValue || (pointer - anchor).sqrMagnitude >= threshold * threshold)
            {
                pointer.x = Mathf.Clamp(pointer.x, IslandHud.PixelWidth, Screen.width);
                pointer.y = Mathf.Clamp(pointer.y, 0, Screen.height);
                SelectionBox = Rect.MinMaxRect(Mathf.Min(anchor.x, pointer.x), Mathf.Min(anchor.y, pointer.y),
                    Mathf.Max(anchor.x, pointer.x), Mathf.Max(anchor.y, pointer.y));
            }
            if (!released) return;
            if (SelectionBox is Rect rectangle) { lastTapped=null; SelectInRectangle(rectangle); }
            else if (overWorld && ExtendGuardCircuit()) { CancelSelectionDrag(); return; }
            else if (IslandHud.Modern && overWorld && pressedFollower is int tapped &&
                (hoveredFollower==tapped || !hoveredFollower.HasValue) && UnitAt(tapped).Boat==null &&
                !(pressedSettlement!=null && UnityEngine.InputSystem.Keyboard.current?.ctrlKey.isPressed==true))
                TapFollower(tapped,pointer);
            else if(overWorld && pressedRival!=null && (hoveredEnemy==pressedRival || hoveredEnemy==null) &&
                !ExtendSelection)hud.InspectRival(pressedRival);
            else if (overWorld && Sim.OnShores && pressedBoat?.Tribe==Sim.Viewer && pressedBoat==hoveredBoat &&
                ExtendSelection && pressedBoat.Passengers.Count>0) AddCrewToSelection(pressedBoat);
            else if (overWorld && Sim.IsFourTribeMatch && pressedFollower is int extra &&
                hoveredFollower==extra && ExtendSelection)
                AddToSelection(extra);
            else if (overWorld && pressedBoat != null && pressedBoat.Tribe == Sim.Viewer && pressedBoat == hoveredBoat &&
                (!pressedFollower.HasValue || UnitAt(pressedFollower.Value).Boat == pressedBoat))
            {
                var boat = pressedBoat;
                if (UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed == true)
                    Sim.Orders.OrderReleaseCrew(boat, false);
                else
                {
                    ClearSelection();
                    SelectedBoat = boat;
                }
            }
            else if (overWorld && !ShiftClickSettlement()) SelectUnderPointer(pressedFollower, pressedHut);
            CancelSelectionDrag();
        }

        private void RememberSelection()
        {
            rosterVisit=null;
            dismissedFleet=null;
            commandsInGesture=0;
            if (Sim?.IsFourTribeMatch!=true || selectedIndices.Count==0) return;
            previousSelection.Clear();
            previousSelection.AddRange(selectedIndices);
        }

        private void AddToSelection(int index)
        {
            var person=UnitAt(index);
            if (!person.IsAlive || !CanControl(person.Role) || IsSelected(index)) return;
            if (SelectionCount==0) { Select(index); return; }
            RememberSelection();
            selectedIndices.Add(index);
            SelectedBoat=null;
            UpdateFollowerSelection();
            followers[index].PlaySelectionVoice();
        }

        private void RecallPreviousSelection()
        {
            var members=previousSelection.Where(i=>i>=0 && i<=Sim.MyPeopleCount &&
                UnitAt(i).IsAlive && CanControl(UnitAt(i).Role)).ToArray();
            if (members.Length==0) return;
            ClearSelection();
            CancelTargeting();
            selectedIndices.AddRange(members);
            selectedIndex=members[0];
            UpdateFollowerSelection();
            followers[selectedIndex].PlaySelectionVoice();
        }

        private void ForgetNumberedMember(int index)
        {
            // Slot zero always denotes the tribe's Shaman, including after rebirth.
            // A graduate can change the role of a follower slot.
            for (int number = 0; number < numberedGroups.Length; number++)
                if (numberedGroups[number] is int[] group && System.Array.IndexOf(group,index) >= 0)
                    numberedGroups[number] = group.Where(member => member != index).ToArray();
        }

        private void UseNumberedGroup(int number, bool assign, bool combine, bool visit)
        {
            if (assign)
            {
                numberedGroups[number] = selectedIndices.Where(i => UnitAt(i).IsAlive).ToArray();
                return;
            }
            var members = numberedGroups[number] ?? System.Array.Empty<int>();
            var active = members.Where(i => i >= 0 && i <= Sim.MyPeopleCount && UnitAt(i).IsAlive &&
                !UnitAt(i).Imprisoned && CanControl(UnitAt(i).Role)).ToArray();
            if (combine && active.Length == 0) return;
            if (combine) RememberSelection();
            else ClearSelection();
            foreach (int index in active)
                if (!IsSelected(index)) selectedIndices.Add(index);
            if (selectedIndices.Count == 0) { UpdateFollowerSelection(); return; }
            selectedIndex = selectedIndices[0];
            CloseSettlementInspection();
            inspectedBoat = null;
            SelectedBoat = SelectionCount == 1 ? SelectedUnit.Boat : null;
            CancelTargeting();
            UpdateFollowerSelection();
            followers[selectedIndex].PlaySelectionVoice();
            if (visit && active.Length > 0) FocusUnit(UnitAt(active[0]));
        }

        private void ClearSelection()
        {
            AimingAdvance=false;
            if(IslandHud.Modern)hud?.ForgetInspectedPerson();
            RememberSelection();
            CloseSettlementInspection();
            inspectedBoat = null;
            SelectedBoat = null;
            selectedIndices.Clear();
            OrderCell = null;
            inspectedHut = null;
            if (noticeForSelection) Notice = null;
            StopCameraFollow();
        }

        private void SelectUnderPointer(int? follower, TrainingHut hut)
        {
            var site=pressedSettlement==PointedSettlement ? PointedSettlement : null;
            if (site!=null && UnityEngine.InputSystem.Keyboard.current?.ctrlKey.isPressed==true) InspectSettlement(site);
            else if (follower is int index) Select(index);
            else if (PointedSettlement?.Tribe == Sim.Viewer && PointedSettlement.Garrison is SimUnit guard)
                SelectPassenger(guard);
            else if (site!=null) InspectSettlement(site);
            else if (hut != null && Sim.TrainingHuts.Contains(hut)) InspectHut(hut, false);
            else ClearSelection();
        }

        internal void SelectPassenger(SimUnit passenger)
        {
            for (int i = 0; i <= Sim.MyPeopleCount; i++)
                if (UnitAt(i) == passenger) { Select(i); return; }
        }

        internal bool ExtendSelection => (IslandHud.Modern || Sim.IsFourTribeMatch) && UnityEngine.InputSystem.Keyboard.current is {} keyboard &&
            (keyboard.ctrlKey.isPressed || IslandHud.Modern && keyboard.shiftKey.isPressed);

        // Both the live drag and the release use the projected model bounds.
        // The empty ground behind a ridge must not select a hidden follower.
        internal bool InsideSelection(int i,Rect rectangle,out Rect bounds)
        {
            bounds=default;
            var unit=UnitAt(i);
            if (!unit.IsAlive || unit.Imprisoned || unit.IsInsideHut || !CanControl(unit.Role)) return false;
            if(Sim.OnShores && unit.Boat is {} vessel && landscape.TryVesselAnchor(vessel,out var centre,centre:true))
            {
                // The label anchor can be above the highest point of the
                // gunwale. Dragging through the deck selects the whole crew.
                var anchor=Rig.Camera.WorldToScreenPoint(centre);
                if(anchor.z>0 && !hud.CombatPanelContains(anchor) && rectangle.Contains((Vector2)anchor))
                {
                    bounds=new Rect(anchor.x-6,anchor.y-6,12,12);
                    return true;
                }
            }
            var view=followers[i];
            var point=Rig.Camera.WorldToScreenPoint(view.AimPoint);
            if (point.z<=0 || hud.CombatPanelContains(point)) return false;
            return view.TryGetScreenBounds(Rig.Camera,out bounds) && rectangle.Overlaps(bounds) && CanSeeFollower(view);
        }

        internal Vector3 UnitFoot(int index,bool enemy) =>
            Rig.Camera.WorldToScreenPoint((enemy ? enemyViews[index] : followers[index]).transform.position);

        private void SelectInRectangle(Rect rectangle)
        {
            bool append=IslandHud.Modern && ExtendSelection && SelectionCount>0;
            if(append)RememberSelection();
            else ClearSelection();
            int start=SelectionCount;
            for(int i=0;i<=Sim.MyPeopleCount;i++)
                if ((!append || !IsSelected(i)) && InsideSelection(i,rectangle,out _)) selectedIndices.Add(i);
            if (SelectionCount==0) return;
            selectedIndex=selectedIndices[0];
            SelectedBoat=SelectionCount==1 ? SelectedUnit.Boat : null;
            UpdateFollowerSelection();
            if (SelectionCount>start) followers[selectedIndices[start]].PlaySelectionVoice();
            Debug.Log($"Box selected {SelectionCount} followers: {string.Join(", ", selectedIndices)}.");
        }

        private void PruneSelection()
        {
            if (SelectionCount == 0) return;
            for (int i = SelectionCount - 1; i >= 0; i--)
            {
                int index = selectedIndices[i];
                if (index > Sim.MyPeopleCount || !UnitAt(index).IsAlive || !CanControl(UnitAt(index).Role))
                    selectedIndices.RemoveAt(i);
            }
            if (SelectionCount > 0) selectedIndex = selectedIndices[0];
            else if(IslandHud.Modern && Sim.IsFourTribeMatch)
            {
                // Never redirect the next order to someone outside the group.
                ClearSelection();
            }
            else CycleSelection(false, false);
        }

        private void AcknowledgeGroundMove(Vector2Int cell, IReadOnlyList<SimUnit> group)
        {
            if (!Sim.IsFourTribeMatch || group.Any(person => person.Boat != null))
            {
                followers[selectedIndex].AcknowledgeMove(cell);
                return;
            }
            // A mixed native ground command queues each vocal family on the same turn.
            foreach (var family in group.Where(Sim.CanReceiveFootMove).GroupBy(person => person.Role switch
            {
                UnitRole.Shaman or UnitRole.Spy or UnitRole.Preacher => person.Role,
                _ => UnitRole.Brave
            }))
            {
                int speaker = family.Key == UnitRole.Shaman ? 0 : selectedIndex;
                AcknowledgeOrder(speaker, family.Key, family.Count());
            }
        }

        private readonly Dictionary<(UnitRole family, int size), double> nextOrderVoice = new();

        private void AcknowledgeOrder(int speaker, UnitRole family, int count)
        {
            int size = family is UnitRole.Spy or UnitRole.Preacher ? Mathf.Min(4, count) : 1;
            var bank = (family, size);
            double now = Time.unscaledTimeAsDouble;
            // Changing the speaking person preserves the bank's brief real-time cooldown.
            if (nextOrderVoice.TryGetValue(bank, out double available) && now < available) return;
            nextOrderVoice[bank] = now + .25;
            if (family == UnitRole.Shaman) followers[speaker].PlayShamanOrderVoice();
            else
            {
                var person = UnitAt(speaker);
                PlaySpellSound(Art.MoveVoice(family, count), person.Tribe, person.X, person.Z, .34f);
            }
        }

        private void MoveGroup(Vector2Int cell)
        {
            var units = new List<SimUnit>(SelectionCount);
            foreach (int i in selectedIndices) units.Add(UnitAt(i));
            int ordered;
            bool accepted=IslandHud.Modern ? Sim.Orders.OrderMarch(units,cell.x,cell.y,out ordered) :
                Sim.Orders.TryOrderGroupMove(units,cell.x,cell.y,out ordered);
            if (!accepted)
            {
                Signal(cell,OrderFlash.Denied);
                Message("Choose a point on dry land.", forSelection: true);
                return;
            }
            if (ordered == 0) { Signal(cell,OrderFlash.Denied); return; }
            inspectedHut = null;
            AcknowledgeGroundMove(cell, units);
            Signal(cell,OrderFlash.Move);
            OrderCell = cell;
            OrderTime = Time.unscaledTime;
            Message($"{ordered} followers ordered to move.", forSelection: true);
            Debug.Log($"{ordered} selected followers ordered to {cell} on turn {Sim.TickNumber}.");
        }
    }
}
