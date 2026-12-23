using System;
using System.Linq;
using PopulousRemake;

internal static class DismantlingChecks
{
    static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Building commands: "+message);
    }

    internal static void Run()
    {
        var field=new Program.Field(64);
        for (int z=0;z<64;z++)
        for (int x=0;x<64;x++) field.SetHeight(x,z,224);
        var sim=IslandSimulation.CreateFourTribeMatch(field,9,8,
            Enumerable.Range(0,3).Select(i=>(6f+i,8f)).ToArray(),
            new[]{(Tribe.Dakini,UnitRole.Shaman,42,42),(Tribe.Dakini,UnitRole.Warrior,44,42)},4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        void Until(Func<bool> condition,int budget,string label)
        {
            int end=sim.TickNumber+budget;
            while (!condition() && sim.TickNumber<end) sim.Tick();
            Check(condition(),label);
        }
        var plan=sim.PlaceSettlementPlan(Tribe.Blue,1,10,15,0);
        sim.AddLooseTimber(8,12,300);
        Check(sim.OrderBuild(sim.Brave,plan),"plan worker");
        Until(()=>sim.Brave.WoodCarrying==100,200,"carrying a real load");
        var carrying=sim.Brave;
        Check(sim.CancelSettlementPlan(plan) && !sim.CancelSettlementPlan(plan) && carrying.HutOrder==null &&
            carrying.WoodCarrying==100,"cancelled plan single release retaining wood");
        Until(()=>carrying.WoodCarrying==0,37,"cancelled-plan carrier drop");
        Check(sim.WoodSources.Sum(e=>e.Wood)==300,"no loss or duplication on cancellation");

        var house=sim.PlaceSettlementPlan(Tribe.Blue,1,10,15,0);
        foreach (var worker in sim.Braves) sim.OrderBuild(worker,house);
        Until(()=>house.Complete,1500,"completed ordinary house");
        Check(!sim.CancelSettlementPlan(house),"completed house cannot be deleted as a marker");
        Check(sim.OrderEnterDwelling(sim.Shaman,house),"Shaman house entry");
        Until(()=>sim.Shaman.IsInsideHut,140,"Shaman inside");
        Check(sim.ReleaseSettlementOccupant(house,sim.Shaman) && !sim.Shaman.IsInsideHut &&
              !sim.ReleaseSettlementOccupant(house,sim.Shaman) && sim.Shaman.X==house.Construction.ExitX,"explicit exit and stale occupant");
        foreach (var worker in sim.Braves.Take(2)) Check(sim.OrderEnterDwelling(worker,house),"house entry");
        Until(()=>house.ResidentCount>=2,170,"two residents");
        int initialWood=sim.WoodSources.Sum(w=>w.Wood);
        Check(sim.SetSettlementDismantle(house,true) && house.ResidentCount==0 && house.WorkerCount>=2 &&
            !sim.OrderEnterDwelling(sim.Shaman,house),"dismantle evacuates and recruits real residents");
        Until(()=>house.Wood<300,180,"first timber reclaimed");
        Check(house.Walls.LastVisualLossTurn<0,"no assault debris on normal dismantle");
        Check(sim.SetSettlementDismantle(house,false) && !house.Dismantling,"Keep toggle");
        Until(()=>house.Complete,800,"Keep repaired without combat damage delay");
        Check(house.Wood==300 && sim.WoodSources.Sum(w=>w.Wood)==initialWood,"rebuild balanced regular timber");
        int before=sim.TickNumber;
        Check(sim.SetSettlementDismantle(house,true),"second dismantle");
        Until(()=>!sim.Dwellings.Contains(house),450,"last load removed");
        int removed=sim.TickNumber-before;
        Until(()=>sim.Braves.All(b=>b.WoodCarrying==0),40,"last carrier dropped real wood");
        Check(sim.WoodSources.Sum(w=>w.Wood)==initialWood+300 && !field.Buildings.Contains(house.X,house.Z) &&
            sim.Braves.All(b=>b.HutOrder!=house.Construction) && sim.Shaman.Residence==null,"three loads returned, plot/people released");
        var reused=sim.PlaceSettlementPlan(Tribe.Blue,1,10,15,0);
        foreach (var unit in sim.Braves.Take(3)) sim.OrderBuild(unit,reused);
        Until(()=>reused.Stage>=0,550,"foundation on reopened plot");
        int timber=reused.Wood,ground=sim.WoodSources.Sum(w=>w.Wood),hands=sim.Braves.Sum(w=>w.WoodCarrying);
        Check(!sim.CancelSettlementPlan(reused) && sim.SetSettlementDismantle(reused,true),"unfinished foundation uses normal dismantle");
        Until(()=>!sim.Dwellings.Contains(reused),400,"uncommissioned site dismantled");
        Until(()=>sim.Braves.All(b=>b.WoodCarrying==0),40,"foundation loads returned");
        Check(sim.WoodSources.Sum(w=>w.Wood)==ground+timber+hands && !field.Buildings.Contains(10,15),"foundation timber conserved");
        var enemy=sim.PlaceSettlementPlan(Tribe.Dakini,1,25,25,0);
        Check(enemy!=null && !sim.CancelSettlementPlan(enemy) && !sim.SetSettlementDismantle(enemy,true) &&
              !sim.ReleaseSettlementOccupant(enemy),"ownership of construction orders");
        var nearer=sim.PlaceSettlementPlan(Tribe.Blue,4,10,15,0);
        var farther=sim.PlaceSettlementPlan(Tribe.Blue,4,20,15,0);
        foreach (var site in new[]{nearer,farther}) { site.Construction.Stage=4; site.Construction.Wood=500; }
        sim.Tick();
        Check(sim.SendToNearestSettlement(sim.Shaman,4)==nearer && sim.SendToNearestSettlement(sim.Brave,4)==farther &&
            sim.SendToNearestSettlement(sim.Braves[1],4)==null,"nearest available tower, occupied tower and full fallback");
        Check(sim.SendToNearestSettlement(sim.Enemies[0],4)==null && sim.SendToNearestSettlement(sim.Braves[1],7)==null,
            "building-icon order respects ownership and available school type");
        Console.WriteLine($"Normal dismantle, Keep, foundation cancellation, house entry, evacuation and reclaimed wood passed ({removed} turns for three timber loads).");
    }
}
