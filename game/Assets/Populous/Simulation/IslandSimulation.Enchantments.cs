using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        public bool IsInvisible { get; internal set; }
        public bool IsShielded { get; internal set; }
        internal int InvisibilityEnds, ShieldEnds;
        // Presentation timestamps. Also reconstructed by a saved journal.
        internal int RevealedTurn=-100, ReflectedTurn=-100, SpellContactTurn=-100, SpellContactModel;
        internal float ReflectedX, ReflectedZ;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SimUnit> enchanted = new List<SimUnit>();
        private int enchantmentSerial;
        internal event Action<SimUnit> InvisibilityEnded;

        private void ApplyEnchantment(SimUnit unit, int model)
        {
            if (!enchanted.Contains(unit)) enchanted.Add(unit);
            unit.SpellContactTurn=TickNumber;
            unit.SpellContactModel=model;
            // Native individual counters begin at 180 and drop once per eight turns.
            int ends = TickNumber + 1439 - (enchantmentSerial++ & 7);
            if (model==20)
            {
                unit.IsBloodlusted=true;
                unit.BloodlustEnds=ends;
            }
            else if (model == 6)
            {
                unit.IsInvisible = true;
                unit.InvisibilityEnds = ends;
            }
            else
            {
                unit.IsShielded = true;
                unit.ShieldEnds = ends;
            }
        }

        private bool TryShieldDeflection(Tribe caster,float x,float z,out (float dx,float dz) direction)
        {
            int cx=GridRoutes.Nearest(x,world.Size),cz=GridRoutes.Nearest(z,world.Size);
            foreach (var person in enchanted)
            {
                if (!person.IsShielded || !person.IsAlive || Allied(person.Tribe,caster) || (person.IsInsideHut && !person.InGuardTower) ||
                    GridRoutes.Nearest(person.X,world.Size)!=cx || GridRoutes.Nearest(person.Z,world.Size)!=cz) continue;
                var raw=LandBridgeFlight.OffsetAtAngle(combatRandom.Next(2048),4096);
                direction=(raw.x/512f,raw.z/512f);
                person.ReflectedTurn=TickNumber;
                person.ReflectedX=direction.dx;
                person.ReflectedZ=direction.dz;
                return true;
            }
            direction=default;
            return false;
        }

        private void RevealFollower(SimUnit unit)
        {
            if (!unit.IsInvisible) return;
            unit.IsInvisible = false;
            unit.RevealedTurn=TickNumber;
            InvisibilityEnded?.Invoke(unit);
        }

        private void AdvanceEnchantmentTimers()
        {
            for (int i=enchanted.Count-1; i>=0; i--)
            {
                var unit = enchanted[i];
                if (!unit.IsAlive)
                {
                    unit.IsInvisible = unit.IsShielded = unit.IsBloodlusted = false;
                }
                else
                {
                    if (unit.IsInvisible && TickNumber >= unit.InvisibilityEnds) RevealFollower(unit);
                    if (unit.IsShielded && TickNumber >= unit.ShieldEnds) unit.IsShielded = false;
                    if (unit.IsBloodlusted && TickNumber >= unit.BloodlustEnds) unit.IsBloodlusted=false;
                }
                if (!unit.IsInvisible && !unit.IsShielded && !unit.IsBloodlusted) enchanted.RemoveAt(i);
            }
        }
    }
}
