using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoMatchChecks
{
    private static float Dist(float x,float z,float tx,float tz)
    {
        float dx=GridRoutes.Delta(x,tx,128),dz=GridRoutes.Delta(z,tz,128);
        return dx*dx+dz*dz;
    }
    private static int Cell(float p) => GridRoutes.Nearest(p,128);

    // This playthrough issues the same orders as a solo player. The original level supplies all people,
    // wood and terrain. It observes unit positions without fog of war so it can be replayed unattended.
    internal static void Play(string path,int limit,TextWriter log, Action<IslandSimulation> created=null, Action<IslandSimulation> advanced=null,
        bool requireVictory=true,bool templesFirst=false,int seed=4752,bool coastal=false)
    {
        var sim=InfernoChecks.LoadMatch(path,out var land,seed:seed);
        created?.Invoke(sim);
        var built=new List<DwellingSite>();
        int casts=0, attacks=0;
        var campaignTribe=Tribe.Dakini;
        bool warParty=false;
        var spellUses=new SortedDictionary<int,int>();
        void Used(int model)
        {
            casts++;
            spellUses[model]=spellUses.TryGetValue(model,out int count) ? count+1 : 1;
        }
        var rivalCasts=new Dictionary<(Tribe owner,int model),int>();
        void RivalCast(Tribe owner,int model)
        {
            if(owner==Tribe.Blue)return;
            var key=(owner,model);
            rivalCasts[key]=rivalCasts.TryGetValue(key,out int total)?total+1:1;
        }
        sim.BlastStarted+=s=>RivalCast(s.Owner,2);
        sim.LightningStarted+=s=>RivalCast(s.Owner,3);
        sim.SwarmStarted+=s=>RivalCast(s.Owner,5);
        sim.HypnotismStarted+=s=>RivalCast(s.Owner,7);
        sim.EnchantmentStarted+=s=>RivalCast(s.Owner,s.Model);
        sim.HazardStarted+=s=>RivalCast(s.Owner,s.Model);
        int[] planOrder=templesFirst ? new[]{1,1,5,1,5,8,1,1,1,7,1,5,1,1} : new[]{1,1,1,8,5,1,5,1,7,1,1,8,1,1};
        if (coastal)
            planOrder=new[]{1,1,5,1,8,1,1,1,1,1,7,1,1,1,1,1,1,1,1,8,1,1,1,1,1,1,1,1,1,1};
        var reachable=new bool[land.Size*land.Size];
        int source=-1, mappedTurn=-1;
        var reachableByOrigin=new Dictionary<int,bool[]>();
        int searchTurn=-1;
        uint searchRevision=0;
        void FloodWalking(int origin,bool[] area)
        {
            var queue=new Queue<int>(); queue.Enqueue(origin);area[origin]=true;
            while(queue.Count>0)
            {
                int cell=queue.Dequeue(),cx=cell%land.Size,cz=cell/land.Size;
                for(int dz=-1;dz<=1;dz++)
                for(int dx=-1;dx<=1;dx++)
                {
                    int nx=GridRoutes.Wrap(cx+dx,land.Size),nz=GridRoutes.Wrap(cz+dz,land.Size),i=nx+nz*land.Size;
                    if(area[i] || !GridRoutes.CanTraverse(land,cx,cz,nx,nz))continue;
                    area[i]=true;
                    queue.Enqueue(i);
                }
            }
        }
        void MapWalking(SimUnit unit)
        {
            int x=Cell(unit.X),z=Cell(unit.Z);
            land.Buildings.Redirect(ref x,ref z);
            int origin=x+z*land.Size;
            if(source==origin && sim.TickNumber-mappedTurn<192)return;
            source=origin; mappedTurn=sim.TickNumber;
            Array.Clear(reachable);
            FloodWalking(origin,reachable);
        }
        bool Route(SimUnit unit,float tx,float tz)
        {
            int x=Cell(unit.X),z=Cell(unit.Z),gx=Cell(tx),gz=Cell(tz);
            land.Buildings.Redirect(ref x,ref z);land.Buildings.Redirect(ref gx,ref gz);
            uint revision=land.Buildings.Revision;
            if (searchTurn!=sim.TickNumber || searchRevision!=revision)
            {
                reachableByOrigin.Clear();
                searchTurn=sim.TickNumber;
                searchRevision=revision;
            }
            int from=z*land.Size+x, goal=gz*land.Size+gx;
            if (reachableByOrigin.TryGetValue(from,out var area)) return area[goal];
            if (GridRoutes.Find(land,x,z,gx,gz)!=null) return true;
            // An army on the opposite shore can reject dozens of targets from one cell.
            // After its first failed A*, resolve subsequent targets from the same directed graph.
            area=new bool[land.Size*land.Size];
            FloodWalking(from,area);
            reachableByOrigin.Add(from,area);
            return false;
        }
        // A captain can remain offshore after the last boatyard falls. Walk to a casting
        // position on the near bank, the same way a player can target the boat from shore.
        bool ApproachForSpell(SimUnit caster,float xTarget,float zTarget)
        {
            bool huntBoats=coastal && sim.LivingEnemies<10;
            float range=huntBoats ? sim.BlastRange-.25f : 8;
            if (Dist(caster.X,caster.Z,xTarget,zTarget)<range*range) return true;
            MapWalking(caster);
            var sites=new List<(int x,int z,float d)>();
            for(int dz=-7;dz<=7;dz++)
            for(int dx=-7;dx<=7;dx++)
            {
                if(dx*dx+dz*dz>49)continue;
                int x=GridRoutes.Wrap(Cell(xTarget)+dx,land.Size),z=GridRoutes.Wrap(Cell(zTarget)+dz,land.Size);
                if(!reachable[x+z*land.Size] || GridRoutes.WalkHeight(land,x,z)<land.WaterHeight+2 || land.Buildings.Contains(x,z))continue;
                sites.Add((x,z,Dist(caster.X,caster.Z,x,z)));
            }
            var ordered=huntBoats
                ? sites.OrderBy(p=>Dist(p.x,p.z,xTarget,zTarget)).ThenBy(p=>p.d)
                : sites.OrderBy(p=>p.d);
            foreach(var site in ordered)
                if(Route(caster,site.x,site.z) && sim.Orders.OrderMove(caster,site.x,site.z)) return true;
            return false;
        }
        void BridgeToward(SimUnit caster,float xTarget,float zTarget)
        {
            MapWalking(caster);
            int nearest=source;
            float distance=Dist(caster.X,caster.Z,xTarget,zTarget);
            sim.Orders.SetSpellCharging(12,true);
            for(int i=0;i<reachable.Length;i++)
            {
                if(!reachable[i] || land.Buildings.Contains(i%land.Size,i/land.Size) ||
                    GridRoutes.WalkHeight(land,i%land.Size,i/land.Size)<=land.WaterHeight+1)continue;
                float d=Dist(i%land.Size,i/land.Size,xTarget,zTarget);
                if(d<distance){ distance=d;nearest=i; }
            }
            int bx=nearest%land.Size,bz=nearest/land.Size;
            if(Dist(caster.X,caster.Z,bx,bz)>1 && sim.Orders.OrderMove(caster,bx,bz))return;
            float dx=GridRoutes.Delta(caster.X,xTarget,land.Size),dz=GridRoutes.Delta(caster.Z,zTarget,land.Size);
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<1)return;
            float scale=Math.Min(1,(sim.LandBridgeRange-.5f)/length);
            float tx=GridRoutes.Wrap(caster.X+dx*scale,land.Size),tz=GridRoutes.Wrap(caster.Z+dz*scale,land.Size);
            if(sim.Orders.CastSpell(12,tx,tz))
            {
                Used(12);source=-1;
                log.WriteLine($"t{sim.TickNumber} extended route with Land Bridge from {caster.X:F1},{caster.Z:F1} to {tx:F1},{tz:F1}");
            }
        }
        void Village()
        {
            int homeX=31,homeZ=30;
            built.RemoveAll(b=>!sim.Dwellings.Contains(b));
            var workers=sim.Braves.Where(p=>p.IsAlive && p.Role==UnitRole.Brave && p.HutOrder==null &&
                !p.InCombat && !p.HasAttackOrder && !sim.HasWorshipOrder(p)).ToList();
            var incomplete=built.FirstOrDefault(b=>!b.Complete && sim.Dwellings.Contains(b));
            if (incomplete==null && built.Count<planOrder.Length && workers.Count>0)
            {
                // Preserve the opening sequence while replacing buildings lost later in the match.
                var planned=new List<int>(planOrder);
                foreach (var site in built)
                    planned.Remove(site.IsHouse ? 1 : site.Model);
                int next=planned[0];
                for(int radius=2;radius<=(coastal ? 20 : 12) && incomplete==null;radius++)
                for(int z=-radius;z<=radius && incomplete==null;z++)
                for(int x=-radius;x<=radius && incomplete==null;x++)
                {
                    if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                    int px=homeX+x,pz=homeZ+z;
                    if(!Route(workers[0],px,pz))continue;
                    incomplete=sim.Orders.PlaceSettlementPlan(Tribe.Blue,next,px,pz);
                }
                if(incomplete!=null){built.Add(incomplete);log.WriteLine($"t{sim.TickNumber} plan {next} at {incomplete.X},{incomplete.Z}");}
            }
            if(incomplete!=null)
                foreach(var w in workers.OrderBy(p=>Dist(p.X,p.Z,incomplete.X,incomplete.Z)).Take(4))sim.Orders.OrderBuild(w,incomplete);
            foreach(var hut in built.Where(b=>b.Complete && sim.Dwellings.Contains(b)))
            {
                var free=workers.FirstOrDefault(p=>p.HutOrder==null && !p.HasAttackOrder);
                if(hut.IsHouse && free!=null && hut.Occupants.Count<2 && workers.Count(p=>p.HutOrder==null)>2)
                    sim.Orders.OrderEnterDwelling(free,hut);
                if (!hut.TrainingRole.HasValue || hut.Construction.Trainee!=null || hut.Construction.QueuedCount!=0)continue;
                int remainingWorkers=coastal ? Math.Min(35,7+sim.TickNumber/450) : 7;
                if(sim.Braves.Count(p=>p.IsAlive && p.Role==UnitRole.Brave)<remainingWorkers)continue;
                if(hut.TrainingRole==UnitRole.Spy)continue;
                if(hut.TrainingRole==UnitRole.Preacher && sim.Braves.Count(p=>p.IsAlive && p.Role==UnitRole.Preacher)>12)continue;
                var trainee=sim.Braves.Where(p=>p.IsAlive && p.Role==UnitRole.Brave && !p.HasAttackOrder && !p.InCombat && !sim.HasWorshipOrder(p) &&
                    (p.HutOrder==null || (p.Sheltered && p.Residence?.Occupants.Count>1)))
                    .OrderBy(p=>Dist(p.X,p.Z,hut.X,hut.Z)).FirstOrDefault();
                if(trainee!=null)sim.Orders.OrderTrain(trainee,hut);
            }
            var head=sim.FirestormHead;
            if (head==null || head.Depleted || sim.LivingBraveCount<(coastal ? 30 : 23)) return;
            int needed=head.RequiredWorshippers-sim.Braves.Count(head.HasOrder);
            foreach (var worshipper in workers.Where(p=>p.HutOrder==null && !p.HasDestination)
                         .OrderBy(p=>Dist(p.X,p.Z,head.X,head.Z)))
            {
                if (needed<=0) break;
                if (Route(worshipper,head.X-1,head.Z) && sim.Orders.OrderWorship(worshipper,WorshipSite.Firestorm)) needed--;
            }
        }
        sim.Orders.SetSpellCharging(2,false);
        var sh=sim.Shaman;
        log.WriteLine("Initial paths "+string.Join(" ",sim.Enemies.Where(p=>p.Role==UnitRole.Shaman).Select(p=>$"{p.Tribe}:{Route(sh,p.X,p.Z)}")));
        for(int t=0;t<limit && !sim.SkirmishEnded;t++)
        {
            sim.Tick();
            if(t%64==0)Village();
            if(t%24==0)
            {
                var foes=sim.Enemies.Where(e=>e.IsAlive && !e.IsInsideHut && !e.IsInvisible && !e.IsGhost).ToArray();
                var tribes=new[]{Tribe.Dakini,Tribe.Matak,Tribe.Chumara};
                if(!sim.Enemies.Any(e=>e.IsAlive && e.Tribe==campaignTribe))
                    campaignTribe=tribes.FirstOrDefault(tr=>sim.Enemies.Any(e=>e.IsAlive && e.Tribe==tr));
                warParty|=coastal ? sim.LivingBraveCount>=50 :
                    sim.Braves.Count(p=>p.IsAlive && p.Role!=UnitRole.Brave)>=(templesFirst ? 10 : 6);
                bool campaigning=warParty;
                if(t>1300)
                {
                    sim.Orders.SetSpellCharging(17,false);
                    sim.Orders.SetSpellCharging(2,true);
                    if (coastal)
                    {
                        sim.Orders.SetSpellCharging(3,t<3700 || sim.LivingEnemies<10);
                        sim.Orders.SetSpellCharging(14,t>2500);
                        sim.Orders.SetSpellCharging(8,t>2500 && sim.SpellShots(14)>0);
                    }
                    else
                    {
                        sim.Orders.SetSpellCharging(3,true);
                        if(!templesFirst && t>5000)sim.Orders.SetSpellCharging(8,true);
                        if(t>(templesFirst ? 3900 : 6800))sim.Orders.SetSpellCharging(13,true);
                    }
                }
                if (!coastal && t==6000)sim.Orders.SetSpellCharging(12,true);
                if(sh.IsAlive)
                {
                    var close=foes.OrderBy(e=>e.Tribe==campaignTribe?0:1).ThenBy(e=>Dist(sh.X,sh.Z,e.X,e.Z)).ToArray();
                    var leader=close.OrderBy(e=>e.Role==UnitRole.Shaman?0:e.Role==UnitRole.Preacher?1:e.Role==UnitRole.Firewarrior?2:3).FirstOrDefault(e=>sim.CheckLightningTarget(e.X,e.Z)==IslandSimulation.CastTarget.Available);
                    var blast=close.FirstOrDefault(e=>sim.CheckBlastTarget(e.X,e.Z)==IslandSimulation.CastTarget.Available);
                    var wild=sim.Wildmen.Where(w=>w.IsWild && sim.CheckConvertTarget(w.X,w.Z)==IslandSimulation.CastTarget.Available)
                        .OrderBy(w=>Dist(sh.X,sh.Z,w.X,w.Z)).FirstOrDefault();
                    var city=sim.DakiniBuildings.Where(b=>b.Owner==campaignTribe && !b.Destroyed && sim.CheckFireDisaster(8,b.X,b.Z)==IslandSimulation.CastTarget.Available)
                        .OrderByDescending(b=>sim.DakiniBuildings.Count(n=>n.Owner==campaignTribe&&!n.Destroyed&&Dist(b.X,b.Z,n.X,n.Z)<32)).FirstOrDefault();
                    bool siegeSpells=coastal && (sim.SpellShots(14)>0 || sim.SpellShots(8)>0);
                    var quake=coastal && sim.SpellShots(14)>0 ? sim.DakiniBuildings.Where(b=>b.Owner==campaignTribe &&
                        !b.Destroyed && sim.CheckGroundSpellTarget(14,b.X,b.Z)==IslandSimulation.CastTarget.Available)
                        .OrderByDescending(b=>sim.DakiniBuildings.Count(n=>n.Owner==campaignTribe && !n.Destroyed &&
                            Dist(n.X,n.Z,b.X,b.Z)<25)).FirstOrDefault() : null;
                    if(quake!=null && sim.Orders.CastSpell(14,quake.X,quake.Z))Used(14);
                    else if(city!=null && sim.Orders.CastSpell(8,city.X,city.Z))Used(8);
                    else if(sim.SpellShots(13)>0 && close.Length>0 && sim.Orders.CastSpell(13,sh.X,sh.Z))Used(13);
                    else if(leader!=null && sim.Orders.CastSpell(3,leader.X,leader.Z))Used(3);
                    else if(blast!=null && sim.Orders.CastSpell(2,blast.X,blast.Z))Used(2);
                    else if(wild!=null && sim.Orders.CastSpell(17,wild.X,wild.Z))Used(17);
                    else if((campaigning || siegeSpells) && (!sh.IsMoving || t%192==0))
                    {
                        var defended=close.Where(e=>e.Tribe==campaignTribe).ToArray();
                        var roofs=sim.DakiniBuildings.Where(b=>!b.Destroyed && b.Owner==campaignTribe)
                            .OrderBy(b=>Dist(sh.X,sh.Z,b.X,b.Z)).ToArray();
                        bool approached=false;
                        if (!siegeSpells || roofs.Length==0)
                            foreach(var target in defended)
                                if (ApproachForSpell(sh,target.X,target.Z)) { approached=true; break; }
                        if (!approached)
                            foreach (var roof in roofs)
                                if (ApproachForSpell(sh,roof.X,roof.Z)) { approached=true; break; }
                        if (!approached && sim.BridgePhase==SpellPhase.Idle)
                        {
                            if (roofs.Length!=0) BridgeToward(sh,roofs[0].X,roofs[0].Z);
                            else if (defended.Length!=0) BridgeToward(sh,defended[0].X,defended[0].Z);
                        }
                    }
                }
                if(campaigning)
                {
                    var reserve=sim.Braves.Where(p=>p.IsAlive && p.Role==UnitRole.Brave && !p.HasAttackOrder)
                        .OrderBy(p=>Dist(p.X,p.Z,31,30)).Take(coastal ? Math.Min(40,8+t/300) : 5).ToHashSet();
                    foreach(var fighter in sim.Braves.Where(p=>p.IsAlive && !p.IsInsideHut && p.HutOrder==null &&
                        !sim.HasWorshipOrder(p)).ToArray())
                    {
                        if(fighter.InCombat || (fighter.HasAttackOrder || fighter.IsMoving) && t%192!=0)continue;
                        if(fighter.Role==UnitRole.Brave && (t<6500 || reserve.Contains(fighter)))continue;
                        if(fighter.Role==UnitRole.Brave || fighter.Role==UnitRole.Spy || fighter.Role==UnitRole.Warrior)
                        {
                            var home=sim.DakiniBuildings.Where(b=>b.Owner==campaignTribe && !b.Destroyed)
                                .OrderBy(b=>Dist(fighter.X,fighter.Z,b.EntranceX,b.EntranceZ)).FirstOrDefault(b=>Route(fighter,b.EntranceX,b.EntranceZ));
                            if(home!=null && sim.Orders.OrderBuildingAttack(fighter,home))continue;
                        }
                        var target=foes.OrderBy(e=>e.Tribe==campaignTribe?0:1).ThenBy(e=>Dist(fighter.X,fighter.Z,e.X,e.Z)).FirstOrDefault(e=>Route(fighter,e.X,e.Z));
                        if(target!=null)
                        {
                            if(sim.Orders.OrderAttack(fighter,target))attacks++;
                        }
                        else
                        {
                            var fort=sim.DakiniBuildings.Where(b=>b.Owner!=Tribe.Blue && !b.Destroyed)
                                .OrderBy(b=>Dist(fighter.X,fighter.Z,b.X,b.Z)).FirstOrDefault(b=>Route(fighter,b.EntranceX,b.EntranceZ));
                            if(fort!=null)sim.Orders.OrderBuildingAttack(fighter,fort);
                        }
                    }
                }
            }
            advanced?.Invoke(sim);
            if(t%512==0)log.WriteLine($"t{t} blue {sim.LivingBraveCount} (roles {string.Join("/",sim.Braves.Where(p=>p.IsAlive).GroupBy(p=>p.Role).Select(g=>$"{g.Key}={g.Count()}"))}) shaman {sh.IsAlive} {sh.X:F0},{sh.Z:F0} moving={sh.IsMoving} combat={sh.InCombat} airborne={sh.IsAirborne} charge={sim.LightningCharges}/{sim.BlastCharges}/{sim.SpellShots(13)} red/yellow/green "+
                string.Join("/",new[]{Tribe.Dakini,Tribe.Chumara,Tribe.Matak}.Select(tr=>sim.Enemies.Count(p=>p.IsAlive&&p.Tribe==tr)))+$" casts {casts} assaults {attacks} defence {sim.RivalDefenceOrders} green {sim.GreenRaidOrders} yellow {sim.YellowRaidLandings}");
        }
        foreach (var unit in sim.Enemies.Where(p=>p.IsAlive).Take(75))
            log.WriteLine($"Survivor {unit.Tribe} {unit.Role} {unit.X:F1},{unit.Z:F1} inside={unit.IsInsideHut} life={unit.Life} reach={Route(sh,unit.X,unit.Z)} boat={unit.Boat!=null} residence={unit.Residence?.Model}");
        foreach (var tribe in new[]{Tribe.Dakini,Tribe.Matak,Tribe.Chumara})
            log.WriteLine($"Final {tribe}: "+string.Join(" ",sim.Enemies.Where(p=>p.Tribe==tribe && p.IsAlive)
                .GroupBy(p=>(p.Role,p.Sheltered)).Select(g=>$"{g.Key}:{g.Count()}"))+" walls "+
                string.Join("/",sim.DakiniBuildings.Where(b=>b.Owner==tribe && !b.Destroyed).GroupBy(b=>b.Model).Select(g=>$"{g.Key}:{g.Count()}")));
        log.WriteLine("Accepted spell orders by model "+string.Join(", ",spellUses.Select(p=>$"{p.Key}={p.Value}")));
        log.WriteLine($"AI orders: local defences={sim.RivalDefenceOrders}, Matak field orders={sim.GreenRaidOrders}, Chumara spy landings={sim.YellowRaidLandings}");
        log.WriteLine("Rival shots by tribe and model "+string.Join(", ",rivalCasts.OrderBy(v=>v.Key.owner).ThenBy(v=>v.Key.model)
            .Select(v=>$"{v.Key.owner}/{v.Key.model}={v.Value}")));
        log.WriteLine($"Outcome ended={sim.SkirmishEnded}, rivals={sim.LivingEnemies}, blue={sim.LivingBraveCount}, shaman={sh.IsAlive}, turn={sim.TickNumber}");
        if (!requireVictory) return;
        if (!sim.SkirmishEnded || sim.LivingEnemies!=0 || !sh.IsAlive && sim.LivingBraveCount==0)
            throw new InvalidOperationException("Blue did not win the stock four-tribe match within the turn limit.");
        if (sim.RivalDefenceOrders==0 || sim.GreenRaidOrders==0 || sim.YellowRaidLandings==0)
            throw new InvalidOperationException("The stock match did not exercise all three rival responses.");
    }
}
