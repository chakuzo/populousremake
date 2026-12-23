using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal int DrownStart=-1, SoulStart=-1, CollapseHeight;
        internal float DrownX,DrownZ,DrownStepX,DrownStepZ;
        internal bool WaterSoul;
        internal Tribe? DrowningAttacker;
        internal bool CannotCastFromBody => IsAirborne || IsDrowning || Imprisoned;
        internal bool IsDrowning => IsAlive && DrownStart>=0;

        internal int SpiritDraw(int turn)
        {
            if (IsDrowning) return Role==UnitRole.Shaman ? 616 : 416;
            if (IsAlive || SoulStart<0 || turn<SoulStart) return -1;
            int age=turn-SoulStart;
            if (WaterSoul)
                return age<32 ? (Role==UnitRole.Shaman ? 360 : 320) : -1;
            if (age<4) return Role==UnitRole.Shaman ? 680 : 304;
            if (age<132) return Role==UnitRole.Shaman ? 352 : 312;
            return age<167 ? (Role==UnitRole.Shaman ? 360 : 320) : -1;
        }

        internal int SpiritFrame(int turn,float fraction=0)
        {
            if (IsDrowning || SoulStart<0 || turn<SoulStart) return -1;
            int age=turn-SoulStart;
            int releaseFrames=Role==UnitRole.Shaman ? 10 : 5;
            if (WaterSoul || age>=135) return releaseFrames-1;
            // Collapse and the three-turn release both advance on the display clock.
            if (age<4) return (int)((age+fraction)*30/IslandSimulation.TicksPerSecond)%8;
            if (age>=132) return (int)((age-132+fraction)*30/IslandSimulation.TicksPerSecond)%releaseFrames;
            return 0;
        }

        internal float SpiritHeight(int turn,float fraction)
        {
            if (IsDrowning) return IsGhost ? 0 : -16*Math.Min(16,turn-DrownStart+fraction);
            if (SoulStart<0 || turn<SoulStart || IsAlive) return 0;
            if (!WaterSoul && turn<SoulStart+4) return CollapseHeight;
            int riseStart=WaterSoul ? -1 : 134;
            return 40*Math.Max(0,Math.Min(32,turn-SoulStart-riseStart+fraction));
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SimUnit> drowningPeople=new List<SimUnit>();
        private readonly List<SimUnit> pendingSouls=new List<SimUnit>();
        internal event Action<SimUnit> DrowningStarted, SoulDeparted;
        internal event Action<Tribe,float,float> ReincarnationStarted;

        private void StartDrowning(SimUnit unit,Tribe? attacker=null)
        {
            if (!IsFourTribeMatch) { DamagePerson(unit,unit.Life); return; }
            if (!unit.IsAlive || unit.IsDrowning) return;
            ClearCurrentOrder(unit);
            unit.Stop();
            unit.ClearAirMotion();
            ClearBuildingAttack(unit);
            unit.TribalFight?.Leave(unit);
            EndMelee(unit);
            unit.DrownStart=TickNumber;
            unit.DrowningAttacker=attacker;
            unit.DrownX=unit.X;unit.DrownZ=unit.Z;
            float norm=(float)Math.Sqrt(unit.FacingX*unit.FacingX+unit.FacingZ*unit.FacingZ);
            unit.DrownStepX=norm>0 ? unit.FacingX/norm*40/512 : 0;
            unit.DrownStepZ=norm>0 ? unit.FacingZ/norm*40/512 : 0;
            drowningPeople.Add(unit);
            DrowningStarted?.Invoke(unit);
        }

        private int ScheduleSoul(SimUnit unit)
        {
            if (!IsFourTribeMatch || unit.IsGhost) return 468;
            unit.WaterSoul=unit.DrownStart>=0;
            unit.CollapseHeight=0;
            // Electrical bodies continue to move and cry out on landing.
            unit.SoulStart=TickNumber+(unit.LightningDraw>=0 ? ElectrocutionTicks : 1);
            pendingSouls.Add(unit);
            return (unit.SoulStart-TickNumber-1)+(unit.WaterSoul ? 333 : 468);
        }

        // The original keeps a lethally thrown person in the world until the last skid.
        // Its soul, tribal population removal and Shaman's return all use that later turn.
        private void DelayImpactDeparture(SimUnit person,bool settled)
        {
            person.RetireTurn=Math.Max(person.RetireTurn,TickNumber+1);
            if (person.SoulStart<0) return;
            int returnShift=Math.Max(0,TickNumber+1-person.SoulStart);
            person.SoulStart+=returnShift;
            int tribe=(int)person.Tribe;
            populationRemovalTurn[tribe]=Math.Max(populationRemovalTurn[tribe],person.SoulStart+1);
            if (settled && !person.WaterSoul && TerrainSurface.SpellAltitude(world,person.X,person.Z)<=world.WaterHeight)
            {
                // On open water the soul rises immediately. A surface just one altitude
                // unit higher starts the ordinary collapse and prone interval.
                person.WaterSoul=true;
                returnShift-=135;
            }
            if (person.Role!=UnitRole.Shaman) return;
            if (person==Shaman && shamanReturnTurn>TickNumber) shamanReturnTurn+=returnShift;
            else if (tribe>0 && tribalReturn[tribe]>TickNumber) tribalReturn[tribe]+=returnShift;
        }

        private void AdvanceDepartures()
        {
            CheckWater(Shaman);
            foreach (var p in braves) CheckWater(p);
            foreach (var p in enemies) CheckWater(p);
            foreach (var p in wildmen) CheckWater(p.Body);
            void CheckWater(SimUnit p)
            {
                if (!p.IsAlive || p.IsDrowning || p.Boat!=null || p.IsInsideHut || p.IsAirborne || p.AngelCarrier!=null || p.GroundBurnUntil>=TickNumber) return;
                if (p.IsGhost)
                {
                    // At a shore even two zero-altitude points in one cell can have different outcomes.
                    if (TickNumber>p.GhostBornTurn && !TerrainSurface.BoatOnLand(world,p.X,p.Z) && !p.HasWadingShore(world))
                        StartDrowning(p);
                    return;
                }
                // A Matak builder at (78,87) stands on a zero-height corner of a
                // navigable coast cell. Passive drowning starts only in open water.
                int cx=GridRoutes.Nearest(p.X,world.Size),cz=GridRoutes.Nearest(p.Z,world.Size);
                if (GridRoutes.WalkHeight(world,cx,cz)>world.WaterHeight || TerrainSurface.CellMean(world,cx,cz)>world.WaterHeight ||
                    TerrainSurface.SpellAltitude(world,p.X,p.Z)>world.WaterHeight) return;
                // A disembarking passenger is still crossing to the first dry
                // waypoint. Their final inland order may end in a low corner.
                if (p.HasWadingShore(world)) return;
                if (p.GroundShoved)
                    foreach (var body in blastThrows)
                        if (body.Unit==p && body.SlopeFall) return;
                foreach (var spell in groundSpells)
                    if (spell.Model==14 && TickNumber-spell.ImpactTurn>=60 && TickNumber-spell.ImpactTurn<84 &&
                        spell.IsLavaAt(p.X,p.Z,world.Size)) return;
                StartDrowning(p);
            }
            for (int i=drowningPeople.Count-1;i>=0;i--)
            {
                var p=drowningPeople[i];
                if (p.IsDrowning)
                {
                    int age=TickNumber-p.DrownStart;
                    if (p.IsGhost)
                    {
                        if (age==0) continue;
                        DamagePerson(p,p.Life,0,p.DrowningAttacker);
                    }
                    else
                    {
                        p.X=GridRoutes.Wrap(p.DrownX+age*p.DrownStepX,world.Size);
                        p.Z=GridRoutes.Wrap(p.DrownZ+age*p.DrownStepZ,world.Size);
                        if (age<16) continue;
                        DamagePerson(p,p.Life,attacker:p.DrowningAttacker);
                    }
                }
                drowningPeople.RemoveAt(i);
            }
            for (int i=pendingSouls.Count-1;i>=0;i--)
            {
                var p=pendingSouls[i];
                if (TickNumber<p.SoulStart) continue;
                pendingSouls.RemoveAt(i);
                if (!p.IsAlive && p.SoulStart>=0) SoulDeparted?.Invoke(p);
            }
            if (ArmageddonActive) return;
            if (shamanReturnTurn==TickNumber+ReturnLead && LivingBraveCount>0)
                BeginReincarnation(Tribe.Blue);
            for (int i=1;i<tribalReturn.Length;i++)
                if (tribalReturn[i]==TickNumber+ReturnLead &&
                    enemies.Exists(p=>p.Tribe==(Tribe)i && !p.IsGhost && p.IsAlive && p.Role!=UnitRole.Shaman))
                    BeginReincarnation((Tribe)i);
        }
    }
}
