using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private bool referenceConstruction, referenceWestConstruction;
        private int hutStep, hutStepTurn, lastHutWood, observedHutStages, largestCrew, hutCompletedTurn;
        private bool sawCarriedWood, sawTrainee, sawQueue;
        private TrainingHut buildingUnderTest;
        private string referenceFilmFolder;
        private int lastFilmPair = -1, filmFrame;
        private int releaseHutPointerAfterFrame = -1;

        private void LateUpdate()
        {
            if (referenceFilmFolder == null || !referenceProgression || Sim == null) return;
            int turn = Sim.TickNumber;
            if (turn / 2 == lastFilmPair) return;
            lastFilmPair = turn / 2;
            string frame = filmFrame.ToString("D5");
            filmFrame++;
            string wall = Time.realtimeSinceStartupAsDouble.ToString("F5", CultureInfo.InvariantCulture);
            ScreenCapture.CaptureScreenshot(Path.Combine(referenceFilmFolder, frame + ".png"));
            Debug.Log($"HUT_FILM {frame} {turn} {wall}");
        }

        private void RecordTrainingHut()
        {
            int turn = Sim.TickNumber;
            var site = referenceWestConstruction ? new Vector2Int(122, 105) : new Vector2Int(2, 107);
            var invalid = site + Vector2Int.right;
            if (releaseHutPointerAfterFrame >= 0 && Time.frameCount > releaseHutPointerAfterFrame)
            {
                referencePointer = null;
                releaseHutPointerAfterFrame = -1;
            }
            if (buildingUnderTest != null) ObserveHut(buildingUnderTest, turn);
            if (turn - hutStepTurn < 8) return;
            switch (hutStep)
            {
                case 0:
                    CheckHut(sawGuardFight && sawVaultResume && HasHutPlan && Sim.TrainingHuts.Count == 0, "fresh guarded Vault grant");
                    Guide = false;
                    if (Array.IndexOf(Environment.GetCommandLineArgs(), "--reference-frame-film") >= 0)
                    {
                        referenceFilmFolder = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), "frames");
                        Directory.CreateDirectory(referenceFilmFolder);
                    }
                    Select(3);
                    Rig.Center(site.x, site.y);
                    Rig.Position(landscape);
                    ToggleHutPlan();
                    AimAtGround(invalid);
                    break;
                case 1:
                    CheckHut(PlacingHut && HoverCell == invalid &&
                        !Sim.CanPlaceTrainingHut(HoverCell.Value.x, HoverCell.Value.y, hutOrientation), "blocked ground");
                    LeftClickWorld();
                    CheckHut(PlacingHut && Sim.TrainingHuts.Count == 0, "rejected click retains plan");
                    SaveHutPointer("hut-plan-invalid", turn);
                    break;
                case 2:
                    if (referenceWestConstruction) { RotateHutPlan(); RotateHutPlan(); }
                    AimAtGround(site);
                    break;
                case 3:
                    CheckHut(HoverCell == site && Sim.CanPlaceTrainingHut(site.x, site.y, hutOrientation), "valid ground under pointer");
                    SaveHutPointer("hut-plan-valid", turn);
                    break;
                case 4:
                    LeftClickWorld();
                    CheckHut(!PlacingHut && Sim.TrainingHuts.Count == 1, "plan placement from pointer");
                    break;
                case 5:
                    CheckHut(hoveredHut == Sim.TrainingHuts[0], "picked new footprint");
                    RightClickWorld(null, HoverCell, false, hoveredHut, true);
                    CheckHut(Sim.TrainingHuts.Count == 0, "cancel ordinary marker");
                    ToggleHutPlan();
                    break;
                case 6:
                    LeftClickWorld();
                    CheckHut(Sim.TrainingHuts.Count == 1, "reused restored site");
                    buildingUnderTest = Sim.TrainingHuts[0];
                    CheckHut(buildingUnderTest.X == site.x && buildingUnderTest.Z == site.y &&
                        buildingUnderTest.Orientation == (referenceWestConstruction ? 2 : 0), "marker coordinates and rotation");
                    Debug.Log($"HUT_REF placed {turn} at {site} rotation {buildingUnderTest.Orientation}");
                    break;
                case 7:
                    SaveHutPointer("hut-marker", turn);
                    if (referenceWestConstruction)
                    {
                        CheckHut(hoveredHut == buildingUnderTest, "aimed at new plan");
                        RightClickWorld(null, HoverCell, false, hoveredHut);
                        CheckHut(SelectedUnit.HutOrder == buildingUnderTest, "explicit Brave build order");
                    }
                    releaseHutPointerAfterFrame = Time.frameCount;
                    break;
                case 8:
                    if (buildingUnderTest.Stage < 4 || turn - hutCompletedTurn < 16) return;
                    CheckHut(observedHutStages == 31 && largestCrew > 1 && sawCarriedWood &&
                        buildingUnderTest.Wood == 800, "stage sequence, physical deliveries and workforce");
                    Select(3);
                    referencePointer = FindTrainingMeshPixel(site);
                    break;
                case 9:
                    CheckHut(hoveredHut == buildingUnderTest, "picked finished building");
                    if (hoveredFollower.HasValue)
                    {
                        referencePointer = FindTrainingMeshPixel(site);
                        return;
                    }
                    LeftClickWorld();
                    CheckHut(inspectedHut == buildingUnderTest, "building query");
                    SaveHutPointer("hut-enter", turn);
                    RightClickWorld(null, HoverCell, false, hoveredHut);
                    CheckHut(SelectedUnit.HutOrder == buildingUnderTest,
                        $"first trainee assigned (selected {selectedIndex} {Selected}, work {SelectedUnit.WorkAction}, guard {hoveringGuard})");
                    Select(4);
                    RightClickWorld(null, HoverCell, false, hoveredHut);
                    CheckHut(SelectedUnit.HutOrder == buildingUnderTest, "second trainee assigned");
                    releaseHutPointerAfterFrame = Time.frameCount;
                    break;
                case 10:
                    if (UnitAt(3).Role != UnitRole.Warrior || UnitAt(4).Role != UnitRole.Warrior) return;
                    CheckHut(sawTrainee && sawQueue, "single trainee and waiting queue");
                    Select(3);
                    SaveGuardFrame("hut-warriors");
                    RightClickWorld(null, Map.ShamanSpawn);
                    CheckHut(SelectedUnit.HasDestination, "trained Warrior accepts a ground order");
                    break;
                case 11:
                    if (SelectedUnit.HasDestination) return;
                    CheckHut(WrapCell(SelectedUnit.X) == Map.ShamanSpawn.x && WrapCell(SelectedUnit.Z) == Map.ShamanSpawn.y,
                        "trained Warrior arrived");
                    Debug.Log($"HUT_REF done {turn} at {site}, two Warriors, maximum crew {largestCrew}");
                    Application.Quit();
                    referenceProgression = false;
                    return;
            }
            Debug.Log($"HUT_REF input {hutStep} turn {turn}");
            hutStepTurn = turn;
            hutStep++;
        }

        private void ObserveHut(TrainingHut hut, int turn)
        {
            if (hut.Wood != lastHutWood)
            {
                CheckHut(hut.Wood > lastHutWood && hut.Wood % 100 == 0, "wood deliveries");
                lastHutWood = hut.Wood;
                Debug.Log($"HUT_REF wood {turn} {hut.Wood}");
            }
            if (hut.Stage >= 0 && (observedHutStages & (1 << hut.Stage)) == 0)
            {
                observedHutStages |= 1 << hut.Stage;
                if (hut.Stage == 4) hutCompletedTurn = turn;
                SaveGuardFrame($"hut-stage-{hut.Stage}");
                Debug.Log($"HUT_REF stage {hut.Stage} turn {turn} wood {hut.Wood}");
            }
            largestCrew = Math.Max(largestCrew, hut.WorkerCount);
            foreach (var unit in Sim.Braves) if (unit.WoodCarrying > 0) sawCarriedWood = true;
            if (hut.Trainee != null) sawTrainee = true;
            if (hut.QueuedCount > 0) sawQueue = true;
        }

        private void AimAtGround(Vector2Int cell) =>
            referencePointer = (Vector2)Rig.Camera.WorldToScreenPoint(WorldPoint(cell.x, cell.y));

        private void SaveHutPointer(string label, int turn)
        {
            var point = referencePointer.Value;
            Debug.Log($"HUT_REF pointer {label} {Mathf.FloorToInt(point.x)} {Mathf.FloorToInt(Screen.height - point.y)} turn {turn}");
            SaveGuardFrame(label);
        }

        private Vector2 FindTrainingMeshPixel(Vector2Int site)
        {
            Vector2 aim = Rig.Camera.WorldToScreenPoint(WorldPoint(site.x, site.y) + Vector3.up * .8f);
            for (int y = 65; y >= 0; y -= 5)
            for (int x = -25; x <= 25; x += 5)
            {
                var point = aim + new Vector2(x, y);
                if (!landscape.TryPickTrainingHut(Rig.Camera.ScreenPointToRay(point), out var hit) || hit != site) continue;
                bool person = false;
                foreach (var view in followers)
                    if (view.gameObject.activeSelf && view.HitTest(Rig.Camera, point, SelectionPadding)) person = true;
                if (!person) return point;
            }
            throw new InvalidOperationException("The rendered training hut has no visible pickable surface.");
        }

        private static void CheckHut(bool result, string observation)
        {
            if (!result) throw new InvalidOperationException("Training hut check failed at " + observation);
        }
    }
}
