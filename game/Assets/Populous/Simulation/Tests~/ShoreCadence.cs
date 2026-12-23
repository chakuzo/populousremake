using System;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void SlowGuest()
    {
        // The guest keeps the connection open but stops advancing while
        // the host plays on. Exercise both the receive window and replay.
        var hub=new ShoreCable(true);
        var link=new ShoreCable();
        using var host=new ShoreRoom(hub,"Test host");
        using var guest=new ShoreRoom(link,"Test guest");
        int sent=0,widest=0;
        hub.Outgoing+=(_,data)=>
        {
            if(data[0]!=(byte)ShoreMessage.Turns)return;
            using var r=ShorePackets.Reader(data);
            r.ReadByte();r.ReadInt32();r.ReadInt32();
            int frames=r.ReadUInt16();
            Check(frames is >0 and <=384 && data.Length<=200011,"unbounded replay packet");
            widest=Math.Max(widest,frames);
            sent+=frames;
        };
        link.Plug(hub);
        double now=0;
        void Pump(int count)
        {
            while(count-->0)
            {
                now+=.03;
                host.Pump(now);
                guest.Pump(now);
                Check(host.Stage!=ShoreStage.Failed && guest.Stage!=ShoreStage.Failed,"replay "+guest.Status);
            }
        }
        Pump(4);
        host.SetSlot(2,ShorePlayer.Brutal);
        host.SetSlot(3,ShorePlayer.Medium);
        Pump(4);
        guest.Ready(true);
        Pump(4);
        Check(host.Start(),"replay lobby");
        Pump(4);
        host.Attach(World(host.Rules).sim);
        guest.Attach(World(guest.Rules).sim);
        Pump(4);
        for(int n=0;n<3456*4/ShoreLobby.NormalTurnsPerSecond;n++)
        {
            host.Advance(.25);
            Pump(1);
        }
        host.TogglePause();
        Pump(4);
        Check(guest.Turn==0 && host.Turn>3000 && sent==1152 && guest.Paused && guest.CatchingUp &&
            !guest.CanPlay,"late guest escaped the receive window");
        int updates=0;
        while(guest.Turn<host.Turn && updates++<64)
        {
            int backlog=host.Turn-guest.Turn;
            int advanced=guest.Advance(0);
            Check(advanced<=384 && advanced>=Math.Min(backlog,72),"guest replay budget");
            Pump(2);
            if(updates<3)continue;
            host.Advance(0);
            Pump(2);
            Check(sent-guest.Turn<=1152,"host exceeded receive window");
        }
        Check(widest>96 && sent==host.Turn && guest.Turn==host.Turn &&
            host.World.ShoreDigest()==guest.World.ShoreDigest() && !guest.CatchingUp,
            "late guest recovery");
        Console.WriteLine($"Caught up {sent} paused turns in {updates} updates. Largest packet held {widest} turns.");
    }

    // Alternate between early and late arrivals without dropping a turn.
    // Running poses should pass through each stride at an even speed.
    private static void Cadence()
    {
        SlowGuest();
        foreach(int hz in new[]{60,100,144})
        foreach(int speed in new[]{0,1,2})
        {
            var hub=new ShoreCable(true);
            var link=new ShoreCable();
            using var host=new ShoreRoom(hub,"A");
            using var guest=new ShoreRoom(link,"B");
            link.Plug(hub);
            double dt=1d/hz,now=0;
            void Pump(int n)
            {
                for(int i=0;i<n;i++){now+=dt;host.Pump(now);guest.Pump(now);}
            }
            Pump(4);
            host.SetSpeed(speed);Pump(3);
            guest.Ready(true);Pump(3);
            Check(host.Start(),"cadence lobby");
            Pump(3);
            host.Attach(World(host.Rules).sim);
            guest.Attach(World(guest.Rules).sim);
            Pump(3);
            double last=0,peak=0,lag=0;
            int held=0;
            for(int frame=0;frame<12*hz;frame++)
            {
                // 0..17 ms of regular variation in the arrival of host packets.
                hub.Muted=frame%11<hz/60;
                Pump(1);host.Advance(dt);guest.Advance(dt);
                double view=guest.Turn+(double)guest.Fraction;
                if(frame>2*hz)
                {
                    peak=Math.Max(peak,view-last);
                    if(view==last)held++;
                    lag=Math.Max(lag,host.Turn+(double)host.Fraction-view);
                    Check(view>=last && guest.Turn<=host.Turn,"guest rewound or predicted");
                }
                last=view;
            }
            hub.Muted=false;
            host.TogglePause();
            Pump(3);guest.Advance(dt);
            Check(Math.Abs(host.Turn-12*ShoreLobby.TurnsPerSecond(speed))<=1 && host.World.ShoreDigest()==guest.World.ShoreDigest(),"cadence final state");
            double normal=dt*IslandSimulation.TicksPerSecond*ShoreLobby.Rate(speed);
            Check(peak/normal<=1.01 && lag<.6 && held<=2,$"{hz} Hz guest animation irregular at speed {speed}");
            Console.WriteLine($"Guest {hz} Hz, {ShoreLobby.SpeedName(speed)}: peak {peak/normal:F2} frames, {held} holds, lag {lag:F2} turns.");
        }
    }
}
