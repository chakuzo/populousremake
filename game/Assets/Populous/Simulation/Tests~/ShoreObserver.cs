using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void LiveOrders()
    {
        var seats=Roster(8,1,ShorePlayer.Brutal);
        seats[1]=seats[1].With(player:ShorePlayer.Easy);
        seats[3]=seats[3].With(player:ShorePlayer.Hard);
        seats[5]=seats[5].With(player:ShorePlayer.Medium);
        var rules=new ShoreRules(seats,94165);
        var (watched,_)=World(rules);
        var (reference,_)=World(rules);
        watched.SetViewer(Tribe.Ivory);
        foreach(var world in new[]{watched,reference})
            Check(world.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"AI observer handoff");
        var row=new ShoreActivity();
        int builds=0,trainees=0,charging=0,moving=0;
        for(int t=0;t<2400;t++)
        {
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                var tribe=(Tribe)i;
                row.Read(watched,tribe);
                Check(watched.Viewer==Tribe.Ivory && watched.Commander==Tribe.Ivory,"report changed local control");
                Check(row.People==reference.TribePopulation(tribe) &&
                    row.Capacity==reference.HousingCapacity(tribe),"population read from another tribe");
                foreach(var site in row.Projects)
                {
                    Check(site.Tribe==tribe && !site.Complete && !site.Dismantling,"inactive building site");
                    builds++;
                }
                foreach(var site in row.Schools)
                {
                    Check(site.Tribe==tribe && site.Construction.Trainee!=null && site.TrainingCost>0,"inactive school");
                    trainees++;
                }
                using var inspect=watched.As(tribe);
                if(!watched.TribeDefeated(tribe))
                    Check(row.Charges.Count==watched.SpellChargeRate().slots,"incorrect number of charges");
                foreach(var (model,ready,fraction) in row.Charges)
                {
                    Check(watched.IsChargingSpell(model) && ready<watched.SpellCapacity(model) &&
                        ready==watched.SpellShots(model) && fraction>=0 && fraction<=1,"inactive spell");
                    charging++;
                }
                if(row.Shaman=="Moving")moving++;
            }
            watched.Tick();
            reference.Tick();
            Check(watched.ShoreDigest()==reference.ShoreDigest(),"Live page changed turn "+watched.TickNumber);
        }
        Check(builds>0 && trainees>0 && charging>0 && moving>0,"missing activity during the opening");
        Console.WriteLine("The Live page sampled eight camps for 2,400 turns without changing a checksum.");
    }

    private static void WatchMatch()
    {
        using var online=new ShoreRoom(new ShoreCable(true),"Host");
        Check(!online.SetSoloControl(ShorePlayer.Brutal),"LAN host cannot be automated by the solo toggle");
        using var room=new ShoreRoom(null,"Ada");
        Check(!room.Watching && !room.SetSoloControl(ShorePlayer.Open) &&
            !room.SetSoloControl((ShorePlayer)99),"solo defaults to player");
        foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
            Check(room.SetSoloControl(level) && room.Lobby.SoloControl==level,"watch level "+level);
        room.SetSeed(94165);
        room.Fill(ShorePlayer.Hard);
        room.SetSlot(2,ShorePlayer.Easy);
        room.SetSlot(4,ShorePlayer.Medium);
        room.Arrange(2);
        room.Pick(0,ShorePick.Clan,5);
        Check(room.Lobby.Seats[0].Clan==5,"observer can still arrange camps");
        Check(room.Watching && room.Start() && !room.SetSoloControl(ShorePlayer.Human),"frozen observer");
        room.Attach(World(room.Rules).sim);
        var trial=World(room.Rules).sim;
        Check(trial.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"trial handoff");
        Check(!room.CanPlay && room.World.StewardOf(Tribe.Blue)==ShorePlayer.Brutal &&
            room.World.ShoreDigest()==trial.ShoreDigest(),"observer must match a trial from turn zero");

        void Step(ShoreRoom watch)
        {
            int ticks=watch.Advance(2d/ShoreLobby.NormalTurnsPerSecond);
            Check(ticks==2,"observer clock");
            for(int i=0;i<ticks;i++)trial.Tick();
            Check(trial.ShoreDigest()==watch.World.ShoreDigest(),"observer diverged at "+watch.Turn);
        }
        for(int i=0;i<465;i++)Step(room);
        var camp=room.Rules.Map.Camp(room.Rules[0].Start);
        Check(!room.World.Orders.CastSpell(2,camp.x,camp.z),"spectator cannot cast");
        room.Resign();
        Step(room);
        room.TogglePause();
        Check(room.Advance(.25)==0 && room.Paused,"spectator pause");

        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".shores");
        try
        {
            room.SaveMatch(path,"Study the opening");
            var archive=ShoreArchive.Read(path);
            Check(archive.Draft.Watching && archive.Draft.SoloControl==ShorePlayer.Brutal,"observer archive");
            bool rejected=false;
            try{online.LoadMatch(archive);}
            catch(InvalidOperationException){rejected=true;}
            Check(rejected && !online.Watching,"cannot start an observer archive on LAN");

            using var loaded=new ShoreRoom(null,"Ada");
            loaded.LoadMatch(archive);
            loaded.Attach(World(loaded.Rules).sim);
            for(int i=0;i<60 && loaded.Rebuilding;i++)loaded.Advance(0);
            Check(loaded.Paused && loaded.Watching && !loaded.CanPlay &&
                loaded.World.ShoreDigest()==trial.ShoreDigest(),"cold observer resume");
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                var a=room.Observations[i];
                var b=loaded.Observations[i];
                Check(a.Trained.SequenceEqual(b.Trained) && a.Paid.SequenceEqual(b.Paid) &&
                    a.FirstGraduate.SequenceEqual(b.FirstGraduate) && a.FirstCast.SequenceEqual(b.FirstCast) &&
                    a.Preached.SequenceEqual(b.Preached) && a.Wild==b.Wild && a.Ignitions==b.Ignitions &&
                    a.Inspected==b.Inspected && a.Challenged==b.Challenged,"lost a report during restore");
            }
            Check(loaded.Observations.Sum(r=>r.Wild)>0 && loaded.Observations.Sum(r=>r.Paid.Sum())>0,
                "the report must see real spell payments and recruits");
            loaded.TogglePause();
            for(int i=0;i<240;i++)Step(loaded);
            Check(loaded.Observations.Sum(r=>r.Trained.Sum())>0,"training outcomes missing");
            using var fresh=loaded.RestartSolo();
            fresh.Attach(World(fresh.Rules).sim);
            Check(fresh.Watching && fresh.World.StewardOf(Tribe.Blue)==ShorePlayer.Brutal &&
                fresh.Rules[0].Name=="Ada" && fresh.Rules[0].Clan==5 && fresh.Turn==0,"observer restart");
            fresh.Rematch();
            Check(fresh.SetSoloControl(ShorePlayer.Human) && !fresh.Watching && fresh.Start(),"switch back to player");
            fresh.Attach(World(fresh.Rules).sim);
            Check(fresh.CanPlay && fresh.Observations==null && fresh.World.StewardOf(Tribe.Blue)==ShorePlayer.Human,"human seat restored");
        }
        finally {File.Delete(path);}
        Console.WriteLine("Solo observer matched a full eight-seat trial through pause, save and restore.");
    }
}
