using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace NexusIT.Core
{
    public enum NetClientStatus { Connecting, Joined, Failed, Closed }

    /// <summary>
    /// NEXUS CONNECT client. Keeps a replica of the host's Simulation that is never ticked by real time:
    /// it only advances when the host says so and only runs commands the host has accepted, in the host's order.
    /// </summary>
    public sealed class NetClient : IDisposable
    {
        readonly ContentDatabase _content;
        readonly Func<byte[], GameState> _deserialize;
        readonly string _build;
        readonly string _name;
        readonly List<KeyValuePair<MsgType, byte[]>> _inbox = new List<KeyValuePair<MsgType, byte[]>>();
        readonly Dictionary<int, NetPlayer> _players = new Dictionary<int, NetPlayer>();
        TcpClient _tcp;
        Task _connectTask;
        INetLink _link;
        double _connectStarted = -1;
        NetConnection _conn;
        int _seq;
        bool _awaitingResync;

        public NetClientStatus Status { get; private set; } = NetClientStatus.Connecting;
        public string Error { get; private set; }
        public int PlayerId { get; private set; } = -1;
        public Simulation Sim { get; private set; }
        public int Resyncs { get; private set; }
        public int HashChecks { get; private set; }

        /// <summary>A new Simulation replaced the old one (join or resync).</summary>
        public event Action<Simulation> SimReplaced;
        /// <summary>One of this client's own commands came back from the host: (seq, command, local result).</summary>
        public event Action<int, Command, CommandResult> OwnCommandApplied;
        /// <summary>The host refused a command before running it (seq, reason).</summary>
        public event Action<int, string> CommandRefused;
        public event Action PlayersChanged;

        public NetClient(ContentDatabase content, Func<byte[], GameState> deserialize, string name, string build)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _deserialize = deserialize ?? throw new ArgumentNullException(nameof(deserialize));
            _name = name ?? "";
            _build = build ?? "";
        }

        public IEnumerable<NetPlayer> Players => _players.Values;

        public NetPlayer Player(int id) => _players.TryGetValue(id, out var p) ? p : null;

        public void Connect(string host, int port)
        {
            try
            {
                _tcp = new TcpClient { NoDelay = true };
                _connectTask = _tcp.ConnectAsync(host, port);
                Status = NetClientStatus.Connecting;
            }
            catch (Exception e) { Fail("Verbindung fehlgeschlagen: " + e.Message); }
        }

        /// <summary>Joins over an already created link (e.g. a relay). It may still be connecting.</summary>
        public void Connect(INetLink link)
        {
            _link = link ?? throw new ArgumentNullException(nameof(link));
            Status = NetClientStatus.Connecting;
        }

        /// <summary>Parses "host", "host:port" or "[v6]:port".</summary>
        public static bool ParseAddress(string text, out string host, out int port)
        {
            host = null; port = NetProtocol.DefaultPort;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (InviteCode.TryDecode(text, out var invited, out var invitedPort)) { host = invited.ToString(); port = invitedPort; return true; }
            if (text.StartsWith("["))
            {
                int end = text.IndexOf(']');
                if (end < 0) return false;
                host = text.Substring(1, end - 1);
                string rest = text.Substring(end + 1);
                if (rest.StartsWith(":") && !int.TryParse(rest.Substring(1), out port)) return false;
            }
            else
            {
                int colon = text.LastIndexOf(':');
                if (colon > 0 && text.IndexOf(':') == colon)
                {
                    host = text.Substring(0, colon);
                    if (!int.TryParse(text.Substring(colon + 1), out port)) return false;
                }
                else host = text;
            }
            return host.Length > 0 && port > 0 && port < 65536;
        }

        public void Poll(double nowSeconds)
        {
            if (Status == NetClientStatus.Failed || Status == NetClientStatus.Closed) return;
            if (_conn == null && _link != null)
            {
                if (_connectStarted < 0) _connectStarted = nowSeconds;
                if (_link.State == NetLinkState.Closed) { Fail(_link.CloseReason ?? "Host nicht erreichbar."); return; }
                if (_link.State == NetLinkState.Connecting)
                {
                    if (nowSeconds - _connectStarted > NetProtocol.LinkConnectTimeoutSeconds) Fail("Zeitüberschreitung: Host nicht erreichbar.");
                    return;
                }
                _conn = new NetConnection(_link, NetProtocol.MaxHostFrame);
                SendHello();
            }
            if (_conn == null)
            {
                if (_connectTask == null) return;
                if (_connectStarted < 0) _connectStarted = nowSeconds;
                if (!_connectTask.IsCompleted)
                {
                    if (nowSeconds - _connectStarted > NetProtocol.ConnectTimeoutSeconds) Fail("Zeitüberschreitung: Host nicht erreichbar.");
                    return;
                }
                if (_connectTask.IsFaulted || !_tcp.Connected)
                {
                    var ex = _connectTask.Exception?.GetBaseException();
                    Fail("Host nicht erreichbar" + (ex != null ? ": " + ex.Message : "."));
                    return;
                }
                _conn = new NetConnection(_tcp.Client, NetProtocol.MaxHostFrame);
                SendHello();
            }

            _inbox.Clear();
            _conn.Receive(_inbox);
            foreach (var m in _inbox)
            {
                if (Status == NetClientStatus.Failed || Status == NetClientStatus.Closed) break;
                try { Handle(m.Key, m.Value); }
                catch (Exception e) { Fail("Fehlerhafte Daten vom Host: " + e.Message); }
            }
            if (_conn.Closed && Status != NetClientStatus.Failed && Status != NetClientStatus.Closed)
                Fail(_conn.CloseReason ?? "Verbindung verloren.");
        }

        void Handle(MsgType type, byte[] payload)
        {
            using (var r = new BinaryReader(new MemoryStream(payload)))
            {
                switch (type)
                {
                    case MsgType.Reject:
                        Fail(r.ReadString());
                        return;
                    case MsgType.Welcome:
                        PlayerId = r.ReadInt32();
                        LoadSnapshot(r);
                        Status = NetClientStatus.Joined;
                        return;
                    case MsgType.Snapshot:
                        LoadSnapshot(r);
                        Resyncs++;
                        _awaitingResync = false;
                        return;
                }
                if (Sim == null) return; // nothing below makes sense before Welcome

                switch (type)
                {
                    case MsgType.Tick:
                    {
                        long target = r.ReadInt64();
                        long diff = target - Sim.State.minute;
                        if (diff > 0) Sim.AdvanceMinutes((int)Math.Min(diff, int.MaxValue));
                        break;
                    }
                    case MsgType.CmdApplied:
                    {
                        int origin = r.ReadInt32();
                        int seq = r.ReadInt32();
                        var cmd = NetProtocol.ReadCommand(r);
                        CommandResult res;
                        try { res = Sim.Execute(cmd); }
                        catch (Exception e) { res = CommandResult.Fail("Befehl konnte nicht ausgeführt werden: " + e.Message); }
                        if (origin == PlayerId) OwnCommandApplied?.Invoke(seq, cmd, res);
                        break;
                    }
                    case MsgType.CmdRefused:
                    {
                        int seq = r.ReadInt32();
                        CommandRefused?.Invoke(seq, r.ReadString());
                        break;
                    }
                    case MsgType.Hash:
                    {
                        long minute = r.ReadInt64();
                        ulong hash = r.ReadUInt64();
                        if (minute != Sim.State.minute) break; // stale; the next one will match
                        HashChecks++;
                        if (hash != NetProtocol.StateHash(Sim.State)) RequestResync();
                        break;
                    }
                    case MsgType.Pose:
                    {
                        int id = r.ReadInt32();
                        var pose = new NetPose { x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), yaw = r.ReadSingle(), valid = true };
                        if (id != PlayerId && _players.TryGetValue(id, out var pl)) pl.pose = pose;
                        break;
                    }
                    case MsgType.Players:
                    {
                        int n = r.ReadInt32();
                        var seen = new HashSet<int>();
                        for (int i = 0; i < n && i < 64; i++)
                        {
                            int id = r.ReadInt32();
                            string name = r.ReadString();
                            seen.Add(id);
                            if (_players.TryGetValue(id, out var pl)) pl.name = name;
                            else _players[id] = new NetPlayer { id = id, name = name };
                        }
                        var gone = new List<int>();
                        foreach (var id in _players.Keys) if (!seen.Contains(id)) gone.Add(id);
                        foreach (var id in gone) _players.Remove(id);
                        PlayersChanged?.Invoke();
                        break;
                    }
                    case MsgType.Bye:
                        Status = NetClientStatus.Closed;
                        Error = r.ReadString();
                        _conn.Close(Error);
                        break;
                }
            }
        }

        void LoadSnapshot(BinaryReader r)
        {
            int len = r.ReadInt32();
            var state = _deserialize(r.ReadBytes(len));
            if (state == null) throw new InvalidDataException("Spielstand vom Host ist leer.");
            Sim = new Simulation(state, _content);
            SimReplaced?.Invoke(Sim);
        }

        public void RequestResync()
        {
            if (_awaitingResync || _conn == null) return;
            _awaitingResync = true;
            using (var msg = NetProtocol.Begin(MsgType.ResyncRequest)) _conn.Send(msg.Frame());
        }

        /// <summary>Sends a command to the host. Returns its sequence number; the effect arrives with CmdApplied.</summary>
        public int SendCommand(Command cmd)
        {
            if (Status != NetClientStatus.Joined) return -1;
            int seq = ++_seq;
            using (var msg = NetProtocol.Begin(MsgType.CmdRequest))
            {
                msg.W.Write(seq);
                NetProtocol.WriteCommand(msg.W, cmd);
                _conn.Send(msg.Frame());
            }
            return seq;
        }

        public void SendPose(NetPose pose)
        {
            if (Status != NetClientStatus.Joined) return;
            using (var msg = NetProtocol.Begin(MsgType.Pose))
            {
                msg.W.Write(PlayerId); msg.W.Write(pose.x); msg.W.Write(pose.y); msg.W.Write(pose.z); msg.W.Write(pose.yaw);
                _conn.Send(msg.Frame());
            }
        }

        void Fail(string reason)
        {
            Error = reason;
            Status = NetClientStatus.Failed;
            _conn?.Close(reason);
            _link?.Close();
            try { _tcp?.Close(); } catch { }
        }

        public void Dispose()
        {
            if (_conn != null && !_conn.Closed && Status == NetClientStatus.Joined)
            {
                using (var msg = NetProtocol.Begin(MsgType.Bye)) { msg.W.Write("Spieler hat das Spiel verlassen."); _conn.Send(msg.Frame()); }
            }
            if (Status == NetClientStatus.Connecting || Status == NetClientStatus.Joined) Status = NetClientStatus.Closed;
            _conn?.Close("Beendet.");
            _link?.Close();
            try { _tcp?.Close(); } catch { }
        }

        void SendHello()
        {
            using (var msg = NetProtocol.Begin(MsgType.Hello))
            {
                msg.W.Write(NetProtocol.Version);
                msg.W.Write(_build);
                msg.W.Write(_name);
                _conn.Send(msg.Frame());
            }
        }

        /// <summary>Test hook: raw frame to the host, e.g. to check that the host rejects bad input.</summary>
        public void SendRaw(byte[] frame) => _conn?.Send(frame);
    }
}
