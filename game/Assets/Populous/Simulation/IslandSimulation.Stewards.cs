using System;

namespace PopulousRemake
{
    // The computer sends ordinary orders. It cannot mint wood, population,
    // mana, buildings or shrine rewards. A takeover uses the same rules.
    public sealed partial class IslandSimulation
    {
        private ShoreSteward[] stewards;

        private void StartStewards()
        {
            stewards=new ShoreSteward[TribeSlots];
            // The controller can see its own torch thrown. An enemy
            // inspection or a hidden enemy order tells it nothing.
            SpyLitFire+=p=>stewards[(int)p.Tribe]?.SpyReachedTarget();
            for(int i=0;i<TribeSlots;i++)
                if(Shores[i].Computer)SetSteward((Tribe)i,Shores[i].Player);
        }

        internal bool SetSteward(Tribe seat,ShorePlayer role)
        {
            if(!OnShores || !Shores.Playing(seat) || TribeDefeated(seat) ||
                role is <ShorePlayer.Human or >ShorePlayer.Brutal)return false;
            if(StewardOf(seat)==role)return true;
            stewards[(int)seat]=role==ShorePlayer.Human ? null : new ShoreSteward(this,seat,role);
            return true;
        }

        internal ShorePlayer StewardOf(Tribe seat) => stewards[(int)seat]?.Level ?? ShorePlayer.Human;
        internal (int started,int attacks,int casts,int pupils) StrategyOf(Tribe seat)
        {
            var ai=stewards[(int)seat];
            return ai==null ? default : (ai.FirstRaid,ai.Raids,ai.Casts,ai.Pupils);
        }

        private void AdvanceStewards()
        {
            if(SkirmishEnded || ArmageddonActive)return;
            for(int i=0;i<TribeSlots;i++)
            {
                var computer=stewards[i];
                if(computer==null || computer.NextDecision>TickNumber || TribeDefeated((Tribe)i))continue;
                using var authority=As((Tribe)i);
                computer.Think();
            }
        }

        private sealed partial class ShoreSteward
        {
            internal readonly ShorePlayer Level;
            private readonly IslandSimulation sim;
            private readonly Tribe seat;
            private readonly int skill;
            private int campSlot;
            private bool Brutal=>Level==ShorePlayer.Brutal;
            private (int x,int z) home;
            private readonly int[] schools=new int[16],roles=new int[7];
            private int nextTown,nextPlan,nextSchool,nextPrayer,nextRaid,nextHit,nextSpell;
            private int population,homes,projects,townBraves;
            // Keep a core building crew and a resident for each home.
            // Only Braves working near the camp count toward this reserve.
            private int HomeCrew=>Math.Min(15,6+homes);
            private bool opening=true,praying;
            private Tribe opponent=Tribe.Neutral;
            private int turn=>sim.TickNumber;
            private SimUnit leader=>sim.Leader;
            private System.Collections.Generic.List<SimUnit> ours=>sim.Followers;
            private System.Collections.Generic.List<SimUnit> others=>sim.Others;
            internal int NextDecision,FirstRaid,Raids,Casts,Pupils;

            internal ShoreSteward(IslandSimulation world,Tribe seat,ShorePlayer level)
            {
                sim=world;
                this.seat=seat;
                campSlot=sim.Shores[seat].Start;
                Level=level;
                skill=Math.Min(2,(int)level-(int)ShorePlayer.Easy);
                home=sim.Shores.Map.Camp(campSlot);
                repertoire=ChooseRepertoire();
                NextDecision=turn+1+(int)seat;
                nextPlan=turn+(2-skill)*54;
                nextRound=turn+84+(campSlot*41+sim.Shores.Seed)%84;
                nextPrayer=turn+1540-skill*420+(campSlot*37)%130;
                nextRaid=turn+(Brutal?1020:2500-skill*644)+campSlot*6;
                if(turn>0)
                {
                    nextPrayer=turn+380;
                    nextRaid=turn+480;
                }
            }

