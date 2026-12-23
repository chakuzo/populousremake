using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using PopulousRemake;

internal static class LanChecks
{
    private static void Require(bool condition, string failure)
    {
        if (!condition)
            throw new InvalidOperationException(failure);
    }

    private static void PumpUntil(LanConnection host, LanConnection guest, Func<bool> done)
    {
        var time = Stopwatch.StartNew();
        while (!done() && time.Elapsed.TotalSeconds < 4)
        {
            host?.Pump(time.Elapsed.TotalSeconds);
            guest.Pump(time.Elapsed.TotalSeconds);
            Thread.Sleep(1);
        }
        Require(done(), "Loopback packet timed out");
    }

    private static void CheckPreview(SimUnit host, SimUnit guest)
    {
        Require(host.PreviewStepCount == guest.PreviewStepCount, "Guest preview length differs from host");
        for (int i = 0; i < host.PreviewStepCount; i++)
            Require(host.PreviewStep(i) == guest.PreviewStep(i), "Guest preview differs from the host's remaining route");
    }

    public static void Run()
    {
        // Real localhost sockets, an authentic full-size map frame and the same
        // wire codec that the Windows player uses.
        var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        int port = ((IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();
        string address = $"127.0.0.1:{port}";
        var hostMap = new Program.Field(128);
        var guestMap = new Program.Field(128);
        hostMap.SetHeight(1, 1, 54);
        hostMap.SetHeight(2, 1, 77);
        hostMap.SetHeight(12, 8, 35);
        var hostSim = new IslandSimulation(hostMap, 1, 1, 2, 1);
        var guestSim = new IslandSimulation(guestMap, 0, 0, 0, 0);
        var changes = new HashSet<int>();
        var round = Guid.NewGuid();
        var receivedRound = Guid.Empty;
        byte[] hash = new byte[32];
        using (var oldGreeting = new MemoryStream())
        {
            // Protocol 8 snapshots omit the upcoming walking cells.
            using var writer = new BinaryWriter(oldGreeting, System.Text.Encoding.UTF8, true);
            writer.Write(0x38544250);
            writer.Write(hash);
            oldGreeting.Position = 0;
            using var reader = new BinaryReader(oldGreeting);
            bool rejected = false;
            try { LanPackets.VerifyGreeting(reader, hash); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "An incompatible protocol 8 guest was accepted");
        }
        using var host = new LanConnection(true, address);
        using var guest = new LanConnection(false, address);
        Require(host.JoinAddress == address && guest.JoinAddress == address, "LAN invite lost the bound address or custom port");
        using (var defaultPortGuest = new LanConnection(false, " 127.0.0.1 "))
            Require(defaultPortGuest.JoinAddress == $"127.0.0.1:{LanConnection.DefaultPort}", "Guest invite omitted the default port");
        bool acceptedMove = false, sawFull = false, sawDelta = false, disconnected = false, sawSmoke = false;
        bool sawHeartbeatResponse = false;
        uint hostOrderCount = 0, snapshotOrderCount = 0;
        (int x, int z)? hostPing = null, guestPing = null;
        host.OnPacket += p =>
        {
            using var r = new BinaryReader(new MemoryStream(p));
            byte kind = r.ReadByte();
            if (kind == LanPackets.Hello)
            {
                LanPackets.VerifyGreeting(r, hash);
                host.Send(LanPackets.State(hostSim, hostMap, false, changes, round));
            }
            else if (kind == LanPackets.Heartbeat)
            {
                Require(p.Length == 1, "Unexpected guest heartbeat payload");
                host.Send(p);
            }
            else if (kind == LanPackets.Ping)
                hostPing = LanPackets.ReadCell(r, hostMap.Size);
            else if (kind == LanPackets.Move)
            {
                var (x, z) = LanPackets.ReadCell(r, hostMap.Size);
                acceptedMove = hostSim.OrderMove(UnitRole.Brave, x, z);
                hostOrderCount++;
            }
            else if (kind == LanPackets.Stop)
            {
                LanPackets.ReadStop(r);
                hostSim.OrderStop(hostSim.Brave);
                hostOrderCount++;
            }
        };
        host.OnDisconnect += _ => hostOrderCount = 0;
        guest.OnConnect += () => guest.Send(LanPackets.Greeting(hash));
        guest.OnDisconnect += _ => disconnected = true;
        guest.OnPacket += p =>
        {
            using var r = new BinaryReader(new MemoryStream(p));
            byte kind = r.ReadByte();
            if (kind == LanPackets.Heartbeat)
            {
                sawHeartbeatResponse = p.Length == 1;
                return;
            }
            if (kind == LanPackets.Ping)
            {
                guestPing = LanPackets.ReadCell(r, guestMap.Size);
                return;
            }
            var (crossed, snapshotRound, handledOrders) = LanPackets.ApplyState(r, kind == LanPackets.Full, guestSim, guestMap,
                (turn, vertex, altitude) => sawSmoke = turn == 22 && vertex == 644 && altitude == 99);
            CheckPreview(hostSim.Shaman, guestSim.Shaman);
            CheckPreview(hostSim.Brave, guestSim.Brave);
            snapshotOrderCount = handledOrders;
            if (kind == LanPackets.Full)
            {
                receivedRound = snapshotRound;
                sawFull = true;
            }
            else
                sawDelta = crossed;
        };
        for (int i = 0; i < 21; i++)
            hostSim.Tick();
        Require(hostSim.CastLandBridge(9, 1), "Long host cast was rejected");
        hostSim.OrderMove(UnitRole.Brave, 12, 8);
        PumpUntil(host, guest, () => sawFull);
        Require(receivedRound == round && guestMap.GetHeight(2, 1) == 77 && guestSim.TickNumber == 21 && guestSim.Shaman.X == 1,
                "Late join omitted round, terrain, unit, or turn");
        Require(guestSim.Brave.IsWaitingForRoute && !guestSim.Brave.IsMoving && guestSim.Brave.PreviewStepCount == 0,
                "Guest could not distinguish a blocked order from active movement");
        Require(guestSim.Brave.GoalX == 12 && guestSim.Brave.GoalZ == 8 && !guestSim.Shaman.HasDestination,
                "Late join omitted the Brave's waiting destination");
        Require(guestSim.WindupTicks == hostSim.WindupTicks && guestSim.IsShamanCasting, "Late join lost the host's cast timing");
        guest.Send(LanPackets.GuestHeartbeat());
        PumpUntil(host, guest, () => sawHeartbeatResponse);
        Require(hostOrderCount == 0 && guestSim.TickNumber == 21 && guestSim.Brave.IsWaitingForRoute,
                "Heartbeat altered the guest order or advanced the island");
        host.Send(LanPackets.PingCell(0, 127));
        guest.Send(LanPackets.PingCell(127, 0));
        PumpUntil(host, guest, () => guestPing == (0, 127) && hostPing == (127, 0));
        Require(!acceptedMove && hostSim.Brave.GoalX == 12 && hostSim.Brave.GoalZ == 8 &&
                guestSim.Brave.GoalX == 12 && guestSim.Brave.GoalZ == 8,
                "Exchanging map pings disturbed the waiting Brave's order");
        guest.Send(LanPackets.MoveBrave(1, 1));
        PumpUntil(host, guest, () => acceptedMove);
        hostSim.Tick();
        changes.Add(128 * 5 + 4);
        hostMap.SetHeight(4, 5, 100);
        host.Send(LanPackets.State(hostSim, hostMap, true, changes, null, new[] { (644, 99) }, hostOrderCount));
        PumpUntil(host, guest, () => sawDelta);
        Require(sawSmoke, "Guest missed the host's terrain effect");
        Require(guestMap.GetHeight(4, 5) == 100 && guestSim.Brave.X == hostSim.Brave.X &&
                guestSim.Brave.IsMoving && guestSim.TickNumber == 22, "Delta omitted terrain or unit state");
        Require(guestSim.Brave.GoalX == 1 && guestSim.Brave.GoalZ == 1 &&
                guestSim.Brave.PreviewStepCount == 1 && guestSim.Brave.PreviewStep(0) == 129,
                "Guest redirect retained the old destination");
        float previousX = guestSim.Brave.X;
        acceptedMove = false;
        guest.Send(LanPackets.MoveBrave(1, 1));
        PumpUntil(host, guest, () => acceptedMove);
        hostSim.Tick();
        host.Send(LanPackets.State(hostSim, hostMap, false, changes, null, guestOrderCount: hostOrderCount));
        PumpUntil(host, guest, () => guestSim.TickNumber == 23);
        Require(guestSim.Brave.X == hostSim.Brave.X && guestSim.Brave.X < previousX,
                "Repeating a guest move interrupted the Brave's stride");
        Require(snapshotOrderCount == 2, "Guest snapshot omitted the two accepted moves");
        float stoppedX = hostSim.Brave.X, stoppedZ = hostSim.Brave.Z;
        guest.Send(LanPackets.MoveBrave(12, 8));
        guest.Send(LanPackets.StopBrave());
        PumpUntil(host, guest, () => hostOrderCount == 4);
        hostSim.Tick();
        host.Send(LanPackets.State(hostSim, hostMap, false, changes, null, guestOrderCount: hostOrderCount));
        PumpUntil(host, guest, () => snapshotOrderCount == 4);
        Require(!guestSim.Brave.HasDestination && !guestSim.Brave.IsMoving &&
                guestSim.Brave.X == stoppedX && guestSim.Brave.Z == stoppedZ && hostSim.IsShamanCasting,
                "Guest stop lost the exact position, retained a goal or interrupted the Shaman's cast");
        guest.Send(LanPackets.MoveBrave(12, 8));
        guest.Send(LanPackets.StopBrave());
        guest.Send(LanPackets.MoveBrave(1, 1));
        PumpUntil(host, guest, () => hostOrderCount == 7);
        hostSim.Tick();
        host.Send(LanPackets.State(hostSim, hostMap, false, changes, null, guestOrderCount: hostOrderCount));
        PumpUntil(host, guest, () => snapshotOrderCount == 7);
        Require(guestSim.Brave.IsMoving && guestSim.Brave.GoalX == 1 && guestSim.Brave.GoalZ == 1 &&
                guestSim.Brave.X < stoppedX, "A late stop cancelled the following move");
        for (int i = 0; i < 100 && (hostSim.Brave.HasDestination || hostSim.IsShamanCasting); i++)
            hostSim.Tick();
        Require(!hostSim.Brave.HasDestination && hostSim.OrderMove(hostSim.Shaman, 2, 1),
                "Host could not finish the Brave order and move its Shaman");
        host.Send(LanPackets.State(hostSim, hostMap, true, changes, null, guestOrderCount: hostOrderCount));
        PumpUntil(host, guest, () => guestSim.TickNumber == hostSim.TickNumber);
        Require(!guestSim.Brave.HasDestination && !guestSim.Brave.IsMoving &&
                guestSim.Shaman.HasDestination && guestSim.Shaman.GoalX == 2 && guestSim.Shaman.GoalZ == 1,
                "Arrival did not clear the Brave order independently of the Shaman's destination");
        // A brief reconnect preserves the round. A restarted host island uses the same listener
        // and may already have reached the previous turn by the time the guest reconnects.
        host.Drop("Test reconnect");
        sawFull = false;
        PumpUntil(host, guest, () => sawFull);
        Require(receivedRound == round && guestMap.GetHeight(4, 5) == 100 && snapshotOrderCount == 0,
                "Reconnect lost the existing round or retained the previous connection's acknowledgement");
        host.Drop("Test rematch");
        round = Guid.NewGuid();
        hostMap = new Program.Field(128);
        hostSim = new IslandSimulation(hostMap, 1, 1, 2, 1);
        while (hostSim.TickNumber < guestSim.TickNumber) hostSim.Tick();
        sawFull = false;
        PumpUntil(host, guest, () => sawFull);
        Require(receivedRound == round && guestSim.TickNumber == hostSim.TickNumber &&
                guestSim.LandBridgeCharges == 1 && guestMap.GetHeight(4, 5) == 0 &&
                !guestSim.Brave.HasDestination && !guestSim.Shaman.HasDestination,
                "New crossing at the same turn retained the previous round, terrain, charge or order");
        // A newly joined guest must see the bounded prefix even while a route wraps through cell zero.
        for (int x = 0; x < hostMap.Size; x++) hostMap.SetHeight(x, 1, 54);
        Require(hostSim.OrderMove(hostSim.Shaman, 118, 1), "Wrapped walking order was rejected");
        host.Drop("Join during a walk");
        sawFull = false;
        PumpUntil(host, guest, () => sawFull);
        Require(guestSim.Shaman.PreviewStepCount == SimUnit.MaxPreviewSteps, "Long route preview length was not capped");
        for (int i = 0; i < SimUnit.MaxPreviewSteps; i++)
            Require(guestSim.Shaman.PreviewStep(i) == 128 + GridRoutes.Wrap(-i, 128), "Wrong wrapped route prefix");
        for (int i = 0; i < 120 && hostSim.Shaman.PreviewStepCount == SimUnit.MaxPreviewSteps; i++) hostSim.Tick();
        host.Send(LanPackets.State(hostSim, hostMap, false, changes, null));
        PumpUntil(host, guest, () => guestSim.TickNumber == hostSim.TickNumber);
        Require(guestSim.Shaman.PreviewStepCount == 7 && guestSim.Shaman.PreviewStep(0) == 128 + 124 &&
                guestSim.Shaman.PreviewStep(6) == 128 + 118, "Walking did not advance to the last seven cells");
        Require(hostSim.OrderStop(hostSim.Shaman), "Moving Shaman could not stop");
        hostSim.Tick();
        host.Send(LanPackets.State(hostSim, hostMap, false, changes, null));
        PumpUntil(host, guest, () => guestSim.TickNumber == hostSim.TickNumber);
        Require(guestSim.Shaman.PreviewStepCount == 0, "Guest retained the stopped route");
        Console.WriteLine("Route preview: guest received eight walking cells across the seam, advanced to the final seven and cleared on Stop.");
        disconnected = false;
        host.Dispose();
        PumpUntil(null, guest, () => disconnected);
        Console.WriteLine("Loopback: late join, two-way map pings, blocked and redirected goals, arrival, repeated guest moves, move/stop/move ordering, stop acknowledgements, round reconnect, rematch and host exit passed.");
    }
}
