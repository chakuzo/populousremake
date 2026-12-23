using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PopulousRemake
{
    // Pumped by Unity's main thread. Partial frames and partial writes are normal
    // on TCP. A slow/disconnected guest can never block the simulation thread.
    internal sealed class LanConnection : IDisposable
    {
        internal const int DefaultPort = 47473;
        private const int MaxPayload = 65536;
        private readonly IPEndPoint address;
        private readonly Queue<byte[]> outgoing = new Queue<byte[]>();
        private readonly byte[] header = new byte[4];
        private TcpListener listener;
        private TcpClient client;
        private IAsyncResult connecting;
        private byte[] payload;
        private int read, written, queued;
        private double retryAt;

        internal bool Hosting => listener != null;
        internal bool Connected => client != null && connecting == null;
        internal string JoinAddress { get; }
        internal event Action OnConnect;
        internal event Action<byte[]> OnPacket;
        internal event Action<string> OnDisconnect;

        internal LanConnection(bool host, string endpoint)
        {
            string[] parts = (endpoint ?? "").Trim().Split(':');
            IPAddress ip = IPAddress.Any;
            int port = DefaultPort;
            if (parts.Length > 2 || (!host && parts[0].Length == 0) ||
                (parts[0].Length != 0 && !IPAddress.TryParse(parts[0], out ip)) ||
                ip.AddressFamily != AddressFamily.InterNetwork ||
                (parts.Length == 2 && (!int.TryParse(parts[1], out port) || port < 1 || port > 65535)) ||
                (!host && ip.Equals(IPAddress.Any)))
                throw new ArgumentException("Use an IPv4 address and an optional port, e.g. 192.168.1.20:47473.");
            address = new IPEndPoint(ip, port);
            JoinAddress = address.ToString();
            if (host)
            {
                listener = new TcpListener(address);
                listener.Start(1);
                if (IPAddress.Any.Equals(ip))
                    JoinAddress = FindLanEndpoint(port);
            }
        }

        public override string ToString() => JoinAddress ?? $"on port {address.Port}";

        private static string FindLanEndpoint(int port)
        {
            string fallback = null;
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up ||
                        (adapter.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                         adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211))
                        continue;
                    var properties = adapter.GetIPProperties();
                    foreach (var item in properties.UnicastAddresses)
                    {
                        if (item.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(item.Address))
                            continue;
                        string endpoint = new IPEndPoint(item.Address, port).ToString();
                        if (properties.GatewayAddresses.Count > 0)
                            return endpoint;
                        fallback = endpoint;
                    }
                }
            }
            catch (Exception e) when (e is NetworkInformationException || e is NotSupportedException ||
                                      e is NotImplementedException || e is SocketException) { }
            return fallback;
        }

        internal void Send(byte[] data)
        {
            if (!Connected)
                return;
            if (data.Length < 1 || data.Length > MaxPayload || queued + data.Length > 4 * MaxPayload)
                throw new InvalidDataException("The peer could not keep up with the session.");
            byte[] frame = new byte[data.Length + 4];
            int n = data.Length;
            frame[0] = (byte)n;
            frame[1] = (byte)(n >> 8);
            frame[2] = (byte)(n >> 16);
            // MaxPayload fits in 3 bytes. The 4th length byte is zero.
            Buffer.BlockCopy(data, 0, frame, 4, n);
            outgoing.Enqueue(frame);
            queued += frame.Length;
        }

        internal void Pump(double now)
        {
            try
            {
                if (Hosting)
                {
                    if (listener.Pending())
                    {
                        var guest = listener.AcceptTcpClient();
                        if (client != null)
                            guest.Close();
                        else
                        {
                            client = guest;
                            FinishConnect();
                        }
                    }
                }
                else if (client == null && now >= retryAt)
                {
                    retryAt = now + 2;
                    client = new TcpClient(AddressFamily.InterNetwork);
                    connecting = client.BeginConnect(address.Address, address.Port, null, null);
                }
                if (connecting != null)
                {
                    if (!connecting.IsCompleted)
                        return;
                    client.EndConnect(connecting);
                    connecting = null;
                    FinishConnect();
                }
                if (!Connected)
                    return;
                var socket = client.Client;
                // Limit work per render frame even if the other PC floods its socket.
                for (int i = 0; i < 24 && socket.Poll(0, SelectMode.SelectRead); i++)
                {
                    byte[] target = payload ?? header;
                    int bytes = socket.Receive(target, read, target.Length - read, SocketFlags.None);
                    if (bytes == 0)
                        throw new EndOfStreamException("The other player disconnected.");
                    read += bytes;
                    if (read != target.Length)
                        continue;
                    read = 0;
                    if (payload == null)
                    {
                        int length = header[0] | header[1] << 8 | header[2] << 16 | header[3] << 24;
                        if (length < 1 || length > MaxPayload)
                            throw new InvalidDataException("Unsupported LAN message size.");
                        payload = new byte[length];
                    }
                    else
                    {
                        payload = null;
                        OnPacket?.Invoke(target);
                    }
                }
                for (int i = 0; i < 24 && outgoing.Count != 0 && socket.Poll(0, SelectMode.SelectWrite); i++)
                {
                    byte[] frame = outgoing.Peek();
                    int count = socket.Send(frame, written, frame.Length - written, SocketFlags.None);
                    if (count == 0)
                        throw new EndOfStreamException("The other player disconnected.");
                    written += count;
                    if (written == frame.Length)
                    {
                        outgoing.Dequeue();
                        queued -= frame.Length;
                        written = 0;
                    }
                }
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
            catch (Exception e) when (e is SocketException || e is IOException || e is InvalidDataException)
            {
                retryAt = now + 2;
                Drop(e.Message);
            }
        }

        private void FinishConnect()
        {
            client.NoDelay = true;
            client.Client.Blocking = false;
            OnConnect?.Invoke();
        }

        internal void Drop(string reason)
        {
            client?.Close();
            client = null;
            connecting = null;
            payload = null;
            read = written = queued = 0;
            outgoing.Clear();
            OnDisconnect?.Invoke(reason);
        }

        public void Dispose()
        {
            listener?.Stop();
            client?.Close();
            listener = null;
            client = null;
        }
    }
}
