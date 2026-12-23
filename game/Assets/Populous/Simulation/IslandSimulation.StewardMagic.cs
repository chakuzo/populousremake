using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            // The seed and camp choose a repeatable opening, support option
            // and siege spell. Leave Brutal on its adaptive priorities.
            private static readonly (int first,int second,int siege)[] Repertoires=
            {
                (9,7,14), (5,19,4), (6,9,8), (7,11,10),
                (19,5,14), (11,6,4), (9,19,10), (5,7,8)
            };
            private readonly int repertoire;
            private (int first,int second,int siege) Plan=>Repertoires[repertoire];
            private int SecondSchool=>repertoire%2==0?8:5;

            private int ChooseRepertoire()
            {
                uint hash=unchecked((uint)(sim.Shores.Seed*397 ^ design.Code*113 ^ campSlot*71 ^ skill*157));
                hash=unchecked((hash^(hash>>16))*0x9e3779b9u);
                int index=(int)(hash>>29);
                return (index+sim.Shores.OpeningOffset)%Repertoires.Length;
            }

            private int lastTactic=-1;
            private bool PrepareSiege=>turn>=1020 && (Naval || skill>0) &&
                (repertoire is 0 or 3 or 5 or 7 || turn>2200);

            // After spending the opening support spell, a healthy camp
            // can save for a siege. Keep one Blast ready for defence.
            private bool SaveForSiege=>!Brutal && turn>=1080 && population>=16 &&
                lastTactic>=0 && lastTactic!=Plan.siege &&
                sim.SpellShots(2)>0 && sim.SpellShots(Plan.siege)==0;

            private void ChargeOnly(int model)
            {
                sim.SetAllSpellCharging(false,false);
                sim.SetSpellCharging(model,true);
            }

            // If the last builders died at home, look beyond the village
            // for reachable wild people. Use ordinary travel and Convert.
            private bool SeekBuilders()
            {
                if(townBraves!=0 || turn<1200 || !Usable(leader) ||
                    leader.HasAttackOrder || leader.BoardingBoat!=null || sim.IsShamanCasting ||
                    !OnBank(leader,home) || leader.IsInsideHut || TownThreat()!=null)return false;
                int island=Sector(home.x,home.z);
                WildPerson closest=null;
                float best=float.MaxValue;
                foreach(var person in sim.wildmen)
                {
                    if(!person.IsWild || Sector(person.X,person.Z)!=island)continue;
                    float d=sim.CellDistance(person.X,person.Z,home.x,home.z);
                    if(d>=best || !RoadTo((GridRoutes.Nearest(person.X,design.Size),
                        GridRoutes.Nearest(person.Z,design.Size))))continue;
                    closest=person;best=d;
                }
                if(closest==null)return false;
                float range=sim.ConvertRange;
                if(sim.CellDistance(leader.X,leader.Z,closest.X,closest.Z)>range*range &&
                    (!leader.HasDestination || leader.IsWaitingForRoute))
                    sim.OrderMove(leader,GridRoutes.Nearest(closest.X,design.Size),GridRoutes.Nearest(closest.Z,design.Size));
                if(sim.SpellShots(17)>0)return false;
                ChargeOnly(17);
                return true;
            }

            private void ChooseRunes()
            {
                if(skill>0 && sim.SpellShots(3)<sim.SpellCapacity(3) &&
                    (sim.SkyAt(seat,home.x,home.z,36)!=null || sim.SkyAt(seat,leader.X,leader.Z,18)!=null))
                {
                    // Keep the spell budget on Lightning while a hostile dragon hunts.
                    ChargeOnly(3);
                    return;
                }
                if(bridging && design.Layout==ShoreLayout.Highlands && sim.LandBridgeCharges==0)
                {
                    ChargeOnly(12);
                    return;
                }
                if(SeekBuilders())return;
                bool wild=false;
                foreach(var p in sim.wildmen)
                    if(p.IsWild && sim.CellDistance(home.x,home.z,p.X,p.Z)<144){wild=true;break;}
                // Run a small set of charges to completion before adding
                // siege or support magic. An idle full rune costs no income.
                sim.SetSpellCharging(12,!Naval && design.Layout==ShoreLayout.Straits && sim.SpellShots(12)<2);
                if(!Naval && design.Layout==ShoreLayout.Straits && sim.SpellShots(12)==0 &&
                    (!Rival(opponent) || !RoadTo(design.Camp(sim.Shores[opponent].Start))))
                {
                    // Keep a defensive cast. Without a road, spreading all
                    // income over the siege spells strands the first army.
                    ChargeOnly(12);
                    sim.SetSpellCharging(17,wild && turn<360 && sim.SpellShots(17)<1);
                    sim.SetSpellCharging(2,sim.SpellShots(2)<1);
                    return;
                }
                if(skill==2)
                {
                    bool locals=false;
                    float reach=sim.ConvertRange+2;
                    foreach(var person in sim.wildmen)
                        if(person.IsWild && sim.WildDistance(leader.X,leader.Z,person)<reach*reach){locals=true;break;}
                    ChargeForBattle(locals);
                    return;
                }
                if(SaveForSiege && !AtRisk())
                {
                    ChargeOnly(Plan.siege);
                    return;
                }
                bool retainBridge=sim.IsChargingSpell(12);
                sim.SetAllSpellCharging(false,false);
                sim.SetSpellCharging(12,retainBridge);
                sim.SetSpellCharging(17,wild && sim.SpellShots(17)<2);
                sim.SetSpellCharging(2,sim.SpellShots(2)<2);
                if(turn>310)
                {
                    ChooseSpecialty();
                    int siege=Plan.siege;
                    if(PrepareSiege && sim.SpellShots(siege)==0 && sim.SpellShots(Plan.first)>0)
                        sim.SetSpellCharging(siege,true);
                }
                if(ProtectCrossing && sim.SpellShots(19)==0)sim.SetSpellCharging(19,true);
                if(BreakBlockade && sim.SpellShots(14)==0)sim.SetSpellCharging(14,true);
                // Medium keeps a bolt for the opposing leader. Easy gets
                // access later and only keeps one in reserve.
                sim.SetSpellCharging(3,(turn>(skill==0?2600:280) || leader.IsWaitingForRoute) &&
                    sim.SpellShots(3)<skill+1);
            }

            private void ChooseSpecialty()
            {
                var plan=Plan;
                // Finish one support charge before dividing the income again.
                // Keep a siege option for a slow landing or entrenched rival.
                if(turn>2300 && sim.SpellShots(plan.siege)==0 && lastTactic>=0 && lastTactic!=plan.siege &&
                    (sim.SpellShots(plan.first)>0 || sim.SpellShots(plan.second)>0))sim.SetSpellCharging(plan.siege,true);
                else if(sim.SpellShots(plan.first)==0 && lastTactic!=plan.first)sim.SetSpellCharging(plan.first,true);
                else if(sim.SpellShots(plan.second)==0)sim.SetSpellCharging(plan.second,true);
                else if(sim.SpellShots(plan.first)==0)sim.SetSpellCharging(plan.first,true);
                else if(sim.SpellShots(plan.siege)==0)sim.SetSpellCharging(plan.siege,true);
                else if(sim.SpellShots(5)==0)sim.SetSpellCharging(5,true);
                else if(sim.SpellShots(4)==0)sim.SetSpellCharging(4,true);
                else sim.SetSpellCharging(2,true);
            }

            // Keep planned siege magic and lasting swamps clear of a friendly
            // formation. An intercepted target can move after release.
            private bool UnsafeArea(float x,float z,float radius)
            {
                float limit=radius*radius;
                bool Within(SimUnit unit)=>unit.IsAlive && !unit.IsGhost && sim.CellDistance(unit.X,unit.Z,x,z)<limit;
                if(Within(leader))return true;
                foreach(var p in ours)if(Within(p))return true;
                if(sim.Shores[seat].Team!=0)
                    foreach(var p in others)if(sim.Allied(seat,p.Tribe) && Within(p))return true;
                foreach(var site in sim.dwellings)
                    if(sim.Allied(seat,site.Tribe) && sim.CellDistance(x,z,site.X,site.Z)<limit)return true;
                return false;
            }

            private bool Siege(int model)
            {
                float reach=sim.PlayerSpellRange(model);
                float clearance=model switch {4=>3,8=>6,14=>7,_=>5};
                DwellingSite target=null;
                float best=0;
                foreach(var site in sim.dwellings)
                {
                    if(!Rival(site.Tribe) || site.IsGuardPost || site.AssaultTarget?.Destroyed!=false ||
                        !site.Complete && site.Construction.Wood==0 ||
                        sim.CellDistance(leader.X,leader.Z,site.X,site.Z)>reach*reach ||
                        UnsafeArea(site.X,site.Z,clearance))continue;
                    float score=site.Complete ? 4 : 1;
                    if(site.Model==4)score+=2;
                    if(model!=4)
                        foreach(var near in sim.dwellings)
                            if(near!=site && near.Complete && near.Tribe==site.Tribe &&
                                sim.CellDistance(site.X,site.Z,near.X,near.Z)<36)score+=2;
                    if(score>best){target=site;best=score;}
                }
                return target!=null && Attempt(model,target.X,target.Z);
            }

            private bool Attempt(int model,float x,float z)
            {
                if(sim.SpellShots(model)==0 ||
                    model==11 && (UnsafeArea(x,z,3) || !sim.SwampGroundLasts(x,z)) || !sim.CastModel(model,x,z))return false;
                CastMade();
                return true;
            }

            private void CastMade()
            {
                Casts++;
                nextSpell=turn+(Brutal?12:96-skill*36);
            }

            private bool GuardTheSky()
            {
                if(skill==0 || sim.angels.Count==0)return false;
                var dragon=sim.SkyAt(seat,home.x,home.z,24);
                if(dragon==null)return false;
                foreach(var p in ours)
                {
                    if(p.Role!=UnitRole.Firewarrior || !Usable(p) || p.SkyTarget==dragon ||
                        p.IsGhost || p.BoardingBoat!=null || sim.CellDistance(p.X,p.Z,home.x,home.z)>225)continue;
                    if(sim.CellDistance(p.X,p.Z,dragon.X,dragon.Z)<=144)sim.FocusDragon(p,dragon.Id);
                }
                if(Usable(leader) && OnBank(leader,home) && !leader.HasDestination && !leader.HasAttackOrder &&
                    !sim.IsShamanCasting && sim.CellDistance(leader.X,leader.Z,home.x,home.z)>100)
                    sim.OrderMove(leader,home.x,home.z);
                return true;
            }

            private bool UseSpecialty()
            {
                var plan=Plan;
                if(sim.SpellShots(plan.first)+sim.SpellShots(plan.second)+sim.SpellShots(plan.siege)==0)return false;
                // Hard still takes an exposed opposing Shaman immediately.
                contacts.Clear();
                foreach(var other in others)
                {
                    if(!InSight(other) || other.IsAirborne || sim.DistanceSquared(leader,other)>256)continue;
                    if(skill==2 && other.Role==UnitRole.Shaman && !other.IsShielded && sim.SpellShots(3)>0 &&
                        sim.DistanceSquared(leader,other)<=sim.LightningRange*sim.LightningRange)return false;
                    contacts.Add(other);
                }
                bool Spend(int model,float x,float z)
                {
                    if(!Attempt(model,x,z))return false;
                    lastTactic=model;
                    return true;
                }
                if(sim.SpellShots(plan.siege)>0 && Siege(plan.siege))
                {
                    lastTactic=plan.siege;
                    return true;
                }
                if(contacts.Count==0)return false;
                bool Support(int model)
                {
                    if(sim.SpellShots(model)==0)return false;
                    if(model==9)
                    {
                        // A distraction at the front, never an empty home cast.
                        if(leader.Boat!=null || leader.InGuardTower)return false;
                        var nearest=contacts[0];
                        foreach(var rival in contacts)
                            if(sim.DistanceSquared(leader,rival)<sim.DistanceSquared(leader,nearest))nearest=rival;
                        if(sim.DistanceSquared(leader,nearest)>100)return false;
                        return Spend(model,leader.X,leader.Z);
                    }
                    bool friendly=model is 6 or 19;
                    SimUnit aim=null;
                    float best=0;
                    var group=friendly?ours:contacts;
                    foreach(var p in group)
                    {
                        if(p.Role==UnitRole.Shaman || !p.IsAlive || p.IsDying || p.IsGhost || p.IsInsideHut ||
                            p.Boat!=null || p.IsAirborne || sim.DistanceSquared(leader,p)>144)continue;
                        if(friendly)
                        {
                            if(p.InCombat && model==6 || p.IsInvisible || p.IsShielded || p.HutOrder!=null)continue;
                            bool nearEnemy=false;
                            foreach(var other in contacts)
                                if(sim.DistanceSquared(p,other)<=81){nearEnemy=true;break;}
                            if(!nearEnemy)continue;
                        }
                        else if(p.IsShielded || p.ListeningTo!=null)continue;
                        float rank=p.Role==UnitRole.Brave?1:2;
                        foreach(var nearby in group)
                            if(nearby!=p && nearby.IsAlive && !nearby.IsGhost && !nearby.IsInsideHut &&
                                sim.DistanceSquared(p,nearby)<(model==5?5f:2f))rank+=2;
                        if(model==11 && (!sim.SwampGroundLasts(p.X,p.Z) || UnsafeArea(p.X,p.Z,3)))continue;
                        if(rank<=best)continue;
                        aim=p;
                        best=rank;
                    }
                    if(aim==null || model==7 && best<2)return false;
                    if(aim.IsMoving && model is 7 or 11 or 5)
                    {
                        var intercept=Aim(aim,sim.PlayerSpellRange(model));
                        return Spend(model,intercept.x,intercept.z);
                    }
                    return Spend(model,aim.X,aim.Z);
                }
                return lastTactic==plan.first ? Support(plan.second) || Support(plan.first) :
                    Support(plan.first) || Support(plan.second);
            }

            private void PlayShaman(SimUnit threat)
            {
                if(leader.IsInsideHut && !leader.InGuardTower || sim.IsShamanCasting || leader.BoardingBoat!=null)return;
                if(skill>0 && sim.SpellShots(3)>0 && sim.angels.Count>0 &&
                    sim.SkyAt(seat,leader.X,leader.Z,sim.LightningRange) is {} dragon && sim.SkyBolt(dragon.Id,false))
                {
                    CastMade();
                    return;
                }
                // An incidental conversion clears an unfinished tower
                // entry. Finish walking up before spending that shot.
                if(watch!=null && !leader.InGuardTower && threat==null && !AtRisk())return;
                bool overReef=leader.Boat?.IsBalloon==true && !leader.Boat.IsThrown &&
                    design.Offshore(leader.X,leader.Z);
                // Boarding ends the walk, not the ability to cast. Use the
                // live deck range and leave the boat's landing order intact.
                bool deck=leader.Boat!=null && !leader.Boat.IsThrown;
                if(!overReef && !Usable(leader) && !(skill==2 && leader.InCombat || deck))return;
                if(!overReef && deck && ProtectCrossing && ScreenCrew())return;
                if(!Brutal && !overReef && Attempt(13,leader.X,leader.Z))return;
                if(!overReef && BreakBlockade && sim.SpellShots(14)>0 && Siege(14))return;
                if(!Brutal && !overReef && UseSpecialty())return;
                var hero=leader;
                if(skill==2)
                {
                    if(BattleCast(overReef) || overReef)return;
                }
                else
                {
                    SimUnit target=threat;
                    float best=target==null ? float.MaxValue : sim.DistanceSquared(hero,target);
                    int nearby=0;
                    float range=sim.LightningRange;
                    foreach(var other in others)
                    {
                        if(!VisibleEnemy(other))continue;
                        float d=sim.DistanceSquared(hero,other);
                        if(d>range*range)continue;
                        if(d<36)nearby++;
                        if(skill>0 && other.Role==UnitRole.Shaman)d-=60;
                        if(d>=best)continue;
                        target=other;best=d;
                    }
                    if(target!=null)
                    {
                        if(target.Role==UnitRole.Shaman && Attempt(3,target.X,target.Z))return;
                        if(nearby>1 && Attempt(7,target.X,target.Z))return;
                        if(nearby>2 && Attempt(5,target.X,target.Z))return;
                        if(Attempt(2,target.X,target.Z) || Attempt(3,target.X,target.Z))return;
                    }
                    if(overReef)return;
                    if(nearby>0 && Attempt(9,hero.X,hero.Z))return;
                    if(nearby>0 && Attempt(19,hero.X,hero.Z))return;
                }
                if(bridging)return;
                if(skill>0 && sim.SpellShots(17)>0 && (skill==1 || contacts.Count==0) && RecruitGroup())return;
                if(skill==0 && sim.SpellShots(17)>0)
                {
                    WildPerson chosen=null;
                    float close=sim.ConvertRange*sim.ConvertRange;
                    foreach(var wild in sim.wildmen)
                    {
                        if(!wild.IsWild)continue;
                        float d=sim.CellDistance(hero.X,hero.Z,wild.X,wild.Z);
                        if(d>close)continue;
                        close=d;chosen=wild;
                    }
                    if(chosen!=null && Attempt(17,chosen.X,chosen.Z))return;
                }
                if(sim.SpellShots(13)>0 && Attempt(13,hero.X,hero.Z))return;
                var site=TargetBuilding(hero);
                if(site==null)return;
                float distance=sim.CellDistance(hero.X,hero.Z,site.X,site.Z);
                if(distance>=16 && Attempt(16,site.X,site.Z))return;
                if(Brutal)
                {
                    if(Attempt(8,site.X,site.Z) || Attempt(14,site.X,site.Z) || Attempt(4,site.X,site.Z))return;
                }
                else if(sim.SpellShots(4)>0 && Siege(4))return;
                if(distance>4)Attempt(2,site.X,site.Z);
            }
        }
    }
}
