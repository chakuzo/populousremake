using System;

namespace PopulousRemake
{
    internal sealed class AngelHunt
    {
        internal enum Phase { Rise, Search, Approach, Circle, Dive, Lift, Recover, Duel }
        internal Phase Current;
        internal int Since,Direction,Speed;
        internal float LiftAltitude,DiveAltitude;
        internal bool RoofPickup;

        internal void Begin(Phase phase,int turn)
        {
            Current=phase;
            Since=turn;
        }
    }

    public sealed partial class IslandSimulation
    {
        private bool AngelCanHunt(SummonedAngel angel,SimUnit person) =>
            person!=null && person.IsAlive && !Allied(person.Tribe,angel.Tribe) && !person.IsInvisible &&
            !person.IsDisguised && !person.IsDrowning && !person.Imprisoned && person.Boat==null &&
            !person.IsAirborne && person.Whirlwind==null && person.AngelCarrier==null;

        private SimUnit NearestAngelVictim(SummonedAngel angel)
        {
            SimUnit closest=null;
            float best=float.MaxValue;
            void Consider(SimUnit person)
            {
                if (!AngelCanHunt(angel,person)) return;
                float distance=CellDistance(angel.X,angel.Z,person.X,person.Z);
                // Prefer prey in the open at equal range, but never ignore a
                // village just because its remaining defenders are indoors.
                if (person.IsInsideHut) distance+=1.5f;
                if (distance<best) { closest=person; best=distance; }
            }
            Consider(Shaman);
            foreach (var person in braves) Consider(person);
            foreach (var person in enemies) Consider(person);
            return closest;
        }

        private void AdvanceAngelHunt(SummonedAngel angel,int age)
        {
            var h=angel.Hunt;
            if (age<20)
            {
                if (age==9) angel.Fire.Ignite(TickNumber);
                FlyAngelAtAngle(angel,angel.Facing,Math.Min(55,age*4),0);
                angel.Altitude=Below(angel)+790*EaseFlight(age/19f);
                return;
            }
            if (h.Current==AngelHunt.Phase.Rise) h.Begin(AngelHunt.Phase.Search,TickNumber);
            if (h.Current==AngelHunt.Phase.Lift)
            {
                if (angel.Target?.IsAlive==true && angel.Target.AngelCarrier==angel)
                {
                    LiftAngelVictim(angel);
                    return;
                }
                ReleaseAngelVictim(angel,false);
                h.Begin(AngelHunt.Phase.Recover,TickNumber);
            }
            if (h.Current==AngelHunt.Phase.Recover && TickNumber-h.Since<10)
            {
                FlyAngelAtAngle(angel,angel.Facing,60,0);
                RaiseFlight(angel,Below(angel)+805);
                return;
            }
            if (FightInSky(angel)) return;
            if (h.Current is AngelHunt.Phase.Duel or AngelHunt.Phase.Recover)
                h.Begin(AngelHunt.Phase.Search,TickNumber);

            // A volley redirects the next pass. Finish a committed dive
            // instead of flickering between members of a firing line.
            if (h.Current!=AngelHunt.Phase.Dive && AngelCanHunt(angel,angel.LastGunner) &&
                angel.LastGunner!=angel.Target)
            {
                angel.Target=angel.LastGunner;
                h.Begin(AngelHunt.Phase.Approach,TickNumber);
            }
            if (!AngelCanHunt(angel,angel.Target))
            {
                angel.Target=NearestAngelVictim(angel);
                if (angel.Target==null)
                {
                    h.Current=AngelHunt.Phase.Search;
                    FlyAngelAtAngle(angel,angel.Facing+20,72,28);
                    RaiseFlight(angel,Below(angel)+715);
                    return;
                }
                h.Begin(AngelHunt.Phase.Approach,TickNumber);
            }
            var target=angel.Target;
            float distance=(float)Math.Sqrt(CellDistance(angel.X,angel.Z,target.X,target.Z));
            int toward=Bearing(angel,target.X,target.Z);
            if (h.Current==AngelHunt.Phase.Approach)
            {
                if (distance>4f)
                {
                    h.Speed=Math.Min(194,h.Speed+15);
                    int route=TurnAngelTowards(angel.TravelAngle,toward,91);
                    FlyAngelAtAngle(angel,route,h.Speed,95);
                    RaiseFlight(angel,Below(angel)+815);
                    return;
                }
                h.Direction=(angel.Id&1)==0 ? 1 : -1;
                h.Begin(AngelHunt.Phase.Circle,TickNumber);
            }
            if (h.Current==AngelHunt.Phase.Circle)
            {
                // Widen a point-blank cast into a banking pass. The body
                // rotates into the dive before either claw reaches its prey.
                int arc=Math.Clamp((int)(512+(2.85f-distance)*156),220,880);
                int elapsed=TickNumber-h.Since;
                FlyAngelAtAngle(angel,toward+h.Direction*arc,105,65);
                angel.Facing=TurnAngelTowards(angel.Facing,toward,elapsed>8 ? 132 : 28);
                RaiseFlight(angel,Below(angel)+735);
                if (elapsed>=14 && distance<4.5f || elapsed>=29)
                {
                    h.DiveAltitude=angel.Altitude;
                    h.Begin(AngelHunt.Phase.Dive,TickNumber);
                }
                return;
            }
            int dive=TickNumber-h.Since;
            float floor=TerrainSurface.SpellAltitude(world,target.X,target.Z);
            float low=floor+(target.IsInsideHut ? (target.InGuardTower ? 430 : 260) : 128);
            int stride=Math.Clamp((int)((distance-.84f)*512/Math.Max(1,10-dive)),0,222);
            FlyAngelAtAngle(angel,toward,stride,160);
            angel.Altitude=Math.Max(Below(angel)+106,h.DiveAltitude+(low-h.DiveAltitude)*EaseFlight(dive/10f));
            if (dive>=10 && distance<=1.16f)
            {
                TakeAngelVictim(angel);
                return;
            }
            if (dive>32) h.Begin(AngelHunt.Phase.Approach,TickNumber);
        }

