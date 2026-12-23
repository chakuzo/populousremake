using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static class FollowerCommandChecks
{
    private static void Check(bool condition,string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    private static IslandSimulation New()
    {
        var field=new Program.Field(64);
        for(int z=0;z<field.Size;z++)
        for(int x=0;x<field.Size;x++) field.SetHeight(x,z,256);
        return IslandSimulation.CreateFourTribeMatch(field,12,15,new[]{(12f,16f),(13f,16f),(14f,17f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,44,46),(Tribe.Chumara,UnitRole.Shaman,44,40),
                (Tribe.Matak,UnitRole.Shaman,40,46)},4752);
    }

    private static FollowerCommand Walk(int x,int z) => new FollowerCommand(FollowerAction.Walk,x,z);
    private static FollowerCommand At(DwellingSite site) => new FollowerCommand(FollowerAction.Settlement,target:site);
    private static void TickUntil(IslandSimulation sim,Func<bool> ready,string detail,int max=1500)
    {
        for(int i=0;i<max && !ready();i++) sim.Tick();
        Check(ready(),detail);
    }

    private static void BoardingList()
    {
        var world=new Program.Field(48){CellNavigation=true};
        for(int z=0;z<world.Size;z++)
        for(int x=0;x<14;x++)world.SetHeight(x,z,64);
        var start=Enumerable.Range(0,8).Select(i=>(12f,10f+i%3)).ToArray();
        var sim=IslandSimulation.CreateFourTribeMatch(world,7,10,start,new[]{(Tribe.Matak,UnitRole.Brave,6,32)},4752);
        var first=sim.LaunchVehicle(Tribe.Blue,1,14,12);
        var second=sim.LaunchVehicle(Tribe.Blue,1,14,15);
        foreach(var person in sim.Braves)
        {
            Check(sim.Orders.IssueCommandList(person,new[]{new FollowerCommand(FollowerAction.Board,target:first)}),"First boat");
            Check(sim.Orders.IssueCommandList(person,new[]{new FollowerCommand(FollowerAction.Board,target:second)},true),"Second boat");
        }
        TickUntil(sim,()=>first.Passengers.Count==5 && second.Passengers.Count==3,"Eight boarders did not fill the first boat before the next");
        Check(sim.Braves.All(p=>p.Boat!=null),"A member of the party was left on shore");
    }

    private static void ShipToShoreAttack()
    {
        var world=new Program.Field(64){CellNavigation=true};
        for(int z=0;z<world.Size;z++)
        for(int x=0;x<world.Size;x++)
            if (x<14 || (x>=30 && x<50)) world.SetHeight(x,z,64);
        var sim=IslandSimulation.CreateFourTribeMatch(world,7,10,new[]{(12f,12f)},
            new[]{(Tribe.Matak,UnitRole.Brave,34,12),(Tribe.Matak,UnitRole.Shaman,40,39)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,14,12);
        var rider=sim.Brave;
        var opponent=sim.Enemies.Single(e=>e.Role==UnitRole.Brave);
        opponent.SetLife(1);
        var board=new FollowerCommand(FollowerAction.Board,target:boat);
        var attack=new FollowerCommand(FollowerAction.Opponent,target:opponent);
        Check(sim.Orders.IssueCommandList(rider,new[]{board,attack}) &&
            sim.Orders.IssueCommandList(rider,new[]{Walk(39,20)},true),"boarding and assault orders rejected");
        TickUntil(sim,()=>rider.Boat==boat && rider.VoyageTarget==opponent,"attack did not launch");
        for (int i=0;i<8;i++) sim.Tick();
        Check(rider.VoyageTarget==opponent && rider.CommandList?.Index==1 && boat.Landing.Contains(rider),
            "a later walk interrupted an attack at sea");
        TickUntil(sim,()=>rider.Boat==null && (rider.AttackTarget==opponent || !opponent.IsAlive),
            "the rider did not carry the order ashore");
        TickUntil(sim,()=>!opponent.IsAlive && rider.CommandList==null && !rider.IsMoving &&
            Math.Abs(rider.X-39)<1 && Math.Abs(rider.Z-20)<1,"the march after the attack never finished");
        Console.WriteLine("Queued orders crossed water, engaged a defender, then walked inland.");
    }

    private static void SharedStandingCells()
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++) field.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(field,14,17,
            Enumerable.Range(0,8).Select(i=>(12f+i,19f+i%2)).ToArray(),
            new[]{(Tribe.Dakini,UnitRole.Shaman,44,46)},4752);
        var party=sim.Braves.ToArray();
        (int,int)[] At(IEnumerable<SimUnit> people,int x,int z) => people
            .Select(p=>((int)Math.Round((p.X-x)*512),(int)Math.Round((p.Z-z)*512)))
            .OrderBy(v=>v.Item1).ThenBy(v=>v.Item2).ToArray();
        void Wait(params SimUnit[] people) => TickUntil(sim,()=>people.All(p=>p.Standing!=null && !p.IsMoving),
            "Party did not settle");
        var six=new[]{(-122,69),(-121,-71),(0,-140),(0,140),(121,-70),(121,70)};
        var five=new[]{(-124,39),(-76,-106),(0,130),(76,-105),(123,40)};
        Check(sim.Orders.TryOrderGroupMove(party.Take(6).ToArray(),26,20,out int count) && count==6,
            "Group ground order");
        Check(party.Take(6).All(p=>p.GoalX==26 && p.GoalZ==20),"Followers were sent to different tiles");
        Wait(party.Take(6).ToArray());
        Check(At(party.Take(6),26,20).SequenceEqual(six),"Six idle offsets differ from the original");
        Check(sim.Orders.OrderGroundMove(party[0],30,22),"Separate one person");
        Wait(party.Take(6).ToArray());
        Check(At(party.Skip(1).Take(5),26,20).SequenceEqual(five),"Remaining five did not close ranks");
        foreach(var person in party)
            Check(sim.Orders.IssueCommandList(person,new[]{Walk(30,26),Walk(32,26)}),"Queued group");
        TickUntil(sim,()=>party.All(p=>p.CommandList==null && p.Standing!=null && !p.IsMoving),"Queued party never settled");
        Check(party.All(p=>p.X>30.5f && p.X<33.5f && p.Z>24.5f && p.Z<27.5f) &&
            At(party,32,26).Distinct().Count()==8,"Queued ground arrivals overlapped or strayed");
        var central=party.Where(p=>p.Standing.Cell==26*64+32).ToArray();
        Check(central.Length==6 && At(central,32,26).SequenceEqual(six),"Wrong capacity at final waypoint");
        sim.ChangeFollowerTribe(central[0],Tribe.Dakini);
        Wait(central.Skip(1).ToArray());
        Check(At(central.Skip(1),32,26).SequenceEqual(five),"A converted follower held a place");
        Console.WriteLine("Shared destinations, six original standing offsets, overflow, departure and conversion passed.");
    }

    private static void WalkingArea()
    {
        // The faster builder query must agree with issuing an actual route
        // after terrain edits, wraparound and newly occupied doorways.
        const int n=16;
        var island=new Program.Field(n);
        var area=new GridRoutes.Reach(island);
        int samples=0;
        void Compare(int x,int z)
        {
            for(int k=0;k<n*n;k++)
            {
                int goal=k*79%(n*n),gx=goal%n,gz=goal/n;
                bool found=GridRoutes.Find(island,x,z,gx,gz)!=null;
                if(area.From(x,z,gx,gz)!=found)
                    throw new InvalidOperationException($"Builder route mismatch from {x},{z} to {gx},{gz} after {samples} probes.");
                samples++;
            }
        }
        for(int z=0;z<n;z++)
        for(int x=0;x<n;x++)island.SetHeight(x,z,x==3 || x==12 ? 0:x<6 && z==7 ? 370:150);
        Compare(1,4);
        island.SetHeight(3,5,134);
        Compare(1,4);
        island.Buildings.SetOccupied(3,5,3,3,true);
        Compare(1,4);
        island.Buildings.SetOccupied(3,5,3,3,false);
        Compare(1,4);
        island.CellNavigation=true;
        Compare(1,4);
        Compare(6,3);
        for(int i=0;i<n;i++)island.SetHeight(7,i,552);
        Compare(6,3);
        Compare(15,15);
        Console.WriteLine($"Builder reach matched {samples} walking orders on changing ground.");
    }

    private static void ShiftQueue()
    {
        var sim=New();
        var orders=sim.Orders;
        var journal=orders.Journal=new InfernoJournal(4752,false,"test");
        var p=sim.Braves[0];
        Check(orders.OrderGroundMove(p,20,16),"opening move");
        for(int i=0;i<16;i++)sim.Tick();
        Check(p.HasDestination && p.CommandList==null,"adopting a moving follower");
        float x=p.X,z=p.Z;
        for(int i=0;i<7;i++)Check(orders.QueueAfterCurrent(p,Walk(20+i,20+i)),"queue rejected leg "+i);
        Check(p.X==x && p.Z==z && p.GoalX==20 && p.GoalZ==16 && p.CommandList?.Steps.Length==8 &&
            p.CommandList.Index==0,"appending restarted the first leg");
        Check(!orders.QueueAfterCurrent(p,Walk(20,23)),"accepted a ninth unfinished leg");
        TickUntil(sim,()=>p.CommandList?.Index==2,"queue did not reach second corner");
        Check(orders.QueueAfterCurrent(p,Walk(28,26)) && p.CommandList.Index==0 && p.CommandList.Steps.Length==7,
            "finished legs took up capacity");
        var clone=New();
        foreach(var entry in journal.Entries)
        {
            while(clone.TickNumber<entry.Turn)clone.Tick();
            clone.Orders.Replay(entry);
        }
        Check(clone.InfernoStateFingerprint()==sim.InfernoStateFingerprint(),"follow-up orders did not replay");
        for(int t=0;t<350;t++) {sim.Tick();clone.Tick();}
        Check(p.CommandList==null && !p.HasDestination && Math.Abs(p.X-28)<1 && Math.Abs(p.Z-26)<1,
            "did not finish last shift command");
        Check(clone.InfernoStateFingerprint()==sim.InfernoStateFingerprint(),"queue diverged after reload");
        Check(orders.QueueAfterCurrent(p,Walk(14,20)) && orders.OrderStop(p) && p.CommandList==null &&
            !p.HasDestination,"could not stop a queued walk");
    }

    private static void MarchingOrders()
    {
        var sim=New();
        var group=sim.Braves.Append(sim.Shaman).ToArray();
        var orders=sim.Orders;
        var log=orders.Journal=new InfernoJournal(4752,false,"test");
        var first=sim.MarchGoals(group,20,16,false);
        Check(first!=null && first.Distinct().Count()==4 && first[3]==(20,16),"marching stations");
        Check(orders.OrderMarch(group,20,16,out var n) && n==4,"group move rejected");
        for(int i=0;i<4;i++)
            Check((group[i].GoalX,group[i].GoalZ)==first[i],"different order than assigned");
        for(int i=0;i<9;i++)sim.Tick();
        var next=sim.MarchGoals(group,20,22,true);
        Check(next.Distinct().Count()==4 && next[3]==(20,22),"queued stations changed anchor");
        for(int i=0;i<4;i++)
            Check(orders.QueueAfterCurrent(group[i],Walk(next[i].x,next[i].z)),"adding a marching leg");
        var other=New();
        foreach(var entry in log.Entries)
        {
            while(other.TickNumber<entry.Turn)other.Tick();
            other.Orders.Replay(entry);
        }
        Check(sim.InfernoStateFingerprint()==other.InfernoStateFingerprint(),"march orders did not replay");
        for(int t=0;t<180;t++){sim.Tick();other.Tick();}
        Check(sim.InfernoStateFingerprint()==other.InfernoStateFingerprint(),"march diverged after replay");
        for(int i=0;i<4;i++)
            Check(Math.Abs(group[i].X-next[i].x)<.32f && Math.Abs(group[i].Z-next[i].z)<.32f,
                "member missed its final station");

        // A one-cell spit across the seam. There is room for two stations
        // with land just beyond the channel, out of reach of either one.
        var coast=new Program.Field(32);
        foreach(int x in new[]{31,0,2})coast.SetHeight(x,8,128);
        var shore=IslandSimulation.CreateFourTribeMatch(coast,0,8,new[]{(31f,8f),(0f,8f),(31f,8f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,2,8)},4752);
        var party=shore.Braves.Append(shore.Shaman).ToArray();
        var places=shore.MarchGoals(party,0,8,false);
        Check(places.Distinct().Count()==2 && places.All(cell=>cell.z==8 && (cell.x==0 || cell.x==31)),
            "shore formation crossed a channel");
        Check(shore.MarchGoals(party,1,8,false)==null,"accepted water");
        Console.WriteLine("March orders kept their centre, used connected ground and replayed both legs.");
    }

    private static void AttackMove()
    {
        IslandSimulation Create(bool divided=false, bool seam=false)
        {
            // This map uses literal walk cells. A single row of raw
            // vertices would slope into the sea on both sides.
            var field=new Program.Field(64){CellNavigation=!divided};
            for(int z=0;z<64;z++)
            for(int x=0;x<64;x++)
                field.SetHeight(x,z,divided && (z==17 || z==40) ? 0:256);
            var sim=IslandSimulation.CreateFourTribeMatch(field,11,9,new[]{(seam?60f:12f,16f)},
                new[]{(Tribe.Matak,UnitRole.Shaman,seam?0:20,28),(Tribe.Chumara,UnitRole.Shaman,44,34)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            // Leave the rival platform well away from the water. Its
            // opening ceremony would otherwise bridge the channel.
            sim.Enemies[0].Z=18;
            return sim;
        }
        FollowerCommand March(int x,int z) => new FollowerCommand(FollowerAction.Advance,x,z);
        foreach (bool seam in new[]{false,true})
        {
            var sim=Create(seam:seam);
            var unit=sim.Braves[0];
            var rival=sim.Enemies[0];
            int goal=seam?7:28;
            Check(sim.Orders.IssueCommandList(unit,new[]{March(goal,16)}),"Could not start the advance");
            TickUntil(sim,()=>unit.AttackTarget==rival && unit.InterruptedMarch.HasValue,"Missed an off-path rival",100);
            Check(sim.Orders.QueueAfterCurrent(unit,Walk(goal,12)),"Could not extend the interrupted advance");
            TickUntil(sim,()=>unit.InCombat,"Did not close for a strike",120);
            sim.DamagePerson(rival,rival.Life);
            TickUntil(sim,()=>unit.HasDestination && unit.GoalX==goal && unit.GoalZ==16,"Skipped the original destination");
            TickUntil(sim,()=>!unit.HasDestination && unit.CommandList==null,"March did not yield to the queued move");
            Check(Math.Abs(unit.X-goal)<1 && Math.Abs(unit.Z-12)<1,"Wrong destination after a fight");
        }
        foreach (string test in new[]{"ordinary","bank","invisible","flee","replace","stop","shaman"})
        {
            var sim=Create(test=="bank");
            var unit=test=="shaman"?sim.Shaman:sim.Braves[0];
            if(test=="shaman") { unit.X=10;unit.Z=16; }
            var rival=sim.Enemies[0];
            if(test=="invisible")rival.IsInvisible=true;
            if(test=="bank")Check(!sim.Orders.IssueCommandList(unit,new[]{March(22,19)}),"Unreachable advance accepted");
            Check(sim.Orders.IssueCommandList(unit,new[]{test=="ordinary"?Walk(28,16):March(28,16)}),"Order rejected "+test);
            if(test=="ordinary" || test=="bank" || test=="invisible")
            {
                for(int i=0;i<180;i++) { sim.Tick(); Check(!unit.HasAttackOrder,"Wrong diversion "+test); }
                Check(unit.X>26,"Did not reach destination "+test);
                continue;
            }
            TickUntil(sim,()=>unit.AttackTarget==rival,"No encounter during "+test,145);
            rival.Z=29;
            if(test=="replace")Check(sim.Orders.OrderGroundMove(unit,12,11),"Replacement rejected");
            if(test=="stop")Check(sim.Orders.OrderStop(unit),"Stop rejected");
            for(int i=0;i<200;i++)sim.Tick();
            Check(!unit.HasAttackOrder && unit.CommandList==null && !unit.InterruptedMarch.HasValue,"Did not disengage "+test);
            Check(test=="stop"?unit.X<22:test=="replace"?unit.Z<13:unit.X>26,"Wrong route after "+test);
        }
    }

    internal static void Run()
    {
        AttackMove();
        WalkingArea();
        MarchingOrders();
        ShiftQueue();
        BoardingList();
        ShipToShoreAttack();
        SharedStandingCells();
        var sim=New();
        var guard=sim.Braves[0];var other=sim.Braves[1];
        var steps=new[]{Walk(16,16),Walk(16,21),Walk(19,21),Walk(19,17),
            Walk(22,17),Walk(22,23),Walk(25,23),Walk(25,25)};
        Check(!sim.Orders.IssueCommandList(guard,steps.Append(Walk(26,26)).ToArray()),"Accepted nine commands");
        Check(sim.Orders.IssueCommandList(guard,steps),"Rejected eight walks");
        for(int i=0;i<steps.Length-1;i++)
        {
            int index=i;
            TickUntil(sim,()=>guard.CommandList?.Index==index,"Missed leg "+index);
            Check(guard.GoalX==steps[i].X && guard.GoalZ==steps[i].Z,"Wrong destination");
        }
        TickUntil(sim,()=>guard.CommandList==null && !guard.HasDestination,"Did not finish eight walks");
        Check(guard.X==25 && guard.Z==25,"Final walking position");

        var posts=new[]{(18,23),(24,20),(26,27)}.Select(p=>sim.Orders.PlaceSettlementPlan(Tribe.Blue,17,p.Item1,p.Item2)).ToArray();
        Check(posts.All(p=>p!=null),"Guard Post placement");
        var circuit=posts.Select(At).ToArray();
        Check(sim.Orders.IssueCommandList(other,new[]{Walk(22,22)}),"First Ctrl order");
        for(int t=0;t<3;t++)sim.Tick();
        Check(other.IsMoving,"The first click waited for the modifier to lift");
        Check(sim.Orders.IssueCommandList(other,new[]{Walk(25,21)},true) && other.GoalX==22 && other.GoalZ==22,
            "Appending replaced a walk already in progress");
        TickUntil(sim,()=>other.GoalX==25 && other.GoalZ==21,"Second click did not follow the first");
        Check(sim.Orders.IssueCommandList(other,new[]{At(posts[0])}) && !other.CommandList.Patrol,"Single fire");
        Check(sim.Orders.IssueCommandList(other,new[]{At(posts[1])},true) && other.CommandList.Patrol && other.GuardStation==null,
            "Second guard fire did not change the single guard into a patrol");
        foreach(var person in new[]{guard,other}) Check(sim.Orders.IssueCommandList(person,circuit),"Rejected patrol");
        for(int n=0;n<7;n++)
        {
            int leg=n%3;
            TickUntil(sim,()=>guard.CommandList?.Index==leg,"Guard Posts did not repeat in order");
        }
        Check(sim.Orders.ReleaseWaiters()==0,"Release interrupted a patrol");
        Check(sim.Orders.OrderMove(other,12,14) && other.CommandList==null && guard.CommandList!=null,"Personal replacement");
        Check(sim.Orders.OrderStop(guard) && guard.CommandList==null,"Stop patrol");
        var wait=new[]{At(posts[0]),Walk(21,20),Walk(23,20)};
        Check(sim.Orders.IssueCommandList(guard,wait),"Guard and wait");
        for(int t=0;t<300;t++)sim.Tick();
        Check(guard.CommandList?.Index==0 && guard.GuardStation==posts[0] && guard.CommandList.CanRelease,"Guard left before signal");
        Check(sim.Orders.ReleaseWaiters()==1 && !guard.CommandList.CanRelease,"Release did not advance exactly one guard");
        TickUntil(sim,()=>guard.CommandList==null && !guard.HasDestination,"Not released to later orders");

        Check(sim.Orders.IssueCommandList(other,new[]{At(posts[0])}) && sim.Orders.ReleaseWaiters()==0 &&
            other.GuardStation==posts[0],"A single fire with no next order should ignore N");
        Check(sim.Orders.IssueCommandList(other,new[]{At(posts[1])},true) &&
            sim.Orders.IssueCommandList(other,new[]{Walk(16,18)},true),"Append after guard fires");
        Check(other.CommandList.Patrol && other.CommandList.CanRelease,"The fires should repeat until release");
        for(int i=0;i<180;i++) sim.Tick();
        Check(other.CommandList.Patrol && other.CommandList.Index<2,"Left a pair of fires early");
        Check(sim.Orders.ReleaseWaiters()==1 && other.CommandList.Index==2,"Release should skip the whole circuit");
        Check(sim.Orders.IssueCommandList(guard,circuit),"Post removal setup");
        Check(sim.RemoveGuardPost(posts[1]),"Remove middle post");
        TickUntil(sim,()=>guard.CommandList?.Index==2,"Removed post blocked the patrol");
        Check(sim.Orders.IssueCommandList(other,wait),"Wait again");
        Check(sim.Orders.OrderStop(other),"Stop while guarding");
        sim.AddLooseTimber(21,21,100);
        var tree=sim.WoodSources.Single(w=>w.IsLoose && w.X==21 && w.Z==21);
        Check(sim.Orders.IssueCommandList(other,new[]{At(posts[0]),new FollowerCommand(FollowerAction.Timber,target:tree),Walk(24,23)}),"Timber after fire");
        Check(sim.Orders.ReleaseWaiters()==1,"Release timber party");
        TickUntil(sim,()=>other.WoodCarrying==100,"The Brave did not pick up the requested timber");
        TickUntil(sim,()=>other.WoodCarrying==0 && other.CommandList==null,"The Brave did not deliver the bundle");
        Check(sim.WoodSources.Any(w=>w.IsLoose && w.X==24 && w.Z==23 && w.Wood>=100),"Wrong drop site");
        Console.WriteLine("Eight walk orders, repeating guard fires, one-person replacement, a removed post, wait signal and a timber delivery passed.");
    }
}
