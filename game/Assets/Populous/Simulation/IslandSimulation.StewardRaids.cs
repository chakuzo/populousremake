using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            private bool VisibleEnemy(SimUnit person) => person.IsAlive && !person.IsDying && !person.IsInvisible &&
                !person.IsInsideHut && !person.IsDrowning && !sim.Allied(person.Tribe,seat) &&
                !person.IsDisguised;

            private bool Rival(Tribe other) => sim.Shores.Hostile(seat,other) && !sim.TribeDefeated(other);

            // An order to attack a house is private until its owner
            // can see the raider working on the wall.
            private bool AtOurWall(SimUnit person)=>person.AtBuilding && person.BuildingTarget?.Owner==seat;

            private SimUnit TownThreat()
            {
                SimUnit target=null;
                float best=144;
                foreach(var person in others)
                {
                    if(!VisibleEnemy(person) || person.Boat!=null)continue;
                    float d=sim.CellDistance(person.X,person.Z,home.x,home.z);
                    if(d>144)continue;
                    if(AtOurWall(person))d-=75;
                    if(person.Role==UnitRole.Shaman)d-=35;
                    if(d>=best)continue;
                    best=d;target=person;
                }
                return target;
            }

            private void Protect(SimUnit intruder)
            {
                int wanted=AtOurWall(intruder) ? 4 : 3;
                int sent=0;
                foreach(var person in ours)
                    if(person.IsAlive && (person.AttackTarget==intruder || person.SermonTarget==intruder))sent++;
                // Respond with trained defenders before calling out the
                // residents. Feeding Braves to a Priest only grows his side.
                for(int pass=0;pass<2 && sent<wanted;pass++)
                foreach(var person in ours)
                {
                    if((person.Role==UnitRole.Brave)!=(pass==1) ||
                       intruder.Role==UnitRole.Preacher && person.Role is UnitRole.Brave or UnitRole.Warrior ||
                       sent>=wanted || !Usable(person) || person.HasAttackOrder ||
                       person.HasPreachOrder || person.SermonStart>=0 ||
                        person.InGuardTower || person.HutOrder?.Trainee==person || sim.HasWorshipOrder(person) ||
                        sim.CellDistance(person.X,person.Z,home.x,home.z)>225)continue;
                    if(person.Role==UnitRole.Spy)
                    {
                        // Keep an infiltrator under cover while somebody else can
                        // defend. A last sentry in camp should stand and fight.
                        if(roles[(int)UnitRole.Spy]!=population || !Free(person) || person.DisguiseReady>=0)continue;
                        if(person.IsDisguised)sim.OrderDisguise(person,seat);
                        else March(person,GridRoutes.Nearest(intruder.X,design.Size),GridRoutes.Nearest(intruder.Z,design.Size));
                        continue;
                    }
                    if(person.Role==UnitRole.Brave && person.HutOrder!=null && !person.Sheltered)continue;
                    if(person.IsInsideHut && !sim.ReleaseSettlementOccupant(person.Residence,person))continue;
                    if(sim.OrderAttack(person,intruder))sent++;
                }
                // A Shaman can break a sermon even when every other
                // defender is listening. Don't leave her waiting for a
                // long Lightning charge with an undefended camp.
                if((sent==0 || intruder.Role==UnitRole.Preacher) && Usable(leader) &&
                   !leader.HasAttackOrder && leader.BoardingBoat==null && !sim.IsShamanCasting &&
                   sim.DistanceSquared(leader,intruder)<=144 && !leader.InGuardTower &&
                   (intruder.Role==UnitRole.Preacher || population<=2) &&
                   sim.OrderAttack(leader,intruder))return;
                if(Usable(leader) && OnBank(leader,home) && sim.CellDistance(leader.X,leader.Z,home.x,home.z)>196 &&
                    !leader.HasDestination)sim.OrderMove(leader,home.x,home.z);
            }

            private int nextRecall;

            private void CheckPilgrims()
            {
                if(!design.Totems || design.SeaTotems || turn<nextRecall)return;
                nextRecall=turn+120;
                bool leaveAngel=RecallPrayer(sim.AngelHead,ref angelShort);
                bool leaveVolcano=RecallPrayer(sim.VolcanoHead,ref volcanoShort);
                if(!praying)return;
                foreach(var p in ours)
                {
                    var head=sim.ShrineOrder(p);
                    if(head==null || !Usable(p) || p.HasAttackOrder)continue;
                    bool failed=head==sim.AngelHead ? leaveAngel : leaveVolcano;
                    bool stranded=p.IsWaitingForRoute && !sim.CanReachCell(p,p.GoalX,p.GoalZ);
                    if(!failed && !stranded && population>4)continue;
                    if(!sim.OrderStop(p))continue;
                    if(sim.CanReachCell(p,home.x,home.z))sim.OrderMove(p,home.x,home.z);
                    nextPrayer=Math.Max(nextPrayer,turn+360);
                }
            }

            private bool AvailableTotem(StoneHead head) => head!=null && !head.Depleted && !sim.HoldsReward(seat,head);

            internal void RevisitTotem(int model)
            {
                shrineTried=0;
                if(model==EightShores.Angel)angelShort=0;else volcanoShort=0;
                nextPrayer=Math.Min(nextPrayer,turn+45+campSlot*5);
            }

            private void VisitShrine()
            {
                if(!design.Totems || turn<nextPrayer || praying || population<8)return;
                nextPrayer=turn+540-skill*90;
                var head=home.x<sim.Shores.Map.Centre ? sim.AngelHead : sim.VolcanoHead;
                if(!AvailableTotem(head))head=head==sim.AngelHead ? sim.VolcanoHead : sim.AngelHead;
                if(!AvailableTotem(head))return;
                if(IsSeparated && !RoadTo(design.Shrine(head==sim.AngelHead?13:16)))return;
                var rite=head==sim.AngelHead ? WorshipSite.Angel : WorshipSite.Volcano;
                int ready=0;
                foreach(var person in ours)
                    if(person.Role==UnitRole.Brave && Free(person))ready++;
                // Leave workers for the next houses. A three-person party
                // can be away for six minutes even without a fight.
                int reserve=skill==2 ? 4 : 2;
                bool shortHanded=skill==2 && (townBraves<=EightShores.StartingBraves || ready<reserve+TotemMinimum);
                if(ready<4 || shortHanded || Brutal && townBraves<HomeCrew+TotemMinimum)
                {
                    if(skill==2)nextPrayer=turn+60;
                    return;
                }
                int remaining=Math.Min(TotemCapacity,Math.Max(TotemMinimum,ready-reserve));
                if(Brutal)remaining=Math.Min(remaining,townBraves-HomeCrew);
                foreach(var person in ours)
                {
                    if(person.Role!=UnitRole.Brave || !Free(person))continue;
                    if(sim.OrderWorship(person,rite) && --remaining==0)break;
                }
                nextPrayer=turn+1440;
            }

            private Tribe FindOpponent()
            {
                Tribe best=Tribe.Neutral;
                float cost=float.MaxValue;
                for(int i=0;i<sim.TribeSlots;i++)
                {
                    Tribe tribe=(Tribe)i;
                    if(!Rival(tribe))continue;
                    var enemy=RaidGoal(tribe);
                    float d=sim.CellDistance(home.x,home.z,enemy.x,enemy.z);
                    // Prefer the next clockwise bay when both flanks are close.
                    int ahead=(sim.Shores[i].Start+design.Capacity-campSlot)%design.Capacity;
                    if(Naval && Sector(enemy.x,enemy.z)!=Sector(home.x,home.z))d+=100000;
                    d+=ahead*74;
                    if(skill==2)d+=seen[i].Threat*42;
                    if(d<cost){best=tribe;cost=d;}
                }
                return best;
            }

            private bool March(SimUnit person,int x,int z)
            {
                if(person.IsInsideHut && !sim.ReleaseSettlementOccupant(person.Residence,person))return false;
                return sim.BeginCommandList(person,new[]{new FollowerCommand(FollowerAction.Advance,x,z)},true);
            }

            // A column that's ready to march can relieve a nearby teammate.
            // Only divert it when a substantial, visible force is already
            // in their village and the rescue is shorter than our raid.
            private (int x,int z) LendSupport((int x,int z) goal)
            {
                if(!Brutal || sim.Shores[seat].Team==0 || Naval)return goal;
                float best=.8f*sim.CellDistance(home.x,home.z,goal.x,goal.z);
                for(int i=0;i<sim.TribeSlots;i++)
                {
                    var ally=(Tribe)i;
                    if(ally==seat || !sim.Shores.Allies(ally,seat) || sim.TribeDefeated(ally))continue;
                    var town=design.Camp(sim.Shores[ally].Start);
                    float d=sim.CellDistance(home.x,home.z,town.x,town.z);
                    if(d>best)continue;
                    int force=0;
                    foreach(var p in others)
                    {
                        if(!VisibleEnemy(p) || p.IsGhost || p.Boat!=null || !Rival(p.Tribe) ||
                            sim.CellDistance(p.X,p.Z,town.x,town.z)>144)continue;
                        force+=p.Role switch { UnitRole.Shaman=>4, UnitRole.Preacher=>3, UnitRole.Brave=>1, _=>2 };
                        if(force>=5)break;
                    }
                    if(force<5 || !RoadTo(town))continue;
                    best=d;
                    goal=town;
                }
                return goal;
            }

            // A path can end at a cliff or a newly blocked doorway.
            // Approach an exposed survivor from a legal casting bank.
            private bool SeekCastingBank((int x,int z) goal)
            {
                if(IsSeparated || bridging || !Free(leader) || leader.IsInsideHut ||
                   sim.IsShamanCasting || RoadTo(goal))return false;
                int model=sim.SpellShots(3)>0 ? 3 : 2;
                if(sim.SpellShots(model)==0)return false;
                foreach(var survivor in others)
                {
                    if(!VisibleEnemy(survivor) || survivor.Tribe!=opponent || survivor.Boat!=null ||
                       survivor.IsAirborne || sim.CellDistance(survivor.X,survivor.Z,goal.x,goal.z)>4)continue;
                    if(sim.ApproachPlayerSpell(model,survivor.X,survivor.Z,false))return true;
                }
                return false;
            }

            private void SendColumn()
            {
                // The bridge crew also waits for nextRaid. Moving that
                // deadline every time the column finds water can keep the
                // two decision clocks out of phase forever.
                if(turn<nextRaid || IsSeparated && Rival(opponent) && !RoadTo(RaidGoal(opponent)))return;
                opponent=FindOpponent();
                if(opponent==Tribe.Neutral)return;
                var goal=RaidGoal(opponent);
                if(IsSeparated && !RoadTo(goal))return;
                nextRaid=turn+120;
                // Keep the early houses staffed while a raiding party is away.
                bool keepHouses=Brutal || skill==2 && turn<4800 && townBraves<=10;
                bool Available(SimUnit p)=>!p.InGuardTower && (!Brutal || p.Role!=UnitRole.Spy || population<=3) &&
                    !(keepHouses && p.Role==UnitRole.Brave && p.Sheltered) && Free(p) && OnBank(p,home);
                int trained=0,ready=0;
                foreach(var p in ours)
                    if(Available(p))
                    {
                        ready++;
                        if(p.Role!=UnitRole.Brave)trained++;
                    }
                // A trained scout can leave with one resting escort against
                // an unbuilt camp. Keep the normal number of workers at home.
                if(Brutal && Raids==0 && ready==1 && trained==1 && townBraves>HomeCrew &&
                    !seen[(int)opponent].Growing)
                {
                    keepHouses=false;
                    foreach(var p in ours)
                        if(p.Role==UnitRole.Brave && p.Sheltered && Available(p)){ready++;break;}
                }
                if(ready<2 && population>3)return;
                if(turn<3600 && population>=7)
                {
                    if(skill<2 && trained==0)return;
                    if(skill==2)
                    {
                        // Take a trained escort against a growing town. A small
                        // party is enough to pressure a depleted one.
                        bool growing=seen[(int)opponent].Growing;
                        if(growing ? trained<2 || ready<4 : trained==0 && ready<3)return;
                    }
                }
                int limit=Math.Min(ready,Math.Max(3,population*(4+skill)/10));
                goal=LendSupport(goal);
                int sent=0;
                int volunteers=Brutal ? Math.Max(0,townBraves-HomeCrew) : ready;
                if(Brutal && !keepHouses)volunteers=1;
                for(int pass=0;pass<2 && sent<limit;pass++)
                {
                    foreach(var p in ours)
                    {
                        if((p.Role==UnitRole.Brave)!=(pass==1) || pass==1 && volunteers==0 || !Available(p))continue;
                        if(p.Role==UnitRole.Spy)sim.OrderDisguise(p,opponent);
                        if(!March(p,goal.x,goal.z))continue;
                        if(pass==1)volunteers--;
                        if(++sent>=limit)break;
                    }
                }
                if(sent==0 && (SeekCastingBank(goal) || population>2))return;
                if(Usable(leader) && OnBank(leader,home) && !leader.HasAttackOrder && !sim.IsShamanCasting && leader.BoardingBoat==null && !bridging)
                    March(leader,goal.x,goal.z);
                Launched();
            }

            private void Launched(bool bySea=false)
            {
                if(FirstRaid==0)FirstRaid=turn;
                Raids++;
                // Once the first landings establish a route, follow with small
                // crews instead of marooning the remaining army at the dock.
                int delay=1880-skill*495;
                if(bySea && LongCrossing)delay=2*TicksPerSecond;
                else if(bySea && !Brutal && skill>0 && Raids>=3)delay=skill==1?440:250;
                nextRaid=turn+delay;
            }

            private DwellingSite TargetBuilding(SimUnit p)
            {
                DwellingSite target=null;
                float best=160f;
                foreach(var site in sim.dwellings)
                {
                    if(site.IsGuardPost || site.AssaultTarget?.Destroyed!=false || !Rival(site.Tribe))continue;
                    if(p.Role==UnitRole.Spy && site.AssaultTarget.IsBurning(turn))continue;
                    // Chase the exposed builders instead of repeatedly
                    // demolishing their empty planning stakes.
                    if(!site.Complete && site.Construction.Wood==0 && (skill<2 || seen[(int)site.Tribe].Exposed))continue;
                    float d=sim.CellDistance(p.X,p.Z,site.X,site.Z);
                    if(d>180)continue;
                    if(skill>=1 && site.Model==4)d-=30;
                    if(site.IsHouse && site.Complete)d-=10;
                    if(d>=best)continue;
                    // A Spy must reach the entrance to set a fire. A nearby
                    // roof may have its door across a channel or a cliff.
                    if(p.Role==UnitRole.Spy &&
                        !sim.CanReachCell(p,site.AssaultTarget.EntranceX,site.AssaultTarget.EntranceZ))continue;
                    target=site;
                    best=d;
                }
                return target;
            }

            // A Volcano can put a work site on an unclimbable peak
            // after the attackers set out. Release that order so the
            // entire army doesn't wait for a path to an empty plot.
            private bool AbandonBlockedAssault(SimUnit p)
            {
                if(p.BuildingTarget==null || !p.IsWaitingForRoute || !Usable(p) ||
                    sim.CanReachCell(p,p.GoalX,p.GoalZ) || !sim.OrderStop(p))return false;
                PursueSurvivor(p);
                return true;
            }

            private void OrdersAtFront()
            {
                if(!Rival(opponent))opponent=FindOpponent();
                if(opponent==Tribe.Neutral)return;
                var goal=RaidGoal(opponent);
                if(!Naval && design.Layout==ShoreLayout.Straits && !RoadTo(goal) && !RoadTo(design.Camp(sim.Shores[opponent].Start)))return;
                SecureRefuge();
                foreach(var p in ours)
                {
                    if(Naval && townBraves<4 && p.Role==UnitRole.Brave && Free(p) && !p.Sheltered &&
                        OnBank(p,home) && sim.CellDistance(p.X,p.Z,home.x,home.z)>144 &&
                        sim.CanReachCell(p,home.x,home.z) && sim.OrderMove(p,home.x,home.z))continue;
                    if(p.Role==UnitRole.Spy && Infiltrating(p))continue;
                    if(AbandonBlockedAssault(p))continue;
                    CancelLostRoute(p);
                    if(design.Totems && design.SeaTotems && p.Role==UnitRole.Brave && Free(p))
                    {
                        int shore=Sector(p.X,p.Z);
                        if(shore==-1 && AvailableTotem(sim.AngelHead) || shore==-2 && AvailableTotem(sim.VolcanoHead))continue;
                    }
                    if(!Free(p) || p.IsInsideHut || sim.CellDistance(p.X,p.Z,home.x,home.z)<196)continue;
                    var site=TargetBuilding(p);
                    if(site!=null && sim.BeginBuildingAttack(p,site.AssaultTarget,true))continue;
                    // The main road may start on a different patch of land.
                    // If only Spies remain and no roof is reachable, look
                    // for a local fight before trying the same road again.
                    if(OnBank(p,goal) && sim.CellDistance(p.X,p.Z,goal.x,goal.z)>16 &&
                        (p.Role!=UnitRole.Spy || population>roles[(int)UnitRole.Spy] ||
                         sim.CanReachCell(p,goal.x,goal.z)))
                        March(p,goal.x,goal.z);
                    else PursueSurvivor(p);
                }
                // A survivor can land on a rock left by an eruption. Walk
                // to a casting bank as a player can, then let PlayShaman
                // choose a fresh aim when the target is in range.
                if(leader.IsWaitingForRoute && leader.AttackTarget is {} quarry && Usable(leader) &&
                    !sim.IsShamanCasting && VisibleEnemy(quarry) &&
                    OnBank(leader,(GridRoutes.Nearest(quarry.X,design.Size),GridRoutes.Nearest(quarry.Z,design.Size))) &&
                    !sim.CanReachCell(leader,leader.GoalX,leader.GoalZ))
                {
                    int rune=sim.SpellShots(3)>0 ? 3 : 2;
                    // A survivor just beyond a sheer cliff can still be
                    // caught in the shock wave of a legal shot at the rim.
                    if(rune==3 && turn>=nextSpell && !quarry.IsMoving && !quarry.IsShielded)
                    {
                        var edge=Aim(quarry,sim.LightningRange);
                        if(sim.CellDistance(edge.x,edge.z,quarry.X,quarry.Z)<=4 &&
                            Attempt(3,edge.x,edge.z))return;
                    }
                    if(sim.SpellShots(rune)>0 && sim.ApproachPlayerSpell(rune,quarry.X,quarry.Z,false))return;
                }
                if(!sim.IsShamanCasting && AbandonBlockedAssault(leader))return;
                CancelLostRoute(leader);
                if(!bridging && leader.BoardingBoat==null && Usable(leader) && !leader.HasAttackOrder && !leader.HasDestination && !sim.IsShamanCasting &&
                    sim.CellDistance(leader.X,leader.Z,home.x,home.z)>196)
                {
                    var site=TargetBuilding(leader);
                    if(site!=null)sim.BeginBuildingAttack(leader,site.AssaultTarget,true);
                    else PursueSurvivor(leader);
                }
            }

            private void PursueSurvivor(SimUnit p)
            {
                SimUnit closest=null;
                float best=float.MaxValue;
                foreach(var person in others)
                {
                    if(!VisibleEnemy(person) || person.Boat!=null || (Naval ? Sector(p.X,p.Z)!=Sector(person.X,person.Z) : person.Tribe!=opponent))continue;
                    float d=sim.DistanceSquared(p,person);
                    if(d<best){best=d;closest=person;}
                }
                if(closest!=null)
                {
                    // Right-clicking a follower copies its appearance. With
                    // no sabotage target left, send the Spy into the fight
                    // with attack-move instead of endlessly changing masks.
                    if(p.Role==UnitRole.Spy && closest.Role!=UnitRole.Shaman)
                    {
                        if(p.DisguiseReady>=0 || p.SabotageTarget!=null)return;
                        int x=GridRoutes.Nearest(closest.X,design.Size);
                        int z=GridRoutes.Nearest(closest.Z,design.Size);
                        if(!sim.CanReachCell(p,x,z)){ReturnToSea(p);return;}
                        if(p.IsDisguised)sim.OrderDisguise(p,seat);
                        else March(p,x,z);
                    }
                    else sim.OrderAttack(p,closest);
                }
                else if(Naval)
                {
                    // A cleared neighbouring settlement may be on our
                    // own island. Walk back to the dock for the next trip.
                    if(OnBank(p,home) && Free(p) && sim.CellDistance(p.X,p.Z,home.x,home.z)>196)
                        sim.OrderMove(p,home.x,home.z);
                    else ReturnToSea(p);
                }
            }
        }
    }
}
