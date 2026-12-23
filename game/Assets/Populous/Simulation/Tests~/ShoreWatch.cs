using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void BattleWatch()
    {
        foreach(string task in new[]{"sermon","brawl","priest","watch","run","patrol","tower","stand","idle","hold"})
        {
            var rules=new ShoreRules(Roster(3),training:true);
            var (sim,map)=World(rules);
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            sim.SetSteward((Tribe)2,ShorePlayer.Human);
            for(int t=0;t<56;t++)sim.Tick();
            var (x,z)=rules.Map.Camp(6);
            SimUnit Friend(UnitRole role)=>sim.MyPeople.First(p=>p.Role==role && !p.IsInsideHut && p.Residence==null);
            SimUnit Rival(UnitRole role,Tribe owner=Tribe.Dakini)=>sim.Enemies.First(p=>p.Role==role && p.Tribe==owner && p.Residence==null);
            var hero=Rival(UnitRole.Shaman);
            var priest=Rival(UnitRole.Preacher);
            var shooter=Friend(UnitRole.Firewarrior);
            int released=0,first=0;
            sim.FirewarriorFired+=unit=>{if(unit!=shooter)return;if(released++==0)first=sim.TickNumber;};
            if(task=="sermon")
            {
                var listener=Friend(UnitRole.Brave);
                (priest.X,priest.Z)=(x,z);
                (listener.X,listener.Z)=(x+1,z);
                for(int t=0;t<26;t++)sim.Tick();
                Check(listener.ListeningTo==priest && listener.Conviction>10,"sermon fixture");
                (shooter.X,shooter.Z)=(x-4,z);
                int before=priest.Life;
                for(int t=0;t<48 && priest.Life==before;t++)sim.Tick();
                Check(priest.IsAlive && priest.Life<before && priest.SermonStart<0 &&
                    listener.Conviction==0 && listener.ListeningTo==null && released==1,"first hit did not release the listener");
                Check(!sim.OrderPreach(priest,x,z),"immediate recast");
                for(int t=0;t<15;t++){sim.Tick();Check(priest.SermonStart<0,"sermon restarted immediately");}
                continue;
            }
            if(task is "priest" or "brawl")
            {
                var other=sim.ChangeFollowerTribe(Rival(UnitRole.Preacher,(Tribe)2),Tribe.Dakini);
                (priest.X,priest.Z)=(x,z);
                (other.X,other.Z)=(x+.12f,z);
                var foe=task=="priest"?Friend(UnitRole.Preacher):sim.Shaman;
                (foe.X,foe.Z)=(x-1.45f,z);
                Check(sim.Orders.OrderAttack(foe,priest),"unconvertible opponent "+task);
                bool one=false,two=false;
                sim.MeleeStrike+=(a,b,d,_)=>{if(b!=foe || d<=0)return;if(a==priest)one=true;if(a==other)two=true;};
                for(int t=0;t<155 && !(one && two);t++)sim.Tick();
                Check(one && two,$"{task} both priests should land a strike, {one} {two}, order {other.HasAttackOrder}, combat {other.InCombat}");
                continue;
            }
            if(task is "idle" or "hold")
            {
                var defender=Friend(UnitRole.Warrior);
                (defender.X,defender.Z)=(x,z);
                (hero.X,hero.Z)=(x+6,z);
                if(task=="hold")Check(sim.Orders.HoldGround(defender),"hold warrior");
                for(int t=0;t<9;t++)sim.Tick();
                Check(task=="hold"?defender.HoldingGround && !defender.HasAttackOrder:defender.AttackTarget==hero,"notice or hold "+task);
                continue;
            }
            if(task=="tower")
            {
                var site=sim.Dwellings.Single(d=>d.Tribe==Tribe.Blue && d.Model==4);
                shooter=site.Garrison;
                Check(shooter?.Role==UnitRole.Firewarrior,"garrison");
                int high=TerrainSurface.SpellAltitude(map,site.X,site.Z);
                int bonus=high<256?0:Math.Min(4,(high+128)/256);
                (hero.X,hero.Z)=(site.X,site.Z-6-bonus);
                for(int t=0;t<12 && released==0;t++)sim.Tick();
                Check(released==1 && shooter.InGuardTower,"tower range "+bonus);
                continue;
            }
            if(task=="patrol")
            {
                (x,z)=rules.Map.Camp(0);
                z-=8;
            }
            (shooter.X,shooter.Z)=(x-4,z);
            (hero.X,hero.Z)=(x-4,z+(task=="patrol"?-4:4));
            if(task=="patrol")
            {
                var west=sim.Orders.PlaceSettlementPlan(Tribe.Blue,17,x-5,z);
                var east=sim.Orders.PlaceSettlementPlan(Tribe.Blue,17,x+5,z);
                Check(west!=null && east!=null,$"post {sim.AssessSettlementPlan(Tribe.Blue,17,x-5,z,0).Reasons}/{sim.AssessSettlementPlan(Tribe.Blue,17,x+5,z,0).Reasons}");
                Check(sim.Orders.OrderEnterDwelling(shooter,west),"patrol to first post");
                Check(sim.Orders.QueueAfterCurrent(shooter,FollowerCommand.AtSettlement(east)),"patrol to second post");
            }
            if(task=="stand")Check(sim.Orders.HoldGround(shooter),"hold for volleys");
            if(task=="run")Check(sim.Orders.OrderMove(shooter,x+5,z),"run");
            for(int t=0;t<10 && released==0;t++)sim.Tick();
            Check(released==1,"no shot at four cells while "+task);
            if(task=="watch")continue;
            if(task=="stand")
            {
                hero.X+=13;
                for(int t=0;t<50;t++)sim.Tick();
                Check(shooter.HoldingGround && Math.Abs(shooter.X-x+4)<.13f && !shooter.HasDestination,
                    "holding Fire Warrior chased a target");
                continue;
            }
            Check(!shooter.HasAttackOrder && shooter.MarchAfterVolley<=first+2,"abandoned "+task);
            int crossings=0;
            for(int i=0;i<(task=="patrol"?345:165);i++)
            {
                sim.Tick();
                if(Math.Abs(shooter.X-x-(crossings%2==0?5:-5))<1.1f)crossings++;
            }
            Check(task=="patrol"?shooter.CommandList?.Patrol==true && crossings>=3:Math.Abs(shooter.X-x-5)<.35f,
                $"resume {task}, crossed {crossings}, shots {released}");
        }
        Console.WriteLine("Sermon broken by a real volley, both priests fought, neighbourhood responses and firing on the move passed.");
    }
}
