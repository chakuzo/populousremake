using System;
using System.Collections.Generic;
using System.IO;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    internal sealed partial class ShoreRoom : IDisposable
    {
        internal const int ChatLimit=128;
        private const int Seats=ShoreRules.Seats;
        private const double Timeout=14;
        private readonly IShoreWire wire;
        private readonly string name,key;
        private readonly string[] tickets=new string[Seats];
        private readonly double[] awaySince=new double[Seats];
        private readonly int[] ping=new int[Seats];
        private readonly List<ShoreLine> messages=new();
        private readonly List<ShorePulse> pulses=new();
        private readonly Dictionary<int,Peer> peers=new();
        private readonly List<int> expired=new();
        private bool disposed,hello;
        private double now,lastPulse,joiningSince=-1,lastMap;
        private int sequence,loaded;
        private string ticket="",returnPass="";
        internal string PlayerName=>name;
        internal string SeatTicket=>ticket;
        internal event Action<string> TicketIssued;

        // A newly launched guest has no local turns. Authenticate the old seat
        // while reporting a fresh island, so the host replays from turn zero.
        internal void PresentTicket(string pass)
        {
            if(!IsHost && !hello && sequence==0 && Guid.TryParseExact(pass,"N",out var id))
                returnPass=id.ToString("N");
        }
        private sealed class Peer
        {
            internal int Seat=-1;
            internal double Seen,Sent,Talk,Map;
            internal bool Ready,Closing;
            internal int Cursor,Ack,Ping;
            internal int CheckAt=-1;
            internal ulong Proof;
        }

        internal ShoreLobby Lobby { get; private set; }
        internal ShoreRules Rules { get; private set; }
        internal ShoreStage Stage { get; private set; }
        internal IslandSimulation World { get; private set; }
        internal bool IsHost=>wire==null || wire.Hosting;
        internal bool Online=>wire!=null;
        internal bool Private=>key.Length>0;
        internal bool ListingUnavailable=>wire is ShoreWire source && source.Advert?.Unavailable==true;
        internal int Local { get; private set; }
        internal bool Admitted=>IsHost || hello;
        internal bool Reconnecting=>!Admitted && ticket.Length>0 && Stage!=ShoreStage.Failed;
        internal bool NeedsWorld=>Stage==ShoreStage.Loading && World==null && Rules!=null;
        internal bool Loaded(int i)=>(loaded&1<<i)!=0;
        internal int Ping(int i)=>ping[i];
        internal string Address=>wire?.Endpoint??"Solo";
        internal string Status { get; private set; }="";
        internal IReadOnlyList<ShoreLine> Messages=>messages;
        internal int MessageRevision {get;private set;}
        internal IReadOnlyList<ShorePulse> Pulses=>pulses;
        internal int MapRevision=>sequence;
        internal event Action<ShorePulse> Pulsed;

        internal static ShoreRoom TrainingMatch(string playerName)
        {
            var room=new ShoreRoom(null,playerName);
            room.Lobby.Map=ShoreMap.Classic;
            room.Lobby.Training=true;
            room.Fill(ShorePlayer.Medium);
            if(!room.Start())throw new InvalidOperationException("Unable to set up the training island.");
            return room;
        }

        internal ShoreRoom(IShoreWire connection,string playerName,string roomKey="")
        {
            wire=connection;
            name=ShoreRules.Tidy(playerName);
            if(name.Length==0)name="Player";
            key=ShoreRules.Tidy(roomKey,24);
            Lobby=new ShoreLobby(name,Online);
            Stage=IsHost ? ShoreStage.Lobby : ShoreStage.Joining;
            Local=IsHost ? 0 : -1;
            if(!IsHost)Status="Connecting to "+Address;
            if(wire==null)return;
            wire.Opened+=Connected;
            wire.Received+=Received;
            wire.Lost+=Disconnected;
        }

        private bool Editing=>IsHost && Stage==ShoreStage.Lobby;
        private void Send(int id,ShoreMessage kind,Action<BinaryWriter> write=null)=>wire?.Send(id,Make(kind,write));
        private void Broadcast(ShoreMessage kind,Action<BinaryWriter> write=null)
        {
            if(peers.Count==0)return;
            byte[] payload=Make(kind,write);
            foreach(var pair in peers)
                if(pair.Value.Seat>=0 && !pair.Value.Closing)wire.Send(pair.Key,payload);
        }
        private void ShareLobby()=>Broadcast(ShoreMessage.Lobby,w=>WriteLobby(w,Lobby));

        internal bool Watching=>!Online && Lobby.Watching;

        internal bool SetSoloControl(ShorePlayer control)
        {
            if(Online || !Editing || Lobby.Restoring || Lobby.Training ||
                control is <ShorePlayer.Human or >ShorePlayer.Brutal)return false;
            if(Lobby.SoloControl==control)return true;
            Lobby.SoloControl=control;
            Lobby.Changed();
            return true;
        }

        internal bool SetSlot(int index,ShorePlayer player)
        {
            if(!Editing || Lobby.Restoring || !Lobby.Slot(index,player,Online))return false;
            ShareLobby();
            return true;
        }

        internal void Fill(ShorePlayer player)
        {
            if(!Editing || Lobby.Restoring)return;
            for(int i=1;i<Seats;i++)
                if(!Lobby.Seats[i].Active)Lobby.Slot(i,player,Online);
            ShareLobby();
        }
        internal void Arrange(int sides)
        {
            if(!Editing || Lobby.Restoring)return;
            Lobby.Arrange(sides);
            ShareLobby();
        }
        internal bool SetMap(ShoreMap map)
        {
            if (!Editing || Lobby.Restoring || !Lobby.SetMap(map,Online)) return false;
            ShareLobby();
            return true;
        }

        internal void SetSeed(int seed)
        {
            if(!Editing || Lobby.Restoring || seed is <1 or >999999 || seed==Lobby.Seed)return;
            Lobby.Seed=seed;Lobby.Changed();
            ShareLobby();
        }

        internal void Pick(int index,ShorePick field,int value)
        {
            if(Stage!=ShoreStage.Lobby || !Admitted || !Lobby.CanPick(Local,index,field,value))return;
            if(IsHost)
            {
                if(Lobby.Pick(Local,index,field,value))ShareLobby();
            }
            else
                Send(0,ShoreMessage.Choose,w=>{w.Write((byte)field);w.Write((byte)value);});
        }

        internal void Ready(bool ready)
        {
            if(!IsHost && Admitted && Stage==ShoreStage.Lobby)
                Send(0,ShoreMessage.Ready,w=>{w.Write(Lobby.Revision);w.Write(ready);});
        }

        internal void Eject(int index)
        {
            if(!Editing || index<=0 || index>=Seats || Lobby.Seats[index].Player!=ShorePlayer.Human)return;
            foreach(var pair in peers)
                if(pair.Value.Seat==index)
                {
                    pair.Value.Seat=-1;
                    Reject(pair.Key,"The host removed you from the room.");
                }
            Vacate(index);
        }

        private void Vacate(int seat)
        {
            string player=Lobby.Seats[seat].Name;
            tickets[seat]=null;
            Lobby.PresentMask&=~(1<<seat);
            reserved[seat]=null;
            if(!Lobby.Restoring)Lobby.Seats[seat]=Lobby.Seats[seat].With(player:ShorePlayer.Open,name:"");
            Lobby.Changed();
            ShareLobby();
            SystemLine(player+" left.");
        }

        private void Connected(int id)
        {
            peers[id]=new Peer{Seen=now,Talk=-10,Map=-10};
            if(!IsHost)Send(id,ShoreMessage.Join,w=>
            {
                w.Write(ShorePackets.Version);w.Label(name);w.Label(key);w.Label(ticket.Length>0?ticket:returnPass);w.Write(sequence);
            });
        }

        private void Disconnected(int id,string reason)
        {
            if(disposed || Stage==ShoreStage.Failed)return;
            if(!peers.TryGetValue(id,out var peer))
            {
                if(!IsHost)Status=reason;
                return;
            }
            peers.Remove(id);
            if(IsHost)
            {
                int i=peer.Seat;
                if(i<1)return;
                Lobby.PresentMask&=~(1<<i);
                Lobby.ReadyMask&=~(1<<i);
                loaded&=~(1<<i);
                awaySince[i]=now;
                ping[i]=0;
                if(Stage==ShoreStage.Lobby)
                {
                    if(peer.Closing){Vacate(i);return;}
                    ShareLobby();
                }
                else ShareClock();
                SystemLine(Lobby.Seats[i].Name+" lost connection.");
            }
            else
            {
                if(hello)joiningSince=now;
                hello=false;
                ClearPending();received.Clear();
                Status=ticket.Length==0 ? "Looking for "+Address : "Lost connection. Rejoining "+Address;
            }
        }

        private void Reject(int id,string reason)
        {
            Send(id,ShoreMessage.Refuse,w=>w.Label(reason));
            if(peers.TryGetValue(id,out var peer))peer.Closing=true;
            wire.Drop(id);
        }

        private void Admit(int id,Peer peer,BinaryReader r)
        {
            Require(peer.Seat<0);
            if(r.ReadInt32()!=ShorePackets.Version){Reject(id,"Your game versions differ. Use the same ZIP as the host.");return;}
            string player=r.Label(),phrase=r.Label(24),token=r.Label(32);
            int previous=r.ReadInt32();
            End(r);
            if(key!=phrase){Reject(id,"Incorrect room key.");return;}
            if(player.Length==0){Reject(id,"Enter a name to join.");return;}
            int seat=token.Length==32 ? Array.IndexOf(tickets,token) : -1;
            bool resume=seat>=1;
            if(resume && Lobby.Present(seat))
            {
                if(previous==0)
                {
                    Reject(id,"Your seat is still connected. Wait for the host to show you as away and try again.");
                    return;
                }
                // The original TCP connection can take longer than the
                // returning connection to report a lost wireless link.
                foreach(var link in peers)
                    if(link.Value.Seat==seat)
                    {
                        link.Value.Seat=-1;link.Value.Closing=true;
                        wire.Drop(link.Key);
                    }
            }
            if(!resume && Lobby.Restoring)
            {
                seat=ReservedSeat(token,player);
                if(seat<1)
                {
                    Reject(id,Editing?"This save has no free seat for that name. Enter your saved player name.":
                        "This match is reserved for the saved players. Check your name and address.");
                    return;
                }
                tickets[seat]=Guid.NewGuid().ToString("N");
                reserved[seat]=null;
                Lobby.ReadyMask&=~(1<<seat);
            }
            else if(!resume)
            {
                if(!Editing){Reject(id,"This battle has already started.");return;}
                seat=Lobby.OpenSeat;
                if(seat<1){Reject(id,"No open player seats.");return;}
                tickets[seat]=Guid.NewGuid().ToString("N");
                Lobby.Seats[seat]=Lobby.Seats[seat].With(player:ShorePlayer.Human,name:Lobby.UniqueName(player));
                Lobby.Changed();
            }
            peer.Seat=seat;
            Lobby.PresentMask|=1<<seat;
            awaySince[seat]=0;
            Send(id,ShoreMessage.Admit,w=>
            {
                w.Write((byte)seat);w.Label(tickets[seat]);
                w.Write(Stage==ShoreStage.Lobby);w.Write(sequence);
            });
            ShareLobby();
            if(!Editing)
            {
                loaded&=~(1<<seat);
                SendStart(id,resume && previous==sequence);
            }
            SystemLine(Lobby.Seats[seat].Name+(resume ? " rejoined." : " joined."));
        }

        private void AddLine(int author,string message,bool team)
        {
            MessageRevision++;
            if(messages.Count>=72)messages.RemoveAt(0);
            messages.Add(new ShoreLine(author,author<0?"":Lobby.Seats[author].Name,message,team,now));
        }
        private bool Allied(int a,int b)=>Rules!=null && (uint)a<Seats && (uint)b<Seats &&
            Rules.Allies((Tribe)a,(Tribe)b);

        private void DeliverText(int sender,string text,bool team)
        {
            if(text.Length==0 || team && Rules==null)return;
            if(!team || Allied(sender,Local))AddLine(sender,text,team);
            if(!Online)return;
            var data=Make(ShoreMessage.Text,w=>{w.Write((sbyte)sender);w.Write(team);w.Label(text);});
            foreach(var pair in peers)
            {
                int to=pair.Value.Seat;
                if(to>=0 && (!team || Allied(sender,to)))wire.Send(pair.Key,data);
            }
        }

        private void SystemLine(string text)=>DeliverText(-1,text,false);
        internal bool Chat(string raw,bool team=false)
        {
            string text=ShoreRules.Tidy(raw,ChatLimit);
            if(!Admitted || text.Length==0 || team && Rules==null)return false;
            if(IsHost)DeliverText(0,text,team);
            else Send(0,ShoreMessage.Text,w=>{w.Write(team);w.Label(text);});
            return true;
        }

        private void Mark(int author,int x,int z)
        {
            var pulse=new ShorePulse(author,x,z,now);
            if(pulses.Count>=16)pulses.RemoveAt(0);
            pulses.Add(pulse);
            Pulsed?.Invoke(pulse);
        }

        private void RouteMark(int from,int x,int z)
        {
            if(Rules==null || Stage!=ShoreStage.Playing)return;
            if(Allied(from,0))Mark(from,x,z);
            foreach(var pair in peers)
                if(Allied(from,pair.Value.Seat))Send(pair.Key,ShoreMessage.Map,w=>
                {
                    w.Write((byte)from);w.Write((ushort)x);w.Write((ushort)z);
                });
        }
        internal void MarkMap(int x,int z)
        {
            if(!Admitted || Stage!=ShoreStage.Playing || (uint)x>=Lobby.Map.Size || (uint)z>=Lobby.Map.Size ||
                now<lastMap)return;
            lastMap=now+.55;
            if(IsHost)RouteMark(0,x,z);else Send(0,ShoreMessage.Map,w=>{w.Write((ushort)x);w.Write((ushort)z);});
        }

        private void Fail(string reason)
        {
            Status=reason;Stage=ShoreStage.Failed;
            wire?.Dispose();
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            if(World!=null)World.Orders.Submit=null;
            if(wire==null)return;
            if(Stage!=ShoreStage.Failed)
            {
                if(IsHost)Broadcast(ShoreMessage.Exit);
                else if(hello)Send(0,ShoreMessage.Exit);
                try{wire.Pump(now);}catch(Exception e) when(e is IOException or System.Net.Sockets.SocketException) { }
            }
            wire.Dispose();
        }
    }
}
