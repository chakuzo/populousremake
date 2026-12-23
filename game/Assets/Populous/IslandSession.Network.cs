using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private enum LanRole { Solo, Host, Guest }

        private LanConnection link;
        // A join from the solo dialog leaves the island in solo mode until the host sends its first full state.
        private LanConnection pendingJoin;
        private LanRole requestedRole;
        private string requestedAddress;
        private bool readNetworkArgs;
        private bool rememberOnJoin;
        private const string LastJoinedAddressKey = "LastJoinedLanAddress";
        private Guid networkRound;
        private byte[] mapHash;
        private readonly HashSet<int> changedCells = new HashSet<int>();
        private Vector2Int? incomingOrder;
        // TCP preserves command order. Both peers count moves and stops from the handshake;
        // snapshots echo the count, so earlier states cannot re-enable an order just stopped.
        private uint guestOrderCount;
        // On the guest, null defers to the snapshot, true awaits a move, false awaits a stop.
        private bool? pendingGuestMove;
        private const double HeartbeatInterval = 1;
        private const double PeerDelayWarning = 2.5;
        private const double PeerTimeout = 8;
        private double lastPeerUpdateAt, lastHeartbeatResponseAt, nextHeartbeatAt;
        private double? connectedAt;
        private string connectionStatus = "Solo";
        internal const float PingDuration = 6f;
        private const float PingCooldown = .25f;
        private Vector2Int ownPing, partnerPing;
        private float ownPingAt = float.NegativeInfinity, partnerPingAt = float.NegativeInfinity;
        internal bool IsNetworkGuest => link != null && !link.Hosting;
        internal bool IsNetworkHost => link != null && link.Hosting;
        internal string PendingJoinAddress => pendingJoin?.JoinAddress;
        internal string HostInviteAddress => IsNetworkHost ? link.JoinAddress : null;
        internal string LastJoinedAddress => PlayerPrefs.GetString(LastJoinedAddressKey, "");
        internal bool NetworkReady { get; private set; }
        private double LastContactAt => IsNetworkGuest ? Math.Min(lastPeerUpdateAt, lastHeartbeatResponseAt) : lastPeerUpdateAt;
        internal bool PeerResponsive => NetworkReady && Time.unscaledTimeAsDouble - LastContactAt < PeerDelayWarning;
        internal string NetworkStatus
        {
            get
            {
                if (!NetworkReady || PeerResponsive) return connectionStatus;
                if (IsNetworkHost) return "Waiting for guest response…";
                return Time.unscaledTimeAsDouble - lastPeerUpdateAt >= PeerDelayWarning ?
                    "Waiting for host updates…" : "Waiting for host response…";
            }
            private set => connectionStatus = value;
        }
        internal float NetworkBlend => Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - lastPeerUpdateAt) * IslandSimulation.TicksPerSecond));
        internal bool CanControl(UnitRole role) =>
            link == null || (link.Hosting ? role == UnitRole.Shaman : role == UnitRole.Brave);

        internal SimUnit PartnerWithOrder
        {
            get
            {
                if (!PeerResponsive) return null;
                var partner = IsNetworkHost ? Sim.Brave : Sim.Shaman;
                return partner.IsAlive && !partner.IsInsideHut && partner.HasDestination ? partner : null;
            }
        }

        internal void FocusPartnerOrder()
        {
            if (PartnerWithOrder is SimUnit partner)
            {
                StopCameraFollow();
                Rig.Center(partner.GoalX, partner.GoalZ);
            }
        }

        private bool CanStopGuestOrder => IsNetworkGuest && PeerResponsive && CanControl(Selected) &&
            (pendingGuestMove ?? Sim.Brave.HasDestination);

        internal float PingAge(bool partner) => Time.unscaledTime - (partner ? partnerPingAt : ownPingAt);

        internal Vector2Int? ActivePing(bool partner)
        {
            if (!PeerResponsive || PingAge(partner) >= PingDuration) return null;
            return partner ? partnerPing : ownPing;
        }

        internal void FocusPartnerPing()
        {
            if (ActivePing(true) is Vector2Int cell)
            {
                StopCameraFollow();
                Rig.Center(cell.x, cell.y);
            }
        }

        internal void PingAt(Vector2Int cell)
        {
            if (!PeerResponsive)
            {
                Message(NetworkReady ? NetworkStatus : "Pings are available when your teammate is connected.");
                return;
            }
            if (PingAge(false) < PingCooldown ||
                cell.x < 0 || cell.x >= Map.Size || cell.y < 0 || cell.y >= Map.Size) return;
            try
            {
                link.Send(LanPackets.PingCell(cell.x, cell.y));
            }
            // This fixed-size cue is optional when the outgoing queue is full.
            catch (InvalidDataException) { return; }
            ownPing = cell;
            ownPingAt = Time.unscaledTime;
            Debug.Log($"LAN ping sent at {cell} on turn {Sim.TickNumber}.");
        }

        private void OpenNetwork()
        {
            if (!readNetworkArgs)
            {
                readNetworkArgs = true;
                string[] args = Environment.GetCommandLineArgs();
                int host = Array.IndexOf(args, "--host"), guest = Array.IndexOf(args, "--join");
                if (host >= 0 && guest >= 0)
                {
                    NetworkStatus = "Choose either --host or --join.";
                    return;
                }
                int flag = Math.Max(host, guest);
                if (flag >= 0)
                {
                    requestedRole = host >= 0 ? LanRole.Host : LanRole.Guest;
                    requestedAddress = flag + 1 < args.Length && !args[flag + 1].StartsWith("-")
                        ? args[flag + 1] : "";
                }
            }
            if (requestedRole != LanRole.Solo)
                BeginNetwork(requestedRole, requestedAddress);
        }

        internal void StartHost(string endpoint)
        {
            if (IsNetworkGuest)
            {
                requestedRole = LanRole.Host;
                requestedAddress = endpoint;
                Open(Folder);
            }
            else BeginNetwork(LanRole.Host, endpoint);
        }

        internal void JoinHost(string endpoint) => BeginNetwork(LanRole.Guest, endpoint, fromDialog: true);

        internal void CancelPendingJoin()
        {
            if (pendingJoin != null) CloseNetwork(false);
        }

        internal void LeaveNetwork()
        {
            if (pendingJoin != null) { CancelPendingJoin(); return; }
            bool reset = IsNetworkGuest || IsNetworkHost;
            requestedRole = LanRole.Solo;
            CloseNetwork(!reset);
            // Leaving crossing practice starts a fresh solo island, including its Stone Head economy.
            if (reset)
                Open(Folder);
        }

        private void BeginNetwork(LanRole role, string endpoint, bool fromDialog = false)
        {
            if (Sim == null)
                return;
            bool replacingLink = link != null;
            CloseNetwork(false);
            try
            {
                using (var sha = SHA256.Create())
                using (var level = File.OpenRead(Path.Combine(Folder, "levels", "levl2001.dat")))
                    mapHash = sha.ComputeHash(level);
                var connection = new LanConnection(role == LanRole.Host, endpoint);
                connection.OnConnect += PeerConnected;
                connection.OnPacket += ReceivePacket;
                connection.OnDisconnect += PeerDisconnected;
                rememberOnJoin = fromDialog;
                if (fromDialog && !replacingLink)
                {
                    pendingJoin = connection;
                    NetworkStatus = $"Joining {connection}";
                    return;
                }
                link = connection;
                requestedRole = role;
                requestedAddress = endpoint;
                AttachNetworkIsland();
            }
            catch (Exception e) when (e is ArgumentException || e is SocketException || e is IOException)
            {
                requestedRole = LanRole.Solo;
                // A setup error before creating a link leaves the current solo island intact,
                // including its targeting mode and the follower positions displayed on pause.
                CloseNetwork(replacingLink || link != null);
                NetworkStatus = $"LAN setup: {e.Message}";
                Message(NetworkStatus);
            }
        }

        private void AttachNetworkIsland()
        {
            Rig.ClearSavedViews();
            if (link.Hosting)
            {
                networkRound = Guid.NewGuid();
                Map.HeightChanged += ChangedHeight;
            }
            SetRosterMode(true);
            Select(link.Hosting ? UnitRole.Shaman : UnitRole.Brave);
            NetworkStatus = link.Hosting ? $"Host {link} · waiting for a Brave" : $"Joining {link} · Brave";
            ResumeSolo();
            Debug.Log(NetworkStatus);
        }

        private void CloseNetwork(bool returnToSolo = true)
        {
            if (IsNetworkHost && Map != null)
                Map.HeightChanged -= ChangedHeight;
            pendingJoin?.Dispose();
            pendingJoin = null;
            link?.Dispose();
            link = null;
            rememberOnJoin = false;
            connectedAt = null;
            networkRound = Guid.Empty;
            NetworkReady = false;
            NetworkStatus = "Solo";
            ResetGuestOrders();
            ownPingAt = partnerPingAt = float.NegativeInfinity;
            changedCells.Clear();
            if (returnToSolo && Sim != null && followers != null) SetRosterMode(false);
        }

        private void SetRosterMode(bool coop)
        {
            CancelTargeting();
            inspectedHut = hoveredHut = null;
            Sim.SetCoopRoster(coop);
            for (int i = 1; i < followers.Length; i++)
                followers[i].gameObject.SetActive(i <= Sim.ActiveBraveCount);
            RememberPositions();
        }

        private void ChangedHeight(int x, int z)
        {
            if (NetworkReady)
                changedCells.Add(z * Map.Size + x);
        }

        private void PeerConnected()
        {
            connectedAt = Time.unscaledTimeAsDouble;
            if (!IsNetworkHost)
                (pendingJoin ?? link).Send(LanPackets.Greeting(mapHash));
        }

        private void ResetGuestOrders()
        {
            incomingOrder = null;
            pendingGuestMove = null;
            guestOrderCount = 0;
        }

        private void PeerDisconnected(string reason)
        {
            bool wasPlaying = NetworkReady;
            if (wasPlaying)
            {
                landscape.ClearBridgeWash();
                smoke.ClearPlumes();
            }
            NetworkReady = false;
            ResetGuestOrders();
            ownPingAt = partnerPingAt = float.NegativeInfinity;
            changedCells.Clear();
            if (wasPlaying && IsNetworkGuest)
            {
                OrderCell = null;
                Notice = null;
                smoke.Clear();
                RememberPositions();
            }
            string previousStatus = connectionStatus;
            bool joinClosed = !IsNetworkHost && networkRound == Guid.Empty && connectedAt.HasValue;
            connectedAt = null;
            if (IsNetworkHost)
                NetworkStatus = reason switch
                {
                    LanPackets.BuildMismatch => $"Builds differ\n{link}",
                    LanPackets.MapMismatch => $"World 1 data differs\n{link}",
                    _ => $"Host {link} · waiting for a Brave"
                };
            else if (joinClosed)
                NetworkStatus = "Join closed. Check both builds.";
            else NetworkStatus = networkRound == Guid.Empty ? $"Waiting for host {pendingJoin ?? link}" : $"Reconnecting to {link}";
            if (wasPlaying || (connectionStatus != previousStatus &&
                (joinClosed || reason == LanPackets.MapMismatch || reason == LanPackets.BuildMismatch)))
                Debug.Log($"LAN: {reason} {NetworkStatus}");
        }

        private void PumpNetwork()
        {
            var connection = pendingJoin ?? link;
            if (connection == null)
                return;
            double now = Time.unscaledTimeAsDouble;
            connection.Pump(now);
            if (!connection.Connected) return;
            if (!NetworkReady)
            {
                if (now - connectedAt >= PeerTimeout) connection.Drop("LAN handshake timed out.");
                return;
            }
            // Incoming snapshots can continue when the guest's outbound path is stalled.
            // Require the periodic guest heartbeat to make a round trip as well.
            if (now - LastContactAt >= PeerTimeout)
                link.Drop("LAN peer timed out.");
            else if (IsNetworkGuest && now >= nextHeartbeatAt)
            {
                nextHeartbeatAt = now + HeartbeatInterval;
                try { link.Send(LanPackets.GuestHeartbeat()); }
                catch (InvalidDataException e) { link.Drop(e.Message); }
            }
        }

        private void ReceivePacket(byte[] packet)
        {
            using var reader = new BinaryReader(new MemoryStream(packet, false));
            byte kind = reader.ReadByte();
            if (NetworkReady && kind == LanPackets.Heartbeat && packet.Length == 1)
            {
                if (IsNetworkHost)
                {
                    lastPeerUpdateAt = Time.unscaledTimeAsDouble;
                    link.Send(packet);
                }
                else lastHeartbeatResponseAt = Time.unscaledTimeAsDouble;
                return;
            }
            if (NetworkReady && kind == LanPackets.Ping)
            {
                var (x, z) = LanPackets.ReadCell(reader, Map.Size);
                if (IsNetworkHost) lastPeerUpdateAt = Time.unscaledTimeAsDouble;
                partnerPing = new Vector2Int(x, z);
                partnerPingAt = Time.unscaledTime;
                Debug.Log($"LAN ping received at {partnerPing} on turn {Sim.TickNumber}.");
                return;
            }
            if (IsNetworkHost)
            {
                if (!NetworkReady && kind == LanPackets.Hello)
                {
                    LanPackets.VerifyGreeting(reader, mapHash);
                    link.Send(LanPackets.State(Sim, Map, Crossed, changedCells, networkRound, smoke.Emissions(Sim.TickNumber)));
                    changedCells.Clear();
                    NetworkReady = true;
                    lastPeerUpdateAt = Time.unscaledTimeAsDouble;
                    NetworkStatus = $"Hosting {link} · Shaman";
                    Debug.Log($"LAN guest connected at turn {Sim.TickNumber}.");
                    return;
                }
                if (!NetworkReady || (kind != LanPackets.Move && kind != LanPackets.Stop))
                    throw new InvalidDataException("Unsupported request from the guest.");
                if (kind == LanPackets.Stop)
                {
                    LanPackets.ReadStop(reader);
                    incomingOrder = null;
                    Sim.OrderStop(Sim.Brave);
                    Debug.Log($"LAN Brave stopped at turn {Sim.TickNumber}.");
                }
                else
                {
                    // Retain the latest destination; at most one path search per turn.
                    var (x, z) = LanPackets.ReadCell(reader, Map.Size);
                    incomingOrder = new Vector2Int(x, z);
                }
                guestOrderCount++;
                lastPeerUpdateAt = Time.unscaledTimeAsDouble;
                return;
            }

            bool full = kind == LanPackets.Full;
            if (full == NetworkReady || (!full && kind != LanPackets.Update))
                throw new InvalidDataException("Expected a World 1 state update.");
            if (!full) RememberPositions();
            int charges = Sim.LandBridgeCharges;
            int lastAge = Sim.SpellAge;
            var (reached, round, handledOrders) = LanPackets.ApplyState(reader, full, Sim, Map, smoke.Add,
                full ? PrepareFullState : null);
            if (!full) RecordBridgeEffects();
            if (handledOrders == guestOrderCount) pendingGuestMove = null;
            if (full)
            {
                if (networkRound != Guid.Empty && round != networkRound)
                {
                    StopCameraFollow();
                    Select(1, false);
                    OrderCell = null;
                    ReachedDakiniShore = false;
                    hud.ResetMap();
                    Rig.Reset(Map.ShamanSpawn + PracticeCameraOffset);
                    Message("The host restarted the crossing.");
                    Debug.Log("LAN new crossing received.");
                }
                networkRound = round;
                RememberPositions();
                NetworkReady = true;
                nextHeartbeatAt = lastHeartbeatResponseAt = Time.unscaledTimeAsDouble;
                NetworkStatus = $"Connected to {link} · Brave";
                Debug.Log($"LAN full snapshot received at turn {Sim.TickNumber}.");
                if (rememberOnJoin && LastJoinedAddress != link.JoinAddress)
                {
                    try
                    {
                        PlayerPrefs.SetString(LastJoinedAddressKey, link.JoinAddress);
                        PlayerPrefs.Save();
                    }
                    catch (PlayerPrefsException e) { Debug.LogWarning($"Could not save the LAN address: {e.Message}"); }
                }
                rememberOnJoin = false;
            }
            else if (Sim.LandBridgeCharges < charges)
                followers[0].PlayCastVoice();
            if (!full && Sim.BridgePhase != SpellPhase.Idle &&
                lastAge < Sim.WindupTicks - 1 && Sim.SpellAge >= Sim.WindupTicks - 1)
                followers[0].PlayBridgeGround();
            if (!Crossed && reached)
            {
                Message("The Brave reached the far shore.");
                Debug.Log($"LAN guest confirmed the Brave reached the far shore at turn {Sim.TickNumber}.");
            }
            Crossed = reached;
            lastPeerUpdateAt = Time.unscaledTimeAsDouble;
        }

        private void PrepareFullState()
        {
            landscape.ClearBridgeWash();
            if (pendingJoin != null)
            {
                link = pendingJoin;
                pendingJoin = null;
                requestedRole = LanRole.Guest;
                requestedAddress = link.JoinAddress;
                // Removing solo construction can restore graded cells. Do it before applying the host's terrain.
                AttachNetworkIsland();
                OrderCell = null;
                ReachedDakiniShore = false;
            }
            smoke.Clear();
        }

        private void PublishNetworkTick()
        {
            if (!IsNetworkHost || !NetworkReady)
                return;
            if (incomingOrder.HasValue)
            {
                Vector2Int cell = incomingOrder.Value;
                incomingOrder = null;
                if (Sim.OrderMove(UnitRole.Brave, cell.x, cell.y))
                    Debug.Log($"LAN Brave ordered to {cell} at turn {Sim.TickNumber}.");
            }
            try
            {
                link.Send(LanPackets.State(Sim, Map, Crossed, changedCells, null, smoke.Emissions(Sim.TickNumber), guestOrderCount));
            }
            catch (InvalidDataException e) { link.Drop(e.Message); }
            changedCells.Clear();
        }

        private bool HandleNetworkMove(Vector2Int cell)
        {
            if (!CanControl(Selected))
            {
                Message("Your partner controls that unit.");
                return true;
            }
            if (!IsNetworkGuest)
                return false;
            if (!PeerResponsive)
                Message("Waiting for the host.");
            else if (Map.GetHeight(cell.x, cell.y) <= Map.WaterHeight)
                Message("Choose a point on dry land.", forSelection: true);
            else
            {
                try
                {
                    link.Send(LanPackets.MoveBrave(cell.x, cell.y));
                    guestOrderCount++;
                    pendingGuestMove = true;
                    followers[1].AcknowledgeMove(cell);
                    OrderCell = null;
                    Message("Brave order sent.", forSelection: true);
                }
                catch (InvalidDataException e) { link.Drop(e.Message); }
            }
            return true;
        }

        private bool TryNetworkStop()
        {
            if (!IsNetworkGuest) return false;
            if (!CanControl(Selected)) Message("Your partner controls that unit.");
            else if (!PeerResponsive) Message("Waiting for the host.");
            else if (CanStopGuestOrder)
            {
                try
                {
                    link.Send(LanPackets.StopBrave());
                    guestOrderCount++;
                    pendingGuestMove = false;
                    OrderCell = null;
                    Message("Brave stop order sent.", forSelection: true);
                }
                catch (InvalidDataException e) { link.Drop(e.Message); }
            }
            return true;
        }
    }
}
