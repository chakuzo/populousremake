using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private const float TabY = 198, SpellY = 337, SlotWidth = 49;
        private static readonly IslandSpell[] SpellSlots = {
            IslandSpell.Blast, IslandSpell.Lightning, IslandSpell.LandBridge, IslandSpell.Swarm, IslandSpell.Convert, IslandSpell.Hypnotism
        };
        private const float SpellRowHeight = 58;
        private IslandSpell? pointedSpell;
        private static Rect TabRect(int index) => new Rect(8 + index * 51, TabY, 50, 30);
        private Rect SpellRect(IslandSpell spell)
        {
            int slot = System.Array.IndexOf(SpellSlots, spell);
            return new Rect(9 + slot % 3 * 50, SpellY + slot / 3 * SpellRowHeight, SlotWidth, 56);
        }

        internal Vector2 DiscoveryTarget(WorshipSite site)
        {
            if (site==WorshipSite.Firestorm)
            {
                if (BuildingsOpen) return new Vector2(68,139)*Scale;
                return InfernoRuneRect(1,2).center*Scale;
            }
            Rect target = site == WorshipSite.Vault ? TabRect(0) : BuildingsOpen ? TabRect(1) :
                SpellRect(site == WorshipSite.Lightning ? IslandSpell.Lightning : IslandSpell.LandBridge);
            return target.center * Scale;
        }

        private void DrawPanelStone(Rect rect, int id)
        {
            Texture2D material = game.Art?.PanelTile(id) ?? stone;
            GUI.DrawTextureWithTexCoords(rect, material, new Rect(0, 0, rect.width / 42, rect.height / 42));
        }

        private void Inscription(Rect rect, string text, bool centered = false)
        {
            if (!game.Art.DrawInscription(rect, text, centered))
                Text(rect, text, 13, Paper, true, false, centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
        }

        private void DrawTribeTabs()
        {
            if (!game.HasHutPlan) BuildingsOpen = false;
            Tab(0, 676, BuildingsOpen, game.HasHutPlan, "Buildings");
            Tab(1, 678, !BuildingsOpen && !ShowRoster, true, "Spells");
            Tab(2, 680, ShowRoster, true, "Followers");

            void Tab(int i, int glyph, bool active, bool available, string title)
            {
                Rect tab = TabRect(i);
                DrawButtonFrame(tab, active, available);
                if (available && GUI.Button(tab, new GUIContent("", title), GUIStyle.none))
                {
                    if (i == 2) ShowRoster = true;
                    else
                    {
                        BuildingsOpen = i == 0;
                        game.CancelTargeting();
                    }
                }
                Texture2D icon = game.Art.PanelTile(glyph + (active ? 1 : 0));
                if (icon == null) Text(tab, title, 10, Ink, true, false, TextAnchor.MiddleCenter);
                else
                {
                    Color old = GUI.color;
                    if (!available) GUI.color = new Color(1, 1, 1, .44f);
                    GUI.DrawTexture(new Rect(tab.center.x - 15, tab.center.y - 10, 30, 20), icon, ScaleMode.ScaleToFit);
                    GUI.color = old;
                }
            }
        }

        private void DrawSpellRack(bool showLightning)
        {
            pointedSpell = null;
            bool skirmish = game.Sim.IsSkirmish;
            DrawPanelStone(new Rect(6, SpellY - 3, 156, skirmish ? 62 + SpellRowHeight : 62), 700);
            int slots = skirmish ? 4 : 3;
            for (int i = 0; i < slots; i++)
            {
                IslandSpell spell = SpellSlots[i];
                Rect rect = SpellRect(spell);
                if (spell == IslandSpell.Blast && !game.Sim.IsSkirmish || spell == IslandSpell.Lightning && !showLightning)
                {
                    DrawPanelStone(rect, 706);
                    continue;
                }
                int shots = Charges(spell);
                bool ready = shots > 0 && game.Sim.MyShaman.IsAlive && !game.Sim.SkirmishEnded && !game.IsNetworkGuest;
                bool armed = game.Targeting && game.ArmedSpell == spell;
                if (game.Sim.IsFourTribeMatch && Event.current.type == EventType.MouseDown &&
                    Event.current.button == 1 && rect.Contains(Event.current.mousePosition))
                {
                    game.Sim.Orders.SetSpellCharging((int)spell, !game.Sim.IsChargingSpell((int)spell));
                    Event.current.Use();
                }
                if (PanelButton(rect, armed, ready))
                {
                    if (spell != IslandSpell.Lightning && spell != IslandSpell.LandBridge) game.ToggleSkirmishSpell(spell);
                    else if (spell == IslandSpell.Lightning) game.ToggleLightning();
                    else game.ToggleSpell();
                }
                if (rect.Contains(Event.current.mousePosition)) pointedSpell = spell;
                var icon = game.Art.GetSpellIcon(spell, ready, armed);
                if (icon != null)
                    GUI.DrawTexture(new Rect(rect.center.x - 18, rect.y + 12, 36, 32), icon, ScaleMode.ScaleToFit);
                else Text(rect, SpellName(spell), 11, Ink, true, true, TextAnchor.MiddleCenter);
                for (int pip = 0; pip < ShotLimit(spell); pip++)
                {
                    var mark = new Rect(rect.center.x - ShotLimit(spell)*3.5f + pip*7, rect.y + 6, 5, 6);
                    Fill(mark, Ink);
                    var inside = Inset(mark, 1);
                    var charged = new Color32(67, 89, 188, 255);
                    Fill(inside, pip < shots ? charged : Gold);
                    if (game.Sim.IsFourTribeMatch && pip == shots)
                    {
                        float portion = inside.height * game.Sim.SpellRecharge((int)spell);
                        if (portion > 0) Fill(new Rect(inside.x, inside.yMax - portion, inside.width, portion), charged);
                    }
                }
                Text(new Rect(rect.x + 3, rect.yMax - 15, rect.width - 6, 13),
                    SpellKey(spell), 10, Ink, true, false, TextAnchor.MiddleCenter);
            }
        }

        private int Charges(IslandSpell spell) => game.Sim.SpellShots((int)spell);
        private int ShotLimit(IslandSpell spell) => game.Sim.IsFourTribeMatch ? game.Sim.SpellCapacity((int)spell) : StoneHead.MaximumCharges;
        private static string SpellName(IslandSpell spell) => spell switch {
            IslandSpell.LandBridge => "Land Bridge", IslandSpell.MagicalShield => "Magical Shield", IslandSpell.GhostArmy => "Ghost Army",
            IslandSpell.AngelOfDeath => "Angel of Death", _ => spell.ToString()
        };
        private static string SpellKey(IslandSpell spell) => spell switch
        {
            IslandSpell.Blast => "J", IslandSpell.Lightning => "I", IslandSpell.Swarm => "K", IslandSpell.Convert => "C", IslandSpell.Hypnotism => "Y", IslandSpell.Flatten => "N", IslandSpell.Invisibility => "U", IslandSpell.MagicalShield => "M", _ => "L"
        };
    }
}