            internal void Think()
            {
                NextDecision=turn+(Brutal ? 6 : skill==0 ? 42 : skill==1 ? 23 : 12);
                if(opening)
                {
                    sim.SetAllSpellCharging(false,false);
                    sim.SetSpellCharging(2,true);
                    sim.SetSpellCharging(17,true);
                    opening=false;
                }
                Census();
                FindRefuge();
                CheckVisitors();
                CheckPilgrims();
                var threat=TownThreat();
                bool airRaid=GuardTheSky();
                if(turn>=nextTown)
                {
                    if(!Naval && !AirFront)ReturnIdleBalloons();
                    if(skill==2)Survey();
                    if(Brutal && threat==null && !airRaid)CheckOutliers();
                }
                // Reserve a prayer party before the builders take every Brave.
                if(skill==2 && threat==null && !airRaid)VisitShrine();
                EndWatch(threat!=null || airRaid);
                if(turn>=nextTown)
                {
                    nextTown=turn+88-skill*26;
                    // Give the first recruits a place before the building
                    // crews take every available Brave. Later, rebuild first.
                    bool recruitFirst=skill==2 && turn<2800;
                    if(recruitFirst)Train();
                    GrowTown();
                    if(!recruitFirst)Train();
                    StaffHomes();
                    ChooseRunes();
                }
                if(threat!=null || airRaid)
                {
                    if(threat!=null)Protect(threat);
                    RecallDefenders();
                }
                else
                {
                    PlanCrossing();
                    if(AirFront)FlyPastFront();
                    if(skill!=2)VisitShrine();
                    SendColumn();
                }
                if(turn>=nextHit)
                {
                    nextHit=turn+116-skill*31;
                    if(threat==null && !airRaid)SendSpy();
                    OrdersAtFront();
                }
                if(leader.IsAlive && turn>=nextSpell)PlayShaman(threat);
                if(threat==null && !airRaid)VisitCamp();
            }

            private void Census()
            {
                Array.Clear(roles,0,roles.Length);
                Array.Clear(schools,0,schools.Length);
                homes=projects=population=townBraves=0;
                praying=false;
                foreach(var p in ours)
                {
                    if(!p.IsAlive || p.IsGhost)continue;
                    population++;
                    roles[(int)p.Role]++;
                    if(p.Role==UnitRole.Brave && (!Naval && !Brutal || p.Boat==null && p.BoardingBoat==null &&
                        (!Brutal || !sim.HasWorshipOrder(p)) &&
                        OnBank(p,home) && sim.CellDistance(p.X,p.Z,home.x,home.z)<=24*24))townBraves++;
                    if(sim.HasWorshipOrder(p))praying=true;
                }
                foreach(var site in sim.dwellings)
                {
                    if(site.Tribe!=seat || site.IsGuardPost || site.Dismantling || !InTown(site))continue;
                    // The hull can outlast the shore at its door. An isolated
                    // ruin must not fill the harbour or the last project slot.
                    if(site.IsBoatyard && site.Walls!=null && !SupplyRoute(site))continue;
                    if(site.IsHouse)homes++;
                    else if(site.Model<schools.Length)schools[site.Model]++;
                    if(!site.Complete)projects++;
                }
            }

            private bool Usable(SimUnit p) => p.IsAlive && !p.IsDying && !p.IsAirborne && !p.GroundShoved &&
                !p.IsPanicking && !p.InCombat && !p.IsDrowning && !p.OrderSuspended && p.Boat==null &&
                p.DoorwayClashTurn<0 && p.DepartingSchool==null && p.BirthHouse==null;

            private bool Free(SimUnit p) => Usable(p) && !p.IsGhost && !p.HasAttackOrder &&
                !p.HasDestination && p.BoardingBoat==null && !p.ManualTimber && p.WoodCarrying==0 &&
                !p.HasPreachOrder && p.SermonStart<0 && p.GuardedShaman==null && p.CommandList==null &&
                !sim.HasWorshipOrder(p) && (p.HutOrder==null || p.Sheltered && p.Residence?.IsHouse==true);

