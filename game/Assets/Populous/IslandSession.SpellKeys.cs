using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private SpellKeys spellKeys;
        internal SpellKeys Shortcuts=>spellKeys??=SpellKeys.Load();
        private IslandSimulation holdingOn;
        private Key heldSpellKey;
        private IslandSpell heldSpell;
        internal bool HoldingSpell=>heldSpellKey!=Key.None && holdingOn==Sim && Targeting && heldSpell==armedSpell;

        private bool SpellOnIsland(int id)
        {
            if(Sim.IsFourTribeMatch)return Sim.SpellCapacity(id)>0 && (!VillageOpening || !ShoreRules.BonusOnly(id));
            if(id==12)return true;
            if(id==3)return Sim.LightningHead!=null || Sim.IsSkirmish;
            return (id==2 || id==5) && Sim.IsSkirmish;
        }

        private void ReadSpellShortcut(Keyboard keys)
        {
            if(!Application.isFocused)return;
            int id=Shortcuts.Pressed(keys,out Key key);
            if(id<2 || !SpellOnIsland(id))return;
            if(HoldingSpell)Targeting=false;
            heldSpellKey=Key.None;
            holdingOn=null;
            var spell=(IslandSpell)id;
            ChooseSpell(spell);
            if(!Shortcuts.OnRelease || !Targeting || armedSpell!=spell)return;
            heldSpell=spell;
            heldSpellKey=key;
            holdingOn=Sim;
        }

        // Sample the release after the current hover has been resolved. In
        // particular do not cast at a stale ground point when a pointer
        // has crossed onto the HUD, left the window or opened a menu.
        private void ReleaseSpell(Keyboard keys,Mouse mouse,bool gameplay,bool overWorld,bool click)
        {
            if(heldSpellKey==Key.None)return;
            if(!HoldingSpell || click)
            {
                heldSpellKey=Key.None;
                holdingOn=null;
                return;
            }
            bool active=gameplay && keys!=null && mouse!=null && Application.isFocused &&
                !CameraOwnsPointer && !mouse.middleButton.isPressed && !Sim.SkirmishEnded &&
                Sim.MyShaman.IsAlive && !Sim.MyShaman.Imprisoned && !hud.DialogOpen && !hud.WorldView &&
                !mouse.rightButton.wasPressedThisFrame;
            if(active && keys[heldSpellKey].isPressed)return;
            bool cast=active && overWorld && HoverCell.HasValue && keys[heldSpellKey].wasReleasedThisFrame;
            heldSpellKey=Key.None;
            holdingOn=null;
            // With automatic casting disabled, a successful approach
            // switches to click confirmation just like a normal spell.
            if(cast && TrySpellApproach(spellAim))return;
            if(cast)CastHere(spellAim);
            // Never leave an old held action armed over an unrelated order.
            Targeting=false;
        }
    }
}
