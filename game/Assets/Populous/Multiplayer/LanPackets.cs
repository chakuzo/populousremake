using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    internal static class LanPackets
    {
        internal const byte Hello = 1, Full = 2, Update = 3, Move = 4, Ping = 5, Stop = 6, Heartbeat = 7;
        private const int Protocol = 0x39544250; // "PBT9" in little endian
        internal const string BuildMismatch = "Players must use the same remake build.";
        internal const string MapMismatch = "World 1 data differs between the two installations.";

        internal static byte[] Greeting(byte[] mapHash)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Hello);
            writer.Write(Protocol);
            writer.Write(mapHash);
            return stream.ToArray();
        }

        internal static void VerifyGreeting(BinaryReader r, byte[] expectedHash)
        {
            if (r.ReadInt32() != Protocol)
                throw new InvalidDataException(BuildMismatch);
            foreach (byte octet in expectedHash)
                if (r.ReadByte() != octet)
                    throw new InvalidDataException(MapMismatch);
            if (r.BaseStream.Position != r.BaseStream.Length)
                throw new InvalidDataException("Unexpected LAN greeting.");
        }

        internal static byte[] MoveBrave(int x, int z) => new[] { Move, (byte)x, (byte)z };
        internal static byte[] StopBrave() => new[] { Stop };
        internal static byte[] GuestHeartbeat() => new[] { Heartbeat };
        internal static byte[] PingCell(int x, int z) => new[] { Ping, checked((byte)x), checked((byte)z) };

        internal static void ReadStop(BinaryReader reader)
        {
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected data in a Brave stop order.");
        }

        internal static (int x, int z) ReadCell(BinaryReader reader, int size)
        {
            if (reader.BaseStream.Length - reader.BaseStream.Position != 2)
                throw new InvalidDataException("Expected one LAN map cell.");
            int x = reader.ReadByte(), z = reader.ReadByte();
            if (x >= size || z >= size)
                throw new InvalidDataException("LAN map cell lies outside the island.");
            return (x, z);
        }

        internal static byte[] State(IslandSimulation sim, IPlayfield map, bool crossed, HashSet<int> edits,
            Guid? fullRound, IReadOnlyList<(int vertex, int altitude)> smoke = null, uint guestOrderCount = 0)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(fullRound.HasValue ? Full : Update);
            if (fullRound.HasValue) w.Write(fullRound.Value.ToByteArray());
            w.Write(sim.TickNumber);
            w.Write(guestOrderCount);
            w.Write((byte)sim.LandBridgeCharges);
            w.Write((byte)sim.BridgePhase);
            w.Write((byte)sim.SpellAge);
            w.Write((byte)sim.WindupTicks);
            w.Write(crossed);
            WriteUnit(w, sim.Shaman);
            WriteUnit(w, sim.Brave);
            w.Write(checked((byte)(smoke?.Count ?? 0)));
            if (smoke != null)
            {
                foreach (var puff in smoke)
                {
                    w.Write(checked((ushort)puff.vertex));
                    w.Write(checked((ushort)puff.altitude));
                }
            }
            if (fullRound.HasValue)
            {
                for (int z = 0; z < map.Size; z++)
                for (int x = 0; x < map.Size; x++)
                    w.Write((ushort)map.GetHeight(x, z));
            }
            else
            {
                w.Write((ushort)edits.Count);
                foreach (int index in edits)
                {
                    w.Write((ushort)index);
                    w.Write((ushort)map.GetHeight(index % map.Size, index / map.Size));
                }
            }
            return stream.ToArray();
        }

        private static void WriteUnit(BinaryWriter writer, SimUnit unit)
        {
            writer.Write(unit.X);
            writer.Write(unit.Z);
            writer.Write(unit.FacingX);
            writer.Write(unit.FacingZ);
            int steps = unit.PreviewStepCount;
            writer.Write((byte)((unit.HasDestination ? 1 : 0) | (unit.IsMoving ? 2 : 0) | (steps << 2)));
            if (unit.HasDestination)
            {
                writer.Write(checked((byte)unit.GoalX));
                writer.Write(checked((byte)unit.GoalZ));
            }
            for (int i = 0; i < steps; i++) writer.Write(checked((ushort)unit.PreviewStep(i)));
        }

        private readonly struct UnitState
        {
            private readonly float x, z, facingX, facingZ;
            private readonly byte state;
            private readonly int goalX, goalZ;
            private readonly ushort[] preview;

            internal UnitState(BinaryReader r, int size)
            {
                x = r.ReadSingle();
                z = r.ReadSingle();
                facingX = r.ReadSingle();
                facingZ = r.ReadSingle();
                int flags = r.ReadByte();
                state = (byte)(flags & 3);
                int steps = flags >> 2;
                if (!(x >= 0 && x < size && z >= 0 && z < size &&
                      Math.Abs(facingX) <= 1.001f && Math.Abs(facingZ) <= 1.001f &&
                      (state == 0 || state == 1 || state == 3) &&
                      steps <= SimUnit.MaxPreviewSteps && (steps == 0 || state == 3)))
                    throw new InvalidDataException("Invalid unit state in LAN update.");
                goalX = goalZ = 0;
                if ((state & 1) != 0)
                {
                    goalX = r.ReadByte();
                    goalZ = r.ReadByte();
                    if (goalX >= size || goalZ >= size)
                        throw new InvalidDataException("Movement destination lies outside the map.");
                }
                preview = steps == 0 ? null : new ushort[steps];
                for (int i = 0; i < steps; i++)
                {
                    ushort cell = r.ReadUInt16();
                    if (cell >= size * size) throw new InvalidDataException("Route step lies outside the map.");
                    preview[i] = cell;
                }
            }

            internal void Apply(SimUnit unit) =>
                unit.ApplyReplica(x, z, facingX, facingZ, (state & 1) != 0, (state & 2) != 0, goalX, goalZ, preview);
        }

        // Validate the complete frame before publishing any portion of it to the view.
        internal static (bool crossed, Guid round, uint guestOrderCount) ApplyState(BinaryReader r, bool full, IslandSimulation sim, IPlayfield map,
            Action<int, int, int> emitSmoke = null, Action beforeApply = null)
        {
            var round = Guid.Empty;
            if (full)
            {
                byte[] id = r.ReadBytes(16);
                if (id.Length != 16)
                    throw new EndOfStreamException("Incomplete crossing ID in the full LAN state.");
                round = new Guid(id);
                if (round == Guid.Empty)
                    throw new InvalidDataException("Missing crossing ID in the full LAN state.");
            }
            int tick = r.ReadInt32();
            uint guestOrderCount = r.ReadUInt32();
            int charges = r.ReadByte();
            var phase = (SpellPhase)r.ReadByte();
            int age = r.ReadByte();
            int releaseTurn = r.ReadByte();
            bool crossed = r.ReadBoolean();
            if (tick < 0 || (!full && tick <= sim.TickNumber) || charges > 1 ||
                (int)phase > (int)SpellPhase.Recovery || releaseTurn < LandBridgeFlight.EarliestRelease ||
                releaseTurn > byte.MaxValue - IslandSimulation.RiseTicks || age > IslandSimulation.RiseTicks + releaseTurn)
                throw new InvalidDataException("Invalid game turn in LAN update.");
            var shaman = new UnitState(r, map.Size);
            var brave = new UnitState(r, map.Size);
            int cells = map.Size * map.Size;
            int smokeCount = r.ReadByte();
            var smoke = smokeCount == 0 ? Array.Empty<(int, int)>() : new (int, int)[smokeCount];
            for (int i = 0; i < smoke.Length; i++)
            {
                int index = r.ReadUInt16(), altitude = r.ReadUInt16();
                if (index >= cells) throw new InvalidDataException("Smoke lies outside the map.");
                smoke[i] = (index, altitude);
            }
            int count = full ? cells : r.ReadUInt16();
            long remaining = r.BaseStream.Length - r.BaseStream.Position;
            if (count > cells || remaining != count * (full ? 2 : 4))
                throw new InvalidDataException("Invalid terrain update length.");
            if (!full)
            {
                long start = r.BaseStream.Position;
                for (int i = 0; i < count; i++)
                {
                    if (r.ReadUInt16() >= cells)
                        throw new InvalidDataException("Terrain update lies outside the map.");
                    r.ReadUInt16();
                }
                r.BaseStream.Position = start;
            }
            beforeApply?.Invoke();
            for (int i = 0; i < count; i++)
            {
                int index = full ? i : r.ReadUInt16();
                map.SetHeight(index % map.Size, index / map.Size, r.ReadUInt16());
            }
            sim.ApplyReplica(tick, charges, phase, age, releaseTurn);
            shaman.Apply(sim.Shaman);
            brave.Apply(sim.Brave);
            foreach (var (index, altitude) in smoke)
                emitSmoke?.Invoke(tick, index, altitude);
            return (crossed, round, guestOrderCount);
        }
    }
}
