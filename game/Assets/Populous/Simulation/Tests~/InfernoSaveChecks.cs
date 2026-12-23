using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using PopulousRemake;

internal static class InfernoSaveChecks
{
    private static readonly string Revision=new string('A',64);
    private static void Check(bool value,string detail)
    {
        if(!value) throw new InvalidOperationException(detail);
    }
    private static void Save(IslandSimulation sim,string path)
    {
        var journal=sim.Orders.Journal;
        journal.SavedTurn=sim.TickNumber;
        journal.SavedState=sim.InfernoStateFingerprint();
        journal.Write(path);
    }

    private static void RejectedPreacherAttack()
    {
        var field = new Program.Field(32);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++) field.SetHeight(x, z, 600);
        var sim = IslandSimulation.CreateFourTribeMatch(field, 4, 4, new[] { (5f, 4f) },
            new[] { (Tribe.Dakini, UnitRole.Preacher, 16, 16), (Tribe.Dakini, UnitRole.Brave, 17, 16) }, 4752);
        var preacher = sim.ChangeFollowerTribe(sim.Enemies[0], Tribe.Blue);
        var target = sim.Enemies[1];
        sim.Orders.Journal = new InfernoJournal(4752, false, Revision);
        // A busy Preacher rejects a new sermon during the opening melee exchange.
        preacher.InCombat = preacher.DefendingMelee = true;
        Check(!sim.Orders.OrderAttack(preacher, target) && preacher.DefendingMelee && sim.Orders.Journal.CommandCount == 0,
            "Rejected attack changed a defending Preacher without a replayable order");
        preacher.InCombat = false;
        Check(sim.Orders.OrderAttack(preacher, target) && !preacher.DefendingMelee && sim.Orders.Journal.CommandCount == 1,
            "Available Preacher did not accept and record the same order");
    }

    private static void EmptyGuardRelease()
    {
        ulong RunOrders(bool release)
        {
            var land = new Program.Field(32);
            for (int z = 0; z < land.Size; z++)
            for (int x = 0; x < land.Size; x++) land.SetHeight(x, z, 600);
            var sim = IslandSimulation.CreateFourTribeMatch(land, 4, 4, new[] { (5f, 4f), (6f, 4f) },
                new[] { (Tribe.Dakini, UnitRole.Shaman, 22, 22) }, 4752);
            foreach (var guard in sim.Braves) sim.Orders.OrderGuardShaman(guard, sim.Shaman);
            foreach (var guard in sim.Braves) sim.Orders.OrderMove(guard, 12, 12);
            if (release) Check(sim.Orders.ReleaseShamanGuards(sim.Shaman) == 0, "Empty guard release");
            foreach (var guard in sim.Braves.Reverse()) sim.Orders.OrderGuardShaman(guard, sim.Shaman);
            for (int i = 0; i < 16; i++) sim.Tick();
            return sim.InfernoStateFingerprint();
        }
        Check(RunOrders(true) == RunOrders(false), "Refused release changed the order of a reassigned guard squad");
    }

    private static void CoastOrders()
    {
        IslandSimulation Match()
        {
            var land=new Program.Field(32);
            for(int z=0;z<32;z++)
            for(int x=0;x<32;x++)land.SetHeight(x,z,600);
            var sim=IslandSimulation.CreateFourTribeMatch(land,4,4,new[]{(12f,14f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,16,14)},4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            return sim;
        }
        var awake=Match();
        for(int t=0;t<6;t++)awake.Tick();
        Check(awake.Braves[0].AttackTarget==awake.Enemies[0],"idle Brave failed to defend the camp");
        var home=Match();
        var sentry=home.Braves[0];
        Check(home.Orders.OrderGroundMove(sentry,17,11) && home.Orders.HoldGround(sentry),"hold on a march");
        Check(!home.IsIdleBrave(sentry) && !sentry.HasDestination && sentry.HoldingGround,"held worker still recruits");
        for(int t=0;t<48;t++)home.Tick();
        Check(sentry.X==12 && sentry.Z==14 && !sentry.HasAttackOrder,"held sentry pursued a distant rival");
        Check(home.Orders.OrderStop(sentry) && !sentry.HoldingGround,"stop did not release a sentry");
        for(int t=0;t<6;t++)home.Tick();
        Check(sentry.AttackTarget==home.Enemies[0],"released sentry did not respond");
        Check(home.Orders.HoldGround(sentry) && home.Orders.OrderAttack(sentry,home.Enemies[0]) &&
              !sentry.HoldingGround,"explicit attack must release hold without recording");
        Check(home.Orders.HoldGround(sentry) && home.Orders.OrderGroundMove(sentry,9,14) &&
              !sentry.HoldingGround && sentry.HasDestination,"explicit walk must release hold");
    }

    internal static void Run(string map,string directory)
    {
        RejectedPreacherAttack();
        EmptyGuardRelease();
        CoastOrders();
        Directory.CreateDirectory(directory);
        var seed=4752;
        IslandSimulation New(bool bonus,bool full=false)
        {
            var game=InfernoChecks.LoadMatch(map,out _);
            game.StartingSpells(bonus,full);
            game.Orders.Journal=new InfernoJournal(seed,bonus,Revision,full);
            return game;
        }
        void ReopenAndFinish(string prefix,IslandSimulation live)
        {
            var final=live.Orders.Journal;
            var mid=InfernoJournal.Read(Path.Combine(directory,prefix+".popsave"));
            int midTurn=mid.SavedTurn;
            var replay=New(mid.Bonus,mid.FullSpellbook);
            mid.Restore(replay,CancellationToken.None);
            Check(mid.Seed==seed,"seed");
            var remainder=final.Entries.Skip(mid.CommandCount).ToArray();
            int index=0;
            while(true)
            {
                while(index<remainder.Length && remainder[index].Turn==replay.TickNumber)
                {
                    var action=remainder[index++];
                    replay.Orders.Replay(action);
                    mid.Add(action);
                }
                if(replay.TickNumber==live.TickNumber)break;
                replay.Tick();
            }
            Check(index==remainder.Length && replay.InfernoStateFingerprint()==live.InfernoStateFingerprint(),prefix+" continuation diverged");
            Check(replay.SkirmishEnded==live.SkirmishEnded && replay.LivingEnemies==live.LivingEnemies,prefix+" ending");
            Check(replay.MatchTime==live.MatchTime,prefix+" end time");
            string completed=Path.Combine(directory,prefix+"-resumed.popsave");
            Save(replay,completed);
            var terminal=InfernoJournal.Read(completed);
            var again=New(terminal.Bonus,terminal.FullSpellbook);
            terminal.Restore(again,CancellationToken.None);
            Console.WriteLine($"{prefix} restored turn {midTurn}, {index} later commands, ending {terminal.SavedTurn} digest {terminal.SavedState:X16} rivals {again.LivingEnemies} blue {again.LivingBraveCount} shaman {again.Shaman.IsAlive}");
        }
        var coast=New(false);
        for(int i=0;i<64;i++)coast.Tick();
        Check(coast.Orders.HoldGround(coast.Shaman) && coast.Orders.HoldGround(coast.Braves[0]),"holding two people");
        for(int i=0;i<24;i++)coast.Tick();
        Save(coast,Path.Combine(directory,"hold.popsave"));
        Check(coast.Orders.OrderStop(coast.Shaman) && coast.Orders.OrderGroundMove(coast.Braves[0],34,30),"releasing after hold");
        for(int i=0;i<40;i++)coast.Tick();
        ReopenAndFinish("hold",coast);
        var coastal=New(true,true);
        var village=CoastalVillage.Prepare(coastal,CancellationToken.None,null);
        var homes=coastal.Dwellings.Where(s=>s.Tribe==Tribe.Blue && s.Complete).ToArray();
        Check(coastal.TickNumber==CoastalVillage.Takeover && coastal.Shaman.IsAlive &&
              homes.Length==11 && homes.Count(s=>s.IsHouse)==3 &&
              new[]{4,5,6,7,8,13,15,17}.All(type=>homes.Any(s=>s.PlanModel==type)),
              "coastal opening does not have a working village");
        foreach(var role in new[]{UnitRole.Brave,UnitRole.Warrior,UnitRole.Preacher,UnitRole.Firewarrior,UnitRole.Spy})
            Check(coastal.Braves.Any(u=>u.Tribe==Tribe.Blue && u.IsAlive && u.Role==role),"missing coastal role "+role);
        Check(homes.Any(s=>s.Model==1) && homes.Any(s=>s.Model==2 && s.ResidentCount>=2),
            "village needs both small and occupied medium houses");
        Check(coastal.Braves.Take(coastal.ActiveBraveCount).Count(p=>p.Tribe==Tribe.Blue && p.IsAlive &&
            p.Role==UnitRole.Brave && !p.HasDestination && !p.Sheltered && p.HutOrder==null)>=2,
            "leave two idle Braves outside to start building");
        foreach(var role in new[]{UnitRole.Firewarrior,UnitRole.Warrior})
            Check(coastal.Braves.Count(u=>u.Tribe==Tribe.Blue && u.IsAlive && u.Role==role)>=2,
                "coastal opening must finish both "+role+" trainees");
        Check(coastal.Enemies.Where(p=>p.IsAlive).Select(p=>p.Tribe).Distinct().Count()==3,"coastal rivals");
        Check(village.Seed==seed && village.FullSpellbook && village.Selection.SequenceEqual(new[]{0}),"village camera and selection");
        Save(coastal,Path.Combine(directory,"village.popsave"));
        Check(CoastalVillage.IsOpening(village) &&
            CoastalVillage.IsOpening(InfernoJournal.Read(Path.Combine(directory,"village.popsave"))),"identify saved village");
        var coastalView=InfernoJournal.Read(Path.Combine(directory,"village.popsave"));
        Check(coastalView.MapPoints!=null && coastalView.MapPoints.Length==InfernoJournal.MapPointCount &&
            coastalView.MapPoints.SequenceEqual(village.MapPoints) && coastalView.MapPoints.All(p=>p.HasValue),
            "village camera points survive serialization");
        Check(!CoastalVillage.IsOpening(null) &&
            !CoastalVillage.IsOpening(new InfernoJournal(seed,true,village.DataRevision,true){SavedTurn=village.SavedTurn}),
            "standard match at the same time is not a village opening");
        Check(coastal.Orders.OrderMove(coastal.Shaman,29,33),"take control of coastal match");
        for(int i=0;i<96;i++)coastal.Tick();
        ReopenAndFinish("village",coastal);

        var practice=New(true,true);
        for(int model=2;model<=21;model++)
            Check(practice.SpellShots(model)==(model is 18 or 20 or 21 ? 1 : practice.SpellCapacity(model)),
                "full spellbook start "+model);
        for(int i=0;i<32;i++)practice.Tick();
        Check(practice.Orders.CastSpell(19,practice.Braves[0].X,practice.Braves[0].Z),"practice shield");
        for(int i=0;i<24;i++)practice.Tick();
        Check(practice.Orders.CastSpell(21,practice.Shaman.X+1,practice.Shaman.Z),"practice teleport");
        for(int i=0;i<28;i++)practice.Tick();
        Check(practice.SpellShots(19)==3 && practice.SpellShots(21)==0 && practice.HeadShots(20)==1,
            "full spellbook must spend limited casts");
        string fullPath=Path.Combine(directory,"full.popsave");
        Save(practice,fullPath);
        Check(InfernoJournal.Read(fullPath).FullSpellbook,"save the initial spellbook");
        Check(practice.Orders.SetSpellCharging(19,true),"practice shield can recharge");
        for(int i=0;i<121;i++)practice.Tick();
        ReopenAndFinish("full",practice);

        var recruiting=New(false);
        WildConversion first=null;
        recruiting.ConvertStarted+=spell=>first??=spell;
        recruiting.Tick();
        Check(recruiting.Orders.CastSpell(17,recruiting.Shaman.X+1,recruiting.Shaman.Z),"journalled conversion");
        while(recruiting.TickNumber<first.ImpactTurn)recruiting.Tick();
        Check(first.NextPulse>recruiting.TickNumber,"active conversion clock");
        var activePath=Path.Combine(directory,"recruiting.popsave");
        Save(recruiting,activePath);
        var digest=recruiting.InfernoStateFingerprint();
        first.NextPulse++;
        Check(recruiting.InfernoStateFingerprint()!=digest,"active pulse missing from save fingerprint");
        first.NextPulse--;
        for(int i=0;i<175;i++)recruiting.Tick();
        ReopenAndFinish("recruiting",recruiting);

        var marching=New(false);
        var soldier=marching.Braves[0];
        var stages=new[]{new FollowerCommand(FollowerAction.Walk,35,27),new FollowerCommand(FollowerAction.Walk,34,29),
            new FollowerCommand(FollowerAction.Walk,32,29)};
        Check(marching.Orders.IssueCommandList(soldier,stages.Take(1).ToArray()),"First waypoint on actual terrain");
        marching.Tick();
        Save(marching,Path.Combine(directory,"march.popsave"));
        Check(marching.Orders.IssueCommandList(soldier,stages.Skip(1).ToArray(),true),"Two later waypoints");
        for(int i=0;i<160;i++)marching.Tick();
        Check(soldier.CommandList==null,"Three walking orders did not complete");
        ReopenAndFinish("march",marching);

        var advancing=New(false);
        var scout=advancing.Braves[0];
        var attackMove=new FollowerCommand(FollowerAction.Advance,35,27);
        Check(advancing.Orders.IssueCommandList(scout,new[]{attackMove}),"Issue advancing order");
        for(int i=0;i<8;i++)advancing.Tick();
        Check(advancing.Orders.QueueAfterCurrent(scout,new FollowerCommand(FollowerAction.Advance,32,29)),"Extend advance");
        Save(advancing,Path.Combine(directory,"advance.popsave"));
        for(int i=0;i<145;i++)advancing.Tick();
        ReopenAndFinish("advance",advancing);
        var runes=New(false);
        var book=runes.Orders;
        int[] Charged() => Enumerable.Range(2,20).Where(runes.IsChargingSpell).ToArray();
        void Expect(params int[] ids) => Check(Charged().SequenceEqual(ids),"Unexpected charging list: "+string.Join(",",Charged()));
        Expect(2,17);
        book.SetSpellCharging(3,true);
        book.FocusSpellCharging(3); Expect(3);
        Save(runes,Path.Combine(directory,"runes.popsave"));
        runes.Tick();
        book.FocusSpellCharging(3); Expect(2,3,17);
        book.FocusSpellCharging(16); book.FocusSpellCharging(3); book.FocusSpellCharging(3); Expect(16);
        book.SetAllSpellCharging(false,false); Expect();
        book.FocusSpellCharging(3); Expect(3);
        book.FocusSpellCharging(3); Expect();
        book.SetAllSpellCharging(true,false);
        Expect(2,3,4,5,6,7,8,10,11,12,13,14,15,16,17,19);
        book.FocusSpellCharging(3);
        book.SetSpellCharging(16,true); book.SetSpellCharging(16,false); book.FocusSpellCharging(3); Expect(3);
        int count=book.Journal.CommandCount;
        Check(!book.FocusSpellCharging(18) && book.Journal.CommandCount==count,"one-off accepted a charge command");
        ReopenAndFinish("runes",runes);
        var bonusRunes=New(true);
        bonusRunes.Orders.SetAllSpellCharging(true,true);
        Check(bonusRunes.IsChargingSpell(9) && !bonusRunes.IsChargingSpell(18),"bonus chargeable runes");
        var passive=New(false);
        var passivePath=Path.Combine(directory,"passive.popsave");
        Save(passive,passivePath);
        for(int t=0;t<30000&&!passive.SkirmishEnded;t++)
        {
            passive.Tick();
            if(passive.TickNumber==1350)Save(passive,passivePath);
        }
        Check(passive.SkirmishEnded && passive.LivingEnemies>0 && passive.LivingBraveCount==0,"passive defeat");
        Check(InfernoJournal.Read(passivePath+".bak").SavedTurn==0,"prior slot after atomic replacement");
        ReopenAndFinish("passive",passive);
        using(var cancelled=new CancellationTokenSource())
        {
            cancelled.Cancel();
            bool stopped=false;
            try { InfernoJournal.Read(passivePath).Restore(New(false),cancelled.Token); }
            catch(OperationCanceledException) {stopped=true;}
            Check(stopped,"a cancelled load advanced the game");
        }
        var oldMatch=New(false);
        oldMatch.Tick();
        oldMatch.Orders.Journal.Add(new JournalOrder(1,InfernoOrder.Build,1,int.MaxValue));
        string incompatible=Path.Combine(directory,"missing-saved-site.popsave");
        Save(oldMatch,incompatible);
        var originalBytes=File.ReadAllBytes(incompatible);
        bool explained=false;
        try { InfernoJournal.Read(incompatible).Restore(New(false),CancellationToken.None); }
        catch(InvalidDataException e) { explained=e.Message.Contains("turn 1.") && e.Message.Contains("build that created it"); }
        Check(explained && File.ReadAllBytes(incompatible).SequenceEqual(originalBytes),
            "an unavailable old building must explain the failed turn and preserve the save");
        string corrupt=Path.Combine(directory,"damaged-test.popsave");
        void Reject(byte[] data)
        {
            File.WriteAllBytes(corrupt,data);
            try {InfernoJournal.Read(corrupt);}
            catch(InvalidDataException){return;}
            throw new InvalidOperationException("Damaged save accepted");
        }
        var bytes=File.ReadAllBytes(passivePath);
        Reject(bytes.Take(bytes.Length/2).ToArray());
        static byte[] WithChecksum(byte[] data)
        {
            using var sha=SHA256.Create();
            sha.ComputeHash(data,0,data.Length-32).CopyTo(data,data.Length-32);
            return data;
        }
        var wrongVersion=(byte[])bytes.Clone();wrongVersion[4]=0x7F;
        Reject(WithChecksum(wrongVersion));
        var v1=(byte[])File.ReadAllBytes(passivePath+".bak").Clone();
        Check(BitConverter.ToInt32(v1,4)==InfernoJournal.CurrentVersion,"new save rules");
        for(int prior=1;prior<InfernoJournal.CurrentVersion;prior++)
        {
            var unsupported=(byte[])v1.Clone();
            unsupported[4]=(byte)prior;
            Reject(WithChecksum(unsupported));
        }
        Check(InfernoJournal.Read(passivePath).SavedTurn==1350,"original intact");
        string recovery=Path.Combine(directory,"recovery.popsave");
        File.WriteAllBytes(recovery,bytes.Take(64).ToArray());
        File.Copy(passivePath+".bak",recovery+".bak",true);
        var recovered=InfernoJournal.Read(recovery+".bak");
        recovered.RecoveredPath=Path.GetFullPath(recovery);
        using(var writerLock=new FileStream(recovery+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
        {
            bool blocked=false;
            try { recovered.Write(recovery); } catch(IOException){blocked=true;}
            Check(blocked && File.ReadAllBytes(recovery).Length==64,"competing write changed the slot");
        }
        recovered.Write(recovery);
        Check(InfernoJournal.Read(recovery).SavedTurn==0 && InfernoJournal.Read(recovery+".bak").SavedTurn==0,"saving after recovery discarded a good backup");
        var bonus=New(true);
        bonus.Orders.Journal.Paused=true;
        bonus.Orders.TryOrderGroupMove(bonus.Braves.Take(3).ToArray(),31,32,out int walkers);
        Check(walkers>0,"group move");
        bonus.Orders.SetSpellCharging(3,true);
        for(int i=0;i<90;i++)bonus.Tick();
        Check(bonus.Orders.CastSpell(21,bonus.Shaman.X+1,bonus.Shaman.Z),"bonus teleport");
        Save(bonus,Path.Combine(directory,"bonus.popsave"));
        string bonusPath=Path.Combine(directory,"bonus.popsave");
        Check(InfernoJournal.Read(bonusPath).Paused && !InfernoJournal.Read(bonusPath).FullSpellbook,"bonus pause option");
        var named=InfernoJournal.Read(bonusPath);
        string namedPath=Path.Combine(directory,"Inferno-03.popsave");
        named.Title="Northern bay – 三";
        named.Write(namedPath);
        var summary=InfernoJournal.ReadSlotSummary(namedPath);
        Check(summary.name==named.Title && summary.turn==90 && InfernoJournal.Read(namedPath).Bonus,"named slot title or rules");
        named.ArenaCamera=(-90f,.821f,-.003f,.625f);
        string arenaPath=Path.Combine(directory,"arena-camera.popsave");
        named.Write(arenaPath);
        Check(InfernoJournal.Read(arenaPath).ArenaCamera==named.ArenaCamera && InfernoJournal.ReadSlotSummary(arenaPath)==summary,"arena camera and slot summary");
        Check(InfernoJournal.Read(bonusPath).ArenaCamera==null,"ordinary save without an arena camera");
        named.ArenaCamera=(90f,0f,0f,float.NaN);
        named.Write(arenaPath);
        Reject(File.ReadAllBytes(arenaPath));
        var wrongKind=File.ReadAllBytes(bonusPath);
        // Fixed-size header, zero selected slots, order count and first order's turn.
        const int firstKind=121;
        wrongKind[firstKind]=255;
        Reject(WithChecksum(wrongKind));
        var wrongLength=File.ReadAllBytes(bonusPath);
        wrongLength[firstKind+1]=255;wrongLength[firstKind+2]=255;
        Reject(WithChecksum(wrongLength));
        for(int i=0;i<100;i++)bonus.Tick();
        ReopenAndFinish("bonus",bonus);
        // One paid Blast can lead to either outcome. Keep the
        // nearest-target loss and exercise a winning set of orders as well.
        foreach (bool finishInjured in new[]{false,true})
        {
            string slot=finishInjured ? "arena" : "arena-loss";
            var arena=New(true);
            arena.Orders.SetSpellCharging(17,false);
            Check(arena.Orders.CastSpell(18,arena.Shaman.X,arena.Shaman.Z),"Armageddon");
            float Priority(SimUnit target)
            {
                if (finishInjured) return target.Life;
                float x=GridRoutes.Delta(target.X,arena.Shaman.X,128);
                float z=GridRoutes.Delta(target.Z,arena.Shaman.Z,128);
                return x*x+z*z;
            }
            int hits=0;
            while(arena.TickNumber<15000 && !arena.SkirmishEnded)
            {
                arena.Tick();
                if(arena.TickNumber==580)Save(arena,Path.Combine(directory,slot+".popsave"));
                if(hits!=0 || arena.TickNumber%24!=0 || !arena.Shaman.IsAlive)continue;
                var target=arena.Enemies.Where(e=>e.IsAlive && arena.CheckBlastTarget(e.X,e.Z)==IslandSimulation.CastTarget.Available)
                    .OrderBy(Priority).FirstOrDefault();
                if(target!=null && arena.Orders.CastSpell(2,target.X,target.Z))hits++;
            }
            Check(arena.SkirmishEnded && hits==1 && (arena.LivingEnemies==0)==finishInjured,slot+" result");
            ReopenAndFinish(slot,arena);
        }
        using var log=new StreamWriter(Path.Combine(directory,"active.txt")){AutoFlush=true};
        IslandSimulation player=null;
        InfernoMatchChecks.Play(map,16000,log,sim=>{player=sim;sim.Orders.Journal=new InfernoJournal(seed,false,Revision);},
            sim=>{if(sim.TickNumber==2400)Save(sim,Path.Combine(directory,"active.popsave"));},requireVictory:false);
        Check(player.Orders.Journal.CommandCount>0 && player.RivalDefenceOrders+player.GreenRaidOrders+player.YellowRaidLandings>0,"active player and computer orders");
        ReopenAndFinish("active",player);
    }
}
