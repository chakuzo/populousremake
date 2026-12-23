using System;
using System.Linq;
using System.Net;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void CampPicks()
    {
        var lobby=new ShoreLobby("Captain",false);
        bool Pick(int i,ShorePick field,int value)=>lobby.Pick(0,i,field,value);
        Check(lobby.SetMap(lobby.Map.With(capacity:4),false),"small map");
        Check(Pick(0,ShorePick.Clan,7) && lobby.Seats[0].Clan==7 && lobby.Seats[7].Clan==0,
            "all eight tribes available on a small map");
        Check(Pick(0,ShorePick.Team,4) && Pick(1,ShorePick.Team,3) &&
            lobby.Slot(2,ShorePlayer.Hard,false) && Pick(1,ShorePick.Camp,1) &&
            Pick(0,ShorePick.Camp,3),"swap bots and move into free camp");
        Check(Pick(0,ShorePick.Clan,1) && lobby.Seats[1].Clan==7 &&
            lobby.Seats[1].Name=="Ivory CPU" && lobby.Seats[0].Name=="Captain","take a computer's tribe");
        var rules=lobby.Freeze();
        Check(rules[0].Start==3 && rules[0].Clan==1 && rules[0].Team==4 &&
            rules[1].Player==ShorePlayer.Medium && rules[1].Team==3 && rules[1].Start==1 &&
            rules[2].Player==ShorePlayer.Hard && rules[2].Start==2 && rules[2].Clan==2,"identity follows player");
        Check(Pick(2,ShorePick.Camp,3) && lobby.Seats[0].Start==2 && rules[0].Start==3 &&
            !Pick(2,ShorePick.Clan,1) && !Pick(3,ShorePick.Team,2) && !Pick(0,ShorePick.Camp,7),
            "freeze roster, host swaps only, reject bad targets");
        Check(lobby.SetMap(lobby.Map.With(capacity:8),true) && lobby.Seats[1].Clan==7 &&
            lobby.Seats[7].Clan==0 && lobby.Seats[7].Player==ShorePlayer.Open,"expand while using a spare colour");
        lobby.Seats[3]=lobby.Seats[3].With(player:ShorePlayer.Human,name:"Guest");
        lobby.ReadyMask=1<<3;
        Check(!lobby.Pick(3,3,ShorePick.Team,2) && !Pick(0,ShorePick.Clan,3) &&
            !Pick(0,ShorePick.Camp,lobby.Seats[3].Start),"do not steal or move a ready player");
        lobby.ReadyMask=0;
        Check(lobby.Pick(3,3,ShorePick.Clan,7) && !lobby.Pick(3,1,ShorePick.Clan,4) &&
            !lobby.Pick(3,3,ShorePick.Camp,0),"guest can exchange with CPU only for themselves");
        lobby.ResumeTurn=50;
        Check(!Pick(0,ShorePick.Clan,4) && !Pick(0,ShorePick.Team,8),"saved roster stays frozen");
        lobby.Seats[7]=lobby.Seats[7].With(clan:7);
        bool duplicate=false,malformed=false;
        try{lobby.Freeze();}catch(ArgumentException){duplicate=true;}
        using var buffer=new System.IO.MemoryStream();
        using var writer=new System.IO.BinaryWriter(buffer);
        ShorePackets.WriteLobby(writer,lobby);
        using var reader=ShorePackets.Reader(buffer.ToArray());
        try{ShorePackets.ReadLobby(reader);}catch(System.IO.InvalidDataException){malformed=true;}
        Check(duplicate && malformed,"reject duplicate tribes from save or lobby");
    }

    private static void RoomSetup()
    {
        CampPicks();
        foreach(int players in Enumerable.Range(2,7))
        foreach(int sides in new[]{0,2,3,4})
        {
            var draft=new ShoreLobby("Shore",true);
            for(int n=1;n<players;n++)draft.Slot(n,ShorePlayer.Medium,true);
            draft.Arrange(sides);
            var rules=draft.Freeze();
            Check(rules.ActiveCount==players && rules[0].Start==0,"layout");
            if(players==2)Check(rules[1].Start==4,"opposite duel");
            for(int n=0;n<players;n++)
            {
                Check(sides==0?rules[n].Team==0:rules[n].Team==n%sides+1,"balanced teams");
                if(sides!=0 && n>=sides)
                    Check(rules[n].Start==rules[n-sides].Start+1,"separated allies");
            }
        }
        const string alias="123456789012345678";
        var lobby=new ShoreLobby(alias,true);
        for(int n=1;n<8;n++)
        {
            string who=lobby.UniqueName(alias);
            Check(who.Length<=18 && !lobby.Seats.Any(s=>s.Name==who),"duplicate names");
            lobby.Seats[n]=lobby.Seats[n].With(player:ShorePlayer.Human,name:who);
        }
        using var seen=new ShoreDirectory();
        var addr=IPAddress.Parse("192.0.2.15");
        byte[] packet=ShoreDirectory.ListingFor(lobby,32123,true);
        for(int n=0;n<packet.Length;n++)seen.See(addr,packet,n,0);
        byte[] stale=(byte[])packet.Clone();
        stale[1]^=4;
        seen.See(addr,stale,stale.Length,0);
        seen.See(IPAddress.Loopback,packet,packet.Length,0);
        Check(seen.Rooms.Count==0,"ignore incomplete or incompatible rooms");
        seen.See(addr,packet,packet.Length,.2);
        Check(seen.Rooms.Single().Address=="192.0.2.15:32123" && seen.Rooms[0].Humans==8 &&
            seen.Rooms[0].Open==0 && seen.Rooms[0].Host==alias && seen.Rooms[0].Locked,"locked full room");
        lobby.Seats[1]=lobby.Seats[1].With(player:ShorePlayer.Open,name:"");
        packet=ShoreDirectory.ListingFor(lobby,32123,false);
        seen.See(addr,packet,packet.Length,1);
        seen.Pump(5);
        Check(seen.Rooms.Single().Open==1 && !seen.Rooms[0].Locked,"refresh listing");
        seen.Pump(6);
        Check(seen.Rooms.Count==0,"expire old rooms");
        Console.WriteLine("All 28 team layouts and the room list passed without opening a socket.");
    }
}
