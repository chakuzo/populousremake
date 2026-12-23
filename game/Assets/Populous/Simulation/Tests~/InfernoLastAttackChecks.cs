using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoLastAttackChecks
{
    internal static void Run(string map)
    {
        foreach (var owner in new[]{Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
            RunCase(map,owner,11,Tribe.Blue,expected:true);
        // Two nearby wild people join Matak on turns 23 and 24. The
        // unmodified opening must keep the resulting nine out of last stand.
        RunCase(map,Tribe.Matak,11,Tribe.Blue,expected:false,openingRecruits:true);
        RunCase(map,Tribe.Dakini,10,Tribe.Blue,expected:false);
        RunCase(map,Tribe.Dakini,11,Tribe.Matak,expected:false);
        RunCase(map,Tribe.Dakini,12,Tribe.Blue,expected:false,ghosts:true);
        RunCase(map,Tribe.Dakini,11,Tribe.Blue,expected:false,survivor:true);
        RunCase(map,Tribe.Dakini,11,Tribe.Blue,expected:false,house:true);
        RunCase(map,Tribe.Dakini,11,Tribe.Blue,expected:true,waitForShaman:true);
        RunCase(map,Tribe.Dakini,11,Tribe.Blue,expected:true,tower:true);
    }

    private static void RunCase(string map,Tribe owner,int kills,Tribe killer,bool expected,
        bool ghosts=false,bool survivor=false,bool house=false,bool waitForShaman=false,bool tower=false,bool openingRecruits=false)
    {
        var openings=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,openings);
        // Isolate the seven-person threshold from automatic recruitment.
        if (owner==Tribe.Matak && !openingRecruits)sim.StartWildmen(Array.Empty<(float,float)>());
        var plan=openings.Single(p=>p.Owner==owner);
        plan.NextConvert=int.MaxValue;
        DwellingSite shelter=null;
        if (tower)
        {
            shelter=InfernoChecks.PlantTarget(sim,Tribe.Blue,4,31,29);
            shelter.Construction.Stage=4;
            shelter.Construction.Wood=shelter.Construction.RequiredWood;
            if (!sim.OrderEnterDwelling(sim.Shaman,shelter))
                throw new InvalidOperationException("Blue could not enter the tower.");
            foreach (var brave in sim.Braves) sim.OrderMove(brave,20,38);
        }
        while (sim.TickNumber<16) sim.Tick();
        for (int i=0;i<kills;i++)
        {
            var victim=sim.AddSettlementBrave(owner,plan.TowerX,plan.TowerZ);
            victim.IsGhost=ghosts;
            sim.DamagePerson(victim,victim.Life,attacker:killer);
        }
        if (survivor) sim.AddSettlementBrave(owner,plan.TowerX,plan.TowerZ);
        if (house)
        {
            var hut=InfernoChecks.PlantTarget(sim,owner,1,13,125);
            hut.Construction.Stage=4;
            hut.Construction.Wood=hut.Construction.RequiredWood;
        }
        if (waitForShaman) sim.DamagePerson(sim.Shaman,sim.Shaman.Life,attacker:Tribe.Matak);
        int decision=65-(int)owner;
        while (sim.TickNumber<decision-1) sim.Tick();
        if (plan.LastAttack) throw new InvalidOperationException("The final attack started before the CP scan.");
        sim.Tick();
        var party=sim.Enemies.Where(p=>p.Tribe==owner && p.IsAlive && !p.IsGhost).ToArray();
        if (owner==Tribe.Matak && party.Length!=(openingRecruits?9:7))
            throw new InvalidOperationException($"Unexpected Matak roster {party.Length} at turn {decision}.");
        if (plan.LastAttack!=expected || expected && !waitForShaman && !tower && party.Any(p=>p.AttackTarget!=sim.Shaman))
            throw new InvalidOperationException($"Unexpected last attack for {owner} at {decision}, kills {kills}, roster {party.Length}.");
        if (!expected) return;
        int projects=sim.Dwellings.Count(site=>site.Tribe==owner);
        if (waitForShaman)
        {
            if (party.Any(p=>p.HasAttackOrder)) throw new InvalidOperationException("The party attacked Blue's dead Shaman.");
            while ((!sim.Shaman.IsAlive || party.All(p=>p.AttackTarget!=sim.Shaman)) && sim.TickNumber<680) sim.Tick();
            if (!sim.Shaman.IsAlive || party.Any(p=>p.AttackTarget!=sim.Shaman))
                throw new InvalidOperationException("The survivors missed Blue's returning Shaman.");
        }
        if (tower)
        {
            if (!sim.Shaman.InGuardTower) throw new InvalidOperationException("The Shaman did not garrison before the final assault.");
            int life=sim.Shaman.Life,wood=shelter.Wood;
            bool Near(SimUnit p) => Math.Abs(GridRoutes.Delta(shelter.X,p.X,128))<3 &&
                Math.Abs(GridRoutes.Delta(shelter.Z,p.Z,128))<3;
            while (sim.TickNumber<1800 && !party.All(Near)) sim.Tick();
            if (!party.All(Near) || !sim.Shaman.InGuardTower || sim.Shaman.Life!=life || shelter.Wood!=wood)
                throw new InvalidOperationException("The final raiders missed the tower or attacked the sheltered Shaman.");
            if (!sim.OrderExitTower(sim.Shaman)) throw new InvalidOperationException("The Shaman could not leave the watchtower.");
        }
        if (owner==Tribe.Dakini)
        {
            sim.OrderMove(sim.Shaman,20,38);
            while (sim.TickNumber<2600 && sim.Shaman.IsAlive && party.All(p=>p.AttackTarget!=sim.Shaman || !p.InCombat)) sim.Tick();
            if (sim.Shaman.IsAlive && party.All(p=>p.AttackTarget!=sim.Shaman || !p.InCombat))
                throw new InvalidOperationException("The final Dakini party never reached the moving Blue Shaman.");
        }
        if (sim.Dwellings.Count(site=>site.Tribe==owner)>projects)
            throw new InvalidOperationException("The last attack let the computer start more construction.");
        Console.WriteLine($"{owner} ordered its {party.Length} survivors against Blue's Shaman on {decision}, observed through {sim.TickNumber}.");
    }
}
