using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal DwellingSite InterruptedSettlement;
        internal SimUnit SettlementOpponent;
        internal int FirstRoofStrike=-1,DoorwayClashTurn=-1;
        internal int HouseAlarmTurn=-1;
        internal (int x,int z) HouseAlarmCell;
    }

    public sealed partial class IslandSimulation
    {
        private static void ClearSettlementInterruption(SimUnit person)
        {
            if (person.HouseAlarmTurn>=0 || person.Relief!=ReliefStage.None) person.DoorStep=false;
            person.Relief=ReliefStage.None;
            person.HouseAlarmTurn=-1;
            person.InterruptedSettlement=null;
            person.SettlementOpponent=null;
            person.DoorwayClashTurn=-1;
        }

        private void WatchHouseApproach(DwellingSite site)
        {
            // A sheltered resident scans from his actual map cell, including the
            // variant-specific indoor position. Each person has a four-turn phase.
            for (int i=site.Occupants.Count-1;i>=0;i--)
            {
                var resident=site.Occupants[i];
                if (!resident.Sheltered || !resident.IsAlive || resident.IsGhost ||
                    (TickNumber&3)!=resident.MarchLookPhase || SkirmishEnded) continue;
                SimUnit intruder=null;
                if (resident.Role==UnitRole.Firewarrior)
                {
                    if (TickNumber<resident.NextFireTurn || !TryAutomaticVolley(resident,null)) continue;
                }
                else
                {
                    int radius=resident.Role switch {
                        UnitRole.Brave or UnitRole.Warrior=>2, UnitRole.Preacher=>1, _=>0
                    };
                    if (radius==0) continue;
                    intruder=SentryTarget(resident,radius,houseWatch:site);
                    if (intruder==null) continue;
                }
                resident.Sheltered=false;
                ClearCurrentOrder(resident);
                resident.Stop();
                resident.InterruptedSettlement=site;
                resident.SettlementOpponent=intruder;
                resident.HouseAlarmTurn=TickNumber;
                resident.HouseAlarmCell=(PersonCell(resident.X),PersonCell(resident.Z));
                if (resident.Role==UnitRole.Preacher && Preachable(intruder))
                {
                    // Native command 32 opens the book at the indoor position.
                    StartSermon(resident);
                }
            }
        }

        private bool AdvanceHouseAlarm(SimUnit person,DwellingSite site,SimUnit intruder)
        {
            if (person.ListeningTo!=null || person.InCombat || person.IsAirborne || person.GroundShoved ||
                person.IsPanicking || person.IsDrowning) return true;
            if (person.Role==UnitRole.Firewarrior)
            {
                // An indoor volley uses five turns of draw 56. The shooter
                // then takes the enter-house order and settles between volleys.
                if (TickNumber-person.HouseAlarmTurn<5) return true;
                ClearCurrentOrder(person);
                if (OrderEnterDwelling(person,site))
                {
                    Work(person,HutWorkAction.EnterHome,2);
                    person.DoorStep=true;
                }
                return true;
            }
            if (person.SermonStart>=0 && HasSermonAudience(person)) return true;
            // Command 21 retains the original indoor cell while the resident
            // crosses his doorway and goes around the house.
            int radius=person.Role==UnitRole.Preacher ? 1 : 2;
            if (!intruder.IsAlive || intruder.IsInvisible || intruder.IsDisguised || Allied(intruder.Tribe,person.Tribe) ||
                intruder.IsInsideHut || !InSightSquare(person,intruder,radius) &&
                !InSightSquare(person.HouseAlarmCell.x,person.HouseAlarmCell.z,intruder.X,intruder.Z,radius))
            {
                bool crossing=person.DoorStep;
                ClearCurrentOrder(person);
                person.Stop();
                if (OrderEnterDwelling(person,site) && crossing &&
                    site.Construction.OccupiesPlot(person.X,person.Z,world.Size))
                    Work(person,HutWorkAction.EnterHome);
                return true;
            }
            if (person.SermonStart>=0 || person.HasAttackOrder) return true;
            if (TickNumber-person.HouseAlarmTurn<2) return true;
            var hut=site.Construction;
            if (!StepThroughBuilding(person,hut.ExitX,hut.ExitZ)) return true;
            if (OrderTribalAttack(person,intruder))
            {
                person.InterruptedSettlement=site;
                person.SettlementOpponent=intruder;
                return true;
            }
            return false;
        }

        // The returning survivor keeps its original building assignment. Explicit
        // player or CPU orders can replace it throughout the encounter.
        private void ResumeSettlementOrder(SimUnit person)
        {
            var site=person.InterruptedSettlement;
            if (site==null) return;
            var opponent=person.SettlementOpponent;
            if (!person.IsAlive || site.Walls==null || site.Walls.Destroyed || SkirmishEnded ||
                !dwellings.Contains(site) || person.AttackTarget!=null && person.AttackTarget!=opponent)
            {
                ClearSettlementInterruption(person);
                return;
            }
            if (person.HouseAlarmTurn>=0 && AdvanceHouseAlarm(person,site,opponent)) return;
            if (person.InCombat || person.IsAirborne || person.GroundShoved || person.IsDrowning || person.IsPanicking ||
                opponent?.IsAlive==true && !Allied(opponent.Tribe,person.Tribe) &&
                (person.AttackTarget==opponent || opponent.AttackTarget==person && !opponent.IsInsideHut ||
                (person.HasPreachOrder || person.SermonStart>=0) && CellDistance(person.X,person.Z,opponent.X,opponent.Z)<=16f)) return;
            bool guard=person.Relief!=ReliefStage.None && person.Relief!=ReliefStage.StormTower && site.Tribe==person.Tribe;
            ClearSettlementInterruption(person);
            if (guard || person.AfterFight!=null) return;
            if (site.Tribe==person.Tribe) OrderEnterDwelling(person,site);
            else OrderBuildingAttack(person,site.Walls);
        }

        private bool ChallengeRoofAttacker(SimUnit attacker,DakiniBuilding wall)
        {
            var site=wall.Settlement;
            if (!IsFourTribeMatch || site==null || site.Dismantling || attacker.IsInvisible && (!OnShores || site.Model!=4) ||
                attacker.IsAirborne || attacker.GroundShoved || attacker.IsPanicking || attacker.InCombat ||
                attacker.Role is not (UnitRole.Warrior or UnitRole.Brave or UnitRole.Shaman)) return false;
            if(site.Model==4)return OnShores && site.Garrison is {} sentry && StormTower(attacker,site,sentry);
            var hut=site.Construction;
            var defender=hut.Trainee;
            bool pupil=defender!=null;
            if (pupil)
            {
                // The original Temple and Firewarrior school kept the trainee inside
                // for 16 turns after the invader's first roof-striking animation.
                if (attacker.FirstRoofStrike<0 || TickNumber-attacker.FirstRoofStrike<16) return false;
            }
            else
            {
                // A Shaman reaches the house itself before its occupant intercepts her.
                float range=attacker.Role==UnitRole.Shaman ? 1f : 4f;
                if (CellDistance(attacker.X,attacker.Z,site.X,site.Z)>range &&
                    (attacker.Role==UnitRole.Shaman || !attacker.AtBuilding)) return false;
                defender=site.Occupants.Find(p=>p.Sheltered && p.IsAlive && p.Role!=UnitRole.Shaman);
            }
            if (defender==null || !defender.IsAlive || defender.IsGhost || defender.Role==UnitRole.Shaman) return false;
            int mana=hut.TrainingMana;
            Evacuate(defender,hut);
            if (pupil) hut.TrainingMana=mana;
            if (!OrderTribalAttack(defender,attacker))
            {
                OrderEnterDwelling(defender,site);
                return false;
            }
            defender.InterruptedSettlement=site;
            defender.SettlementOpponent=attacker;
            // A housed Preacher can intercept a raider by starting a sermon.
            if (defender.HasPreachOrder || defender.SermonStart>=0) return false;
            if (!OrderTribalAttack(attacker,defender)) return false;
            attacker.InterruptedSettlement=site;
            attacker.SettlementOpponent=defender;
            if (pupil && defender.Role is UnitRole.Brave or UnitRole.Warrior)
            {
                wall.Rock(6);
                defender.Stop();
                attacker.Stop();
                defender.DoorwayClashTurn=attacker.DoorwayClashTurn=TickNumber;
            }
            else if (site.IsHouse && attacker.Role==UnitRole.Shaman && defender.Role is UnitRole.Brave or UnitRole.Warrior or UnitRole.Preacher)
            {
                defender.Stop();
                attacker.Stop();
                var centre=DwellingCentres[site.HouseVariant,site.Orientation];
                defender.X=GridRoutes.Wrap(site.X+centre.x/512f,world.Size);
                defender.Z=GridRoutes.Wrap(site.Z+centre.z/512f,world.Size);
                int travel=(int)Math.Ceiling(CellDistance(attacker.X,attacker.Z,defender.X,defender.Z)*512/72f);
                defender.DoorwayClashTurn=attacker.DoorwayClashTurn=TickNumber+travel;
            }
            return true;
        }

        // Garrison fire and preaching continue until an attacker actually
        // crosses the threshold. Only one arrival can claim the occupant.
        private bool StormTower(SimUnit attacker,DwellingSite site,SimUnit sentry)
        {
            if(attacker.HasDestination || attacker.OrderSuspended || attacker.ListeningTo!=null ||
                sentry.ListeningTo!=null || Casting(sentry))return true;
            var door=new ReliefDoor(site);
            if(!attacker.DoorStep && !attacker.AtBuilding &&
                CellDistance(attacker.X,attacker.Z,door.GateX,door.GateZ)>1f)
            {
                OrderWallApproach(attacker,site.Walls);
                return true;
            }
            if(!StepThroughBuilding(attacker,door.InsideX,door.InsideZ))return true;
            RevealFollower(attacker);
            ClearCurrentOrder(sentry);
            sentry.X=GridRoutes.Wrap(door.InsideX,world.Size);
            sentry.Z=GridRoutes.Wrap(door.InsideZ,world.Size);
            // A Fire Warrior driven off the deck must defend at arm's
            // length, even if a ranged volley would otherwise be ready.
            StartWalkingAttack(sentry,attacker);
            sentry.DefendingMelee=true;
            StartWalkingAttack(attacker,sentry);
            attacker.DefendingMelee=false;
            attacker.Stop();
            sentry.Stop();
            attacker.InterruptedSettlement=sentry.InterruptedSettlement=site;
            attacker.SettlementOpponent=sentry;
            sentry.SettlementOpponent=attacker;
            attacker.Relief=sentry.Relief=ReliefStage.StormTower;
            attacker.DoorwayClashTurn=sentry.DoorwayClashTurn=TickNumber+8;
            return true;
        }

        private bool ResolveDoorwayFight(SimUnit person)
        {
            if (person.DoorwayClashTurn<0) return false;
            var site=person.InterruptedSettlement;
            if (site==null || site.Walls?.Destroyed!=false || person.AttackTarget!=person.SettlementOpponent ||
                person.AttackTarget?.IsAlive!=true || person.IsAirborne || person.GroundShoved || person.IsPanicking ||
                person.AttackTarget.IsAirborne || person.AttackTarget.GroundShoved ||
                person.Relief is ReliefStage.Evict or ReliefStage.StormTower && (person.AttackTarget.InterruptedSettlement!=site ||
                person.AttackTarget.SettlementOpponent!=person))
            {
                person.DoorwayClashTurn=-1;
                person.ClosingWithinCell=false;
                return false;
            }
            if (person.Relief is ReliefStage.Evict or ReliefStage.StormTower) return LeaveRaidedBuilding(person,site);
            if (site.IsHouse) return LeaveHouseForFight(person,site);
            var hut=site.Construction;
            float dx=GridRoutes.Delta(hut.ExitX,hut.SchoolOuterX,world.Size);
            float dz=GridRoutes.Delta(hut.ExitZ,hut.SchoolOuterZ,world.Size);
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            bool resident=person.Tribe==site.Tribe;
            // The Temple pupil covers 192 coordinate units per turn through
            // the doorway. The Warrior pauses six turns, then follows at 130
            // on the inland approach or 143 along the short coastal one.
            const float residentStep=192f/512;
            float beyondX=GridRoutes.Wrap(hut.SchoolOuterX+.375f*dx/length,world.Size);
            float beyondZ=GridRoutes.Wrap(hut.SchoolOuterZ+.375f*dz/length,world.Size);
            bool dry=TerrainSurface.SpellAltitude(world,beyondX,beyondZ)>world.WaterHeight+1;
            // Repeated Shaman approaches at two specialist schools covered 109–130
            // units each turn after the same six-turn pause.
            float attackerStep=(person.Role==UnitRole.Shaman ? 120f : dry ? 130f : 143f)/512;
            float inset=(dry ? -.375f : .18f)+(resident ? 0 : .25f);
            float goalX=GridRoutes.Wrap(hut.SchoolOuterX-dx/length*inset,world.Size);
            float goalZ=GridRoutes.Wrap(hut.SchoolOuterZ-dz/length*inset,world.Size);
            dx=GridRoutes.Delta(person.X,goalX,world.Size);
            dz=GridRoutes.Delta(person.Z,goalZ,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            int age=TickNumber-person.DoorwayClashTurn;
            person.ClosingWithinCell=false;
            if (age>=(resident ? 1 : 7) && distance>.001f)
            {
                Face(person,goalX,goalZ);
                float step=Math.Min(distance,resident ? residentStep : attackerStep);
                person.X=GridRoutes.Wrap(person.X+dx/distance*step,world.Size);
                person.Z=GridRoutes.Wrap(person.Z+dz/distance*step,world.Size);
                person.ClosingWithinCell=true;
            }
            if (age<7+(int)Math.Ceiling((length-(dry ? -.125f : .43f))/attackerStep) || distance>.001f) return true;
            person.DoorwayClashTurn=-1;
            return false;
        }

        private bool LeaveHouseForFight(SimUnit person,DwellingSite site)
        {
            // The Shaman walks to the resident's indoor position. She is driven
            // backwards out of the house and the resident follows six turns later.
            var centre=DwellingCentres[site.HouseVariant,site.Orientation];
            float insideX=site.X+centre.x/512f,insideZ=site.Z+centre.z/512f;
            var hut=site.Construction;
            bool resident=person.Tribe==site.Tribe;
            int age=TickNumber-person.DoorwayClashTurn;
            var defender=resident ? person : person.SettlementOpponent;
            float defenderStep=defender.Role==UnitRole.Preacher ? 120f : 135f;
            int outside=7+(int)Math.Ceiling(CellDistance(insideX,insideZ,hut.ExitX,hut.ExitZ)*512/defenderStep);
            person.ClosingWithinCell=false;
            if (age>=outside)
            {
                person.DoorwayClashTurn=-1;
                return false;
            }
            float x=insideX,z=insideZ,step=72;
            if (resident && age<7) return true;
            if (age>0)
            {
                var outward=TrainingHut.Facing(hut.DoorOrientation,true);
                x=hut.ExitX;z=hut.ExitZ;
                step=defenderStep;
                if (!resident)
                {
                    // The displaced Shaman stays on the axis through the interior.
                    // Her final position was about a third of a cell past the door.
                    float beyond=defender.Role==UnitRole.Preacher ? .04f : .33f;
                    x=outward.x==0 && !hut.AlternativeDoor ? insideX : x+outward.x*beyond;
                    z=outward.z==0 && !hut.AlternativeDoor ? insideZ : z+outward.z*beyond;
                    step=age==1 ? 72 : Math.Min(192,96+16*age);
                }
            }
            float dx=GridRoutes.Delta(person.X,x,world.Size),dz=GridRoutes.Delta(person.Z,z,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance<=.001f) return true;
            float fraction=Math.Min(1,step/(512*distance));
            if (resident || age<=0)
            {
                Face(person,x,z);
                person.ClosingWithinCell=true;
            }
            person.X=GridRoutes.Wrap(person.X+dx*fraction,world.Size);
            person.Z=GridRoutes.Wrap(person.Z+dz*fraction,world.Size);
            return true;
        }
    }
}
