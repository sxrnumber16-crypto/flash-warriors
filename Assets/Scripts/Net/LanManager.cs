using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NeonClash.Sim;

namespace NeonClash.Net
{
    public sealed class NetMessage
    {
        public byte Type;
        public int FromPeer;
        public byte[] Payload;
    }

    public sealed class DiscoveredHost
    {
        public string Name;
        public string Ip;
        public string CharKey;
    }

    /// LAN transport over TCP (port 7777), star topology: host is peer 1 and relays
    /// guest-vs-guest traffic. Lockstep inputs/hashes ride this transport.
    ///
    /// Discovery (v4.5, no manual IP in the main flow): the host broadcasts a UDP
    /// beacon "FW1|name|char|7777" on port 7778 every 800 ms and answers TCP
    /// discovery probes (type 200 -> 201) on the game port. Joiners listen for
    /// beacons AND subnet-scan their /24s with TCP probes (gateway .1 first), so
    /// hotspot hosting works even where broadcast is filtered. Ready state and
    /// the pre-match countdown ride the same TCP transport.
    public sealed class LanManager
    {
        public const int Port = 7777;
        public const int DiscoveryPort = 7778;
        public const byte MsgHello = 1;
        public const byte MsgWelcome = 2;
        public const byte MsgLobby = 3;
        public const byte MsgMatchStart = 4;
        public const byte MsgAiMatch = 5;
        public const byte MsgInput = 6;
        public const byte MsgHash = 7;
        public const byte MsgResult = 8;
        public const byte MsgBracket = 9;
        public const byte MsgTourneyStart = 10;
        public const byte MsgPeerLeft = 11;
        public const byte MsgReady = 12;
        public const byte MsgCountdown = 13;
        public const byte MsgReadyState = 14;
        public const byte MsgProbe = 200;
        public const byte MsgProbeReply = 201;

        public event Action<int> PeerJoined;
        public event Action<int> PeerLeft;
        public event Action<int, int, int, int> MatchStartReceived; // seed, p1, p2, matchId
        public event Action<int, int, int, int, string> AiMatchReceived; // matchId, level, side, seed, oppName
        public event Action<int, int, int> InputReceived; // from, frame, mask
        public event Action<int, int, uint> HashReceived; // from, frame, hash
        public event Action<int, int, int, uint> ResultReceived; // matchId, from, winner, hash (host only)
        public event Action<string> BracketReceived;
        public event Action<int> TourneyStarted;
        public event Action<List<int>, List<string>, List<string>> LobbyUpdated;
        public event Action<List<DiscoveredHost>> HostsUpdated;
        public event Action ReadyChanged;
        public event Action<int> CountdownReceived; // seconds; <=0 cancels

        public int MyId { get; private set; } = 1;
        public bool IsHost { get; private set; }
        public bool Active { get; private set; }
        public bool Discovering { get; private set; }
        public bool MyReady { get; private set; }
        public string MyName => _myName;
        public Dictionary<int, string> Peers { get; } = new Dictionary<int, string>();
        public Dictionary<int, string> PeerChars { get; } = new Dictionary<int, string>();
        public HashSet<int> ReadyPeers { get; } = new HashSet<int>();
        public string MyChar = "mh1";

        private TcpListener _listener;
        private TcpClient _clientToHost;
        private readonly Dictionary<int, TcpClient> _clients = new Dictionary<int, TcpClient>();
        private readonly ConcurrentQueue<NetMessage> _inbox = new ConcurrentQueue<NetMessage>();
        private readonly ConcurrentQueue<List<DiscoveredHost>> _discoveryQueue = new ConcurrentQueue<List<DiscoveredHost>>();
        private readonly Dictionary<int, int> _relayFor = new Dictionary<int, int>();
        private readonly object _lock = new object();
        private int _nextPeerId = 1000;
        private volatile bool _running;
        private volatile bool _discovering;
        private UdpClient _udpListener;
        private readonly Dictionary<string, (DiscoveredHost Host, DateTime Seen)> _found =
            new Dictionary<string, (DiscoveredHost, DateTime)>();
        private string _myName = "PLAYER";

