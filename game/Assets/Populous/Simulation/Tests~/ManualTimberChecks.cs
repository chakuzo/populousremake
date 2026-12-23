using System;
using System.Linq;
using System.Collections.Generic;
using PopulousRemake;

internal static class ManualTimberChecks
{
    private static void Check(bool ok,string text) { if (!ok) throw new Exception("Manual timber: "+text); }

    internal static void Run()
    {
        var field=new Program.Field(48);
        for (int z=0;z<48;z++) for (int x=0;x<48;x++) field.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(10f,11f),(10f,12f),(10f,13f),(10f,14f)},
            new[]{(Tribe.Matak,UnitRole.Warrior,36,36)},4752);
        sim.StartDwellings(new[]{(11,11,200),(13,11,100)});
        var tree=sim.WoodSources[0];var spare=sim.WoodSources[1];var brave=sim.Braves[0];
        var cues=new List<string>();
        sim.ManualWoodSound+=(p,c)=>{if(p==brave)cues.Add(c);};
        int chops=0;sim.HutWorkSound+=(p,a)=>{if (p==brave && a==HutWorkAction.Chop)chops++;};
        void Until(Func<bool> test,string desc,int end=400)
        {
            for(int i=0;i<end && !test();i++)sim.Tick();
            Check(test(),desc);
        }
        Check(!sim.OrderGatherWood(sim.Shaman,tree) && !sim.OrderGatherWood(sim.Enemies[0],tree),"ineligible role gathering");
        Check(sim.OrderGatherWood(brave,tree) && tree.Reserved==100,"reserve tree");
        Until(()=>brave.WorkAction==HutWorkAction.Chop,"start hand action");int start=sim.TickNumber;
        for(int i=0;i<10;i++)sim.Tick();
        Check(sim.OrderMove(brave,10,11) && tree.Reserved==0 && tree.Wood==200 && brave.WoodCarrying==0,"interrupted harvest consumed timber");
        Check(sim.OrderGatherWood(brave,tree),"second approach");Until(()=>brave.WorkAction==HutWorkAction.Chop,"second hand action");start=sim.TickNumber;
        Until(()=>brave.WoodCarrying==100,"chopped load");
        Check(sim.TickNumber-start==19 && tree.Reserved==0 && chops==2,"native 19-turn chop or reservation cleanup");
        Check(sim.OrderMove(brave,16,13) && brave.WoodCarrying==100,"redirection dropped the bundle");
        Until(()=>brave.SetDownTurn>0,"carrier arrived");
        int arrived=sim.TickNumber;Until(()=>!brave.ManualTimber,"automatic set-down");
        var pile=sim.WoodSources.Single(p=>p.IsLoose);
        Check(sim.TickNumber-arrived==9 && pile.Wood==100 && pile.X==16 && pile.Z==13 && cues.Last()=="DROP_WOOD","stockpile deposited at wrong time or location");
        Check(sim.OrderGatherWood(brave,pile),"target real pile");Until(()=>brave.WorkAction==HutWorkAction.Chop,"loose pickup");start=sim.TickNumber;
        Until(()=>brave.WoodCarrying==100,"picked up loose wood");
        Check(sim.TickNumber-start==2 && pile.Wood==0 && pile.Reserved==0 && cues.Count(s=>s=="LIFT_WOOD")==2,"loose pickup delayed or duplicated timber");
        var house=sim.PlaceSettlementPlan(Tribe.Blue,1,20,14,0);
        Check(house!=null && sim.OrderBuild(brave,house) && brave.WoodCarrying==100 && !brave.ManualTimber,"plan did not accept carried wood");
        Until(()=>!brave.BringingWoodToSite,"carrier staged its load by the plan");
        Check(house.Wood==0 && sim.WoodSources.Any(p=>p.IsLoose && p.Wood==100 && p.X==20 && p.Z==12),"building absorbed carried timber before collection");
        Until(()=>house.Wood>=100,"delivered existing load to plan");
        Check(sim.OrderStop(brave),"finished delivery could not release its builder for the separate tree reservation check");
        var a=sim.Braves[1];var b=sim.Braves[2];var c=sim.Braves[3];
        Check(sim.OrderGatherWood(a,tree) && sim.OrderGatherWood(b,tree) && !sim.OrderGatherWood(c,tree),"group allocation exhausted its sources incorrectly");
        Check(a.Source==tree && b.Source==spare && tree.Reserved==100 && spare.Reserved==100,"two workers reserved the same load");
        sim.DamagePerson(b,b.Life);
        Check(spare.Reserved==0 && sim.OrderGatherWood(c,spare),"death leaked a tree reservation");
        sim.OrderStop(a);
        sim.OrderStop(c);
        sim.AddLooseTimber(14,16,100);
        sim.AddLooseTimber(14,16,100);
        var stack=sim.WoodSources.Last();
        Check(sim.OrderGatherWood(a,stack) && sim.OrderGatherWood(c,stack) && a.Source!=c.Source,"visible stack lost a separate load");
        Until(()=>a.WorkAction==HutWorkAction.Chop,"stack pickup");
        Check(sim.CanStopOrder(a) && sim.OrderStop(a) && stack.Reserved==0 && stack.Wood==100,"stop during hand action leaked a load");
        Until(()=>c.WoodCarrying==100,"loose timber held before retarget");
        int looseBefore=sim.WoodSources.Where(p=>p.IsLoose).Sum(p=>p.Wood);
        Check(sim.OrderGatherWood(c,spare) && c.WoodCarrying==0 && c.Source==spare &&
            sim.WoodSources.Where(p=>p.IsLoose).Sum(p=>p.Wood)==looseBefore+100,"new tree order lost previous load");
        Console.WriteLine("Manual tree and pile orders passed 19-turn chopping, two-turn pickup, nine-turn set-down, interrupted work, shared group stock and construction delivery.");
    }
}
