using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace ShampooFairy.Mvp
{
    // Main-thread transport. All sockets are nonblocking and only Poll dispatches events.
    internal sealed class ManorWire : IDisposable
    {
        public const int Port = 47831;
        private const byte BeaconVersion = 5;
        private const int MaxFrame = 32768, Header = 2, MaxTitle = 96;
        private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static string address;
        private static double nextLookup;

        public Action<int> Connected;
        public Action<int, string> Disconnected;
        public Action<int, byte[]> Received;
        public Action<string, string, int, bool> Found;

        private sealed class Peer
        {
            public Socket Socket;
            public int Id;
            public bool Ready, Closing;
            public double Deadline;
            public string Error;
            public readonly byte[] Input = new byte[MaxFrame + Header];
            public readonly byte[] Output = new byte[4 * (MaxFrame + Header)];
            public int Buffered, First, Last;
        }

        // Extra slots let the session send a room-full message before closing.
        private readonly Peer[] peers = new Peer[16];
        private readonly byte[] beacon = new byte[6 + MaxTitle + 1];
        private EndPoint source = new IPEndPoint(IPAddress.Any, 0);
        private Socket listener, udp;
        private int nextId = 1;
        private double nextBeacon;
        private bool disposed;

        private static bool Local(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
            var b = ip.GetAddressBytes();
            return b[0] == 127 || b[0] == 10 || b[0] == 192 && b[1] == 168 ||
                   b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 169 && b[1] == 254;
        }

        public static string LocalAddress
        {
            get
            {
                if (address != null && Now < nextLookup) return address;
                nextLookup = Now + 5;
                address = IPAddress.Loopback.ToString();
                int best = 0;
                try
                {
                    foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (nic.OperationalStatus == OperationalStatus.Down ||
                            nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        foreach (var entry in nic.GetIPProperties().UnicastAddresses)
                        {
                            var ip = entry.Address;
                            if (!Local(ip) || IPAddress.IsLoopback(ip)) continue;
                            int score = ip.GetAddressBytes()[0] == 169 ? 1 :
                                nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 3 : 2;
                            if (score <= best) continue;
                            best = score;
                            address = ip.ToString();
                        }
                    }
                }
                catch (Exception e) when (e is NetworkInformationException || e is SocketException ||
                    e is NotSupportedException || e is NotImplementedException) { }
                return address;
            }
        }

        private static Socket Tcp() => new Socket(AddressFamily.InterNetwork, SocketType.Stream,
            ProtocolType.Tcp) { Blocking = false, NoDelay = true };

        private static bool Pending(SocketError code) => code == SocketError.WouldBlock || code == SocketError.IOPending ||
            code == SocketError.InProgress || code == SocketError.AlreadyInProgress;

        public bool Host(out string error)
        {
            error = "이미 연결 중입니다.";
            if (disposed || listener != null || peers[0] != null) return false;
            try
            {
                listener = Tcp();
                listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Bind(new IPEndPoint(IPAddress.Any, Port));
                listener.Listen(peers.Length);
            }
            catch (SocketException e)
            {
                listener?.Dispose();
                listener = null;
                error = e.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? "이 기기에서 이미 방을 열었습니다." : "방을 열지 못했습니다. 네트워크 권한을 확인하세요.";
                return false;
            }
            StopUdp();
            error = null;
            return true;
        }

        public bool Connect(string ipv4, out string error)
        {
            error = "이미 연결 중입니다.";
            if (disposed || listener != null || peers[0] != null) return false;
            ipv4 = ipv4?.Trim();
            if (!IPAddress.TryParse(ipv4, out var ip) || !Local(ip) || ip.ToString() != ipv4)
            {
                error = "같은 네트워크에 있는 방장의 IPv4 주소를 입력하세요.";
                return false;
            }
            Socket socket = null;
            try
            {
                socket = Tcp();
                socket.Connect(new IPEndPoint(ip, Port));
            }
            catch (SocketException e) when (socket != null && Pending(e.SocketErrorCode)) { }
            catch (SocketException)
            {
                socket?.Dispose();
                error = "방에 연결하지 못했습니다. 주소와 네트워크를 확인하세요.";
                return false;
            }
            StopUdp();
            peers[0] = new Peer { Socket = socket, Id = 0, Deadline = Now + 5 };
            error = null;
            return true;
        }

        private void Accept()
        {
            for (int i = 0; i < 4; i++)
            {
                int slot = Array.IndexOf(peers, null);
                if (slot < 0 || !listener.Poll(0, SelectMode.SelectRead)) return;
                Socket socket = listener.Accept();
                try
                {
                    if (!Local(((IPEndPoint)socket.RemoteEndPoint).Address)) continue;
                    socket.Blocking = false;
                    socket.NoDelay = true;
                    peers[slot] = new Peer { Socket = socket, Id = nextId++ };
                    socket = null;
                }
                finally { socket?.Dispose(); }
            }
        }

        public void Poll()
        {
            if (disposed) return;
            if (listener != null)
            {
                try { Accept(); }
                catch (SocketException) { } // A pending connection may have been reset before Accept.
            }
            else if (udp != null) ReadBeacons();

            for (int i = 0; i < peers.Length && !disposed; i++)
            {
                var p = peers[i];
                if (p == null) continue;
                try
                {
                    if (!p.Ready && !p.Closing)
                    {
                        if (p.Id == 0)
                        {
                            if (Now >= p.Deadline) p.Error = "연결 시간이 초과됐습니다.";
                            else if (p.Socket.Poll(0, SelectMode.SelectError)) p.Error = "방에 연결할 수 없습니다.";
                            else if (!p.Socket.Poll(0, SelectMode.SelectWrite)) continue;
                            else if ((int)p.Socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error) != 0)
                                p.Error = "방에 연결할 수 없습니다.";
                        }
                        if (p.Error == null)
                        {
                            p.Ready = true;
                            Connected?.Invoke(p.Id);
                        }
                    }
                    if (!disposed && p.Error == null && p.First < p.Last) Flush(p);
                    if (!disposed && p.Error == null && !p.Closing) Read(p);
                }
                catch (SocketException) { p.Error = "네트워크 연결이 끊겼습니다."; }
                if (disposed) return;
                if (p.Error == null && (!p.Closing || p.First < p.Last && Now < p.Deadline)) continue;
                peers[i] = null;
                p.Socket.Dispose();
                Disconnected?.Invoke(p.Id, p.Error ?? "연결을 종료했습니다.");
            }
        }

        // A big-endian two-byte length followed by that many payload bytes.
        // Retain partial frames and cap the work one peer can cause in a single update.
        private void Read(Peer p)
        {
            int messages = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                int start = 0;
                while (p.Buffered - start >= Header && messages < 32)
                {
                    int length = (p.Input[start] << 8) | p.Input[start + 1];
                    if (length < 1 || length > MaxFrame) { p.Error = "잘못된 데이터 크기입니다."; return; }
                    if (p.Buffered - start < length + Header) break;
                    var packet = new byte[length];
                    Buffer.BlockCopy(p.Input, start + Header, packet, 0, length);
                    start += length + Header;
                    messages++;
                    Received?.Invoke(p.Id, packet);
                    if (disposed || p.Closing || p.Error != null) return;
                }
                if (start > 0)
                {
                    p.Buffered -= start;
                    if (p.Buffered > 0) Buffer.BlockCopy(p.Input, start, p.Input, 0, p.Buffered);
                }
                if (pass == 2 || messages == 32 || !p.Socket.Poll(0, SelectMode.SelectRead)) return;
                int count = p.Socket.Receive(p.Input, p.Buffered, p.Input.Length - p.Buffered,
                    SocketFlags.None, out var error);
                if (Pending(error)) return;
                if (error != SocketError.Success || count <= 0) { p.Error = "상대방이 연결을 종료했습니다."; return; }
                p.Buffered += count;
            }
        }

        private Peer Find(int id)
        {
            foreach (var p in peers) if (p != null && p.Id == id) return p;
            return null;
        }

        public bool Send(int peer, byte[] packet)
        {
            var p = Find(peer);
            if (p == null || !p.Ready || p.Closing || p.Error != null ||
                packet == null || packet.Length < 1 || packet.Length > MaxFrame) return false;
            int size = packet.Length + Header;
            if (p.Last + size > p.Output.Length)
            {
                if (p.Last - p.First + size > p.Output.Length)
                {
                    p.Error = "연결이 느려 전송 대기 한도를 넘었습니다.";
                    return false;
                }
                p.Last -= p.First;
                Buffer.BlockCopy(p.Output, p.First, p.Output, 0, p.Last);
                p.First = 0;
            }
            p.Output[p.Last++] = (byte)(packet.Length >> 8);
            p.Output[p.Last++] = (byte)packet.Length;
            Buffer.BlockCopy(packet, 0, p.Output, p.Last, packet.Length);
            p.Last += packet.Length;
            try { Flush(p); }
            catch (SocketException) { p.Error = "데이터 전송에 실패했습니다."; }
            return p.Error == null;
        }

        private static void Flush(Peer p)
        {
            int written = p.Socket.Send(p.Output, p.First, p.Last - p.First, SocketFlags.None, out var error);
            if (Pending(error)) return;
            if (error != SocketError.Success || written <= 0) { p.Error = "데이터 전송에 실패했습니다."; return; }
            p.First += written;
            if (p.First == p.Last) p.First = p.Last = 0;
        }

        public void Close(int peer)
        {
            var p = Find(peer);
            if (p == null || p.Closing) return;
            p.Closing = true;
            p.Deadline = Now + .5; // Drain a final rejection/leave packet without stalling a frame.
        }

        public void Browse()
        {
            if (disposed || listener != null || peers[0] != null || udp != null) return;
            try
            {
                udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                udp.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Bind(new IPEndPoint(IPAddress.Any, Port));
            }
            catch (SocketException) { StopUdp(); }
        }

        // UDP never supplies a destination address. Join only the observed sender over TCP.
        public void Advertise(string room, int humans, bool playing)
        {
            if (listener == null || Now < nextBeacon) return;
            nextBeacon = Now + 1;
            if (humans < 1 || humans > 10 || string.IsNullOrWhiteSpace(room) || room.Length > MaxTitle) return;
            try
            {
                if (Utf8.GetByteCount(room) > MaxTitle) return;
                beacon[0] = (byte)'S'; beacon[1] = (byte)'F'; beacon[2] = (byte)'M'; beacon[3] = BeaconVersion;
                beacon[4] = (byte)humans;
                beacon[5] = playing ? (byte)1 : (byte)0;
                int size = 6 + Utf8.GetBytes(room, 0, room.Length, beacon, 6);
                udp ??= new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
                    { Blocking = false, EnableBroadcast = true };
                // Also support two people testing separate copies on the same computer.
                udp.SendTo(beacon, 0, size, SocketFlags.None, new IPEndPoint(IPAddress.Loopback, Port));
                udp.SendTo(beacon, 0, size, SocketFlags.None, new IPEndPoint(IPAddress.Broadcast, Port));
            }
            catch (SocketException) { StopUdp(); }
            catch (EncoderFallbackException) { }
        }

        private void ReadBeacons()
        {
            try
            {
                for (int i = 0; i < 8 && udp != null && listener == null; i++)
                {
                    if (!udp.Poll(0, SelectMode.SelectRead)) return;
                    int n = udp.ReceiveFrom(beacon, ref source);
                    if (n < 7 || n > 6 + MaxTitle || beacon[0] != 'S' || beacon[1] != 'F' ||
                        beacon[2] != 'M' || beacon[3] != BeaconVersion || beacon[4] < 1 || beacon[4] > 10 ||
                        beacon[5] > 1 || !(source is IPEndPoint endpoint) || !Local(endpoint.Address)) continue;
                    string name;
                    try { name = Utf8.GetString(beacon, 6, n - 6); }
                    catch (DecoderFallbackException) { continue; }
                    if (string.IsNullOrWhiteSpace(name) || name.IndexOf('<') >= 0 || name.IndexOf('>') >= 0) continue;
                    bool clean = true;
                    foreach (var c in name) if (char.IsControl(c)) clean = false;
                    if (clean) Found?.Invoke(endpoint.Address.ToString(), name, beacon[4], beacon[5] == 1);
                }
            }
            catch (SocketException) { } // Discovery is optional; manual IP entry remains available.
        }

        private void StopUdp()
        {
            udp?.Dispose();
            udp = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            listener?.Dispose();
            listener = null;
            StopUdp();
            for (int i = 0; i < peers.Length; i++)
            {
                peers[i]?.Socket.Dispose();
                peers[i] = null;
            }
        }
    }
}
