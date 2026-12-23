using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            // Range and damage are decided by the regular spell handlers.
            // Aim a little ahead of observed motion, never at an unseen
            // order, path node or opponent's mouse position.
            private (float x,float z) Aim(SimUnit person,float range)
            {
                float dx=GridRoutes.Delta(leader.X,person.X,design.Size);
                float dz=GridRoutes.Delta(leader.Z,person.Z,design.Size);
                if(Brutal && person.Boat is {} boat)
                {
                    // Estimate the crossing from the last visible frame.
                    // A turn at the helm can still dodge this cast.
                    const int ticks=10;
                    dx+=ticks*GridRoutes.Delta(boat.PreviousX,boat.X,design.Size);
                    dz+=ticks*GridRoutes.Delta(boat.PreviousZ,boat.Z,design.Size);
                }
                else if(person.IsMoving && person.Boat==null && !person.InGuardTower)
                {
                    float lead=Brutal ? .55f : .8f;
                    dx+=person.FacingX*lead;
                    dz+=person.FacingZ*lead;
                }
                float d=dx*dx+dz*dz;
                if(d>range*range)
                {
                    float scale=(range-.01f)/(float)Math.Sqrt(d);
                    dx*=scale;dz*=scale;
                }
                return (GridRoutes.Wrap(leader.X+dx,design.Size),GridRoutes.Wrap(leader.Z+dz,design.Size));
            }

            private bool InSight(SimUnit p) => p.InGuardTower ?
                p.IsAlive && !p.IsDying && !p.IsDisguised && !p.IsInvisible && Rival(p.Tribe) : VisibleEnemy(p);

            private bool AtRisk()
            {
                foreach(var p in others)
                    if(InSight(p) && sim.DistanceSquared(leader,p)<196)return true;
                return false;
            }

            // On a long sea front, Medium and Hard can bank a Shield
            // and use it once an escort has actually boarded.
            private bool ProtectCrossing=>!Brutal && skill>0 && Naval && Raids>=8;

            // If protected landings still fail, pay for Earthquake
            // against a safe group of buildings before the next push.
            private bool BreakBlockade=>ProtectCrossing && turn>=40*60*ShoreRules.NormalTurnsPerSecond;

            private bool ScreenCrew()
            {
                var ship=leader.Boat;
                if(ship==null || !(Brutal || ProtectCrossing) || sim.SpellShots(19)==0)return false;
                int exposed=0;
                foreach(var p in ship.Passengers)
                    if(p!=leader && !p.IsShielded && p.IsAlive && !p.IsGhost)exposed++;
                return exposed>=2 && Attempt(19,leader.X,leader.Z);
            }

            private int SupportSpell()
            {
                if(!Brutal || !Rival(opponent))return 7;
                ref var target=ref seen[(int)opponent];
                if(target.People>=8 && target.Warriors>=3)return 7;
                if(target.Towers>0 && target.Houses>=3)return 4;
                if(roles[(int)UnitRole.Firewarrior]>=3 || target.Ranged>=3)return 19;
                return 7;
            }

            // An empty rune has no battlefield value. Concentrate income
            // on a useful shot, then bank another or save for a siege.
            private void ChargeForBattle(bool locals)
            {
                bool pressure=AtRisk();
                int priority=SupportSpell();
                bool Need(int model,int count=1)=>sim.SpellShots(model)<count;
                if(pressure && Need(2) && Need(3))ChargeOnly(2);
                else if(locals && !pressure && Need(17))ChargeOnly(17);
                else if(!pressure && SaveForSiege)ChargeOnly(Plan.siege);
                else if(!Brutal && turn>=370 && !pressure && lastTactic!=Plan.first &&
                    Need(Plan.first))ChargeOnly(Plan.first);
                else if(!Brutal && PrepareSiege && !pressure && Need(Plan.siege) &&
                    (Naval || !Need(3)))ChargeOnly(Plan.siege);
                else if(Need(3))ChargeOnly(3);
                // Bank cover before a second attack spell. At sea
                // screen the crew early. On land, wait for contact.
                else if((Brutal || ProtectCrossing) && Need(19))ChargeOnly(19);
                else if(BreakBlockade && Need(14))ChargeOnly(14);
                else if(Need(2,2))ChargeOnly(2);
                // Protect the two cheap shots first. Crossing a channel
                // usually leaves time to charge support for the landing.
                else if(Brutal && Need(3,Naval ? 2 : 3))ChargeOnly(3);
                else if(!Brutal && (Need(Plan.first) || Need(Plan.second) ||
                    Need(Plan.siege) && turn>=1800))
                {
                    sim.SetAllSpellCharging(false,false);
                    ChooseSpecialty();
                }
                else if(Need(priority))ChargeOnly(priority);
                else if(!Brutal && Need(3,2))ChargeOnly(3);
                else if(Need(4))ChargeOnly(4);
                else if(Need(7))ChargeOnly(7);
                else if(Need(19))ChargeOnly(19);
                else if(Need(14))ChargeOnly(14);
                else if(Need(3,4))ChargeOnly(3);
                else if(Need(2,4))ChargeOnly(2);
                else ChargeOnly(8);
            }

            private readonly List<SimUnit> contacts=new();
            private int Crowd(float x,float z,float radius,bool followersOnly)
            {
                int strength=0;
                foreach(var p in contacts)
                {
                    if(followersOnly && (p.Role==UnitRole.Shaman || p.InGuardTower) ||
                       sim.CellDistance(x,z,p.X,p.Z)>radius*radius)continue;
                    strength+=p.Role==UnitRole.Brave ? 2 : 3;
                }
                return strength;
            }

            private bool SupportColumn()
            {
                if(sim.SpellShots(19)==0)return false;
                int most=0;
                SimUnit escort=null;
                foreach(var p in ours)
                {
                    if(!p.IsAlive || p.IsGhost || p.IsInsideHut || p.IsShielded || p.Boat!=null ||
                       p.Role==UnitRole.Brave || sim.DistanceSquared(leader,p)>36)continue;
                    int count=0;
                    foreach(var unit in ours)
                        if(!unit.IsGhost && unit.IsAlive && !unit.IsInsideHut && !unit.IsShielded &&
                           sim.DistanceSquared(p,unit)<3)count++;
                    if(count<=most)continue;
                    most=count;escort=p;
                }
                return most>=2 && Attempt(19,escort.X,escort.Z);
            }

            private bool BattleCast(bool overReef)
            {
                float range=sim.LightningRange;
                SimUnit rival=null;
                float nearest=float.MaxValue;
                contacts.Clear();
                foreach(var p in others)
                {
                    if(!InSight(p))continue;
                    float d=sim.DistanceSquared(leader,p);
                    if(d>(range+1)*(range+1))continue;
                    contacts.Add(p);
                    if(p.Role!=UnitRole.Shaman || p.IsShielded || d>=nearest)continue;
                    nearest=d;
                    rival=p;
                }
                if(rival!=null && sim.SpellShots(3)>0)
                {
                    var bolt=Aim(rival,range);
                    if((Brutal && rival.Boat!=null || sim.CellDistance(rival.X,rival.Z,bolt.x,bolt.z)<=2.3f) &&
                       Attempt(3,bolt.x,bolt.z))return true;
                }
                // A Lightning strike can hit more than one visible rider.
                if(Brutal && sim.SpellShots(3)>0)
                {
                    foreach(var contact in contacts)
                    {
                        if(contact.Boat==null || contact.IsShielded || contact.IsAirborne)continue;
                        int exposed=0;
                        foreach(var p in contacts)
                            if(p.Boat==contact.Boat && !p.IsShielded)exposed++;
                        if(exposed<2)continue;
                        var deck=Aim(contact,range);
                        if(Attempt(3,deck.x,deck.z))return true;
                    }
                }
                if(!overReef && ScreenCrew())return true;
                if(contacts.Count==0)return false;
                if(!overReef && sim.SpellShots(7)>0)
                {
                    int strength=0;
                    (float x,float z) rally=default;
                    foreach(var p in contacts)
                    {
                        if(p.InGuardTower || p.Role==UnitRole.Shaman || sim.DistanceSquared(leader,p)>
                           sim.HypnotismRange*sim.HypnotismRange)continue;
                        int value=Crowd(p.X,p.Z,1.7f,true);
                        if(value<=strength)continue;
                        rally=Aim(p,sim.HypnotismRange);
                        strength=value;
                    }
                    if(strength>=5 && Attempt(7,rally.x,rally.z))return true;
                }
                if(!overReef && sim.SpellShots(2)>0)
                {
                    float radius=sim.BlastRange;
                    int best=0;
                    (float x,float z) hit=default;
                    foreach(var p in contacts)
                    {
                        if(p.InGuardTower || p.IsAirborne || p.IsShielded ||
                           sim.DistanceSquared(leader,p)>(radius+1)*(radius+1))continue;
                        int score=Crowd(p.X,p.Z,2.25f,false);
                        if(p.Role==UnitRole.Shaman)score+=7;
                        else if(p.Role==UnitRole.Preacher)score+=4;
                        foreach(var ally in ours)
                            if(ally.IsAlive && !ally.IsInsideHut && sim.DistanceSquared(ally,p)<4)score-=2;
                        if(score<=best)continue;
                        best=score;hit=Aim(p,radius);
                    }
                    if(best>0 && Attempt(2,hit.x,hit.z))return true;
                }
                foreach(var p in contacts)
                {
                    if(p.IsShielded || p.IsAirborne || p.Role==UnitRole.Shaman)continue;
                    // A few survivors can be on a ledge the column cannot
                    // reach. Don't wait forever for a higher-value target.
                    if(sim.SpellShots(3)>0 && (p.InGuardTower || seen[(int)p.Tribe].Exposed ||
                        p.Role==UnitRole.Preacher && population<=3 || sim.SpellShots(3)>1 &&
                        (p.Role==UnitRole.Preacher || p.Role==UnitRole.Firewarrior)))
                    {
                        var bolt=Aim(p,range);
                        if(Attempt(3,bolt.x,bolt.z))return true;
                    }
                    if(!overReef && sim.SpellShots(5)>0 && Crowd(p.X,p.Z,2.6f,true)>=5 && Attempt(5,p.X,p.Z))return true;
                }
                if(overReef)return false;
                if(contacts.Count>=2 && Attempt(9,leader.X,leader.Z))return true;
                return SupportColumn();
            }
        }
    }
}
