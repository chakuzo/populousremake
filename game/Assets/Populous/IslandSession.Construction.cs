using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private TrainingHut hoveredHut, inspectedHut;
        private TrainingPlanPreview planPreview;
        private int hutOrientation;
        internal int SettlementModel { get; private set; } = 1;
        internal bool PlacingHut { get; private set; }
        internal bool ChoosingRallyPoint { get; private set; }
        internal HutPlacementAssessment? HoveredHutPlacement { get; private set; }
        internal int HutOrientation => hutOrientation;
        internal bool HasHutPlan => (Sim?.Vault?.PlanUnlocked == true || Sim?.IsFourTribeMatch == true) && !IsNetworkGuest && !IsNetworkHost;
        internal bool CanFindHut => HasHutPlan && Sim.TrainingHuts.Count > 0 && !hud.DialogOpen && !hud.DraggingMap &&
            !CameraOwnsPointer && !PlacingHut && !ChoosingRallyPoint && !Targeting;
        internal TrainingHut DisplayedHut => inspectedHut ?? (SelectionCount > 0 ? SelectedUnit.HutOrder : null) ?? hoveredHut;
        internal bool InspectingHut => hud.BuildingsOpen && inspectedHut != null;
        internal TrainingHut IdleTrainingHut => CanFindHut && InspectingHut && inspectedHut.Complete ? inspectedHut : null;
        internal DwellingSite FlagSite => IslandHud.Modern && Sim?.IsFourTribeMatch==true && !Sim.SkirmishEnded &&
            !Targeting && !PlacingHut && !ChoosingRallyPoint && SelectionCount==0 && SelectedBoat==null &&
            InspectedSettlement is { Dismantling:false, IsGuardPost:false } site && site.Tribe==Sim.Viewer ? site : null;

        internal bool CanRallyToShaman => Sim?.OnShores==true && FlagSite?.CanRallyGuards==true;
        private (float x,float z) ShamanFlagPosition => Sim.MyShaman.IsAlive ?
            (Sim.MyShaman.X,Sim.MyShaman.Z) : Sim.TribalOrigin(Sim.Viewer);

        internal (float x,float z)? RallyMarker
        {
            get
            {
                var hut=RallyHut;
                if(hut?.RallyToShaman==true)return ShamanFlagPosition;
                return hut?.RallyPoint;
            }
        }

        internal bool RallyToShaman()
        {
            if(!CanRallyToShaman)return false;
            bool accepted=Sim.Orders.SetShamanRally(FlagSite.Construction);
            var (x,z)=ShamanFlagPosition;
            Signal(new Vector2(x,z),accepted?OrderFlash.Work:OrderFlash.Denied);
            return true;
        }

        private bool SetBuildingFlag(Vector2Int? cell,bool onRoof)
        {
            var site=FlagSite;
            if(site==null || !onRoof && !cell.HasValue)return false;
            var aim=cell??new Vector2Int(site.X,site.Z);
            bool clear=onRoof || aim.x==site.X && aim.y==site.Z;
            (int x,int z) flag=(site.X,site.Z);
            bool accepted=(clear || Sim.RallyDestination(site,aim.x,aim.y,out flag)) &&
                Sim.Orders.SetRallyPoint(site.Construction,clear?null:(aim.x,aim.y));
            Signal(accepted?new Vector2(flag.x,flag.z):new Vector2(aim.x,aim.y),accepted?OrderFlash.Work:OrderFlash.Denied);
            return true;
        }

        internal TrainingHut RallyHut => Sim?.IsFourTribeMatch==true ? FlagSite?.Construction : HasHutPlan && hud.BuildingsOpen && !PlacingHut && !Targeting &&
            (inspectedHut ?? (SelectionCount > 0 ? SelectedUnit.HutOrder : null)) is { Complete: true } hut ? hut : null;
        internal TrainingHut TrainingProgressHut
        {
            get
            {
                if (PlacingHut || Targeting || ChoosingRallyPoint ||
                    (!InspectingHut && (SelectionCount != 1 || !SelectedUnit.IsAlive || SelectedUnit.InCombat))) return null;
                var hut = hud.BuildingsOpen ? DisplayedHut : SelectedUnit.HutOrder;
                return hut != null && (hut.Trainee != null || hut.QueuedCount > 0) ? hut : null;
            }
        }

        internal void FocusNextHut()
        {
            if (!CanFindHut) return;
            var huts = Sim.TrainingHuts;
            var next = huts[0];
            for (int i = 1; i < huts.Count; i++)
            {
                if (huts[i - 1] != inspectedHut) continue;
                next = huts[i];
                break;
            }
            StopCameraFollow();
            InspectHut(next, false);
            Rig.Center(next.X, next.Z);
        }

        internal void ToggleHutPlan()
        {
            if (!HasHutPlan) return;
            ChoosingRallyPoint = false;
            AimingAdvance=false;
            PlacingHut = !PlacingHut;
            HoveredHutPlacement = null;
            if (!PlacingHut) return;
            StopCameraFollow();
            hud.BuildingsOpen = true;
            Targeting = false;
            inspectedHut = null;
        }

        internal void SelectSettlementPlan(int model)
        {
            if (SettlementModel != model) PlacingHut = false;
            SettlementModel = model;
            ToggleHutPlan();
            turnedPlot=suggestedSlipway=null;
            if(SurveyingShore)LocateShore(MinimapCell(Rig.Focus));
        }

        internal void RotateHutPlan()
        {
            if (!PlacingHut)return;
            hutOrientation=(hutOrientation+1)&3;
            if(SurveyingShore)turnedPlot=HoverCell;
        }

        internal void CancelTargeting() { AimingAdvance=false; Targeting = false; PlacingHut = false; ChoosingRallyPoint = false; }

        internal void BeginRallyPoint()
        {
            if (RallyHut is not TrainingHut hut) return;
            inspectedHut = hut;
            StopCameraFollow();
            ChoosingRallyPoint = true;
        }

        internal void SetRallyPoint(Vector2Int? cell)
        {
            if (!ChoosingRallyPoint || RallyHut is not TrainingHut hut) return;
            if (!Sim.Orders.SetRallyPoint(hut, cell is Vector2Int p ? (p.x, p.y) : null)) return;
            ChoosingRallyPoint = false;
            Debug.Log(hut.RallyPoint is { } rally ? $"Training hut ({hut.X}, {hut.Z}) rally point set to ({rally.x}, {rally.z})." :
                $"Training hut ({hut.X}, {hut.Z}) rally point cleared.");
        }

        private void UpdatePlanPreview()
        {
            if (!PlacingHut || !HasHutPlan || !HoverCell.HasValue || hud.DialogOpen || hud.WorldView)
            {
                HoveredHutPlacement = null;
                planPreview.Hide();
                return;
            }
            var cell = HoverCell.Value;
            FaceShore(cell);
            if(SurveyingShore && suggestedSlipway is Vector2Int hint &&
               Sim.AssessSettlementPlan(Sim.Viewer,13,hint.x,hint.y,suggestedDirection).BlockedCells!=0)
                suggestedSlipway=null;
            var placement = Sim.IsFourTribeMatch ?
                Sim.AssessSettlementPlan(Sim.Viewer, SettlementModel, cell.x, cell.y, hutOrientation) :
                Sim.AssessTrainingHut(cell.x, cell.y, hutOrientation);
            HoveredHutPlacement = placement;
            planPreview.Place(this, cell, hutOrientation, placement.BlockedCells);
        }

        private void PlaceHutAtPointer()
        {
            if (!HoverCell.HasValue) return;
            var cell = HoverCell.Value;
            if (Sim.IsFourTribeMatch)
            {
                FaceShore(cell);
                if(Sim.OnShores)
                {
                    var crew=new System.Collections.Generic.List<SimUnit>(selectedIndices.Count);
                    foreach(int index in selectedIndices)crew.Add(UnitAt(index));
                    bool sent=Sim.Orders.RequestPlan(SettlementModel,cell.x,cell.y,hutOrientation,crew);
                    Signal(cell,sent ? OrderFlash.Work : OrderFlash.Denied);
                    if(sent)PlacingHut=UnityEngine.InputSystem.Keyboard.current?.ctrlKey.isPressed==true;
                    return;
                }
                var settlement = Sim.Orders.PlaceSettlementPlan(Sim.Viewer, SettlementModel, cell.x, cell.y, hutOrientation);
                if (settlement == null) {Signal(cell,OrderFlash.Denied);return;}
                Signal(cell,OrderFlash.Work);
                PlacingHut = UnityEngine.InputSystem.Keyboard.current?.ctrlKey.isPressed==true;
                int count = AssignSettlementWorkers(settlement);
                if (settlement.IsGuardPost) return;
                Message(count == 0 ? "Plan placed. Right-click it with a Brave to build." : "Plan placed. Braves are building.");
                return;
            }
            var hut = Sim.PlaceTrainingHut(cell.x, cell.y, hutOrientation);
            if (hut == null) {Signal(cell,OrderFlash.Denied);return;}
            Signal(cell,OrderFlash.Work);
            inspectedHut = hut;
            PlacingHut = false;
            Message("Hut plan placed. Idle Braves can join the work.");
            Debug.Log($"Training hut placed at {cell}, orientation {hutOrientation}, turn {Sim.TickNumber}.");
        }

        private int AssignSettlementWorkers(DwellingSite site)
        {
            int assigned = 0;
            var raider=Sim.RaiderAt(site);
            foreach (int slot in selectedIndices)
            {
                var unit = UnitAt(slot);
                if (raider!=null ? Sim.Orders.OrderAttack(unit,assigned==0 ? raider : Sim.RaiderAt(site,assigned)) :
                    site.Dismantling ? Sim.Orders.OrderDismantle(unit, site) :
                    site.Complete ? Sim.Orders.OrderEnterDwelling(unit, site) : Sim.Orders.OrderBuild(unit, site)) assigned++;
            }
            if(assigned>0)
            {
                Signal(new Vector2(site.X,site.Z),raider==null ? OrderFlash.Work : OrderFlash.Strike);
                if(IslandHud.Modern && Notice!=null && Notice.StartsWith("Plan placed."))Notice=null;
            }
            return assigned;
        }

        private bool OrderAtSettlement(Vector2Int cell)
        {
            foreach (var site in Sim.Dwellings)
            {
                if (site.Tribe != Sim.Viewer || Mathf.Abs(WorldMap.Near(cell.x, site.X) - site.X) > 1 ||
                    Mathf.Abs(WorldMap.Near(cell.y, site.Z) - site.Z) > 1) continue;
                return AssignSettlementWorkers(site) > 0;
            }
            return false;
        }

        private TrainingHut PickTrainingHut(Ray ray, float groundDistance)
        {
            if (Sim.TrainingHuts.Count == 0) return null;
            if (landscape.TryPickTrainingHut(ray, out var cell, groundDistance))
            {
                foreach (var hut in Sim.TrainingHuts)
                    if (hut.X == cell.x && hut.Z == cell.y) return hut;
            }
            if (!HoverCell.HasValue) return null;
            var ground = HoverCell.Value;
            foreach (var hut in Sim.TrainingHuts)
                if (Mathf.Abs(WorldMap.Near(ground.x, hut.X) - hut.X) <= 1 &&
                    Mathf.Abs(WorldMap.Near(ground.y, hut.Z) - hut.Z) <= 1) return hut;
            return null;
        }

        internal void OrderHut(TrainingHut hut)
        {
            if (hut == null || !HasHutPlan) return;
            if (SelectionCount == 0) return;
            bool training = hut.Stage == 4;
            var cell = new Vector2Int(hut.X, hut.Z);
            int ordered = 0;
            foreach (int i in selectedIndices)
            {
                var unit = UnitAt(i);
                if (unit.Role != UnitRole.Brave ||
                    !(training ? Sim.Orders.OrderTrain(unit, hut) : Sim.Orders.OrderBuild(unit, hut))) continue;
                if (ordered == 0) followers[i].AcknowledgeMove(cell);
                ordered++;
            }
            if (ordered == 0) { Message("Select an available Brave to work or train here."); return; }
            inspectedHut = hut;
            OrderCell = cell;
            OrderTime = Time.unscaledTime;
            Signal(cell,OrderFlash.Work);
            Message(training ? (ordered == 1 ? "Brave ordered to train as a Warrior." : $"{ordered} Braves ordered to train.") :
                (ordered == 1 ? "Brave assigned to the hut." : $"{ordered} Braves assigned to the hut."), forSelection: true);
        }

        internal bool CanAssignSelectedBrave(TrainingHut hut)
        {
            foreach (int i in selectedIndices)
            {
                var unit = UnitAt(i);
                if (unit.Role == UnitRole.Brave && unit.IsAlive && !unit.InCombat &&
                    !unit.IsInsideHut && unit.HutOrder != hut) return true;
            }
            return false;
        }

        internal string TrainIdleBrave(TrainingHut hut)
        {
            if (hut == null || hut != IdleTrainingHut) return null;
            SimUnit recruited = Sim.Orders.OrderIdleBraveToTrain(hut);
            string unavailable = "No idle Braves available.";
            for (int i = 0; i < Sim.MyPeopleCount; i++)
            {
                var brave = Sim.MyPeople[i];
                if (brave == recruited)
                {
                    followers[i + 1].AcknowledgeMove(new Vector2Int(hut.X, hut.Z));
                    return $"Brave {i + 1} queued for training.";
                }
                if (recruited != null || !Sim.IsIdleBrave(brave)) continue;
                if (brave.HoldFromRecruitment) unavailable = "Select a stopped Brave to train them.";
                else if (brave.DropWoodTurn > 0) unavailable = "A Brave is finishing a wood delivery.";
                else return "No available Brave can reach this hut.";
            }
            return unavailable;
        }

        private void InspectHut(TrainingHut hut, bool removePlan)
        {
            if (removePlan && hut.Stage < 0 && Sim.CancelTrainingHut(hut))
            {
                inspectedHut = hoveredHut = null;
                Message("Hut plan removed.");
                return;
            }
            hud.BuildingsOpen = true;
            inspectedHut = hut;
        }
    }
}
