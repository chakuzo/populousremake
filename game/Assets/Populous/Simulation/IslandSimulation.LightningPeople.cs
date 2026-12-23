using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        public int LightningDraw { get; internal set; } = -1;
        public float LightningBodyHeight { get; internal set; }
    }

    public sealed partial class IslandSimulation
    {
        private const int ElectrocutionTicks = 18;
        private readonly List<ElectrocutedBody> electrocuted = new List<ElectrocutedBody>();
        internal event Action<SimUnit> LightningThrowSoundDue;
        internal event Action<SimUnit> LightningDeathSoundDue;

        private sealed class ElectrocutedBody
        {
            public LightningStrike Strike;
            public BlastThrow Motion;
            public int StartTurn;
            public bool Hostile, Launched, Resting, StruckInTower;
        }

        private (int x, int z) DistanceFromTargetCell(SimUnit unit, float x, float z)
        {
            int size = world.Size;
            int dx = (int)GridRoutes.Delta(GridRoutes.Nearest(x, size), GridRoutes.Nearest(unit.X, size), size);
            int dz = (int)GridRoutes.Delta(GridRoutes.Nearest(z, size), GridRoutes.Nearest(unit.Z, size), size);
            return (Math.Abs(dx), Math.Abs(dz));
        }

        private bool DirectBolt(LightningStrike strike,float x,float z) =>
            CellDistance(strike.TargetX,strike.TargetZ,x,z)<=LightningStrike.DirectRadius*LightningStrike.DirectRadius;

        private void ElectrocuteTargetCell(LightningStrike strike)
        {
            // Shamans on the casting side are immune. Every Brave in the wrapped
            // target cell can still be hit, including the caster's own followers.
            ElectrocuteIfPresent(Shaman,strike);
            foreach (var enemy in enemies) ElectrocuteIfPresent(enemy,strike);
            for (int i = 0; i < ActiveBraveCount; i++) ElectrocuteIfPresent(braves[i], strike);
            foreach (var p in wildmen) ElectrocuteIfPresent(p.Body,strike);
        }

        private void ElectrocuteIfPresent(SimUnit unit, LightningStrike strike)
        {
            if (unit==null || !unit.IsAlive || unit.IsShielded ||
                unit.Role==UnitRole.Shaman && Allied(unit.Tribe,strike.Owner)) return;
            var tower=unit.InGuardTower ? unit.Residence : null;
            if (tower!=null)
            {
                if (IsFourTribeMatch ? !DirectBolt(strike,tower.X,tower.Z) :
                    GridRoutes.Nearest(strike.TargetX,world.Size)!=tower.X ||
                    GridRoutes.Nearest(strike.TargetZ,world.Size)!=tower.Z) return;
            }
            else
            {
                if(unit.IsInsideHut)return;
                // A bolt strikes a point on the ground, including moving targets near
                // the edge of a cell. Keep the smaller friendly-fire footprint.
                if(IsFourTribeMatch && !Allied(unit.Tribe,strike.Owner))
                {
                    if(!DirectBolt(strike,unit.X,unit.Z))return;
                }
                else if(DistanceFromTargetCell(unit,strike.TargetX,strike.TargetZ)!=(0,0))return;
            }
            // Only ordinary followers respond to a side flame. A Shaman on the same
            // tower top is electrocuted but leaves the roof impulse intact.
            if (unit.Role!=UnitRole.Shaman && unit.Role!=UnitRole.Wildman)
                strike.StruckTribes|=1<<(int)unit.Tribe;
            if (unit.CellEntryOrder>=strike.LastStruckOrder)
            {
                strike.LastStruckOrder=unit.CellEntryOrder;
                strike.LastStruckTribe=unit.Tribe;
            }
            var motion=blastThrows.Find(body=>body.Unit==unit);
            if (motion==null)
                motion=new BlastThrow { Unit=unit, Altitude=TerrainSurface.SpellAltitude(world,unit.X,unit.Z)+(int)unit.AirHeight };
            else blastThrows.Remove(motion);
            motion.SlopeFall=false;motion.GroundDrop=false;unit.FallingWithGround=false;
            electrocuted.Add(new ElectrocutedBody
            {
                Motion=motion, Strike=strike, StartTurn=TickNumber, Launched=unit.IsAirborne || unit.GroundShoved,
                StruckInTower=tower!=null,
                Hostile=unit.Role!=UnitRole.Wildman && !Allied(unit.Tribe,strike.Owner)
            });
            unit.LightningDraw = unit.Role == UnitRole.Wildman ? 8 : unit.Role == UnitRole.Shaman ? 424 : 48;
            DamagePerson(unit, unit.Life, ElectrocutionTicks,strike.Owner);
            if (tower!=null)
            {
                var offset=TowerBodyOffsets[OnShores ? 0 : (int)tower.Tribe,tower.Orientation];
                unit.X=GridRoutes.Wrap(tower.X+offset.x/512f,world.Size);
                unit.Z=GridRoutes.Wrap(tower.Z+offset.z/512f,world.Size);
                motion.Altitude=TerrainSurface.SpellAltitude(world,unit.X,unit.Z);
            }
        }

        private static bool InsideBlastWave((int x, int z) cells, int age)
        {
            // On successive turns the expanding map mask has radius 2, 4 and 5.
            // The wider masks omit their diagonal corners.
            int radius = age == 0 ? 2 : age == 1 ? 4 : 5;
            return Math.Max(cells.x, cells.z) <= radius && cells.x + cells.z <= 4 + age * 2;
        }

        private void ApplyLightningBlast(LightningStrike strike, int age)
        {
            StrikeVehicleWave(strike.TargetX,strike.TargetZ,strike.SourceX,strike.SourceZ,age-1);
            void Shock(SimUnit unit)
            {
                if (!unit.IsAlive || unit.IsShielded || unit.IsInsideHut) return;
                bool hostile=!Allied(unit.Tribe,strike.Owner);
                if (!hostile && (age!=3 || unit.Role==UnitRole.Shaman)) return;
                if (!InsideBlastWave(DistanceFromTargetCell(unit,strike.TargetX,strike.TargetZ),age-1)) return;
                // The stock Lightning blast has the same 1280-unit impulse radius,
                // speed 140 and vertical increment 98 as the equivalent Blast wave.
                if (unit.Boat==null && !(strike.ArenaCast && unit.Role==UnitRole.Shaman))
                    PushFromExplosion(strike.TargetX,strike.TargetZ,strike.SourceX,strike.SourceZ,unit,1,strike.Owner,ExplosionSource.Lightning);
                if (hostile) ApplyBlow(unit,50,strike.Owner);
            }
            Shock(Shaman);
            for (int i=0;i<ActiveBraveCount;i++) Shock(braves[i]);
            foreach(var rival in enemies) Shock(rival);
            if (age==3)
                foreach (var p in wildmen) ApplyExplosionWave(strike.TargetX,strike.TargetZ,strike.SourceX,strike.SourceZ,p.Body,2,false,strike.Owner);
        }

        private void AdvanceElectrocutedPeople()
        {
            for (int i = electrocuted.Count - 1; i >= 0; i--)
            {
                var body = electrocuted[i];
                var unit = body.Motion.Unit;
                int age = TickNumber - body.StartTurn;
                if (age >= ElectrocutionTicks)
                {
                    unit.LightningDraw = -1;
                    unit.LightningBodyHeight = 0;
                    unit.ClearAirMotion();
                    electrocuted.RemoveAt(i);
                    continue;
                }
                if (body.StruckInTower)
                {
                    AdvanceTowerElectrocution(body,age);
                    if (age==ElectrocutionTicks-1) LightningDeathSoundDue?.Invoke(unit);
                    continue;
                }
                int launch = body.Hostile ? 2 : 4;
                bool shaman = unit.Role == UnitRole.Shaman;
                bool wild=unit.Role==UnitRole.Wildman;
                bool sliding=body.Motion.Sliding;
                AdvanceElectrocutedMotion(body,age,launch);
                if (wild) unit.LightningDraw=age<launch ? 8 : 248;
                else if (shaman) unit.LightningDraw = age < launch ? 616 : age == launch ? 584 : 488;
                else if (age < launch) unit.LightningDraw=776;
                else if (age==ElectrocutionTicks-1 && body.Resting)
                    unit.LightningDraw=48;
                else unit.LightningDraw=body.Hostile && age>launch && !sliding ? 152 : 296;
                if (age == launch) LightningThrowSoundDue?.Invoke(unit);
                if (age == ElectrocutionTicks - 1) LightningDeathSoundDue?.Invoke(unit);
            }
        }

        // Floor positions recorded for an occupied tower in the four native facings.
        // The figure is drawn on the deck while alive, but its death starts at ground height.
        private static readonly (int x,int z)[,] TowerBodyOffsets={
            {(64,0),(0,0),(-64,0),(0,64)},
            {(108,-104),(-60,-20),(-64,60),(100,84)},
            {(16,-200),(-180,0),(-64,200),(240,64)},
            {(64,0),(0,0),(-64,0),(0,64)}
        };

        private void AdvanceTowerElectrocution(ElectrocutedBody body,int age)
        {
            var motion=body.Motion;
            var person=motion.Unit;
            if (person.Role!=UnitRole.Shaman)
            {
                person.LightningDraw=age==ElectrocutionTicks-1 ? 48 : 776;
                return;
            }
            person.LightningDraw=age==1 ? 616 : age==ElectrocutionTicks-1 ? 488 : 584;
            // The three shock waves build velocity while she is still at the
            // foot of the tower. The first airborne position appears at age eight.
            if (age>=2 && age<=4)
            {
                var strike=body.Strike;
                var offset=ExplosionOffset(person,strike.TargetX,strike.TargetZ,strike.SourceX,strike.SourceZ);
                AddBlastVelocity(motion,offset.dx,offset.dz,offset.distance,2);
            }
            if (age<8) return;
            if (age==8) motion.SpeedY+=32;
            if (age==9) LightningThrowSoundDue?.Invoke(person);
            StepThrowAcrossGround(motion,false);
            int ground=TerrainSurface.SpellAltitude(world,person.X,person.Z);
            StepThrowAltitude(motion,ground,false);
            person.LightningBodyHeight=motion.Altitude-ground;
        }

        private void AdvanceElectrocutedMotion(ElectrocutedBody body,int age,int launch)
        {
            var motion=body.Motion;
            var unit=motion.Unit;
            var strike=body.Strike;
            var cells=DistanceFromTargetCell(unit,strike.TargetX,strike.TargetZ);
            bool wave=age>=launch && age<=4 &&
                InsideBlastWave(cells,age-2);
            if (wave)
            {
                var (dx,dz,distance)=ExplosionOffset(unit,strike.TargetX,strike.TargetZ,strike.SourceX,strike.SourceZ);
                if (distance<1280)
                {
                    int hits=cells==(0,0) ? 2 : 1;
                    body.Resting=false;
                    AddBlastVelocity(motion,dx,dz,distance,hits);
                    if (motion.SpeedY>32) motion.Sliding=false;
                    body.Launched=true;
                }
            }
            if (!body.Launched) return;
            if (body.Resting)
            {
                motion.SpeedX=motion.SpeedZ=motion.DrawStepY=0;
                return;
            }
            bool sliding=motion.Sliding;
            StepThrowAcrossGround(motion,wave);
            int ground=TerrainSurface.SpellAltitude(world,unit.X,unit.Z);
            StepThrowAltitude(motion,ground,wave);
            if (!motion.Sliding) SpinThrownFigure(unit);
            motion.Sliding=motion.Altitude==ground;
            int speedLimit=BaseWalkingSpeed(unit.Role);
            body.Resting=sliding && motion.Sliding && motion.SpeedX*motion.SpeedX+motion.SpeedZ*motion.SpeedZ<=speedLimit*speedLimit;
            unit.LightningBodyHeight=motion.Altitude-ground;
            unit.AirHeight=0;
        }

        private void ClearElectrocutedPeople()
        {
            foreach (var body in electrocuted)
            {
                body.Motion.Unit.LightningDraw = -1;
                body.Motion.Unit.LightningBodyHeight = 0;
                body.Motion.Unit.ClearAirMotion();
            }
            electrocuted.Clear();
        }
    }
}
