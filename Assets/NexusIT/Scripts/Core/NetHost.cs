using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace NexusIT.Core
{
    /// <summary>
    /// NEXUS CONNECT host. Runs next to the host's own Simulation (which stays the only one that is
    /// ticked by real time). Everything that changes the state reaches the clients as an ordered stream:
    /// Tick (advance to minute N) and CmdApplied (run this command now). Clients replay the stream on
    /// their copy; an hourly hash check catches drift and answers it with a full snapshot.
    ///
    /// What this does NOT protect against: a modified host. The host decides everything, so whoever
    /// hosts must be trusted by the other players. Clients cannot pick their player id, spoof commands
    /// for others, flood the host or send oversized data.
    /// </summary>
    public sealed class NetHost : IDisposable
    {
        sealed class Peer
        {
            public NetConnection conn;
            public int id = -1;          // -1 until Hello was accepted
            public string name;
            public double connectedAt;
            public float tokens = NetProtocol.CommandBurst;
            public double lastRefill;
            public NetPose pose;
            public int resyncs;
        }

        readonly TcpListener _listener;
        readonly Func<GameState, byte[]> _serialize;
        readonly string _build;
        readonly List<Peer> _peers = new List<Peer>();
        readonly List<KeyValuePair<MsgType, byte[]>> _inbox = new List<KeyValuePair<MsgType, byte[]>>();
        long _sentMinute;
        double _now;

        public Simulation Sim { get; private set; }
        public int Port { get; }
        public string HostName { get; set; }
        public NetPose HostPose;
        public int ResyncsSent { get; private set; }

        /// <summary>A line for the HUD: someone joined, left, was refused.</summary>
        public event Action<string> Info;
        /// <summary>The result of a client's command, after the host ran it (origin player id, command, result).</summary>
        public event Action<int, Command, CommandResult> RemoteCommandApplied;

        public NetHost(Simulation sim, Func<GameState, byte[]> serialize, string hostName, string build, int port = NetProtocol.DefaultPort, bool loopbackOnly = false)
        {
            Sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _serialize = serialize ?? throw new ArgumentNullException(nameof(serialize));
            _build = build ?? "";
            HostName = NetProtocol.CleanName(hostName, 0);
            _listener = new TcpListener(loopbackOnly ? IPAddress.Loopback : IPAddress.Any, port);
            _listener.Start(8);
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _sentMinute = sim.State.minute;
        }

        public List<NetPlayer> Players()
        {
            var list = new List<NetPlayer> { new NetPlayer { id = 0, name = HostName, pose = HostPose } };
            foreach (var p in _peers) if (p.id > 0 && !p.conn.Closed) list.Add(new NetPlayer { id = p.id, name = p.name, pose = p.pose });
            return list;
        }

        public int ClientCount { get { int n = 0; foreach (var p in _peers) if (p.id > 0 && !p.conn.Closed) n++; return n; } }

        /// <summary>The host replaced its simulation (e.g. loaded a save): every client gets the new state.</summary>
        public void ReplaceSim(Simulation sim)
        {
            Sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _sentMinute = sim.State.minute;
            foreach (var p in _peers) if (p.id > 0) SendSnapshot(p, MsgType.Snapshot);
        }

        // ------------------------------------------------------------------ host side of the game loop

        /// <summary>Call right after the host's Sim.Tick: clients advance to the same minute, plus an hourly hash check.</summary>
        public void AfterTick()
        {
            long m = Sim.State.minute;
            if (m == _sentMinute) return;
            bool hour = m / 60 != _sentMinute / 60;
            _sentMinute = m;
            using (var msg = NetProtocol.Begin(MsgType.Tick)) { msg.W.Write(m); Broadcast(msg.Frame()); }
            if (hour) SendHash();
        }

        public void SendHash()
        {
            using (var msg = NetProtocol.Begin(MsgType.Hash))
            {
                msg.W.Write(Sim.State.minute);
                msg.W.Write(NetProtocol.StateHash(Sim.State));
                Broadcast(msg.Frame());
            }
        }

        /// <summary>The host's own player acts: run it here and send it to everyone.</summary>
        public CommandResult ExecuteLocal(Command cmd)
        {
            cmd.playerId = 0;
            return Apply(0, 0, cmd);
        }

        CommandResult Apply(int origin, int seq, Command cmd)
        {
            AfterTick(); // never let a command overtake time that already passed on the host
            CommandResult r;
            try { r = Sim.Execute(cmd); }
            catch (Exception e) { r = CommandResult.Fail("Befehl konnte nicht ausgeführt werden: " + e.Message); }
            using (var msg = NetProtocol.Begin(MsgType.CmdApplied))
            {
                msg.W.Write(origin);
                msg.W.Write(seq);
                NetProtocol.WriteCommand(msg.W, cmd);
                Broadcast(msg.Frame());
            }
            return r;
        }

        // ------------------------------------------------------------------ network

        /// <summary>A client arrived over another way than the TCP port (e.g. through the relay).</summary>
        public void Accept(INetLink link)
        {
            _peers.Add(new Peer { conn = new NetConnection(link, NetProtocol.MaxClientFrame), connectedAt = _now, lastRefill = _now });
        }

        public void Poll(double nowSeconds)
        {
            _now = nowSeconds;
            try
            {
                while (_listener.Pending())
                {
                    var socket = _listener.AcceptSocket();
                    _peers.Add(new Peer { conn = new NetConnection(socket, NetProtocol.MaxClientFrame), connectedAt = nowSeconds, lastRefill = nowSeconds });
                }
            }
            catch (Exception e) { Info?.Invoke("Verbindungsannahme fehlgeschlagen: " + e.Message); }

            bool rosterChanged = false;
            for (int i = _peers.Count - 1; i >= 0; i--)
            {
                var p = _peers[i];
                _inbox.Clear();
                p.conn.Receive(_inbox);
                foreach (var m in _inbox)
                {
                    if (p.conn.Closed) break;
                    try { rosterChanged |= Handle(p, m.Key, m.Value); }
                    catch (Exception) { p.conn.Close("Fehlerhafte Nachricht."); }
                }
                if (p.id < 0 && !p.conn.Closed && nowSeconds - p.connectedAt > NetProtocol.HelloTimeoutSeconds)
                    p.conn.Close("Keine Anmeldung.");
                if (p.conn.Closed)
                {
                    _peers.RemoveAt(i);
                    if (p.id > 0)
                    {
                        rosterChanged = true;
                        Info?.Invoke($"{p.name} hat das Spiel verlassen.");
                        // Whatever that player carried goes back to a shelf on every machine.
                        Apply(0, 0, Command.ReleaseCarried(p.id));
                    }
                }
            }
            if (rosterChanged) SendPlayers();
        }

        bool Handle(Peer p, MsgType type, byte[] payload)
        {
            using (var r = new BinaryReader(new MemoryStream(payload)))
            {
                if (p.id < 0)
                {
                    if (type != MsgType.Hello) { p.conn.Close("Unerwartete Nachricht vor der Anmeldung."); return false; }
                    int version = r.ReadInt32();
                    string build = r.ReadString();
                    string name = r.ReadString();
                    if (version != NetProtocol.Version || build != _build)
                        return Refuse(p, $"Andere Spielversion (Host: {_build}, Protokoll {NetProtocol.Version}).");
                    if (ClientCount + 1 >= NetProtocol.MaxPlayers) return Refuse(p, "Das Spiel ist voll.");
                    p.id = NextId();
                    p.name = NetProtocol.CleanName(name, p.id);
                    SendSnapshot(p, MsgType.Welcome);
                    Info?.Invoke($"{p.name} ist beigetreten.");
                    return true;
                }

                switch (type)
                {
                    case MsgType.CmdRequest:
                    {
                        int seq = r.ReadInt32();
                        var cmd = NetProtocol.ReadCommand(r);
                        RefillTokens(p);
                        if (p.tokens < 1f) { Refuse(p, seq, "Zu viele Aktionen auf einmal."); return false; }
                        p.tokens -= 1f;
                        if (!NetProtocol.IsKnown(cmd.type) || cmd.type == CommandType.ReleaseCarried) { Refuse(p, seq, "Diese Aktion ist nicht erlaubt."); return false; }
                        cmd.playerId = p.id; // the connection decides who acts, never the message
                        var res = Apply(p.id, seq, cmd);
                        RemoteCommandApplied?.Invoke(p.id, cmd, res);
                        return false;
                    }
                    case MsgType.Pose:
                    {
                        r.ReadInt32(); // claimed id is ignored
                        p.pose = new NetPose { x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), yaw = r.ReadSingle(), valid = true };
                        if (!Finite(p.pose)) { p.pose.valid = false; return false; }
                        RelayPose(p.id, p.pose, p);
                        return false;
                    }
                    case MsgType.ResyncRequest:
                        // A client asking for snapshots in a loop must not be able to stall the host.
                        if (p.resyncs++ < 30) SendSnapshot(p, MsgType.Snapshot);
                        return false;
                    case MsgType.Bye:
                        p.conn.Close("Spieler hat das Spiel verlassen.");
                        return false;
                    default:
                        p.conn.Close("Unerwartete Nachricht.");
                        return false;
                }
            }
        }

        static bool Finite(NetPose q) =>
            !(float.IsNaN(q.x) || float.IsNaN(q.y) || float.IsNaN(q.z) || float.IsNaN(q.yaw) ||
              float.IsInfinity(q.x) || float.IsInfinity(q.y) || float.IsInfinity(q.z) || Math.Abs(q.x) > 1000 || Math.Abs(q.y) > 1000 || Math.Abs(q.z) > 1000);

        void RefillTokens(Peer p)
        {
            double dt = Math.Max(0, _now - p.lastRefill);
            p.lastRefill = _now;
            p.tokens = Math.Min(NetProtocol.CommandBurst, p.tokens + (float)(dt * NetProtocol.CommandsPerSecond));
        }

        int NextId()
        {
            for (int id = 1; ; id++)
            {
                bool used = false;
                foreach (var p in _peers) if (p.id == id) used = true;
                if (!used) return id;
            }
        }

        bool Refuse(Peer p, string reason)
        {
            using (var msg = NetProtocol.Begin(MsgType.Reject)) { msg.W.Write(reason); p.conn.Send(msg.Frame()); }
            p.conn.Close(reason);
            Info?.Invoke($"Beitritt abgelehnt ({p.conn.RemoteAddress}): {reason}");
            return false;
        }

        void Refuse(Peer p, int seq, string reason)
        {
            using (var msg = NetProtocol.Begin(MsgType.CmdRefused)) { msg.W.Write(seq); msg.W.Write(reason); p.conn.Send(msg.Frame()); }
        }

        void SendSnapshot(Peer p, MsgType type)
        {
            AfterTick();
            var data = _serialize(Sim.State);
            using (var msg = NetProtocol.Begin(type))
            {
                if (type == MsgType.Welcome) msg.W.Write(p.id);
                msg.W.Write(data.Length);
                msg.W.Write(data);
                p.conn.Send(msg.Frame());
            }
            if (type == MsgType.Snapshot) ResyncsSent++;
            if (type == MsgType.Welcome) SendPlayers();
        }

        void SendPlayers()
        {
            var list = Players();
            using (var msg = NetProtocol.Begin(MsgType.Players))
            {
                msg.W.Write(list.Count);
                foreach (var pl in list) { msg.W.Write(pl.id); msg.W.Write(pl.name); }
                Broadcast(msg.Frame());
            }
        }

        /// <summary>Host's own avatar position, sent ~10x per second by the game layer.</summary>
        public void SendHostPose(NetPose pose)
        {
            HostPose = pose;
            RelayPose(0, pose, null);
        }

        void RelayPose(int id, NetPose pose, Peer except)
        {
            using (var msg = NetProtocol.Begin(MsgType.Pose))
            {
                msg.W.Write(id); msg.W.Write(pose.x); msg.W.Write(pose.y); msg.W.Write(pose.z); msg.W.Write(pose.yaw);
                var frame = msg.Frame();
                foreach (var p in _peers) if (p.id > 0 && p != except) p.conn.Send(frame);
            }
        }

        void Broadcast(byte[] frame)
        {
            foreach (var p in _peers) if (p.id > 0) p.conn.Send(frame);
        }

        public void Dispose()
        {
            using (var msg = NetProtocol.Begin(MsgType.Bye))
            {
                msg.W.Write("Der Host hat das Spiel beendet.");
                Broadcast(msg.Frame());
            }
            foreach (var p in _peers) p.conn.Close("Host beendet.");
            _peers.Clear();
            try { _listener.Stop(); } catch { }
        }
    }
}
