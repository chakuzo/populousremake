using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoVillageRecoveryChecks
{
    internal static void Run(string map)
    {
        Schools(map,repeat:false);
        Schools(map,repeat:true);
        Towers(map,cutOff:false);
        Towers(map,cutOff:true);
    }

    private static readonly Tribe[] Rivals={Tribe.Chumara,Tribe.Matak};

    private static void Schools(string map,bool repeat)
    {
        var sim=InfernoChecks.LoadMatch(map,out _);
        while (sim.TickNumber<4224) sim.Tick();
        var hit=sim.Dwellings.Where(s=>Rivals.Contains(s.Tribe) && s.Complete && s.TrainingRole.HasValue).ToList();
        foreach (var owner in Rivals)
            if (!hit.Any(s=>s.Tribe==owner && s.Model==5)) throw new Exception("Missing established Temple.");
        var workers=new HashSet<DwellingSite>();
        var repaired=new HashSet<DwellingSite>();
        var graduates=new HashSet<Tribe>();
        sim.SettlementTrained+=(brave,graduate)=>
        {
            if (repaired.Any(s=>s.Tribe==graduate.Tribe && s.TrainingRole==graduate.Role)) graduates.Add(graduate.Tribe);
        };
        if (repeat)
        {
            foreach (var p in sim.Enemies.Where(p=>Rivals.Contains(p.Tribe) && p.IsAlive &&
                    !p.IsGhost && p.Role!=UnitRole.Shaman && p.Role!=UnitRole.Brave).ToArray())
                sim.DamagePerson(p,p.Life,attacker:Tribe.Blue);
        }
        foreach (var s in hit) s.Walls.Hit(2001);
        while (sim.TickNumber<10000 && !sim.SkirmishEnded)
        {
            sim.Tick();
            if (repeat && sim.TickNumber==5248)
                foreach (var s in hit) s.Walls.Hit(2001);
            foreach (var s in hit)
            {
                if (s.WorkerCount>0) workers.Add(s);
                if (s.Complete && repaired.Add(s))
                {
                    if (s.Wood!=800 || !workers.Contains(s) || !sim.Dwellings.Contains(s))
                        throw new Exception("Damaged school reopened without its original site, timber and workers.");
                    Console.WriteLine($"Repair {repeat} {s.Tribe} {s.Name} {s.X},{s.Z} {sim.TickNumber}");
                }
            }
            if (repaired.Count==hit.Count && (!repeat || Rivals.All(graduates.Contains))) break;
        }
        if (repaired.Count!=hit.Count || repeat && !Rivals.All(graduates.Contains))
            throw new Exception($"At {sim.TickNumber} rebuilt {repaired.Count}/{hit.Count}, graduates {string.Join(",",graduates)}, missing "+
                string.Join(" ",hit.Except(repaired).Select(s=>$"{s.Tribe}/{s.Model}/{s.WorkerCount}/{s.Wood}")));
    }

    private static void Towers(string map,bool cutOff)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(map));
        var sim=InfernoChecks.LoadMatch(map,out var world,plans);
        while (sim.TickNumber<4224) sim.Tick();
        var tested=plans.Where(p=>Rivals.Contains(p.Owner)).ToArray();
        var previous=tested.Select(p=>p.HomeTower).ToArray();
        if (previous.Any(s=>s?.Complete!=true)) throw new Exception("The control needs two standing village towers.");
        foreach (var s in previous)
        {
            s.Walls.Hit(30000);
            if (cutOff)
                for (int dz=-4;dz<=4;dz++)
                for (int dx=-4;dx<=4;dx++) world.SetHeight(s.X+dx,s.Z+dz,0);
        }
        var crew=new HashSet<(DwellingSite site,SimUnit worker)>();
        while (sim.TickNumber<9000 && !sim.SkirmishEnded &&
                tested.Any(p=>p.HomeTower?.Complete!=true || previous.Contains(p.HomeTower)))
        {
            sim.Tick();
            foreach (var p in tested)
            {
                var site=p.HomeTower;
                if (site==null || previous.Contains(site)) continue;
                var hut=site.Construction;
                foreach (var worker in hut.Workers)
                {
                    if (!crew.Add((site,worker))) continue;
                    int x=GridRoutes.Nearest(worker.X,world.Size),z=GridRoutes.Nearest(worker.Z,world.Size);
                    world.Buildings.Redirect(ref x,ref z);
                    if (GridRoutes.Find(world,x,z,hut.ApproachX,hut.ApproachZ)==null)
                        throw new Exception($"{p.Owner} assigned a tower builder at {x},{z} with no route to {hut.ApproachX},{hut.ApproachZ} on turn {sim.TickNumber}.");
                }
            }
        }
        foreach (var p in tested)
        {
            var s=p.HomeTower;
            if (s?.Complete!=true || previous.Contains(s) || s.FrontierIndex>=0 || world.WalkHeight(s.X,s.Z)<=world.WaterHeight)
                throw new Exception($"{p.Owner} failed to relocate its village tower after {(cutOff?"flooding":"destruction")}.");
            int distance=(int)Math.Max(Math.Abs(GridRoutes.Delta(p.TowerX,s.X,world.Size)),Math.Abs(GridRoutes.Delta(p.TowerZ,s.Z,world.Size)));
            if (distance<(cutOff?4:1)) throw new Exception("Rebuilt on the lost footprint.");
            Console.WriteLine($"Replacement tower {p.Owner} ({s.X},{s.Z}) {distance} cells from original, complete {s.CompletedTurn}");
        }
    }
}
