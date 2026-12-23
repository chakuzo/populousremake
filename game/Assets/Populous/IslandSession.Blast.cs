using UnityEngine;

namespace PopulousRemake
{
    internal enum IslandSpell { Blast = 2, Lightning = 3, Whirlwind = 4, Swarm = 5, Invisibility = 6, Hypnotism = 7, Firestorm = 8, GhostArmy = 9, Erosion = 10, Swamp = 11, LandBridge = 12, AngelOfDeath = 13, Earthquake = 14, Flatten = 15, Volcano = 16, Convert = 17, Armageddon = 18, MagicalShield = 19, Bloodlust = 20, Teleport = 21 }

    public sealed partial class IslandSession
    {
        internal IslandSpell ArmedSpell => armedSpell;
        internal bool AutoCastSpells => PlayerPrefs.GetInt("AutoCastSpells",1)!=0;

        internal void ToggleAutoCastSpells()
        {
            PlayerPrefs.SetInt("AutoCastSpells",AutoCastSpells ? 0 : 1);
            PlayerPrefs.Save();
        }

        internal void ToggleSkirmishSpell(IslandSpell spell)
        {
            if (Sim.MyShaman.Imprisoned) {Message("Free your Shaman first.");return;}
            if (!Sim.IsSkirmish || Sim.SkirmishEnded || !Sim.MyShaman.IsAlive || IsNetworkGuest) return;
            PlacingHut = ChoosingRallyPoint = false;
            if (Targeting && armedSpell == spell) { Targeting = false; return; }
            int charges = Sim.SpellShots((int)spell);
            if (charges == 0) { Message($"No {IslandHud.SpellTitle((int)spell)} charges remain."); return; }
            if (Selected != UnitRole.Shaman || SelectionCount != 1) Select(UnitRole.Shaman);
            hud.BuildingsOpen = false;
            armedSpell = spell;
            Targeting = true;
        }

        private void CastSkirmishSpell(Vector2 aim)
        {
            if (CheckSpellTarget(aim) == IslandSimulation.CastTarget.OutOfRange)
            {
                Message("Move the Shaman closer to the target.");
                return;
            }
            bool cast = Sim.Orders.CastSpell((int)armedSpell,aim.x,aim.y);
            if (!cast) { Message($"{IslandHud.SpellTitle((int)armedSpell)} is unavailable."); return; }
            Targeting = false;
            Signal(aim,OrderFlash.Magic);
            OrderCell = new Vector2Int(WrapCell(aim.x), WrapCell(aim.y));
            OrderTime = Time.unscaledTime;
            Message($"Casting {IslandHud.SpellTitle((int)armedSpell)}.", forSelection: true);
        }

        internal bool SpellAudible(Tribe owner, float x, float z)
        {
            if (owner == Sim.Viewer) return true;
            var point = Rig.Camera.WorldToViewportPoint(WorldPoint(x, z));
            return point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
        }

        private void ShowBlast(BlastShot shot)
        {
            var effect = new GameObject("Blast");
            effect.transform.SetParent(island.transform, false);
            effect.AddComponent<BlastView>().Initialize(this, shot);
        }

        private void ShowSwarm(SwarmCast cast)
        {
            var effect = new GameObject("Swarm");
            effect.transform.SetParent(island.transform, false);
            effect.AddComponent<SwarmView>().Initialize(this, cast);
        }

        internal bool SeesBlastOrigin(Vector3 origin)
        {
            var camera = Rig.Camera.transform;
            var sight = origin - camera.position;
            if (Vector3.Dot(sight, camera.forward) <= 0) return false;
            var ray = new Ray(camera.position, sight.normalized);
            return !landscape.TryPick(ray, out var ground) ||
                Vector3.Distance(camera.position, ground) >= sight.magnitude - .15f;
        }

        internal void LightBlast(BlastShot shot, float x, float z, float strength) =>
            landscape.LightBlast(shot, x, z, strength);
    }
}
