using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private DwellingSite pressedSettlement;
        internal DwellingSite PointedBuildingInfo { get; private set; }
        internal UnityEngine.Vector2? WorldScreenPointer => referencePointer ?? Mouse.current?.position.ReadValue();
        private DwellingSite inspectedSettlement;
        internal DwellingSite InspectedSettlement =>
            inspectedSettlement != null && Sim.Dwellings.Contains(inspectedSettlement) ? inspectedSettlement : null;

        internal void CloseSettlementInspection() => inspectedSettlement=null;

        internal void SendSelectedToNearestSettlement(int model)
        {
            CancelTargeting();
            bool acknowledged=false;
            foreach (int index in selectedIndices)
            {
                var site=Sim.Orders.SendToNearestSettlement(UnitAt(index),model);
                if (site!=null && !acknowledged)
                {
                    followers[index].AcknowledgeMove(new UnityEngine.Vector2Int(site.X,site.Z));
                    acknowledged=true;
                }
            }
        }

        private void InspectSettlement(DwellingSite site)
        {
            ClearSelection();
            CancelTargeting();
            inspectedSettlement=site;
        }

        internal bool TrySettlementRoof(DwellingSite site,out UnityEngine.Vector3 screen)
        {
            screen=default;
            if (!landscape.TryVillageRoof(site.Construction,out var world)) return false;
            screen=Rig.Camera.WorldToScreenPoint(world);
            return screen.z>0;
        }

        internal bool ToggleSettlementDismantling(DwellingSite site) =>
            site != null && Sim.Orders.SetSettlementDismantle(site, !site.Dismantling);

        internal IEnumerable<SimUnit> SettlementPeople(DwellingSite site, bool builders)
        {
            if (builders)
            {
                foreach (var person in site.Construction.Workers) if (person.IsAlive) yield return person;
            }
            else if (site.IsGuardPost)
            {
                if (Sim.MyShaman.GuardStation==site) yield return Sim.MyShaman;
                var people=site.Tribe==Sim.Viewer ? Sim.MyPeople : Sim.OtherPeople;
                foreach (var person in people) if (person.IsAlive && person.GuardStation==site) yield return person;
            }
            else
            {
                foreach (var person in site.Occupants) if (person.Sheltered && person.IsAlive) yield return person;
                if (site.Construction.Trainee is SimUnit trainee && trainee.IsAlive) yield return trainee;
            }
        }

        internal bool SelectSettlementPeople(DwellingSite site, SimUnit person, bool builders, bool all)
        {
            if (site == null || site.Tribe != Sim.Viewer || !Sim.Dwellings.Contains(site)) return false;
            var group=SettlementPeople(site,builders).ToList();
            if (!group.Contains(person)) return false;
            bool selected=false;
            for (int i=0;i<=Sim.MyPeopleCount;i++)
            {
                var member=UnitAt(i);
                if ((!all && member!=person) || !group.Contains(member) || !CanControl(member.Role)) continue;
                if (!selected) { Select(i); selected=true; }
                else selectedIndices.Add(i);
            }
            if (!selected) return false;
            inspectedSettlement=site;
            UpdateFollowerSelection();
            return true;
        }

        internal void SelectPostGuards(DwellingSite post)
        {
            int first=-1;
            for (int index=0;index<=Sim.MyPeopleCount;index++)
            {
                var person=UnitAt(index);
                if (person.GuardStation!=post || !person.IsAlive || person.Imprisoned || !CanControl(person.Role) || IsSelected(index)) continue;
                if (first<0)
                {
                    first=index;
                    if (SelectionCount==0) { Select(index,false); continue; }
                    RememberSelection();
                }
                selectedIndices.Add(index);
            }
            if (first<0) return;
            inspectedSettlement=post;
            UpdateFollowerSelection();
            followers[first].PlaySelectionVoice();
        }

        internal void FocusSettlementPerson(SimUnit person)
        {
            StopCameraFollow();
            FocusUnit(person);
        }

        internal bool ReleaseSettlementOccupant(DwellingSite site, SimUnit person = null) =>
            Sim.Orders.ReleaseSettlementOccupant(site, person);

        private bool ExtendGuardCircuit()
        {
            if (!IslandHud.Modern || Keyboard.current?.shiftKey.isPressed!=true ||
                pressedSettlement is not {IsGuardPost:true} post || post!=PointedSettlement ||
                post.Tribe!=Sim.Viewer || !selectedIndices.Exists(i=>UnitAt(i).GuardStation?.IsGuardPost==true ||
                    UnitAt(i).CommandList?.Current.Guard==true)) return false;
            return IssueQueued(FollowerCommand.AtSettlement(post),true,HoverCell);
        }

        private bool ShiftClickSettlement()
        {
            return pressedSettlement != null && pressedSettlement == PointedSettlement &&
                Keyboard.current?.shiftKey.isPressed == true && ReleaseSettlementOccupant(pressedSettlement);
        }
    }
}
