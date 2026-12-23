using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class RivalVillageChecks
{
    internal static void Run(string level)
    {
        foreach(var tribe in new[]{Tribe.Dakini,Tribe.Matak,Tribe.Chumara}) Wave(level,tribe,9);
        Wave(level,Tribe.Dakini,8);
    }

    internal static void Muster(string level)
    {
        // Advance the ordinary simulation clock before installing the CP program,
        // so growth or school queues cannot modify these exact roster boundaries.
        Check(3,6,100001,false);
        Check(4,5,100001,false);
        Check(4,6,100000,false);
        Check(4,6,100001,true);
        void Check(int priests,int fire,int mana,bool expected)
        {
            var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
            var field=new Program.Field(128);
            for (int z=0;z<128;z++)
                for (int x=0;x<128;x++) field.SetHeight(x,z,200);
            var people=new List<(Tribe,UnitRole,int,int)>();
            void Add(UnitRole role,int count)
            {
                for (int i=0;i<count;i++) people.Add((Tribe.Dakini,role,33+i%3,124+i/3));
            }
            Add(UnitRole.Preacher,priests);
            Add(UnitRole.Firewarrior,fire);
            Add(UnitRole.Brave,6);
            Add(UnitRole.Shaman,1);
            var sim=IslandSimulation.CreateFourTribeMatch(field,31,30,new[]{(32f,31f)},people,4752);
            while (sim.TickNumber<1983) sim.Tick();
            sim.StartInfernoOpponents(plans);
            plans[0].Mana=200000;
            sim.AdvanceInfernoRaids();
            if (plans[0].AttackStage!=DakiniAttackStage.School) throw new InvalidOperationException("The strategic attack ran early.");
            plans[0].Mana=0;
            sim.Tick();
            plans[0].Mana=mana;
            sim.AdvanceInfernoRaids();
            if ((plans[0].AttackStage==DakiniAttackStage.Ambush)!=expected || expected &&
                (sim.DakiniRaid.Count(p=>p.Role==UnitRole.Preacher)!=3 || sim.DakiniRaid.Count(p=>p.Role==UnitRole.Firewarrior)!=4 ||
                 sim.DakiniRaid.Count(p=>p.Role==UnitRole.Brave)==0 || sim.DakiniRaid.Count(p=>p.Role==UnitRole.Shaman)!=1))
                throw new InvalidOperationException($"Unexpected first attack for {priests} Preachers, {fire} Firewarriors, {mana} mana.");
            Console.WriteLine($"Turn 1984, {priests} Preachers, {fire} Firewarriors, {mana} mana, party size {sim.DakiniRaid.Count}.");
        }
    }

    internal static void Ambush(string level)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        var red=plans[0];
        // The mature-roster control exercises both attacks together before another
        // tribe or the villagers can finish off the idle Blue target.
        while (sim.TickNumber<1900) sim.Tick();
        var addPerson=typeof(IslandSimulation).GetMethod("AddSettlementPerson",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        foreach (var (role,count) in new[]{(UnitRole.Warrior,7),(UnitRole.Firewarrior,4)})
            for (int i=0;i<count;i++)
                addPerson.Invoke(sim,new object[]{new SimUnit(role,33+i%3,124+i/3,128,Tribe.Dakini)});
        red.Mana=200000;
        red.AttackStage=DakiniAttackStage.Ambush;
        int stage=-1,cast=-1,attack=-1,marker=-1,cloaked=0,reached=-1;
        SimUnit[] detachment=Array.Empty<SimUnit>();
        while (sim.TickNumber<10500 && !sim.SkirmishEnded)
        {
            sim.Tick();
            if (red.AttackStage==DakiniAttackStage.Shrine && stage<0)
            {
                stage=sim.TickNumber;
                detachment=sim.DakiniMarkerParty.ToArray();
                Console.WriteLine($"Stage at {stage}, marker party: {string.Join(", ",detachment.Select(p=>p.Role))}.");
            }
            if (cast<0 && red.VeilCast>0) cast=red.VeilCast;
            if (cast>=0 && sim.TickNumber<cast+64)
                cloaked=Math.Max(cloaked,sim.Enemies.Count(p=>p.Tribe==Tribe.Dakini && p.IsInvisible && p.Role==UnitRole.Warrior));
            if (stage>0 && attack<0 && sim.Enemies.Any(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior && p.AttackTarget==sim.Shaman)) attack=sim.TickNumber;
            if (marker<0 && sim.DakiniMarkerAttacks!=0) marker=sim.TickNumber;
            if (marker>0 && reached<0 && detachment.Any(p=>sim.InsideScriptMarker((23,82),8,p.X,p.Z))) reached=sim.TickNumber;
            if(reached>0 && cast>0 && attack>0 && sim.TickNumber>attack+256) break;
        }
        Console.WriteLine($"Invisibility at {cast}, covered Warriors {cloaked}, ambush at {attack}, marker 14 order {marker}, area reached {reached}, hostile searches {sim.DakiniMarkerSearches}.");
        if (stage<0 || ((stage+64)&2047)!=0 || detachment.Length!=4 || detachment.Any(p=>p.Role!=UnitRole.Firewarrior && p.Role!=UnitRole.Brave) ||
            cast<=stage || cloaked!=5 || attack<=cast || marker<=stage || reached<marker)
            throw new InvalidOperationException($"The two simultaneous CP attacks did not complete: turn {sim.TickNumber}, " +
                $"Blue followers {sim.LivingBraveCount}, Shaman {sim.Shaman.IsAlive}, Red Shaman {sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Shaman).IsAlive}, " +
                $"veil due {red.VeilDue}, end {red.VeilEnd}, party {red.VeilParty.Count}.");
    }

    internal static void Sortie(string level,int isolatedRole,int seed,string traceFile=null)
    {
        var profiles=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out var field,profiles,seed);
        if (isolatedRole!=0 && isolatedRole!=2 && isolatedRole!=7)
            throw new ArgumentOutOfRangeException(nameof(isolatedRole));
        int firstLoss=-1,firstShamanDeath=-1,shamanReturn=-1,withdrawal=-1,veil=-1,ambush=-1;
        bool shamanAlive=true;
        int mustered=-1,area=-1,listening=0,sermonAfterReturn=-1;
        string composition="";
        var traced=new Dictionary<SimUnit,int>();
        using var trace=traceFile==null ? null : new StreamWriter(traceFile);
        trace?.WriteLine("turn,id,tribe,role,life,x,z,goalX,goalZ,moving,attackingBlueShaman,praying,invisible,raid");
        for (int t=1;t<=15000 && !sim.SkirmishEnded;t++)
        {
            if (t==4000 && isolatedRole!=0)
            {
                var away=isolatedRole==7 ? sim.Shaman : sim.Braves[0];
                away.X=20;away.Z=32;
            }
            sim.Tick();
            if (trace!=null && t>=3904 && (t&15)==0)
            {
                foreach (var person in sim.Braves.Prepend(sim.Shaman).Concat(sim.Enemies))
                {
                    if (person.Tribe!=Tribe.Blue && (person.Tribe!=Tribe.Dakini || person.Role==UnitRole.Brave)) continue;
                    if (!traced.TryGetValue(person,out int id)) traced[person]=id=traced.Count;
                    trace.WriteLine($"{t},{id},{person.Tribe},{person.Role},{person.Life},{person.X:F3},{person.Z:F3},"+
                        $"{person.GoalX},{person.GoalZ},{person.IsMoving},{person.AttackTarget==sim.Shaman},"+
                        $"{person.ListeningTo!=null},{person.IsInvisible},{sim.DakiniRaid.Contains(person)}");
                }
            }
            if (sim.DakiniRaid.Count!=0 && mustered<0)
            {
                mustered=t;
                composition=string.Join(", ",sim.DakiniRaid.GroupBy(p=>p.Role).Select(g=>$"{g.Count()} {g.Key}"));
                if (((t+64)&2047)!=0 || sim.DakiniRaid.Count>11)
                    throw new InvalidOperationException("Red skipped the authored order phase or overfilled its party.");
            }
            if (sim.DakiniRaidDepartures>0 && area<0) area=t;
            int seats=sim.Braves.Count(p=>p.IsAlive && p.ListeningTo?.Tribe==Tribe.Dakini);
            listening=Math.Max(listening,seats);
            if (seats>0 && sim.DakiniRaidWithdrawals>0) sermonAfterReturn=t;
            if (sim.LivingBraveCount<6 && firstLoss<0) firstLoss=t;
            if (shamanAlive && !sim.Shaman.IsAlive && firstShamanDeath<0) firstShamanDeath=t;
            if (!shamanAlive && sim.Shaman.IsAlive && shamanReturn<0) shamanReturn=t;
            if (sim.DakiniRaidWithdrawals>0 && withdrawal<0)
            {
                withdrawal=t;
                foreach (var survivor in sim.Braves.Prepend(sim.Shaman).Where(p=>p.IsAlive))
                {
                    var from=sim.DakiniRaid.FirstOrDefault(p=>p.Role==UnitRole.Warrior);
                    int sx=GridRoutes.Nearest(from?.X??30,128),sz=GridRoutes.Nearest(from?.Z??29,128);
                    int x=GridRoutes.Nearest(survivor.X,128),z=GridRoutes.Nearest(survivor.Z,128);
                    field.Buildings.Redirect(ref x,ref z);
                    field.Buildings.Redirect(ref sx,ref sz);
                    Console.WriteLine($"Withdrawal {t}: surviving {survivor.Role} at {survivor.X:F1},{survivor.Z:F1}, " +
                        $"sermon {survivor.ListeningTo!=null}, route {GridRoutes.Find(field,sx,sz,x,z)!=null}, " +
                        $"drowning {survivor.IsDrowning}.");
                }
            }
            if (profiles[0].VeilCast>0 && veil<0) veil=profiles[0].VeilCast;
            if (veil>0 && ambush<0 && sim.Enemies.Any(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior &&
                p.IsAlive && p.AttackTarget==sim.Shaman && !sim.DakiniRaid.Contains(p))) ambush=t;
            shamanAlive=sim.Shaman.IsAlive;
        }
        Console.WriteLine($"Muster {mustered} ({composition}), area attack {area}, shared searches {sim.DakiniAreaSearches}, maximum Blue sermon listeners {listening}, last sermon after withdrawal {sermonAfterReturn}.");
        Console.WriteLine($"Seed {seed}, displaced native role {isolatedRole}, first Blue loss {firstLoss}, Shaman death {firstShamanDeath}, " +
            $"return {shamanReturn}, Red withdrawal {withdrawal}, Invisibility {veil}, Shaman ambush {ambush}, outcome {sim.TickNumber}.");
        if (!sim.SkirmishEnded || sim.Shaman.IsAlive || sim.LivingBraveCount!=0 || firstLoss<0)
            throw new InvalidOperationException("The idle Blue tribe did not lose the full match.");
        if (isolatedRole!=0 && sim.DakiniAreaSearches==0)
            throw new InvalidOperationException("Red never issued a new area to search after engaging the Blue camp.");
        if (shamanReturn>=0 && (firstShamanDeath<0 || shamanReturn<=firstShamanDeath) ||
            ambush>=0 && (veil<0 || ambush<veil))
            throw new InvalidOperationException("The observed return or ambush preceded its initiating event.");
    }

    internal static void Patrols(string level)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out var world,plans);
        var crossings=new Dictionary<SimUnit,int>();
        var last=new Dictionary<SimUnit,(MarkerPatrol patrol,bool returning)>();
        var first=new int[4];
        var phase=new int[4];
        var active=new int[4];
        SimUnit defender=null,visitor=null;
        MarkerPatrol watched=null;
        int placed=-1,engaged=-1,resumed=-1;
        foreach (var p in plans)
        {
            var route=p.Patrols[1];
            int start=p.Owner==Tribe.Dakini ? 1 : p.Owner==Tribe.Matak ? 16 : 30;
            if (route.First!=start || route.Second!=start+1 || route.People[0]!=0 ||
                route.People[1]!=(p.Owner==Tribe.Chumara ? 1 : 4) || route.People[2]!=3 || route.People[3]!=2)
                throw new InvalidDataException("Unexpected native first marker patrol.");
        }
        for (int t=1;t<=10000 && (t<=7400 || sim.DakiniRaidDepartures==0);t++)
        {
            if (visitor!=null && t==placed+60 && visitor.IsAlive) sim.DamagePerson(visitor,visitor.Life);
            sim.Tick();
            if (defender!=null && engaged<0 && defender.AttackTarget==visitor) engaged=t;
            if (defender!=null && engaged>=0 && resumed<0 && t>engaged && defender.Patrol==watched &&
                !defender.HasAttackOrder && !defender.InCombat && defender.IsMoving)
            {
                var post=plans[0].Marker(defender.PatrolReturning ? watched.Second : watched.First);
                world.Buildings.Redirect(ref post.x,ref post.z);
                if (defender.KeepsDestination(post.x,post.z)) resumed=t;
            }
            foreach (var p in plans)
            {
                int owner=(int)p.Owner;
                if (p.PatrolPhase==phase[owner]) continue;
                if ((t&255)!=129-owner) throw new InvalidOperationException("Marker patrol reassigned off the tribe's original schedule.");
                phase[owner]=p.PatrolPhase;
                if (first[owner]==0) first[owner]=t;
            }
            if ((t&7)!=0) continue;
            foreach (var person in sim.Enemies)
            {
                var route=person.Patrol;
                if (route==null || !person.IsAlive) continue;
                var current=(route,person.PatrolReturning);
                if (defender==null && person.Tribe==Tribe.Dakini && person.Role==UnitRole.Warrior && !person.HasAttackOrder &&
                    !person.InCombat && !person.IsAirborne && person.IsMoving && route.First==1 &&
                    sim.InsideScriptMarker((39,110),2,person.X,person.Z))
                {
                    defender=person;watched=route;placed=t;
                    visitor=sim.AddSettlementBrave(Tribe.Blue,person.X+.7f,person.Z+.2f);
                    visitor.SetLife(12000);
                }
                if (last.TryGetValue(person,out var prior) && prior.patrol==route && prior.returning!=current.PatrolReturning)
                {
                    crossings.TryGetValue(person,out int trips);
                    crossings[person]=trips+1;
                    active[(int)person.Tribe]=Math.Max(active[(int)person.Tribe],trips+1);
                }
                last[person]=current;
            }
        }
        foreach (var profile in plans)
        {
            int i=(int)profile.Owner;
            Console.WriteLine($"{profile.Owner} first patrol decision at {first[i]}, longest observed patrol {active[i]} endpoint changes.");
            if(first[i]==0 || active[i]<3) throw new InvalidOperationException($"No repeated {profile.Owner} patrol on Inferno.");
        }
        Console.WriteLine($"Red patrol encountered a Blue visitor at {placed}, acquired it on {engaged}, and resumed its route on {resumed}.");
        if (engaged<placed || resumed<=engaged) throw new InvalidOperationException("A red patrol failed to intercept and resume.");
        if (sim.DakiniRaidDepartures==0) throw new InvalidOperationException("The muster failed to recall patrol members.");
    }

    internal static void Alarm(string level)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        foreach (var plan in plans)
        {
            var marker=plan.Marker(plan.AlarmMarker);
            if (plan.AlarmRadius!=12 || !plan.AlarmSpells.SequenceEqual(new[]{3,2,2}) ||
                plan.OpeningShamanMayLeave!=(plan.Owner==Tribe.Dakini))
                throw new InvalidDataException("Unexpected authored home-marker attack order.");
            foreach (int dx in new[]{-6145,-6144,0,6655,6656})
            foreach (int dz in new[]{-6145,-6144,0,6655,6656})
            {
                float x=marker.x-.5f+dx/512f,z=marker.z-.5f+dz/512f;
                bool expected=dx>=-6144 && dz>=-6144 && dx<6656 && dz<6656;
                if (sim.InsideScriptMarker(marker,12,x,z)!=expected)
                    throw new InvalidOperationException($"Incorrect wrapped {plan.Owner} alarm boundary at {dx},{dz}.");
            }
        }
        RaidControl(level,3710,9,7,106427);
        RaidControl(level,126,10);
        RaidControl(level,3710,8);
        RaidControl(level,3710,9);
    }

    internal static void GhostAlarm(string level)
    {
        foreach (int real in new[] {2,3})
        {
            var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
            var sim=InfernoChecks.LoadMatch(level,out _,plans);
            var red=plans.First(p=>p.Owner==Tribe.Dakini);
            while (sim.TickNumber<3648) sim.Tick();
            int before=sim.LivingBraveCount;
            sim.GrantHeadShot(9);
            if (!sim.Orders.CastSpell(9,sim.Shaman.X+4,sim.Shaman.Z))
                throw new InvalidOperationException("Ghost Army fixture could not cast the spell.");
            while (sim.TickNumber<3711) sim.Tick();
            var copies=sim.Braves.Where(p=>p.IsAlive && p.IsGhost).ToArray();
            if (copies.Length!=6 || sim.LivingBraveCount!=before)
                throw new InvalidOperationException("Ghost Army failed to create six living decoys.");
            var (x,z)=red.Marker(red.AlarmMarker);
            foreach (var copy in copies) { copy.X=x+12; copy.Z=z; copy.Stop(); }
            for (int i=0;i<real;i++)
            {
                var p=sim.AddSettlementBrave(Tribe.Blue,x+12,z);
                if(i==0)p.IsInvisible=true;
            }
            sim.Tick();
            bool march=red.AlarmMarchTurn>=0;
            if (march!=(real==3) || sim.LivingBraveCount!=before+real)
                throw new InvalidOperationException("Ghost Army alarm confused people in the marker with living population.");
            Console.WriteLine($"Turn {sim.TickNumber}, {real} real people including one invisible Brave, six Ghost Army copies. Dakini alarm {march}.");
        }
    }

    private static void RaidControl(string level,int at,int count,int offset=12,int treasury=0)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var red=plans.First(p=>p.Owner==Tribe.Dakini);
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        while (sim.TickNumber<at) sim.Tick();
        if (treasury>0) red.Mana=treasury;
        var (x,z)=red.Marker(red.AlarmMarker);
        var leader=sim.Enemies.First(p=>p.Role==UnitRole.Shaman && p.Tribe==Tribe.Dakini);
        var wave=new List<SimUnit>();
        bool small=at<1000;
        int edge=small ? x : x+offset;
        for (int i=0;i<count;i++) wave.Add(sim.AddSettlementBrave(Tribe.Blue,edge,z));
        int firstOrder=-1,nearestTurn=-1,guards=0,firstSpell=-1,shots=0;
        float nearest=float.MaxValue;
        sim.LightningStarted+=strike=>{if(strike.Owner==Tribe.Dakini && firstSpell<0) firstSpell=sim.TickNumber;};
        // The returning party can pause for a second engagement on the
        // hillside. Allow one more defence cycle to retake the post.
        for (int age=1;age<=1500;age++)
        {
            if (age==261)
                foreach (var p in wave) if(p.IsAlive) sim.DamagePerson(p,p.Life);
            if (age<=260)
                for(int i=0;i<wave.Count;i++)
                {
                    var person=wave[i];
                    if (!person.IsAlive || person.Tribe!=Tribe.Blue) wave[i]=person=sim.AddSettlementBrave(Tribe.Blue,edge,z);
                    person.X=edge;person.Z=z;person.SetLife(10000);
                }
            sim.Tick();
            if (age>750 && (count!=9 || red.HomeGuards.Count==0 &&
                sim.InsideScriptMarker(red.SpellDefence.Value,3,leader.X,leader.Z))) break;
            guards=Math.Max(guards,red.HomeGuards.Count);
            shots=Math.Max(shots,red.AlarmShots);
            if (red.AlarmMarchTurn>=0 && firstOrder<0) firstOrder=sim.TickNumber;
            float dx=GridRoutes.Delta(leader.X,x,128),dz=GridRoutes.Delta(leader.Z,z,128),d=dx*dx+dz*dz;
            if (d<nearest) { nearest=d;nearestTurn=sim.TickNumber; }
            if (small && age==5)
            {
                int rallied=sim.Enemies.Count(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Brave && p.HutOrder==null && p.HasDestination);
                if (rallied<6) throw new InvalidOperationException($"Small red tribe recalled {rallied}/6 Braves.");
            }
        }
        Console.WriteLine($"Red base alarm: {count} Blue at ({edge},{z}) on {at}. March {firstOrder}, guards {guards}, nearest {Math.Sqrt(nearest):F2} cells on {nearestTurn}, first Lightning {firstSpell}, scripted shots {shots}, finish ({leader.X:F1},{leader.Z:F1}).");
        if (small) return;
        if (treasury>0 && (firstSpell<0 || shots==0))
            throw new InvalidOperationException("A funded Red Shaman never cast Lightning on the invading party.");
        if (count==8 && (firstOrder>=0 || guards>0 || nearest<100) ||
            count==9 && (firstOrder!=3712 || guards==0 || nearest>=16 || red.HomeGuards.Count!=0 ||
                !sim.InsideScriptMarker(red.SpellDefence.Value,3,leader.X,leader.Z)))
            throw new InvalidOperationException("Red failed to distinguish the alarm, make the sortie, and return to defence.");
    }

    private static void Wave(string level,Tribe tribe,int count)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var plan=plans.Single(p=>p.Owner==tribe);
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        while(sim.TickNumber<4660) sim.Tick();
        // Start the wave before the next 256-turn village decision, once the
        // tribe has trained a Preacher to supply its guard headcount.
        while(!sim.Enemies.Any(p=>p.Tribe==tribe && p.Role==UnitRole.Preacher && p.IsAlive) && sim.TickNumber<7100)
            sim.Tick();
        while((sim.TickNumber&255)!=52) sim.Tick();
        int start=sim.TickNumber;
        if(sim.RivalPreachingOrders==0) throw new InvalidOperationException("Rivals never posted a Preacher.");
        var preacherOrders=new List<string>();
        foreach(var p in sim.Enemies.Where(p=>p.Role==UnitRole.Preacher && p.HasPreachOrder))
            preacherOrders.Add($"{p.Tribe}@{p.SermonX},{p.SermonZ}");
        Console.WriteLine($"Sermon posts turn {sim.TickNumber}: {string.Join(" ",preacherOrders)}");

        var (x,z)=plan.Marker(plan.AlarmMarker);
        var subjects=new List<SimUnit>();
        for(int i=0;i<count;i++) subjects.Add(sim.AddSettlementBrave(Tribe.Blue,x+i%3*2-2,z+i/3*2-2));
        int first=-1;
        while(sim.TickNumber<start+160)
        {
            // The native comparison holds or replaces ordinary invaders at the marker.
            for(int i=0;i<count;i++)
            {
                var p=subjects[i];
                if(!p.IsAlive) subjects[i]=p=sim.AddSettlementBrave(Tribe.Blue,x,z);
                p.X=x+i%3*2-2; p.Z=z+i/3*2-2; p.SetLife(12000);
            }
            sim.Tick();
            if(plan.HomeGuards.Count>0 && first<0)first=sim.TickNumber;
        }
        var kinds=plan.HomeGuards.Select(p=>p.Role).ToArray();
        if(count==9 && first<0 || count==8 && first>=0)
            throw new InvalidOperationException($"{tribe} alarm had {plan.HomeGuards.Count} guards for {count} intruders.");
        foreach(var p in subjects) { sim.OrderStop(p); p.X=31; p.Z=29; }
        while(sim.TickNumber<start+364) sim.Tick();
        Console.WriteLine($"{tribe} vs {count}: first guard turn {first}; roles {string.Join("/",kinds)}; remaining {plan.HomeGuards.Count}");
        if(plan.HomeGuards.Count!=0) throw new InvalidOperationException("Escorts remained after the alarm cleared.");
    }
}
