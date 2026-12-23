using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Training()
    {
        // Cast from a fresh match so one spell's terrain or side effects
        // cannot hide an unusable slot in the rest of the book.
        foreach(int id in Enumerable.Range(2,20))
        {
            using var trial=ShoreRoom.TrainingMatch("Player");
            var (island,land)=World(trial.Rules);
            int notices=0;
            island.Report+=report=>
            {
                if(report.Kind==IslandEvent.Spell && report.Owner==Tribe.Blue)
                {
                    Check(report.Spell==id,"incorrect spell report "+id);
                    notices++;
                }
            };
            trial.Attach(island);
            trial.Advance(.125);
            var target=ShoreMap.Classic.Camp(0,0,Math.Min(5,(int)island.PlayerSpellRange(id)));
            int before=island.SpellShots(id);
            Check(trial.CanPlay && island.Orders.CastSpell(id,target.x,target.z),"training command "+id);
            for(int i=0;i<92 && island.SpellShots(id)==before;i++)trial.Advance(.125);
            Check(notices==(id is 2 or 17 ? 0 : 1),"global event count for spell "+id);
            Check(island.SpellShots(id)==before-1,"training cast did not land "+id);
            if(ShoreRules.ShrineOnly(id))
                Check(!island.IsChargingSpell(id) && island.HeadShots(id)==0 && island.Claimed(Tribe.Blue,id),
                    "gift did not remain spent "+id);
        }
        using var room=ShoreRoom.TrainingMatch("Player");
        double now=0;
        void Step(ShoreRoom game)
        {
            now+=.125;game.Pump(now);
            if(game.NeedsWorld)game.Attach(World(game.Rules).sim);
            game.Advance(.125);
            Check(game.Stage!=ShoreStage.Failed,"training room "+game.Status);
        }
        void Reach(int turn)
        {
            for(int i=0;i<=turn+16 && room.Turn<turn;i++)Step(room);
            Check(room.Turn>=turn,"training stalled at "+room.Turn);
        }
        Step(room);
        var sim=room.World;
        Check(room.Rules.Training && room.Rules.Humans==1 && room.Rules.ActiveCount==8,"training roster");
        for(int seat=0;seat<8;seat++)
        {
            var tribe=(Tribe)seat;
            var sites=sim.Dwellings.Where(d=>d.Tribe==tribe).ToArray();
            Check(sites.Length==8 && sites.Count(d=>d.IsHouse)==3 &&
                sites.All(d=>d.Complete && d.Walls?.Raised==true && d.Walls.Durability==d.Walls.MaxDurability) &&
                sites.Count(d=>d.TrainingRole!=null)==4 && sites.Any(d=>d.Model==4),"training buildings "+seat);
            Check(sim.TribePopulation(tribe)==17,"training party "+seat);
        }
        Check(sim.MyPeople.Select(p=>p.Role).Distinct().Count()==5,"all specialists present");
        for(int id=2;id<=21;id++)
        {
            int expected=ShoreRules.BonusOnly(id)?1:sim.SpellCapacity(id);
            Check(expected>0 && sim.SpellShots(id)==expected,"training spell quota "+id);
            if(ShoreRules.ShrineOnly(id))Check(sim.Claimed(Tribe.Blue,id) && !sim.SetSpellCharging(id,true) &&
                sim.Shrine(id).Removed && sim.HeadShots(id)==1,"claimed totem "+id);
        }
        Console.WriteLine("Training opened with eight camps, 64 roofs, 136 people and all 20 spells.");
        Reach(15);
        var camp=ShoreMap.Classic.Camp(0);
        void Cast(int model,int wait,int dx=0,int dz=0)
        {
            Check(sim.Orders.CastSpell(model,camp.x+dx,camp.z+dz),"training cast "+model);
            Reach(room.Turn+wait);
            Check(sim.SpellShots(model)==0 && sim.HeadShots(model)==0,"spend single cast "+model);
        }
        Cast(20,90,1,1);
        Cast(21,90,2,1);
        Cast(18,195);
        Check(sim.ArmageddonActive && sim.Dwellings.Count==0,"arena preparations");
        Check(sim.ArenaRanks.Shamans.Length==8 && sim.ArenaRanks.Shamans.All(p=>p!=null) &&
            sim.ArenaRanks.Followers.All(r=>r.Count>=22) && sim.MyLivingCount>=22,"arena roster");
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".shores");
        try
        {
            room.SaveMatch(path,"Practice");
            using var saved=new ShoreRoom(null,"Player");
            saved.LoadMatch(ShoreArchive.Read(path));
            for(int n=0;n<40 && saved.Stage==ShoreStage.Loading;n++)Step(saved);
            Check(saved.World.ShoreDigest()==sim.ShoreDigest() && saved.Paused && saved.Rules.Training &&
                saved.World.ArmageddonActive,"training save");
            using var restart=saved.RestartSolo();
            Step(restart);
            Check(restart.Rules.Training && restart.World.Dwellings.Count>0 && !restart.World.ArmageddonActive &&
                restart.World.SpellShots(18)>0,"restart training restores charges and camps");
            Console.WriteLine($"Resumed Armageddon at {saved.Turn}, {sim.ShoreDigest():X16}.");
        }
        finally { File.Delete(path); }
        Reach(sim.ArenaRanks.BattleTurn-2);
        var centre=sim.ArenaCenter;
        Check(sim.ArenaRanks.Shamans.All(p=>Math.Abs(p.X-centre.x)<8 && Math.Abs(p.Z-centre.z)<8),"all leaders arrived");
        for(int n=0;n<12000 && !sim.SkirmishEnded;n++)Step(room);
        Check(sim.SkirmishEnded && sim.ArenaFinished,"eight-way arena verdict "+room.Turn);
        Console.WriteLine($"Arena resolved at turn {room.Turn}, winning side {sim.WinningSide}.");
        room.Rematch();
        Check(!room.Lobby.Training && room.Start() && !room.Rules.Training,"return to regular lobby");
    }
}
