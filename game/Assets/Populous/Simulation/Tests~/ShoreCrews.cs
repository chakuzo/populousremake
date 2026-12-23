using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void RepairOccupiedHome()
    {
        // A resident already has this hut as an order. After damage the
        // same person can take a different job there, just once.
        var (sim,_)=World(new ShoreRules(Roster(2),training:true));
        for(int t=0;t<40;t++)sim.Tick();
        var home=sim.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.IsHouse && d.Complete);
        var brave=sim.MyPeople.First(u=>!u.IsInsideHut && u.Role==UnitRole.Brave);
        Check(sim.Orders.OrderEnterDwelling(brave,home),"send the repairer indoors");
        for(int t=0;t<250 && !brave.Sheltered;t++)sim.Tick();
        Check(brave.Sheltered && brave.Residence==home,"occupy the house");
        home.Walls.LoseWood(sim.TickNumber);
        Check(!home.Complete && sim.Orders.OrderBuild(brave,home),"resident repair order");
        Check(!brave.Sheltered && brave.Residence==null && !home.Occupants.Contains(brave) &&
            home.Construction.Workers.Contains(brave),"resident still inside after accepting repair");
        Check(sim.Orders.OrderBuild(brave,home) && home.WorkerCount==1,"repeat repair counted a second worker");
        for(int t=0;t<2000 && !home.Complete;t++)sim.Tick();
        Check(home.Complete,"resident could not repair its own home");
    }

    private static void TimberOnBank()
    {
        // The only exposed corner contributes a quarter unit of height.
        // The log and the route to the far tree both cross the map seam.
        var field=new Program.Field(48){CellNavigation=true};
        for(int z=0;z<48;z++)for(int x=0;x<48;x++)field.SetHeight(x,z,24);
        field.SetHeight(0,12,0);field.SetHeight(0,13,0);
        field.SetHeight(1,12,1);field.SetHeight(1,13,0);
        var sim=IslandSimulation.CreateFourTribeMatch(field,38,15,new[]{(44f,12f)},
            new[]{(Tribe.Matak,UnitRole.Warrior,22,35)},7319);
        sim.StartDwellings(new[]{(3,12,100)});
        sim.AddLooseTimber(0,12,100);
        var log=sim.WoodSources.Single(w=>w.IsLoose);
        var worker=sim.Braves[0];
        Check(field.WalkCell(0,12).HasLand && TerrainSurface.CellMean(field,0,12)==0 &&
            TerrainSurface.SpellAltitude(field,0,12)==0,"mixed shore test fixture");
        Check(sim.OrderGatherWood(worker,log),"loose log within reach of the shore");
        for(int t=0;t<110 && worker.ManualTimber;t++)sim.Tick();
        Check(worker.IsAlive && !worker.ManualTimber && log.Reserved==0 && log.Wood==0,
            "worker could not lift and set down a stranded log");
        Check(sim.OrderGatherWood(worker,sim.WoodSources.Single(w=>!w.IsLoose)),"cut the far tree");
        for(int t=0;t<110 && worker.WoodCarrying==0;t++)sim.Tick();
        Check(worker.WoodCarrying==100 && sim.OrderMove(worker,44,12),"carry the cut wood home");
        for(int t=0;t<160 && worker.ManualTimber;t++)sim.Tick();
        Check(worker.IsAlive && !worker.ManualTimber && sim.WoodSources.Any(w=>w.IsLoose &&
            w.Wood==100 && w.X==44 && w.Z==12),"return across the same bank");
        field.SetHeight(1,12,0);
        Check(!GridRoutes.CanTraverse(field,47,12,0,12) && field.WalkHeight(0,12)==0,
            "a submerged bank must revert to water");
    }

    private static void Builders()
    {
        TimberOnBank();
        RepairOccupiedHome();
        foreach(int seat in new[]{0,7})
        {
            var (sim,_)=World(new ShoreRules(Roster(8,8)));
            sim.SetViewer((Tribe)seat);
            var crew=sim.MyPeople.Take(5).ToArray();
            var spare=sim.MyPeople.Skip(5).ToArray();
            var plots=new DwellingSite[3];
            int start=sim.Shores[seat].Start;
            for(int p=0;p<3;p++)
            {
                var at=ShoreMap.Classic.Camp(start,p==2?-1:-6,p==0?2:p==1?-3:-6);
                plots[p]=sim.Orders.PlaceSettlementPlan((Tribe)seat,4,at.x,at.z,0);
                Check(plots[p]!=null,$"tower {p} {at}, {sim.AssessSettlementPlan((Tribe)seat,4,at.x,at.z,0).Reasons}");
            }
            foreach(var person in crew)Check(sim.Orders.OrderBuild(person,plots[0]),"first tower");
            foreach(var p in spare)Check(sim.Orders.HoldGround(p),"crew holds");
            var here=ShoreMap.Classic.Camp(start,4,-1);
            Check(sim.Orders.QueueAfterCurrent(crew[4],new FollowerCommand(FollowerAction.Walk,here.x,here.z)),"queue explicit march");
            var times=new[]{-1,-1,-1};
            while(sim.TickNumber<3400 && !plots.All(p=>p.Complete))
            {
                sim.Tick();
                for(int j=0;j<3;j++)if(plots[j].WorkerCount>0 && times[j]<0)times[j]=sim.TickNumber;
                if(plots[0].Complete && sim.TickNumber<plots[0].CompletedTurn+85)
                    Check(crew[4].HutOrder==null,"stole queued march");
                Check(spare.All(p=>p.HoldingGround && p.HutOrder==null),"stole held worker");
            }
            string report=string.Join(", ",plots.Select((p,j)=>$"{times[j]} to {p.CompletedTurn} ({p.Stage}/{p.Wood})"));
            Console.WriteLine($"Seat {seat+1}, three towers from one order, {report}");
            Check(plots.All(p=>p.Complete) && times[1]>=plots[0].CompletedTurn && times[1]-plots[0].CompletedTurn<=12 &&
                times[2]>=plots[1].CompletedTurn && times[2]-plots[1].CompletedTurn<=12,"construction handoff");
        }
        foreach(bool queue in new[]{false,true})
        {
            var (sim,_)=World(new ShoreRules(Roster(2,2)));
            var home=ShoreMap.Classic.Camp(0,-6,2);
            var site=sim.Orders.PlaceSettlementPlan(Tribe.Blue,4,home.x,home.z,0);
            var worker=sim.MyPeople[0];
            foreach(var p in sim.MyPeople.Skip(1))sim.Orders.HoldGround(p);
            var tree=sim.WoodSources.Where(s=>s.Wood>=100).OrderBy(s=>Math.Pow(home.x-s.X,2)+Math.Pow(home.z-s.Z,2)).First();
            Check(sim.Orders.OrderGatherWood(worker,tree),"tree order");
            var goal=ShoreMap.Classic.Camp(0,1,-5);
            if(queue)Check(sim.Orders.QueueAfterCurrent(worker,new FollowerCommand(FollowerAction.Walk,goal.x,goal.z)),"timber queue");
            int lifted=-1,joined=-1;
            while(sim.TickNumber<220 && site.Wood==0)
            {
                sim.Tick();
                if(lifted<0 && worker.WoodCarrying>0)lifted=sim.TickNumber;
                if(joined<0 && worker.HutOrder==site.Construction)joined=sim.TickNumber;
            }
            Console.WriteLine($"Timber, queued {queue}, lifted {lifted}, joined {joined}, delivered {site.Wood} at {sim.TickNumber}.");
            Check(lifted>=0 && (queue?joined<0 && site.Wood==0:joined==lifted && site.Wood>=100),"first load to the building or queued destination");
        }
    }

    private static void FightByWall()
    {
        // A steep launch ramp behind a defender gives each slide a downhill
        // acceleration into a solid wall. It must not freeze both fighters.
        var field=new Program.Field(48){CellNavigation=true};
        for(int z=0;z<48;z++)for(int x=0;x<48;x++)field.SetHeight(x,z,x<=24?240:48);
        field.Buildings.SetOccupied(26,24,24,24,true);
        var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(4f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Brave,24,24),(Tribe.Chumara,UnitRole.Warrior,24,24)},7319);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var a=sim.Enemies[0];var b=sim.Enemies[1];
        b.X+=.375f;
        Check(sim.OrderTribalAttack(a,b),"duel on a launch ramp");
        int hits=0;
        sim.MeleeStrike+=(p,q,d,r)=>hits++;
        for(int t=0;t<320 && a.IsAlive && b.IsAlive;t++)sim.Tick();
        Check(hits>1 && (!a.IsAlive || !b.IsAlive) && !b.GroundShoved,"opening shove never stopped at the wall");
    }

    private static void FireAcrossCliff()
    {
        // The quarry stands on an isolated crag across the map seam.
        // The shooter starts beyond range and must walk to a firing point.
        var field=new Program.Field(48);
        for(int z=0;z<48;z++)for(int x=0;x<48;x++)field.SetHeight(x,z,96);
        field.SetHeight(2,24,288);
        var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(4f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Firewarrior,38,24),(Tribe.Chumara,UnitRole.Warrior,2,24)},7319);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var shooter=sim.Enemies[0];var target=sim.Enemies[1];
        Check(GridRoutes.Find(field,38,24,2,24)==null,"test crag can be climbed");
        Check(sim.OrderFirewarriorAttack(shooter,target),"named attack on a crag");
        int initial=target.Life;
        for(int t=0;t<160 && target.Life==initial;t++)sim.Tick();
        Check(target.Life<initial && shooter.FirewarriorReleaseTurn>15 && shooter.X>44 && shooter.X<48,
            "Fire Warrior did not approach the near edge and fire across the seam");
    }

    private static void FireAcrossChannel()
    {
        var field=new Program.Field(48);
        for(int z=0;z<48;z++)for(int x=0;x<48;x++)field.SetHeight(x,z,x==0||x==24?0:96);
        var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(4f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Firewarrior,38,24),(Tribe.Dakini,UnitRole.Shaman,32,16)},7319);
        var tower=sim.PlaceSettlementPlan(Tribe.Blue,4,2,24);
        var hut=tower.Construction;
        hut.Wood=hut.RequiredWood;hut.Stage=4;
        field.Buildings.SetOccupied(2,24,hut.ApproachX,hut.ApproachZ,true,4);
        sim.Tick();
        var shooter=sim.Enemies[0];
        bool hit=false;
        sim.FirewarriorWallHit+=s=>hit|=s.Shooter==shooter && s.Wall==tower.Walls;
        Check(sim.OrderBuildingAttack(shooter,tower.Walls) && shooter.IsWaitingForRoute,"tower across the channel");
        for(int t=0;t<160 && !hit;t++)sim.Tick();
        Check(hit && shooter.X>44 && shooter.X<48,"shooter must fire from the near shore");
    }

    private static void DuelPacing()
    {
        FireAcrossCliff();
        FireAcrossChannel();
        FightByWall();
        static (int hits,int last,int first,float shove) Trial(int seed,UnitRole role)
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(4f,5f)},new[]{
                (Tribe.Dakini,role,24,24),(Tribe.Chumara,UnitRole.Brave,24,24)},seed);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var a=sim.Enemies[0];var b=sim.Enemies[1];
            b.X+=.375f;
            int n=0,first=-1,last=-1;
            float shove=0;
            sim.MeleeStrike+=(p,q,d,r)=>{
                Check(p.CombatAction is CombatAction.Push or CombatAction.Punch or CombatAction.Kick &&
                    p.StrikeDue==sim.TickNumber && sim.TickNumber-p.CombatActionTurn>=3 &&
                    sim.TickNumber<p.PoseEnds && r==0 && p.AttackTarget==q,"missing swing or invisible counter");
                if(first<0)first=sim.TickNumber;
                if(d>0){n++;last=sim.TickNumber;}
            };
            Check(sim.OrderTribalAttack(a,b),"duel order");
            for(int t=0;t<360;t++)
            {
                a.Life=a.MaxLife;b.Life=b.MaxLife;
                sim.Tick();
                if(first==sim.TickNumber)shove=b.X-24.375f;
                if(first<0)Check(b.X==24.375f && b.Life==b.MaxLife,"pre-contact displacement");
            }
            return(n,last,first,shove);
        }
        float baseline=0;
        foreach(var role in new[]{UnitRole.Brave,UnitRole.Warrior,UnitRole.Shaman})
        {
            int hits=0;
            float shove=0;
            for(int seed=4700;seed<4732;seed++)
            {
                var result=Trial(seed,role);
                Check(result.first>=4 && result.last>300 && result.shove>0,"duel stopped early "+role+" "+seed+" "+result);
                hits+=result.hits;
                shove+=result.shove;
            }
            Console.WriteLine($"{role} vs Brave, 32 x 30 seconds, {hits} visible blows. Mean opening step {shove/32:F3}.");
            if(role==UnitRole.Brave)baseline=shove;
            else Check(shove>baseline,"mass of "+role);
            Check(hits>32*19 && hits<32*52,"exchange rate "+role);
        }
        var (fight,_)=World(new ShoreRules(Roster(2,2)));
        for(int t=0;t<90;t++)fight.Tick();
        var hero=fight.Shaman;
        var rival=fight.LeaderOf(Tribe.Dakini);
        (rival.X,rival.Z)=(hero.X+.36f,hero.Z);
        Check(fight.Orders.OrderAttack(hero,rival),"staff attack");
        for(int t=0;t<12 && hero.SwingTarget==null;t++)fight.Tick();
        Check(hero.SwingTarget==rival,"opening staff gesture");
        int due=hero.StrikeDue;
        Check(!fight.Orders.OrderMove(hero,13,12) && !fight.OrderStop(hero),"attacker walked away");
        fight.SetViewer(Tribe.Dakini);
        Check(!fight.Orders.OrderMove(rival,13,12) && !fight.OrderStop(rival),"defender walked away");
        fight.SetViewer(Tribe.Blue);
        fight.GrantHeadShot(3);
        Check(fight.Orders.CastSpell(3,hero.X,hero.Z+3),"cast during melee");
        while(fight.TickNumber<=due)fight.Tick();
        Check(hero.ContactTurn!=due && hero.AttackTarget==rival && !fight.Orders.OrderMove(hero,13,12),
            "cast abandoned fight or delivered interrupted blow");
        Console.WriteLine("Both fighters held through a cast. Interrupted staff swing did no damage.");
    }
}
