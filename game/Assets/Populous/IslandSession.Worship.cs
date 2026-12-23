using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private WorshipSite? hoveredSite, pointedHeadSurface;
        internal WorshipSite? PointedStoneHead => hoveredFollower.HasValue || hoveringGuard ? null : pointedHeadSurface;
        private WorshipEffects worshipEffects;
        internal Vector3 StoneHeadScreenTip(WorshipSite site) => Rig.Camera.WorldToScreenPoint(landscape.HeadTip(site));
        internal bool NeedsFirstCharge => Sim.Head != null && !Sim.HasCastLandBridge && Sim.LandBridgeCharges == 0;
        internal bool ShowMiddleIsland => Sim.Vault != null && (Crossed || ReachedDakiniShore ||
            farIsland[WrapCell(Sim.MyShaman.Z) * Map.Size + WrapCell(Sim.MyShaman.X)]);
        internal bool ShowSecondChannel => ShowMiddleIsland && Sim.Vault.PlanUnlocked && !ReachedDakiniShore;

        internal void ToggleWorshippers(List<SimUnit> congregation,SimUnit clicked,bool all)
        {
            if (!clicked.IsAlive || !CanControl(clicked.Role)) return;
            bool remove=selectedIndices.Exists(index=>UnitAt(index)==clicked);
            int changed=-1;
            for (int index=0;index<=Sim.MyPeopleCount;index++)
            {
                var person=UnitAt(index);
                if ((!all && person!=clicked) || !congregation.Contains(person) || !person.IsAlive ||
                    !CanControl(person.Role) || IsSelected(index)!=remove) continue;
                if (changed<0) { RememberSelection(); changed=index; }
                if (remove) selectedIndices.Remove(index);
                else selectedIndices.Add(index);
            }
            if (changed<0) return;
            if (SelectionCount>0) selectedIndex=selectedIndices[0];
            inspectedBoat=null;
            SelectedBoat=null;
            inspectedHut=null;
            CloseSettlementInspection();
            OrderCell=null;
            if (noticeForSelection) Notice=null;
            StopCameraFollow();
            CancelTargeting();
            UpdateFollowerSelection();
            if (!remove) followers[changed].PlaySelectionVoice();
        }

        private void OpenWorship()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (referenceCrossing || Array.IndexOf(args, "--practice") >= 0 || requestedRole != LanRole.Solo) return;
            if (!readNetworkArgs && (Array.IndexOf(args, "--host") >= 0 || Array.IndexOf(args, "--join") >= 0)) return;
            var head = Map.LandBridgeHead.Value;
            Sim.StartWorship(head.x, head.y);
            if (Map.LightningHead is Vector2Int lightning && Map.WarriorVault is Vector2Int vault)
            {
                var stone = Map.GetWorshipTrigger(lightning);
                var library = Map.GetWorshipTrigger(vault);
                Sim.StartCentralWorship(lightning.x, lightning.y, vault.x, vault.y,
                    stone.PrayerTime, stone.Occurrences, library.PrayerTime, stone.RequiredWorshippers);
                Sim.StartTrainingHuts(Map.Trees, Map.HutPlacement);
                if (Map.VaultGuardSpawn is Vector2Int guard)
                {
                    int seed = IsReferenceRun ? 4752 : Environment.TickCount;
                    Sim.StartVaultGuard(guard.x, guard.y, seed, Map.ShamanSpawn.x, Map.ShamanSpawn.y);
                    Sim.ShamanReincarnated += () => Message("The Shaman has returned to her reincarnation site.");
                    Debug.Log($"World 1 Vault guard at {guard}, combat seed {seed}.");
                }
            }
        }

        private WorshipSite? SiteAt(Vector2Int? cell)
        {
            if (!cell.HasValue) return null;
            if(cell==Map.AngelHead && Sim.AngelHead?.Depleted==false)return WorshipSite.Angel;
            if(cell==Map.VolcanoHead && Sim.VolcanoHead?.Depleted==false)return WorshipSite.Volcano;
            if (cell==Map.FirestormHead && Sim.FirestormHead?.Depleted==false) return WorshipSite.Firestorm;
            if (Sim.Head==null) return null;
            if (cell == Map.LandBridgeHead) return WorshipSite.LandBridge;
            if (cell == Map.LightningHead && Sim.LightningHead?.Depleted == false) return WorshipSite.Lightning;
            if (cell == Map.WarriorVault && Sim.Vault?.PlanUnlocked == false) return WorshipSite.Vault;
            return null;
        }

        private WorshipSite? PickWorshipSite(Ray ray, Vector2 pointer, float? groundDistance = null)
        {
            if (hud.TryPointAtObjective(pointer, out var marked)) return SiteAt(marked);
            if (landscape.TryPickWorshipSite(ray, out var hit, groundDistance))
            {
                var site = SiteAt(hit);
                if (site != WorshipSite.Vault) pointedHeadSurface = site;
                return site;
            }
            return SiteAt(HoverCell);
        }

        private void Worship(WorshipSite site)
        {
            if (SelectionCount == 0) return;
            if (site == WorshipSite.Vault && !IsSelected(0))
            { Message("Only the Shaman can learn at the Vault."); return; }
            var destination=Map.MonumentCell(site);
            if(!destination.HasValue)return;
            int ordered = 0;
            foreach (int i in selectedIndices)
            {
                var unit = UnitAt(i);
                if (Sim.StoneAt(site)?.HasOrder(unit)==true ||
                    site == WorshipSite.Vault && Sim.Vault.HasOrder(unit)) continue;
                if (!Sim.Orders.OrderWorship(unit, site)) continue;
                if (ordered == 0 && !IsPraying(unit)) followers[i].AcknowledgeMove(destination.Value);
                ordered++;
            }
            if (ordered == 0) return;
            OrderCell = null;
            Signal(destination.Value,OrderFlash.Magic);
            Message(site == WorshipSite.Vault ? "Worship at the Vault of Knowledge." : "Worship at the Stone Head.",
                    forSelection: true);
        }

        private bool HasWorshipOrder(SimUnit unit) => Sim.HasWorshipOrder(unit);

        private bool IsPraying(SimUnit unit) => Sim.AngelHead?.IsPraying(unit)==true ||
            Sim.VolcanoHead?.IsPraying(unit)==true || Sim.FirestormHead?.IsPraying(unit)==true || Sim.Head?.IsPraying(unit) == true ||
            Sim.LightningHead?.IsPraying(unit) == true || Sim.Vault?.IsPraying(unit) == true;
    }
}
