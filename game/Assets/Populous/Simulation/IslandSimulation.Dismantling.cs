using System;
using System.Collections.Generic;
using System.Linq;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal DwellingSite SendToNearestSettlement(SimUnit person,int model)
        {
            if (!IsFourTribeMatch || !CanCommandUnit(person) || ArmageddonActive) return null;
            var candidates=dwellings.Where(site=>site.Tribe==Commander && site.PlanModel==model &&
                site.Complete && !site.Dismantling).OrderBy(site=>CellDistance(person.X,person.Z,site.X,site.Z));
            foreach (var site in candidates)
            {
                int x=site.IsGuardPost ? site.X : site.Construction.ApproachX;
                int z=site.IsGuardPost ? site.Z : site.Construction.ApproachZ;
                if (CanReachCell(person,x,z) && OrderEnterDwelling(person,site)) return site;
            }
            return null;
        }

        internal bool CanDismantleSettlement(DwellingSite site) => IsFourTribeMatch && !SkirmishEnded &&
            !ArmageddonActive && site != null && site.Tribe == Commander && !site.IsGuardPost &&
            dwellings.Contains(site) && site.Stage >= 0 && site.Wood > 0;

        internal bool SetSettlementDismantle(DwellingSite site, bool enabled)
        {
            if (!CanDismantleSettlement(site)) return false;
            if (site.Dismantling == enabled) return true;
            var hut = site.Construction;
            var workers = new List<SimUnit>(hut.Workers);
            site.Dismantling = enabled;
            if (enabled)
            {
                foreach (var resident in site.Occupants) workers.Add(resident);
                while (site.Occupants.Count > 0) Evacuate(site.Occupants[0], hut);
                if (hut.Trainee != null) Evacuate(hut.Trainee, hut);
                while (hut.QueuedCount > 0) Evacuate(hut.Queue[0], hut);
                ReleaseBuilders(hut);
                foreach (var person in workers) OrderDismantle(person, site);
            }
            else if (site.Complete) ReleaseBuilders(hut);
            else
            {
                // Keep preserves loads already in hand and the normal route to the door.
                foreach (var worker in workers)
                {
                    worker.Stop();
                    Work(worker, worker.WoodCarrying > 0 ? HutWorkAction.Carry : HutWorkAction.WalkToBuild);
                    worker.DoorStep = worker.WoodCarrying > 0;
                }
            }
            return true;
        }

        internal bool OrderDismantle(SimUnit unit, DwellingSite site)
        {
            if (site == null || !site.Dismantling || !CanDismantleSettlement(site) ||
                !SettlementBrave(unit) || unit.Tribe != site.Tribe) return false;
            var hut = site.Construction;
            if (unit.HutOrder == hut) return true;
            if (hut.WorkerCount>=site.BuilderCapacity) return false;
            PrepareHutOrder(unit, hut);
            hut.Workers.Add(unit);
            Work(unit, HutWorkAction.WalkToBuild);
            return true;
        }

        internal bool CancelSettlementPlan(DwellingSite site)
        {
            if (site == null || site.Tribe != Commander || !dwellings.Contains(site) || SkirmishEnded) return false;
            if (site.IsGuardPost) return RemoveGuardPost(site);
            if (site.Stage >= 0) return false;
            var hut = site.Construction;
            while (hut.WorkerCount > 0)
            {
                var worker = hut.Workers[hut.WorkerCount-1];
                CancelHutOrder(worker, true);
                worker.Stop();
            }
            UnregisterSettlement(site);
            return true;
        }

        internal bool ReleaseSettlementOccupant(DwellingSite site, SimUnit person = null)
        {
            if (site == null || site.Tribe != Commander || !dwellings.Contains(site) || SkirmishEnded) return false;
            var hut = site.Construction;
            person ??= site.Occupants.Find(unit=>unit.Sheltered) ?? hut.Trainee;
            if (hut.SealedHouse || person == null || person.Tribe != site.Tribe || person.HutOrder != hut || !person.IsInsideHut) return false;
            Evacuate(person, hut);
            if(!site.IsBoatyard && !site.IsBalloonHut && MusterAtFlag(person,hut))return true;
            person.HoldFromRecruitment = true;
            return true;
        }

        // Returns true when a partially built, uncommissioned site has lost its last load.
        // Existing buildings are retired by the ordinary wall/plot cleanup later this turn.
        private bool AdvanceDismantling(DwellingSite site)
        {
            using var authority=As(OnShores ? site.Tribe : Tribe.Blue);
            var hut = site.Construction;
            if ((TickNumber & 7) == 0)
            {
                foreach (var brave in Followers)
                {
                    if (brave.HoldFromRecruitment || !IsUnassignedBrave(brave) ||
                        CellDistance(brave.X,brave.Z,site.X,site.Z) > 36 ||
                        !CanReachCell(brave,hut.ApproachX,hut.ApproachZ)) continue;
                    if (OrderDismantle(brave, site)) break;
                }
            }
            foreach (var worker in hut.Workers)
            {
                if (!worker.IsAlive || worker.InCombat || worker.IsAirborne || worker.GroundShoved ||
                    worker.IsPanicking || worker.GroundBurnUntil >= TickNumber) continue;
                switch (worker.WorkAction)
                {
                    case HutWorkAction.WalkToBuild:
                        if (AtDoor(worker, hut)) StartRemovingLoad(worker, hut);
                        break;
                    case HutWorkAction.WalkToWall:
                        if (StepThroughBuilding(worker, worker.WallX, worker.WallZ))
                        {
                            Face(worker,site.X,site.Z);
                            Work(worker,HutWorkAction.Build,buildingRandom.Next(32,51));
                            HutWorkSound?.Invoke(worker,HutWorkAction.Build);
                        }
                        break;
                    case HutWorkAction.Build:
                        if (TickNumber < worker.NextHutAction) break;
                        if (site.Walls != null) site.Walls.ReclaimTimber(TickNumber);
                        hut.Wood = site.Walls?.Wood ?? Math.Max(0,hut.Wood-100);
                        hut.Stage = site.Walls?.Stage ?? 4*hut.Wood/hut.RequiredWood;
                        worker.WoodCarrying = 100;
                        Work(worker,HutWorkAction.Carry);
                        if (hut.Wood == 0) return site.Walls == null;
                        break;
                    case HutWorkAction.Carry:
                        if (!StepThroughBuilding(worker,hut.ApproachX,hut.ApproachZ)) break;
                        DropWood(worker);
                        StartRemovingLoad(worker,hut);
                        break;
                }
            }
            return false;
        }

        private void StartRemovingLoad(SimUnit worker,TrainingHut hut)
        {
            double bearing = buildingRandom.NextDouble()*2*Math.PI;
            worker.WallX = GridRoutes.Wrap(hut.X+(float)Math.Sin(bearing)*.55f,world.Size);
            worker.WallZ = GridRoutes.Wrap(hut.Z+(float)Math.Cos(bearing)*.55f,world.Size);
            Work(worker,HutWorkAction.WalkToWall);
        }

        private bool StepThroughBuilding(SimUnit worker,float x,float z)
        {
            float dx=GridRoutes.Delta(worker.X,x,world.Size), dz=GridRoutes.Delta(worker.Z,z,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance < .01f) { worker.DoorStep=false; return true; }
            worker.DoorStep=true;
            Face(worker,x,z);
            float step=Math.Min(distance,78f/512);
            worker.X=GridRoutes.Wrap(worker.X+worker.FacingX*step,world.Size);
            worker.Z=GridRoutes.Wrap(worker.Z+worker.FacingZ*step,world.Size);
            return false;
        }
    }
}
