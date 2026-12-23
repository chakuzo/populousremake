using System;
using System.Linq;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal bool SpyCooldown(SimUnit ourSpy,SimUnit rivalSpy)
        {
            using var authority=As(Tribe.Blue);
            var ai=stewards[0];
            if(!ai.TryFirstSpy())return false;
            SpyLitFire?.Invoke(rivalSpy);
            if(ai.AnotherSpy())return false;
            SpyLitFire?.Invoke(ourSpy);
            return ai.AnotherSpy();
        }

        internal SimUnit LandGuard(UnitRole role,(int x,int z) point)
        {
            var guard=new SimUnit(role,point.x,point.z,world.Size,Tribe.Blue,this);
            guard.SetLife(RollFollowerLife(role));
            AddSettlementPerson(guard);
            return guard;
        }

        internal void TestFront(int camp=-1)
        {
            using var scope=As(Tribe.Blue);
            stewards[0].TestFront(camp);
        }

        internal void ScoutStraggler(int raids)
        {
            using var scope=As(Tribe.Blue);
            stewards[0].ScoutStraggler(raids);
        }

        internal void ScoutTown()
        {
            using var authority=As(Tribe.Blue);
            stewards[0].LookForRoof();
        }

        internal (SimUnit target,int guards) AlarmCheck()
        {
            using var authority=As(Tribe.Blue);
            return stewards[0].SoundAlarm();
        }

        private sealed partial class ShoreSteward
        {
            internal void TestFront(int camp)
            {
                Census();
                opponent=Tribe.Dakini;
                if(camp>=0)SetCapital(camp);
                OrdersAtFront();
            }

            internal void ScoutStraggler(int raids)
            {
                opponent=Tribe.Dakini;
                Raids=raids;
                CheckOutliers();
            }

            internal void LookForRoof()
            {
                Census();
                opponent=Tribe.Dakini;
                SendSpy();
            }

            internal bool TryFirstSpy()
            {
                Census();
                opponent=Tribe.Dakini;
                // Stage a late census with one squad of each type
                // already in the field, then use the real school.
                population=24;
                townBraves=12;
                roles[(int)UnitRole.Warrior]=8;
                roles[(int)UnitRole.Firewarrior]=2;
                roles[(int)UnitRole.Preacher]=3;
                roles[(int)UnitRole.Spy]=0;
                // First check the plan with the school absent, then
                // put the completed training building back in the count.
                homes=6;
                schools[4]=schools[5]=schools[7]=schools[8]=1;
                schools[6]=0;
                Raids=2;
                if(AnotherSpy() || NeededBuilding()!=4)return false;
                Raids++;
                if(!AnotherSpy() || NeededBuilding()!=6)return false;
                schools[6]=1;
                roles[(int)UnitRole.Firewarrior]=6;
                // A 24-person camp still wants two Priests at eight. Fill
                // that need so the enrolment below can test Spy replacement.
                if(TrainingPriority(UnitRole.Preacher,8)<=TrainingPriority(UnitRole.Spy,0) ||
                    TrainingPriority(UnitRole.Preacher,10)>0)return false;
                roles[(int)UnitRole.Preacher]=10;
                Train();
                return Pupils==1 && nextSpy==turn+6*60*TicksPerSecond && !AnotherSpy();
            }

            internal bool AnotherSpy()=>TrainingPriority(UnitRole.Spy,0)>0;

            internal (SimUnit,int) SoundAlarm()
            {
                Census();
                var who=TownThreat();
                if(who!=null)Protect(who);
                return (who,ours.Count(p=>p.AttackTarget==who || p.SermonTarget==who));
            }
        }
    }
}

internal static partial class ShoreChecks
{
    private static void ScoutRoofs()
    {
        (int x,int z) Roof((int x,int z)? guards,bool visible)
        {
            var (sim,_)=World(new ShoreRules(Roster(2),7319,training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
            Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"put on a mask");
            for(int i=0;i<90;i++)sim.Tick();
            sim.SetViewer(Tribe.Dakini);
            var rival=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
            foreach(var guard in sim.MyPeople)
            {
                if(guards.HasValue && !guard.IsInsideHut)(guard.X,guard.Z)=guards.Value;
                guard.IsInvisible=!visible;
            }
            sim.SetViewer(Tribe.Blue);
            sim.Orders.OrderStop(spy);
            var approach=sim.Shores.Map.Camp(4,0,12);
            (spy.X,spy.Z)=approach;
            Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"plan a raid");
            sim.ScoutTown();
            var roof=spy.SabotageTarget;
            Check(roof!=null && spy.IsDisguised,"no site chosen by the disguised Spy");
            if(!guards.HasValue)Check(sim.SpyCooldown(spy,rival),"Spy school timing and replacement after our own torch");
            return (roof.X,roof.Z);
        }
        var first=Roof(null,false);
        Check(first==Roof(first,false),"an invisible guard affected the target");
        Check(first!=Roof(first,true),"the Spy ignored a guarded roof");
        Console.WriteLine("A Spy avoided a watched building. Only a friendly torch let it replace a Spy early.");
    }

