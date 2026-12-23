using System;
using System.Linq;
using PopulousRemake;

internal static class ExceptionalSpellChecks
{
    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException("Bonus spell: "+message);
    }

    private static (Program.Field world,IslandSimulation sim) Match()
    {
        var world=new Program.Field(64) {CellNavigation=true};
        for(int z=0;z<64;z++) for(int x=0;x<64;x++)world.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(world,24,24,
            Enumerable.Range(0,8).Select(i=>(26f+i*.08f,24f)).ToArray(),
            new[]{(Tribe.Dakini,UnitRole.Warrior,44,42),(Tribe.Chumara,UnitRole.Brave,40,49),(Tribe.Matak,UnitRole.Warrior,29,49)},4752);
        return(world,sim);
    }

    private static void Until(IslandSimulation sim,int end)
    {
        while (sim.TickNumber<end) sim.Tick();
    }

    private static void CheckArenaPopulation()
    {
        var (world,sim)=Match();
        sim.StartWildmen(new[]{(20f,22f)});
        var boat=sim.LaunchVehicle(Tribe.Dakini,1,42,42);
        var leader=sim.Shaman;
        // Exercise real summoned bodies and their expiry list before the arena arrives.
        sim.GrantHeadShot(9);
        Require(sim.CastSummon(9,26,24),"summon ghosts for the arena");
        Until(sim,48);
        Require(sim.Braves.Any(p=>p.IsGhost && p.IsAlive),"ghosts present before the arena");
        var veteran=sim.Enemies.First(p=>p.Role==UnitRole.Warrior);
        veteran.SetLife(4000);
        veteran.Life=154;
        veteran.IsShielded=true;
        sim.GrantHeadShot(18);
        FollowerSpellCast effect=null;
        sim.ExceptionalStarted+=f=>effect=f;
        Require(sim.CastExceptional(18,30,25),"cast with injured and enchanted troops");
        Until(sim,effect.ImpactTurn);
        var recruit=sim.Enemies.First(p=>p.Role==UnitRole.Warrior);
        Require(!veteran.IsAlive && recruit!=veteran && recruit.Life==recruit.MaxLife &&
                recruit.MaxLife>=1350 && recruit.MaxLife<1800 && !recruit.IsShielded,
                "arena replaces the injured, shielded Warrior with a fresh Warrior");
        Require(sim.Shaman==leader && !sim.Wildmen.Single().IsWild && boat.Gone &&
                !sim.Braves.Any(p=>p.IsGhost && p.IsAlive),"retains the leader and removes wildmen, vehicles and ghosts");
    }

    private static void CheckShamanDuel()
    {
        var world=new Program.Field(64) {CellNavigation=true};
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) world.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(world,24,24,new[]{(24f,25f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,44,42),(Tribe.Chumara,UnitRole.Shaman,40,49),
                  (Tribe.Matak,UnitRole.Shaman,29,49)},4752);
        sim.GrantHeadShot(18);
        FollowerSpellCast effect=null;
        sim.ExceptionalStarted+=s=>effect=s;
        var bolts=new System.Collections.Generic.List<LightningStrike>();
        sim.LightningStarted+=s=>bolts.Add(s);
        var fallen=sim.Enemies.Single(p=>p.Tribe==Tribe.Dakini);
        sim.DamagePerson(fallen,fallen.Life,attacker:Tribe.Blue);
        Require(!fallen.IsAlive,"opposing Shaman fell before the cast");
        Require(sim.CastExceptional(18,30,25),"arena duel cast");
        Until(sim,effect.ImpactTurn+140);
        Require(fallen.IsAlive && fallen.Life==fallen.MaxLife && sim.LivingEnemies==3,
                "Armageddon recalls a fallen Shaman before the four-way duel");
        // Repeat the no-followers reference control after the four Shamans reach the rim.
        sim.Brave.Life=0;
        int limit=sim.TickNumber+1800;
        while (!sim.ArenaFinished && sim.TickNumber<limit) sim.Tick();
        Require(sim.ArenaFinished && !sim.Shaman.IsAlive && bolts.Count==3 &&
                bolts.All(s=>s.ArenaCast) && bolts[0].Owner==Tribe.Dakini,
                "four unaccompanied Shamans finish their Lightning duel after Blue falls");
        Require(sim.Enemies.Count(p=>p.IsAlive)==1 && sim.Enemies.Where(p=>p.IsAlive).All(p=>p.Role==UnitRole.Shaman),
                "one opposing Shaman survives the duel");
        for (int i=1;i<bolts.Count;i++)
            Require(bolts[i].StartTurn-bolts[i-1].StartTurn>=32 && bolts[i].StartTurn-bolts[i-1].StartTurn<=63,
                "one arena casting window per 32 to 63 turns");
    }

    private static void CheckMeteor(int model,int height,int delay,int breakAge,int waveCount)
    {
        var (world,sim)=Match();
        for (int z=17;z<=35;z++) for (int x=21;x<=35;x++) world.SetHeight(x,z,height);
        var sh=sim.Shaman;
        sh.Stop(); sh.X=model==13 ? 26 : 17; sh.Z=25;
        var brave=sim.Brave;
        if (height<=1) { brave.Stop(); brave.X=17; brave.Z=26; }
        int life=brave.Life;
        sim.GrantHeadShot(model);
        FollowerSpellCast cast=null;
        if (model==21) sim.ExceptionalStarted+=s=>cast=s;
        else sim.SummonStarted+=s=>cast=s;
        Require(model==21 ? sim.CastExceptional(21,27,25) : sim.CastSummon(13,27,25),"paid meteor "+model);
        int start=cast.ImpactTurn;
        Until(sim,start+2);
        var meteor=cast.Meteor;
        Require(meteor.ControllerAltitude==height && cast.PulseTurn==start+delay,"height-dependent arrival "+model+" at "+height);
        Require(meteor.Orbs.Length==42 && meteor.Orbs.All(o=>o.Visible && o.X==27 && o.Z==25 && o.Altitude==2048),
                "all six rings begin together at absolute altitude 2048");
        sim.Tick();
        var a=meteor.Orbs[0]; var b=meteor.Orbs[14];
        Require(a.X==27+255/512f && a.Z==25 && a.Altitude==1570 &&
                b.X==27+511/512f && b.Z==25 && b.Altitude==1790,"measured falling orb positions");
        int[] flatEdge={640,696,744,688,640,640,640,640,640,640};
        int[] flatCount={0,8,20,24,32,36,56,48,40,0};
        int peakY=-1;
        sim.AngelAppeared+=angel=>peakY=(int)angel.Altitude;
        for (int age=4;age<=40;age++)
        {
            sim.Tick();
            if (height==640 && age>=7 && age<=16)
            {
                int displaced=0;
                for (int z=20;z<=30;z++) for (int x=22;x<=32;x++)
                    if (world.GetHeight(x,z)!=640) displaced++;
                Require(world.GetHeight(27,25)==640 && world.GetHeight(28,25)==flatEdge[age-7] &&
                        displaced==flatCount[age-7],"two moving rings at age "+age+" displaced "+displaced);
            }
            if (age==breakAge) Require(meteor.Orbs.All(o=>o.Visible),"last 42 attached orbiters");
            if (age==breakAge+1)
                Require(meteor.Orbs.Any(o=>o.Visible) && meteor.Orbs.Any(o=>!o.Visible),"individual contact in ballistic flight");
            if (model==21 && age==delay-1) Require(sh.X==17 && sh.Z==25,"Shaman waits at departure");
            if (model==21 && age==delay)
                Require(sh.X==27 && sh.Z==25 && meteor.DepartureSmoke.Length==81 &&
                        meteor.DepartureSmoke.All(o=>Math.Abs(o.X-17)<=.5f && Math.Abs(o.Z-25)<=.5f),
                        "smoke at departure on the transfer turn");
        }
        Require(meteor.BreakTurn==start+breakAge && meteor.WaveTurns.Count==waveCount,"ground contact and break at "+height);
        Require(!meteor.Orbs.Any(o=>o.Visible) && brave.Life==life,"settled particles and unharmed bystander");
        if (height==0 || height==1) Require(world.GetHeight(28,25)==height,"water and low land recover");
        if (height==990) Require(world.GetHeight(28,25)==968 && world.GetHeight(29,25)==976,"clipped descent on high land");
        if (model==13 && height==640) Require(peakY==744,"Angel born at the raised ground height");
    }

    private static void CheckTerrainChangeDuringDescent(int model,int before,int after,int expected,bool duringFlight=false)
    {
        var (world,sim)=Match();
        void SetGround(int height)
        {
            for (int z=17;z<=33;z++) for (int x=19;x<=35;x++) world.SetHeight(x,z,height);
        }
        SetGround(before);
        sim.GrantHeadShot(model);
        FollowerSpellCast cast=null;
        if (model==21) sim.ExceptionalStarted+=s=>cast=s; else sim.SummonStarted+=s=>cast=s;
        Require(model==21 ? sim.CastExceptional(21,27,25) : sim.CastSummon(13,27,25),"changing terrain launch");
        Until(sim,duringFlight ? cast.StartTurn+3 : cast.ImpactTurn+3);
        SetGround(after);
        Until(sim,cast.ImpactTurn+expected-1);
        Require(model==13 ? sim.Angels.Count==0 : sim.Shaman.X!=27,"waits on changing ground");
        sim.Tick();
        Require(model==13 ? sim.Angels.Count==1 : sim.Shaman.X==27,"arrival on changing ground");
    }

    internal static void Run()
    {
        foreach (var (height,expected) in new[] { (207,12),(208,11),(411,11),(412,10),(615,10),(616,9),(819,9),(820,8) })
            Require(SpellMeteor.ArrivalDelay(21,height)==expected,"Teleport threshold "+height);
        foreach (var (height,expected) in new[] { (199,12),(200,11),(455,11),(456,10),(711,10),(712,9),(967,9),(968,8) })
            Require(SpellMeteor.ArrivalDelay(13,height)==expected,"Angel threshold "+height);
        CheckMeteor(21,0,12,11,2);
        CheckMeteor(21,1,12,11,2);
        CheckMeteor(21,640,9,9,2);
        CheckMeteor(21,990,8,7,1);
        CheckMeteor(13,640,10,9,2);
        CheckTerrainChangeDuringDescent(13,64,950,9);
        CheckTerrainChangeDuringDescent(13,950,64,12);
        CheckTerrainChangeDuringDescent(21,64,950,12);
        CheckTerrainChangeDuringDescent(21,950,64,8);
        CheckTerrainChangeDuringDescent(21,64,950,8,true);
        CheckTerrainChangeDuringDescent(21,950,64,8,true);
        var (world,sim)=Match();
        foreach(int model in new[]{18,20,21})
        {
            Require(sim.HeadShots(model)==0 && sim.SpellShots(model)==0 &&
                !sim.SetSpellCharging(model,true) && !sim.CastExceptional(model,26,24),"stock should start locked");
            for(int i=0;i<6;i++) sim.GrantHeadShot(model);
            Require(sim.SpellShots(model)==(model==18 ? 1 : 4),"award ceiling");
        }
        FollowerSpellCast effect=null;
        sim.ExceptionalStarted+=f=>effect=f;
        Require(sim.CastExceptional(20,26,24) && sim.IsShamanCasting && !sim.CastExceptional(21,41,44),"reserve a single hand");
        Until(sim,effect.ImpactTurn);
        Require(sim.SpellShots(20)==3 && !sim.Brave.IsBloodlusted,"deduct on impact");
        Until(sim,effect.PulseTurn);
        Require(sim.Braves.Count(p=>p.IsBloodlusted)==6 && !sim.Shaman.IsBloodlusted && !sim.Enemies.Any(p=>p.IsBloodlusted),"six friendly followers");
        Until(sim,20);
        Require(sim.CastExceptional(21,41,44),"Teleport beyond ordinary targeting radius");
        Until(sim,effect.PulseTurn-1);
        Require(sim.Shaman.X==24 && sim.Shaman.Z==24 && sim.SpellShots(21)==3,"Teleport moved too early");
        sim.Tick();
        Require(sim.Shaman.X==41 && sim.Shaman.Z==44,"Teleport destination");
        Until(sim,1460);
        Require(!sim.Braves.Any(p=>p.IsBloodlusted),"Bloodlust expiry");
        (world,sim)=Match();
        sim.StartDwellings(new[]{(26,27,400),(36,34,400),(38,35,400)});
        sim.StartFirestormHead(17,20,100,3,6,768);
        sim.AddLooseTimber(44,41,300);
        var plan=sim.PlaceSettlementPlan(Tribe.Blue,1,27,27);
        Require(plan!=null,"settlement setup");
        sim.GrantHeadShot(18);
        sim.ExceptionalStarted+=f=>effect=f;
        Require(sim.CastExceptional(18,30,25),"Armageddon action");
        Until(sim,effect.PulseTurn);
        Require(sim.ArmageddonActive && sim.Dwellings.Count==0 && sim.SpellShots(18)==0,"close settlement on controller arrival");
        Require(sim.FirestormHead.Removed && sim.WoodSources.Last().Wood==0,"remote shrine and loose wood clear on impact");
        Require(world.GetHeight(24,24)==288,"home platform rises on impact");
        Until(sim,effect.ImpactTurn+2);
        var inner=sim.WoodSources.First(p=>p.X==36 && p.Z==34);
        var outer=sim.WoodSources.First(p=>p.X==38 && p.Z==35);
        Require(inner.Burning && inner.Wood==400 && !outer.Burning,"trees ignite inside the arena circle after two turns");
        sim.Tick();
        Require(inner.Wood==396,"timber starts burning down on the next turn");
        Until(sim,effect.ImpactTurn+64);
        Require(world.GetHeight(30,25)==256,"terrain changed early");
        sim.Tick();
        Require(world.GetHeight(30,25)==253 && world.GetHeight(38,25)==259 && world.GetHeight(7,4)==256,"first arena step across the floor, rim and unaffected coast");
        Until(sim,effect.ImpactTurn+128);
        Require(world.GetHeight(30,25)==50 && world.GetHeight(38,25)==459,"completed arena after 64 terrain updates");
        Require(sim.Shaman.X==24 && sim.Braves.All(p=>p.X==24 && p.Z==24),"tribes wait at home until the arena is complete");
        sim.Tick();
        Require(sim.Shaman.X==30-1153f/512 && sim.Shaman.Z==25+3190f/512,"Blue Shaman on the original southern arc");
        int first=(effect.ImpactTurn+155)&~3;
        Until(sim,first-1);
        Require(sim.Braves.All(p=>p.X==24),"first group moved early");
        sim.Tick();
        Require(sim.Brave.X==30-661f/512 && sim.Brave.Z==25+2473f/512 && sim.Braves[1].X==24,"Blue files in one by one");
        Until(sim,first+4);
        var warrior=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini);
        Require(warrior.X==30+660f/512 && warrior.Z==25-2474f/512,"first Dakini Warrior on opposite arc");
        Until(sim,first+8);
        Require(sim.Braves[1].X==30-446f/512 && sim.Braves[1].Z==25+2520f/512,"second Blue in the measured slot");
        Until(sim,first+8*6);
        Require(sim.Braves[6].X==30-661f/512 && sim.Braves[6].Z==25+2633f/512,"back row stands 160 units behind the front");
        while(sim.ArmiesForming) sim.Tick();
        Require(sim.TickNumber==first+4+(sim.LivingBraveCount-1)*8+146,"pause follows the last arrival");
        int timeout=sim.TickNumber+5000;
        while(!sim.SkirmishEnded && sim.TickNumber<timeout) sim.Tick();
        Require(sim.SkirmishEnded,"arena never resolved; "+sim.LivingEnemies+" opposing and "+sim.LivingBraveCount+" blue remain");
        while(!sim.ArenaFinished && sim.TickNumber<timeout)
        {
            Require(sim.MatchTime==sim.TickNumber,"match clock stopped while surviving tribes were fighting");
            sim.Tick();
        }
        int end=sim.TickNumber;
        Until(sim,end+41);
        Require(sim.ArenaFinished && sim.MatchTime==end,"camera orbit lengthened the arena result");
        CheckArenaPopulation();
        CheckShamanDuel();
        Console.WriteLine("Bonus spells passed stock locks, one-off quotas, eligible Bloodlust recipients and expiry, timed Teleport, Armageddon terrain, lineup and match outcome at "+end+".");
    }
}
