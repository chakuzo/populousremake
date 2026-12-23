using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    internal sealed partial class InfernoOpening
    {
        internal int ProjectLimit, HousePercentage, PeoplePerBoat;
        internal int VillagePercentage, SchoolPercentage, MilitaryPercentage, SchoolProjectLimit;
        internal int TreasuryThreshold, TreasuryGrant, PendingTreasuryGrant;
        private int preferredBuildings;
        private readonly int[] openingTraining=new int[(int)UnitRole.Spy+1];
        private readonly int[] developedTraining=new int[(int)UnitRole.Spy+1];
        internal bool DevelopedTraining;
        internal int TrainingPercentage(UnitRole role) => (DevelopedTraining ? developedTraining : openingTraining)[(int)role];
        internal bool WantsBuilding(int model) => (preferredBuildings&(1<<model))!=0;
        internal void RequestBuilding(int model) => preferredBuildings|=1<<model;

        internal void ReadHousingBudget(byte[] script)
        {
            var projects=new List<int>();
            var housing=new List<int>();
            int Word(int at) => BitConverter.ToUInt16(script,2*at);
            int Kind(int field) => BitConverter.ToInt32(script,8192+8*field);
            int Value(int field) => BitConverter.ToInt32(script,8196+8*field);
            if (Owner==Tribe.Matak)
            {
                // CP 018, EVERY 255: IF MY_MANA < threshold, GIVE_MANA_TO_PLAYER GREEN amount.
                if (Word(510)!=1005 || Kind(Word(511))!=0 || Value(Word(511))!=255 ||
                    Word(514)!=1013 || Kind(Word(515))!=2 || Value(Word(515))!=1048 ||
                    Word(519)!=1138 || Word(520)!=1121 || Kind(Word(516))!=0 || Kind(Word(521))!=0)
                    throw new InvalidDataException("Missing Matak treasury instruction.");
                TreasuryThreshold=Value(Word(516));
                TreasuryGrant=Value(Word(521));
            }
            bool opening=true;
            for (int i=1;i<4094 && Word(i)!=1019;i++)
            {
                if (Word(i)==1005) opening=false; // EVERY begins the repeating program.
                if (Word(i)!=1007) continue;
                int target=Word(i+1), source=Word(i+2);
                if (target>=512 || source>=512 || Kind(target)!=2 || Kind(source)!=0) continue;
                if (opening && Value(source)>0)
                {
                    int model=Value(target) switch {1001=>6,1002=>5,1003=>7,1004=>8,1035=>13,_=>0};
                    if (model!=0) RequestBuilding(model);
                    if (Value(target)==1020) PeoplePerBoat=Value(source);
                }
                var role=Value(target) switch {
                    1005=>UnitRole.Spy,1006=>UnitRole.Preacher,1007=>UnitRole.Warrior,1008=>UnitRole.Firewarrior,_=>UnitRole.Brave };
                if (role!=UnitRole.Brave)
                {
                    if (opening) openingTraining[(int)role]=Value(source);
                    developedTraining[(int)role]=Value(source);
                }
                var values=Value(target) switch { 1009=>projects,1010=>housing,_=>null };
                if (values!=null && !values.Contains(Value(source))) values.Add(Value(source));
            }
            if (projects.Count!=2 || housing.Count!=4 || PeoplePerBoat<=0)
                throw new InvalidDataException("Missing Inferno construction budget instructions.");
            ProjectLimit=projects[0]; SchoolProjectLimit=projects[1];
            HousePercentage=housing[0]; VillagePercentage=housing[1];
            SchoolPercentage=housing[2]; MilitaryPercentage=housing[3];
        }
    }

    public sealed partial class SimUnit
    {
        internal int VillageIdleTurns,NearbyWorkUntil;
        internal bool SeekingCamp;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<(SimUnit worker,DwellingSite site)> blueWorkRequests=new();

        private void UpdateVillageBudget(InfernoOpening plan)
        {
            int huts=0,farms=0;
            bool temple=false,fire=false,warrior=false,spy=false,dock=false,blueTemple=false;
            foreach (var site in dwellings)
            {
                if (site.Tribe==Tribe.Blue && site.Model==5 && site.Complete) blueTemple=true;
                if (site.Tribe!=plan.Owner || !site.Complete) continue;
                switch (site.Model)
                {
                    case 1: huts++; break;
                    case 3: farms++; break;
                    case 5: temple=true; break;
                    case 6: spy=true; break;
                    case 7: warrior=true; break;
                    case 8: fire=true; break;
                    case 13: dock=true; break;
                }
            }
            if (farms>8) plan.DevelopedTraining=true;
            if (blueTemple && !temple) plan.RequestBuilding(5);
            bool yellow=plan.Owner==Tribe.Chumara;
            if ((huts>3 || farms>0) && !fire)
            {
                plan.HousePercentage=plan.VillagePercentage;
                plan.RequestBuilding(8);
                plan.RequestBuilding(yellow ? 6 : 5);
            }
            if (fire && (yellow ? spy : temple))
            {
                plan.HousePercentage=plan.SchoolPercentage;
                plan.ProjectLimit=plan.SchoolProjectLimit;
                plan.RequestBuilding(7);
                if (yellow) plan.RequestBuilding(5);
                if (plan.Owner==Tribe.Matak) plan.RequestBuilding(13);
            }
            if (warrior && (yellow ? temple : plan.Owner==Tribe.Matak ? dock : fire))
                plan.HousePercentage=plan.MilitaryPercentage;
        }

        private bool HasAvailableProject(InfernoOpening plan)
        {
            int projects=plan.BoatyardSearch>=0 ? 1 : 0;
            foreach (var site in dwellings)
                if (site.Tribe==plan.Owner && !site.Complete && !site.IsGuardPost && !site.Dismantling) projects++;
            return projects<plan.ProjectLimit;
        }

        // Reserve the solid parts of proposed foundations before tracing a worker
        // from the tower to each door. The slipway remains navigable water.
        private bool KeepsVillageAccess(Tribe tribe,int model,int x,int z,int orientation)
        {
            // The optional access check protects local approaches. A
            // tower on a distant coast cannot be the entrance to town.
            var tower=dwellings.Find(site=>site.Tribe==tribe && site.Model==4 &&
                (!OnShores || CellDistance(site.X,site.Z,x,z)<=24*24));
            if (tower==null) return true;
            var reserved=new HashSet<int>();
            void Reserve(int buildingModel,int angle,int cx,int cz)
            {
                BuildingPlots.VisitFootprint(buildingModel,angle,(dx,dz)=>
                    reserved.Add(GridRoutes.Wrap(cz+dz,world.Size)*world.Size+GridRoutes.Wrap(cx+dx,world.Size)));
            }
            Reserve(model,orientation,x,z);
            foreach (var site in dwellings)
                if (!site.IsGuardPost && site.Construction.Stage<0) Reserve(site.PlanModel,site.Orientation,site.X,site.Z);

            var start=tower.Construction;
            bool Reachable(int tx,int tz) => GridRoutes.Find(world,start.ApproachX,start.ApproachZ,tx,tz,reserved:reserved)!=null;
            var door=TrainingHut.PlanApproach(model,orientation);
            if (!Reachable(GridRoutes.Wrap(x+door.x,world.Size),GridRoutes.Wrap(z+door.z,world.Size)))
                return false;
            foreach (var site in dwellings)
            {
                // The projected footprint can cut off adjacent entrances without
                // covering them. Check the buildings facing this group of plots.
                if (site.Tribe!=tribe || site.IsGuardPost || Math.Abs(GridRoutes.Delta(x,site.X,world.Size))>4 ||
                    Math.Abs(GridRoutes.Delta(z,site.Z,world.Size))>4) continue;
                if (!Reachable(site.Construction.ApproachX,site.Construction.ApproachZ)) return false;
            }
            return true;
        }

        private void AssignOpeningBuilders(DwellingSite site,bool requireRoute=false)
        {
            for(int open=2-site.WorkerCount;open>0;open--)
            {
                var hut=site.Construction;
                var person=requireRoute ? null : NearestFreeBuilder(site.Tribe,site.X,site.Z,allowResidents:true);
                // A nearer Brave can be stranded behind the roofs or across the inlet from a tower.
                bool towerPlan=site.Model==4 && hut.Stage<0;
                int x=towerPlan ? hut.X : hut.ApproachX,z=towerPlan ? hut.Z : hut.ApproachZ;
                if (requireRoute || site.Model==4 && person!=null && !CanReachCell(person,x,z))
                    person=NearestFreeBuilder(site.Tribe,x,z,allowResidents:true,requireRoute:true);
                if (person==null || !OrderBuild(person,site)) break;
            }
        }

        private void AdvanceVillageBuilders(InfernoOpening plan)
        {
            if ((TickNumber+(int)plan.Owner)%183==0) AssignRepairCrew(plan);
            foreach (var site in dwellings)
            {
                if (site.Tribe!=plan.Owner || site.IsGuardPost || site.Complete || site.Dismantling || site.Walls!=null) continue;
                int age=TickNumber-site.Construction.PlacedTurn;
                // A vacant plan still exists. Its paused two-worker request returns on
                // ages 186, 369, etc. in the original, even with several other plans live.
                if (site.WorkerCount<2 && (age==3 && (site.FrontierIndex>=0 || site.IsBoatyard) || age>3 && (age-3)%183==0)) AssignOpeningBuilders(site);
                // The separate GET_WOOD order went to pairs of Braves about 140 turns
                // after the shape appeared. Large schools sent a second pair about 128 later.
                if (age>=140 && ((age-140)&127)==0) SendTimberCarriers(site);
            }
        }

        private void AssignRepairCrew(InfernoOpening plan)
        {
            int projects=0;
            DwellingSite repair=null;
            SimUnit first=null;
            foreach (var site in dwellings)
            {
                if (site.Tribe!=plan.Owner || site.IsGuardPost || site.Complete || site.Dismantling) continue;
                if (site.WorkerCount>0) projects++;
                // An upgrade also has standing walls, but its residents handle that job.
                if (site.Walls==null || site.Walls.Destroyed || site.RepairLossTurn<site.CompletedTurn ||
                    site.WorkerCount>=2) continue;
                // Both tribes staffed the damaged Temple first. A settled crew or
                // an inaccessible entrance must leave the next school eligible.
                if (repair!=null && (repair.Model==5 || site.Model!=5)) continue;
                var hut=site.Construction;
                var worker=NearestFreeBuilder(plan.Owner,hut.ApproachX,hut.ApproachZ,allowResidents:true,requireRoute:true);
                if (worker==null) continue;
                repair=site;
                first=worker;
            }
            if (repair==null || repair.WorkerCount==0 && projects>=plan.ProjectLimit) return;
            if (OrderBuild(first,repair)) AssignOpeningBuilders(repair,requireRoute:true);
        }

        private void SendTimberCarriers(DwellingSite site)
        {
            var hut=site.Construction;
            int supplied=hut.Wood+(hut.DoorWood?.Wood ?? 0);
            foreach (var pile in woodSources)
                if (pile.IsLoose && pile.X==hut.ApproachX && pile.Z==hut.ApproachZ) supplied+=pile.Wood;
            foreach (var worker in enemies)
                if (worker.SupplySite==site || (worker.HutOrder==hut && (worker.Source!=null || worker.WoodCarrying!=0))) supplied+=100;
            for (int i=0;i<2 && supplied<hut.RequiredWood;i++)
            {
                var carrier=NearestFreeBuilder(site.Tribe,hut.ApproachX,hut.ApproachZ,allowResidents:true);
                if (carrier==null) break;
                var tree=FindWood(carrier,standingTreesOnly:true,destination:hut);
                if (tree==null || !CanReachCell(carrier,hut.ApproachX,hut.ApproachZ)) break;
                BeginTimberTrip(carrier,tree);
                carrier.SupplySite=site;
                supplied+=100;
            }
        }

        private bool AvailableForVillageWork(SimUnit person) =>
            person.Residence==null && person.HouseAlarmTurn<0 && !person.IsPanicking && !person.GroundShoved && !person.IsDying &&
            !person.HoldFromRecruitment && person.ListeningTo==null && person.CommandList==null && person.AfterFight==null &&
            person.GuardStation==null && !person.SteppingIntoPlace && !person.ClosingWithinCell && IsUnassignedBrave(person);

        private void CountIdleVillageTurn(SimUnit person)
        {
            if (!AvailableForVillageWork(person)) person.VillageIdleTurns=0;
            else if (person.VillageIdleTurns<(OnShores || person.Tribe==Tribe.Blue ? 258 : 257)) person.VillageIdleTurns++;
        }

        private void FindIdleVillageWork(InfernoOpening plan)
        {
            foreach (var person in enemies)
            {
                if (person.Tribe!=plan.Owner || person.VillageIdleTurns<=256 || !AvailableForVillageWork(person)) continue;
                person.VillageIdleTurns=FindVillageJob(person) ? 0 : 128;
            }
        }

        // Keep a recently released crew together without borrowing guards,
        // residents or people who have a queued destination. Stable plan order
        // breaks distance ties identically on every seat and during replay.
        private bool JoinNearbyPlan(SimUnit person,bool withTimber)
        {
            // A freed builder follows the same nearby work rule regardless
            // of who is issuing the tribe's orders.
            if(!IsFourTribeMatch || !OnShores && person.Tribe!=Tribe.Blue ||
                ArmageddonActive || person.IsPanicking || person.HoldFromRecruitment || person.HoldingGround ||
                person.GuardStation!=null || person.HouseAlarmTurn>=0 || person.Patrol!=null || person.CommandList is {} orders &&
                (orders.Index+1<orders.Steps.Length || orders.Current.Guard || orders.Current.Action!=FollowerAction.Timber))
                return false;
            DwellingSite next=null;
            float best=16*16;
            foreach(var site in dwellings)
            {
                if(site.Tribe!=person.Tribe || site.Complete || site.Dismantling || site.IsGuardPost ||
                    site.Walls!=null || site.WorkerCount>=site.DefaultBuilders)continue;
                float distance=CellDistance(person.X,person.Z,site.X,site.Z);
                if(distance>best || distance==best && next!=null)continue;
                var hut=site.Construction;
                if(withTimber)
                {
                    int supplied=hut.Wood+(hut.DoorWood?.Wood??0);
                    foreach(var builder in hut.Workers)
                        supplied+=builder.Source!=null?100:builder.WoodCarrying;
                    if(supplied>=hut.RequiredWood)continue;
                }
                if(!CanReachCell(person,hut.ApproachX,hut.ApproachZ))continue;
                next=site;best=distance;
            }
            if(next==null || !OrderBuild(person,next))return false;
            // A fresh load counts as the new crew member's first delivery.
            // Carry it to the construction point instead of dropping it for
            // another worker to find and pick up again.
            if(withTimber)person.BringingWoodToSite=false;
            return true;
        }

        private const int RestAfterIdle=90;
        private bool RestNearHome(SimUnit brave,bool returning=false)
        {
            if(brave.BirthHouse!=null || brave.DropWoodTurn>0 || brave.WoodCarrying!=0 ||
                brave.DepartingSchool!=null || brave.Patrol!=null || ArmageddonActive)return false;
            using var authority=As(brave.Tribe);
            float nearest=returning ? float.PositiveInfinity : 9*9;
            DwellingSite home=null;
            foreach(var site in dwellings)
            {
                if(site.Tribe!=brave.Tribe || !site.IsHouse || !site.Complete || site.Dismantling ||
                    site.Construction.SealedHouse || site.Occupants.Count>=site.Beds || site.Walls?.IsBurning(TickNumber)==true ||
                    RaiderAt(site)!=null)continue;
                float distance=CellDistance(brave.X,brave.Z,site.X,site.Z);
                if(distance>nearest || distance==nearest && home!=null)continue;
                var door=site.Construction;
                if(!CanReachCell(brave,door.ApproachX,door.ApproachZ))continue;
                home=site;nearest=distance;
            }
            return home!=null && (!returning && JoinNearbyPlan(brave,false) || OrderEnterDwelling(brave,home));
        }

        // Newly converted Braves can be far beyond the normal work radius.
        // Reserve a real job or a bed, respecting the land route and capacity.
        private bool SendRecruitHome(SimUnit brave)
        {
            using var actor=As(brave.Tribe);
            DwellingSite job=null;
            float nearest=float.PositiveInfinity;
            foreach(var site in dwellings)
            {
                if(site.Tribe!=brave.Tribe || site.Complete || site.IsGuardPost || site.Dismantling ||
                    site.WorkerCount>=site.DefaultBuilders || site.CollapseTurn>=0 || site.Construction.SealedHouse ||
                    site.Walls?.IsBurning(TickNumber)==true || RaiderAt(site)!=null)continue;
                var hut=site.Construction;
                float distance=CellDistance(brave.X,brave.Z,hut.ApproachX,hut.ApproachZ);
                if(distance>=nearest || !CanReachCell(brave,hut.ApproachX,hut.ApproachZ))continue;
                job=site;
                nearest=distance;
            }
            return job!=null && OrderBuild(brave,job) || RestNearHome(brave,returning:true);
        }

        private void FindConstructionWork(List<SimUnit> workers)
        {
            foreach (var brave in workers)
            {
                if(brave.SeekingCamp && brave.VillageIdleTurns%64==20 &&
                    AvailableForVillageWork(brave) && SendRecruitHome(brave))continue;
                if(brave.NearbyWorkUntil>=TickNumber && brave.VillageIdleTurns%12==4 &&
                    AvailableForVillageWork(brave) && JoinNearbyPlan(brave,false))continue;
                if(OnShores && brave.VillageIdleTurns>=RestAfterIdle && (brave.VillageIdleTurns-RestAfterIdle)%32==0 &&
                    AvailableForVillageWork(brave) && RestNearHome(brave))continue;
                if (!OnShores && brave.Tribe!=Tribe.Blue || brave.VillageIdleTurns<258 || !AvailableForVillageWork(brave)) continue;
                var site=FindVillageProject(brave);
                // On the original clock a failed scan leaves 128. Our idle counter includes
                // the following command turn. In an untouched game searches recur every 128 turns.
                brave.VillageIdleTurns=130;
                if (site!=null) blueWorkRequests.Add((brave,site));
            }
            // Six simultaneously idle Braves can all choose a small hut. With staggered
            // searches the fifth sees the first four already at work and passes it by.
            foreach (var request in blueWorkRequests)
                if (OrderBuild(request.worker,request.site)) request.worker.VillageIdleTurns=0;
            blueWorkRequests.Clear();
        }

        private DwellingSite FindVillageProject(SimUnit person)
        {
            int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
            if (world.Buildings.Contains(x,z)) return null;
            bool blue=OnShores || person.Tribe==Tribe.Blue;
            int radius=blue ? 16 : 48;
            foreach (var site in dwellings)
            {
                if (site.Tribe!=person.Tribe || site.Complete || site.Walls!=null || site.Dismantling ||
                    site.IsGuardPost || site.WorkerCount>=(blue ? site.DefaultBuilders : site.BuilderCapacity) ||
                    CellDistance(x,z,site.X,site.Z)>radius*radius) continue;
                var hut=site.Construction;
                if (CanReachCell(person,hut.ApproachX,hut.ApproachZ)) return site;
            }
            return null;
        }

        private bool FindVillageJob(SimUnit person)
        {
            var project=FindVillageProject(person);
            if (project!=null && OrderBuild(person,project)) return true;
            int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
            // The housing list follows the order of standing foundations. In the
            // stock village a later-marked house can raise its walls first.
            DwellingSite home=null;
            foreach (var site in dwellings)
            {
                if (site.Tribe!=person.Tribe || !site.IsHouse || !site.Complete || site.Dismantling ||
                    site.Occupants.Count>=site.Beds || CellDistance(x,z,site.X,site.Z)>16*16 ||
                    home!=null && home.Construction.FoundationReadyTurn<=site.Construction.FoundationReadyTurn)
                    continue;
                home=site;
            }
            return home!=null && OrderEnterDwelling(person,home);
        }
    }
}