            private SimUnit FindWorker(int x,int z,bool recall=true,bool outerBeach=false)
            {
                float closest=outerBeach ? 32*32 : 225;
                SimUnit chosen=null;
                foreach(var p in ours)
                {
                    if(p.Role!=UnitRole.Brave || !Free(p) || !recall && p.Sheltered)continue;
                    float score=sim.CellDistance(p.X,p.Z,x,z);
                    if(p.Sheltered)score+=90;
                    if(score>=closest || !sim.CanReachCell(p,x,z))continue;
                    chosen=p;
                    closest=score;
                }
                return chosen;
            }

            // Tiers add population capacity and a more varied army, while all
            // four train and fight. Re-evaluate after a lost building.
            private int NeededBuilding()
            {
                // Outside our original borders only a completed tower can
                // claim the first plot. Put it on the path to the beach.
                if(Relocated && schools[4]==0)return 4;
                // On land, grow the workforce before committing it to
                // schools. At sea, train the first escort during construction.
                int beforeSchools=Brutal ? (Naval ? 0 : 4) : 2;
                if(homes<beforeSchools)return 1;
                if(skill==2 && schools[5]==0)return 5;
                if(Brutal)
                {
                    if(schools[8]==0)return 8;
                    if(homes<2)return 1;
                    if(Naval && schools[13]+schools[15]==0 && turn>=airliftUntil)return 13;
                    if(schools[4]==0)return 4;
                }
                if(schools[7]==0 && (!Brutal || NeedMeleeScreen()))return 7;
                if(Naval && turn<airliftUntil && schools[15]==0)return 15;
                if(Naval && schools[13]==0 && schools[15]==0)return 13;
                // Easy teaches two jobs before adding its final school.
                // A port still comes first when there is no path over land.
                if(skill==0 && schools[SecondSchool]==0)return SecondSchool;
                if(skill==1 && schools[5]==0)return 5;
                if(homes<3)return 1;
                if(skill==0 && schools[SecondSchool==5?8:5]==0)return SecondSchool==5?8:5;
                if(skill>=1 && schools[8]==0)return 8;
                if(schools[4]==0)return 4;
                if(homes<4+skill)return 1;
                // Leave the timber and builders for the second tower
                // and housing until the camp can train an infiltrator.
                if(skill==2 && schools[6]==0 && (!Brutal || ReadyForSpy()))return 6;
                if(skill==2 && schools[4]<2)return 4;
                if(homes<5+skill*2 && population+6>=sim.HousingCapacity(seat))return 1;
                if(ReserveAir && schools[15]==0)return 15;
                return 0;
            }

            // Leave cross streets between the house clusters and a clear
            // approach to the inner shore. The next pass tries the side plots.
            private static readonly (int x,int z)[] plots={
                (-6,2),(0,-6),(7,2),(-6,-3),(6,-3),(-1,6),(4,6),(-5,6),
                (1,10),(-10,0),(10,0),(-10,5),(9,5),(4,-7),(-5,-7),
                (-6,10),(6,10),(11,-3),(-11,-4),(0,14),(-3,13),(5,14)
            };

            private DwellingSite LayPlan(int model)
            {
                if(model==13)
                {
                    var yard=PlanHarbour();
                    if(yard!=null)return yard;
                    // A ruined waterfront may have no legal launch at all.
                    // Build a balloon workshop on dry land and fly the gap.
                    model=15;
                }
                int first=model==4 ? (Relocated?1:5) : model==7 ? 2 : 0;
                for(int n=0;n<plots.Length;n++)
                {
                    var plot=plots[(n+first)%plots.Length];
                    var p=sim.Shores.Map.Camp(campSlot,plot.x,plot.z);
                    for(int i=0;i<4;i++)
                    {
                        int orientation=(sim.Shores.Map.Seaward(campSlot)+i+(plot.z>=0 ? 2 : 0))&3;
                        if(Naval && schools[13]>0)
                        {
                            var door=TrainingHut.PlanApproach(model,orientation);
                            if(SharedDoor(GridRoutes.Wrap(p.x+door.x,design.Size),
                               GridRoutes.Wrap(p.z+door.z,design.Size),model))continue;
                        }
                        var site=sim.PlaceSettlementPlan(seat,model,p.x,p.z,orientation,preserveVillageAccess:!Relocated);
                        if(site!=null)return site;
                    }
                }
                // A storm can strand the village with no functioning
                // beach and all our usual inland plots taken.
                if(model==15 && (Naval || AirFront) && turn>1800 && schools[15]==0)
                    return FindBalloonSite();
                return null;
            }

