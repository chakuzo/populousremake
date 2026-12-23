using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using PopulousRemake;

internal static partial class ShoreChecks
{
    // Opt in with --shores loopback. No room listings or external interfaces.
    // The eight replicas use ordinary nonblocking TCP. Only their clocks run fast.
    private static ShoreWire LocalListener()
    {
        for(int i=0;i<16;i++)
        {
            try { return ShoreWire.Listen("127.0.0.1:"+Random.Shared.Next(32000,49000),false); }
            catch(SocketException e) when(e.SocketErrorCode==SocketError.AddressAlreadyInUse) { }
        }
        throw new InvalidOperationException("Could not find an unused loopback port.");
    }

    private static void Loopback(bool hour)
    {
        var rooms=new ShoreRoom[8];
        var wires=new ShoreWire[8];
        var timer=Stopwatch.StartNew();
        try
        {
            wires[0]=LocalListener();
            var address=wires[0].Endpoint;
            Check(address.StartsWith("127.0.0.1:") && wires[0].Advert==null,"local binding");
            Console.WriteLine("Private TCP room "+address);
            var host=rooms[0]=new ShoreRoom(wires[0],"Guest 0","loop");
            for(int i=1;i<8;i++)
            {
                wires[i]=ShoreWire.Join(address);
                rooms[i]=new ShoreRoom(wires[i],"Guest "+i,"loop");
            }
            double now=0;
            int frame=0,away=-1;
            var last=new double[8];
            void Pump(bool waiting=false)
            {
                now+=waiting?.005:.061;
                frame++;
                for(int i=0;i<8;i++)
                {
                    if(i==away || !waiting && i>0 && (frame+i)%5==0)continue;
                    var room=rooms[i];
                    room.Pump(now);
                    if(room.NeedsWorld)room.Attach(World(room.Rules).sim);
                    room.Advance(now-last[i]);last[i]=now;
                    Check(room.Stage!=ShoreStage.Failed,"TCP seat "+room.Local+" "+room.Status);
                }
                if(waiting && frame%3==0)Thread.Sleep(1);
                Check(timer.Elapsed.TotalSeconds<(hour ? 300 : 90),"live loopback timeout");
            }
            void Wait(Func<bool> condition,string reason)
            {
                for(int i=0;i<2400 && !condition();i++)Pump(true);
                Check(condition(),"timeout on "+reason+" "+string.Join(" / ",rooms.Select(p=>p.Local+" "+p.Stage+" "+p.Turn+" "+p.Status)));
            }
            void Play(int turn)
            {
                for(int i=0;i<turn*4+100 && host.Turn<turn;i++)Pump();
                Check(host.Turn>=turn,"advance to "+turn);
            }
            void Prove(string label)
            {
                Wait(()=>rooms.All(p=>p.Turn==host.Turn && p.Paused==host.Paused),"shared clock");
                ulong digest=host.World.ShoreDigest();
                Check(rooms.All(p=>p.World.ShoreDigest()==digest),"different TCP state "+label);
                Console.WriteLine($"{label} at turn {host.Turn}, eight checksums {digest:X16}");
            }
            void Start()
            {
                foreach(var guest in rooms.Skip(1))guest.Ready(true);
                Wait(()=>host.Lobby.Blocker()==null,"readiness");
                Check(host.Start(),"start");
                Wait(()=>rooms.All(r=>r.CanPlay),"begin");
            }
            Wait(()=>rooms.All(p=>p.Admitted && p.Lobby.PresentMask==255),"eight joins");
            Check(rooms.Select(p=>p.Local).Distinct().Count()==8,"seat ownership");
            host.Arrange(2);
            Wait(()=>rooms.All(p=>p.Lobby.Revision==host.Lobby.Revision),"teams");
            Start();
            Play(70);
            var remote=Array.FindIndex(rooms,p=>p.Local==7);
            rooms[remote].Chat("only allies",true);
            int far=host.Rules.Map.Size-1;
            rooms[remote].MarkMap(far,far-23);
            foreach(var room in rooms)
            {
                var sim=room.World;
                int start=room.Rules[room.Local].Start;
                var site=room.Rules.Map.Camp(start,-6,2);
                var wild=room.Rules.Map.Camp(start,4,7);
                Check(sim.Orders.RequestPlan(1,site.x,site.z,0,sim.MyPeople.Take(4).ToArray()),"TCP house");
                Check(sim.Orders.CastSpell(17,wild.x,wild.z),"TCP conversion");
            }
            Wait(()=>rooms.All(p=>p.World.Dwellings.Count==8),"all plans");
            // These eight houses are still plans. Track their identities
            // across any extra construction ordered by the caretaker.
            var plans=Enumerable.Range(0,8).Select(i=>host.World.Dwellings.Single(d=>d.Tribe==(Tribe)i).Serial).ToArray();
            TrainingHut House(ShoreRoom room,int seat)=>room.World.Dwellings.Single(d=>
                d.Serial==plans[seat] && d.Tribe==(Tribe)seat).Construction;
            (int x,int z) Target(int seat,int across)=>host.Rules.Map.Camp(host.Rules[seat].Start,across,5);
            var flags=new (int x,int z)?[8];
            var guarding=new bool[8];
            void SendFlags(int across)
            {
                foreach(var room in rooms)
                {
                    int seat=room.Local;
                    var house=House(room,seat);
                    bool escort=across==2 && seat%2==1;
                    (int x,int z)? next=across==0 || escort ? null : Target(seat,across);
                    Check(!room.World.Orders.SetRallyPoint(House(room,(seat+1)%8),next),"foreign flag over TCP");
                    bool accepted=escort ? room.World.Orders.SetShamanRally(house) : room.World.Orders.SetRallyPoint(house,next);
                    Check(accepted && house.RallyPoint==flags[seat] && house.RallyToShaman==guarding[seat],
                        "flag rejected or applied before the agreed turn");
                    flags[seat]=next;
                    guarding[seat]=escort;
                }
            }
            bool SameFlags()=>rooms.All(r=>Enumerable.Range(0,8).All(j=>House(r,j).RallyPoint==flags[j] &&
                House(r,j).RallyToShaman==guarding[j]));
            SendFlags(2);
            Wait(()=>rooms.Count(p=>p.Messages.Any(m=>m.Text=="only allies"))==4 &&
                rooms.Count(p=>p.Pulses.Count>0)==4,"allied chat and map pings");
            foreach(var r in rooms)
                Check((r.Local%2==1)==r.Messages.Any(m=>m.Text=="only allies") &&
                    (r.Local%2==1)==(r.Pulses.Count!=0) &&
                    r.Pulses.All(p=>p.Author==7 && p.X==far && p.Z==far-23),"only allies heard the far shore ping");
            Play(137);
            host.TogglePause();
            Prove("Orders and pause");
            Check(SameFlags(),"different marks on the unfinished houses");
            int paused=host.Turn;
            for(int i=0;i<60;i++)Pump();
            Check(rooms.All(p=>p.Turn==paused && !p.CanPlay),"pause held");
            host.SetSpeed(2);
            host.TogglePause();
            Play(245);
            wires[remote].Drop(0);
            Wait(()=>rooms[remote].Reconnecting && !host.Lobby.Present(7),"dropped socket");
            away=remote;
            Play(1009);
            Check(host.World.StewardOf(Tribe.Ivory)==ShorePlayer.Medium,"automatic caretaker");
            away=-1;
            Wait(()=>rooms[remote].CanPlay && host.World.StewardOf(Tribe.Ivory)==ShorePlayer.Human,"catch-up");
            Play(1110);
            host.TogglePause();
            Prove("Rejoined and regained control");
            Check(SameFlags(),"dropped guest lost a flag");
            if(hour)
            {
                // A long game exercises catch-up over many complete receive
                // windows. Keep the tribes alive and generate timed orders
                // from every seat, including the guest that will be restarted.
                host.TogglePause();
                int orders=0;
                for(int batch=0;batch<1160;batch++)
                {
                    Play(1140+batch*36);
                    foreach(var room in rooms)
                    {
                        var leader=room.World.LeaderOf((Tribe)room.Local);
                        var camp=room.Rules.Map.Camp(room.Rules[room.Local].Start,
                            (batch+room.Local)%7-3,batch%2==0 ? -2 : 3);
                        if(room.World.Orders.OrderMove(leader,camp.x,camp.z))orders++;
                    }
                }
                Play(42912);
                host.TogglePause();
                Prove("Late orders");
                Check(orders>=9000,"late order throughput "+orders);
                Console.WriteLine($"{orders} move orders submitted across all tribes.");
            }
            // Quit the guest application. Only its local seat pass persists.
            var pass=rooms[remote].SeatTicket;
            string visitor=rooms[remote].PlayerName;
            away=remote;
            rooms[remote].Dispose();
            Wait(()=>!host.Lobby.Present(7),"guest left");
            host.TogglePause();
            Play(hour ? 43217 : 1720);
            int savedTurn=host.Turn;
            host.TogglePause();
            wires[remote]=ShoreWire.Join(address);
            rooms[remote]=new ShoreRoom(wires[remote],visitor,"loop");
            rooms[remote].PresentTicket(pass);
            away=-1;
            Wait(()=>rooms[remote].Paused && rooms[remote].Turn==host.Turn,"new process caught up");
            Check(rooms[remote].Local==7 && rooms[remote].World.Viewer==Tribe.Ivory,"reclaimed a specific tribe");
            Prove("Rebuilt from zero while paused");
            Check(SameFlags(),"replacement guest lost a flag");

            // Shut every game down. Rehost the file on another port, with a
            // different key. The last guest has moved PC and uses their
            // saved name. Others present their local pass in a new order.
            ulong checkpoint=host.World.ShoreDigest();
            var names=rooms.Select(p=>p.PlayerName).ToArray();
            var passes=rooms.Select(p=>p.SeatTicket).ToArray();
            var seats=rooms.Select(p=>p.Local).ToArray();
            string save=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".shores");
            try
            {
                host.SaveMatch(save,"Eight people");
                Console.WriteLine($"Checkpoint size {new System.IO.FileInfo(save).Length} bytes.");
                foreach(var room in rooms.Reverse())room.Dispose();
                wires[0]=LocalListener();
                host=rooms[0]=new ShoreRoom(wires[0],"New host","other");
                host.LoadMatch(ShoreArchive.Read(save));
            }
            finally {System.IO.File.Delete(save);}
            for(int i=7;i>0;i--)
            {
                wires[i]=ShoreWire.Join(host.Address);
                rooms[i]=new ShoreRoom(wires[i],i==remote?names[i]:"Other "+i,"other");
                if(i!=remote)rooms[i].PresentTicket(passes[i]);
            }
            Wait(()=>rooms.All(p=>p.Lobby.PresentMask==255 && p.Lobby.Restoring),"restored reservations");
            for(int i=1;i<8;i++)
            {
                Check(rooms[i].Local==seats[i],"guest changed seat on resume");
                rooms[i].Ready(true);
            }
            Wait(()=>host.Lobby.Blocker()==null,"resume ready");
            Check(host.Start(),"resume start");
            Wait(()=>rooms.All(p=>p.Paused && p.Turn==savedTurn),"resume cold");
            Check(rooms.All(p=>p.World.ShoreDigest()==checkpoint && p.VerifiedTurn==savedTurn),"save proof");
            Prove("Eight fresh sessions after rehosting the save");
            host.TogglePause();
            Wait(()=>rooms.All(p=>p.CanPlay),"unpause");
            Check(SameFlags(),"rehosted save lost a flag");
            SendFlags(-2);
            Wait(SameFlags,"move all eight rally flags");
            SendFlags(0);
            Wait(SameFlags,"clear all eight rally flags");
            Console.WriteLine("All eight rally points survived the disconnects and rehost, moved and cleared on every seat.");
            foreach(var room in rooms.Where(p=>p.Local%2==1))room.Resign();
            Wait(()=>rooms.All(p=>p.Stage==ShoreStage.Complete),"team result");
            Prove("Team result");
            Check(rooms.All(p=>p.VerifiedTurn==p.Turn),"final proof");
            host.Rematch();
            Wait(()=>rooms.All(p=>p.Stage==ShoreStage.Lobby && p.World==null),"return");
            Start();
            Play(96);
            host.TogglePause();
            Prove("Rematch");
        }
        finally
        {
            foreach(var room in rooms.Reverse())room?.Dispose();
            foreach(var wire in wires)wire?.Dispose();
        }
    }
}
