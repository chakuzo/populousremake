using System;
using System.Linq;
using PopulousRemake;

internal static class BuildingReliefChecks
{
    private static void Check(bool value,string detail)
    {
        if (!value) throw new InvalidOperationException("Building relief failed at "+detail);
    }

    internal static void Run()
    {
        foreach (int model in new[]{1,4,5,6,7,8,15})
        for (int facing=0;facing<4;facing++)
            Encounter(model,facing,4752,0);

        // These approaches used to stall after a shove put a formation slot
        // behind the corner, or the anchor one stride inside the footprint.
        Encounter(1,2,4768,0);
        Encounter(4,2,5841,3);
        Encounter(4,3,5841,3);
        Encounter(6,2,5122,1);
        Encounter(7,0,4935,2);
        Encounter(15,0,4752,1);
        CancelOrReplay();
        Console.WriteLine("Building relief passed for the Shaman, returning residents, groups, corners and replacement orders.");
    }

    private static (IslandSimulation sim,DwellingSite site,SimUnit rival) Raid(int model,int facing,int seed)
    {
        var field=new Program.Field(48);
        for (int z=0;z<48;z++) for (int x=0;x<48;x++) field.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(field,6,6,new[]{(6f,7f),(6f,8f),(7f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,38,38),(Tribe.Dakini,UnitRole.Brave,40,40)},seed);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var site=sim.PlaceSettlementPlan(Tribe.Blue,model,20,20,facing);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=hut.RequiredWood;
        field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,facing);
        sim.Tick();
        Check(sim.RaiderAt(site)==null,"quiet settlement");
        var rival=sim.Enemies[1];
        rival.X=hut.ApproachX;
        rival.Z=hut.ApproachZ;
        Check(sim.OrderBuildingAttack(rival,site.Walls),"direct attack");
        for (int t=0;t<135 && !rival.HittingBuilding;t++) sim.Tick();
        Check(rival.HittingBuilding && sim.RaiderAt(site)==rival,"raider identification");
        return (sim,site,rival);
    }

    private static void Encounter(int model,int facing,int seed,int number)
    {
        var (sim,site,rival)=Raid(model,facing,seed);
        string context=$"{model}/{facing}, seed {seed}, {number} guards";
        var hut=site.Construction;
        var door=new ReliefDoor(site);
        var guards=number==0 ? new[]{sim.Shaman} : sim.Braves.Take(number).ToArray();
        for (int i=0;i<guards.Length;i++)
        {
            var p=guards[i];
            p.X=hut.ApproachX-(2+i)*door.OutZ;
            p.Z=hut.ApproachZ+(2+i)*door.OutX;
            Check(sim.Orders.OrderAttack(p,sim.RaiderAt(site,i)),context+" acceptance");
        }
        int contact=-1,first=-1,last=-1;
        bool follow=false;
        sim.MeleeStrike+=(a,b,damage,counter)=>
        {
            if (damage==0) return;
            if (first<0) first=sim.TickNumber;
            last=sim.TickNumber;
        };
        for (int t=0;t<420;t++)
        {
            sim.Tick();
            if (contact<0 && rival.DoorwayClashTurn>=0) contact=rival.DoorwayClashTurn;
            if (rival.InCombat) Check(sim.RaiderAt(site)==null,context+" roof still targets a field fighter");
            if (contact>=0 && sim.TickNumber<=contact+7)
            {
                int age=sim.TickNumber-contact;
                var guard=rival.SettlementOpponent;
                Check(guard!=null && guard.InterruptedSettlement==site && guard.HutOrder==null &&
                    guard.Residence==null && !guard.InCombat && !rival.InCombat && rival.BuildingTarget==null,
                    context+" uninterrupted door fight");
                float along=(guard.X-door.InsideX)*door.OutX+(guard.Z-door.InsideZ)*door.OutZ;
                if (age>=0 && age<=6) Check(Math.Abs(along)<.012f,context+" guard left early");
                if (age==2) Check((rival.X-door.InsideX)*door.OutX+(rival.Z-door.InsideZ)*door.OutZ>.25f,
                    context+" raider was not ejected");
                if (age==7) follow=along>.2f;
            }
            if (!rival.IsAlive || guards.All(p=>!p.IsAlive)) break;
            if (last>=0) Check(sim.TickNumber-last<66,context+" stalled after knockback");
        }
        Check(follow && first>contact+7 && first<=contact+80,context+" no outdoor fight");
    }

    private static void CancelOrReplay()
    {
        var (sim,site,rival)=Raid(1,0,4752);
        var p=sim.Shaman;
        p.X=site.Construction.ApproachX;
        p.Z=site.Construction.ApproachZ;
        Check(sim.Orders.IssueCommandList(p,new[]{new FollowerCommand(FollowerAction.Opponent,target:rival)}),
            "attack from queue");
        for (int t=0;t<12 && p.Relief!=ReliefStage.Enter;t++) sim.Tick();
        Check(p.Relief==ReliefStage.Enter && p.DoorStep && p.HutOrder==null,"door never used");
        Check(sim.Orders.OrderMove(p,15,14) && p.Relief==ReliefStage.None && !p.DoorStep &&
            p.InterruptedSettlement==null && p.SettlementOpponent==null,"move did not cancel");
        Check(sim.Orders.OrderAttack(p,rival),"second relief order");
        for(int t=0;t<48 && p.DoorwayClashTurn<0;t++)sim.Tick();
        Check(p.DoorwayClashTurn>=0 && sim.RaiderAt(site)==rival,"door defence lost its target");
        Check(!sim.Orders.OrderMove(p,14,15),"abandoned the doorway during contact");
        for(int t=0;t<64 && p.DoorwayClashTurn>=0;t++) sim.Tick();
        Check(p.DoorwayClashTurn<0 && rival.DoorwayClashTurn<0 && sim.RaiderAt(site)==null &&
            p.AttackTarget==rival && rival.AttackTarget==p,"locked doorway failed to become an outdoor fight");
    }
}
