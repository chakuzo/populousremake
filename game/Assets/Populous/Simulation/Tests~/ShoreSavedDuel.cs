using System;
using System.IO;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void ResumeDuel()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".shores");
        var layout=new ShoreMap(ShoreLayout.Straits,ShoreScale.Standard,6);
        double now=0;
        void Run(int frames,params ShoreRoom[] group)
        {
            for(int n=0;n<frames;n++)
            {
                now+=.09;
                foreach(var room in group)
                {
                    room.Pump(now);
                    if(room.NeedsWorld)room.Attach(World(room.Rules).sim);
                    room.Advance(.09);
                    Check(room.Stage!=ShoreStage.Failed,"duel "+room.Status);
                }
            }
        }
        try
        {
            string pass;
            ulong digest;
            int turn;
            {
                var a=new ShoreCable(true);
                var b=new ShoreCable();
                using var host=new ShoreRoom(a,"East");
                using var guest=new ShoreRoom(b,"West");
                b.Plug(a);
                Run(6,host,guest);
                Check(host.SetMap(layout),"set six-camp straits");
                Run(6,host,guest);
                Check(guest.Lobby.Map.Equals(layout),"map not propagated");
                guest.Ready(true);
                Run(4,host,guest);
                Check(host.Start(),"prepare duel");
                Run(200,host,guest);
                guest.TogglePause();
                Check(!guest.Paused && !host.Paused && !guest.SavingAllowed,"guest can change the host clock or save");
                // Both plans have reached the host, but no tick has run
                // since they arrived. The paused world still has no houses.
                foreach(var room in new[]{host,guest})
                {
                    var site=room.Rules.Map.Camp(room.Rules[room.Local].Start,-6,2);
                    Check(room.World.Orders.RequestPlan(1,site.x,site.z,0,room.World.MyPeople),
                        "new order just before pause");
                }
                guest.Pump(now);
                host.TogglePause();
                Run(6,host,guest);
                turn=host.Turn;
                digest=host.World.ShoreDigest();
                pass=guest.SeatTicket;
                Check(turn>120 && turn==guest.Turn && guest.Paused && !guest.CanPlay && !host.CanPlay,"duel pause");
                Check(host.World.Dwellings.Count==0,"pause must not step the world");
                host.SaveMatch(path,"Duel");
                host.TogglePause();
                Run(5,host,guest);
                Check(host.World.Dwellings.Count==2 && guest.World.Dwellings.Count==2,"live orders after unpausing");
            }
            using var solo=new ShoreRoom(null,"East");
            solo.LoadMatch(ShoreArchive.Read(path));
            Run(10,solo);
            Check(solo.Rules.Map.Equals(layout) && solo.Paused && solo.Turn==turn && solo.World.ShoreDigest()==digest,"resume all-human save solo");
            Check(solo.World.Dwellings.Count==0,"orders fired before resuming");
            using(var restart=solo.RestartSolo())
            {
                Run(10,restart);
                Check(!restart.Paused && restart.Rules.Humans==1 && restart.Rules[1].Player==ShorePlayer.Medium &&
                    restart.Rules[1].Start==solo.Rules[1].Start && restart.World.Dwellings.Count==0,"restart drops queued orders, keeps solo caretaker");
            }
            solo.TogglePause();
            Run(60,solo);
            Check(solo.World.Dwellings.Count==2,"orders accepted before pause disappeared on restore");
            Check(solo.World.StewardOf(Tribe.Dakini)==ShorePlayer.Medium && solo.Turn>turn,"solo caretaker");

            var hub=new ShoreCable(true);
            using var reopen=new ShoreRoom(hub,"East","again");
            reopen.LoadMatch(ShoreArchive.Read(path));
            Check(reopen.Start(),"launch with all other players absent");
            Run(10,reopen);
            Check(!reopen.CanRestartSolo,"no offline restart in a LAN room");
            Check(reopen.Rules.Map.Equals(layout) && reopen.Paused && reopen.Turn==turn && reopen.World.ShoreDigest()==digest,"paused duel restore");
            reopen.TogglePause();
            Run(60,reopen);
            Check(solo.World.ShoreDigest()==reopen.World.ShoreDigest(),"absent player on restored host");
            var wire=new ShoreCable();
            using var late=new ShoreRoom(wire,"West","again");
            late.PresentTicket(pass);
            // A real socket opens inside Pump. Give the synchronous cable
            // the new guest's current clock before it raises Opened.
            late.Pump(now);
            wire.Plug(hub);
            Run(40,reopen,late);

            Check(late.Local==1 && late.CanPlay && reopen.World.StewardOf(Tribe.Dakini)==ShorePlayer.Human,
                "late return after resume");
            reopen.TogglePause();
            Run(12,reopen,late);
            Check(late.Paused && late.Turn==reopen.Turn && late.World.ShoreDigest()==reopen.World.ShoreDigest(),
                "late rejoin state");
            Console.WriteLine($"Duel restored at {turn} without the guest, solo and LAN. Rejoined at {late.Turn}.");
        }
        finally {File.Delete(path);}
    }
}