        private void LiftAngelVictim(SummonedAngel angel)
        {
            var h=angel.Hunt;
            int held=TickNumber-angel.CapturedAt;
            int bend=held<14 ? h.Direction*16 : 0;
            FlyAngelAtAngle(angel,angel.Facing+bend,Math.Min(87,21+held*5),40);
            float climb=EaseFlight(held/19f);
            angel.Altitude=Math.Max(Below(angel)+134,h.LiftAltitude+climb*755);
            CarryInJaws(angel,held);
            if (held==19) angel.Fire.Ignite(TickNumber,angel.Target);
            if (held<22) return;
            if (angel.LastGunner==angel.Target) angel.LastGunner=null;
            ReleaseAngelVictim(angel,true);
            angel.Kills++;
            h.Begin(AngelHunt.Phase.Recover,TickNumber);
        }

        private bool FightInSky(SummonedAngel dragon)
        {
            var h=dragon.Hunt;
            if (dragon.Rival==null)
            {
                float best=float.MaxValue;
                foreach (var candidate in angels)
                {
                    if (!candidate.Alive || Allied(candidate.Tribe,dragon.Tribe) || candidate.Rival!=null ||
                        TickNumber-candidate.Born<20 || candidate.CapturedAt>=0) continue;
                    float d=CellDistance(dragon.X,dragon.Z,candidate.X,candidate.Z);
                    if (d<best) { dragon.Rival=candidate; best=d; }
                }
                if (dragon.Rival==null) return false;
                dragon.Rival.Rival=dragon;
            }
            var rival=dragon.Rival;
            if (h.Current!=AngelHunt.Phase.Duel)
            {
                h.Begin(AngelHunt.Phase.Duel,TickNumber);
                dragon.Target=null;
            }
            float distance=(float)Math.Sqrt(CellDistance(dragon.X,dragon.Z,rival.X,rival.Z));
            int heading=Bearing(dragon,rival.X,rival.Z);
            int since=TickNumber-dragon.BiteTurn;
            int sidestep=distance>4 ? 0 : distance<2.2f || since<9 ? 624 : 248;
            // A shared orbit followed by a closing lunge, with real damage
            // only inside jaw range. Friends never enter a duel.
            FlyAngelAtAngle(dragon,heading+sidestep,distance>4 ? 173 : 90,0);
            dragon.Facing=TurnAngelTowards(dragon.Facing,heading,101);
            RaiseFlight(dragon,Math.Max(Below(dragon),Below(rival))+795+(since<7 ? 100 : 0));
            if (distance<=2.82f && since>=23 && Math.Abs(dragon.Altitude-rival.Altitude)<240)
            {
                dragon.BiteTurn=TickNumber;
                dragon.Fire.Ignite(TickNumber);
                DamageAngel(rival,spiritRandom.Next(1225,1601));
            }
            return true;
        }
    }
}
