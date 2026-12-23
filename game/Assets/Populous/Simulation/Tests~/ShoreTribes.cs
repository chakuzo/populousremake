using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Teams()
    {
        var slots=Roster(8,8);
        for(int i=0;i<8;i++)slots[i]=slots[i].With(team:i%2+1);
        var (sim,field)=World(new ShoreRules(slots));
        var followers=new SimUnit[8][];
        for(int i=0;i<8;i++)
        {
            var tribe=(Tribe)i;
            sim.SetViewer(tribe);
            followers[i]=sim.MyPeople.ToArray();
            Check(sim.MyShaman.Tribe==tribe && sim.Leader==sim.MyShaman && sim.MyPeopleCount==8 &&
                sim.MyPeople.All(p=>p.Tribe==tribe) && sim.OtherPeople.Count==63 &&
                sim.OtherPeople.All(p=>p.Tribe!=tribe),"perspective "+i);
            var home=ShoreMap.Classic.Camp(slots[i].Start);
            var ally=(Tribe)((i+2)%8);
            Check(!sim.Orders.OrderMove(sim.LeaderOf(ally),home.x,home.z),"moved ally");
            Check(!sim.Orders.OrderAttack(sim.MyPeople[0],sim.LeaderOf(ally)),"friendly order");
            Check(!sim.OrderTribalAttack(sim.MyShaman,sim.LeaderOf(ally)),"friendly AI attack");
            Check(!sim.Orders.OrderAttack(sim.MyPeople[0],sim.MyShaman),"own order");
            Check(sim.Orders.SetAllSpellCharging(true,true),"bulk charging");
            foreach(int id in new[]{13,16,18,20,21})
                Check(!sim.IsChargingSpell(id) && !sim.Orders.FocusSpellCharging(id) &&
                    !sim.Orders.SetSpellCharging(id,true),"forbidden rune");
            Check(sim.Orders.FocusSpellCharging(i+2),"charge focus");
            Check(sim.Orders.TryOrderGroupMove(sim.MyPeople,home.x,home.z+5,out int count) && count==8,"walk "+i);
        }
        for(int t=0;t<140;t++)sim.Tick();
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            var hero=sim.Leader;
            Check(sim.IsChargingSpell(i+2) && !sim.IsChargingSpell((i+1)%8+2),"crossed spell charges");
            Check(sim.SpellShots(i+2)>0 || sim.SpellChargeBalance(i+2).mana>=30000,"personal mana "+i);
            Check(sim.Orders.OrderAttack(followers[i][0],sim.LeaderOf((Tribe)((i+1)%8))),"attack "+i);
            Check(sim.Orders.OrderStop(followers[i][0]),"stop "+i);
            Check(sim.Orders.HoldGround(followers[i][1]),"hold "+i);
            Check(sim.Orders.OrderGuardShaman(followers[i][2],hero),"guard "+i);
        }
        var first=followers[0][0];
        var friend=followers[6][0];
        friend.X=first.X+.16f; friend.Z=first.Z;
        for(int i=0;i<98;i++)sim.Tick();
        Check(first.Life==first.MaxLife && friend.Life==friend.MaxLife &&
            first.AttackTarget==null && friend.AttackTarget==null,"allied proximity");
        var foe=followers[7][0];
        foe.X=first.X-.21f; foe.Z=first.Z;
        for(int i=0;i<100;i++)sim.Tick();
        Check(foe.Life<foe.MaxLife || first.Life<first.MaxLife,"idle defence");
        Console.WriteLine("Eight viewpoints and independent books, shared sides, no allied contact, automatic defence.");
    }

    private static void Village()
    {
        var (sim,field)=World(new ShoreRules(Roster(8,8)));
        var houses=new DwellingSite[8];
        var schools=new DwellingSite[8];
        var ports=new DwellingSite[8];
        var graduates=new int[8];
        sim.SettlementTrained+=(old,fresh)=>graduates[(int)fresh.Tribe]++;
        DwellingSite Place(int seat,int model,int x,int z,int turn=0)
        {
            var p=ShoreMap.Classic.Camp(sim.Shores[seat].Start,x,z);
            var site=sim.Orders.PlaceSettlementPlan((Tribe)seat,model,p.x,p.z,turn);
            Check(site!=null,$"seat {seat+1} {model} on {p} {sim.AssessSettlementPlan((Tribe)seat,model,p.x,p.z,turn).Reasons}");
            return site;
        }
        void Work(int seat,DwellingSite site,int first,int count)
        {
            foreach(var worker in sim.MyPeople.Skip(first).Take(count))
                Check(sim.Orders.OrderBuild(worker,site),$"seat {seat} could not start {site.Name}");
        }
        void WaitFor(DwellingSite[] plots,int timeout)
        {
            for(int i=0;i<timeout && plots.Any(p=>!p.Complete);i++)sim.Tick();
            Check(plots.All(p=>p.Complete),$"{plots[0].Name} unfinished at {sim.TickNumber} "+
                string.Join(" ",plots.Select(p=>$"{p.Stage}/{p.Wood}/{p.WorkerCount}")));
        }
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            houses[i]=Place(i,1,-6,2);
            schools[i]=Place(i,i%4+5,7,2);
            Work(i,houses[i],0,3);
            Work(i,schools[i],3,5);
        }
        WaitFor(houses,1350);
        WaitFor(schools,1550);
        int training=sim.TickNumber;
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            var point=ShoreMap.Classic.Camp(sim.Shores[i].Start,1,6);
            Check(sim.Orders.SetRallyPoint(schools[i].Construction,point),"school rally "+i);
            Check(sim.Orders.OrderTrain(sim.MyPeople[3],schools[i]),"school entrance "+i);
            Check(!sim.Orders.CancelSettlementPlan(houses[(i+2)%8]),"interfered with rival");
        }
        for(int i=0;i<1300 && graduates.Any(g=>g==0);i++)sim.Tick();
        Check(graduates.All(g=>g==1),"school graduates "+string.Join(" ",graduates));
        Console.WriteLine($"All eight huts and schools at turn {training}, all four roles graduated by {sim.TickNumber}.");
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            Check(sim.MyPeople[3].IsAlive && sim.MyPeople[3].Role==schools[i].TrainingRole &&
                !sim.OtherPeople.Contains(sim.MyPeople[3]),"graduate indexing "+i);
            int direction=ShoreMap.Classic.Seaward(sim.Shores[i].Start);
            ports[i]=Place(i,13,0,-10,direction);
            Work(i,ports[i],4,4);
        }
        WaitFor(ports,1950);
        Console.WriteLine($"Eight legal and complete Boat Huts at turn {sim.TickNumber}.");
    }
}
