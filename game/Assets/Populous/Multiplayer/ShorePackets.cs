using System;
using System.IO;
using System.Text;

namespace PopulousRemake
{
    internal enum ShoreMessage : byte
    {
        Join=1, Admit, Refuse, Lobby, Choose, Ready, Text, Ping, Pong, Map,
        Start, Loaded, Clock, Input, Turns, Receipt, Return, Resign, Exit, Beacon
    }

    internal static class ShorePackets
    {
        internal const int Version=0x53480012;
        private static readonly UTF8Encoding Utf8=new(false,true);
        internal static byte[] Make(ShoreMessage kind,Action<BinaryWriter> body=null)
        {
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream,Utf8,true);
            writer.Write((byte)kind);
            body?.Invoke(writer);
            return stream.ToArray();
        }

        internal static BinaryReader Reader(byte[] data)=>new(new MemoryStream(data,false),Utf8);
        internal static void Require(bool ok)
        {
            if(!ok)throw new InvalidDataException("Invalid or incompatible LAN message.");
        }

        internal static void End(BinaryReader r)=>Require(r.BaseStream.Position==r.BaseStream.Length);
        internal static bool Flag(this BinaryReader r)
        {
            byte value=r.ReadByte(); Require(value<=1);
            return value==1;
        }
        internal static int Index(this BinaryReader r,int count=ShoreRules.Seats)
        {
            int index=r.ReadByte();
            Require(index<count);
            return index;
        }
        internal static int Coordinate(this BinaryReader r,int size)
        {
            int value=r.ReadUInt16();
            Require(value<size);
            return value;
        }
        internal static void Label(this BinaryWriter w,string value)
        {
            var bytes=Utf8.GetBytes(value??"");
            Require(bytes.Length<=768);
            w.Write((ushort)bytes.Length);
            w.Write(bytes);
        }
        internal static string Label(this BinaryReader r,int max=ShoreRules.NameLimit)
        {
            int n=r.ReadUInt16();
            Require(n<=max*4 && n<=768);
            byte[] bytes=r.ReadBytes(n);
            Require(n==bytes.Length);
            return ShoreRules.Tidy(Utf8.GetString(bytes),max);
        }

        internal static void WriteLobby(BinaryWriter w,ShoreLobby lobby)
        {
            w.Write(lobby.Revision);
            w.Write(lobby.Seed);
            w.Write((byte)lobby.OpeningOffset);
            w.Write((byte)lobby.Map.Layout);
            w.Write((byte)lobby.Map.Scale);
            w.Write((byte)lobby.Map.Capacity);
            w.Write(lobby.Map.Totems);
            w.Write(lobby.Training);
            w.Write(lobby.ResumeTurn);
            if(lobby.Restoring)w.Write(lobby.ResumeDigest);
            w.Write((byte)lobby.Speed);
            w.Write((byte)lobby.ReadyMask);
            w.Write((byte)lobby.PresentMask);
            foreach(var seat in lobby.Seats)
            {
                w.Write((byte)seat.Player);w.Write((byte)seat.Team);w.Write((byte)seat.Start);w.Write((byte)seat.Clan);
                w.Label(seat.Name);
            }
        }

        internal static ShoreLobby ReadLobby(BinaryReader r)
        {
            var model=new ShoreLobby("",true)
            {
                Revision=r.ReadInt32(),Seed=r.ReadInt32(),OpeningOffset=r.Index(ShoreRules.OpeningCount)
            };
            var layout=(ShoreLayout)r.Index(ShoreMap.LayoutCount);
            var scale=(ShoreScale)r.Index(ShoreMap.ScaleCount);
            int capacity=r.ReadByte();
            Require(capacity is 4 or 6 or 8);
            model.Map=new ShoreMap(layout,scale,capacity,r.Flag());
            model.Training=r.Flag();
            Require(!model.Training || model.Map.Totems);
            model.ResumeTurn=r.ReadInt32();
            Require(model.ResumeTurn>=-1 && model.ResumeTurn<=ShoreArchive.MaxTurns);
            if(model.Restoring)model.ResumeDigest=r.ReadUInt64();
            model.Speed=r.Index(3);
            model.ReadyMask=r.ReadByte();
            model.PresentMask=r.ReadByte();
            Require(model.Seed is >=1 and <=999999);
            int used=0,claimed=0;
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                var role=(ShorePlayer)r.Index((int)ShorePlayer.Brutal+1);
                var seat=new ShoreSeat(role,r.Index(9),r.Index(),r.Index(),r.Label());
                Require((claimed&1<<seat.Clan)==0);
                claimed|=1<<seat.Clan;
                Require((used&1<<seat.Start)==0 && (!seat.Active || seat.Name.Length>0));
                Require((i<capacity)==(seat.Start<capacity) && (i<capacity || role==ShorePlayer.Closed));
                if(i==0)Require(seat.Player==ShorePlayer.Human);
                used|=1<<seat.Start;
                model.Seats[i]=seat;
            }
            return model;
        }

        internal static void Order(this BinaryWriter w,ShoreOrder order)
        {
            Require(order.Values!=null && order.Values.Length<=ShoreOrder.MaxArgs);
            w.Write((byte)order.Kind);
            w.Write((ushort)order.Values.Length);
            foreach(int value in order.Values)w.Write(value);
        }
        internal static ShoreOrder Order(this BinaryReader r)
        {
            var kind=(InfernoOrder)r.ReadByte();
            int n=r.ReadUInt16();
            Require(n<=ShoreOrder.MaxArgs);
            int[] args=new int[n];
            for(int i=0;i<n;i++)args[i]=r.ReadInt32();
            return new ShoreOrder(kind,args);
        }
    }
}
