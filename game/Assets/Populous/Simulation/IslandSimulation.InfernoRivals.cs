using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal int RivalDefenceOrders { get; private set; }
        internal int YellowRaidLandings { get; private set; }
        internal int GreenRaidOrders { get; private set; }

        private void AdvanceInfernoRivals()
        {
            if (computerOpenings==null || SkirmishEnded) return;
            foreach (var plan in computerOpenings)
            {
                if (TribeDefeated(plan.Owner)) continue;
                if ((TickNumber&15)==0 && plan.Owner!=Tribe.Blue && boats.Count>0 &&
                    NavalYard(plan.Owner)==null)
                    RecallIdlePilot(plan.Owner);
                if (plan.LastAttack) continue;
                if ((TickNumber&63)==0) ReinforceTemple(plan);
                if (plan.Owner==Tribe.Dakini) continue;
                if ((TickNumber&15)==0)
                {
                    var home=plan.Marker(plan.AlarmMarker);
                    DefendTribe(plan.Owner,home.x,home.z);
                    ServiceBoatyard(plan);
                }
                // Lua's per-turn observer read the CP variable after the VM's write on
                // turns 1983/4031 for Yellow and 1405/3453 for Green.
                if (plan.Owner==Tribe.Chumara && (TickNumber&2047)==1983) ChumaraStrategy(plan);
                if (plan.Owner==Tribe.Matak)
                {
                    if ((TickNumber&2047)==1405) MatakStrategy(plan);
                    if (TickNumber==matakPrayerDue) AssignTribalPrayer(plan.Owner);
                }
            }
            if ((TickNumber&3)==0) AdvanceRivalExpeditions();
            else if ((TickNumber&3)==1) ReturnExpeditionShamans();
        }

        private bool AvailableSoldier(SimUnit unit,Tribe owner) =>
            unit.Tribe==owner && unit.IsAlive && !unit.IsGhost && !unit.IsAirborne && !unit.InCombat &&
            !unit.IsInsideHut && unit.Boat==null && unit.BoardingBoat==null && unit.GuardedShaman==null && !unit.HasAttackOrder &&
            !OnRivalExpedition(unit) && unit.SabotageTarget==null && unit.ArsonWood==null && unit.Role!=UnitRole.Brave && unit.Role!=UnitRole.Shaman;

        private void DefendTribe(Tribe tribe,int x,int z)
        {
            // The native base alarm counts Blue at marker 40 (Chumara) or 15 (Matak).
            // Local defenders can also react to another tribe's visible intruders.
            var intruders=new List<SimUnit>();
            void Consider(SimUnit unit)
            {
                if (!unit.IsAlive || unit.Tribe==tribe || unit.DisplayTribe==tribe || unit.IsInvisible ||
                    unit.IsInsideHut || unit.Boat!=null || CellDistance(x,z,unit.X,unit.Z)>36) return;
                intruders.Add(unit);
            }
            Consider(Shaman);
            foreach (var unit in braves) Consider(unit);
            foreach (var unit in enemies) Consider(unit);
            if (intruders.Count==0) return;
            int committed=0;
            foreach (var defender in enemies)
            {
                if (!AvailableSoldier(defender,tribe) || defender.Role==UnitRole.Spy ||
                    CellDistance(x,z,defender.X,defender.Z)>144) continue;
                SimUnit target=null;
                float distance=float.MaxValue;
                foreach (var intruder in intruders)
                {
                    float d=DistanceSquared(defender,intruder);
                    if (d>=distance || !Reachable(defender,intruder)) continue;
                    distance=d; target=intruder;
                }
                if (target!=null && OrderTribalAttack(defender,target))
                {
                    RivalDefenceOrders++;
                    if (++committed>=intruders.Count) return;
                }
            }
        }

        // The native small-population alarm interrupts even Braves already building a tower.
        // Training uses the existing school queue and consumes living Braves.
        private void RallySmallTribe(Tribe tribe,int x,int z)
        {
            foreach (var defender in enemies)
            {
                if (defender.Tribe!=tribe || !defender.IsAlive || defender.IsGhost || defender.IsAirborne ||
                    defender.Role==UnitRole.Shaman || defender.IsInsideHut || defender.InCombat || defender.Boat!=null ||
                    defender.HasAttackOrder || !CanReachCell(defender,x,z)) continue;
                ClearCurrentOrder(defender);
                SetMoveGoal(defender,x,z);
            }
            foreach (var school in dwellings)
            {
                if (school.Tribe!=tribe || !school.Complete) continue;
                int places=school.TrainingRole==UnitRole.Warrior ? 5 :
                    school.TrainingRole==UnitRole.Preacher || school.TrainingRole==UnitRole.Firewarrior ? 3 : 0;
                for (int i=0;i<places;i++)
                {
                    var brave=NearestFreeBuilder(tribe,school.Construction.ApproachX,school.Construction.ApproachZ,true,true);
                    if (brave==null || !OrderTrain(brave,school)) break;
                }
            }
        }

        // A lost yard can leave an entire village's workers permanently
        // offshore, waiting for a fleet order that can no longer be issued.
        // Send one idle pilot at a time through the normal sailing and landing
        // simulation. Do not interrupt a pursuit, an embarkation or a raid.
        private void RecallIdlePilot(Tribe owner)
        {
            foreach (var hull in boats)
            {
                if (hull.Tribe!=owner || hull.Model!=1 || hull.Life<=0 || hull.IsThrown || hull.Stranded ||
                    hull.Passengers.Count!=1 || hull.Landing.Count!=0 || hull.Route!=null ||
                    TickNumber-Math.Max(hull.LaunchTurn,hull.TravelStart)<128) continue;
                var pilot=hull.Passengers[0];
                if (pilot.Tribe!=owner || pilot.Role!=UnitRole.Brave || !pilot.IsAlive || pilot.IsGhost ||
                    pilot.VoyageTarget!=null || pilot.VoyageBuilding!=null || pilot.InCombat ||
                    OnRivalExpedition(pilot) || expeditions.Exists(e=>e.Fleet.Exists(deck=>deck.Hull==hull)) ||
                    enemies.Exists(p=>p.IsAlive && p.BoardingBoat==hull)) continue;
                var home=tribalHomes[(int)owner];
                int x=GridRoutes.Nearest(home.x,world.Size), z=GridRoutes.Nearest(home.z,world.Size);
                world.Buildings.Redirect(ref x,ref z);
                if (SailToLand(hull,x,z,pilot)) return;

                // The home island may have flooded or the sea may be split.
                var course=SearchWater(hull,null,out int shore);
                if (course==null) continue;
                hull.BeachX=hull.InlandX=shore%world.Size;
                hull.BeachZ=hull.InlandZ=shore/world.Size;
                hull.Landing.Add(pilot);
                SetVoyage(hull,course);
                return;
            }
        }

        private void ServiceBoatyard(InfernoOpening plan)
        {
            var tribe=plan.Owner;
            var yard=dwellings.Find(site=>site.Tribe==tribe && site.Model==13 && site.Complete && !site.Dismantling);
            if (yard==null || yard.Occupants.Count>=yard.Beds ||
                HullCount(tribe)>TribePopulation(tribe)/plan.PeoplePerBoat) return;
            var builder=NearestFreeBuilder(tribe,yard.Construction.ApproachX,yard.Construction.ApproachZ,true,true);
            if (builder!=null) OrderEnterDwelling(builder,yard);
        }

        private void ReleaseComputerShipwrights(DwellingSite yard)
        {
            if (!yard.IsBoatyard || computerOpenings==null ||
                !System.Array.Exists(computerOpenings,plan=>plan.Owner==yard.Tribe)) return;
            while (yard.Occupants.Count>0)
            {
                var shipwright=yard.Occupants[0];
                if (shipwright.Sheltered) Evacuate(shipwright,yard.Construction);
                else
                {
                    CancelHutOrder(shipwright);
                    shipwright.Stop();
                }
            }
        }

    }
}
