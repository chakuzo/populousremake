using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void SaveMatches()
    {
        string root=Path.Combine(Path.GetTempPath(),"shores-"+Guid.NewGuid().ToString("N"));
        string path=ShoreArchive.Location(root,1);
        double now=0;
        void Step(ShoreRoom room)
        {
            now+=.126;room.Pump(now);
            if(room.NeedsWorld)room.Attach(World(room.Rules).sim);
            room.Advance(.126);
            Check(room.Stage!=ShoreStage.Failed,"save test "+room.Status);
        }
        void Reach(ShoreRoom room,int turn)
        {
            int n=turn+20;
            while(room.Turn<turn && --n>0)Step(room);
            Check(n>0,"could not reach save checkpoint");
        }
        try
        {
            string old=Path.Combine(root,"Eight Shores");
            string current=Path.Combine(root,"Skirmish");
            Check(ShoreArchive.SaveFolder(root)==current && !Directory.Exists(root),"fresh save location");
            Directory.CreateDirectory(old);
            Check(ShoreArchive.SaveFolder(root)==old,"existing saves and tickets stay available");
            Directory.CreateDirectory(current);
            Check(ShoreArchive.SaveFolder(root)==current,"prefer the current folder when both exist");
            string ticket=Guid.NewGuid().ToString("N");
            Check(ShorePass.Remember(root,"127.0.0.1:27846","Player",ticket) &&
                ShorePass.Find(root,"127.0.0.1:27846","player")==ticket &&
                ShorePass.Find(root,"127.0.0.1:27847","Player")=="" &&
                ShorePass.Find(root,"127.0.0.1:27846","Other")=="","local return pass");
            Check(!ShorePass.Remember(root,"127.0.0.1:27846","Player","bad token"),"wrong pass shape");
            using var source=new ShoreRoom(null,"Captain");
            source.Lobby.OpeningOffset=7;
            source.Fill(ShorePlayer.Medium);
            source.SetSlot(2,ShorePlayer.Easy);
            source.SetSlot(3,ShorePlayer.Brutal);
            source.SetSpeed(2);
            source.Arrange(4);
            source.Pick(0,ShorePick.Clan,6);
            source.Pick(1,ShorePick.Camp,source.Lobby.Seats[3].Start);
            Check(source.Start(),"create save match");
            Reach(source,70);
            int openingTurn=source.Turn;
            ulong opening=source.World.ShoreDigest();
            var home=source.Rules.Map.Camp(0,-6,2);
            var near=source.Rules.Map.Camp(0,4,7);
            Check(source.World.Orders.RequestPlan(1,home.x,home.z,0,source.World.MyPeople.Take(4).ToArray()),"save construction");
            Check(source.World.Orders.CastSpell(17,near.x,near.z),"save spell");
            Reach(source,2524);
            ulong first=source.World.ShoreDigest();
            int turn=source.Turn;
            Check(turn%48!=0 && turn%96!=0,"partial interval");
            source.SaveMatch(path,"First • Trial");
            // A correctly sealed file from another version must fail before
            // replay, with a usable message and no write to the old game.
            string other=ShoreArchive.Location(root,2);
            byte[] foreign=File.ReadAllBytes(path);
            foreign[4]^=1;
            using(var seal=System.Security.Cryptography.SHA256.Create())
                seal.ComputeHash(foreign,0,foreign.Length-32).CopyTo(foreign,foreign.Length-32);
            File.WriteAllBytes(other,foreign);
            bool explained=false;
            try { ShoreArchive.Read(other); }
            catch(InvalidDataException e) { explained=e.Message.Contains("build that created it"); }
            Check(explained && File.ReadAllBytes(other).SequenceEqual(foreign),"different save version");

            Reach(source,3007);
            source.TogglePause();
            source.SaveMatch(path,"Second");
            var slot=ShoreArchive.Read(path,true);
            Check(slot.Turn==source.Turn && slot.Rules.OpeningOffset==7 && slot.Title=="Second" && !slot.Previous,"slot summary");
            using var restored=new ShoreRoom(null,"Someone else");
            restored.LoadMatch(ShoreArchive.Read(path));
            int n=0;
            while(restored.Stage==ShoreStage.Loading && n++<80)Step(restored);
            Check(restored.Paused && restored.World.ShoreDigest()==source.World.ShoreDigest() &&
                restored.Turn==source.Turn && restored.Lobby.Speed==2 && restored.Rules[0].Name=="Captain" &&
                restored.World.BannerFor(Tribe.Blue)==Tribe.Teal && restored.Rules[6].Clan==0 &&
                restored.Rules[1].Start==source.Rules[1].Start,
                "saved world and settings");
            Console.WriteLine($"Restored solo turn {restored.Turn} with eight tribes in {n} updates from {new FileInfo(path).Length} bytes.");
            byte[] beforeRestart=File.ReadAllBytes(path);
            using(var restart=restored.RestartSolo())
            {
                Check(restart.NeedsWorld && restart.Turn==0 && !restart.Paused && !restart.Lobby.Restoring &&
                    restart.Rules.OpeningOffset==7 && restart.Rules[0].Clan==6 && restart.Rules[2].Player==ShorePlayer.Easy &&
                    restart.Rules[3].Player==ShorePlayer.Brutal && restart.Lobby.Speed==2,"restart setup");
                Reach(restart,70);
                Check(restart.Turn==openingTurn && restart.World.ShoreDigest()==opening &&
                    beforeRestart.SequenceEqual(File.ReadAllBytes(path)),"restart creates identical opening and leaves save intact");
            }
            source.TogglePause();restored.TogglePause();
            for(int i=0;i<500;i++){Step(source);Step(restored);}
            Console.WriteLine($"After 500 updates source {source.Turn}+{source.Fraction}, restored {restored.Turn}+{restored.Fraction}.");
            Check(source.World.ShoreDigest()==restored.World.ShoreDigest(),"after resuming");
            File.WriteAllText(path,"Interrupted save");
            slot=ShoreArchive.Read(path);
            Check(slot.Turn==turn && slot.Title=="First • Trial" && slot.Previous,"fallback");
            using var recovered=new ShoreRoom(null,"Player");
            recovered.LoadMatch(slot);
            for(int i=0;i<40 && recovered.Stage==ShoreStage.Loading;i++)Step(recovered);
            Check(recovered.World.ShoreDigest()==first,"backup recovery");
            restored.SaveMatch(path,"Fresh");
            Check(ShoreArchive.Read(path+".bak",true).Turn==turn,"preserve usable backup");
            byte[] bytes=File.ReadAllBytes(path);
            bytes[^3]^=55;
            File.WriteAllBytes(path,bytes);
            Check(ShoreArchive.Read(path).Previous,"integrity check");
            File.WriteAllBytes(path+".bak",bytes);
            bool failed=false;
            try { ShoreArchive.Read(path); }catch(InvalidDataException){failed=true;}
            Check(failed,"reject corrupt copies");
            Console.WriteLine($"Continued through turn {restored.Turn}, recovered turn {turn} from backup and rejected double damage.");
        }
        finally
        {
            if(Directory.Exists(root))
            {
                foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))File.Delete(file);
                foreach(string name in new[]{"Seats","Skirmish","Eight Shores"})
                    if(Directory.Exists(Path.Combine(root,name)))Directory.Delete(Path.Combine(root,name));
                Directory.Delete(root);
            }
        }
    }
}
