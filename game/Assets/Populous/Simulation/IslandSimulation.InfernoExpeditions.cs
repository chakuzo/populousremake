using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private enum ExpeditionLeg { Boarding, Offshore, Landing, Overland }
        private enum ExpeditionRally { None, Home, Approach }
        private sealed class ExpeditionBoat
        {
            internal SimBoat Hull;
            internal readonly List<SimUnit> Riders=new();
            internal ExpeditionLeg Leg;
        }
        private sealed class RivalExpedition
        {
            internal InfernoOpening Plan;
            internal Tribe Opponent;
            internal int Expires,NextSpell,Via,ViaSecond,Marker;
            internal int[] Spells;
            internal readonly List<SimUnit> Party=new();
            internal readonly List<ExpeditionBoat> Fleet=new();
            internal bool Spy,AgainstShaman,Returning,RetreatToTower,BorderMuster;
            internal ExpeditionRally Rally;
            internal (int x,int z)? SpellAim;
            internal (int x,int z)? ApproachAim;
            internal int CastingCell=-1,NextApproachSearch;
            internal SimUnit Shaman;
            internal DakiniBuilding Building;
            internal (int x,int z) Goal;
        }

        private readonly List<RivalExpedition> expeditions=new();

        private bool OnRivalExpedition(SimUnit unit)
        {
            foreach (var party in expeditions)
                if (party.Plan.Owner==unit.Tribe && party.Party.Contains(unit)) return true;
            return false;
        }

        private bool Dispatch(InfernoOpening plan,int size,int model=0,int marker=-1,int via=-1,int viaSecond=-1,
            bool byBoat=false,UnitRole? role=null,bool shaman=false,int[] spells=null,
            bool againstShaman=false,Tribe opponent=Tribe.Blue,bool rallyForVillage=false,bool allowAlternateBuilding=false,bool borderMuster=false)
        {
            var party=new RivalExpedition { Plan=plan,Opponent=opponent,Via=via,ViaSecond=viaSecond,Marker=marker,
                Expires=TickNumber+2048,Spells=spells??Array.Empty<int>(),Spy=role==UnitRole.Spy,AgainstShaman=againstShaman };
            var home=tribalHomes[(int)opponent];
            party.Goal=(GridRoutes.Nearest(home.x,world.Size),GridRoutes.Nearest(home.z,world.Size));
            if (marker>=0) party.Goal=plan.Marker(marker);
            else if (!againstShaman)
            {
                float nearest=float.MaxValue;
                foreach (var wall in dakiniBuildings)
                {
                    if (wall.Owner!=opponent || wall.Destroyed || model!=0 && wall.Model!=model ||
                        allowAlternateBuilding && wall.IsMarkedPlan) continue;
                    float distance=CellDistance(plan.TowerX,plan.TowerZ,wall.X,wall.Z);
                    if (distance<nearest) { nearest=distance; party.Building=wall; }
                }
                if (party.Building==null && allowAlternateBuilding) SelectNavalTarget(party);
                if (party.Building!=null) party.Goal=(party.Building.EntranceX,party.Building.EntranceZ);
            }
            party.BorderMuster=borderMuster;
            if (borderMuster || rallyForVillage && party.Building==null) party.Rally=ExpeditionRally.Home;
            void Collect(UnitRole kind,int wanted)
            {
                if (wanted<=0) return;
                foreach (var person in enemies)
                {
                    if (person.Role!=kind || !person.IsAlive || person.Tribe!=plan.Owner || person.IsGhost ||
                        !AvailableRaidBody(person) || person.Boat!=null || person.BoardingBoat!=null ||
                        person.HasAttackOrder || person.GuardedShaman!=null || person.SabotageTarget!=null ||
                        person.SermonStart>=0 && HasSermonAudience(person) || HasWorshipOrder(person) || OnRivalExpedition(person)) continue;
                    party.Party.Add(person);
                    if (--wanted==0) break;
                }
            }
            if (role.HasValue) Collect(role.Value,size);
            else
            {
                // Matak's restored away shares are 50/30/20. Chumara's armed naval
                // party sets 100/50/50. Unfilled land-party places can go to Braves.
                Collect(UnitRole.Warrior,size/2);
                Collect(UnitRole.Preacher,size*(plan.Owner==Tribe.Chumara ? 25 : 30)/100);
                Collect(UnitRole.Firewarrior,size*(plan.Owner==Tribe.Chumara ? 25 : 20)/100);
                Collect(UnitRole.Brave,size-party.Party.Count);
            }
            if (shaman)
            {
                Collect(UnitRole.Shaman,1);
                party.Shaman=party.Party.Find(p=>p.Role==UnitRole.Shaman);
            }
            if (party.Party.Count==0 || byBoat && !AllocateHulls(party)) return false;
            foreach (var member in party.Party) ClearCurrentOrder(member);
            if (party.Shaman!=null) plan.ExpeditionShaman=party.Shaman;
            expeditions.Add(party);
            if (plan.Owner==Tribe.Matak) GreenRaidOrders+=party.Party.Count;
            return true;
        }

        private void SelectNavalTarget(RivalExpedition party)
        {
            // The target is reserved at the strategy poll. Even a distant hut is
            // preferred to an exposed follower, and the fleet keeps the chosen area.
            var roofs=dakiniBuildings.FindAll(wall=>wall.Owner==party.Opponent && !wall.Destroyed && !wall.IsMarkedPlan);
            if (roofs.Count>0)
            {
                party.Building=roofs.Count==1 ? roofs[0] : roofs[combatRandom.Next(roofs.Count)];
                return;
            }
            var tribe=party.Opponent==Tribe.Blue ? braves : enemies;
            var people=tribe.FindAll(p=>p.Tribe==party.Opponent && p.IsAlive && !p.IsGhost);
            if (Shaman.Tribe==party.Opponent && Shaman.IsAlive) people.Add(Shaman);
            if (people.Count==0) return;
            var person=people.Count==1 ? people[0] : people[combatRandom.Next(people.Count)];
            party.Goal=(GridRoutes.Nearest(person.X,world.Size),GridRoutes.Nearest(person.Z,world.Size));
        }

        private bool AllocateHulls(RivalExpedition party)
        {
            var yard=NavalYard(party.Plan.Owner);
            if (yard==null) return false;
            int x=GridRoutes.Wrap(2*yard.X-yard.Construction.ApproachX,world.Size);
            int z=GridRoutes.Wrap(2*yard.Z-yard.Construction.ApproachZ,world.Size);
            int filled=0;
            var passages=new List<List<int>>();
            var shipwrights=new List<(SimBoat boat,int x,int z)>();
            foreach (var hull in boats)
            {
                if (hull.Tribe!=yard.Tribe || hull.Model!=1 || hull.Life<=0 || hull.Stranded || hull.IsThrown ||
                    hull.Passengers.Count>1 || hull.Landing.Count!=0 ||
                    expeditions.Exists(e=>e.Fleet.Exists(deck=>deck.Hull==hull))) continue;
                bool crewed=hull.Passengers.Count==1;
                if (crewed && (hull.Passengers[0].Role!=UnitRole.Brave || hull.Passengers[0].VoyageTarget!=null)) continue;
                // At the original raid decision idle builders jump out of coastal
                // boats. The Spy, Shaman or first troop aboard rows the crossing.
                bool moored=hull.Route==null && CellDistance(hull.X,hull.Z,x,z)<=144;
                if (filled==party.Party.Count)
                {
                    if (crewed && moored && FindCrewLanding(hull,out int sx,out int sz))
                        shipwrights.Add((hull,sx,sz));
                    continue;
                }
                int seats=Math.Min(hull.Capacity,party.Party.Count-filled);
                bool atBeach=hull.Route==null;
                for (int n=0;atBeach && n<seats;n++)
                    atBeach=BoardingBeach(party.Party[filled+n],hull,out _,out _);
                List<int> path=null;
                if (!atBeach)
                {
                    if (!crewed) continue;
                    path=SeaRoute(hull,x,z);
                    if (path==null) continue;
                }
                passages.Add(path);
                var deck=new ExpeditionBoat{Hull=hull};
                for (int n=0;n<seats;n++) deck.Riders.Add(party.Party[filled++]);
                party.Fleet.Add(deck);
            }
            if (filled<party.Party.Count) return false;
            foreach (var crew in shipwrights) ReleaseCrew(crew.boat,false,crew.x,crew.z);
            for (int i=0;i<party.Fleet.Count;i++)
            {
                var hull=party.Fleet[i].Hull;
                if (passages[i]!=null && hull.Passengers.Count!=0) SetVoyage(hull,passages[i]);
            }
            return true;
        }

        private void AdvanceRivalExpeditions()
        {
            for (int i=expeditions.Count-1;i>=0;i--)
            {
                var party=expeditions[i];
                party.Party.RemoveAll(p=>!p.IsAlive || p.Tribe!=party.Plan.Owner || p.IsDrowning);
                if (party.Shaman!=null && !party.Party.Contains(party.Shaman))
                {
                    if (party.Plan.ExpeditionShaman==party.Shaman) party.Plan.ExpeditionShaman=null;
                    party.Shaman=null;
                }
                WithdrawUnfundedShaman(party);
                bool ongoing=party.Party.Count!=0 && TickNumber<party.Expires && AdvanceExpedition(party);
                if (ongoing) continue;
                if (!party.Returning && !party.Spy && party.Party.Count>0 && party.Fleet.Count>0 &&
                    party.Fleet.TrueForAll(d=>d.Leg==ExpeditionLeg.Overland))
                {
                    // The landed Shaman boards again after the last attack spell.
                    // Keep the original hull so the squad can sail back to its own village.
                    party.Returning=true;
                    party.Expires=TickNumber+2048;
                    var yard=dwellings.Find(d=>d.Tribe==party.Plan.Owner && d.Model==13 && d.Complete);
                    party.Goal=yard==null ? party.Plan.Marker(party.Plan.AlarmMarker) :
                        (yard.Construction.ApproachX,yard.Construction.ApproachZ);
                    foreach (var deck in party.Fleet) deck.Leg=ExpeditionLeg.Boarding;
                    continue;
                }
                if (party.Shaman!=null && party.Plan.ExpeditionShaman==party.Shaman) party.Plan.ExpeditionShaman=null;
                foreach (var member in party.Party)
                {
                    // At the tower, the border Shaman resumes her regular defensive post.
                    if (party.Returning && party.BorderMuster && member==party.Shaman) continue;
                    if (member.BoardingBoat!=null && party.Fleet.Exists(deck=>deck.Hull==member.BoardingBoat))
                        member.BoardingBoat=null;
                    if (member.InCombat || member.IsAirborne || member.Boat!=null || member.HasAttackOrder ||
                        member.BuildingTarget!=null || member.SabotageTarget!=null || member.HasPreachOrder) continue;
                    var home=party.Plan.Marker(party.Plan.AlarmMarker);
                    SetTravelGoal(member,home.x,home.z);
                }
                expeditions.RemoveAt(i);
            }
        }

        private static int ExpeditionMana(RivalExpedition party)
        {
            int mana=0;
            for (int i=party.NextSpell;i<party.Spells.Length;i++) mana+=SpellCost(party.Spells[i]);
            return mana;
        }

        private (int x,int z) ShamanHomeEntrance(InfernoOpening plan)
        {
            var tower=plan.HomeTower;
            int x=tower?.X ?? plan.TowerX,z=GridRoutes.Wrap((tower?.Z ?? plan.TowerZ)-1,world.Size);
            world.Buildings.Redirect(ref x,ref z);
            return (x,z);
        }

        private static bool CanPayNextExpeditionSpell(RivalExpedition party)
        {
            int model=party.Spells[party.NextSpell];
            // Firestorm uses the charge from the stone head.
            return model==8 || party.Plan.Mana>=SpellCost(model);
        }

        private void WithdrawUnfundedShaman(RivalExpedition party)
        {
            var shaman=party.Shaman;
            if (party.Returning || shaman?.Boat==null || party.NextSpell>=party.Spells.Length ||
                CanPayNextExpeditionSpell(party)) return;
            var deck=party.Fleet.Find(d=>d.Hull==shaman.Boat && d.Leg==ExpeditionLeg.Landing);
            if (deck==null) return;
            var home=ShamanHomeEntrance(party.Plan);
            // The solo Chumara boat turns back at sea. Matak's three Firewarriors
            // finish their crossing before their Shaman takes the same hull home.
            var leg=ExpeditionLeg.Offshore;
            if (deck.Hull.Passengers.Count==1)
            {
                if (!SailToLand(deck.Hull,home.x,home.z,shaman)) return;
                leg=ExpeditionLeg.Landing;
            }
            else deck.Hull.Landing.Remove(shaman);
            party.Party.Remove(shaman);
            deck.Riders.Remove(shaman);
            party.Shaman=null;
            var retreat=new RivalExpedition{Plan=party.Plan,Shaman=shaman,Goal=home,Returning=true,RetreatToTower=true,
                Expires=TickNumber+2048,Spells=Array.Empty<int>()};
            var homeward=new ExpeditionBoat{Hull=deck.Hull,Leg=leg};
            homeward.Riders.Add(shaman);
            retreat.Party.Add(shaman);retreat.Fleet.Add(homeward);
            expeditions.Add(retreat);
        }

        private void ReturnExpeditionShamans()
        {
            // The returning Matak Shaman receives her home order on the turn after Erosion.
            for (int i=expeditions.Count-1;i>=0;i--)
            {
                var party=expeditions[i];
                var caster=party.Shaman;
                if (party.Returning || caster==null || !caster.IsAlive || caster.IsDrowning || caster.Boat!=null ||
                    !party.BorderMuster && !party.Fleet.Exists(d=>(d.Leg==ExpeditionLeg.Landing || d.Leg==ExpeditionLeg.Overland) &&
                        d.Riders.Contains(caster))) continue;
                if (party.BorderMuster && party.NextSpell<party.Spells.Length) continue;
                if (party.NextSpell==party.Spells.Length)
                {
                    if (party.Plan.Owner!=Tribe.Matak || party.NextSpell==0) continue;
                }
                else if (CanPayNextExpeditionSpell(party)) continue;
                var (tx,tz)=ShamanHomeEntrance(party.Plan);
                ClearCurrentOrder(caster);
                SetTravelGoal(caster,tx,tz);
                caster.ResumeMovementAfterCast=TickNumber;
                party.Party.Remove(caster);
                party.Shaman=null;
                if (party.BorderMuster)
                {
                    var returning=new RivalExpedition { Plan=party.Plan,Shaman=caster,Goal=(tx,tz),
                        Returning=true,RetreatToTower=true,BorderMuster=true,Expires=TickNumber+2048,Spells=Array.Empty<int>() };
                    returning.Party.Add(caster);
                    expeditions.Add(returning);
                }
                else party.Plan.ExpeditionShaman=null;
            }
        }

        private bool AdvanceExpedition(RivalExpedition party)
        {
            foreach (var deck in party.Fleet)
                if (deck.Leg!=ExpeditionLeg.Overland && !AdvanceExpeditionBoat(party,deck)) return false;
            if (party.Fleet.Exists(d=>d.Leg!=ExpeditionLeg.Overland)) return true;
            if (party.Returning)
            {
                if (!party.RetreatToTower || party.Shaman==null ||
                    CellDistance(party.Shaman.X,party.Shaman.Z,party.Goal.x,party.Goal.z)<=1) return false;
                SetTravelGoal(party.Shaman,party.Goal.x,party.Goal.z);
                return true;
            }
            if (party.Spy)
            {
                if (party.Building?.Destroyed==false && OrderSabotage(party.Party[0],party.Building)) YellowRaidLandings++;
                return false;
            }

            if (party.Party.Count==1 && party.Party[0]==party.Shaman && party.NextSpell>=party.Spells.Length) return false;
            if (party.Rally!=ExpeditionRally.None && GatherExpedition(party)) return true;
            var goal=party.Via>=0 ? party.Plan.Marker(party.Via) : party.Goal;
            if (party.AgainstShaman && Shaman.IsAlive)
                goal=(GridRoutes.Nearest(Shaman.X,world.Size),GridRoutes.Nearest(Shaman.Z,world.Size));
            if (party.Via>=0 && party.Party.Exists(p=>CellDistance(p.X,p.Z,goal.x,goal.z)<4))
            {
                party.Via=party.ViaSecond;
                party.ViaSecond=-1;
                goal=party.Via>=0 ? party.Plan.Marker(party.Via) : party.Goal;
            }
            int gx=goal.x,gz=goal.z;
            world.Buildings.Redirect(ref gx,ref gz);
            bool active=false;
            foreach (var unit in party.Party)
            {
                if (unit.InCombat || unit.HasAttackOrder || unit.IsAirborne || unit.IsPanicking || unit.GroundShoved ||
                    unit.BuildingTarget!=null || unit.HasPreachOrder || unit.SermonStart>=0) { active=true; continue; }
                if (unit==party.Shaman && party.Via<0 && party.NextSpell<party.Spells.Length &&
                    TryExpeditionSpell(party,unit,party.BorderMuster ? goal.x : gx,party.BorderMuster ? goal.z : gz)) { active=true; continue; }
                if (party.Via<0 && NearExpeditionTarget(party,unit,gx,gz)) { active=true; continue; }
                if (CellDistance(unit.X,unit.Z,gx,gz)<2) continue;
                SetTravelGoal(unit,gx,gz);
                active=true;
            }
            return active;
        }

        private bool GatherExpedition(RivalExpedition party)
        {
            // Without an enemy tower the native party meets at its home tower, then
            // at the southern approach to Blue. Only then does it receive attack-area.
            var point=party.Rally==ExpeditionRally.Home ? TowerMuster(party.Plan) : BlueVillageRally;
            world.Buildings.Redirect(ref point.x,ref point.z);
            bool gathering=false;
            foreach (var member in party.Party)
            {
                if (member.InCombat || member.HasAttackOrder || member.IsAirborne || member.IsPanicking ||
                    member.GroundShoved || member.ListeningTo!=null || member.HasPreachOrder ||
                    member.SermonStart>=0 || CellDistance(member.X,member.Z,point.x,point.z)<=4) continue;
                SetTravelGoal(member,point.x,point.z);
                if (!member.IsWaitingForRoute) gathering=true;
            }
            if (gathering) return true;
            party.Rally=party.Rally==ExpeditionRally.Home && !party.BorderMuster ? ExpeditionRally.Approach : ExpeditionRally.None;
            return party.Rally!=ExpeditionRally.None;
        }

        private bool NearExpeditionTarget(RivalExpedition party,SimUnit member,int x,int z)
        {
            if (CellDistance(member.X,member.Z,x,z)>64 || member.IsMoving && (TickNumber&15)!=0) return false;
            var target=FindMarkerOpponent((x,z),member,party.Opponent);

            if (target!=null)
            {
                if (member.Role==UnitRole.Preacher) return OrderPreach(member,member.X,member.Z);
                return OrderTribalAttack(member,target);
            }
            return party.Building?.Destroyed==false && OrderBuildingAttack(member,party.Building);
        }

        private bool TryExpeditionSpell(RivalExpedition party,SimUnit shaman,int x,int z)
        {
            bool followup=party.NextSpell>0 && party.SpellAim.HasValue;
            if (!followup && (RivalCastAge(shaman.Tribe)>=0 || FollowerCastAge(shaman.Tribe)>=0)) return true;
            int spell=party.Spells[party.NextSpell];
            if (party.Fleet.Count!=0 && !CanPayNextExpeditionSpell(party)) return true;
            if (followup) (x,z)=party.SpellAim.Value;
            else if (spell is 7 or 3 or 11 && CellDistance(shaman.X,shaman.Z,x,z)<256)
            {
                var target=FindMarkerOpponent((x,z),shaman,party.Opponent);
                if (target!=null) { x=GridRoutes.Nearest(target.X,world.Size); z=GridRoutes.Nearest(target.Z,world.Size); }
            }
            else if (party.Building?.Destroyed==false) { x=party.Building.X; z=party.Building.Z; }
            if (spell==8 && FirestormHeadShots(shaman.Tribe)<=0) { party.NextSpell++; return false; }
            if (!RivalSpellInRange(shaman,spell,x,z)) return ApproachExpeditionSpell(party,shaman,spell,x,z);
            if (!CastRivalSpell(party.Plan,shaman,spell,x,z,followup)) return false;
            shaman.Stop();
            Face(shaman,x,z);
            party.SpellAim=(x,z);
            party.NextSpell++;
            return true;
        }

        private bool ApproachExpeditionSpell(RivalExpedition party,SimUnit shaman,int spell,int x,int z)
        {
            int size=world.Size;
            if (party.ApproachAim!=(x,z))
            {
                party.ApproachAim=(x,z);
                party.NextApproachSearch=0;
                party.CastingCell=-1;
            }
            int goal=party.CastingCell>=0 ? party.CastingCell : z*size+x;
            SetMoveGoal(shaman,goal%size,goal/size);
            if (!shaman.IsWaitingForRoute && !shaman.AlreadyAtGoal(goal%size,goal/size) || TickNumber<party.NextApproachSearch)
                return true;

            // Markers can lie across an inlet. Cast from the first reachable patch of
            // land with sufficient elevation, keeping the spell aimed at the actual target.
            shaman.ResolveRoute(world,x,z,out int start,out _);
            party.CastingCell=FindCastingBank(start,RivalRangeFactor(spell),x,z,out _,out bool precise);
            party.NextApproachSearch=TickNumber+128;
            if (party.CastingCell>=0) WalkToCastingBank(shaman,party.CastingCell,precise);
            return true;
        }

        private bool AdvanceExpeditionBoat(RivalExpedition party,ExpeditionBoat deck)
        {
            var boat=deck.Hull;
            if (boat.Life<=0 || boat.Tribe!=party.Plan.Owner) return false;
            deck.Riders.RemoveAll(p=>!party.Party.Contains(p));
            if (deck.Riders.Count==0) { deck.Leg=ExpeditionLeg.Overland; return true; }
            if (deck.Leg==ExpeditionLeg.Boarding)
            {
                if (boat.Passengers.Count!=0 && !deck.Riders.Contains(boat.Passengers[0]))
                {
                    if (boat.Passengers.Count!=1 || boat.Passengers[0].Role!=UnitRole.Brave) return false;
                    if (boat.Route!=null) return true;
                    if (!FindCrewLanding(boat,out int x,out int z)) return false;
                    ReleaseCrew(boat,false,x,z);
                }
                bool entered=true;
                foreach (var rider in deck.Riders)
                {
                    if (rider.Boat==boat) continue;
                    if (rider.Boat!=null) return false;
                    entered=false;
                    if (rider.BoardingBoat!=boat && !OrderBoard(rider,boat) && boat.Route==null) return false;
                }
                if (!entered) return true;
                if (!party.Returning && party.Plan.Owner==Tribe.Chumara)
                {
                    var marker=party.Plan.Marker(41);
                    if (!OrderBoatMove(boat,marker.x,marker.z)) return false;
                }
                deck.Leg=ExpeditionLeg.Offshore;
            }
            if (deck.Leg==ExpeditionLeg.Offshore)
            {
                if (boat.Route!=null) return true;
                if (!SailToLand(boat,party.Goal.x,party.Goal.z,deck.Riders[0])) return false;
                foreach (var rider in deck.Riders)
                {
                    if (!boat.Landing.Contains(rider)) boat.Landing.Add(rider);
                    if (party.Spy) OrderDisguise(rider,party.Opponent);
                }
                deck.Leg=ExpeditionLeg.Landing;
            }
            if (deck.Leg==ExpeditionLeg.Landing)
            {
                if (deck.Riders.Exists(p=>p.Boat!=null)) return boat.Route!=null;
                if (deck.Riders.Exists(p=>p.IsAirborne || p.WadingAshore)) return true;
                deck.Leg=ExpeditionLeg.Overland;
            }
            return true;
        }
    }
}