            private void GrowTown()
            {
                if((!Naval || townBraves>0) && turn>=nextPlan && projects<(Brutal ? 6 : skill==0 ? 1 : 2))
                {
                    int model=NeededBuilding();
                    if(model!=0)
                    {
                        bool started=LayPlan(model)!=null;
                        nextPlan=turn+(started ? 180-65*skill : 225);
                    }
                    else if(Naval && schools[15]>0 && schools[13]==0 && townBraves>=5 &&
                        turn>=airliftUntil && turn>=nextHarbour)
                    {
                        // The coast can open up after we resort to flying.
                        // Survey it occasionally without delaying other work.
                        nextHarbour=turn+120*TicksPerSecond;
                        PlanHarbour();
                    }
                }
                foreach(var site in sim.dwellings)
                {
                    if(site.Tribe!=seat || !InTown(site) || site.IsGuardPost || site.Complete || site.Dismantling ||
                        site.IsBoatyard && site.Walls!=null && !SupplyRoute(site))continue;
                    var hut=site.Construction;
                    int crew=site.IsHouse ? 3 : 4+skill;
                    for(int open=crew-hut.WorkerCount;open>0;open--)
                    {
                        var worker=FindWorker(hut.ApproachX,hut.ApproachZ,outerBeach:site.IsBoatyard || site.IsBalloonHut);
                        if(worker==null || !sim.OrderBuild(worker,site))break;
                    }
                }
            }

            private void Train()
            {
                if(turn<nextSchool || townBraves<4+Math.Min(3,projects) || Brutal && turn>2600 && townBraves<=HomeCrew)return;
                DwellingSite school=null;
                int best=0;
                foreach(var site in sim.dwellings)
                {
                    var role=site.TrainingRole;
                    if(site.Tribe!=seat || !InTown(site) || !site.Complete || !role.HasValue || site.Dismantling ||
                        site.Construction.Trainee!=null || site.Construction.QueuedCount>0)continue;
                    int count=roles[(int)role.Value];
                    int desire=TrainingPriority(role.Value,count);
                    if(desire<=best)continue;
                    best=desire;
                    school=site;
                }
                if(school==null)return;
                var recruit=FindWorker(school.Construction.ApproachX,school.Construction.ApproachZ);
                if(recruit==null || !sim.OrderTrain(recruit,school))return;
                if(Brutal && school.TrainingRole==UnitRole.Spy)
                    nextSpy=turn+6*60*TicksPerSecond;
                Pupils++;
                // Brutal can enrol at another idle school on the next
                // town review. The training time and mana fee are unchanged.
                nextSchool=turn+(Brutal ? 36 : 220-74*skill);
            }

            private void StaffHomes()
            {
                foreach(var site in sim.dwellings)
                {
                    if(site.Tribe!=seat || !InTown(site) || !site.Complete || site.Dismantling)continue;
                    if(Naval && (site.IsBoatyard || site.IsBalloonHut))StaffHarbour(site);
                    else if(site.IsBalloonHut && AirFront)StaffBalloonHut(site);
                    if(site.IsHouse && site.Occupants.Count<site.Beds)
                    {
                        var person=FindWorker(site.Construction.ApproachX,site.Construction.ApproachZ,false);
                        if(person!=null)sim.OrderEnterDwelling(person,site);
                    }
                    if(site.Model==4 && site.Occupants.Count==0)
                    {
                        if(BeginWatch(site))continue;
                        foreach(var person in ours)
                            if(person.Role==UnitRole.Firewarrior && Free(person) &&
                                sim.OrderEnterDwelling(person,site))break;
                    }
                }
            }
        }
    }
}
