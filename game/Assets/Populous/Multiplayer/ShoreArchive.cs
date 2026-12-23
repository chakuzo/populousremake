using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using static PopulousRemake.ShorePackets;

namespace PopulousRemake
{
    // Store the same ordered commands and periodic proofs used for guest
    // catch-up. There is no separate world serializer to fall behind the game.
    // A save never carries the room key, a usable seat ticket or chat.
    internal sealed class ShoreArchive
    {
        private const int Magic=0x33565345,MaxBytes=32*1024*1024,SealLength=32;
        internal const int MaxTurns=24*60*60*IslandSimulation.TicksPerSecond;
        internal const int Slots=6;
        internal readonly string Title;
        internal readonly DateTime Saved;
        internal readonly bool Previous;
        internal readonly double Fraction;
        internal readonly ShoreLobby Draft;
        internal readonly ShoreRules Rules;
        internal readonly string[] Passes;
        internal readonly byte[] NextOrders;
        private readonly Dictionary<int,byte[]> records;
        internal int Turn=>Draft.ResumeTurn;

        private ShoreArchive(string title,DateTime stamp,bool previous,double fraction,ShoreLobby draft,string[] passes,Dictionary<int,byte[]> records,byte[] nextOrders)
        {
            Title=title;Saved=stamp;Previous=previous;Fraction=fraction;Draft=draft;Passes=passes;this.records=records;
            Rules=draft.Freeze();NextOrders=nextOrders;
        }

        internal byte[] Frame(int turn)
        {
            Require(records!=null && turn>=1 && turn<=Turn);
            if(records.TryGetValue(turn,out var frame))return frame;
            // Turn number and a zero order count. Shape matches HostTurn.
            return new[]{(byte)turn,(byte)(turn>>8),(byte)(turn>>16),(byte)(turn>>24),(byte)0,(byte)0};
        }

        internal static string SaveFolder(string root)
        {
            // Existing profiles keep their saves, backups and LAN reconnect tickets together.
            string legacy=Path.Combine(root,"Eight Shores");
            string current=Path.Combine(root,"Skirmish");
            return Directory.Exists(legacy) && !Directory.Exists(current)?legacy:current;
        }

        internal static string Location(string folder,int slot)
        {
            if(slot<1 || slot>Slots)throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(folder,"Match-"+slot+".shores");
        }

        internal static string Fingerprint(string token)
        {
            if(!Guid.TryParseExact(token,"N",out var id))return "";
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(id.ToByteArray())).Replace("-","");
        }

        internal static void Write(string path,string title,ShoreLobby draft,IReadOnlyList<byte[]> history,
            ulong digest,double fraction,string[] passes,byte[] nextOrders)
        {
            if(history.Count>MaxTurns)throw new InvalidDataException("This match is longer than 24 hours.");
            using var bytes=new MemoryStream();
            using var w=new BinaryWriter(bytes);
            w.Write(Magic);w.Write(ShorePackets.Version);
            w.Label(ShoreRules.Tidy(title,32));
            w.Write(DateTime.UtcNow.Ticks);
            w.Write(history.Count);
            w.Write(digest);
            w.Write(fraction);
            WriteLobby(w,draft);
            // Offline viewing is part of the save, never a LAN option.
            w.Write((byte)draft.SoloControl);
            for(int i=1;i<ShoreRules.Seats;i++)w.Label(passes[i]);
            // One format for both a turn boundary and a paused queue.
            int pending=nextOrders?.Length??0;
            Require(pending<=200000);
            w.Write(pending);
            if(pending>0)w.Write(nextOrders);
            foreach(var frame in history)
            {
                if(frame.Length==6)continue;
                if(bytes.Length+frame.Length+8+SealLength>MaxBytes)
                    throw new InvalidDataException("This match exceeds the 32 MB save limit.");
                w.Write(frame.Length);
                w.Write(frame);
            }
            w.Write(0);
            using var sha=SHA256.Create();
            w.Write(sha.ComputeHash(bytes.GetBuffer(),0,(int)bytes.Length));

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    bytes.WriteTo(file);
                    file.Flush(true);
                }
                // Leave a known good previous file even if the current slot
                // was recovered from a corrupt primary on the last launch.
                if(File.Exists(path))
                {
                    bool usable;
                    try { Decode(path,false,false);usable=true; }
                    catch(Exception e) when(IsSaveError(e)){usable=false;}
                    File.Replace(temp,path,usable ? path+".bak" : null);
                }
                else File.Move(temp,path);
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }

        internal static bool IsSaveError(Exception error)=>error is IOException or UnauthorizedAccessException
            or ArgumentException or InvalidDataException or NotSupportedException;

        internal static ShoreArchive Read(string path,bool summary=false)
        {
            try {return Decode(path,false,summary);}
            catch(Exception e) when(IsSaveError(e))
            {
                if(!File.Exists(path+".bak"))throw;
                return Decode(path+".bak",true,summary);
            }
        }

        private static ShoreArchive Decode(string path,bool previous,bool summary)
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length<SealLength+30 || stream.Length>MaxBytes)
                throw new InvalidDataException("Incomplete or oversized save.");
            using var reader=new BinaryReader(stream);
            byte[] data=reader.ReadBytes((int)stream.Length-SealLength);
            using var sha=SHA256.Create();
            foreach(byte b in sha.ComputeHash(data))
                if(reader.ReadByte()!=b)throw new InvalidDataException("The saved match is damaged.");
            using var r=Reader(data);
            if(r.ReadInt32()!=Magic || r.ReadInt32()!=ShorePackets.Version)
                throw new InvalidDataException("Open this save with the build that created it. Start a new match here.");
            string title=r.Label(32);
            var stamp=new DateTime(r.ReadInt64(),DateTimeKind.Utc);
            int turn=r.ReadInt32();
            Require(turn>=0 && turn<=MaxTurns);
            ulong digest=r.ReadUInt64();
            double fraction=r.ReadDouble();
            Require(fraction>=0 && fraction<1);
            var draft=ReadLobby(r);
            draft.SoloControl=(ShorePlayer)r.Index((int)ShorePlayer.Brutal+1);
            Require(draft.SoloControl>=ShorePlayer.Human);
            if(draft.Watching)
            {
                Require(!draft.Training);
                for(int i=1;i<ShoreRules.Seats;i++)Require(draft.Seats[i].Player!=ShorePlayer.Human);
            }
            draft.ResumeTurn=turn;draft.ResumeDigest=digest;
            draft.ReadyMask=0;draft.PresentMask=1;
            var passes=new string[ShoreRules.Seats];
            for(int i=1;i<passes.Length;i++)
            {
                passes[i]=r.Label(64);
                Require(passes[i].Length is 0 or 64);
            }
            byte[] nextOrders=null;
            int pending=r.ReadInt32();
            Require(pending>=0 && pending<=200000 && pending<=data.Length-r.BaseStream.Position);
            if(summary)r.BaseStream.Position+=pending;
            else if(pending>0)nextOrders=r.ReadBytes(pending);
            var records=summary?null:new Dictionary<int,byte[]>();
            int last=0;
            while(true)
            {
                int size=r.ReadInt32();
                if(size==0)break;
                Require(size>6 && size<=200000 && size<=data.Length-r.BaseStream.Position);
                int at=BitConverter.ToInt32(data,(int)r.BaseStream.Position);
                Require(at>last && at<=turn);
                if(summary)r.BaseStream.Position+=size;
                else records.Add(at,r.ReadBytes(size));
                last=at;
            }
            End(r);
            return new ShoreArchive(title,stamp,previous,fraction,draft,passes,records,nextOrders);
        }
    }
}
