using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    // Hosts advertise while in the lobby, once a second on the selected
    // adapter. No room key, ticket or player list is sent. A guest chooses
    // Find rooms explicitly. Direct joins don't require a UDP socket.
    internal sealed class ShoreDirectory : IDisposable
    {
        internal const int Port=ShoreRules.DefaultPort+1;
        internal readonly struct Listing
        {
            internal readonly string Address,Host;
            internal readonly int Open,Humans;
            internal readonly bool Locked;
            internal readonly double Seen;
            internal Listing(string address,string host,int open,int humans,bool locked,double seen)
            { Address=address;Host=host;Open=open;Humans=humans;Locked=locked;Seen=seen; }
        }
        private readonly List<Listing> rooms=new();
        private readonly byte[] buffer=new byte[128];
        private Socket receiver;
        private EndPoint sender=new IPEndPoint(IPAddress.Any,0);
        internal IReadOnlyList<Listing> Rooms=>rooms;

        internal static byte[] ListingFor(ShoreLobby draft,int port,bool locked)
        {
            int open=0,humans=0;
            foreach(var seat in draft.Seats)
            {
                if(seat.Player==ShorePlayer.Open)open++;
                if(seat.Player==ShorePlayer.Human)humans++;
            }
            return Make(ShoreMessage.Beacon,w=>
            {
                w.Write(ShorePackets.Version);w.Write((ushort)port);w.Write((byte)open);
                w.Write((byte)humans);w.Write(locked);w.Label(draft.Seats[0].Name);
            });
        }

        internal void See(IPAddress source,byte[] data,int count,double now)
        {
            if(count<13 || count>96 || count>data.Length || data[0]!=(byte)ShoreMessage.Beacon ||
                source.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(source) ||
                source.GetAddressBytes()[0] is 0 or >=224)return;
            try
            {
                using var r=new BinaryReader(new MemoryStream(data,0,count,false));
                r.ReadByte();
                if(r.ReadInt32()!=ShorePackets.Version)return;
                int port=r.ReadUInt16(),open=r.Index(8),players=r.Index(9);
                bool key=r.Flag();
                string host=r.Label();
                End(r);
                if(port==0 || players<1 || open+players>8 || host.Length==0)return;
                // Use the datagram's source address. A listing cannot tell
                // the player to connect to a different machine.
                string address=new IPEndPoint(source,port).ToString();
                var listing=new Listing(address,host,open,players,key,now);
                for(int i=0;i<rooms.Count;i++)
                    if(rooms[i].Address==address){rooms[i]=listing;return;}
                if(rooms.Count<32)rooms.Add(listing);
            }
            catch(Exception e) when(e is IOException or ArgumentException or InvalidDataException) { }
        }

        internal void Open()
        {
            receiver=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            receiver.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
            receiver.Bind(new IPEndPoint(IPAddress.Any,Port));
            receiver.Blocking=false;
        }

        internal void Pump(double now)
        {
            for(int i=rooms.Count-1;i>=0;i--)
                if(now-rooms[i].Seen>4.2)rooms.RemoveAt(i);
            if(receiver==null)return;
            for(int i=0;i<12 && receiver.Poll(0,SelectMode.SelectRead);i++)
            {
                try
                {
                    int size=receiver.ReceiveFrom(buffer,ref sender);
                    if(sender is IPEndPoint peer)See(peer.Address,buffer,size,now);
                }
                catch(SocketException e) when(e.SocketErrorCode is SocketError.WouldBlock or SocketError.MessageSize){break;}
            }
        }

        public void Dispose()
        {
            receiver?.Dispose();
            receiver=null;
            rooms.Clear();
        }
    }

    internal sealed class ShoreAdvert : IDisposable
    {
        private readonly IPEndPoint local;
        private readonly IPEndPoint destination=new(IPAddress.Broadcast,ShoreDirectory.Port);
        private Socket sender;
        private double next;
        internal bool Unavailable {get;private set;}

        internal ShoreAdvert(IPEndPoint address)=>local=address;
        internal void Announce(ShoreLobby lobby,bool locked,double now)
        {
            if(now<next)return;
            next=now+1;
            try
            {
                if(sender==null)
                {
                    sender=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                    sender.EnableBroadcast=true;
                    sender.Ttl=1;
                    sender.Bind(new IPEndPoint(local.Address,0));
                    sender.Blocking=false;
                }
                sender.SendTo(ShoreDirectory.ListingFor(lobby,local.Port,locked),destination);
                Unavailable=false;
            }
            catch(Exception e) when(e is SocketException or NotSupportedException or NotImplementedException or ArgumentException)
            {
                // A failed announcement never tears down an otherwise
                // usable room. Guests can always enter the address.
                Unavailable=true;
                next=now+8;
                Dispose();
            }
        }
        public void Dispose(){sender?.Dispose();sender=null;}
    }
}
