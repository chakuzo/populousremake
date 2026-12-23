using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PopulousRemake;

// Compare the traced Inferno temple opening, including rejected or delayed orders.
internal static class TempleOpeningChecks
{
    private static int Cell(int raw) => (raw & 65535) / 512;
    private static float Point(int raw) => (raw & 65535) / 512f - 0.5f;

    internal static void Compare(string map, string originalLog, TextWriter workTrace=null)
    {
        var lines = File.ReadAllLines(originalLog);
        var start = lines.Select(line => Regex.Match(line, @"playback armed - level 23 .*?, seed (-?\d+),")).First(m => m.Success);
        var orders = lines.Select(line => Regex.Match(line, @"BLUE_MATCH,(plan|worker|spell|opened|population),([-\d,]+)"))
            .Where(m => m.Success).Select(m => (kind: m.Groups[1].Value, args: Array.ConvertAll(m.Groups[2].Value.Split(','), int.Parse)))
            .Where(row => row.args[0] <= 3600).ToLookup(row => row.args[0]);
        if (!orders.Any(group => group.Any(row => row.kind == "worker"))) throw new InvalidDataException("Missing original worker trace.");
        var sim = InfernoChecks.LoadMatch(map, out var world, seed: int.Parse(start.Groups[1].Value));
        sim.Orders.SetSpellCharging(2, false);
        var sites = new Dictionary<(int,int),DwellingSite>();
        var nativeSites = new Dictionary<int,DwellingSite>();
        var firstComplete = new Dictionary<DwellingSite,int>();
        var workers = new Dictionary<int,SimUnit>();
        var previousWork = new Dictionary<int,string>();
        DwellingSite Site(int id, int x, int z)
        {
            if (nativeSites.TryGetValue(id,out var existing)) return existing;
            // An oriented school's native Thing centre can be one cell away from its plan anchor.
            var candidates=sites.Where(pair=>Math.Abs(GridRoutes.Delta(Cell(x),pair.Key.Item1,world.Size))<=1 &&
                Math.Abs(GridRoutes.Delta(Cell(z),pair.Key.Item2,world.Size))<=1).Select(pair=>pair.Value).ToArray();
            if (candidates.Length!=1) return null;
            return nativeSites[id]=candidates[0];
        }
        int accepted = 0, issued = 0;
        while (sim.TickNumber <= 3600)
        {
            int turn = sim.TickNumber;
            if (workTrace!=null && turn<=560 && sites.TryGetValue((36,25),out var opening))
            {
                var hut=opening.Construction;
                void Change(int person, string state, float x, float z)
                {
                    if (previousWork.TryGetValue(person,out var previous) && previous==state) return;
                    previousWork[person]=state;
                    workTrace.WriteLine(FormattableString.Invariant($"{turn},{person},{x:F3},{z:F3},{state}"));
                }
                Change(-1,$"{hut.Stage},{hut.Wood},{hut.WorkerCount}",hut.X,hut.Z);
                for (int i=0;i<hut.Graders.Length;i++)
                {
                    int x=hut.PointX(i,world.Size), z=hut.PointZ(i,world.Size);
                    Change(-2-i,$"height,{world.GetHeight(x,z)}",x,z);
                }
                foreach (var pair in workers)
                {
                    var w=pair.Value;
                    Change(pair.Key,$"{w.WorkAction},{w.WoodCarrying},{w.Source?.X},{w.Source?.Z}",w.X,w.Z);
                }
            }
            foreach (var site in sites.Values)
                if (site.Complete && !firstComplete.ContainsKey(site)) firstComplete.Add(site,turn);
            if (turn == 3400)
            {
                sim.Orders.SetSpellCharging(17, false);
                sim.Orders.SetSpellCharging(8, true);
            }
            foreach (var (kind, a) in orders[turn])
            {
                if (kind == "plan")
                {
                    var site = sim.Orders.PlaceSettlementPlan(Tribe.Blue,a[1],a[2],a[3],a[4]);
                    if (site != null) sites[(a[2],a[3])] = site;
                    Console.WriteLine($"t{turn} model {a[1]} plan at {a[2]},{a[3]} accepted {site!=null}");
                }
                else if (kind == "spell" && a[1] == 0)
                {
                    int model=a[2], before=sim.SpellShots(model);
                    bool ok=sim.Orders.CastSpell(model,Point(a[3]),Point(a[4]));
                    Console.WriteLine($"t{turn} spell {model} at {a[3]},{a[4]} stock {before}, accepted {ok}");
                }
                else if (kind == "worker")
                {
                    issued++;
                    if (!workers.TryGetValue(a[2],out var worker))
                    {
                        // The two engines assign different object IDs. Bind a new original
                        // worker once, only when an unmatched Brave stands within 1.5 cells.
                        float Distance(SimUnit p)
                        {
                            float x=GridRoutes.Delta(p.X,Point(a[3]),world.Size);
                            float z=GridRoutes.Delta(p.Z,Point(a[4]),world.Size);
                            return x*x+z*z;
                        }
                        worker=sim.Braves.Where(p=>p.IsAlive && p.Role==UnitRole.Brave && !workers.ContainsValue(p))
                            .Where(p=>Distance(p)<=2.25f).OrderBy(Distance).FirstOrDefault();
                        if (worker!=null) workers.Add(a[2],worker);
                    }
                    bool ok=false;
                    var site=Site(a[5],a[6],a[7]);
                    if (worker!=null && worker.IsAlive && worker.Role==UnitRole.Brave && site!=null)
                        ok=a[1]==1 ? sim.Orders.OrderBuild(worker,site) :
                            site.IsHouse ? sim.Orders.OrderEnterDwelling(worker,site) : sim.Orders.OrderTrain(worker,site);
                    if (ok) accepted++;
                    else Console.WriteLine($"t{turn} worker {a[2]} at {a[3]},{a[4]} request {a[1]} for {Cell(a[6])},{Cell(a[7])} unmatched or rejected");
                }
                else if (kind == "opened" && a[2] != 2 && a[2] != 3)
                {
                    var site=Site(a[1],a[3],a[4]);
                    Console.WriteLine($"t{turn} native model {a[2]} standing by this turn at {Cell(a[3])},{Cell(a[4])}, remake finished {site?.Complete}");
                }
                else if (kind == "population")
                {
                    var rivals=Enumerable.Range(1,3).Select(t=>sim.Enemies.Count(p=>p.IsAlive && (int)p.Tribe==t));
                    Console.WriteLine($"t{turn} native {string.Join("/",a.Skip(1).Take(4))}, remake {sim.LivingBraveCount+(sim.Shaman.IsAlive?1:0)}/{string.Join("/",rivals)}");
                }
            }
            sim.Tick();
        }
        foreach (var pair in sites)
            Console.WriteLine($"Remake {pair.Key.Item1},{pair.Key.Item2} first completion {firstComplete.GetValueOrDefault(pair.Value)}");
        Console.WriteLine($"Accepted {accepted} of {issued} traced work orders. {workers.Count} identified workers.");
    }
}
