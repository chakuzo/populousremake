using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PopulousRemake
{
    // One connection per remote player. A guest always refers to the host
    // as channel zero. Channel IDs are never player IDs.
    internal interface IShoreWire : IDisposable
    {
        bool Hosting { get; }
        string Endpoint { get; }
        event Action<int> Opened;
        event Action<int,byte[]> Received;
        event Action<int,string> Lost;
        void Send(int channel,byte[] payload);
        void Drop(int channel);
        void Pump(double now);
    }

    internal sealed class ShoreFraming
    {
        internal const int Maximum=256*1024;
        private readonly Queue<byte[]> outgoing=new();
        private readonly byte[] header=new byte[4];
        private byte[] incoming;
        private int read,sent,queued;
        internal int Queued=>queued;

        internal void Enqueue(byte[] data)
        {
            if(data==null || data.Length<1 || data.Length>Maximum || queued+data.Length+4>4*Maximum)
                throw new InvalidDataException("The connection is too slow for the match.");
            int size=data.Length;
            var frame=new byte[size+4];
            frame[0]=(byte)size;
            frame[1]=(byte)(size>>8);
            frame[2]=(byte)(size>>16);
            Buffer.BlockCopy(data,0,frame,4,size);
            outgoing.Enqueue(frame);
            queued+=frame.Length;
        }

        internal ArraySegment<byte> Output()
        {
            if(outgoing.Count==0)return default;
            var first=outgoing.Peek();
            return new ArraySegment<byte>(first,sent,first.Length-sent);
        }

        internal void Consume(int count)
        {
            sent+=count;queued-=count;
            if(sent==outgoing.Peek().Length){outgoing.Dequeue();sent=0;}
        }

        internal void Input(byte[] bytes,int offset,int count,Action<byte[]> deliver)
        {
            while(count>0)
            {
                byte[] buffer=incoming??header;
                int take=Math.Min(count,buffer.Length-read);
                Buffer.BlockCopy(bytes,offset,buffer,read,take);
                offset+=take;count-=take;read+=take;
                if(read!=buffer.Length)continue;
                read=0;
                if(incoming==null)
                {
                    int size=header[0]|header[1]<<8|header[2]<<16|header[3]<<24;
                    if(size<1 || size>Maximum)throw new InvalidDataException("Invalid LAN frame size.");
                    incoming=new byte[size];
                }
                else
                {
                    incoming=null;
                    deliver(buffer);
                }
            }
        }
    }

    // Only Listen, reached from the explicit Create room action, binds a
    // host. Lobby previews and solo matches have no transport at all.
    internal sealed class ShoreWire : IShoreWire
    {
        private sealed class Link
        {
            internal readonly Socket Socket;
            internal readonly ShoreFraming Pipe=new();
            internal bool Closing;
            internal double Deadline;
            internal Link(Socket socket)
            {
                Socket=socket;
                Socket.Blocking=false;
                Socket.NoDelay=true;
            }
        }
        private readonly Dictionary<int,Link> links=new();
        private readonly List<int> sweep=new();
        private readonly byte[] buffer=new byte[16384];
        private readonly IPEndPoint endpoint;
        private Socket listener,attempt;
        private IAsyncResult connecting;
        private double retry,until,time;
        private int next;
        private bool disposed;
        public bool Hosting { get; }
        public string Endpoint=>endpoint.ToString();
        public event Action<int> Opened;
        public event Action<int,byte[]> Received;
        public event Action<int,string> Lost;

        internal static List<string> Addresses()
        {
            var addresses=new List<string>();
            try
            {
                foreach(var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(card.OperationalStatus!=OperationalStatus.Up)continue;
                    var data=card.GetIPProperties();
                    foreach(var item in data.UnicastAddresses)
                    {
                        var address=item.Address;
                        if(address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(address))continue;
                        string ip=address.ToString();
                        if(addresses.Contains(ip))continue;
                        if(data.GatewayAddresses.Count>0 && card.NetworkInterfaceType is
                            NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)addresses.Insert(0,ip);
                        else addresses.Add(ip);
                    }
                }
            }
            catch(Exception e) when(e is NetworkInformationException or NotSupportedException or NotImplementedException or SocketException) { }
            addresses.Add(IPAddress.Loopback.ToString());
            return addresses;
        }

        internal static IPEndPoint Parse(string text)
        {
            var parts=(text??"").Trim().Split(':');
            int port=ShoreRules.DefaultPort;
            if(parts.Length>2 || parts[0].Split('.').Length!=4 ||
                !IPAddress.TryParse(parts[0],out var ip) || ip.AddressFamily!=AddressFamily.InterNetwork ||
                ip.GetAddressBytes()[0] is 0 or >=224 ||
                (parts.Length==2 && (!int.TryParse(parts[1],out port) || port<1 || port>65535)))
                throw new ArgumentException("Enter the host’s IPv4 address and optional port.");
            return new IPEndPoint(ip,port);
        }

        internal static ShoreWire Listen(string endpoint,bool visible=false)=>new(Parse(endpoint),true,visible);
        internal ShoreAdvert Advert {get;}
        internal static ShoreWire Join(string endpoint)=>new(Parse(endpoint),false);
        private static Socket CreateSocket()=>new(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);

        private ShoreWire(IPEndPoint address,bool host,bool visible=false)
        {
            endpoint=address;
            Hosting=host;
            if(!host)return;
            listener=CreateSocket();
            try
            {
                listener.ExclusiveAddressUse=true;
                listener.Bind(address);
                listener.Listen(14);
                listener.Blocking=false;
                if(visible && !IPAddress.IsLoopback(address.Address))Advert=new ShoreAdvert(address);
            }
            catch{listener.Dispose();throw;}
        }

        public void Send(int channel,byte[] payload)
        {
            if(!links.TryGetValue(channel,out var link) || link.Closing)return;
            try{link.Pipe.Enqueue(payload);}
            catch(InvalidDataException){link.Closing=true;link.Deadline=time;}
        }

        public void Drop(int channel)
        {
            if(!links.TryGetValue(channel,out var link))return;
            link.Closing=true;link.Deadline=time+.75;
        }

        private void Remove(int channel,string reason)
        {
            if(!links.TryGetValue(channel,out var link))return;
            links.Remove(channel);
            link.Socket.Dispose();
            retry=time+1;
            if(!disposed)Lost?.Invoke(channel,reason);
        }

        private void Connect()
        {
            if(links.Count!=0 || time<retry)return;
            try
            {
                if(attempt==null)
                {
                    attempt=CreateSocket();
                    connecting=attempt.BeginConnect(endpoint,null,null);
                    until=time+5;
                }
                if(!connecting.IsCompleted && time<until)return;
                if(!connecting.IsCompleted)throw new SocketException((int)SocketError.TimedOut);
                attempt.EndConnect(connecting);
                links.Add(0,new Link(attempt));
                attempt=null;connecting=null;
                Opened?.Invoke(0);
            }
            catch(SocketException)
            {
                attempt?.Dispose();attempt=null;connecting=null;
                retry=time+1.6;
                Lost?.Invoke(0,"No response from "+Endpoint);
            }
        }

        private void Accept()
        {
            for(int i=0;i<4 && links.Count<15 && listener.Poll(0,SelectMode.SelectRead);i++)
            {
                Socket client;
                try{client=listener.Accept();}
                catch(SocketException){return;}
                int id=++next;
                try{links.Add(id,new Link(client));}
                catch(SocketException){client.Dispose();continue;}
                Opened?.Invoke(id);
            }
        }

        public void Pump(double now)
        {
            if(disposed)return;
            time=now;
            if(Hosting)Accept();else Connect();
            sweep.Clear();sweep.AddRange(links.Keys);
            foreach(int id in sweep)
            {
                if(!links.TryGetValue(id,out var link))continue;
                try
                {
                    Socket socket=link.Socket;
                    int reads=0,packets=0;
                    while(!link.Closing && reads++<12 && socket.Poll(0,SelectMode.SelectRead))
                    {
                        int n=socket.Receive(buffer,0,buffer.Length,SocketFlags.None);
                        if(n==0)throw new EndOfStreamException();
                        link.Pipe.Input(buffer,0,n,payload=>
                        {
                            if(++packets>512)throw new InvalidDataException("Too many messages.");
                            if(!link.Closing)Received?.Invoke(id,payload);
                        });
                    }
                    int writes=0;
                    while(link.Pipe.Queued>0 && writes++<36 && socket.Poll(0,SelectMode.SelectWrite))
                    {
                        var data=link.Pipe.Output();
                        int sent=socket.Send(data.Array,data.Offset,data.Count,SocketFlags.None);
                        if(sent<1)break;
                        link.Pipe.Consume(sent);
                    }
                    if(link.Closing && (link.Pipe.Queued==0 || time>=link.Deadline))Remove(id,"Left the room.");
                }
                catch(SocketException e) when(e.SocketErrorCode is SocketError.WouldBlock or SocketError.IOPending) { }
                catch(Exception e) when(e is SocketException or IOException or InvalidDataException or ObjectDisposedException)
                {
                    Remove(id,"Connection interrupted.");
                }
            }
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            Advert?.Dispose();
            listener?.Dispose();
            attempt?.Dispose();
            foreach(var link in links.Values)link.Socket.Dispose();
            links.Clear();
        }
    }
}
