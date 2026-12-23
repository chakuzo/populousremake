namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            private int nextRefuge;
            private SimBoat tender;
            private int pickupUntil;

            // A Shaman can survive a landing on a cleared island, or
            // return to her birth circle after the village has moved.
            // Do not call her back while she is fighting on the front.
            private bool NeedsPickup()
            {
                if(!leader.IsAlive || leader.Boat!=null || leader.BoardingBoat!=null ||
                    !Rival(opponent) || OnBank(leader,home) || OnBank(leader,RaidGoal(opponent)))return false;
                // A passenger waiting at the party's shrine already has
                // a ferry. Let the prayer crew reclaim it together.
                int shore=Sector(leader.X,leader.Z);
                if(praying && shore<0)
                {
                    var altar=shore==-1?sim.AngelHead:sim.VolcanoHead;
                    if(altar.Attending(seat)>0)return false;
                }
                return !AtRisk() && !leader.InGuardTower;
            }

            private bool collectingParty;
            private int nextRescue,boardingUntil,partyShore;

            // If their old boat has gone, bring back the survivors
            // of a landing rather than leaving empty homes behind.
            private bool Stranded(SimUnit p,int shore)=>p.IsAlive && !p.IsInsideHut && Free(p) &&
                Sector(p.X,p.Z)==shore && p.SabotageTarget==null && p.DisguiseReady<0;

            private SimUnit FindSurvivors()
            {
                if(!Brutal || Raids<4 || turn<nextRescue || !Rival(opponent))return null;
                nextRescue=turn+420;
                bool ready=false;
                foreach(var boat in sim.boats)
                    if(boat!=transport && AvailableAtPort(boat) && boat.CanEmbark(seat) && boat.Route==null)
                    {ready=true;break;}
                if(!ready)return null;
                var goal=RaidGoal(opponent);
                int port=Sector(home.x,home.z),beach=Sector(goal.x,goal.z);
                int largest=0;
                SimUnit choice=null;
                foreach(var p in ours)
                {
                    int shore=Sector(p.X,p.Z);
                    if(shore==port || shore==beach || !Stranded(p,shore) ||
                       shore==-1 && AvailableTotem(sim.AngelHead) || shore==-2 && AvailableTotem(sim.VolcanoHead))continue;
                    int count=0;
                    foreach(var q in ours)
                        if(sim.DistanceSquared(p,q)<=256 && Stranded(q,shore))count++;
                    if(count<=largest)continue;
                    // Leave a working colony staffed.
                    bool unsafeBeach=false;
                    foreach(var site in sim.dwellings)
                        if(site.Tribe==seat && !site.IsGuardPost && !site.Dismantling &&
                           sim.CellDistance(p.X,p.Z,site.X,site.Z)<225){unsafeBeach=true;break;}
                    foreach(var e in others)
                        if(InSight(e) && sim.DistanceSquared(p,e)<196){unsafeBeach=true;break;}
                    if(unsafeBeach)continue;
                    largest=count;
                    choice=p;
                }
                return choice;
            }

            private bool SaveSurvivors()
            {
                if(tender.Route!=null)return true;
                if(boardingUntil==0)boardingUntil=turn+480;
                int seats=tender.Capacity-tender.Passengers.Count;
                int shore=partyShore;
                foreach(var p in ours)
                    if(p.BoardingBoat==tender)seats--;
                if(turn<boardingUntil && seats>0)
                    foreach(var p in ours)
                    {
                        if(!Stranded(p,shore) || sim.CellDistance(tender.X,tender.Z,p.X,p.Z)>48*48 ||
                            !sim.OrderBoard(p,tender))continue;
                        if(--seats<=0)break;
                    }
                if(turn<boardingUntil)
                    foreach(var p in ours)if(p.BoardingBoat==tender)return true;
                ReturnHome(tender);
                return false;
            }

            private bool ContinuePickup()
            {
                if(!Stocked(tender) || turn>=pickupUntil)return false;
                if(collectingParty)return SaveSurvivors();
                if(leader.Boat==tender)
                {
                    if(!ReturnHome(tender))airliftUntil=turn+6*60*TicksPerSecond;
                    return false;
                }
                if(leader.BoardingBoat==tender)return true;
                if(!NeedsPickup() || !tender.CanEmbark(seat))return false;
                if(tender.Route!=null || !Free(leader) || sim.IsShamanCasting)return true;
                if(sim.OrderBoard(leader,tender))return true;
                if(!tender.IsBalloon)airliftUntil=turn+6*60*TicksPerSecond;
                return false;
            }

            // An alarm can stop launches, but an existing rescue
            // still needs its boarding and homeward orders.
            private void FinishPickup()
            {
                if(tender==null || ContinuePickup())return;
                tender=null;
                collectingParty=false;
                pickupUntil=turn+240;
            }

            private void CollectSurvivors()
            {
                FinishPickup();
                if(tender!=null || turn<pickupUntil)return;
                var traveller=NeedsPickup() ? leader : FindSurvivors();
                if(traveller==null || traveller==leader && (!Free(leader) || sim.IsShamanCasting))return;
                pickupUntil=turn+144;

                // A new bridge or the party's old ferry can save a trip.
                if(sim.CanReachCell(traveller,home.x,home.z) && sim.OrderMove(traveller,home.x,home.z))return;
                FindFerry(traveller);
                if(traveller.BoardingBoat!=null)return;
                int x=GridRoutes.Nearest(traveller.X,design.Size);
                int z=GridRoutes.Nearest(traveller.Z,design.Size);
                foreach(var boat in sim.boats)
                {
                    if(boat==transport || !AvailableAtPort(boat) || !boat.CanEmbark(seat) ||
                        boat.Route!=null || !sim.OrderBoatMove(boat,x,z))continue;
                    collectingParty=traveller!=leader;
                    partyShore=Sector(traveller.X,traveller.Z);
                    boardingUntil=0;
                    tender=boat;
                    pickupUntil=turn+6*60*TicksPerSecond;
                    return;
                }
            }

            // A tribe can lose every builder on its original coast while
            // landing a party on another. Only the planner's centre moves.
            // Homes, cargo, people, mana and the rebirth circle stay put.
            private bool Relocated=>campSlot!=sim.Shores[seat].Start;
            // A camp can move back to its original coast. A remote
            // workshop still belongs to us, but cannot service this port.
            private bool InTown(DwellingSite site) => !Naval ||
                sim.CellDistance(site.X,site.Z,home.x,home.z)<=24*24 &&
                Sector(site.X,site.Z)==Sector(home.x,home.z);

            private bool CanSettle(SimUnit p) => p.Role==UnitRole.Brave && !p.Sheltered &&
                !p.IsGhost && Usable(p) && p.BoardingBoat==null && !sim.HasWorshipOrder(p) &&
                (Free(p) || p.BuildingTarget!=null);

            // The main island can recover after a landing party has
            // claimed a refuge. Check its actual workforce before
            // spending the rest of the match on an empty beach.
            private bool ReclaimCapital()
            {
                if(!Relocated)return false;
                int origin=sim.Shores[seat].Start;
                int needed=System.Math.Max(8,2*townBraves+2);
                if(roles[(int)UnitRole.Brave]<townBraves+needed)return false;
                var capital=design.Camp(origin);
                foreach(var worker in ours)
                {
                    if(worker.Role!=UnitRole.Brave || !worker.IsAlive || worker.IsGhost ||
                        worker.Boat!=null || sim.HasWorshipOrder(worker) || !OnBank(worker,capital) ||
                        sim.CellDistance(worker.X,worker.Z,capital.x,capital.z)>24*24)continue;
                    if(--needed==0)return true;
                }
                return false;
            }

            // A village with a school can train an escort and build its
            // own dock. Prefer an existing harbour with enough workers.
            private int? StaffedVillage(bool harbour)
            {
                int best=7;
                int? choice=null;
                for(int i=0;i<design.Capacity;i++)
                {
                    if(i==campSlot)continue;
                    var land=design.Camp(i);
                    bool ready=false;
                    foreach(var site in sim.dwellings)
                    {
                        if(site.Tribe!=seat || !site.Complete || site.Dismantling ||
                           Sector(site.X,site.Z)!=Sector(land.x,land.z) ||
                           sim.CellDistance(site.X,site.Z,land.x,land.z)>24*24)continue;
                        ready=harbour
                            ? (site.IsBoatyard || site.IsBalloonHut) && SupplyRoute(site,land)
                            : site.TrainingRole.HasValue &&
                              RoundTrip(land,site.Construction.ApproachX,site.Construction.ApproachZ);
                        if(ready)break;
                    }
                    if(!ready)continue;
                    int crew=0;
                    foreach(var p in ours)
                        if(p.Role==UnitRole.Brave && Free(p) && OnBank(p,land) &&
                           sim.CellDistance(p.X,p.Z,land.x,land.z)<=24*24 && sim.CanReachCell(p,land.x,land.z))crew++;
                    if(crew<=best)continue;
                    best=crew;
                    choice=i;
                }
                return choice;
            }

            // A landing party may have set up inside a former enemy village.
            // Ordinary raids rally at home in that case. Clear the remaining
            // roof with a small detail and leave builders at work.
            private void SecureRefuge()
            {
                if(!Relocated)return;
                foreach(var site in sim.dwellings)
                {
                    if(!site.Complete || site.IsGuardPost || site.Dismantling || !Rival(site.Tribe) ||
                        site.AssaultTarget?.Destroyed!=false || sim.CellDistance(home.x,home.z,site.X,site.Z)>=196)continue;
                    int needed=3;
                    foreach(var p in ours)
                        if(p.IsAlive && p.BuildingTarget==site.AssaultTarget && --needed==0)return;
                    foreach(var p in ours)
                    {
                        if(p.Role is not (UnitRole.Warrior or UnitRole.Firewarrior) || !Free(p) || p.IsInsideHut ||
                            sim.CellDistance(p.X,p.Z,home.x,home.z)>=196 ||
                            !sim.CanReachCell(p,site.Construction.ApproachX,site.Construction.ApproachZ))continue;
                        if(sim.BeginBuildingAttack(p,site.AssaultTarget,true) && --needed==0)return;
                    }
                    if(needed<3)return;
                }
            }

            private void FindRefuge()
            {
                if(!Naval || turn<1200)return;
                if(townBraves>0)
                {
                    if((Relocated || townBraves<4) && turn<nextRefuge)return;
                    nextRefuge=turn+360;
                    if(ReclaimCapital())SetCapital(sim.Shores[seat].Start);
                    else if(townBraves<4 && roles[(int)UnitRole.Brave]>=townBraves+8)
                    {
                        int? village=StaffedVillage(harbour:true) ?? StaffedVillage(harbour:false);
                        if(village.HasValue)SetCapital(village.Value);
                    }
                    return;
                }
                if(turn<nextRefuge || roles[(int)UnitRole.Brave]==0)return;
                nextRefuge=turn+240;
                // A follower on the other side of a district boundary
                // may still be able to walk home, especially after a bridge.
                bool recalled=false;
                foreach(var p in ours)
                {
                    if(!CanSettle(p) || !sim.CanReachCell(p,home.x,home.z))continue;
                    if(sim.OrderMove(p,home.x,home.z))recalled=true;
                }
                if(recalled)return;

                int choice=-1;
                float best=float.MinValue;
                for(int i=0;i<design.Capacity;i++)
                {
                    if(i==campSlot)continue;
                    var land=design.Camp(i);
                    int island=Sector(land.x,land.z);
                    int crew=0;
                    float closest=float.MaxValue;
                    foreach(var p in ours)
                    {
                        if(!CanSettle(p) || Sector(p.X,p.Z)!=island)continue;
                        float d=sim.CellDistance(p.X,p.Z,land.x,land.z);
                        if(d>40*40 || !sim.CanReachCell(p,land.x,land.z))continue;
                        crew++;
                        if(d<closest)closest=d;
                    }
                    if(crew==0)continue;
                    // Prefer a beach with several workers and no visible
                    // opponents. A captured island can also be viable.
                    float score=crew*160-closest;
                    foreach(var enemy in others)
                        if(InSight(enemy) && sim.CellDistance(enemy.X,enemy.Z,land.x,land.z)<225)score-=300;
                    if(score<=best)continue;
                    choice=i;
                    best=score;
                }
                if(choice<0)return;
                SetCapital(choice);
            }

            private void SetCapital(int choice)
            {
                campSlot=choice;
                home=design.Camp(choice);
                nextRefuge=turn+1800;
                nextPlan=nextTown=nextCrossing=turn;
                nextHarbour=airliftUntil=0;
                if(transport!=null && !InPort(transport))transport=null;
                for(int i=flotilla.Count-1;i>=0;i--)
                    if(!InPort(flotilla[i]))flotilla.RemoveAt(i);
                foreach(var p in ours)
                {
                    if(!CanSettle(p) || !OnBank(p,home) || !sim.CanReachCell(p,home.x,home.z))continue;
                    if(sim.CellDistance(p.X,p.Z,home.x,home.z)>64 || p.HasAttackOrder)
                        sim.OrderMove(p,home.x,home.z);
                }
                Census();
            }
        }
    }
}
