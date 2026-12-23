using System;

namespace PopulousRemake
{
    // An explicit attack on a raider must not reserve a bed, join a training
    // queue or replace a repair crew. Keep it on the ordinary attack command.
    internal enum ReliefStage : byte { None, Approach, Enter, Evict, StormTower }

    public sealed partial class SimUnit
    {
        internal ReliefStage Relief;
        internal bool DrivenOut => InterruptedSettlement is {} site &&
            (Relief==ReliefStage.StormTower ? site.Tribe==Tribe : site.Tribe!=Tribe);
    }

    internal readonly struct ReliefDoor
    {
        internal readonly float InsideX, InsideZ, GateX, GateZ;
        internal readonly int OutX, OutZ;

        internal ReliefDoor(DwellingSite site)
        {
            var hut=site.Construction;
            (OutX,OutZ)=TrainingHut.Facing(hut.DoorOrientation,!site.IsBalloonHut);
            if (SchoolDoorways.Has(site.Model))
            {
                InsideX=hut.ExitX; InsideZ=hut.ExitZ;
                GateX=hut.SchoolOuterX; GateZ=hut.SchoolOuterZ;
                return;
            }
            // At the two workshops the work entrance is still inside the
            // footprint. Finish the push in the adjoining walkable cell.
            bool workshop=site.IsBalloonHut || site.IsBoatyard;
            GateX=workshop ? hut.ApproachX-.25f*OutX : hut.ExitX;
            GateZ=workshop ? hut.ApproachZ-.25f*OutZ : hut.ExitZ;
            var offset=site.IsHouse ? IslandSimulation.DwellingCentres[site.HouseVariant,site.Orientation] : default;
            InsideX=site.X+offset.x/512f;
            InsideZ=site.Z+offset.z/512f;
        }
    }

    public sealed partial class IslandSimulation
    {
        private bool Raiding(SimUnit person,DwellingSite site) =>
            person.BuildingTarget==site.Walls && person.AtBuilding && person.IsAlive &&
            person.Role is UnitRole.Brave or UnitRole.Warrior or UnitRole.Shaman &&
            !person.IsInvisible && !person.IsDrowning && !person.IsAirborne && !person.IsPanicking &&
            !person.GroundShoved && !person.InCombat && !Allied(person.Tribe,site.Tribe);

        // Resolve roof clicks to actual people, so the same order works with
        // shift queues, direct clicks and recorded matches. Split a group over
        // the raiders rather than sending everyone after the first one.
        internal SimUnit RaiderAt(DwellingSite site,int ordinal=0)
        {
            if (!IsFourTribeMatch || site?.Tribe!=Commander || site.Dismantling ||
                site.IsGuardPost || site.Walls?.Destroyed!=false || site.Stage<0) return null;
            int count=0;
            SimUnit outside=null;
            foreach (var enemy in Others)
            {
                if (Raiding(enemy,site))
                {
                    if (count++==ordinal) return enemy;
                }
                else if (enemy.Relief==ReliefStage.Evict && enemy.DoorwayClashTurn>=0 && enemy.InterruptedSettlement==site &&
                    enemy.IsAlive && !enemy.IsInvisible && !Allied(enemy.Tribe,site.Tribe))
                    outside??=enemy;
            }
            return count==0 ? outside : RaiderAt(site,ordinal%count);
        }

        private bool BeginRelief(SimUnit person,SimUnit raider)
        {
            if (!IsFourTribeMatch || person.IsGhost || person.Boat!=null ||
                person.Role is not (UnitRole.Brave or UnitRole.Warrior or UnitRole.Shaman)) return false;
            if (person.Relief!=ReliefStage.None && (person.Relief!=ReliefStage.Evict || person.DoorwayClashTurn>=0) &&
                person.SettlementOpponent==raider && person.AttackTarget==raider)
                return true;

            var site=raider.BuildingTarget?.Settlement;
            if (site==null || site.Tribe!=person.Tribe || site.Walls?.Destroyed!=false || site.Dismantling ||
                site.Stage<0 || site.IsGuardPost || !Raiding(raider,site)) return false;
            ClearCurrentOrder(person);
            person.Stop();
            if (ResumeAfterPanic) person.PanicUntil=0;
            person.AttackTarget=person.SettlementOpponent=raider;
            person.HasAttackOrder=person.OpeningPush=true;
            person.InterruptedSettlement=site;
            person.Relief=ReliefStage.Approach;
            return true;
        }

