using System;
using System.IO;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    internal sealed partial class ShoreRoom
    {
        private ShoreArchive restoring;
        private readonly string[] reserved=new string[Seats];
        internal bool SavingAllowed=>IsHost && Stage==ShoreStage.Playing && World!=null && restoring==null;
        internal bool Rebuilding=>restoring!=null && Stage==ShoreStage.Loading;

        internal void SaveMatch(string path,string title)
        {
            if(!SavingAllowed || history.Count!=Turn)
                throw new InvalidOperationException("Only the host can save a running match.");
            var passes=new string[Seats];
            for(int i=1;i<Seats;i++)
                passes[i]=tickets[i]==null?reserved[i]:ShoreArchive.Fingerprint(tickets[i]);
            // A paused host can already have orders for the next turn.
            // Keep those separate so the checkpoint does not move forward.
            byte[] nextOrders=null;
            if(pending.Count>0)
            {
                using var buffer=new MemoryStream();
                using var writer=new BinaryWriter(buffer);
                WritePending(writer);
                nextOrders=buffer.ToArray();
            }
            ShoreArchive.Write(path,title,Lobby,history,World.ShoreDigest(),fraction,passes,nextOrders);
        }

        // Start with a fresh room and a new key. The saved teams, seed,
        // player names and camps are immutable up to and during the replay.
        internal void LoadMatch(ShoreArchive archive)
        {
            if(!Editing || Lobby.PresentMask!=1 || archive==null || Online && (archive.Draft.Training || archive.Draft.Watching))
                throw new InvalidOperationException("Load the match before guests join.");
            restoring=archive;
            Lobby=archive.Draft;
            Array.Copy(archive.Passes,reserved,Seats);
            Lobby.Changed();
            if(!Online && !Start())throw new InvalidDataException("Unable to restore the saved teams.");
        }

        private int ReservedSeat(string token,string player)
        {
            // A saved pass can reclaim a seat after the lobby closes. When
            // changing PCs or addresses, use the exact saved name in the
            // host's waiting room. Never replace an already connected guest.
            string hash=ShoreArchive.Fingerprint(token);
            if(hash.Length>0)
                for(int i=1;i<Seats;i++)
                    if(Lobby.Seats[i].Player==ShorePlayer.Human && tickets[i]==null &&
                        !Lobby.Present(i) && reserved[i]==hash)return i;
            if(Editing)
                for(int i=1;i<Seats;i++)
                    if(Lobby.Seats[i].Player==ShorePlayer.Human && !Lobby.Present(i) &&
                        string.Equals(Lobby.Seats[i].Name,player,StringComparison.OrdinalIgnoreCase))return i;
            return -1;
        }

        private void RestorePending(byte[] nextOrders)
        {
            if(nextOrders==null)return;
            using var r=Reader(nextOrders);
            int n=r.ReadUInt16();
            Require(n>0 && n<=(MaxOrders+1)*Seats && pending.Count==0);
            for(int i=0;i<n;i++)
            {
                var entry=ReadEntry(r);
                if(entry.Action==ActionKind.Order)Require(AddOrder(entry.Seat,entry.Command));
                else
                {
                    // Takeovers and handbacks are only generated inside HostTurn.
                    Require(entry.Action==ActionKind.Surrender &&
                        !pending.Exists(p=>p.Action==ActionKind.Surrender && p.Seat==entry.Seat));
                    pending.Add(entry);
                }
            }
            End(r);
        }

        private void RecoverTurns()
        {
            // A bounded amount of simulation per frame leaves room for
            // keepalives, progress feedback and cancellation on long games.
            try
            {
                var budget=new ReplayBudget(96);
                int from=Turn;
                while(Turn<restoring.Turn && budget.HasTime(Turn-from))
                {
                    byte[] frame=restoring.Frame(Turn+1);
                    GuestTurn(frame);
                    if(Stage==ShoreStage.Failed)return;
                    Require(!World.SkirmishEnded);
                    history.Add(frame);
                }
                if(Turn!=restoring.Turn)return;
                Require(World.ShoreDigest()==Lobby.ResumeDigest);
                RestorePending(restoring.NextOrders);
                fraction=restoring.Fraction;
                restoring=null;
                verified=Turn;
                Paused=true;
                activeHumans=1;
                for(int i=1;i<Seats;i++)
                {
                    if(Rules[i].Player!=ShorePlayer.Human)continue;
                    if(World.StewardOf((Tribe)i)==ShorePlayer.Human)activeHumans|=1<<i;
                    if(!Lobby.Present(i))awaySince[i]=now-5;
                }
                openedAt=now;
            }
            catch(Exception e) when(ShoreArchive.IsSaveError(e))
            {
                Fail("Could not verify the saved match at turn "+Turn+". Use the same build or another slot.");
            }
        }
    }
}
