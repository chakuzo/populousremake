using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoChecks
{
    // These native controls called createThing directly to plant an enemy target.
    // Their equivalent in the remake must also create the site outside the player placement API.
    internal static DwellingSite PlantTarget(IslandSimulation sim,Tribe tribe,int model,int x,int z) =>
        (DwellingSite)typeof(IslandSimulation).GetMethod("CreateSettlementSite",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
            .Invoke(sim,new object[]{tribe,model,x,z,0});

    internal static void ReincarnationPlots(string map)
    {
        DwellingGrowthChecks.NativeDockGround(map);
        var sim=LoadMatch(map,out _);
        bool Reserved(int model,int x,int z,int orientation=0) =>
            (sim.AssessSettlementPlan(Tribe.Blue,model,x,z,orientation).Reasons & HutPlacementReason.Occupied)!=0;
        foreach (var origin in new[]{(31,30),(4,5),(103,51),(66,83)})
            if (!Reserved(1,origin.Item1,origin.Item2) ||
                !Reserved(1,origin.Item1,origin.Item2+5) || Reserved(1,origin.Item1+5,origin.Item2+5))
                throw new InvalidOperationException($"Incorrect native house exclusion at {origin}.");
        if (Reserved(4,35,34) || !Reserved(4,35,33) || Reserved(17,35,34) ||
            !Reserved(5,31,36,0) || Reserved(5,31,36,2) ||
            !Reserved(8,31,36,0) || Reserved(8,31,36,2))
            throw new InvalidOperationException("The tower, Guard Post and schools lost their native footprint at the site boundary.");
        (int x,int z)? first=null;
        for (int radius=0;radius<=5 && !first.HasValue;radius++)
        for (int dz=-radius;dz<=radius && !first.HasValue;dz++)
        for (int dx=-radius;dx<=radius;dx++)
        {
            if (Math.Max(Math.Abs(dx),Math.Abs(dz))!=radius) continue;
            int x=31+dx,z=30+dz;
            if (sim.AssessSettlementPlan(Tribe.Blue,1,x,z,0).BlockedCells!=0) continue;
            first=(x,z);
            break;
        }
        if (first!=(36,25)) throw new InvalidOperationException($"First Blue house was {first}; original was (36,25).");
        if (sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,31,30)!=null ||
            sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,26,25)!=null ||
            sim.Orders.PlaceSettlementPlan(Tribe.Blue,1,36,25)==null)
            throw new InvalidOperationException("The normal Blue house order missed the measured opening plots.");
        bool claimed(int model,int x,int z) =>
            (sim.AssessSettlementPlan(Tribe.Dakini,model,x,z,0).Reasons & HutPlacementReason.OutsideTerritory)==0;
        if (claimed(1,30,124) || !claimed(4,33,127) || !claimed(1,13,125))
            throw new InvalidOperationException("The first two homes or the remote tower lost their original territory rules.");
        var tower=sim.PlaceSettlementPlan(Tribe.Dakini,4,33,127,1);
        if (tower==null) throw new InvalidOperationException("The first Dakini tower was rejected.");
        tower.Construction.Stage=3;
        tower.Construction.Wood=400;
        sim.Tick();
        if (claimed(1,30,124)) throw new InvalidOperationException("An incomplete tower allowed a remote house.");
        tower.Construction.Wood=500;
        sim.Tick();
        if (!claimed(1,30,124) || !claimed(1,38,125) || claimed(1,39,125) ||
            (sim.AssessSettlementPlan(Tribe.Blue,1,30,124,0).Reasons & HutPlacementReason.OutsideTerritory)==0)
            throw new InvalidOperationException("The completed Dakini tower did not extend land to exactly its own building boundary.");
        Console.WriteLine("All four native Reincarnation Site claims, the clipped corners, directional school footprints and normal Blue building placement passed.");
    }

    internal static void Reincarnation()
    {
        var world = new Program.Field(48);
        for (int z = 0; z < world.Size; z++)
        for (int x = 0; x < world.Size; x++) world.SetHeight(x,z,160);
        var rivals = new List<(Tribe, UnitRole, int, int)>();
        foreach (var tribe in new[] { Tribe.Dakini, Tribe.Chumara, Tribe.Matak })
        {
            int x = 8 * (int)tribe;
            rivals.Add((tribe,UnitRole.Shaman,x,20));
            rivals.Add((tribe,UnitRole.Brave,x,21));
        }
        var sim = IslandSimulation.CreateFourTribeMatch(world,4,5,new[]{(4f,6f)},rivals,4752);
        var shamans = sim.Enemies.Where(unit => unit.Role == UnitRole.Shaman).Append(sim.Shaman).ToArray();
        var homes = shamans.ToDictionary(unit => unit,unit => (unit.X,unit.Z));
        foreach (var shaman in shamans)
        {
            shaman.X = 42;
            sim.DamagePerson(shaman,shaman.Life);
        }
        var lastMatak = sim.Enemies.Single(p => p.Tribe == Tribe.Matak && p.Role == UnitRole.Brave);
        sim.DamagePerson(lastMatak,lastMatak.Life);
        for (int i = 1; i < 468; i++) sim.Tick();
        if (shamans.Any(p => p.IsAlive)) throw new InvalidOperationException("A Shaman reincarnated early.");
        sim.Tick();
        foreach (var shaman in shamans)
        {
            if (shaman.Tribe == Tribe.Matak && !shaman.IsAlive) continue;
            if (shaman.Tribe == Tribe.Matak || !shaman.IsAlive || shaman.Life != shaman.MaxLife || (shaman.X,shaman.Z) != homes[shaman])
                throw new InvalidOperationException($"Incorrect {shaman.Tribe} reincarnation at turn 468.");
        }
    }

    internal static IslandSimulation LoadMatch(string file, out Program.Field world, InfernoOpening[] openings = null, int seed = 4752)
    {
        world = new Program.Field(128) { CellNavigation = true };
        var troops = new List<(Tribe, UnitRole, int, int)>();
        var braves = new List<(float, float)>();
        var trees = new List<(int, int, int)>();
        var wildmen = new List<(float, float)>();
        int sx = -1, sz = -1;
        byte[] data=File.ReadAllBytes(file);
        using var reader=new BinaryReader(new MemoryStream(data));
        const int table=128*128*5+67, record=55;
        (int x,int z,int prayer,int occasions,int people,int recovery)? head=null;
        for (int z = 0; z < 128; z++)
        for (int x = 0; x < 128; x++) world.SetHeight(x, z, reader.ReadUInt16());
        for (int i = 0; i < 2000; i++)
        {
            int off=table+record*i;
            reader.BaseStream.Position=off;
            int model = reader.ReadByte(), type = reader.ReadByte(), owner = reader.ReadByte();
            int rx = reader.ReadUInt16(), rz = reader.ReadUInt16(), x = rx >> 9, z = rz >> 9;
            if (type == 5 && model >= 1 && model <= 6) trees.Add((x,z,400));
            if (type==6 && model==6 && data[off+7]==0)
            {
                for (int j=0;j<10;j++)
                {
                    int link=BitConverter.ToUInt16(data,off+13+2*j);
                    if (link==0 || link>2000) continue;
                    int target=table+record*(link-1);
                    if (data[target]!=2 || data[target+1]!=6 || data[target+7]!=11 || data[target+8]!=8) continue;
                    head=(x,z,BitConverter.ToInt16(data,off+33),(sbyte)data[off+10],
                          BitConverter.ToUInt16(data,off+11),BitConverter.ToUInt16(data,off+37));
                }
            }
            if (type != 1) continue;
            if (model == 1 && owner == 255) wildmen.Add((rx/512f-.5f,rz/512f-.5f));
            if (owner == 0 && model == 7) { sx = x; sz = z; }
            else if (owner == 0 && model == 2) braves.Add((x,z));
            else if (owner >= 1 && owner <= 3)
                troops.Add(((Tribe)owner, model == 7 ? UnitRole.Shaman : UnitRole.Brave, x, z));
        }
        if (braves.Count != 6 || troops.Count != 21 || trees.Count != 134 || wildmen.Count != 138)
            throw new InvalidDataException("Unexpected Inferno starting roster.");
        TerrainSurface.PrepareCoast(world);
        var sim = IslandSimulation.CreateFourTribeMatch(world, sx, sz, braves, troops, seed);
        sim.ReserveReincarnationSites();
        sim.StartDwellings(trees);
        sim.StartWildmen(wildmen);
        if (head is not { } h) throw new InvalidDataException("Inferno is missing its Firestorm Stone Head.");
        sim.StartFirestormHead(h.x,h.z,h.prayer,h.occasions,h.people,h.recovery);
        sim.FaceBravesToward(sx,sz);
        sim.StartInfernoOpponents(openings ?? InfernoOpening.Load(Path.GetDirectoryName(file)));
        return sim;
    }

    internal static void Village(string file)
    {
        CheckChumaraPlots(file);
        var profiles=InfernoOpening.Load(Path.GetDirectoryName(file));
        if (profiles.Any(p=>p.HousePercentage!=18 || p.ProjectLimit!=4 || p.SchoolProjectLimit!=3))
            throw new InvalidDataException("Unrecognised Inferno housing profile.");
        var sim=LoadMatch(file,out _,profiles);
        bool sawCarriers=false,sawDelivery=false,sawReinforcement=false,sawRooms=false;
        sim.DrowningStarted+=unit=>
        {
            if (sim.TickNumber<1024 && unit.Tribe==Tribe.Matak && Math.Abs(unit.X-78)<3 && Math.Abs(unit.Z-85)<3)
                throw new InvalidOperationException("A Matak tower worker drowned on the opening shore.");
        };
        Console.WriteLine("turn,tribe,people,braves,house plots,completed homes,indoor residents,births,house builders");
        int redOpeningBirths=0;
        for (int t=1;t<=8500;t++)
        {
            sim.Tick();
            if (t<1536)
            {
                sawCarriers |= sim.Enemies.Any(p=>p.ManualTimber && p.Source!=null && p.SupplySite!=null && p.Source.Reserved>=100);
                sawDelivery |= sim.Dwellings.Any(s=>sim.WoodSources.Any(w=>w.IsLoose && w.Wood>0 &&
                    w.X==s.Construction.ApproachX && w.Z==s.Construction.ApproachZ));
                sawReinforcement |= sim.Dwellings.Any(s=>s.IsHouse && s.WorkerCount>2);
                sawRooms |= sim.Dwellings.Any(s=>s.IsHouse && s.ResidentCount>0);
            }
            if ((t&255)!=0 && t!=8500) continue;
            foreach (var owner in new[]{Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
            {
                var homes=sim.Dwellings.Where(s=>s.IsHouse && s.Tribe==owner).ToList();
                var people=sim.Enemies.Where(p=>p.Tribe==owner && p.IsAlive && !p.IsGhost).ToList();
                Console.WriteLine($"{t},{owner},{people.Count},{people.Count(p=>p.Role==UnitRole.Brave)},{homes.Count},{homes.Count(s=>s.Complete)},{homes.Sum(s=>s.ResidentCount)},{homes.Sum(s=>s.Births)},{homes.Sum(s=>s.WorkerCount)}");
                if (owner==Tribe.Dakini)
                {
                    int births=homes.Sum(site=>site.Births);
                    if (t==4096) redOpeningBirths=births;
                    if (t==8500 && births<=redOpeningBirths)
                        throw new InvalidOperationException("The red houses stopped producing Braves as the tribe expanded.");
                }
                if (t==4096 && (homes.Count(s=>s.Complete)<5 || people.Count<16))
                    throw new InvalidOperationException($"The {owner} village stalled.");
            }
        }
        if (!sawCarriers || !sawDelivery || !sawReinforcement || !sawRooms)
            throw new InvalidOperationException($"Missing original village work. Carriers {sawCarriers}, pile {sawDelivery}, crew {sawReinforcement}, residents {sawRooms}.");
    }

    private static void CheckChumaraPlots(string file)
    {
        var sim=LoadMatch(file,out _,seed:-1910910984);
        while (sim.TickNumber<138) sim.Tick();
        var allowed=new HashSet<(int,int)>();
        for (int z=38;z<=51;z++)
        for (int x=90;x<=103;x++)
            if (sim.AssessSettlementPlan(Tribe.Chumara,1,x,z,0).BlockedCells==0) allowed.Add((x,z));
        var native=new[]{(98,42),(99,42),(100,42),(101,42),(94,49),(95,49),(96,49)};
        if (!allowed.SetEquals(native))
            throw new InvalidOperationException("Chumara's unbuilt village did not have the original seven available house lots.");
        // Finishing the tower extends the border. Test the two original
        // sites before that event and the next plot on the following search.
        var tower=sim.Dwellings.Single(p=>p.Tribe==Tribe.Chumara && p.Model==4);
        while (!tower.Complete && sim.TickNumber<576)sim.Tick();
        if(!tower.Complete)throw new InvalidOperationException("Chumara failed to complete its tower by turn 576.");
        var chosen=sim.Dwellings.Where(p=>p.Tribe==Tribe.Chumara && p.IsHouse).Select(p=>(p.X,p.Z)).ToArray();
        if (!chosen.SequenceEqual(new[]{(101,42),(94,49)}))
            throw new InvalidOperationException("Chumara's search did not take the two original sites before the tower finished.");
        int deadline=sim.TickNumber+64;
        while (sim.TickNumber<deadline && sim.Dwellings.Count(p=>p.Tribe==Tribe.Chumara && p.IsHouse)==2)sim.Tick();
        var after=sim.Dwellings.Where(p=>p.Tribe==Tribe.Chumara && p.IsHouse).Select(p=>(p.X,p.Z)).ToArray();
        if(!after.SequenceEqual(new[]{(101,42),(94,49),(92,33)}))
            throw new InvalidOperationException("Chumara failed to expand into the new territory after completing its tower.");
    }

    internal static void ConvertOpening(string file)
    {
        ConvertChecks.OpeningCircles(file);
        ConvertChecks.VillageSearch(file);
        ConvertChecks.CoastalSearch(file);
        var profiles=InfernoOpening.Load(Path.GetDirectoryName(file));
        foreach (var profile in profiles)
        {
            foreach (var step in new[] { (29,true), (30,false), (24,false), (20,false), (19,true) })
            {
                profile.UpdateWildSearch(step.Item1);
                if (profile.SeekingWildmen!=step.Item2)
                    throw new InvalidDataException($"Unexpected recruitment state for {profile.Owner} with {step.Item1} people.");
            }
        }
        var sim=LoadMatch(file,out var world,profiles);
        var casts=new int[4];
        var recruits=new int[4];
        bool matakReachedBlue=false;
        int Raw(float value) => (short)(int)Math.Round((value+.5f)*512);
        sim.ConvertStarted+=spell=>
        {
            int owner=(int)spell.Owner;
            var profile=profiles[owner-1];
            if (!profile.SeekingWildmen || profile.Mana<10000) throw new InvalidOperationException("Unaffordable or disabled computer conversion.");
            if (casts[owner]++==0 && owner!=1)
            {
                var expected=owner==2 ? (89f,40f) : (71f,88f);
                if (sim.TickNumber!=74 || (spell.X,spell.Z)!=expected)
                    throw new InvalidOperationException($"Unexpected first Convert cell for {spell.Owner}.");
            }
            Console.WriteLine($"cast,{sim.TickNumber},{owner},{profile.Mana},{Raw(spell.SourceX)},{Raw(spell.SourceZ)},{Raw(spell.X)},{Raw(spell.Z)}");
        };
        sim.WildmanConverted+=(person,tribe)=>
        {
            recruits[(int)tribe]++;
            Console.WriteLine($"recruit,{sim.TickNumber},{(int)tribe},{Raw(person.X)},{Raw(person.Z)}");
        };
        for (int t=1;t<=8500;t++)
        {
            sim.Tick();
            if (!matakReachedBlue && (t&7)==0) matakReachedBlue=MatakAttackingBlueHome(sim);
            if (t==24)
                foreach (var patch in new[]{(31,30,320),(4,5,64),(103,51,512),(66,83,64)})
                    for (int dz=-2;dz<=3;dz++)
                    for (int dx=-2;dx<=3;dx++)
                        if (!((dx==-2 || dx==3) && (dz==-2 || dz==3)) && world.GetHeight(patch.Item1+dx,patch.Item2+dz)!=patch.Item3)
                            throw new InvalidOperationException($"Wrong reincarnation terrain at {patch.Item1+dx},{patch.Item2+dz}.");
            if (t%256!=0 && t!=8500) continue;
            foreach (var profile in profiles)
            {
                int owner=(int)profile.Owner;
                int people=sim.Enemies.Count(p=>p.Tribe==profile.Owner && p.IsAlive && !p.IsGhost);
                var shaman=sim.Enemies.First(p=>p.Tribe==profile.Owner && p.Role==UnitRole.Shaman);
                Console.WriteLine($"tribe,{t},{owner},{people},{casts[owner]},{recruits[owner]},{profile.Mana},{Raw(shaman.X)},{Raw(shaman.Z)}");
                if (t==4096 && (casts[owner]<3 || recruits[owner]<10))
                    throw new InvalidOperationException($"The {profile.Owner} failed to recruit its opening Wildmen.");
            }
        }
        // A village can miss the 6,080 CP poll if spell spending leaves it under
        // 100,001 mana. Keep the population sample at 8,500 and follow the next
        // two decisions independently to confirm the army can reach the march.
        while (sim.DakiniRaidDepartures==0 && sim.TickNumber<12600 && !sim.SkirmishEnded)
        {
            sim.Tick();
            if (!matakReachedBlue && (sim.TickNumber&7)==0) matakReachedBlue=MatakAttackingBlueHome(sim);
        }
        bool earlierMatakVictory=matakReachedBlue && sim.SkirmishEnded && sim.LivingBraveCount==0 && !sim.Shaman.IsAlive;
        if (sim.DakiniRaidDepartures==0 && !earlierMatakVictory)
            throw new InvalidOperationException($"The village failed to produce a Dakini march or a Matak victory by {sim.TickNumber}.");
        Console.WriteLine($"Turn {sim.TickNumber}: Dakini departures {sim.DakiniRaidDepartures}, earlier Matak victory {earlierMatakVictory}.");
    }

    private static bool MatakAttackingBlueHome(IslandSimulation sim) =>
        sim.GreenRaidOrders>0 && sim.Enemies.Any(p=>p.Tribe==Tribe.Matak && p.IsAlive &&
            p.AttackTarget?.Tribe==Tribe.Blue && Math.Abs(p.X-31)<=10 && Math.Abs(p.Z-30)<=10);

    internal static void Run(string file, int turns, TextWriter output)
    {
        var sim = LoadMatch(file,out var world);
        int departure=-1, matakContact=-1, firstLoss=-1, defeat=-1;
        sim.UnitDied += unit =>
        {
            if (unit.Tribe == Tribe.Blue && firstLoss < 0) firstLoss=sim.TickNumber;
        };
        var graduates = new HashSet<(Tribe, UnitRole)>();
        var earlyHouses = new HashSet<Tribe>();
        sim.SettlementTrained += (_, graduate) => graduates.Add((graduate.Tribe, graduate.Role));
        var last = new Dictionary<DwellingSite, (int Stage, int Wood, int Workers, int Births)>();
        output.WriteLine("turn,tribe,model,x,z,stage,wood,workers,births");
        for (int i = 1; i <= turns; i++)
        {
            sim.Tick();
            if (sim.DakiniRaidDepartures > 0 && departure < 0) departure=sim.TickNumber;
            if (matakContact<0 && (i&3)==0 && MatakAttackingBlueHome(sim)) matakContact=sim.TickNumber;
            if (sim.SkirmishEnded && defeat < 0) defeat=sim.TickNumber;
            foreach (var site in sim.Dwellings)
            {
                if (i<=2200 && site.IsHouse && site.Complete) earlyHouses.Add(site.Tribe);
                var now = (site.Stage, site.Wood, site.WorkerCount, site.Births);
                if (last.TryGetValue(site, out var was) && was == now) continue;
                if (site.Model == 4 && !last.ContainsKey(site) && i < 100)
                {
                    var expected = site.Tribe == Tribe.Dakini ? (40,33,127) : site.Tribe == Tribe.Chumara ? (39,95,35) : (38,78,85);
                    if ((i,site.X,site.Z) != expected) throw new InvalidOperationException($"Inferno {site.Tribe} first tower {(i,site.X,site.Z)}");
                }
                last[site] = now;
                output.WriteLine($"{i},{site.Tribe},{site.Model},{site.X},{site.Z},{site.Stage},{site.Wood},{site.WorkerCount},{site.Births}");
            }
            if (i == 41 && sim.Dwellings.Count(d => d.Model == 4) != 3)
                throw new InvalidOperationException("The three Inferno opponents did not issue their opening tower orders.");
        }
        if (turns >= 2200)
            foreach (var tribe in new[] {Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
                if (!earlyHouses.Contains(tribe))
                {
                    var workers = sim.Enemies.Where(p => p.Tribe == tribe && p.HutOrder != null)
                        .Select(p => $"{p.WorkAction} {p.X:F1},{p.Z:F1} -> {p.GoalX},{p.GoalZ} (waiting {p.IsWaitingForRoute}, target {p.HutOrder.X},{p.HutOrder.Z})");
                    throw new InvalidOperationException($"{tribe} failed to complete its first hut. {string.Join(" / ", workers)}");
                }
        if (turns >= 7000)
            foreach (var tribe in new[] {Tribe.Dakini,Tribe.Chumara,Tribe.Matak})
                foreach (var role in new[] {UnitRole.Warrior,UnitRole.Firewarrior})
                    if (!graduates.Contains((tribe,role)))
                        throw new InvalidOperationException($"{tribe} did not train a {role} in the opening.");
        if (turns >= 8000)
        {
            output.WriteLine($"Dakini departure={departure}, Matak contact={matakContact}, first Blue loss={firstLoss}, defeat={defeat}, red force={sim.DakiniRaid.Count}, living Blue={sim.LivingBraveCount}");
            if (firstLoss>=0 && !(departure>=0 && departure<=firstLoss || matakContact>=0 && matakContact<=firstLoss) ||
                defeat>=0 && (firstLoss<0 || defeat<firstLoss || sim.LivingBraveCount!=0 || sim.Shaman.IsAlive))
                throw new InvalidOperationException($"Blue losses precede both attacking armies or conflict with the end of the match.");
            if (turns>=15000 && defeat<0) throw new InvalidOperationException("The passive match failed to resolve.");
        }
    }
}
