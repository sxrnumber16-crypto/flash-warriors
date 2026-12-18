using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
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

    /// LAN transport over TCP (port 7777), star topology: host is peer 1 and relays
    /// guest-vs-guest traffic. Lockstep inputs/hashes ride this transport.
    public sealed class LanManager
    {
        public const int Port = 7777;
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

        public int MyId { get; private set; } = 1;
        public bool IsHost { get; private set; }
        public bool Active { get; private set; }
        public Dictionary<int, string> Peers { get; } = new Dictionary<int, string>();
        public Dictionary<int, string> PeerChars { get; } = new Dictionary<int, string>();
        public string MyChar = "mh1";

        private TcpListener _listener;
        private TcpClient _clientToHost;
        private readonly Dictionary<int, TcpClient> _clients = new Dictionary<int, TcpClient>();
        private readonly ConcurrentQueue<NetMessage> _inbox = new ConcurrentQueue<NetMessage>();
        private readonly Dictionary<int, int> _relayFor = new Dictionary<int, int>();
        private int _nextPeerId = 1000;
        private volatile bool _running;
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
            Peers[1] = playerName;
            PeerChars[1] = MyChar;
            _running = true;
            var accept = new Thread(AcceptLoop) { IsBackground = true };
            accept.Start();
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
            _running = false;
            Active = false;
            try { _listener?.Stop(); } catch { }
            try { _clientToHost?.Close(); } catch { }
            foreach (TcpClient c in _clients.Values) { try { c.Close(); } catch { } }
            _clients.Clear();
            Peers.Clear();
            _relayFor.Clear();
            while (_inbox.TryDequeue(out _)) { }
        }

        public void SetRelay(int a, int b)
        {
            if (!IsHost) return;
            _relayFor[a] = b;
            _relayFor[b] = a;
        }

        public void ClearRelay()
        {
            _relayFor.Clear();
        }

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
            foreach (int id in new List<int>(_clients.Keys)) SendTo(id, MsgBracket, payload);
        }

        public void BroadcastTourneyStart(int size)
        {
            if (!IsHost) return;
            byte[] payload = WritePayload(w => w.Write(size));
            foreach (int id in new List<int>(_clients.Keys)) SendTo(id, MsgTourneyStart, payload);
        }

        public void Poll()
        {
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
                            Peers[MyId] = _myName;
                            PeerChars[MyId] = MyChar;
                            if (r.BaseStream.Position < r.BaseStream.Length) PeerChars[1] = r.ReadString();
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
                            Peers.Clear();
                            PeerChars.Clear();
                            for (int i = 0; i < count; i++) { Peers[ids[i]] = names[i]; PeerChars[ids[i]] = chars[i]; }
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
                            else if (IsHost && _relayFor.TryGetValue(from, out int target) && target == to)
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
                            else if (IsHost && _relayFor.TryGetValue(from, out int target) && target == to)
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
                            Peers.Remove(id);
                            PeerLeft?.Invoke(id);
                            break;
                        }
                    }
                }
            }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch { break; }
                int id = _nextPeerId += 7919;
                _clients[id] = client;
                var t = new Thread(() => ReadLoop(client, id)) { IsBackground = true };
                t.Start();
            }
        }

        private void ReadLoop(TcpClient client, int peerId)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                var header = new byte[5];
                while (_running)
                {
                    if (!ReadExact(stream, header, 5)) break;
                    byte type = header[0];
                    int len = BitConverter.ToInt32(header, 1);
                    if (len < 0 || len > 65536) break;
                    var payload = new byte[len];
                    if (len > 0 && !ReadExact(stream, payload, len)) break;
                    if (IsHost && type == MsgHello)
                    {
                        string name; string charKey = "mh1";
                        using (var ms = new MemoryStream(payload))
                        using (var r = new BinaryReader(ms))
                        {
                            name = r.ReadString();
                            if (ms.Position < ms.Length) charKey = r.ReadString();
                        }
                        Peers[peerId] = name;
                        PeerChars[peerId] = charKey;
                        SendRaw(client, MsgWelcome, WritePayload(w => { w.Write(peerId); w.Write(MyChar); }));
                        BroadcastLobby();
                        _inbox.Enqueue(new NetMessage { Type = 250, FromPeer = peerId, Payload = new byte[0] });
                        continue;
                    }
                    _inbox.Enqueue(new NetMessage { Type = type, FromPeer = peerId, Payload = payload });
                }
            }
            catch { }
            HandleDisconnect(peerId);
        }

        private void HandleDisconnect(int peerId)
        {
            if (!Active) return;
            if (IsHost && _clients.ContainsKey(peerId))
            {
                _clients.Remove(peerId);
                Peers.Remove(peerId);
                PeerChars.Remove(peerId);
                byte[] payload = WritePayload(w => w.Write(peerId));
                foreach (int id in new List<int>(_clients.Keys)) SendTo(id, MsgPeerLeft, payload);
                _inbox.Enqueue(new NetMessage { Type = MsgPeerLeft, FromPeer = peerId, Payload = payload });
                BroadcastLobby();
            }
            else if (!IsHost)
            {
                _inbox.Enqueue(new NetMessage { Type = MsgPeerLeft, FromPeer = 1, Payload = WritePayload(w => w.Write(1)) });
            }
        }

        private void BroadcastLobby()
        {
            if (!IsHost) return;
            byte[] payload = WritePayload(w =>
            {
                w.Write(Peers.Count);
                foreach (KeyValuePair<int, string> kv in Peers)
                {
                    w.Write(kv.Key);
                    w.Write(kv.Value);
                    w.Write(PeerChars.TryGetValue(kv.Key, out string ck) ? ck : "mh1");
                }
            });
            foreach (int id in new List<int>(_clients.Keys)) SendTo(id, MsgLobby, payload);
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
                if (_clients.TryGetValue(peerId, out TcpClient c)) SendRaw(c, type, payload);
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
