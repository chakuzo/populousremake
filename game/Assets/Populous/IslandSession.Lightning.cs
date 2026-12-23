using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private IslandSpell armedSpell = IslandSpell.LandBridge;
        internal bool TargetingLightning => Targeting && armedSpell == IslandSpell.Lightning;
        internal bool TargetingBlast => Targeting && armedSpell == IslandSpell.Blast;
        internal float RenderTurnFraction => Table?.Fraction ?? Mathf.Clamp01((float)(accumulated * IslandSimulation.TicksPerSecond));

        internal void ToggleLightning()
        {
            PlacingHut = false;
            ChoosingRallyPoint = false;
            if (Sim.MyShaman.Imprisoned) {Message("Free your Shaman first.");return;}
            if (!Sim.MyShaman.IsAlive) return;
            if (IsNetworkGuest) { Message("The host controls the Shaman."); return; }
            if (TargetingLightning) { Targeting = false; return; }
            if (Sim.LightningCharges == 0)
            {
                var head = Sim.LightningHead;
                if (head?.RewardPending == true)
                    Message("A Lightning charge is on its way.", untilDelivery: head);
                else
                    Message(head == null || head.Depleted ? "No Lightning charges remain on this island." :
                        "Worship the central Stone Head to earn Lightning.");
                return;
            }
            if (Selected != UnitRole.Shaman || SelectionCount != 1) Select(UnitRole.Shaman);
            hud.BuildingsOpen = false;
            armedSpell = IslandSpell.Lightning;
            Targeting = true;
        }

        private void CastLightning(Vector2 aim)
        {
            if (IsNetworkGuest) { Message("The host controls the Shaman."); return; }
            var status = Sim.CheckLightningTarget(aim.x, aim.y);
            if (status != IslandSimulation.CastTarget.Available || !Sim.Orders.CastSpell(3,aim.x,aim.y))
            {
                Message(status == IslandSimulation.CastTarget.OutOfRange ?
                    "Move the Shaman closer to the target." : "Lightning is unavailable.");
                return;
            }
            Targeting = false;
            Signal(aim,OrderFlash.Magic);
            OrderCell = new Vector2Int(WrapCell(aim.x), WrapCell(aim.y));
            OrderTime = Time.unscaledTime;
            Message("Casting Lightning.", forSelection: true);
        }

        private void ShowLightning(LightningStrike strike)
        {
            var effect = new GameObject("Lightning");
            effect.transform.SetParent(island.transform, false);
            effect.AddComponent<LightningView>().Initialize(this, strike);
        }
    }
}
