using System;
using System.Linq;
using PopulousRemake;

internal static class HypnotismChecks
{
    private static void Check(bool value,string detail)
    {
        if (!value) throw new InvalidOperationException("Hypnotism: "+detail);
    }

    private static IslandSimulation Opening()
    {
        var land = new Program.Field(64);
        for (int z=0; z<64; z++)
        for (int x=0; x<64; x++) land.SetHeight(x,z,256);
        return IslandSimulation.CreateFourTribeMatch(land,5,6,new[] {(8f,6f)},new[] {
            (Tribe.Matak,UnitRole.Shaman,11,7),
            (Tribe.Dakini,UnitRole.Shaman,11,5),
            (Tribe.Dakini,UnitRole.Warrior,9,6),
            (Tribe.Chumara,UnitRole.Firewarrior,10,7),
            (Tribe.Matak,UnitRole.Brave,11,6)
        },4752);
    }

    private static void Advance(IslandSimulation sim,int until)
    {
        while (sim.TickNumber<until) sim.Tick();
    }

    internal static void Run()
    {
        var sim = Opening();
        sim.SetSpellCharging(2,false);
        sim.SetSpellCharging(17,false);
        sim.SetSpellCharging(7,true);
        Check(sim.CheckHypnotismTarget(9,6)==IslandSimulation.CastTarget.Blocked,"empty charge selected");
        while (sim.SpellShots(7)==0 && sim.TickNumber<10000) sim.Tick();
        Check(sim.SpellShots(7)==1 && sim.CheckHypnotismTarget(30,6)==IslandSimulation.CastTarget.OutOfRange,"range, earned shot");
        FollowerSpellCast cast=null;
        sim.HypnotismStarted += spell => cast=spell;
        var original=sim.Enemies[2];
        original.Life=original.MaxLife-48;
        int oldCount=sim.Braves.Count;
        Check(sim.CastHypnotism(9,6) && !sim.CastHypnotism(9,6),"double-cast");
        Advance(sim,cast.ImpactTurn-1);
        Check(sim.SpellShots(7)==1 && original.IsAlive,"early spend");
        sim.Tick();
        Check(sim.SpellShots(7)==0 && original.IsAlive,"impact cost");
        Advance(sim,cast.PulseTurn-1);
        Check(original.IsAlive,"premature charm");
        sim.Tick();
        var ally=sim.Braves[oldCount];
        Check(!original.IsAlive && !original.IsDying && ally.IsAlive && ally.Role==UnitRole.Warrior &&
            sim.Braves.Count==oldCount+2 && sim.IsHypnotised(ally) && ally.Life<ally.MaxLife,
            "retirement, role, life or 3x3 neighbour");
        Check(sim.Enemies[0].IsAlive && sim.Enemies[1].IsAlive && sim.Enemies[4].IsAlive,"immune or out-of-area targets");
        Check(sim.OrderMove(ally,9,7),"temporary player's command");
        int pulse=cast.PulseTurn;
        Advance(sim,pulse+439);
        Check(!ally.IsAlive && !sim.OrderMove(ally,9,8) && sim.LivingEnemies==5 &&
            sim.Enemies.Any(p=>p.IsAlive && p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior),"expiry and control restore");

        // Counter-cast by a rival then reclaim by the true owner.
        sim=Opening();
        Check(sim.CastHypnotism(Tribe.Matak,9,6),"CPU cast");
        Advance(sim,20);
        var claimed=sim.Enemies.Last(p=>p.IsAlive && p.Role==UnitRole.Warrior);
        Check(claimed.Tribe==Tribe.Matak && sim.IsHypnotised(claimed),"rival took control");
        Check(sim.CastHypnotism(Tribe.Dakini,9,6),"counter-cast");
        Advance(sim,45);
        var home=sim.Enemies.Last(p=>p.IsAlive && p.Role==UnitRole.Warrior);
        Check(home.Tribe==Tribe.Dakini && !sim.IsHypnotised(home) && !claimed.IsAlive,"home reclaim");
        var doomed=sim.Braves.FirstOrDefault(p=>p.IsAlive && sim.IsHypnotised(p)) ??
            sim.Enemies.First(p=>p.IsAlive && sim.IsHypnotised(p));
        sim.DamagePerson(doomed,doomed.Life);
        Advance(sim,500);
        Check(!doomed.IsAlive && !sim.IsHypnotised(doomed),"dead charms must never restore");
        Console.WriteLine("Hypnotism passed charge, flight, footprint, ownership, player commands, expiry, countercast and death.");
    }
}
