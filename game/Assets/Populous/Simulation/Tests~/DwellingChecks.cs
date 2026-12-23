using System;
using System.Linq;
using PopulousRemake;

internal static class DwellingChecks
{
    internal static void Run()
    {
        void Check(bool value,string message)
        {
            if (!value) throw new InvalidOperationException("Hut construction and births: " + message);
        }
        CheckVolunteerSearch();
        var land = new Program.Field(48);
        for (int z=0; z<land.Size; z++)
        for (int x=0; x<land.Size; x++) land.SetHeight(x,z,128);
        var party = Enumerable.Range(0,6).Select(i=>((float)(5+i%3),(float)(5+i/3))).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(land,5,4,party,
            new[]{(Tribe.Dakini,UnitRole.Shaman,31,31),(Tribe.Dakini,UnitRole.Brave,28,27)},4752);
        sim.AddLooseTimber(6,8,300);
        sim.AddLooseTimber(26,25,500);
        var home=sim.PlaceDwelling(sim.Braves[0],10,8);
        var tower=sim.PlaceSettlementPlan(Tribe.Dakini,4,26,29,1);
        Check(home!=null && tower!=null && !sim.OrderBuild(sim.Braves[1],tower),"ownership or legal plan");
        Check(sim.PlaceSettlementPlan(Tribe.Chumara,1,11,8)==null,"overlapping reserved ground");
        for(int i=1;i<6;i++) Check(sim.OrderBuild(sim.Braves[i],home),"failed to assign the six Braves");
        Check(sim.OrderBuild(sim.Enemies[1],tower),"failed to assign a rival Brave");
        int firstDelivery=-1,foundation=-1,complete=-1,birth=-1,firstHouseholdGrowth=0;
        while (sim.TickNumber<2400 && !(home.Births>=2 && tower.Complete))
        {
            int previousWood=home.Wood;
            sim.Tick();
            if (home.Wood!=previousWood && !home.Complete)
                Check(sim.Braves.Any(p=>Math.Abs(p.X-(home.X-192/512f))<.01f &&
                    Math.Abs(p.Z-(home.Z+1))<.01f),"timber was handed in away from the native house plan centre");
            if (firstDelivery<0 && home.Wood>=100) firstDelivery=sim.TickNumber;
            if (foundation<0 && home.Stage>=0) foundation=sim.TickNumber;
            if (complete<0 && home.Complete) complete=sim.TickNumber;
            if (birth<0 && complete>=0 && sim.TickNumber>complete && (sim.TickNumber&3)==0)
            {
                firstHouseholdGrowth+=2*(home.ResidentCount+1);
                Check((home.Births>0)==(1133+firstHouseholdGrowth>=1187),"birth disagreed with the occupied hut counter");
                if (home.Births>0) birth=sim.TickNumber;
            }
        }
        Check(0<firstDelivery && firstDelivery<foundation && foundation<complete,"material, foundation and completion order");
        Check(home.Wood==300 && tower.Wood==500 && sim.WoodSources.Sum(t=>t.Wood)==0,"wood was invented or lost");
        Check(land.Buildings.Contains(home.X,home.Z) && land.Buildings.Contains(tower.X,tower.Z),"occupied footprint");
        Check(birth>complete && birth-complete<=108 && sim.ActiveBraveCount==8,"initial growth phase or roster count");
        Check(tower.Births==0 && home.ResidentCount>0 && home.ResidentCount<=3,"residence capacity or tower breeding");
        for(int i=0;i<2600;i++) sim.Tick();
        Check(home.Births==2 && home.Growth==0 && sim.Braves.Count==8,"one house exceeded its observed capacity of nine people");
        var resident=home.Occupants.First(unit=>unit.Sheltered);
        Check(sim.OrderMove(resident,8,12) && !resident.IsInsideHut && resident.Residence==null,"could not recall a resident");
        var stranded=sim.PlaceDwelling(resident,18,10);
        Check(stranded!=null,"second plan");
        for(int i=0;i<200;i++) sim.Tick();
        Check(stranded.Stage==-1 && stranded.Wood==0,"work advanced without a timber source");
        Check(!sim.OrderBuildingAttack(resident,home.Walls) && sim.OrderBuildingAttack(resident,tower.Walls),
            "constructed buildings did not respect tribe ownership");
        var walls = home.Walls;
        int residents = home.ResidentCount;
        for (int strike = 0; strike < 3; strike++)
        {
            walls.Hit(2010);
            sim.Tick();
        }
        Check(residents > 0 && walls.Destroyed && !sim.Dwellings.Contains(home) && home.ResidentCount == 0 &&
            !land.Buildings.Contains(home.X,home.Z) && sim.Braves.All(person => person.HutOrder != home.Construction),
            "destroying occupied housing stranded residents or kept its plot reserved");
        Check(sim.PlaceSettlementPlan(Tribe.Blue,1,home.X,home.Z,0) != null,"destroyed plot could not be rebuilt");
        Console.WriteLine($"Inferno housing passed six workers, ordinary movement, opposing tower, finite timber, occupancy and capped births. Delivery {firstDelivery}, foundation {foundation}, completion {complete}, birth {birth}.");
    }
    private static void CheckVolunteerSearch()
    {
        static IslandSimulation Match(int x,int z)
        {
            var land=new Program.Field(64);
            for (int j=0;j<land.Size;j++) for (int i=0;i<land.Size;i++) land.SetHeight(i,j,128);
            return IslandSimulation.CreateFourTribeMatch(land,4,4,
                Enumerable.Repeat(((float)x,(float)z),6).ToArray(),new[]{(Tribe.Dakini,UnitRole.Shaman,46,45)},4752);
        }
        static void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException("Blue volunteer search: "+message);
        }
        foreach (int mark in new[]{16,295})
        {
            var sim=Match(10,10);
            while (sim.TickNumber<mark) sim.Tick();
            var site=sim.PlaceSettlementPlan(Tribe.Blue,1,16,12);
            int due=mark==16 ? 258 : 386;
            while (sim.TickNumber<due-1) sim.Tick();
            Check(site.WorkerCount==0,"an empty marker borrowed a worker immediately");
            sim.Tick();
            Check(site.WorkerCount==6,"the six idle Braves failed to take the same marked hut");
        }
        var staggered=Match(10,10);
        var first=staggered.PlaceSettlementPlan(Tribe.Blue,1,14,11);
        var second=staggered.PlaceSettlementPlan(Tribe.Blue,1,10,15);
        for (int i=0;i<6;i++) staggered.Braves[i].VillageIdleTurns=257-3*i;
        for (int i=0;i<17;i++) staggered.Tick();
        Check(first.WorkerCount==4 && second.WorkerCount==2,"staggered personal searches did not pass the staffed hut");
        foreach (int dz in new[]{0,1})
        {
            var sim=Match(20,20+dz);
            var site=sim.PlaceSettlementPlan(Tribe.Blue,1,4,20);
            sim.Braves[0].VillageIdleTurns=257;
            sim.Tick();
            Check((site.WorkerCount==1)==(dz==0),"sixteen-cell construction search boundary");
        }
    }

}
