using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void ActiveEscorts()
    {
        foreach(string order in new[]{"protect","preach","shoot","move","waypoint","advance"})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Grand,8);
            var (sim,field)=World(new ShoreRules(Roster(2),training:true,map:map));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            for(int t=0;t<60;t++)sim.Tick();
            for(int z=5;z<32;z++)
            for(int x=4;x<40;x++)field.SetHeight(x,z,128);
            var seat=order is "preach" or "move" ? Tribe.Dakini : Tribe.Blue;
            var foe=seat==Tribe.Blue ? Tribe.Dakini : Tribe.Blue;
            var role=order=="preach"?UnitRole.Preacher:order=="shoot"?UnitRole.Firewarrior:UnitRole.Warrior;
            sim.SetViewer(foe);
            var enemy=sim.MyPeople.First(p=>p.Role==UnitRole.Brave && !p.IsInsideHut);
            Check(sim.Orders.HoldGround(enemy),"hold victim still for "+order);
            sim.SetViewer(seat);
            var leader=sim.Leader;
            var guard=sim.MyPeople.First(p=>p.Role==role && !p.IsInsideHut);
            leader.Stop();(leader.X,leader.Z)=(12,12);
            (guard.X,guard.Z)=(12,13);
            (enemy.X,enemy.Z)=(16,order=="shoot"?15:17);
            Check(sim.Orders.OrderGuardShaman(guard,leader) && sim.Orders.OrderMove(leader,27,12),"send escort "+order);
            int life=enemy.Life;
            bool Contact()=>order=="preach"?enemy.ListeningTo==guard:
                order=="shoot"?enemy.Life<life:guard.InCombat && enemy.InCombat;
            for(int t=0;t<145 && !Contact();t++)sim.Tick();
            Check(Contact() && guard.GuardedShaman==leader,
                $"{order} missed contact or lost assignment, guard {guard.X},{guard.Z} leader {leader.X} enemy {enemy.X},{enemy.Z}");
            bool overrideGuard=order is "move" or "waypoint" or "advance";
            if(overrideGuard)
            {
                Check(sim.Orders.OrderGroundMove(guard,7,21),"initial destination "+order);
                Check(sim.Orders.OrderGroundMove(guard,11,26),"latest destination "+order);
                if(order=="waypoint")Check(sim.Orders.QueueAfterCurrent(guard,new FollowerCommand(FollowerAction.Walk,8,26)),"add waypoint");
                if(order=="advance")Check(sim.Orders.IssueCommandList(guard,new[]{new FollowerCommand(FollowerAction.Advance,9,26)}),"delayed attack move");
                Check(guard.InCombat && guard.AfterFight!=null && guard.AttackTarget==enemy,"move released "+order);
                sim.SetViewer(foe);
                Check(!sim.Orders.OrderMove(guard,14,14),"foe replaced queued order");
                for(int t=0;t<8;t++)sim.Tick();
                Check(guard.AfterFight!=null && guard.AttackTarget==enemy,"left before end "+order);
            }
            if(order=="preach")
            {
                for(int t=0;t<165 && enemy.IsAlive;t++)sim.Tick();
                Check(!enemy.IsAlive && guard.GuardedShaman==leader && leader.X>21,"abandoned a sermon");
            }
            else if(overrideGuard || order=="protect")
            {
                for(int t=0;t<250 && enemy.IsAlive;t++)
                {
                    Check(!overrideGuard || guard.AfterFight!=null,$"walked out of the {order} exchange on {t}");
                    sim.Tick();
                }
                Check(!enemy.IsAlive && guard.IsAlive,"escort should win against a lone Brave, "+order);
            }
            else if(enemy.IsAlive)sim.DamagePerson(enemy,enemy.Life,attacker:seat);
            bool firstStop=false;
            for(int t=0;t<340;t++)
            {
                sim.Tick();
                firstStop|=Math.Abs(guard.X-11)<.9f && Math.Abs(guard.Z-26)<.9f;
            }
            float endX=order=="move"?11:order=="waypoint"?8:order=="advance"?9:leader.X;
            float endZ=overrideGuard?26:leader.Z;
            Check(guard.IsAlive && guard.AfterFight==null && guard.GuardedShaman==(overrideGuard?null:leader) &&
                (order!="waypoint" || firstStop) && Math.Abs(guard.X-endX)<1.4f && Math.Abs(guard.Z-endZ)<1.4f,
                $"after {order}, expected {endX},{endZ}, got {guard.X},{guard.Z}, leader {leader.X}, fighting {guard.InCombat} waiting {guard.AfterFight!=null}");
        }
        Console.WriteLine("Escorts engaged while travelling, finished sermons and regrouped. Walk, replacement, Shift and attack-move waited for contact to end.");
    }
}