        private bool ApproachRaidedBuilding(SimUnit guard)
        {
            var site=guard.InterruptedSettlement;
            var raider=guard.SettlementOpponent;
            if (guard.AttackTarget!=raider || !guard.HasAttackOrder || !guard.IsAlive || guard.Tribe!=site.Tribe ||
                site.Dismantling || site.Walls?.Destroyed!=false || !raider.IsAlive || Allied(raider.Tribe,guard.Tribe) ||
                guard.IsAirborne || guard.GroundShoved || guard.IsPanicking || guard.InCombat)
            {
                ClearSettlementInterruption(guard);
                return false;
            }

            var hut=site.Construction;
            var door=new ReliefDoor(site);
            if (!Raiding(raider,site))
            {
                // A second guard should meet the pair outside. If the intruder
                // changes orders, the guard can still pursue him in the open.
                if (raider.DoorwayClashTurn>=0 && raider.InterruptedSettlement==site)
                {
                    if (guard.DoorStep || guard.Relief==ReliefStage.Enter)
                        StepThroughBuilding(guard,door.GateX,door.GateZ);
                    else AtCell(guard,hut.ApproachX,hut.ApproachZ);
                    return true;
                }
                ClearSettlementInterruption(guard);
                return false;
            }
            if (guard.Relief==ReliefStage.Approach)
            {
                if (!ApproachBuildingPoint(guard,hut.ApproachX,hut.ApproachZ,door.GateX,door.GateZ)) return true;
                guard.Stop();
                guard.Relief=ReliefStage.Enter;
            }
            if (!StepThroughBuilding(guard,door.InsideX,door.InsideZ)) return true;
            if (!OrderTribalAttack(raider,guard))
            {
                ClearSettlementInterruption(guard);
                return false;
            }
            guard.Stop();
            raider.Stop();
            raider.InterruptedSettlement=site;
            raider.SettlementOpponent=guard;
            guard.Relief=raider.Relief=ReliefStage.Evict;
            int travel=TravelTurns(raider.X,raider.Z,door.InsideX,door.InsideZ,72);
            guard.DoorwayClashTurn=raider.DoorwayClashTurn=TickNumber+Math.Max(4,travel);
            return true;
        }

        private int TravelTurns(float x,float z,float tx,float tz,int speed) =>
            (int)Math.Ceiling(Math.Sqrt(CellDistance(x,z,tx,tz))*512/speed);

        private bool LeaveRaidedBuilding(SimUnit person,DwellingSite site)
        {
            var door=new ReliefDoor(site);
            int age=TickNumber-person.DoorwayClashTurn;
            bool pushing=!person.DrivenOut;
            person.ClosingWithinCell=false;
            if (age==0 && pushing) site.Walls.Rock(6);
            // The displaced person goes backwards through the door. The
            // other follows six turns later, including on a tower breach.
            if (pushing && age<7) return true;
            float x=door.InsideX,z=door.InsideZ;
            float speed=72;
            if (age>0)
            {
                float beyond=pushing ? 0 : .30f;
                x=door.GateX+door.OutX*beyond;
                z=door.GateZ+door.OutZ*beyond;
                speed=pushing ? 135 : age==1 ? 72 : Math.Min(192,96+16*age);
            }
            float dx=GridRoutes.Delta(person.X,x,world.Size),dz=GridRoutes.Delta(person.Z,z,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance>.001f)
            {
                if (pushing || age<=0)
                {
                    Face(person,x,z);
                    person.ClosingWithinCell=true;
                }
                else Face(person,door.InsideX,door.InsideZ);
                float fraction=Math.Min(1,speed/(512*distance));
                person.X=GridRoutes.Wrap(person.X+dx*fraction,world.Size);
                person.Z=GridRoutes.Wrap(person.Z+dz*fraction,world.Size);
                return true;
            }
            int exit=7+TravelTurns(door.InsideX,door.InsideZ,door.GateX,door.GateZ,135);
            if (age<exit) return true;
            person.DoorwayClashTurn=-1;
            return false;
        }
    }
}