        public bool HostGame(string playerName, string charKey = "mh1")
        {
            Stop();
            _myName = playerName;
            MyChar = charKey;
            try
            {
                _listener = new TcpListener(IPAddress.Any, Port);
                _listener.Start();
            }
            catch (Exception)
            {
                return false;
            }
            IsHost = true;
            Active = true;
            MyId = 1;
            lock (_lock)
            {
                Peers[1] = playerName;
                PeerChars[1] = MyChar;
            }
            _running = true;
            new Thread(AcceptLoop) { IsBackground = true }.Start();
            new Thread(BeaconLoop) { IsBackground = true }.Start();
            return true;
        }

        public bool JoinGame(string ip, string playerName, string charKey = "mh1")
        {
            Stop();
            _myName = playerName;
            MyChar = charKey;
            try
            {
                _clientToHost = new TcpClient();
                _clientToHost.Connect(ip, Port);
            }
            catch (Exception)
            {
                return false;
            }
            IsHost = false;
            Active = true;
            MyId = 0;
            _running = true;
            var read = new Thread(() => ReadLoop(_clientToHost, 1)) { IsBackground = true };
            read.Start();
            SendRaw(_clientToHost, MsgHello, WritePayload(w => { w.Write(playerName); w.Write(MyChar); }));
            return true;
        }

        public void Stop()
        {
            StopDiscovery();
            _running = false;
            Active = false;
            MyReady = false;
            try { _listener?.Stop(); } catch { }
            try { _clientToHost?.Close(); } catch { }
            lock (_lock)
            {
                foreach (TcpClient c in _clients.Values) { try { c.Close(); } catch { } }
                _clients.Clear();
                Peers.Clear();
                PeerChars.Clear();
                ReadyPeers.Clear();
                _relayFor.Clear();
            }
            while (_inbox.TryDequeue(out _)) { }
            while (_discoveryQueue.TryDequeue(out _)) { }
        }

        public void SetRelay(int a, int b)
        {
            if (!IsHost) return;
            lock (_lock)
            {
                _relayFor[a] = b;
                _relayFor[b] = a;
            }
        }

        public void ClearRelay()
        {
            lock (_lock) _relayFor.Clear();
        }

        // ---------- ready + countdown ----------

        public bool IsReady(int peerId)
        {
            lock (_lock) return ReadyPeers.Contains(peerId);
        }

        public bool AllReady()
        {
            lock (_lock)
            {
                if (Peers.Count == 0) return false;
                foreach (int id in Peers.Keys)
                    if (!ReadyPeers.Contains(id)) return false;
                return true;
            }
        }

        public void SetMyReady(bool ready)
        {
            if (!Active) return;
            MyReady = ready;
            if (IsHost)
            {
                lock (_lock)
                {
                    if (ready) ReadyPeers.Add(1); else ReadyPeers.Remove(1);
                }
                BroadcastReadyState();
                ReadyChanged?.Invoke();
            }
            else
            {
                lock (_lock)
                {
                    if (ready) ReadyPeers.Add(MyId); else ReadyPeers.Remove(MyId);
                }
                SendRaw(_clientToHost, MsgReady, new[] { (byte)(ready ? 1 : 0) });
                ReadyChanged?.Invoke();
            }
        }

        /// Host -> all: start (seconds > 0) or cancel (seconds <= 0) the
        /// pre-match countdown. The host's own UI is driven by Main directly.
        public void SendCountdown(int seconds)
        {
            if (!IsHost) return;
            byte[] payload = WritePayload(w => w.Write(seconds));
            foreach (int id in ClientIds()) SendTo(id, MsgCountdown, payload);
        }

        private void BroadcastReadyState()
        {
            if (!IsHost) return;
            byte[] payload;
            lock (_lock)
            {
                payload = WritePayload(w =>
                {
                    w.Write(ReadyPeers.Count);
                    foreach (int id in ReadyPeers) w.Write(id);
                });
            }
            foreach (int id in ClientIds()) SendTo(id, MsgReadyState, payload);
        }

        private List<int> ClientIds()
        {
            lock (_lock) return new List<int>(_clients.Keys);
        }

        // ---------- discovery ----------

        private string BeaconText() => "FW1|" + _myName + "|" + MyChar + "|" + Port;

        private void BeaconLoop()
        {
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                udp.EnableBroadcast = true;
                var ep = new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
                while (_running)
                {
                    try
                    {
                        byte[] data = Encoding.UTF8.GetBytes(BeaconText());
                        udp.Send(data, data.Length, ep);
                    }
                    catch { /* broadcast unavailable (e.g. VM): TCP scan still finds us */ }
                    Thread.Sleep(800);
                }
            }
            catch { }
            finally { try { udp?.Close(); } catch { } }
        }

