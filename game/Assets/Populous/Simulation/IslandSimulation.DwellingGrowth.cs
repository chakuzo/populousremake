using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // get_building_centre_coord returns a quantised local point. All three
        // tiers in a style share it. Rows are native draws 107, 119 and 131.
        internal static readonly (int x,int z)[,] DwellingCentres={
            {(-192,512),(512,128),(128,-512),(-512,-192)},
            {(0,0),(0,0),(0,0),(0,0)},
            {(0,192),(128,0),(0,-64),(-128,0)}
        };

        private void SpawnFromHouse(DwellingSite site)
        {
            var offset=DwellingCentres[site.HouseVariant,site.Orientation];
            var child=AddSettlementBrave(site.Tribe,site.X+offset.x/512f,site.Z+offset.z/512f);
            child.BirthHouse=site;
            child.HutOrder=site.Construction;
            child.WorkActionTurn=TickNumber;
            site.Emerging.Add(child);
        }

        private void AdvanceNewborns(DwellingSite site)
        {
            var hut=site.Construction;
            for (int i=site.Emerging.Count-1;i>=0;i--)
            {
                var person=site.Emerging[i];
                if (person.IsAirborne || person.InCombat || person.GroundShoved || person.IsPanicking) continue;
                int age=TickNumber-person.WorkActionTurn;
                person.DoorStep=true;
                if (age<4 || !StepThroughBuilding(person,hut.ExitX,hut.ExitZ)) continue;
                CancelHutOrder(person);
                MusterAtFlag(person,hut);
            }
        }

        // Original visitation order around the door, indexed by world Z then X.
        private static readonly int[,] DoorSearchOrder = {
            {6,5,4},
            {7,8,3},
            {0,1,2}
        };

        private void SeekHouseResident(DwellingSite site)
        {
            // On the shores idle people choose the nearest reachable bed.
            if(OnShores)return;
            int sinceFirst=TickNumber-site.FirstResidentSearch;
            if (site.Occupants.Count>=site.Beds || sinceFirst<0 || (sinceFirst&15)!=0) return;
            var hut=site.Construction;
            SimUnit chosen=null;
            int bestRank=9;
            foreach (var person in site.Tribe==Tribe.Blue ? braves : enemies)
            {
                // The original queues the command one turn after testing an idle age above 16.
                if (person.Tribe!=site.Tribe || person.VillageIdleTurns<18) continue;
                int dx=(int)GridRoutes.Delta(hut.ApproachX,PersonCell(person.X),world.Size);
                int dz=(int)GridRoutes.Delta(hut.ApproachZ,PersonCell(person.Z),world.Size);
                if (Math.Abs(dx)>1 || Math.Abs(dz)>1) continue;
                int rank=DoorSearchOrder[dz+1,dx+1];
                if (rank>bestRank || (rank==bestRank && person.CellEntryOrder>=chosen.CellEntryOrder)) continue;
                if (!AvailableForVillageWork(person)) continue;
                chosen=person;
                bestRank=rank;
            }
            if (chosen!=null) OrderEnterDwelling(chosen,site);
        }

        private void ChooseHouseHammerPoint(SimUnit person,TrainingHut hut)
        {
            // The construction centre stays the same even if the finished roof changes style.
            var centre=hut.TimberPoint.Value;
            double heading=dwellingApproach.Next(2048)*Math.PI/1024;
            person.WallX=GridRoutes.Wrap(centre.x+(float)Math.Sin(heading)*.5f,world.Size);
            person.WallZ=GridRoutes.Wrap(centre.z+(float)Math.Cos(heading)*.5f,world.Size);
            Work(person,HutWorkAction.WalkToHammer);
        }

        private void AdvanceFinishedHouseCrew(DwellingSite site)
        {
            var hut=site.Construction;
            bool check=((TickNumber-hut.PlacedTurn)&15)==0;
            bool clear=true;
            foreach (var person in hut.Workers)
            {
                bool inside=hut.OccupiesPlot(person.X,person.Z,world.Size);
                if (inside) clear=false;
                if (person.IsAirborne || person.GroundShoved || person.InCombat || person.IsPanicking) continue;
                switch (person.WorkAction)
                {
                    case HutWorkAction.LeaveBuiltHouse:
                        if (AtDoor(person,hut)) StepAsideAtHouseDoor(person,hut);
                        break;
                    case HutWorkAction.StepAsideAtDoor:
                        if (TickNumber>=person.NextHutAction && StepThroughBuilding(person,person.WallX,person.WallZ))
                            Work(person,HutWorkAction.WaitOutsideHouse,9+2*dwellingApproach.Next(14));
                        break;
                    case HutWorkAction.WaitOutsideHouse:
                        if (inside && TickNumber>=person.NextHutAction)
                        {
                            Work(person,HutWorkAction.LeaveBuiltHouse);
                            person.DoorStep=true;
                        }
                        break;
                    default:
                        if (!check) { AdvanceBuilder(person,hut); break; }
                        ReleaseWork(person);
                        person.Stop();
                        Work(person,HutWorkAction.LeaveBuiltHouse);
                        person.DoorStep=inside;
                        break;
                }
            }
            if (!check) return;
            if (!clear) site.CrewClearTurn=-1;
            else if (site.CrewClearTurn<0) site.CrewClearTurn=TickNumber;
            else
            {
                ReleaseBuilders(hut,finished:true);
                site.CrewClearTurn=-1;
            }
        }

        private void StepAsideAtHouseDoor(SimUnit person,TrainingHut hut)
        {
            // Original builders walk a few more strides in individual directions at the doorway.
            double heading=dwellingApproach.Next(2048)*Math.PI/1024;
            float distance=dwellingApproach.Next(244,550)/512f;
            float x=GridRoutes.Wrap(hut.ExitX+(float)Math.Sin(heading)*distance,world.Size);
            float z=GridRoutes.Wrap(hut.ExitZ+(float)Math.Cos(heading)*distance,world.Size);
            int cx=GridRoutes.Nearest(x,world.Size),cz=GridRoutes.Nearest(z,world.Size);
            if (GridRoutes.WalkHeight(world,cx,cz)<=world.WaterHeight ||
                world.Buildings.Contains(cx,cz) && !hut.OccupiesPlot(x,z,world.Size))
            {
                x=hut.ExitX;
                z=hut.ExitZ;
            }
            person.WallX=x;
            person.WallZ=z;
            Work(person,HutWorkAction.StepAsideAtDoor,dwellingApproach.Next(1,9));
        }

        private void ReleaseBuilders(TrainingHut hut,bool finished=false)
        {
            while (hut.WorkerCount > 0)
            {
                var person = hut.Workers[0];
                CancelHutOrder(person);
                person.Stop();
                if(finished)person.NearbyWorkUntil=TickNumber+8*TicksPerSecond;
            }
        }

        private void AdvanceResidents(DwellingSite site)
        {
            foreach (var person in site.Occupants)
            {
                if (person.Sheltered || person.Source != null || person.WoodCarrying > 0 || person == site.StockCollector ||
                    person.InCombat || person.IsAirborne || person.GroundShoved || person.OrderSuspended) continue;
                if (person.WorkAction!=HutWorkAction.EnterHome)
                {
                    if (!AtDoor(person,site.Construction)) continue;
                    if (site.IsHouse) Work(person,HutWorkAction.EnterHome);
                }
                if (site.IsHouse)
                {
                    if (TickNumber<person.NextHutAction) continue;
                    var interior=DwellingCentres[site.HouseVariant,site.Orientation];
                    if (!StepThroughBuilding(person,site.X+interior.x/512f,site.Z+interior.z/512f)) continue;
                }
                person.Sheltered = true;
                person.Stop();
                Work(person,HutWorkAction.None);
            }
            if (site.IsHouse && site.Occupants.Count>0) WatchHouseApproach(site);
        }

        private void AdvanceDwellingUpgrade(DwellingSite site)
        {
            if (site.Model >= 3 || site.Construction.SealedHouse) return;
            var hut = site.Construction;
            int age = TickNumber-site.CompletedTurn;
            if ((age & 15) == 0)
                site.UpgradeCount = Math.Min(2400,site.UpgradeCount + 8*site.ResidentCount);

            var carrier = site.StockCollector;
            if (carrier != null)
            {
                if (carrier.WorkAction == HutWorkAction.Carry && carrier.WoodCarrying > 0)
                {
                    if (AtDoor(carrier,hut))
                    {
                        hut.DoorWood.Wood += carrier.WoodCarrying;
                        carrier.WoodCarrying = 0;
                        carrier.Sheltered = true;
                        site.StockCollector = null;
                        Work(carrier,HutWorkAction.None);
                    }
                }
                else AdvanceBuilder(carrier,hut);
            }
            else if (site.UpgradeCount >= 1800 && (age & 127) == 0 && (hut.DoorWood?.Wood ?? 0) < 300)
            {
                // An assigned resident leaves for one tree load. Separate native transfers
                // in the primed small hut started 128 turns apart, with 100 wood per load.
                var resident = site.Occupants.Find(person => person.Role==UnitRole.Brave && person.Sheltered && !person.InCombat);
                if (resident != null)
                {
                    var tree = FindWood(resident);
                    if (tree != null)
                    {
                        if (hut.DoorWood == null) hut.DoorWood = new WoodSource(hut.ApproachX,hut.ApproachZ,0,true);
                        site.StockCollector = resident;
                        resident.Sheltered = false;
                        resident.X = hut.ExitX;
                        resident.Z = hut.ExitZ;
                        tree.Reserved += 100;
                        resident.Source = tree;
                        Work(resident,HutWorkAction.WalkToTree);
                    }
                }
            }
            if (site.UpgradeCount < 2400 || (hut.DoorWood?.Wood ?? 0) < 300 || site.ResidentCount == 0 || (age & 15) != 0) return;
            site.Model++;
            site.RenewalTurn=TickNumber;
            site.UpperTurn=site.ThatchTurn=site.TrimTurn=-1;
            site.UpgradeCount = 0;
            site.CompletedTurn = TickNumber;
            site.Walls.StartNextTier();
            hut.Stage = site.Walls.Stage;
            hut.Wood = site.Walls.Wood;
            site.Growth = site.Model == 2 ? 988 : 641;
            // At a tier change the original becomes a 100-wood foundation. Its old
            // residents leave and build the new walls with timber brought to the door.
            while (site.Occupants.Count > 0)
            {
                var person = site.Occupants[site.Occupants.Count-1];
                CancelHutOrder(person);
                person.X = hut.ExitX;
                person.Z = hut.ExitZ;
                OrderBuild(person,site);
            }
        }

        private void AdvanceRepairs(DwellingSite site)
        {
            var hut = site.Construction;
            if (hut.Stage == 4)
            {
                // Native damage that costs a load of timber evacuates a live building
                // into construction state; passive damage recovery cannot restore the load.
                site.CrewClearTurn=-1;
                foreach (var builder in hut.Workers)
                    if (builder.WorkAction is HutWorkAction.LeaveBuiltHouse or HutWorkAction.StepAsideAtDoor or HutWorkAction.WaitOutsideHouse)
                        Work(builder,HutWorkAction.WalkToBuild);
                while (site.Occupants.Count > 0) Evacuate(site.Occupants[0],hut);
                if (hut.Trainee != null) Evacuate(hut.Trainee,hut);
                while (hut.Queue.Count > 0) Evacuate(hut.Queue[0],hut);
            }
            hut.Stage = site.Walls.Stage;
            hut.Wood = site.Walls.Wood;
            if (WaitingForDamagedTimber(site)) return;
            int before = hut.Wood;
            for (int i=0; i<hut.WorkerCount; i++) AdvanceBuilder(hut.Workers[i],hut,repair:OnShores && site.RenewalTurn<0);
            site.Walls.Repair(hut.Wood-before);
            hut.Wood = site.Walls.Wood;
            hut.Stage = site.Walls.Stage;
            if(site.RenewalTurn>=0)
            {
                if(hut.Stage<1 || site.Walls.LastDamageLossTurn>=site.RenewalTurn)site.RenewalTurn=-1;
                else
                {
                    if(hut.Stage>=2 && site.UpperTurn<0)site.UpperTurn=TickNumber;
                    if(hut.Stage>=3 && site.ThatchTurn<0)site.ThatchTurn=TickNumber;
                    if(hut.Stage==4 && site.TrimTurn<0)site.TrimTurn=TickNumber;
                }
            }
            if (hut.Stage != 4) return;
            // Returning builders may occupy the renewed house; an explicit later order
            // can recall these real people just as it can recall any other resident.
            while (hut.WorkerCount > 0)
            {
                var person = hut.Workers[0];
                CancelHutOrder(person);
                person.Stop();
                if (site.IsHouse && OrderEnterDwelling(person,site))continue;
                person.NearbyWorkUntil=TickNumber+8*TicksPerSecond;
            }
        }

        private bool WaitingForDamagedTimber(DwellingSite site)
        {
            var hut=site.Construction;
            if (site.AssaultTarget.LastDamageLossTurn > site.RepairLossTurn)
            {
                site.RepairLossTurn = site.AssaultTarget.LastDamageLossTurn;
                site.RepairDelay = OnShores ? 14 : 1200;
            }
            if ((OnShores || site.Tribe==Tribe.Blue) && site.RepairLossTurn>=0 && (TickNumber&127)==2)
                Recruit(hut,site);
            if (OnShores && site.AssaultTarget.IsBurning(TickNumber))
                site.RepairDelay=Math.Max(site.RepairDelay,2);
            if (site.RepairDelay > 0)
            {
                // The native damaged shape went from 1169 to 1135 in 32 turns,
                // with six builders assigned. Work resumed when its delay ran out.
                if (TickNumber>site.RepairLossTurn)
                {
                    // The unfinished shape holds its final count until a builder's
                    // next sixteenth turn, measured from the marking of the plan.
                    bool unfinished=site.Walls==null;
                    int delay=Math.Max(unfinished ? 1 : 0,site.RepairDelay-1);
                    int phase=unfinished ? hut.PlacedTurn : 0;
                    if (hut.WorkerCount>0 && ((TickNumber-phase)&15)==0) delay--;
                    site.RepairDelay=Math.Max(0,delay);
                }
                foreach (var worker in hut.Workers)
                    if (!worker.InCombat && worker.WorkAction==HutWorkAction.WalkToBuild && AtDoor(worker,hut))
                        Work(worker,HutWorkAction.WaitForWork);
                return true;
            }
            return false;
        }

        private void Evacuate(SimUnit person,TrainingHut hut)
        {
            CancelHutOrder(person);
            person.Stop();
            person.X = hut.ExitX;
            person.Z = hut.ExitZ;
        }

        private void AdvanceBurningSettlement(DwellingSite site)
        {
            // Pending arrivals drop their orders before crossing the threshold.
            // A pupil and people already inside stay until the building releases them.
            var hut=site.Construction;
            if (site.Model!=4 && TickNumber<site.Walls.FireStateTurn) return;
            if (hut.Trainee is {} pupil)
            {
                // An interrupted pupil stops paying for tuition and occupies
                // the same room as a sheltered follower until the flight starts.
                CancelHutOrder(pupil);
                pupil.Stop();
                pupil.HutOrder=hut;
                pupil.Residence=site;
                pupil.Sheltered=true;
                site.Occupants.Add(pupil);
            }
            while (hut.Queue.Count>0) TurnAway(hut.Queue[hut.Queue.Count-1]);
            for (int i=site.Occupants.Count-1;i>=0;i--)
                if (!site.Occupants[i].Sheltered) TurnAway(site.Occupants[i]);
            if (TickNumber>=site.Walls.FireEscapeTurn)
                ReleaseRoofOccupants(site,fleeFire:true);

            void TurnAway(SimUnit person)
            {
                CancelHutOrder(person);
                person.Stop();
            }
        }

        private void ReleaseRoofOccupants(DwellingSite site,bool fleeFire=false)
        {
            if (site==null) return;
            // Release at the indoor position. CancelHutOrder normally moves a
            // resident to the exit when recalled by a player.
            for (int i=site.Occupants.Count-1;i>=0;i--)
                if (site.Occupants[i].Sheltered) Release(site.Occupants[i]);
            if (site.Construction.Trainee is {} trainee) Release(trainee);

            void Release(SimUnit person)
            {
                float x=person.X,z=person.Z;
                ClearCurrentOrder(person);
                person.Stop();
                person.X=x;
                person.Z=z;
                if (fleeFire) BeginPanic(person,site.X,site.Z);
            }
        }
    }
}
