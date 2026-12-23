using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void ReturningRecruits()
    {
        foreach(var task in new[]{"bed","project","hold","island","walk","late"})
        {
            var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Grand,8);
            var (sim,world)=World(new ShoreRules(Roster(2),training:true,map:map));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var tribe=task is "walk" or "project" ? Tribe.Dakini : Tribe.Blue;
            sim.SetViewer(tribe);
            foreach(var p in sim.MyPeople.Where(p=>p.Role==UnitRole.Brave))
                sim.Orders.HoldGround(p);
            var house=sim.Dwellings.First(h=>h.IsHouse && h.Tribe==tribe);
            int hx=house.Construction.ApproachX,hz=house.Construction.ApproachZ;
            int x=hx+37,z=hz;
            int level=house.Construction.TargetHeight;
            void Road(bool isolate)
            {
                for(int a=hx-1;a<=x+7;a++)
                for(int b=z-7;b<=z+7;b++)
                {
                    int ring=Math.Max(Math.Abs(x-a),Math.Abs(z-b));
                    world.SetHeight(a,b,isolate && ring is 5 or 6 ? 0 : level);
                }
            }
            Road(task is "island" or "late");
            var hero=sim.Leader;
            hero.Stop(); (hero.X,hero.Z)=(x-2,z);
            for(int t=0;t<60;t++)sim.Tick();
            DwellingSite plan=null;
            if(task=="project")
            {
                plan=sim.Orders.PlaceSettlementPlan(tribe,4,hx+14,hz,0);
                Check(plan!=null,"remote project");
            }
            sim.StartWildmen(new[]{((float)x,(float)z)});
            Check(sim.Orders.CastSpell(17,x,z),"convert on the other side of the island");
            for(int t=0;t<60 && sim.Wildmen[0].IsWild;t++)
            {
                (sim.Wildmen[0].X,sim.Wildmen[0].Z)=(x,z);
                sim.Tick();
            }
            var brave=sim.MyPeople.SingleOrDefault(p=>p.SeekingCamp);
            Check(brave!=null && !sim.Wildmen[0].IsWild,"distant recruit "+task);
            if(task=="hold")Check(sim.Orders.HoldGround(brave),"hold recruit");
            if(task=="walk")Check(sim.Orders.OrderGroundMove(brave,x+3,z),"send elsewhere");
            sim.SetViewer(tribe==Tribe.Blue ? Tribe.Dakini : Tribe.Blue);
            for(int t=0;t<125;t++)sim.Tick();
            if(task is "island" or "late")
            {
                Check(brave.IsAlive && brave.SeekingCamp && brave.Residence==null && brave.HutOrder==null && !brave.HasDestination,
                    "crossed an impassable channel");
                if(task=="island")continue;
                Road(false);
                for(int t=0;t<85;t++)sim.Tick();
            }
            if(task is "walk" or "hold")
            {
                Check(!brave.SeekingCamp && brave.HutOrder==null && brave.Residence==null &&
                    Math.Abs(brave.X-x-(task=="walk"?3:0))<1,"recruit ignored direct "+task+" order");
            }
            else if(task=="project")Check(brave.HutOrder==plan.Construction && plan.WorkerCount>0 && !brave.SeekingCamp,
                "new recruit missed available construction");
            else
            {
                Check(brave.Residence?.IsHouse==true && !brave.SeekingCamp,"failed to reserve a bed "+task);
                for(int t=0;t<580 && !brave.Sheltered;t++)sim.Tick();
                Check(brave.Sheltered && brave.Residence?.Tribe==tribe && brave.IsAlive,"recruit failed to walk home "+task);
            }
        }
        Console.WriteLine("Remote Converts took beds and work, followed direct orders and waited for a dry path before travelling.");
    }
}
