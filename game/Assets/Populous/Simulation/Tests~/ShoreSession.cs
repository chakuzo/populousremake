using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    // Three player processes are represented by separate rooms and worlds.
    // Their clocks, input times and receive rates differ. No test messages
    // bypass the production packet encoders or go through a local listener.
    private static void MixedSession()
    {
        var hub=new ShoreCable(true);
        var link=new ShoreCable();
        var late=new ShoreCable();
        using var host=new ShoreRoom(hub,"Player");
        using var north=new ShoreRoom(link,"Player");
        using var south=new ShoreRoom(late,"Player");
        var party=new[]{host,north,south};
        int frames=0;
        double now=0,guestAt=0,slowAt=0;
        void Draw(bool sync=false)
        {
            double dt=(frames++%4) switch { 0=>.022,1=>.033,2=>.042,_=>.029 };
            now+=dt;
            host.Pump(now);
            host.Advance(dt);
            if(sync || frames%4!=0)
            {
                north.Pump(now);
                north.Advance(now-guestAt);guestAt=now;
            }
            if(sync || frames%3==0)
            {
                south.Pump(now);
                south.Advance(now-slowAt);slowAt=now;
            }
            foreach(var room in party)
                Check(room.Stage!=ShoreStage.Failed,"mixed session seat "+room.Local+" "+room.Status);
        }
        void Until(int turn)
        {
            int limit=frames+100000;
            while(host.Turn<turn && frames<limit && host.Stage!=ShoreStage.Complete)Draw();
            Check(frames<limit,"stuck mixed session");
        }
        void Verify()
        {
            for(int i=0;i<13;i++)Draw(true);
            ulong digest=host.World.ShoreDigest();
            foreach(var room in party)
                Check(room.Turn==host.Turn && room.World.ShoreDigest()==digest,"mixed world diverged "+room.Local);
        }

        link.Plug(hub);
        late.Plug(hub);
        for(int i=0;i<4;i++)Draw(true);
        host.Fill(ShorePlayer.Brutal);
        host.SetSlot(5,ShorePlayer.Hard);
        host.SetSlot(3,ShorePlayer.Easy);
        host.SetSlot(4,ShorePlayer.Medium);
        // This session covers simultaneous overland journeys to both totems.
        host.SetMap(new ShoreMap(ShoreLayout.Crown,ShoreScale.Vast,8));
        host.SetSeed(123456);
        host.Arrange(2);
        for(int i=0;i<4;i++)Draw(true);
        north.Ready(true);south.Ready(true);
        for(int i=0;i<4;i++)Draw(true);
        Check(host.Start(),"mixed session start");
        for(int i=0;i<4;i++)Draw(true);
        foreach(var room in party)
        {
            Check(room.Rules[2].Name=="Player 3","ambiguous default name");
            room.Attach(World(room.Rules).sim);
        }
        Until(95);
        foreach(var room in party)
        {
            var sim=room.World;
            var start=room.Rules[room.Local].Start;
            var site=room.Rules.Map.Camp(start,-6,2);
            var wild=room.Rules.Map.Camp(start,4,7);
            Check(sim.Orders.RequestPlan(1,site.x,site.z,0,sim.MyPeople.Take(4).ToArray()),"mixed hut");
            Check(sim.Orders.CastSpell(17,wild.x,wild.z),"mixed convert");
            for(int n=4;n<8;n++)
                Check(sim.Orders.OrderWorship(sim.MyPeople[n],room.Local==0?WorshipSite.Angel:WorshipSite.Volcano),"mixed prayer");
        }
        Until(170);
        late.Muted=true;
        Until(214);late.Muted=false;
        Until(245);host.TogglePause();Verify();
        Check(party.All(p=>p.Paused && !p.CanPlay),"paused input");
        host.SetSpeed(2);host.TogglePause();
        Until(310);late.Cut();
        Until(1070);
        Check(host.World.StewardOf(Tribe.Chumara)==ShorePlayer.Medium,"missed long takeover");
        late.Plug(hub);
        Until(1170);
        Check(south.CanPlay && !south.CatchingUp && south.World.StewardOf(Tribe.Chumara)==ShorePlayer.Human,
            "handover beyond the replay window");
        host.TogglePause();Verify();
        host.TogglePause();
        Until(36000);
        Check(host.Stage==ShoreStage.Complete,"no natural winner in 50 minutes");
        Verify();
        Check(party.All(p=>p.Stage==ShoreStage.Complete && p.VerifiedTurn==p.Turn),"final proof");
        Console.WriteLine("Mixed session with jitter, a pause and 760 missed turns agreed through turn "+
            host.Turn+" with winning side "+host.World.WinningSide+".");
    }
}
