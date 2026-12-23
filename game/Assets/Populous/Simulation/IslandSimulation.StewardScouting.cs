using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed partial class ShoreSteward
        {
            // An estimate a player could make from the field. A motionless
            // roof does not tell us who is inside, what the other player
            // is charging or where a disguised visitor really came from.
            private struct Estimate
            {
                internal int People,Warriors,Preachers,Ranged,Houses,Towers,Schools;
                internal int Threat=>People+Warriors+Ranged+Preachers*2+Towers;
                internal bool Exposed=>People<=3 && Houses+Towers+Schools==0;
                internal bool Growing=>People>EightShores.StartingBraves+1 || Houses>0 || Schools>0;
            }
            private readonly Estimate[] seen=new Estimate[ShoreRules.Seats];

            private void Survey()
            {
                Array.Clear(seen,0,seen.Length);
                foreach(var unit in others)
                {
                    if(!InSight(unit))continue;
                    ref var tribe=ref seen[(int)unit.Tribe];
                    tribe.People++;
                    switch(unit.Role)
                    {
                        case UnitRole.Warrior:tribe.Warriors++;break;
                        case UnitRole.Preacher:tribe.Preachers++;break;
                        case UnitRole.Firewarrior:tribe.Ranged++;break;
                    }
                }
                foreach(var site in sim.dwellings)
                {
                    if(!Rival(site.Tribe) || !site.Complete || site.Dismantling)continue;
                    ref var tribe=ref seen[(int)site.Tribe];
                    if(site.IsHouse)tribe.Houses++;
                    else if(site.Model==4)tribe.Towers++;
                    else if(site.TrainingRole.HasValue)tribe.Schools++;
                }
            }

            // A line of Fire Warriors without a Priest is vulnerable
            // to a close assault. Avoid sending that same force into
            // a sermon, where it could end up fighting for the enemy.
            private bool NeedMeleeScreen()
            {
                if(!Rival(opponent))return false;
                ref var enemy=ref seen[(int)opponent];
                return enemy.Ranged>=4 && enemy.Preachers==0;
            }

            private int nextSpy;
            internal void SpyReachedTarget()=>nextSpy=0;

            // Keep the fighting force intact before risking a worker.
            // If the Spy failed to reach a roof, give the watch time
            // to move away before training another.
            private bool ReadyForSpy()=>turn>=nextSpy && population>=18 && Raids>=3 &&
                roles[(int)UnitRole.Firewarrior]>=2 && roles[(int)UnitRole.Preacher]>=3;

            private int TrainingPriority(UnitRole role,int count)
            {
                int wish=role switch
                {
                    UnitRole.Warrior=>Math.Max(3,population/3),
                    UnitRole.Firewarrior=>Math.Max(2,population/5),
                    UnitRole.Preacher=>Math.Max(1,population/8),
                    UnitRole.Spy=>1,
                    _=>0
                };
                // Recruit the first available specialist ahead of a fourth
                // swordsman. Keep rebuilding a small mixed force after losses.
                if(skill==0)
                {
                    if(role==UnitRole.Warrior)return Math.Max(2,population/4)-count;
                    if(role is UnitRole.Preacher or UnitRole.Firewarrior)
                        return count==0?6:Math.Max(1,population/7)-count;
                }
                if(skill==1 && count==0 && role is UnitRole.Preacher or UnitRole.Firewarrior)wish+=4;
                if(Level==ShorePlayer.Hard)
                {
                    if(role==UnitRole.Preacher)wish+=2;
                    if(role==UnitRole.Warrior && Rival(opponent) && seen[(int)opponent].Preachers>0)
                        wish=Math.Max(1,wish-2);
                }
                if(!Brutal || !Rival(opponent))return wish-count;
                ref var enemy=ref seen[(int)opponent];
                if(role==UnitRole.Spy && !ReadyForSpy())return 0;
                // Grow a mixed column, then adapt the next few graduates
                // to the visible army. Keep the last workers out of school.
                if(role==UnitRole.Preacher)
                {
                    // Priests can turn an enemy melee line into our own
                    // screen. Keep a strong first group even in a small camp.
                    wish+=7;
                    if(count==0 && population>=10)wish+=3;
                    if(enemy.Warriors>=4 && enemy.Warriors>enemy.Ranged)wish+=2;
                }
                if(role==UnitRole.Firewarrior)
                {
                    if(count==0 && population>=12)wish+=2;
                    wish+=Math.Min(3,enemy.Preachers);
                    if(sim.SkyAt(seat,home.x,home.z,36)!=null)wish+=4;
                    else if(count>=2 && enemy.Preachers==0)return 0;
                }
                if(role==UnitRole.Warrior && (enemy.Preachers>0 || enemy.Ranged<=count))return 0;
                return wish-count;
            }

            // A target can disappear or be cut off after departure. Drop
            // the invalid walk so the Spy can choose a reachable roof.
            private bool Infiltrating(SimUnit spy)
            {
                if(spy.DisguiseReady>=0)return true;
                if(spy.IsWaitingForRoute && Usable(spy) && !spy.HasAttackOrder && spy.GuardedShaman==null &&
                    spy.BoardingBoat==null && spy.HutOrder==null && spy.CommandList==null &&
                    !sim.CanReachCell(spy,spy.GoalX,spy.GoalZ))sim.OrderStop(spy);
                return spy.SabotageTarget!=null;
            }

            private void SendSpy()
            {
                if(!Brutal || !Rival(opponent) || roles[(int)UnitRole.Spy]==0)return;
                foreach(var spy in ours)
                {
                    if(spy.Role!=UnitRole.Spy || !Free(spy) || spy.IsInsideHut ||
                       spy.DisguiseReady>=0 || spy.SabotageTarget!=null)continue;
                    DwellingSite target=null;
                    float best=float.MaxValue;
                    foreach(var site in sim.dwellings)
                    {
                        if(site.Tribe!=opponent || !site.Complete || site.IsGuardPost || site.Dismantling ||
                           site.AssaultTarget?.Destroyed!=false || site.AssaultTarget.IsBurning(turn))continue;
                        float d=sim.CellDistance(spy.X,spy.Z,site.X,site.Z);
                        if(site.Model==5 || site.IsBoatyard)d-=120;
                        if(site.Model==4)d+=100;
                        // A longer trip to an unguarded roof can be
                        // safer than walking past several sentries.
                        foreach(var guard in others)
                        {
                            if(guard.Tribe!=opponent || !InSight(guard))continue;
                            float distance=sim.CellDistance(site.X,site.Z,guard.X,guard.Z);
                            if(distance<64)d+=3*(64-distance);
                        }
                        if(d>=best || !sim.CanReachCell(spy,site.Construction.ApproachX,site.Construction.ApproachZ))continue;
                        best=d;target=site;
                    }
                    if(target==null)continue;
                    if(spy.DisplayTribe!=opponent)sim.OrderDisguise(spy,opponent);
                    else sim.OrderSabotage(spy,target.AssaultTarget);
                }
            }
        }
    }
}