    private static void LostRoad()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8);
        var (sim,_)=World(new ShoreRules(Roster(2),7319,training:true,map:map));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
        Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"mask for crossing");
        for(int i=0;i<90;i++)sim.Tick();
        var site=sim.Dwellings.First(s=>s.Tribe==Tribe.Dakini && s.IsHouse && s.Complete);
        sim.Orders.OrderStop(spy);
        Check(sim.Orders.OrderSabotage(spy,site.Walls) && spy.IsWaitingForRoute,"cut off the route to a roof");
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"take command of a stranded Spy");
        sim.TestFront();
        Check(spy.SabotageTarget==null && !spy.HasDestination && spy.IsDisguised,
            "a blocked Spy must keep the disguise and drop the unreachable target");
        (spy.X,spy.Z)=map.Camp(4);
        Check(sim.Orders.OrderSabotage(spy,site.Walls),"same Spy on the destination island");
        sim.TestFront();
        Check(spy.SabotageTarget==site.Walls && spy.IsDisguised,"interrupted a reachable infiltration");
        Console.WriteLine("A stranded Spy dropped an unreachable order and kept the next one after landing.");
    }

    private static void CutOffDoor()
    {
        foreach(var level in new[]{ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8);
            var (sim,field)=World(new ShoreRules(Roster(2),7319,training:true,map:map));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
            Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"mask for a landing");
            for(int i=0;i<90;i++)sim.Tick();
            sim.Orders.OrderStop(spy);
            (spy.X,spy.Z)=map.Camp(4);
            Check(sim.SetSteward(Tribe.Blue,level),"give the Spy to "+level);
            sim.TestFront();
            var first=spy.SabotageTarget;
            Check(first!=null && !spy.IsWaitingForRoute,"expected an accessible first roof");

            // Close just the preferred door. The other huts on this
            // island remain reachable, as in a raid after a terrain edit.
            int x=first.EntranceX,z=first.EntranceZ;
            var ground=new int[3,3];
            for(int i=0;i<3;i++)
            for(int j=0;j<3;j++)
            {
                ground[i,j]=field.GetHeight(x+i-1,z+j-1);
                field.SetHeight(x+i-1,z+j-1,0);
            }
            Check(sim.Orders.OrderStop(spy) && sim.Orders.OrderSabotage(spy,first) &&
                spy.IsWaitingForRoute,"close the approach to the first roof");
            sim.TestFront();
            var alternate=spy.SabotageTarget;
            Check(alternate!=null && alternate!=first && !spy.IsWaitingForRoute && spy.IsDisguised,
                level+" sent the Spy back to the same inaccessible door");
            sim.TestFront();
            Check(spy.SabotageTarget==alternate,"do not interrupt a valid approach");

            for(int i=0;i<3;i++)
            for(int j=0;j<3;j++)field.SetHeight(x+i-1,z+j-1,ground[i,j]);
            Check(sim.Orders.OrderStop(spy),"recall the Spy");
            sim.TestFront();
            Check(spy.SabotageTarget==first && !spy.IsWaitingForRoute,"the original route reopened");
        }
        Console.WriteLine("Hard and Brutal selected another accessible roof and noticed when a door reopened.");
    }

    private static void CutOffSpy()
    {
        foreach(var level in new[]{ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            var map=new ShoreMap(ShoreLayout.Heartland,ShoreScale.Standard,8);
            var (sim,field)=World(new ShoreRules(Roster(2),7319,training:true,map:map));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
            Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"mask before losing the road");
            for(int i=0;i<90;i++)sim.Tick();
            sim.Orders.OrderStop(spy);

            // Leave a pocket of dry ground away from both villages. The Spy
            // can walk to a nearby opponent but cannot reach the enemy camp.
            int x=map.Size/2;
            for(int i=-5;i<=5;i++)
            for(int j=-5;j<=5;j++)field.SetHeight(x+i,x+j,Math.Max(Math.Abs(i),Math.Abs(j))<4?384:0);
            (spy.X,spy.Z)=(x,x);
            sim.SetViewer(Tribe.Dakini);
            var other=sim.MyPeople.First(p=>!p.IsInsideHut && p.Role==UnitRole.Brave);
            sim.Orders.OrderStop(other);
            (other.X,other.Z)=(x+2,x);
            sim.SetViewer(Tribe.Blue);
            Check(sim.SetSteward(Tribe.Blue,level),"command the isolated Spy");
            sim.TestFront();
            Check(spy.IsDisguised && spy.DisguiseReady<0,"a lone patrol exposed a Spy while the army was intact");
            sim.Orders.OrderStop(spy);
            foreach(var p in sim.MyPeople.ToArray())
                if(p!=spy && p.IsAlive)sim.DamagePerson(p,p.Life,attacker:Tribe.Dakini);
            Check(sim.MyPeople.Count(p=>p.IsAlive)==1 && spy.IsAlive,"single survivor");

            other.IsInvisible=true;
            sim.TestFront();
            Check(spy.IsDisguised && spy.DisguiseReady<0,"invisible opponent prompted a challenge");
            sim.Orders.OrderStop(spy);
            other.IsInvisible=false;
            sim.TestFront();
            Check(spy.DisguiseReady>=0 && spy.IntendedDisguise==Tribe.Blue,
                level+" kept marching the last Spy towards an unreachable camp");
        }
        Console.WriteLine("The last cut-off Spy chose a visible local fight. An intact army kept the disguise.");
    }

    private static void OccupiedRefuge()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8);
        var (sim,_)=World(new ShoreRules(Roster(2),7319,training:true,map:map));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        for(int i=0;i<90;i++)sim.Tick();
        var camp=map.Camp(4);
        var squad=Enumerable.Range(0,5).Select(i=>sim.LandGuard(
            i%2==0 ? UnitRole.Warrior : UnitRole.Firewarrior,camp)).ToArray();
        var builder=sim.MyPeople.First(p=>p.Role==UnitRole.Brave && !p.IsInsideHut);
        sim.Orders.OrderStop(builder);
        (builder.X,builder.Z)=camp;
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Hard),"secure the captured village");
        sim.TestFront(4);
        var crew=squad.Where(p=>p.BuildingTarget!=null).ToArray();
        Check(crew.Length==3 && crew.All(p=>p.BuildingTarget.Owner==Tribe.Dakini) &&
            builder.BuildingTarget==null,"guard detail must clear a nearby hostile roof without taking builders");
        sim.TestFront();
        Check(squad.Count(p=>p.BuildingTarget!=null)==3 && crew.All(p=>p.BuildingTarget!=null) &&
            builder.BuildingTarget==null,"a second visit pulled additional defenders off duty");
        Console.WriteLine("Three guards challenged a remaining hostile roof in their new capital.");
    }

    private static void Scouting()
    {
        ScoutRoofs();
        LostRoad();
        CutOffDoor();
        CutOffSpy();
        OccupiedRefuge();
        // The two orders look alike until the visitor reaches the house.
        // A visible assault should draw an extra defender and take priority.
        foreach(bool pair in new[]{false,true})
        foreach(int stage in new[]{0,1,2})
        {
            var (sim,_)=World(new ShoreRules(Roster(2),7319,training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            for(int i=0;i<90;i++)sim.Tick();
            var house=sim.Dwellings.First(s=>s.Tribe==Tribe.Blue && s.IsHouse && s.Complete);
            var camp=sim.Shores.Map.Camp(0);
            sim.SetViewer(Tribe.Dakini);
            var raider=sim.MyPeople.First(p=>p.Role==UnitRole.Warrior && !p.IsInsideHut);
            var scout=sim.MyPeople.First(p=>p.Role==UnitRole.Brave && !p.IsInsideHut);
            sim.Orders.OrderStop(raider);
            (raider.X,raider.Z)=(house.Walls.EntranceX,house.Walls.EntranceZ);
            if(stage==0)Check(sim.Orders.OrderMove(raider,camp.x,camp.z),"walk past the house");
            else
            {
                Check(sim.Orders.OrderBuildingAttack(raider,house.Walls),"issue attack from the gate");
                raider.AtBuilding=stage==2;
            }
            if(pair)
            {
                sim.Orders.OrderStop(scout);
                (scout.X,scout.Z)=camp;
            }
            sim.SetViewer(Tribe.Blue);
            Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"enable the watch");
            var (target,n)=sim.AlarmCheck();
            var repeat=sim.AlarmCheck();
            Check(repeat==(target,n),"watch reassigned an active responder");
            var expected=pair && stage<2?scout:raider;
            Check(target==expected && n==(stage==2?4:3),
                $"alarm stage {stage}, pair {pair}, at {raider.X},{raider.Z} near {camp}, target {target?.Role}, responders {n}");
        }
        Console.WriteLine("Village defence reacted to work on the wall and ignored private orders.");
    }
}
