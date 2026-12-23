using System;
using System.Linq;
using System.IO;
using PopulousRemake;

internal static class InfernoFrontierChecks
{
    internal static void Run(string map)
    {
        Check(map,2,7);
        Check(map,3,7);
        Check(map,3,55);
        ReturnToRecruitment(map);
        ReplaceSentry(map);
    }

    private static void ReplaceSentry(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        var matak=plans.Single(p=>p.Owner==Tribe.Matak);
        matak.NextTowerOrder=2;
        var tower=InfernoChecks.PlantTarget(sim,Tribe.Matak,4,48,84);
        tower.FrontierIndex=0;
        tower.Construction.Wood=tower.Construction.RequiredWood;
        tower.Construction.Stage=4;
        var addPerson=typeof(IslandSimulation).GetMethod("AddSettlementPerson",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        SimUnit AddSpecialist(UnitRole role)
        {
            var person=new SimUnit(role,48,82,128,Tribe.Matak);
            person.SetLife(900);
            addPerson.Invoke(sim,new object[]{person});
            return person;
        }
        var guard=AddSpecialist(UnitRole.Preacher);
        if (!sim.OrderEnterDwelling(guard,tower)) throw new InvalidOperationException("The Matak Preacher could not enter his post.");
        AddSpecialist(UnitRole.Firewarrior);
        while(sim.TickNumber<126) sim.Tick();
        if (tower.Garrison!=guard) throw new InvalidOperationException("A lone Firewarrior displaced the sentry.");
        AddSpecialist(UnitRole.Firewarrior);
        while(sim.TickNumber<381) sim.Tick();
        if (tower.Garrison!=guard) throw new InvalidOperationException("The sentry left before the staffing order.");
        sim.Tick();
        if (guard.InGuardTower || tower.Occupants.Count!=1 || tower.Occupants[0].Role!=UnitRole.Firewarrior)
            throw new InvalidOperationException("A staffed Matak frontier tower ignored its Firewarrior order.");
        while(sim.TickNumber<500) sim.Tick();
        var relief=tower.Garrison;
        while(sim.TickNumber<650) sim.Tick();
        if (relief?.Role!=UnitRole.Firewarrior || tower.Garrison!=relief)
            throw new InvalidOperationException("The new Firewarrior failed to occupy and retain the tower.");
    }

    private static void ReturnToRecruitment(string map)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,plans);
        foreach (var plan in plans) plan.NextConvert=int.MaxValue;
        var red=plans[0];
        var shaman=sim.Enemies.Single(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Shaman);
        var tower=InfernoChecks.PlantTarget(sim,Tribe.Dakini,4,29,107);
        tower.FrontierIndex=0;
        tower.Construction.Wood=tower.Construction.RequiredWood;
        tower.Construction.Stage=4;
        shaman.X=29; shaman.Z=105;
        if (!sim.OrderEnterDwelling(shaman,tower)) throw new InvalidOperationException("The Dakini Shaman could not take her post.");
        var reserve=new System.Collections.Generic.List<SimUnit>();
        for (int i=0;i<23;i++) reserve.Add(sim.AddSettlementBrave(Tribe.Dakini,34+i%3,122+i/4));
        while (sim.TickNumber<256) sim.Tick();
        if (!shaman.InGuardTower || red.SeekingWildmen) throw new InvalidOperationException("The mature tribe did not suspend its search.");
        sim.StartWildmen(new[]{(26f,122f),(26f,122f),(27f,122f),(26f,123f)});
        foreach (var w in sim.Wildmen) { w.Activity=WildActivity.Watch; w.ChangesAt=int.MaxValue; }
        int cast=-1;
        sim.ConvertStarted+=spell=>{if(spell.Owner==Tribe.Dakini && shaman.InGuardTower)cast=sim.TickNumber;};
        foreach (var p in reserve.Take(12)) sim.DamagePerson(p,p.Life,attacker:Tribe.Matak);
        red.NextConvert=257;
        while (sim.TickNumber<511) sim.Tick();
        if (cast>=0) throw new InvalidOperationException("The previous large-population setting was ignored.");
        // On the south-facing opening tower the grove at (26,122) is outside the
        // earlier recruitment surveys. The native tower control first cast at 1629.
        while (sim.TickNumber<=1629 && sim.Wildmen.Any(w=>w.IsWild)) sim.Tick();
        if (cast<512 || !shaman.InGuardTower || sim.TribePopulation(Tribe.Dakini)<=18 || sim.Wildmen.All(w=>w.IsWild))
            throw new InvalidOperationException($"The Dakini failed to recruit from their tower after losing population. Turn {cast}, people {sim.TribePopulation(Tribe.Dakini)}.");
        Console.WriteLine($"Dakini cast Convert from their tower on {cast} after the low-population scan.");
    }

    private static void Check(string map,int tier,int population)
    {
        var openings=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out _,openings);
        var places=new[]{(30,121),(90,43),(71,96)};
        var known=new System.Collections.Generic.HashSet<DwellingSite>();
        var arrivals=new System.Collections.Generic.HashSet<DwellingSite>();
        var first=new[]{new[]{(29,107),(33,8)},new[]{(64,27),(68,41)},new[]{(48,84),(54,87)}};
        bool blast=false,invaded=false;
        var newPerson=typeof(IslandSimulation).GetMethod("AddSettlementPerson",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        sim.BlastStarted+=(shot)=>{if (shot.Owner==Tribe.Dakini && sim.Enemies.Any(s=>s.Tribe==shot.Owner && s.Role==UnitRole.Shaman && s.InGuardTower)) blast=true;};
        int end=tier==2 ? 1279 : population==7 ? 4400 : 3000;
        while (sim.TickNumber<end)
        {
            sim.Tick();
            int t=sim.TickNumber;
            if (t==100)
            {
                foreach (var plan in openings)
                {
                    var (x,z)=places[(int)plan.Owner-1];
                    var house=InfernoChecks.PlantTarget(sim,plan.Owner,1,x,z);
                    house.Model=tier;
                    house.Construction.Wood=house.Construction.RequiredWood;
                    house.Construction.Stage=4;
                    if (population>7)
                    {
                        int n=population-sim.TribePopulation(plan.Owner);
                        for (int i=0;i<n;i++)
                        {
                            if (i>=6) sim.AddSettlementBrave(plan.Owner,x+2+i%3,z+i/12);
                            else
                            {
                                var fire=new SimUnit(UnitRole.Firewarrior,x+2+i%3,z+i/12,128,plan.Owner);
                                fire.SetLife(900);
                                newPerson.Invoke(sim,new object[]{fire});
                            }
                        }
                    }
                }
            }
            foreach (var tower in sim.Dwellings.Where(s=>s.FrontierIndex>=0))
            {
                if (known.Add(tower))
                {
                    int id=tower.FrontierIndex,owner=(int)tower.Tribe;
                    Console.WriteLine($"Frontier {tier}/{population} {t} {tower.Tribe} [{id}] ({tower.X},{tower.Z})");
                    if (tier==2 || id<2 && (t!=257-owner+256*id))
                        throw new InvalidOperationException("Unexpected native tower scan or house threshold.");
                    var request=openings[owner-1].TowerOrders[id];
                    if (Math.Abs(GridRoutes.Delta(request.x,tower.X,128))>8 || Math.Abs(GridRoutes.Delta(request.z,tower.Z,128))>8)
                        throw new InvalidOperationException("A tower missed its authored area.");
                    if (owner==2 && id==4 && (t!=1282 || (tower.X,tower.Z)!=(70,48)))
                        throw new InvalidOperationException("The Chumara search selected the vacant centre or missed its sixth ring.");
                    if (id<2 && (tower.X,tower.Z)!=first[owner-1][id]) throw new InvalidOperationException($"Native site at {first[owner-1][id]}");
                }
                if (tower.Garrison is {} guard && arrivals.Add(tower))
                    Console.WriteLine($"Garrison {tier}/{population} {t} {tower.Tribe} [{tower.FrontierIndex}] {guard.Role}");
                if (population==55 && !invaded && tower.Tribe==Tribe.Dakini && tower.Garrison?.Role==UnitRole.Shaman)
                {
                    invaded=true;
                    openings[0].Mana=900000;
                    for (int i=0;i<8;i++) sim.AddSettlementBrave(Tribe.Blue,tower.X+5+i%2,tower.Z+i/4);
                }
            }
        }
        if (tier==2) return;
        if (openings.Any(p=>p.NextTowerOrder<2)) throw new InvalidOperationException("The large hut did not open both forward towers.");
        if (population==55 && (openings[0].NextTowerOrder!=4 || openings[1].NextTowerOrder!=5 || openings[2].NextTowerOrder!=4))
            throw new InvalidOperationException("Wrong number of mature frontier towers.");
        if (population==55 && (!invaded || !blast || !arrivals.Any(g=>g.Garrison?.Role==UnitRole.Firewarrior)))
            throw new InvalidOperationException($"Frontier defences failed. Intruders {invaded}, tower Blast {blast}, postings {arrivals.Count}.");
    }
}
