using System;
using System.Collections.Generic;
using System.IO;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    internal sealed partial class ShoreRoom
    {
        private const int CheckEvery=48,MaxOrders=512,SeatBudget=20000,MaxAhead=3*MaxBatch;
        private enum ActionKind : byte { Order, Surrender, TakeOver, HandBack }
        private readonly struct Entry
        {
            internal readonly int Seat;
            internal readonly ActionKind Action;
            internal readonly ShoreOrder Command;
            internal Entry(int seat,ActionKind action,ShoreOrder command=default)
            {
                Seat=seat;Action=action;Command=command;
            }
        }
        private readonly List<Entry> pending=new();
        private readonly Queue<byte[]> received=new();
        private readonly List<byte[]> history=new();
        private readonly List<ulong> proofs=new();
        private readonly int[] costs=new int[Seats],counts=new int[Seats];
        private int expected,target,verified=-1,activeHumans;
        private double fraction;
        private bool started;
        private double openedAt;
        internal bool Paused { get; private set; }
        internal ShoreObservation[] Observations { get; private set; }
        internal int Turn=>World?.TickNumber??0;
        internal int Backlog=>Math.Max(0,target-Turn);
        internal bool CatchingUp=>!IsHost && (Backlog>3 || received.Count>4);
        internal float Fraction=>(float)Math.Min(1,fraction);
        internal int VerifiedTurn=>verified;
        internal bool CanPlay=>!Watching && Stage==ShoreStage.Playing && Admitted && !CatchingUp && !Paused &&
            World!=null && !World.TribeDefeated((Tribe)Local) && World.StewardOf((Tribe)Local)==ShorePlayer.Human;
        internal event Action BeforeTurn,AfterTurn;
        internal event Action<InfernoOrder> Rejected;

        private void ClearPending()
        {
            pending.Clear();
            Array.Clear(costs,0,costs.Length);
            Array.Clear(counts,0,counts.Length);
        }
        private void ResetMatch()
        {
            if(World!=null)World.Orders.Submit=null;
            World=null;Rules=null;Observations=null;
            history.Clear();proofs.Clear();received.Clear();ClearPending();
            pulses.Clear();
            expected=target=loaded=activeHumans=0;
            fraction=0;verified=-1;started=Paused=false;
            foreach(var peer in peers.Values)
            {
                peer.Ready=false;peer.CheckAt=-1;peer.Cursor=peer.Ack=0;
            }
            Status="";
        }

        internal bool Start()
        {
            if(!Editing || Lobby.Blocker()!=null || Lobby.Watching && (Online || Lobby.Training))return false;
            ResetMatch();
            Rules=Lobby.Freeze();
            sequence++;
            Stage=ShoreStage.Loading;
            openedAt=now;
            foreach(var pair in peers)
                if(pair.Value.Seat>=1 && !pair.Value.Closing)SendStart(pair.Key,false);
            return true;
        }

        private void SendStart(int id,bool resume)
        {
            Send(id,ShoreMessage.Start,w=>
            {
                w.Write(sequence);w.Write(resume);w.Write(Turn);WriteLobby(w,Lobby);
            });
        }

        internal void Attach(IslandSimulation world)
        {
            if(!NeedsWorld || world==null || world.TickNumber!=0 || world.Shores!=Rules)
                throw new InvalidOperationException("The lobby and playfield must use the same match rules.");
            World=world;
            World.SetViewer((Tribe)Local);
            // Use the same seat-zero handoff as the headless match trials.
            // Do this before recording the first simulation checksum.
            if(Watching && !World.SetSteward((Tribe)Local,Lobby.SoloControl))
                throw new InvalidOperationException("Unable to give the first camp to the computer.");
            if(Watching)Observations=ShoreObservation.Track(World);
            World.Orders.Submit=QueueLocal;
            proofs.Add(World.ShoreDigest());
            verified=0;
            if(!IsHost){ReportLoaded();return;}
            // A human who loses their connection during the loading screen
            // still needs a caretaker, even before their first Ready packet.
            loaded=1;
            activeHumans=1;
            for(int i=1;i<Seats;i++)
                if(Rules[i].Player==ShorePlayer.Human)activeHumans|=1<<i;
            foreach(var pair in peers)
                if(pair.Value.CheckAt>=0)CheckLoad(pair.Key,pair.Value);
            TryLaunch();
        }

        private void ReportLoaded()
        {
            expected=Turn;
            received.Clear();ClearPending();
            Send(0,ShoreMessage.Loaded,w=>
            {
                w.Write(sequence);w.Write(Turn);w.Write(proofs[Turn/CheckEvery]);
            });
        }

        private void CheckLoad(int id,Peer peer)
        {
            if(peer.CheckAt<0 || World==null || peer.Seat<1 || peer.Closing)return;
            int at=peer.CheckAt;
            peer.CheckAt=-1;
            if(at>Turn || proofs[at/CheckEvery]!=peer.Proof)
            {
                Reject(id,"The island differs from the host. Check the build version.");
                return;
            }
            peer.Ready=true;
            peer.Cursor=peer.Ack=at;
            loaded|=1<<peer.Seat;
            if(!started && !Lobby.Restoring)activeHumans|=1<<peer.Seat;
            ShareClock();
        }

        private void TryLaunch()
        {
            if(!IsHost || started || World==null || Stage!=ShoreStage.Loading || Rebuilding)return;
            if((loaded&Lobby.PresentMask)!=Lobby.PresentMask)
            {
                if(now-openedAt<90)return;
                foreach(var pair in peers)
                {
                    var peer=pair.Value;
                    if(peer.Seat>0 && !peer.Ready && !peer.Closing)Reject(pair.Key,"The host timed out waiting for your island.");
                }
                return;
            }
            started=true;Stage=ShoreStage.Playing;
            if(!Lobby.Restoring)fraction=0;
            ShareClock();
        }

        internal bool CanRestartSolo=>!Online && World!=null && Stage is ShoreStage.Playing or ShoreStage.Complete;

        // Build from the frozen setup. Neither pending commands, a save
        // replay, elapsed time nor a surrender may cross into the new room.
        internal ShoreRoom RestartSolo()
        {
            if(!CanRestartSolo)throw new InvalidOperationException("Restart requires a solo match.");
            var next=new ShoreRoom(null,Rules[0].Name);
            var draft=next.Lobby;
            draft.Seed=Rules.Seed;
            draft.OpeningOffset=Rules.OpeningOffset;
            draft.Map=Rules.Map;
            draft.Speed=Lobby.Speed;
            draft.Training=Rules.Training;
            draft.SoloControl=Lobby.SoloControl;
            for(int i=0;i<Seats;i++)
            {
                var seat=Rules[i];
                // When a LAN save was opened offline, keep the absent
                // players' camps with the same normal AI that covered them.
                draft.Seats[i]=i>0 && seat.Player==ShorePlayer.Human ? seat.With(player:ShorePlayer.Medium) : seat;
            }
            if(!next.Start())throw new InvalidOperationException("Unable to restart the solo match.");
            return next;
        }

        internal void Rematch()
        {
            if(!IsHost || Rules==null)return;
            ResetMatch();
            Stage=ShoreStage.Lobby;
            restoring=null;
            Lobby.Training=false;
            Lobby.OpeningOffset=(Lobby.OpeningOffset+3)%ShoreRules.OpeningCount;
            Lobby.ResumeTurn=-1;
            Lobby.ResumeDigest=0;
            Array.Clear(reserved,0,Seats);
            Lobby.Changed();
            for(int i=1;i<Seats;i++)
                if(Lobby.Seats[i].Player==ShorePlayer.Human && !Lobby.Present(i))Vacate(i);
            Broadcast(ShoreMessage.Return,w=>WriteLobby(w,Lobby));
        }

        internal void TogglePause()
        {
            if(!IsHost || Stage!=ShoreStage.Playing)return;
            Paused=!Paused;
            ShareClock();
        }

        internal void SetSpeed(int speed)
        {
            if(!IsHost || (uint)speed>2 || speed==Lobby.Speed)return;
            Lobby.Speed=speed;
            if(Editing){Lobby.Changed();ShareLobby();}
            else ShareClock();
        }

        internal void Resign()
        {
            if(!CanPlay)return;
            if(IsHost)RequestSurrender(Local);
            else Send(0,ShoreMessage.Resign,w=>w.Write(sequence));
        }

        private void RequestSurrender(int seat)
        {
            if(Stage!=ShoreStage.Playing || World.TribeDefeated((Tribe)seat) ||
                pending.Exists(p=>p.Action==ActionKind.Surrender && p.Seat==seat))return;
            pending.Add(new Entry(seat,ActionKind.Surrender));
        }

        private void ShareClock()
        {
            if(!IsHost || Rules==null)return;
            Broadcast(ShoreMessage.Clock,w=>
            {
                w.Write(sequence);w.Write(started);w.Write(Paused);w.Write((byte)Lobby.Speed);
                w.Write((byte)Lobby.PresentMask);w.Write((byte)loaded);w.Write(Turn);
                for(int i=0;i<Seats;i++)w.Write((ushort)ping[i]);
            });
        }

        private bool QueueLocal(ShoreOrder input)=>CanPlay && AddOrder(Local,input);
        private bool AddOrder(int seat,ShoreOrder input)
        {
            int cost=6+input.Values.Length*4;
            if(costs[seat]+cost>SeatBudget || counts[seat]>=MaxOrders)return false;
            costs[seat]+=cost;counts[seat]++;
            pending.Add(new Entry(seat,ActionKind.Order,input));
            return true;
        }

        private void FlushInput()
        {
            if(IsHost || pending.Count==0)return;
            if(CanPlay)Send(0,ShoreMessage.Input,w=>
            {
                w.Write(sequence);w.Write(Turn);w.Write((ushort)pending.Count);
                foreach(var item in pending)w.Order(item.Command);
            });
            ClearPending();
        }

        private void ReviewSeats()
        {
            for(int i=1;i<Seats;i++)
            {
                if(Rules[i].Player!=ShorePlayer.Human || World.TribeDefeated((Tribe)i))continue;
                bool playing=(activeHumans&1<<i)!=0;
                if(!Lobby.Present(i))
                {
                    if(!playing || now-awaySince[i]<5)continue;
                    pending.Add(new Entry(i,ActionKind.TakeOver));
                    activeHumans&=~(1<<i);
                    SystemLine(Lobby.Seats[i].Name+" is under computer control.");
                    continue;
                }
                if(playing)continue;
                foreach(var peer in peers.Values)
                {
                    if(peer.Seat!=i || !peer.Ready || peer.Closing || Turn-peer.Ack>6)continue;
                    pending.Add(new Entry(i,ActionKind.HandBack));
                    activeHumans|=1<<i;
                    SystemLine(Lobby.Seats[i].Name+" has control.");
                }
            }
        }

        private void Execute(Entry entry)
        {
            var seat=(Tribe)entry.Seat;
            switch(entry.Action)
            {
                case ActionKind.Order:
                    if(!World.Orders.Resolve(seat,entry.Command) && entry.Seat==Local && !CatchingUp && !Rebuilding)
                        Rejected?.Invoke(entry.Command.Kind);
                    break;
                case ActionKind.Surrender: World.Surrender(seat);break;
                case ActionKind.TakeOver: World.SetSteward(seat,ShorePlayer.Medium);break;
                case ActionKind.HandBack: World.SetSteward(seat,ShorePlayer.Human);break;
            }
        }

        private void Step()
        {
            World.Tick();
            if(Turn%CheckEvery==0)proofs.Add(World.ShoreDigest());
            if(World.SkirmishEnded)Stage=ShoreStage.Complete;
            if(!Rebuilding)AfterTurn?.Invoke();
        }

        private void HostTurn()
        {
            BeforeTurn?.Invoke();
            ReviewSeats();
            foreach(var entry in pending)Execute(entry);
            Step();
            // Solo saves use exactly the same journal as LAN rejoining.
            if(pending.Count==0 && Turn%CheckEvery!=0 && Stage!=ShoreStage.Complete)
            {
                history.Add(new[]{(byte)Turn,(byte)(Turn>>8),(byte)(Turn>>16),(byte)(Turn>>24),(byte)0,(byte)0});
            }
            else
            {
                using var stream=new MemoryStream();
                using var w=new BinaryWriter(stream);
                w.Write(Turn);
                WritePending(w);
                if(Turn%CheckEvery==0 || Stage==ShoreStage.Complete)
                    w.Write(Turn%CheckEvery==0 ? proofs[Turn/CheckEvery] : World.ShoreDigest());
                history.Add(stream.ToArray());
            }
            verified=Turn;
            ClearPending();
        }

        private void WritePending(BinaryWriter w)
        {
            w.Write((ushort)pending.Count);
            foreach(var entry in pending)
            {
                w.Write((byte)entry.Seat);w.Write((byte)entry.Action);
                if(entry.Action==ActionKind.Order)w.Order(entry.Command);
            }
        }

        private Entry ReadEntry(BinaryReader r)
        {
            int seat=r.Index();
            var kind=(ActionKind)r.Index(4);
            Require(Rules[seat].Player==ShorePlayer.Human);
            return new Entry(seat,kind,kind==ActionKind.Order ? r.Order() : default);
        }

        private void GuestTurn(byte[] frame)
        {
            using var r=Reader(frame);
            Require(r.ReadInt32()==Turn+1);
            if(!Rebuilding)BeforeTurn?.Invoke();
            int n=r.ReadUInt16();
            Require(n<=(MaxOrders+2)*Seats);
            for(int i=0;i<n;i++)Execute(ReadEntry(r));
            Step();
            if(Turn%CheckEvery==0 || Stage==ShoreStage.Complete)
            {
                ulong check=Turn%CheckEvery==0 ? proofs[Turn/CheckEvery] : World.ShoreDigest();
                if(check!=r.ReadUInt64())
                {
                    Fail("Out of sync on turn "+Turn+". The host can continue with a computer.");
                    return;
                }
                verified=Turn;
            }
            if(Turn==Lobby.ResumeTurn)
            {
                Require(World.ShoreDigest()==Lobby.ResumeDigest);
                verified=Turn;
            }
            End(r);
        }

        private void StreamTurns()
        {
            if(!Online || !started)return;
            foreach(var pair in peers)
            {
                var peer=pair.Value;
                if(!peer.Ready || peer.Closing || peer.Cursor>=history.Count || peer.Cursor-peer.Ack>=MaxAhead)continue;
                int length=0,first=peer.Cursor;
                int limit=Math.Min(history.Count,Math.Min(peer.Ack+MaxAhead,first+MaxBatch));
                while(peer.Cursor<limit)
                {
                    var frame=history[peer.Cursor];
                    if(length+frame.Length+4>200000)break;
                    length+=frame.Length+4;
                    peer.Cursor++;
                }
                Send(pair.Key,ShoreMessage.Turns,w=>
                {
                    w.Write(sequence);w.Write(history.Count);w.Write((ushort)(peer.Cursor-first));
                    for(int i=first;i<peer.Cursor;i++)
                    {
                        w.Write(history[i].Length);w.Write(history[i]);
                    }
                });
            }
        }

        // Spend spare time on a long replay rather than waiting
        // for the next rendered frame. Elapsed time can change only
        // how many complete frames we consume before pumping again.
        // The original batches still guarantee progress on slow PCs.
        private const int MaxBatch=384;
        private readonly struct ReplayBudget
        {
            private readonly long end;
            private readonly int minimum;

            internal ReplayBudget(int minimum)
            {
                this.minimum=minimum;
                end=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/80;
            }

            internal bool HasTime(int turns)=>turns<minimum ||
                turns<MaxBatch && (turns%8!=0 || System.Diagnostics.Stopwatch.GetTimestamp()<end);
        }

        // The host owns time. Clients may interpolate between turns but
        // never step the world without a complete ordered frame. A returning
        // player consumes recorded turns in bounded batches, including AI
        // handovers, terrain changes and paused commands.
        internal int Advance(double elapsed)
        {
            int from=Turn;
            if(disposed || World==null || Stage==ShoreStage.Failed || !Admitted)return 0;
            if(IsHost)
            {
                if(Rebuilding)RecoverTurns();
                TryLaunch();
                if(Stage==ShoreStage.Playing && !Paused)
                {
                    fraction+=Math.Max(0,Math.Min(.33,elapsed))*IslandSimulation.TicksPerSecond*ShoreLobby.Rate(Lobby.Speed);
                    while(fraction>=1 && Stage==ShoreStage.Playing)
                    {
                        fraction-=1;HostTurn();
                    }
                }
                StreamTurns();
            }
            else if(started)
            {
                try
                {
                    // An early packet must not cut the previous stride short.
                    // Carry sub-frame time across turn boundaries. Wait at the
                    // end of a pose for a late packet, never extrapolate it.
                    bool drain=Paused || CatchingUp;
                    if(!drain)fraction+=Math.Max(0,elapsed)*IslandSimulation.TicksPerSecond*ShoreLobby.Rate(Lobby.Speed);
                    bool replay=CatchingUp;
                    var budget=replay ? new ReplayBudget(72) : default;
                    while(received.Count>0 && Stage==ShoreStage.Playing)
                    {
                        if(replay ? !budget.HasTime(Turn-from) : Turn-from>=4)break;
                        if(!drain && received.Count==1 && fraction<1-1e-8)break;
                        GuestTurn(received.Dequeue());
                        fraction=drain ? 0 : Math.Max(0,fraction-1);
                    }
                    fraction=Math.Min(1,fraction);
                    if(Turn!=from && Stage!=ShoreStage.Failed)
                        Send(0,ShoreMessage.Receipt,w=>{w.Write(sequence);w.Write(Turn);});
                }
                catch(Exception e) when(e is InvalidDataException or EndOfStreamException)
                {
                    Fail("Invalid turn data. Check that everyone has the same build.");
                }
            }
            return Turn-from;
        }
    }
}
