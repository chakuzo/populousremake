using System;
using System.Linq;
using PopulousRemake;

internal static class SummonChecks
{
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Summons: "+message);
    }
    private static Program.Field Flat()
    {
        var land=new Program.Field(64);
        for (int z=0;z<64;z++)
        for (int x=0;x<64;x++) land.SetHeight(x,z,256);
        return land;
    }
    private static void Advance(IslandSimulation sim,int turn)
    {
        while(sim.TickNumber<turn) sim.Tick();
    }

    private static void CheckGhostFights()
    {
        foreach (bool opposingGhost in new[]{false,true})
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Flat(),8,8,new[]{(50f,50f)},new[]{
                (Tribe.Dakini,UnitRole.Shaman,43,44),(Tribe.Dakini,UnitRole.Warrior,32,32)
            },4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            sim.GrantHeadShot(9);
            Check(sim.Orders.CastSpell(9,11,8),"paid cast for ghost duel");
            if (opposingGhost) Check(sim.CastSummon(9,Tribe.Dakini,43,44),"opposing Shaman copy");
            Advance(sim,60);
            var copy=sim.Braves.First(p=>p.IsGhost);
            var opponent=sim.Enemies.First(p=>opposingGhost ? p.IsGhost : p.Role==UnitRole.Warrior);
            opponent.Stop();opponent.X=25;opponent.Z=25;
            copy.Stop();copy.X=opponent.X-.375f;copy.Z=opponent.Z;
            Check(sim.OrderAttack(copy,opponent),"ghost attack order");
            bool moved=false;
            int life=opponent.Life;
            while (sim.TickNumber<150 && copy.IsAlive)
            {
                sim.Tick();
                moved|=opponent.GroundShoved || opponent.IsAirborne || copy.GroundShoved || copy.IsAirborne;
                Check(!opponent.IsAlive || opponent.Life==life,"ghost inflicted a combat wound");
            }
            Check(moved && !copy.IsAlive && !copy.IsDying && opponent.IsAlive!=opposingGhost,$"ghost duel at {sim.TickNumber}: paired copies {opposingGhost}, moved {moved}, life {copy.Life}/{opponent.Life}");
            Check(sim.LevelCount(Tribe.Blue,LevelStat.FightsWon)==0 && sim.LevelCount(Tribe.Dakini,LevelStat.FightsWon)==0 &&
                  sim.LevelCount(Tribe.Blue,LevelStat.FollowersLost)==0 && sim.LevelCount(Tribe.Dakini,LevelStat.ShamanDeaths)==0,
                  "dispersal counted as a tribal loss or win");
        }

        var group=IslandSimulation.CreateFourTribeMatch(Flat(),8,8,new[]{(50f,50f)},new[]{
            (Tribe.Dakini,UnitRole.Warrior,32,32),(Tribe.Matak,UnitRole.Warrior,42,32)
        },4752);
        group.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        group.GrantHeadShot(9);
        Check(group.Orders.CastSpell(9,11,8),"paid reinforcement");
        Advance(group,45);
        var decoy=group.Braves.First(p=>p.IsGhost);
        var target=group.Enemies[0];var rival=group.Enemies[1];
        rival.X=target.X-.375f;
        Check(group.OrderTribalAttack(rival,target),"real rival duel");
        while (group.TickNumber<100 && target.TribalFight?.Formed!=true) group.Tick();
        var fight=target.TribalFight;
        Check(fight?.Formed==true,"missing duel for arriving ghost");
        decoy.Stop();
        decoy.X=fight.Underdog.X+.9f;decoy.Z=fight.Underdog.Z+.9f;
        Check(group.OrderAttack(decoy,target),"decoy entering a real duel");
        group.Tick();
        Check(decoy.IsAlive && decoy.TribalFight==null,"distant ghost disappeared or joined early");
        int stop=group.TickNumber+35;
        while (group.TickNumber<stop && decoy.IsAlive)
        {
            target.Life=target.MaxLife;rival.Life=rival.MaxLife;
            group.Tick();
        }
        Check(!decoy.IsAlive && target.TribalFight==fight && rival.TribalFight==fight,
            "arriving ghost broke up the real duel or stayed in it");
    }

    internal static void CheckAngelHunt()
    {
        IslandSimulation Open()
        {
            var sim=IslandSimulation.CreateFourTribeMatch(Flat(),15,24,new[]{(14f,24f)},new[]{
                (Tribe.Dakini,UnitRole.Brave,20,24),(Tribe.Chumara,UnitRole.Shaman,46,48)
            },4752);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            sim.GrantHeadShot(13);
            return sim;
        }
        var game=Open();
        var journal=game.Orders.Journal=new InfernoJournal(4752,false,new string('B',64));
        Check(game.Orders.CastSpell(13,18,24),"hunting Angel paid rune");
        bool circled=false,dived=false;
        while (game.TickNumber<480 && game.Angels.FirstOrDefault()?.CapturedAt is not >=0)
        {
            game.Tick();
            var phase=game.Angels.FirstOrDefault()?.Hunt?.Current;
            circled|=phase==AngelHunt.Phase.Circle;
            dived|=phase==AngelHunt.Phase.Dive;
        }
        var angel=game.Angels.Single();
        Check(circled && dived && angel.CapturedAt>=0,"Angel must circle and dive before lifting a follower");
        var victim=angel.Target;
        int caught=angel.CapturedAt;
        float atPickup=angel.Altitude;
        Advance(game,caught+1);
        Check(angel.Altitude>atPickup && victim.AngelCarrier==angel,
            "first carrying step and victim attachment");
        Advance(game,caught+10);
        float offset=GridRoutes.Delta(angel.X,victim.X,64)*512;
        float forward=GridRoutes.Delta(angel.Z,victim.Z,64)*512;
        Check(offset*offset+forward*forward>440*440 && offset*offset+forward*forward<455*455,
            "held follower sits in front of the body");
        journal.SavedTurn=game.TickNumber;
        journal.SavedState=game.InfernoStateFingerprint();
        var replay=Open();
        journal.Restore(replay,System.Threading.CancellationToken.None);
        var restored=replay.Angels.Single();
        Check(restored.Target!=null && restored.Target.AngelCarrier==restored,"save during the lift detached the captive");
        Advance(game,caught+19);
        Check(angel.Altitude>=atPickup+750 && victim.IsAlive,"captive reaches the top alive");
        Advance(game,caught+22);
        Check(victim.AngelCarrier==null && victim.IsAirborne && victim.IsAlive && angel.Fire.FlameCount>0,
            "captive not expelled alive into fire");
        var start=(victim.X,victim.Z);
        Advance(game,caught+37);
        Advance(replay,caught+37);
        float dx=GridRoutes.Delta(start.X,victim.X,64),dz=GridRoutes.Delta(start.Z,victim.Z,64);
        Check(!victim.IsAlive && !victim.IsAirborne && angel.Kills==1 && dx*dx+dz*dz>9 &&
            game.InfernoStateFingerprint()==replay.InfernoStateFingerprint(),"fatal carry and restored recovery");
    }

    private static void CheckGhostReinforcements()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(),5,3,new[]{(8f,6f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,38,38)
        },4752);
        FollowerSpellCast cast=null;
        sim.SummonStarted+=s=>cast=s;
        SimUnit[] Reinforce()
        {
            int before=sim.Braves.Count;
            sim.GrantHeadShot(9);
            Check(sim.Orders.CastSpell(9,0,0),"cast on seam");
            Advance(sim,cast.PulseTurn);
            var born=sim.Braves.Skip(before).Where(p=>p.IsGhost && p.IsAlive).ToArray();
            Check(born.Length==6,"every empty-ground cast creates six new Braves");
            Advance(sim,sim.TickNumber+32);
            return born;
        }
        var first=Reinforce();
        var offsets=first.Select(p=>((int)Math.Round(GridRoutes.Delta(0,p.X,64)*512),
                                     (int)Math.Round(GridRoutes.Delta(0,p.Z,64)*512))).ToHashSet();
        Check(offsets.SetEquals(new[]{(0,140),(121,70),(121,-70),(0,-140),(-121,-71),(-122,69)}),
            "six new ghosts take the original standing positions");
        for (int i=1;i<10;i++) Reinforce();
        var old=sim.Braves.Where(p=>p.IsGhost && p.IsAlive).ToArray();
        Check(old.Length==60,"initial ghost roster");
        void Place(SimUnit p,float x,float z)
        {
            p.Stop(); p.X=GridRoutes.Wrap(x,64); p.Z=GridRoutes.Wrap(z,64);
        }
        foreach (var p in old) Place(p,0,0);
        var near=Reinforce();
        Check(old.All(p=>p.IsAlive),"existing ghosts in the target cell survive even at capacity");
        foreach (var p in near) Place(p,0,0);
        // At the next cast all twelve excess images are dispersed in one turn.
        // Negative positions wrap into the west and north edges of the world.
        for (int i=0;i<18;i++) Place(old[i],i<6 ? -4 : -3,i<6 ? 0 : -3);
        Reinforce();
        Check(old.Take(6).All(p=>p.IsAlive) && old.Skip(6).Take(12).All(p=>!p.IsAlive && !p.IsDying) &&
            near.All(p=>p.IsAlive) && sim.Braves.Count(p=>p.IsGhost && p.IsAlive)==60,
            "retire the most distant images by squared wrapped cell distance");
    }

    private static void CheckGhostWater()
    {
        var field=Flat();
        for (int z=8;z<=16;z++)
            for (int x=8;x<=16;x++) field.SetHeight(x,z,0);
        var sim=IslandSimulation.CreateFourTribeMatch(field,6,6,new[]{(5f,5f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,38,38)
        },4752);
        sim.GrantHeadShot(9);
        FollowerSpellCast cast=null;
        sim.SummonStarted+=s=>cast=s;
        Check(sim.Orders.CastSpell(9,11,10),"cast over water");
        Advance(sim,cast.PulseTurn);
        var copies=sim.Braves.Where(p=>p.IsGhost).ToArray();
        var positions=copies.Select(p=>(p.X,p.Z)).ToArray();
        Check(copies.Length==6 && copies.All(p=>p.IsAlive && !p.IsDrowning),"born before water entry");
        sim.Tick();
        Check(copies.All(p=>p.IsDrowning && p.SpiritDraw(sim.TickNumber)==416) &&
            copies.Select(p=>(p.X,p.Z)).SequenceEqual(positions),"one stationary water pose");
        sim.Tick();
        Check(copies.All(p=>!p.IsAlive && !p.IsDying && p.SoulStart<0),"images disperse without a soul");
    }

    internal static void Run()
    {
        CheckGhostReinforcements();
        CheckGhostWater();
        var sim=IslandSimulation.CreateFourTribeMatch(Flat(),16,16,new[]{(20f,16f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,45,40),(Tribe.Chumara,UnitRole.Warrior,45,41)
        },4752);
        sim.SetSpellCharging(2,false); sim.SetSpellCharging(17,false); sim.SetSpellCharging(9,true);
        Check(sim.CheckSummonTarget(9,20,16)==IslandSimulation.CastTarget.Blocked,"uncharged rune");
        sim.Tick();
        Check(sim.SpellShots(9)==1 && sim.CheckSummonTarget(9,30,16)==IslandSimulation.CastTarget.OutOfRange,
            "native cost or range");
        FollowerSpellCast ghost=null;
        sim.SummonStarted+=s=>ghost=s;
        int living=sim.LivingBraveCount;
        Check(sim.CastSummon(9,20,16) && !sim.CastSummon(9,20,16),"firing and reservation");
        Advance(sim,ghost.ImpactTurn-1);
        Check(sim.SpellShots(9)==1,"early expenditure");
        Advance(sim,ghost.PulseTurn-1);
        Check(sim.SpellShots(9)==0 && sim.Braves.All(p=>!p.IsGhost),"early copy");
        sim.Tick();
        var copies=sim.Braves.Where(p=>p.IsGhost).ToArray();
        Check(ghost.Model==9 && copies.Length==6 && copies.All(p=>p.Role==UnitRole.Brave) &&
              sim.LivingBraveCount==living && sim.OrderMove(copies[0],22,18),"empty donor, count and movement");
        int before=copies[0].Life;
        sim.DamagePerson(copies[0],1);
        Check(copies[0].Life==before-1,"one native damage point dispersed a healthy copy");
        sim.DamagePerson(copies[0],copies[0].Life);
        Check(!copies[0].IsAlive && copies[0].IsDying && sim.LivingBraveCount==living,"fatal injury timing or real population");
        sim.Tick();
        Check(!copies[0].IsDying,"fatal apparition stayed after the next turn");
        Advance(sim,6000);
        Check(copies.Skip(1).All(p=>p.IsAlive),"unhit apparitions vanished on a timer");

        // Firewarrior has higher GhostingValue than a Warrior or Spy. All three are allied donors.
        sim=IslandSimulation.CreateFourTribeMatch(Flat(),3,4,new[]{(50f,50f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,15,16),(Tribe.Dakini,UnitRole.Warrior,19,16),
            (Tribe.Dakini,UnitRole.Spy,20,16),(Tribe.Dakini,UnitRole.Firewarrior,19,17)
        },4752);
        sim.SummonStarted+=s=>ghost=s;
        Check(sim.CastSummon(9,Tribe.Dakini,19,16),"rival cast");
        Advance(sim,ghost.PulseTurn);
        Check(sim.Enemies.Count(p=>p.IsGhost && p.Role==UnitRole.Firewarrior)==3 &&
              sim.LivingEnemies==4,"donor priority or rival population");
        Check(sim.CastSummon(9,Tribe.Dakini,15,16),"Shaman donor");
        Advance(sim,ghost.PulseTurn);
        Check(sim.Enemies.Count(p=>p.IsGhost && p.Role==UnitRole.Shaman)==1,"Shaman donor count");

        sim=IslandSimulation.CreateFourTribeMatch(Flat(),22,17,new[]{(50f,50f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,17,15)},4752);
        FollowerSpellCast cast=null;
        sim.SummonStarted+=s=>cast=s;
        Check(sim.CastSummon(13,Tribe.Dakini,21,15),"Angel cast");
        Advance(sim,cast.PulseTurn-1);
        Check(sim.Angels.Count==0 && cast.PulseTurn==cast.ImpactTurn+11,"early summoned Angel");
        sim.Tick();
        var angel=sim.Angels.Single();
        Check(angel.Life==10000 && angel.Alive,"Angel birth");
        Advance(sim,angel.Born+18);
        Check(angel.Altitude>960 && angel.Fire.FlameCount>5 && sim.Shaman.IsAlive,"climb with fire");
        while(sim.TickNumber<angel.Born+125 && angel.CapturedAt<0)sim.Tick();
        int life=sim.Shaman.Life;
        Check(angel.Target==sim.Shaman && sim.Shaman.AngelCarrier==angel && sim.Shaman.AirDraw==488 &&
            !sim.OrderMove(sim.Shaman,30,30),"Shaman captured and command blocked");
        Advance(sim,angel.CapturedAt+19);
        Check(sim.Shaman.Life==life && sim.Shaman.AirHeight>660,"carry without premature damage");
        Advance(sim,angel.CapturedAt+39);
        Check(!sim.Shaman.IsAlive && sim.Shaman.AngelCarrier==null && angel.Kills==1,"drop and release");

        sim=IslandSimulation.CreateFourTribeMatch(Flat(),45,45,new[]{(50f,50f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,17,15)},4752);
        sim.SummonStarted+=s=>cast=s;
        Check(sim.CastSummon(13,Tribe.Dakini,21,15),"expiry setup");
        Advance(sim,cast.PulseTurn);
        angel=sim.Angels.Single();
        Advance(sim,angel.Born+2500);
        Check(!angel.Alive && sim.Angels.Count==1,"duration");
        Advance(sim,angel.DiedAt+25);
        Check(sim.Angels.Count==0,"end of exit motion");
        CheckAngelHunt();
        CheckGhostFights();
        Console.WriteLine("Ghost Army and Angel of Death passed donor priority, copy counts, fake population, expenditure, flight, capture, death and expiry.");
    }
}
