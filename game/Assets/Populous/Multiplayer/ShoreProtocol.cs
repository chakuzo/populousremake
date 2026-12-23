using System;
using System.IO;
using System.Net.Sockets;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    internal sealed partial class ShoreRoom
    {
        private void Received(int id,byte[] message)
        {
            if(disposed || Stage==ShoreStage.Failed || !peers.TryGetValue(id,out var peer) || peer.Closing)return;
            try
            {
                using var r=Reader(message);
                var kind=(ShoreMessage)r.ReadByte();
                peer.Seen=now;
                if(IsHost)HostMessage(id,peer,kind,r);
                else GuestMessage(kind,r);
            }
            catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or OverflowException)
            {
                if(IsHost)Reject(id,"Unrecognised LAN input. Check the build version.");
                else Fail("The host sent an incompatible LAN message.");
            }
        }

        private void HostMessage(int id,Peer peer,ShoreMessage kind,BinaryReader r)
        {
            if(kind==ShoreMessage.Join){Admit(id,peer,r);return;}
            int seat=peer.Seat;
            Require(seat>=1);
            switch(kind)
            {
                case ShoreMessage.Exit:
                    End(r);
                    peer.Closing=true;
                    wire.Drop(id);
                    break;
                case ShoreMessage.Choose:
                {
                    var field=(ShorePick)r.Index(3);
                    int value=r.Index(field==ShorePick.Team ? Seats+1 : Seats);End(r);
                    if(Editing && Lobby.Pick(seat,seat,field,value))ShareLobby();
                    break;
                }
                case ShoreMessage.Ready:
                {
                    int revision=r.ReadInt32();
                    bool ready=r.Flag();End(r);
                    if(!Editing || revision!=Lobby.Revision)break;
                    if(ready)Lobby.ReadyMask|=1<<seat;
                    else Lobby.ReadyMask&=~(1<<seat);
                    ShareLobby();
                    break;
                }
                case ShoreMessage.Text:
                {
                    bool team=r.Flag();
                    string text=r.Label(ChatLimit);End(r);
                    if(now-peer.Talk>=.2){peer.Talk=now;DeliverText(seat,text,team);}
                    break;
                }
                case ShoreMessage.Map:
                {
                    int x=r.Coordinate(Lobby.Map.Size),z=r.Coordinate(Lobby.Map.Size);End(r);
                    if(now-peer.Map>=.5){peer.Map=now;RouteMark(seat,x,z);}
                    break;
                }
                case ShoreMessage.Pong:
                    if(r.ReadInt32()==peer.Ping)ping[seat]=(int)Math.Min(65535,Math.Max(1,(now-peer.Sent)*1000));
                    End(r);break;
                case ShoreMessage.Loaded:
                    if(r.ReadInt32()!=sequence || Rules==null)break;
                    Require(!peer.Ready);
                    peer.CheckAt=r.ReadInt32();
                    peer.Proof=r.ReadUInt64();End(r);
                    Require(peer.CheckAt>=0 && peer.CheckAt<=Turn);
                    CheckLoad(id,peer);
                    break;
                case ShoreMessage.Input:
                {
                    if(r.ReadInt32()!=sequence || !peer.Ready || Stage!=ShoreStage.Playing ||
                        Paused || (activeHumans&1<<seat)==0)break;
                    int from=r.ReadInt32(),n=r.ReadUInt16();
                    Require(n>0 && n<=MaxOrders);
                    if(from<Math.Max(0,Turn-96) || from>Turn)break;
                    var batch=new ShoreOrder[n];
                    for(int i=0;i<n;i++)batch[i]=r.Order();
                    End(r);
                    for(int i=0;i<n;i++)AddOrder(seat,batch[i]);
                    break;
                }
                case ShoreMessage.Resign:
                    if(r.ReadInt32()==sequence && peer.Ready && (activeHumans&1<<seat)!=0)RequestSurrender(seat);
                    End(r);break;
                case ShoreMessage.Receipt:
                {
                    if(r.ReadInt32()!=sequence || !peer.Ready)break;
                    int ack=r.ReadInt32();End(r);
                    Require(ack>=peer.Ack && ack<=peer.Cursor);
                    peer.Ack=ack;
                    break;
                }
                default: throw new InvalidDataException();
            }
        }

        private void GuestMessage(ShoreMessage kind,BinaryReader r)
        {
            if(kind==ShoreMessage.Refuse)
            {
                string reason=r.Label(ChatLimit);End(r);Fail(reason);return;
            }
            if(kind==ShoreMessage.Admit)
            {
                Require(!hello);
                Local=r.Index();ticket=r.Label(32);
                Require(Local>0 && ticket.Length==32);
                bool waiting=r.Flag();sequence=r.ReadInt32();End(r);
                hello=true;Status="";joiningSince=-1;
                if(returnPass!=ticket)TicketIssued?.Invoke(ticket);
                returnPass=ticket;
                if(waiting){ResetMatch();Stage=ShoreStage.Lobby;}
                return;
            }
            Require(hello);
            switch(kind)
            {
                case ShoreMessage.Exit: Fail("The host closed the room.");break;
                case ShoreMessage.Lobby:
                    Lobby=ReadLobby(r);Require(!Lobby.Training);End(r);
                    break;
                case ShoreMessage.Return:
                    ResetMatch();
                    Lobby=ReadLobby(r);Require(!Lobby.Training);End(r);
                    Stage=ShoreStage.Lobby;
                    break;
                case ShoreMessage.Text:
                {
                    int sender=r.ReadSByte();Require(sender>=-1 && sender<Seats);
                    bool team=r.Flag();
                    string text=r.Label(ChatLimit);End(r);
                    if(!team || Allied(sender,Local))AddLine(sender,text,team);
                    break;
                }
                case ShoreMessage.Map:
                {
                    int author=r.Index(),x=r.Coordinate(Lobby.Map.Size),z=r.Coordinate(Lobby.Map.Size);End(r);
                    if(Allied(author,Local))Mark(author,x,z);
                    break;
                }
                case ShoreMessage.Ping:
                {
                    int token=r.ReadInt32();End(r);
                    Send(0,ShoreMessage.Pong,w=>w.Write(token));
                    break;
                }
                case ShoreMessage.Start:
                {
                    int next=r.ReadInt32();bool resume=r.Flag();int end=r.ReadInt32();
                    var draft=ReadLobby(r);Require(!draft.Training);End(r);
                    Require(next>0 && end>=0 && draft.Seats[Local].Player==ShorePlayer.Human);
                    bool keep=resume && World!=null && next==sequence && Turn<=end;
                    if(!keep)ResetMatch();
                    sequence=next;
                    Lobby=draft;target=end;started=false;Stage=ShoreStage.Loading;
                    if(keep)ReportLoaded();
                    else Rules=Lobby.Freeze();
                    break;
                }
                case ShoreMessage.Clock:
                {
                    if(r.ReadInt32()!=sequence || Rules==null)break;
                    started=r.Flag();Paused=r.Flag();Lobby.Speed=r.Index(3);
                    Lobby.PresentMask=r.ReadByte();loaded=r.ReadByte();target=r.ReadInt32();
                    for(int i=0;i<Seats;i++)ping[i]=r.ReadUInt16();
                    End(r);
                    if(started && World!=null && Loaded(Local))
                        Stage=World.SkirmishEnded ? ShoreStage.Complete : ShoreStage.Playing;
                    break;
                }
                case ShoreMessage.Turns:
                {
                    if(r.ReadInt32()!=sequence)break;
                    Require(started && World!=null);
                    target=r.ReadInt32();
                    int n=r.ReadUInt16();
                    Require(n>0 && n<=MaxBatch && received.Count+n<=MaxAhead && (long)expected+n<=target);
                    for(int i=0;i<n;i++)
                    {
                        int size=r.ReadInt32();
                        Require(size>=6 && size<=200000 && size<=r.BaseStream.Length-r.BaseStream.Position);
                        var frame=r.ReadBytes(size);
                        Require(BitConverter.ToInt32(frame,0)==++expected);
                        received.Enqueue(frame);
                    }
                    End(r);
                    break;
                }
                default: throw new InvalidDataException();
            }
        }

        internal void Pump(double seconds)
        {
            if(disposed || Stage==ShoreStage.Failed)return;
            now=seconds;
            pulses.RemoveAll(p=>now-p.Time>4);
            if(wire==null)return;
            if(!IsHost && !hello && joiningSince<0)joiningSince=now;
            if(Editing && wire is ShoreWire source)source.Advert?.Announce(Lobby,Private,now);
            FlushInput();
            try{wire.Pump(now);}
            catch(Exception e) when(e is SocketException or IOException or ObjectDisposedException)
            {
                Fail("The network adapter stopped responding.");return;
            }
            if(Stage==ShoreStage.Failed)return;
            if(!IsHost && !hello && now-joiningSince>(ticket.Length>0 ? 120 : 12))
            {
                Fail(ticket.Length==0 ? "No reply. Check the address and that the host has a room open." :
                    "Could not reconnect to the host.");return;
            }
            bool pulse=now>=lastPulse;
            expired.Clear();
            foreach(var pair in peers)
            {
                var peer=pair.Value;
                if(peer.Closing)continue;
                double limit=Stage==ShoreStage.Loading ? 95 : Timeout;
                if(now-peer.Seen>limit){expired.Add(pair.Key);continue;}
                if(!pulse || !IsHost || peer.Seat<1)continue;
                peer.Ping++;
                peer.Sent=now;
                Send(pair.Key,ShoreMessage.Ping,w=>w.Write(peer.Ping));
            }
            foreach(int id in expired)wire.Drop(id);
            if(!pulse)return;
            lastPulse=now+1.5;
            if(IsHost)
            {
                if(Editing)
                {
                    for(int i=1;i<Seats;i++)
                        if(!Lobby.Restoring && Lobby.Seats[i].Player==ShorePlayer.Human && !Lobby.Present(i) && now-awaySince[i]>15)Vacate(i);
                }
                else ShareClock();
            }
        }
    }
}
