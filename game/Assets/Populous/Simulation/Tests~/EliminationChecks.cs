using System;
using System.Linq;
using PopulousRemake;

internal static class EliminationChecks
{
    private static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException("Tribe elimination: "+message);
    }

    internal static void Run(string level)
    {
        var sim=InfernoChecks.LoadMatch(level,out _);
        void Until(int t) { while (sim.TickNumber<t) sim.Tick(); }
        void Empty(Tribe tribe)
        {
            foreach(var site in sim.Dwellings.Where(p=>p.Tribe==tribe)) site.Growth=0;
            var people=tribe==Tribe.Blue ? sim.Braves.Append(sim.Shaman) : sim.Enemies;
            foreach(var person in people.Where(p=>p.Tribe==tribe && p.IsAlive).ToArray())
                sim.DamagePerson(person,person.Life,attacker:Tribe.Blue);
            Check(sim.TribePopulation(tribe)==0,"the controlled loss left a living follower");
        }
        Until(2413);
        var houses=sim.Dwellings.Where(b=>b.Tribe==Tribe.Dakini && b.Complete && b.IsHouse).ToArray();
        Check(houses.Length>1,"missing Red houses");
        Empty(Tribe.Dakini);
        Until(2414); Empty(Tribe.Matak);
        Until(2415); Empty(Tribe.Chumara);
        var parent=sim.Dwellings.First(b=>b.Tribe==Tribe.Chumara && b.Complete && b.IsHouse);
        parent.Growth=DwellingSite.BirthCounterLimit(parent.Model,0)-2;
        Until(2416);
        Check(sim.TribeDefeated(Tribe.Dakini) && !sim.TribeDefeated(Tribe.Matak),"poll boundary on adjacent fatal turns");
        Check(!sim.Dwellings.Any(b=>b.Tribe==Tribe.Dakini && b.Stage<0),"unbuilt markers survived defeat");
        Until(2420);
        Check(sim.TribePopulation(Tribe.Chumara)>0,"birth within the polling window failed");
        Check(houses.All(b=>b.Walls.Wood==b.Walls.MaxWood-100),"first staggered 100-wood loss");
        Until(2432);
        Check(sim.TribeDefeated(Tribe.Matak) && !sim.TribeDefeated(Tribe.Chumara),"second poll or recovery by birth");
        Check(sim.PlaceSettlementPlan(Tribe.Matak,17,31,29)==null,"defeated tribe created a new order");
        Until(2700);
        Check(!sim.Dwellings.Any(b=>sim.TribeDefeated(b.Tribe)) && !sim.DakiniBuildings.Any(b=>sim.TribeDefeated(b.Owner) && !b.Destroyed),
            "defeated dwelling or live wall remained");
        Check(sim.TribePopulation(Tribe.Chumara)>0 && !sim.SkirmishEnded,"a surviving tribe ended the match");
        Until(4800);
        Check(sim.TribePopulation(Tribe.Dakini)==0 && sim.TribePopulation(Tribe.Matak)==0,"abandoned houses restored a defeated tribe");
        Empty(Tribe.Blue);
        Until(4815); Check(!sim.SkirmishEnded,"premature human defeat");
        Until(4816); Check(sim.SkirmishEnded && sim.TribeDefeated(Tribe.Blue),"missing human defeat");
        Console.WriteLine("Inferno confirmed Red on 2416, Green on 2432, Yellow recovered from zero by birth, Blue lost on 4816.");
        CheckMesmerisedSurvivor(level);
        CheckLastConvert(level);
        var tie=InfernoChecks.LoadMatch(level,out _);
        foreach(var p in tie.Enemies.Concat(tie.Braves).Append(tie.Shaman).Where(p=>p.IsAlive).ToArray())
            tie.DamagePerson(p,p.Life);
        while(tie.TickNumber<20 && !tie.SkirmishEnded) tie.Tick();
        Check(tie.SkirmishEnded && !tie.SkirmishWon,"mutual elimination was not a Blue defeat");
        int ended=tie.TickNumber;
        for(int i=0;i<60;i++)tie.Tick();
        Check(tie.MatchTime==ended,"post-match time changed the verdict");
    }

    private static void CheckLastConvert(string level)
    {
        var sim=InfernoChecks.LoadMatch(level,out _);
        var green=sim.Enemies.Single(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Shaman);
        sim.StartWildmen(new[]{(green.X+1,green.Z)});
        while(sim.TickNumber<12) sim.Tick();
        Check(sim.CastConvert(Tribe.Matak,green.X+1,green.Z),"last Convert could not be launched");
        void Empty(Tribe owner)
        {
            foreach(var p in sim.Enemies.Where(p=>p.Tribe==owner && p.IsAlive).ToArray()) sim.DamagePerson(p,p.Life);
        }
        Empty(Tribe.Matak);
        while(sim.TickNumber<16) sim.Tick();
        Check(sim.TribeDefeated(Tribe.Matak),"no defeat before the incoming Convert");
        while(sim.TickNumber<520) sim.Tick();
        Check(sim.TribePopulation(Tribe.Matak)==1 && !green.IsAlive,"a late recruit revived his defeated Shaman");
        Empty(Tribe.Dakini);
        Empty(Tribe.Chumara);
        while(sim.TickNumber<560 && !sim.SkirmishEnded) sim.Tick();
        Check(sim.SkirmishWon && sim.LivingEnemies==1,"the surviving recruit hid victory over all three tribes");
        Console.WriteLine("A late Convert recruited one Matak after defeat. His Shaman stayed dead and he did not prevent Blue victory.");
    }

    private static void CheckMesmerisedSurvivor(string level)
    {
        var sim=InfernoChecks.LoadMatch(level,out _);
        var target=sim.Enemies.First(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Brave);
        target.X=sim.Shaman.X+1; target.Z=sim.Shaman.Z;
        sim.GrantHeadShot(7);
        Check(sim.CastHypnotism(target.X,target.Z),"charm control failed");
        for(int t=0;t<45 && target.IsAlive;t++) sim.Tick();
        var claimed=sim.Braves.FirstOrDefault(p=>p.IsAlive && sim.IsHypnotised(p));
        Check(claimed!=null,"charm did not transfer control");
        foreach(var other in sim.Enemies.Where(p=>p.Tribe==Tribe.Matak && p.IsAlive).ToArray())
            sim.DamagePerson(other,other.Life,attacker:Tribe.Blue);
        while(!sim.TribeDefeated(Tribe.Matak) && sim.TickNumber<100) sim.Tick();
        Check(!sim.IsHypnotised(claimed) && claimed.Tribe==Tribe.Blue,"charm timer remained on the defeat poll");
        for(int i=0;i<500;i++) sim.Tick();
        Check(sim.TribeDefeated(Tribe.Matak) && sim.TribePopulation(Tribe.Matak)==0 && claimed.IsAlive &&
            claimed.Tribe==Tribe.Blue && !sim.IsHypnotised(claimed),"a charmed survivor restored its defeated former owner");
        Console.WriteLine("A mesmerised Matak stayed Blue after its homeland fell and the enchantment expired.");
    }
}
