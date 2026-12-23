using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Inputs()
    {
        var slots=Roster(8,8);
        slots[1]=slots[1].With(team:1);slots[7]=slots[7].With(team:1);
        var (sim,world)=World(new ShoreRules(slots));
        var q=new Queue<ShoreOrder>();
        sim.Orders.Submit=o=>{q.Enqueue(o);return true;};
        bool Flush(Tribe seat)=>sim.Orders.Resolve(seat,q.Dequeue());
        var plans=new List<ShoreOrder>();
        for(int i=0;i<8;i++)
        {
            var seat=(Tribe)i;
            var p=ShoreMap.Classic.Camp(slots[i].Start,-6,2);
            sim.SetViewer(seat);
            var worker=sim.MyPeople[1];
            Check(sim.Orders.OrderMove(worker,p.x,p.z) && !worker.HasDestination,"local move ran before sequencing");
            Check(Flush(seat) && worker.HasDestination && q.Count==0,"queued move");
            Check(sim.Orders.RequestPlan(1,p.x,p.z,0,sim.MyPeople.Take(3).ToList()) &&
                sim.Dwellings.Count==i && Flush(seat) && sim.Dwellings[i].WorkerCount==3,"plan and workers");
            Check(sim.Orders.CancelSettlementPlan(sim.Dwellings[i]),"cancel");
            plans.Add(q.Dequeue());
            Check(sim.Orders.OrderMarch(sim.MyPeople,p.x,p.z+3,out int n) && n==8,"formation");
            while(q.Count>0)Check(Flush(seat),"individual destination");
        }
        sim.SetViewer(Tribe.Ivory);
        var foe=sim.Shaman;
        var own=sim.MyPeople[0];
        Check(!sim.Orders.OrderAttack(own,sim.LeaderOf(Tribe.Dakini)),"allied attack submitted");
        Check(sim.Orders.IssueCommandList(own,new[]{new FollowerCommand(FollowerAction.Opponent,target:foe)}) &&
            Flush(Tribe.Ivory) && own.AttackTarget==foe,"blue opponent from guest");
        Check(sim.Orders.OrderStop(own),"stop");
        var command=q.Dequeue();
        Check(!sim.Orders.Resolve(Tribe.Blue,command) && own.AttackTarget==foe,"impersonation");
        Check(sim.Orders.Resolve(Tribe.Ivory,command),"owner stop");
        var roof=sim.Dwellings[6];
        Check(sim.Orders.OrderBuildingAttack(own,roof.AssaultTarget),"attack plan");
        Check(sim.Orders.Resolve(Tribe.Blue,plans[0]) && Flush(Tribe.Ivory) && own.BuildingTarget==roof.AssaultTarget,
            "a shifted list redirected the order");
        Check(sim.Orders.OrderBuildingAttack(own,roof.AssaultTarget) && sim.Orders.Resolve(Tribe.Teal,plans[6]) &&
            !Flush(Tribe.Ivory),"demolished target");
        Check(!sim.Orders.Resolve(Tribe.Teal,plans[6]) && !sim.Orders.Resolve(Tribe.Blue,plans[7]),"stale or rival site");
        for(int i=1;i<8;i++)
            if(i!=6)Check(sim.Orders.Resolve((Tribe)i,plans[i]),"reindex "+i);
        Check(sim.Dwellings.Count==0,"cancelled live plans");
        for(int i=0;i<12;i++)sim.Tick();
        sim.Orders.OrderAttack(own,foe);
        Flush(Tribe.Ivory);
        int person=sim.Orders.UnitId(own);
        foreach(var invalid in new[]{
            new ShoreOrder(InfernoOrder.GatheringGroup,2,2,person,0),
            new ShoreOrder(InfernoOrder.GatheringGroup,2,2,person,person),
            new ShoreOrder(InfernoOrder.Charge,13,1),new ShoreOrder(InfernoOrder.Charge,16,1),
            new ShoreOrder(InfernoOrder.ApproachSpell,18,2,2,1),
            new ShoreOrder(InfernoOrder.Cast,2,BitConverter.SingleToInt32Bits(float.NaN),0),
            new ShoreOrder(InfernoOrder.GatheringCommands,person,(int)FollowerAction.Opponent,-1,0),
            new ShoreOrder(InfernoOrder.GatheringCommands,person,(int)FollowerAction.Patrol,128,0),
            new ShoreOrder(InfernoOrder.Place,1,1,1,0,sim.Orders.UnitId(foe)),
            new ShoreOrder(InfernoOrder.Gather,person,int.MaxValue),
            new ShoreOrder(InfernoOrder.Attack,person,int.MinValue),
            new ShoreOrder(InfernoOrder.Stop,0)
        })Check(!sim.Orders.Resolve(Tribe.Ivory,invalid),"accepted "+invalid.Kind);
        Check(own.AttackTarget==foe && q.Count==0,"invalid message modified order");
        Console.WriteLine("Order deferral, plans with workers, target identity and ownership across all eight seats.");
    }
}
