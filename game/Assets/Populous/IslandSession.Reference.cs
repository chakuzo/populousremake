using System.Text;
using System;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private bool referenceCrossing;
        private bool referenceProgression;
        private bool referenceGuardSpell, referenceRealtime, sawGuardFight, sawVaultResume;
        private Vector2? referencePointer;
        private int guardStep, guardStepTurn;
        private bool guardRoseFromGround;
        private bool IsReferenceRun => referenceCrossing || referenceProgression;
        private int[,] referenceHeights;
        private int progressionStep, spentOnTurn, lastLightningCharges = -1;

        // Drive a fresh campaign through the same orders as the mouse and spell buttons.
        // Keep the renderer and fixed-step simulation running between orders.
        private void RecordProgressionTick()
        {
            try
            {
                int turn = Sim.TickNumber;
                if (referenceConstruction && turn == 390)
                {
                    Rig.Center(127, 125);
                    Rig.Position(landscape);
                    SaveGuardFrame("sky-vault");
                }
                if (referenceConstruction && turn == 430)
                {
                    Rig.Center(5, 125);
                    Rig.Position(landscape);
                    SaveGuardFrame("sky-six-east");
                }
                if (referenceConstruction && turn == 470)
                {
                    Rig.Center(11, 125);
                    Rig.Position(landscape);
                    SaveGuardFrame("sky-twelve-east");
                }
                if (turn > (referenceConstruction ? 6400 : 2600)) throw new InvalidOperationException($"Timed out at stage {progressionStep}");
                if (!sawGuardFight && Sim.Shaman.InCombat)
                {
                    sawGuardFight = true;
                    Debug.Log($"PROGRESSION_REF guard joined {turn}");
                }
                if (sawGuardFight && !sawVaultResume && !Sim.VaultGuard.IsAlive && Sim.Vault.HasOrder(Sim.Shaman))
                {
                    sawVaultResume = true;
                    Debug.Log($"PROGRESSION_REF guard defeated {turn}; Shaman retained Vault order");
                }
                if (Sim.LightningCharges != lastLightningCharges)
                {
                    lastLightningCharges = Sim.LightningCharges;
                    Debug.Log($"PROGRESSION_REF lightning {turn} {lastLightningCharges}");
                }
                switch (progressionStep)
                {
                    case 0:
                        Guide = false;
                        if (Sim.Head == null || Sim.Vault == null || Sim.LightningHead == null ||
                            Sim.LandBridgeCharges != 0 || Sim.LightningCharges != 0 || Sim.ActiveBraveCount != 6 ||
                            Sim.VaultGuard == null || Map.VaultGuardSpawn != new Vector2Int(127, 125))
                            throw new InvalidOperationException("Expected a fresh solo World 1.");
                        Select(1);
                        ClickReferenceMonument(Map.LandBridgeHead.Value, WorshipSite.LandBridge);
                        Select(0);
                        RightClickWorld(null, NearShore);
                        break;
                    case 1:
                        if (Sim.Shaman.HasDestination || Sim.LandBridgeCharges == 0) return;
                        ToggleSpell();
                        Cast(FarShore);
                        if (!Sim.HasCastLandBridge) throw new InvalidOperationException("The shore cast failed.");
                        Select(2);
                        ClickReferenceMonument(Map.WarriorVault.Value, WorshipSite.Vault);
                        if (Sim.Vault.HasOrder(SelectedUnit)) throw new InvalidOperationException("A Brave entered the Vault.");
                        ClickReferenceMonument(Map.LightningHead.Value, WorshipSite.Lightning);
                        if (!Sim.LightningHead.HasOrder(SelectedUnit)) throw new InvalidOperationException("The Brave lost his head order.");
                        break;
                    case 2:
                        if (Sim.IsShamanCasting) return;
                        Select(0);
                        if (referenceGuardSpell) RightClickWorld(null, FarShore);
                        else
                        {
                            ClickReferenceMonument(Map.WarriorVault.Value, WorshipSite.Vault);
                            if (!Sim.Vault.HasOrder(SelectedUnit)) throw new InvalidOperationException("The Shaman lost her Vault order.");
                        }
                        Rig.Center(127, 125);
                        Rig.Position(landscape);
                        break;
                    case 3:
                        if (referenceGuardSpell) { RecordGuardShot(); return; }
                        if (referenceConstruction)
                        {
                            if (Sim.Vault.PlanUnlocked) RecordTrainingHut();
                            return;
                        }
                        if (!Sim.Vault.PlanUnlocked || Sim.LightningCharges != 4) return;
                        if (!sawGuardFight || !sawVaultResume || !ShowMiddleIsland || !Sim.LightningHead.Depleted)
                            throw new InvalidOperationException("Middle-island reward states disagree.");
                        ToggleLightning();
                        if (!TargetingLightning) throw new InvalidOperationException("Earned Lightning could not be selected.");
                        Cast(new Vector2(5, 124));
                        if (Targeting || !Sim.IsLightningCasting || Sim.LightningCharges != 4)
                            throw new InvalidOperationException("Earned Lightning did not start its native windup.");
                        spentOnTurn = turn;
                        break;
                    case 4:
                        if (Sim.IsShamanCasting) return;
                        if (Sim.LightningCharges != 3) throw new InvalidOperationException("No debit at Lightning release.");
                        Select(0);
                        RightClickWorld(null, new Vector2Int(3, 2));
                        Select(2);
                        RightClickWorld(null, new Vector2Int(3, 7));
                        break;
                    case 5:
                        if (Sim.Shaman.HasDestination || Sim.LandBridgeCharges == 0) return;
                        if (WrapCell(Sim.Shaman.X) != 3 || WrapCell(Sim.Shaman.Z) != 2)
                            throw new InvalidOperationException("The Shaman could not reach the second channel.");
                        int bridgeCharges = Sim.LandBridgeCharges;
                        ToggleSpell();
                        Cast(new Vector2(3, 7));
                        if (Sim.BridgePhase != SpellPhase.Windup || Sim.LandBridgeCharges != bridgeCharges)
                            throw new InvalidOperationException("Second channel cast failed.");
                        Rig.Center(3, 5);
                        Rig.Position(landscape);
                        break;
                    case 6:
                        var brave = Sim.Braves[1];
                        if (brave.HasDestination || turn - spentOnTurn < 256) return;
                        if (!ReachedDakiniShore || WrapCell(brave.X) != 3 || WrapCell(brave.Z) != 7)
                            throw new InvalidOperationException("The Brave did not reach the Dakini shore.");
                        if (Sim.LightningCharges != 3 || !Sim.Vault.PlanUnlocked || !Sim.LightningHead.Depleted)
                            throw new InvalidOperationException("A completed reward changed after another two cycles.");
                        Debug.Log($"PROGRESSION_REF done {turn}");
                        Application.Quit();
                        referenceProgression = false;
                        return;
                }
                Debug.Log($"PROGRESSION_REF stage {progressionStep} turn {turn}");
                progressionStep++;
            }
            catch (Exception e)
            {
                referenceProgression = false;
                Debug.LogError($"PROGRESSION_REF failed {Sim.TickNumber} {e.Message}");
                Application.Quit(1);
            }
        }

        private void RecordGuardShot()
        {
            var guard = Sim.VaultGuard;
            int turn = Sim.TickNumber;
            switch (guardStep)
            {
                case 0:
                    if (Sim.Shaman.HasDestination || Sim.LightningCharges == 0) return;
                    if (!guard.IsAlive || sawGuardFight) throw new InvalidOperationException("Expected an undisturbed guard.");
                    Vector2 point = Rig.Camera.WorldToScreenPoint(guardView.AimPoint);
                    if (!HitGuard(point)) throw new InvalidOperationException("The guard's visible sprite could not be picked.");
                    Vector2 outside = point;
                    while (outside.x < Screen.width && guardView.HitTest(Rig.Camera, outside, 0f)) outside.x++;
                    if (outside.x >= Screen.width || HitGuard(outside))
                        throw new InvalidOperationException("The guard captured a click outside his drawn rectangle.");
                    Debug.Log($"GUARD_SPELL right edge excludes x={outside.x:F1} at y={Screen.height - outside.y:F1}");
                    referencePointer = point;
                    break;
                case 1:
                    if (turn - guardStepTurn < 16) return;
                    if (!hoveringGuard || Targeting) throw new InvalidOperationException("Missing hostile target under the cursor.");
                    CaptureGuardPointer("guard-attack", turn);
                    break;
                case 2:
                    if (turn - guardStepTurn < 12) return;
                    RightClickWorld(hoveredSite, HoverCell, hoveringGuard);
                    if (Sim.Shaman.AttackTarget != guard) throw new InvalidOperationException("Right-click did not attack the guard.");
                    RightClickWorld(null, FarShore);
                    if (Sim.Shaman.AttackTarget != null) throw new InvalidOperationException("The withdrawal order failed.");
                    ToggleLightning();
                    break;
                case 3:
                    if (turn - guardStepTurn < 16) return;
                    if (!hoveringGuard || !TargetingLightning || CheckSpellTarget(spellAim) != IslandSimulation.CastTarget.Available)
                        throw new InvalidOperationException("The guard could not be targeted from the far shore.");
                    CaptureGuardPointer("guard-target", turn);
                    break;
                case 4:
                    if (turn - guardStepTurn < 12) return;
                    Cast(spellAim);
                    if (!Sim.IsLightningCasting) throw new InvalidOperationException("The cast did not start.");
                    referencePointer = null;
                    break;
                case 5:
                    if (guard.LightningBodyHeight > 0 && !guardRoseFromGround)
                    {
                        guardRoseFromGround = true;
                        SaveGuardFrame("guard-strike");
                    }
                    if (guard.IsAlive || guard.IsDying) return;
                    if (!guardRoseFromGround) throw new InvalidOperationException("No airborne victim after the direct hit.");
                    if (!Sim.Shaman.IsAlive || Sim.LivingBraveCount != 6)
                        throw new InvalidOperationException("The targeted strike hit a distant friendly unit.");
                    ClickReferenceMonument(Map.WarriorVault.Value, WorshipSite.Vault);
                    break;
                case 6:
                    if (!Sim.Vault.PlanUnlocked) return;
                    Debug.Log($"GUARD_SPELL done {turn}");
                    Application.Quit();
                    referenceProgression = false;
                    return;
            }
            Debug.Log($"GUARD_SPELL stage {guardStep} turn {turn}");
            guardStep++;
            guardStepTurn = turn;
        }

        private void CaptureGuardPointer(string name, int turn)
        {
            SaveGuardFrame(name);
            var point = referencePointer.Value;
            Debug.Log($"GUARD_SPELL {name} {Mathf.FloorToInt(point.x)} {Mathf.FloorToInt(Screen.height - point.y)} turn {turn}");
        }

        private static void SaveGuardFrame(string name)
        {
            string folder = Path.GetDirectoryName(Application.consoleLogPath);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        }

        private void ClickReferenceMonument(Vector2Int cell, WorshipSite expected)
        {
            Rig.Center(cell.x, cell.y);
            Rig.Position(landscape);
            Vector2 screen = Rig.Camera.WorldToScreenPoint(WorldPoint(cell.x, cell.y) + Vector3.up * .45f);
            // A vault's mesh and trigger have different origins. Sample nearby screen pixels
            // and demand a visible triangle from the native mesh, with guide markers disabled.
            for (int y = -16; y <= 16; y += 4)
            for (int x = -20; x <= 20; x += 4)
            {
                Vector2 point = screen + new Vector2(x, y);
                Ray ray = Rig.Camera.ScreenPointToRay(point);
                if (!landscape.TryPickWorshipSite(ray, out var hit) || hit != cell) continue;
                if (PickWorshipSite(ray, point) != expected) continue;
                RightClickWorld(expected, hit);
                Debug.Log($"PROGRESSION_REF picked {expected} {point.x:F0} {point.y:F0} turn {Sim.TickNumber}");
                return;
            }
            throw new InvalidOperationException($"No visible mesh hit for {expected} at {cell}.");
        }

        // --reference-crossing runs the marked shore shot through the same cast, simulation,
        // audio and renderer used in play. Emit the same sparse turn trace as the EE probe.
        private void RecordCrossingTick()
        {
            const int castTurn = 48;
            int age = Sim.TickNumber - castTurn;
            if (age < 0 || age > 86) return;
            if (age == 0)
            {
                referenceHeights = new int[11, 16];
                RecordReferenceHeights(-1);
                Debug.Log($"BRIDGE_REF video_time {Time.realtimeSinceStartupAsDouble:F3}");
                Debug.Log($"BRIDGE_REF start {castTurn} 2304 -6400 2304 -3840");
                Cast(FarShore);
            }
            if (age <= 85) RecordReferenceHeights(age);
            if (age == 85) Debug.Log("BRIDGE_REF done");
            if (age == 86) Application.Quit();
        }

        private void RecordReferenceHeights(int age)
        {
            for (int z = 0; z < referenceHeights.GetLength(1); z++)
            {
                StringBuilder row = null;
                for (int x = 0; x < referenceHeights.GetLength(0); x++)
                {
                    int cellX = (NearShore.x - 5 + x + Map.Size) % Map.Size;
                    int cellZ = NearShore.y - 5 + z;
                    int height = Map.GetHeight(cellX, cellZ);
                    if (age >= 0 && referenceHeights[x, z] == height) continue;
                    referenceHeights[x, z] = height;
                    row ??= new StringBuilder($"BRIDGE_REF h {age}");
                    row.Append($" {cellX},{cellZ},{height}");
                }
                if (row != null) Debug.Log(row.ToString());
            }
        }
    }
}
