using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void ScoutStraggler()
    {
        var map=new ShoreMap(ShoreLayout.Crown,ShoreScale.Standard,8);
        var (sim,field)=World(new ShoreRules(Roster(2),training:true,map:map));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        sim.SetViewer(Tribe.Dakini);
        var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
        Check(sim.Orders.OrderDisguise(spy,Tribe.Blue),"copy the rival roster");
        for(int i=0;i<18;i++)sim.Tick();
        sim.SetViewer(Tribe.Blue);
        var scout=sim.MyPeople.First(p=>p.Role==UnitRole.Warrior);
        sim.Orders.OrderStop(scout);
        int c=field.Size/2;
        for(int z=-4;z<=4;z++)
        for(int x=-14;x<=4;x++)field.SetHeight(c+x,c+z,75);
        (spy.X,spy.Z)=(c,c);
        (scout.X,scout.Z)=(c-10,c);
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"staff the patrol");
        int checks=0;
        sim.SpyInspected+=(_,_)=>checks++;
        sim.ScoutStraggler(2);
        Check(!scout.HasDestination,"scout was sent before the camp fell");
        spy.IsInvisible=true;
        sim.ScoutStraggler(3);
        Check(!scout.HasDestination,"could see an invisible Spy");
        spy.IsInvisible=false;
        sim.ScoutStraggler(3);
        Check(scout.KeepsDestination(c,c) && checks==0 && spy.IsDisguised,"expected an approach, no remote reveal");
        sim.ScoutStraggler(3);
        Check(sim.MyPeople.Count(p=>p.KeepsDestination(c,c))==1,"multiple scouts on a single visitor");
        for(int i=0;i<200 && checks==0;i++)sim.Tick();
        Check(checks==1 && !spy.IsDisguised && SquaredGap(scout.X,scout.Z,spy.X,spy.Z)<=16,
            "the scout has to reach the visitor to make a challenge");
    }

    private static void StrandedSpy()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8,true);
        var (game,_)=World(new ShoreRules(Roster(2),825,training:true,map:map));
        game.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var spy=game.MyPeople.First(p=>p.Role==UnitRole.Spy);
        var sentry=game.Enemies.First(p=>p.Role==UnitRole.Warrior);
        Check(game.Orders.OrderAttack(spy,sentry),"borrow the Warrior's appearance");
        for(int i=0;i<22;i++)game.Tick();
        Check(spy.IsDisguised,"mask was not ready");
        var beach=map.Camp(2);
        game.Orders.OrderStop(spy);
        (spy.X,spy.Z)=beach;
        game.SetViewer(Tribe.Dakini);
        game.Orders.OrderStop(sentry);
        (sentry.X,sentry.Z)=(beach.x+6,beach.z);
        Check(game.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"take command of the Spy");
        for(int i=0;i<320 && !spy.InCombat;i++)game.Tick();
        Check(!spy.IsDisguised && (spy.InCombat || !spy.IsAlive || !sentry.IsAlive),
            $"stranded Spy kept copying the sentry at {spy.X},{spy.Z}, mask {spy.IsDisguised}, fighter {sentry.X},{sentry.Z}");
        Console.WriteLine("A Spy on a remote island used attack-move to engage an isolated sentry.");
    }

    private static void SpyLanding()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8);
        var seats=Roster(2);
        var (game,_)=World(new ShoreRules(seats,training:true,map:map));
        game.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        for(int i=0;i<96;i++)game.Tick();
        var spy=game.MyPeople.First(p=>p.Role==UnitRole.Spy);
        var pilot=game.MyPeople.First(p=>p.Role==UnitRole.Brave && !p.IsInsideHut);
        var berth=map.Camp(0,0,-14);
        var ship=game.LaunchVehicle(Tribe.Blue,1,berth.x,berth.z);
        Check(game.Orders.OrderBoard(pilot,ship),"launch spy transport");
        for(int i=0;i<340 && pilot.Boat==null;i++)game.Tick();
        Check(pilot.Boat==ship,"spy transport needs a crew");
        // Leave a spare seat. A full escort has priority over the Spy.
        foreach(var guard in game.MyPeople)
        {
            if(guard==pilot || guard==spy || guard.IsInsideHut || guard.Role==UnitRole.Shaman)continue;
            game.Orders.OrderStop(guard);
            (guard.X,guard.Z)=map.Camp(1);
        }
        Check(game.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"take command of naval raid");
        game.SetViewer(Tribe.Dakini);
        bool sailed=false,landed=false;
        var goal=map.Camp(seats[1].Start);
        for(int i=0;i<3200 && spy.IsAlive && !landed;i++)
        {
            game.Tick();
            if(spy.Boat!=null && spy.DisplayTribe==Tribe.Dakini)sailed=true;
            if(sailed && spy.Boat==null && Math.Abs(spy.X-goal.x)<20 && Math.Abs(spy.Z-goal.z)<20)
                landed=true;
        }
        Check(landed,$"Spy stayed home or missed the landing, sailed {sailed}, {spy.X},{spy.Z}, goal {goal}");
        Console.WriteLine("A Spy sailed in enemy colours with a crew and landed at the opposing camp.");
    }

    private static void SharedWatch()
    {
        // The first Medium roll on this seed misses, the second succeeds.
        // Sending two visitors at the same time still gives each one a roll.
        foreach(bool together in new[]{true,false})
        {
            var slots=Roster(4);
            slots[0]=slots[0].With(team:1);
            slots[3]=slots[3].With(team:1);
            slots[1]=slots[1].With(team:2);
            slots[2]=slots[2].With(team:2);
            var (sim,_)=World(new ShoreRules(slots,40116,training:true));
            for(int i=1;i<4;i++)sim.SetSteward((Tribe)i,ShorePlayer.Human);
            SimUnit Disguise(Tribe side)
            {
                sim.SetViewer(side);
                var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
                Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"prepare a coordinated visit");
                return spy;
            }
            var first=Disguise(Tribe.Blue);
            var second=together?Disguise(Tribe.Matak):null;
            for(int i=0;i<18;i++)sim.Tick();
            var camp=sim.Shores.Map.Camp(slots[1].Start);
            (first.X,first.Z)=(camp.x-1,camp.z);
            if(together)(second.X,second.Z)=(camp.x+1,camp.z);
            else
            {
                // An allied patrol of another tribe has its own watch.
                sim.SetViewer(Tribe.Chumara);
                var guard=sim.MyPeople.First(p=>p.Role==UnitRole.Warrior);
                sim.Orders.OrderStop(guard);
                (guard.X,guard.Z)=(camp.x+1,camp.z);
                Check(sim.SetSteward(Tribe.Chumara,ShorePlayer.Brutal),"allied patrol");
            }
            int missed=0,caught=0;
            sim.SpyInspected+=(tribe,pass)=>
            {
                if(pass && tribe==(together?Tribe.Dakini:Tribe.Chumara))caught++;
                else if(!pass && tribe==Tribe.Dakini)missed++;
                else Check(false,"inspection attributed to the wrong tribe");
            };
            sim.SetViewer(Tribe.Blue);
            Check(sim.SetSteward(Tribe.Dakini,ShorePlayer.Medium),"watch the camp");
            for(int t=0;t<4;t++)sim.Tick();
            Check(missed==1 && caught==1 && (together?first.IsDisguised!=second.IsDisguised:!first.IsDisguised),
                $"expected one miss and one catch, got {missed} and {caught} for {(together?"two visitors":"two watches")}");
        }
        Console.WriteLine("Simultaneous visitors and allied patrols made independent checks.");
    }

    private static void SeparatedWatch()
    {
        var (sim,field)=World(new ShoreRules(Roster(2),training:true));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
        var guard=sim.Enemies.First(p=>p.Role==UnitRole.Warrior);
        Check(sim.Orders.OrderDisguise(spy,Tribe.Dakini),"spy on a ledge");
        for(int i=0;i<18;i++)sim.Tick();
        int c=field.Size/2;
        for(int z=-8;z<=8;z++)
        for(int x=-8;x<=8;x++)field.SetHeight(c+x,c+z,Math.Abs(x)<=2 && Math.Abs(z)<=2?720:112);
        (guard.X,guard.Z)=(c-4,c);
        (spy.X,spy.Z)=(c,c);
        Check(GridRoutes.Find(field,c-4,c,c,c)==null,"patrol needs an impassable cliff");
        int checks=0;
        sim.SpyInspected+=(_,_)=>checks++;
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Brutal);
        for(int i=0;i<12;i++)sim.Tick();
        Check(checks==0 && spy.IsDisguised,"patrol revealed a Spy across a cliff");
        (spy.X,spy.Z)=(guard.X-2,guard.Z);
        for(int i=0;i<6;i++)sim.Tick();
        Check(checks==1 && !spy.IsDisguised,"patrol failed to respond on the same side");
    }

    private static void Visitors(string[] args)
    {
        ScoutStraggler();
        StrandedSpy();
        SpyLanding();
        SharedWatch();
        SeparatedWatch();
        int option=Array.IndexOf(args,"rounds");
        int rounds=option>=0 ? int.Parse(args[option+1]) : 12;
        if(rounds is <1 or >10000)throw new ArgumentOutOfRangeException(nameof(rounds));

        bool Infiltrate(ShorePlayer level,int seed,string situation)
        {
            bool friendly=situation=="ally";
            var roster=Roster(3);
            if(friendly)
            {
                roster[0]=roster[0].With(team:2);
                roster[1]=roster[1].With(team:2);
            }
            var (sim,_)=World(new ShoreRules(roster,seed,training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            sim.SetSteward(Tribe.Chumara,ShorePlayer.Human);
            var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
            var guard=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior);
            Check(sim.Orders.OrderAttack(spy,guard),"Spy copies a sentry");
            for(int t=0;t<18;t++)sim.Tick();
            Check(spy.IsDisguised,"putting on a disguise");
            var camp=sim.Shores.Map.Camp(sim.Shores[Tribe.Dakini].Start);
            (guard.X,guard.Z)=(camp.x+1,camp.z);
            if(situation!="distant")(spy.X,spy.Z)=(camp.x-2,camp.z);
            if(situation=="patrol")
            {
                // A guard across the map cannot inspect anyone. A patrol
                // still gets a chance when it actually meets the visitor.
                var outpost=sim.Shores.Map.Camp(6);
                sim.SetViewer(Tribe.Dakini);
                sim.Orders.OrderStop(guard);
                (spy.X,spy.Z)=outpost;
                (guard.X,guard.Z)=(outpost.x+6,outpost.z);
            }
            if(situation=="invisible")spy.IsInvisible=true;
            if(situation is "unattended" or "repair" or "sermon")
            {
                sim.SetViewer(Tribe.Dakini);
                foreach(var person in sim.Enemies.Where(p=>p.Tribe==Tribe.Dakini))
                {
                    if(person.Sheltered)sim.Orders.ReleaseSettlementOccupant(person.Residence,person);
                    sim.Orders.OrderStop(person);
                    (person.X,person.Z)=sim.Shores.Map.Camp(7);
                }
                if(situation=="sermon")
                {
                    guard=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Preacher);
                    (guard.X,guard.Z)=(camp.x+3,camp.z);
                }
                if(situation=="repair")
                {
                    guard=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Brave);
                    var hut=sim.Dwellings.First(h=>h.Tribe==Tribe.Dakini && h.IsHouse && h.Complete);
                    hut.Walls.LoseWood(sim.TickNumber);
                    (guard.X,guard.Z)=(camp.x+1,camp.z);
                    Check(sim.Orders.OrderBuild(guard,hut),"only guard assigned to repairs");
                }
            }
            int checkedHere=0;
            sim.SpyInspected+=(owner,success)=>{if(owner==Tribe.Dakini)checkedHere++;};
            Check(sim.SetSteward(Tribe.Dakini,level),"AI takes the watch");
            sim.SetViewer(Tribe.Chumara);
            for(int t=0;t<3;t++)sim.Tick();
            bool caught=!spy.IsDisguised;
            if(situation=="sermon")
            {
                Check(!caught && guard.SermonTarget==spy,"a lone Priest must approach the visitor");
                for(int i=0;i<155 && spy.IsDisguised;i++)sim.Tick();
                Check(!spy.IsDisguised && spy.ListeningTo==guard,"targeted sermon failed to expose the Spy");
                return true;
            }
            if(situation=="repair")
            {
                Check(caught && (guard.AttackTarget==spy || guard.InCombat),"the only builder ignored the Spy");
                return true;
            }
            if(situation!="visit")
            {
                Check(!caught,"exposed a "+situation+" Spy");
                if(situation=="patrol")
                {
                    (guard.X,guard.Z)=(spy.X+3,spy.Z);
                    for(int t=0;t<6;t++)sim.Tick();
                    Check(!spy.IsDisguised && (guard.AttackTarget==spy || guard.InCombat),
                        "patrol failed to inspect a Spy at close range");
                }
                if(situation=="invisible" || situation=="unattended")
                {
                    sim.SetViewer(Tribe.Dakini);
                    sim.Orders.OrderStop(guard);
                    spy.IsInvisible=false;
                    (guard.X,guard.Z)=(camp.x+1,camp.z);
                    for(int t=0;t<6;t++)sim.Tick();
                    Check(!spy.IsDisguised,$"Brutal missed {situation}, guard in hut {guard.IsInsideHut} order {guard.WorkAction} combat {guard.InCombat} pos {guard.X},{guard.Z}");
                }
                return false;
            }
            Check(checkedHere==1,"expected one local decision for the whole tribe");
            if(caught)
                Check(sim.Enemies.Any(p=>p.Tribe==Tribe.Dakini && p.AttackTarget==spy) || spy.InCombat,
                    "identification without an attack");
            else if(seed<=40123)
            {
                for(int t=0;t<360 && spy.IsAlive && spy.IsDisguised;t++)sim.Tick();
                Check(spy.IsAlive && spy.IsDisguised && checkedHere==1,$"repeated challenge at {level}, seed {seed}, turn {sim.TickNumber}");
                // This seed misses the first Medium check and passes
                // the second. The same Spy must really leave and return.
                if(level==ShorePlayer.Medium && seed==40116)
                {
                    sim.SetViewer(Tribe.Blue);
                    Check(sim.Orders.OrderDisguise(spy,Tribe.Chumara),"change colours after a missed inspection");
                    for(int t=0;t<66;t++)sim.Tick();
                    Check(spy.DisplayTribe==Tribe.Chumara && checkedHere==1,"new clothes caused another roll");
                    (spy.X,spy.Z)=sim.Shores.Map.Camp(6);
                    for(int t=0;t<130;t++)sim.Tick();
                    Check(spy.IsDisguised,"a distant guard caught a departing visitor");
                    (spy.X,spy.Z)=(camp.x-1,camp.z);
                    for(int t=0;t<46;t++)sim.Tick();
                    Check(!spy.IsDisguised && checkedHere==2,"no new check on returning to camp");
                }
            }
            return caught;
        }

        foreach(var situation in new[]{"ally","distant","invisible","unattended","repair","patrol","sermon"})
            Infiltrate(ShorePlayer.Brutal,40111,situation);
        foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            int count=0;
            for(int i=0;i<rounds;i++)
                if(Infiltrate(level,40111+i,"visit"))count++;
            Console.WriteLine($"{level} challenged {count}/{rounds} disguised visitors.");
            Check(level!=ShorePlayer.Brutal || count==rounds,"missed an actionable Brutal challenge");
            if(rounds>=200)
            {
                double rate=level switch{ShorePlayer.Easy=>.1,ShorePlayer.Medium=>.35,ShorePlayer.Hard=>.7,_=>1};
                Check(Math.Abs(count/(double)rounds-rate)<.1,"inspection frequency");
            }
        }
    }
}