        public void StartDiscovery()
        {
            if (_discovering) return;
            _discovering = true;
            Discovering = true;
            lock (_lock) _found.Clear();
            new Thread(UdpListenLoop) { IsBackground = true }.Start();
            new Thread(ScanLoop) { IsBackground = true }.Start();
            EnqueueHostSnapshot();
        }

        public void StopDiscovery()
        {
            _discovering = false;
            Discovering = false;
            try { _udpListener?.Close(); } catch { }
            _udpListener = null;
        }

        private void UdpListenLoop()
        {
            UdpClient udp = null;
            try
            {
                udp = new UdpClient(DiscoveryPort);
                udp.EnableBroadcast = true;
                udp.Client.ReceiveTimeout = 500;
                _udpListener = udp;
                while (_discovering)
                {
                    try
                    {
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref ep);
                        RecordBeacon(data, ep.Address.ToString());
                    }
                    catch (SocketException) { /* timeout: loop */ }
                    catch { if (!_discovering) break; }
                }
            }
            catch { /* UDP blocked/unavailable: subnet scan is the fallback */ }
            finally { try { udp?.Close(); } catch { } }
        }

        private void RecordBeacon(byte[] data, string ip)
        {
            try
            {
                string s = Encoding.UTF8.GetString(data);
                string[] parts = s.Split('|');
                if (parts.Length >= 4 && parts[0] == "FW1")
                    RecordHost(parts[1], ip, parts[2]);
            }
            catch { }
        }

        private void RecordHost(string name, string ip, string charKey)
        {
            lock (_lock)
            {
                bool isNew = !_found.ContainsKey(ip);
                _found[ip] = (new DiscoveredHost { Name = name, Ip = ip, CharKey = charKey }, DateTime.UtcNow);
                if (isNew) EnqueueHostSnapshotLocked();
            }
        }

        private void EnqueueHostSnapshot()
        {
            lock (_lock) EnqueueHostSnapshotLocked();
        }

        private void EnqueueHostSnapshotLocked()
        {
            var list = new List<DiscoveredHost>();
            foreach (var kv in _found) list.Add(kv.Value.Host);
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            _discoveryQueue.Enqueue(list);
        }

        private void ScanLoop()
        {
            while (_discovering)
            {
                try { ScanOnce(); } catch { }
                PruneStaleHosts();
                for (int i = 0; i < 40 && _discovering; i++) Thread.Sleep(100);
            }
        }

        private void PruneStaleHosts()
        {
            bool changed = false;
            lock (_lock)
            {
                var stale = new List<string>();
                foreach (var kv in _found)
                    if ((DateTime.UtcNow - kv.Value.Seen).TotalSeconds > 10) stale.Add(kv.Key);
                foreach (string ip in stale) { _found.Remove(ip); changed = true; }
                if (changed) EnqueueHostSnapshotLocked();
            }
        }

        private void ScanOnce()
        {
            var queue = new ConcurrentQueue<string>(BuildCandidates());
            int workers = Math.Min(32, Math.Max(1, queue.Count));
            var threads = new List<Thread>();
            for (int i = 0; i < workers; i++)
            {
                var t = new Thread(() =>
                {
                    while (_discovering && queue.TryDequeue(out string ip)) Probe(ip);
                }) { IsBackground = true };
                threads.Add(t);
                t.Start();
            }
            foreach (Thread t in threads) t.Join(30000);
        }

        private static List<string> BuildCandidates()
        {
            var ownIps = new HashSet<string>();
            var subnets = new List<string>();
            void AddLocalIp(string ip)
            {
                ownIps.Add(ip);
                string[] p = ip.Split('.');
                if (p.Length == 4)
                {
                    string subnet = p[0] + "." + p[1] + "." + p[2];
                    if (!subnets.Contains(subnet)) subnets.Add(subnet);
                }
            }
            try
            {
                foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (ip.AddressFamily == AddressFamily.InterNetwork) AddLocalIp(ip.ToString());
            }
            catch { }
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork) AddLocalIp(ua.Address.ToString());
                }
            }
            catch { }
            var ordered = new List<string>();
            var seen = new HashSet<string>();
            void Add(string ip)
            {
                if (!ownIps.Contains(ip) && seen.Add(ip)) ordered.Add(ip);
            }
            foreach (string subnet in subnets) Add(subnet + ".1"); // hotspot gateway first
            Add("127.0.0.1");
            foreach (string subnet in subnets)
                for (int i = 2; i <= 254; i++) Add(subnet + "." + i);
            return ordered;
        }

        private void Probe(string ip)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(ip, Port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(200)) return;
                client.EndConnect(ar);
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = 300;
                stream.WriteTimeout = 300;
                SendRaw(client, MsgProbe, Encoding.UTF8.GetBytes("FW-DISCOVER"));
                if (TryReadFrame(stream, out byte type, out byte[] payload) && type == MsgProbeReply)
                {
                    string[] parts = Encoding.UTF8.GetString(payload).Split('|');
                    if (parts.Length >= 4 && parts[0] == "FW1")
                        RecordHost(parts[1], ip, parts[2]);
                }
            }
            catch { }
            finally { try { client?.Close(); } catch { } }
        }

        // ---------- match traffic ----------

        public void SendInput(int toPeer, int frame, InputState input)
        {
            SendTo(toPeer, MsgInput, WritePayload(w =>
            {
                w.Write(MyId);
                w.Write(toPeer);
                w.Write(frame);
                w.Write(input.Encode());
            }));
        }

        public void SendHash(int toPeer, int frame, uint hash)
        {
            SendTo(toPeer, MsgHash, WritePayload(w =>
            {
                w.Write(MyId);
                w.Write(toPeer);
                w.Write(frame);
                w.Write(hash);
            }));
        }

        public void SendMatchStart(int seed, int p1Peer, int p2Peer, int matchId)
        {
            byte[] payload = WritePayload(w =>
            {
                w.Write(seed);
                w.Write(p1Peer);
                w.Write(p2Peer);
                w.Write(matchId);
            });
            SendTo(p1Peer, MsgMatchStart, payload);
            SendTo(p2Peer, MsgMatchStart, payload);
        }

        public void SendAiMatch(int toPeer, int matchId, int oppLevel, int mySide, int seed, string oppName)
        {
            SendTo(toPeer, MsgAiMatch, WritePayload(w =>
            {
                w.Write(matchId);
                w.Write(oppLevel);
                w.Write(mySide);
                w.Write(seed);
                w.Write(oppName);
            }));
        }

        public void SendResult(int matchId, int winnerPeer, uint hash)
        {
            byte[] payload = WritePayload(w =>
            {
                w.Write(matchId);
                w.Write(MyId);
                w.Write(winnerPeer);
                w.Write(hash);
            });
            if (IsHost)
            {
                _inbox.Enqueue(new NetMessage { Type = MsgResult, FromPeer = MyId, Payload = payload });
            }
            else
            {
                SendRaw(_clientToHost, MsgResult, payload);
            }
        }

        public void BroadcastBracket(string json)
        {
            if (!IsHost) return;
            byte[] payload = WritePayload(w => w.Write(json));
            foreach (int id in ClientIds()) SendTo(id, MsgBracket, payload);
        }

        public void BroadcastTourneyStart(int size)
        {
            if (!IsHost) return;
            byte[] payload = WritePayload(w => w.Write(size));
            foreach (int id in ClientIds()) SendTo(id, MsgTourneyStart, payload);
        }

        public void Poll()
        {
            List<DiscoveredHost> latestHosts = null;
            while (_discoveryQueue.TryDequeue(out List<DiscoveredHost> hosts)) latestHosts = hosts;
            if (latestHosts != null) HostsUpdated?.Invoke(latestHosts);

            while (_inbox.TryDequeue(out NetMessage msg))
            {
                using (var ms = new MemoryStream(msg.Payload))
                using (var r = new BinaryReader(ms))
                {
                    switch (msg.Type)
                    {
                        case 250:
                            PeerJoined?.Invoke(msg.FromPeer);
                            break;
                        case MsgWelcome:
                            MyId = r.ReadInt32();
                            lock (_lock)
                            {
                                Peers[MyId] = _myName;
                                PeerChars[MyId] = MyChar;
                                if (r.BaseStream.Position < r.BaseStream.Length) PeerChars[1] = r.ReadString();
                            }
                            break;
                        case MsgLobby:
                        {
                            int count = r.ReadInt32();
                            var ids = new List<int>();
                            var names = new List<string>();
                            var chars = new List<string>();
                            for (int i = 0; i < count; i++)
                            {
                                ids.Add(r.ReadInt32());
                                names.Add(r.ReadString());
                                chars.Add(r.BaseStream.Position < r.BaseStream.Length ? r.ReadString() : "mh1");
                            }
                            lock (_lock)
                            {
                                Peers.Clear();
                                PeerChars.Clear();
                                for (int i = 0; i < count; i++) { Peers[ids[i]] = names[i]; PeerChars[ids[i]] = chars[i]; }
                            }
                            LobbyUpdated?.Invoke(ids, names, chars);
                            break;
                        }
                        case MsgMatchStart:
                            MatchStartReceived?.Invoke(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                            break;
                        case MsgAiMatch:
                            AiMatchReceived?.Invoke(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadString());
                            break;
                        case MsgInput:
                        {
                            int from = r.ReadInt32();
                            int to = r.ReadInt32();
                            int frame = r.ReadInt32();
                            int mask = r.ReadInt32();
                            if (to == MyId) InputReceived?.Invoke(from, frame, mask);
                            else if (IsHost && RelayTarget(from, out int target) && target == to)
                                SendTo(to, MsgInput, msg.Payload);
                            break;
                        }
                        case MsgHash:
                        {
                            int from = r.ReadInt32();
                            int to = r.ReadInt32();
                            int frame = r.ReadInt32();
                            uint hash = r.ReadUInt32();
                            if (to == MyId) HashReceived?.Invoke(from, frame, hash);
                            else if (IsHost && RelayTarget(from, out int target) && target == to)
                                SendTo(to, MsgHash, msg.Payload);
                            break;
                        }
                        case MsgResult:
                        {
                            int matchId = r.ReadInt32();
                            int from = r.ReadInt32();
                            int winner = r.ReadInt32();
                            uint hash = r.ReadUInt32();
                            ResultReceived?.Invoke(matchId, from, winner, hash);
                            break;
                        }
                        case MsgBracket:
                            BracketReceived?.Invoke(r.ReadString());
                            break;
                        case MsgTourneyStart:
                            TourneyStarted?.Invoke(r.ReadInt32());
                            break;
                        case MsgPeerLeft:
                        {
                            int id = r.ReadInt32();
                            lock (_lock)
                            {
                                Peers.Remove(id);
                                ReadyPeers.Remove(id);
                            }
                            PeerLeft?.Invoke(id);
                            break;
                        }
                        case MsgReady:
                        {
                            if (!IsHost) break;
                            bool ready = msg.Payload.Length > 0 && msg.Payload[0] != 0;
                            lock (_lock)
                            {
                                if (ready) ReadyPeers.Add(msg.FromPeer); else ReadyPeers.Remove(msg.FromPeer);
                            }
                            BroadcastReadyState();
                            ReadyChanged?.Invoke();
                            break;
                        }
                        case MsgReadyState:
                        {
                            int count = r.ReadInt32();
                            lock (_lock)
                            {
                                ReadyPeers.Clear();
                                for (int i = 0; i < count; i++) ReadyPeers.Add(r.ReadInt32());
                                MyReady = ReadyPeers.Contains(MyId);
                            }
                            ReadyChanged?.Invoke();
                            break;
                        }
                        case MsgCountdown:
                            CountdownReceived?.Invoke(r.ReadInt32());
                            break;
                    }
                }
            }
        }

        private bool RelayTarget(int from, out int target)
        {
            lock (_lock) return _relayFor.TryGetValue(from, out target);
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch { break; }
                new Thread(() => HandleConnection(client)) { IsBackground = true }.Start();
            }
        }

        /// First frame decides: discovery probe (answer + close, never a peer)
        /// or a real guest Hello (register peer, then the normal read loop).
        private void HandleConnection(TcpClient client)
        {
            int peerId = -1;
            try
            {
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = 10000;
                if (!TryReadFrame(stream, out byte type, out byte[] payload))
                {
                    try { client.Close(); } catch { }
                    return;
                }
                if (type == MsgProbe)
                {
                    SendRaw(client, MsgProbeReply, Encoding.UTF8.GetBytes(BeaconText()));
                    try { client.Close(); } catch { }
                    return;
                }
                if (type != MsgHello)
                {
                    try { client.Close(); } catch { }
                    return;
                }
                stream.ReadTimeout = Timeout.Infinite;
                peerId = _nextPeerId += 7919;
                string name; string charKey = "mh1";
                using (var ms = new MemoryStream(payload))
                using (var r = new BinaryReader(ms))
                {
                    name = r.ReadString();
                    if (ms.Position < ms.Length) charKey = r.ReadString();
                }
                lock (_lock)
                {
                    _clients[peerId] = client;
                    Peers[peerId] = name;
                    PeerChars[peerId] = charKey;
                    ReadyPeers.Remove(peerId);
                }
                SendRaw(client, MsgWelcome, WritePayload(w => { w.Write(peerId); w.Write(MyChar); }));
                BroadcastLobby();
                BroadcastReadyState();
                _inbox.Enqueue(new NetMessage { Type = 250, FromPeer = peerId, Payload = new byte[0] });
                ReadFrames(client, peerId);
            }
            catch { }
            if (peerId > 0) HandleDisconnect(peerId);
            else { try { client.Close(); } catch { } }
        }

        private void ReadLoop(TcpClient client, int peerId)
        {
            ReadFrames(client, peerId);
            HandleDisconnect(peerId);
        }

        private void ReadFrames(TcpClient client, int peerId)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                while (_running)
                {
                    if (!TryReadFrame(stream, out byte type, out byte[] payload)) break;
                    _inbox.Enqueue(new NetMessage { Type = type, FromPeer = peerId, Payload = payload });
                }
            }
            catch { }
        }

        private void HandleDisconnect(int peerId)
        {
            if (!Active) return;
            if (IsHost)
            {
                bool known;
                lock (_lock)
                {
                    known = _clients.ContainsKey(peerId);
                    if (known)
                    {
                        _clients.Remove(peerId);
                        Peers.Remove(peerId);
                        PeerChars.Remove(peerId);
                        ReadyPeers.Remove(peerId);
                    }
                }
                if (!known) return;
                byte[] payload = WritePayload(w => w.Write(peerId));
                foreach (int id in ClientIds()) SendTo(id, MsgPeerLeft, payload);
                _inbox.Enqueue(new NetMessage { Type = MsgPeerLeft, FromPeer = peerId, Payload = payload });
                BroadcastLobby();
                BroadcastReadyState();
            }
            else
            {
                _inbox.Enqueue(new NetMessage { Type = MsgPeerLeft, FromPeer = 1, Payload = WritePayload(w => w.Write(1)) });
            }
        }

        private void BroadcastLobby()
        {
            if (!IsHost) return;
            byte[] payload;
            lock (_lock)
            {
                payload = WritePayload(w =>
                {
                    w.Write(Peers.Count);
                    foreach (KeyValuePair<int, string> kv in Peers)
                    {
                        w.Write(kv.Key);
                        w.Write(kv.Value);
                        w.Write(PeerChars.TryGetValue(kv.Key, out string ck) ? ck : "mh1");
                    }
                });
            }
            foreach (int id in ClientIds()) SendTo(id, MsgLobby, payload);
        }

        private void SendTo(int peerId, byte type, byte[] payload)
        {
            if (peerId == MyId)
            {
                _inbox.Enqueue(new NetMessage { Type = type, FromPeer = MyId, Payload = payload });
                return;
            }
            if (IsHost)
            {
                TcpClient c;
                lock (_lock) _clients.TryGetValue(peerId, out c);
                if (c != null) SendRaw(c, type, payload);
            }
            else
            {
                SendRaw(_clientToHost, type, payload);
            }
        }

        private static void SendRaw(TcpClient client, byte type, byte[] payload)
        {
            if (client == null) return;
            try
            {
                NetworkStream stream = client.GetStream();
                lock (stream)
                {
                    stream.WriteByte(type);
                    byte[] lenBytes = BitConverter.GetBytes(payload.Length);
                    stream.Write(lenBytes, 0, 4);
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush();
                }
            }
            catch { }
        }

        private static bool TryReadFrame(NetworkStream stream, out byte type, out byte[] payload)
        {
            type = 0;
            payload = null;
            var header = new byte[5];
            if (!ReadExact(stream, header, 5)) return false;
            type = header[0];
            int len = BitConverter.ToInt32(header, 1);
            if (len < 0 || len > 65536) return false;
            payload = new byte[len];
            return len == 0 || ReadExact(stream, payload, len);
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        private static byte[] WritePayload(Action<BinaryWriter> fill)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, Encoding.UTF8, true)) fill(w);
                return ms.ToArray();
            }
        }
    }
}
