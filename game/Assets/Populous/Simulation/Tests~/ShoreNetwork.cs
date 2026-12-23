using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Network()
    {
        Check(ShoreWire.Parse("192.168.1.20").Port==ShoreRules.DefaultPort &&
            ShoreWire.Parse("127.0.0.1:30821").Port==30821,"endpoint parser");
        foreach(string bad in new[]{"","localhost","0.0.0.0","255.255.255.255","10.1.1.1:0","10.1.1.1:65536"})
        {
            bool caught=false;
            try{ShoreWire.Parse(bad);}catch(ArgumentException){caught=true;}
            Check(caught,"invalid endpoint accepted");
        }
        foreach(int invalid in new[]{0,-1,ShoreFraming.Maximum+1,int.MaxValue})
        {
            var bytes=BitConverter.GetBytes(invalid);
            bool caught=false;
            try{new ShoreFraming().Input(bytes,0,bytes.Length,b=>{});}catch(InvalidDataException){caught=true;}
            Check(caught,"invalid size accepted");
        }
        const string key="winter";
        var cables=new ShoreCable[8];
        var rooms=new ShoreRoom[8];
        for(int i=0;i<8;i++)
        {
            cables[i]=new ShoreCable(i==0);
            rooms[i]=new ShoreRoom(cables[i],"Sailor "+i,key);
        }
        var host=rooms[0];
        double now=.5;
        void Pump(int count=1)
        {
            for(int t=0;t<count;t++)
            {
                foreach(var room in rooms)
                {
                    room.Pump(now);
                    Check(room.Stage!=ShoreStage.Failed,"room "+room.Local+" "+room.Status);
                }
                now+=.025;
            }
        }
        void Frame(int frames=1)
        {
            for(int t=0;t<frames;t++)
            {
                Pump();
                foreach(var room in rooms)room.Advance(.05);
                Pump();
            }
        }
        void Same()
        {
            // Hold the host and let every guest finish drawing its last
            // buffered frame, even at the slowest of the three rates.
            for(int i=1;i<8;i++)rooms[i].Advance(1d/(IslandSimulation.TicksPerSecond*ShoreLobby.Rate(0)));
            var expected=host.World.ShoreDigest();
            foreach(var room in rooms)
                Check(room.Turn==host.Turn && room.World.Viewer==(Tribe)room.Local && room.World.ShoreDigest()==expected &&
                    host.Turn-room.VerifiedTurn<48,$"seat {room.Local}, local {room.Turn} vs host {host.Turn} or divergent digest");
        }
        void Uninvited(string password,string expected,bool previousVersion=false)
        {
            var cable=new ShoreCable();
            if(previousVersion)cable.Outgoing+=(_,packet)=>
            {
                if(packet[0]==(byte)ShoreMessage.Join)
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(1,4),ShorePackets.Version-1);
            };
            using var visitor=new ShoreRoom(cable,"visitor",password);
            cable.Plug(cables[0]);
            visitor.Pump(now);host.Pump(now);
            Check(visitor.Stage==ShoreStage.Failed && visitor.Status.Contains(expected),"entry restriction "+visitor.Status);
        }
        Uninvited("wrong","key");
        Uninvited(key,"versions differ",previousVersion:true);
        cables[1].Plug(cables[0]);Pump(4);
        host.SetSlot(2,ShorePlayer.Brutal);Pump(2);
        rooms[1].Pick(1,ShorePick.Clan,2);
        rooms[1].Pick(1,ShorePick.Camp,rooms[1].Lobby.Seats[2].Start);Pump(3);
        Check(host.Lobby.Seats[1].Clan==2 && host.Lobby.Seats[1].Start==2 &&
            host.Lobby.Seats[2].Clan==1 && host.Lobby.Seats[2].Start==4,"guest tribe and camp with bot");
        host.SetSlot(2,ShorePlayer.Open);
        for(int i=2;i<8;i++)cables[i].Plug(cables[0]);
        Pump(4);
        Check(rooms.All(r=>r.Stage==ShoreStage.Lobby && r.Lobby.PresentMask==255),"eight seats "+string.Join(" ",rooms.Select(r=>$"{r.Local}/{r.Stage}/{r.Lobby.PresentMask}")));
        Uninvited(key,"open");
        host.Arrange(2);
        host.Lobby.OpeningOffset=6;
        host.SetSeed(987);
        var ocean=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Epic,8,totems:false);
        Check(!host.SetMap(ocean.With(capacity:6)) && !rooms[1].SetMap(ocean),"guest map change or eviction");
        Check(host.SetMap(ocean),"choose ocean");
        Pump(2);
        foreach(var room in rooms.Skip(1))room.Ready(true);
        Pump(3);
        Check(host.Lobby.Blocker()==null,"readiness");
        Check(host.SetMap(ocean.With(totems:true)),"enable remote totems");
        Pump(3);
        Check(rooms.All(r=>r.Lobby.Map.Totems && r.Lobby.ReadyMask==0),"totem vote changed under ready players");
        Check(host.SetMap(ocean),"disable remote totems");
        Pump(3);
        foreach(var room in rooms.Skip(1))room.Ready(true);
        Pump(3);
        rooms[7].Ready(false);Pump(2);
        int prior=host.Lobby.Revision;
        rooms[7].Pick(7,ShorePick.Camp,host.Lobby.Seats[2].Start);
        rooms[7].Pick(7,ShorePick.Clan,host.Lobby.Seats[2].Clan);
        rooms[7].Pick(4,ShorePick.Team,6);Pump(3);
        Check(host.Lobby.Revision==prior,"guest moved another human");
        rooms[7].Pick(7,ShorePick.Team,3);Pump(3);
        Check(host.Lobby.ReadyMask==0 && !host.Start() && host.Lobby.Seats[7].Team==3,"setup change must clear confirmations");
        rooms[3].Chat("Start now?");Pump(3);
        Check(rooms.All(r=>r.Messages.Any(m=>m.Author==3 && m.Text=="Start now?")),"room chat");
        foreach(var room in rooms.Skip(1))room.Ready(true);
        Pump(3);
        Check(host.Start(),"start");
        Pump(2);
        Check(rooms.All(r=>r.NeedsWorld && r.Rules.Humans==8 && r.Rules.Seed==987 && r.Rules.OpeningOffset==6 && r.Rules.Map.Equals(ocean)),"start packet");
        foreach(int i in new[]{3,2,0,1,4,6,5})rooms[i].Attach(World(rooms[i].Rules).sim);
        Frame(20);
        Check(host.Turn==0 && host.Stage==ShoreStage.Loading,"advanced before eighth player loaded");
        rooms[7].Attach(World(rooms[7].Rules).sim);
        Frame(12);Same();
        Check(rooms.All(r=>r.CanPlay && r.World.BannerFor(Tribe.Dakini)==Tribe.Chumara &&
            r.World.BannerFor(Tribe.Chumara)==Tribe.Dakini && r.World.BannerFor(Tribe.Neutral)==Tribe.Neutral),
            "tribe colours follow the frozen roster on every machine");
        foreach(var room in rooms)
        {
            var world=room.World;
            Check(world.AngelHead==null && world.VolcanoHead==null && world.SpellCapacity(13)==0 &&
                world.SpellCapacity(16)==0 && !world.Orders.OrderWorship(world.MyPeople[2],WorshipSite.Angel),
                "disabled totems must not grant commands or slots");
        }
        Uninvited(key,"already started");
        rooms[7].Pick(7,ShorePick.Team,1);host.Arrange(4);Pump(3);
        Check(rooms.All(r=>r.Rules[7].Team==3 && r.Lobby.Seats[7].Team==3),"in-game alliance change");
        rooms[2].Chat("Their tower",true);
        rooms[2].MarkMap(511,417);Pump(3);
        foreach(var room in rooms)
        {
            bool ally=room.Local%2==0;
            Check(room.Messages.Any(m=>m.Team && m.Text=="Their tower")==ally &&
                room.Pulses.Any(p=>p.Author==2 && p.X==511 && p.Z==417)==ally,"team privacy");
        }
        for(int i=0;i<8;i++)
        {
            var sim=rooms[i].World;
            int start=sim.Shores[i].Start;
            var site=sim.Shores.Map.Camp(start,-6,2);
            var aim=sim.Shores.Map.Camp(start,4,7);
            Check(sim.Orders.RequestPlan(1,site.x,site.z,0,sim.MyPeople.Take(4).ToArray()),"place");
            Check(sim.Orders.CastSpell(17,aim.x,aim.z),"convert");
            Check(sim.Orders.SetSpellCharging(3,true),"charge");
            Check(sim.Orders.OrderMarch(sim.MyPeople.Skip(4).ToArray(),aim.x,aim.z,out int count) && count==4,"march");
            Check(sim.Dwellings.Count==0,"speculative construction");
        }
        Frame(700);Same();
        Check(host.World.Dwellings.Count==8,"plans");
        host.TogglePause();
        int frozen=host.Turn;
        Frame(80);
        Check(rooms.All(r=>r.Paused && r.Turn==frozen),"pause");
        host.SetSpeed(2);
        host.TogglePause();Frame(125);
        Check(rooms.All(r=>r.Lobby.Speed==2 && r.Turn>frozen+100),"speed");
        Same();
        int cut=host.Turn;
        cables[6].Muted=true;
        Frame(5);
        cables[6].Muted=false;
        cables[6].Cut();
        Frame(360);
        Check(rooms[6].Reconnecting && rooms[6].Turn==cut && host.Turn>cut+260 &&
            host.World.StewardOf(Tribe.Teal)==ShorePlayer.Medium,"drop and takeover");
        cables[6].Plug(cables[0]);
        Frame(40);
        Same();
        Check(rooms[6].CanPlay && host.World.StewardOf(Tribe.Teal)==ShorePlayer.Human,"handback");
        foreach(var room in rooms)
        {
            var sim=room.World;
            var target=sim.Shores.Map.Camp(sim.Shores[(room.Local+1)%8].Start);
            foreach(var unit in sim.MyPeople.Where(p=>p.IsAlive).Take(5))
                sim.Orders.IssueCommandList(unit,new[]{new FollowerCommand(FollowerAction.Advance,target.x,target.z)});
        }
        Frame(1280);
        Same();
        foreach(int i in new[]{1,3,5,7})rooms[i].Resign();
        Frame(20);Same();
        Check(rooms.All(r=>r.Stage==ShoreStage.Complete && r.World.SkirmishWon==(r.Local%2==0)),"allied results");
        Console.WriteLine($"Eight worlds agreed through {host.Turn} turns, {cables.Sum(c=>c.Packets)} frames, {cables.Sum(c=>c.Bytes)} bytes and a dropped seat.");
        host.Rematch();Frame(3);
        Check(rooms.All(r=>r.Stage==ShoreStage.Lobby && r.World==null && r.Lobby.ReadyMask==0 && r.Lobby.OpeningOffset==1),"rematch");
        foreach(var room in rooms.Skip(1))room.Ready(true);
        Pump(3);
        Check(host.Start(),"second start");
        Pump(2);
        cables[5].Cut();
        for(int i=0;i<8;i++)
            if(i!=5)rooms[i].Attach(World(rooms[i].Rules).sim);
        Frame(160);
        Check(host.Stage==ShoreStage.Playing && host.World.StewardOf(Tribe.Ember)==ShorePlayer.Medium,
            "lost seat during island creation");
        cables[5].Plug(cables[0]);
        Pump(3);
        Check(rooms[5].NeedsWorld,"returning player must build the island");
        rooms[5].Attach(World(rooms[5].Rules).sim);
        Frame(25);Same();
        Check(rooms[5].CanPlay,"control after loading drop");
        host.Rematch();Frame(3);
        host.Eject(7);host.Pump(now);
        Check(rooms[7].Stage==ShoreStage.Failed && host.Lobby.OpenSeat==7,"remove");
        foreach(var room in rooms)room.Dispose();
        using var solo=new ShoreRoom(null,"Solo");
        Check(solo.SetSlot(2,ShorePlayer.Easy) && solo.SetSlot(5,ShorePlayer.Brutal),"choose difficulty");
        solo.Arrange(2);
        Check(solo.Start() && solo.NeedsWorld && solo.Rules.ActiveCount==4 &&
            solo.Rules.Allies(Tribe.Blue,Tribe.Chumara) && solo.Rules[5].Player==ShorePlayer.Brutal,"solo");
        using var nobody=new ShoreRoom(new ShoreCable(),"Nobody");
        nobody.Pump(400);nobody.Pump(413);
        Check(nobody.Stage==ShoreStage.Failed && nobody.Status.Contains("No reply"),"join timeout");
        solo.Attach(World(solo.Rules).sim);
        Check(solo.Advance(1d/ShoreLobby.NormalTurnsPerSecond)==1 && solo.Stage==ShoreStage.Playing,"solo advance");
    }
}
