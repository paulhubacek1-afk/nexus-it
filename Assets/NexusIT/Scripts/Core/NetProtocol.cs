using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace NexusIT.Core
{
    /// <summary>
    /// NEXUS CONNECT wire format. A small own TCP protocol (no package, no online service):
    /// every frame is [int32 length][byte type][payload]. The host is authoritative: it runs the
    /// Simulation, clients only send Command requests and replay what the host broadcasts.
    /// </summary>
    public static class NetProtocol
    {
        /// <summary>Bump whenever a message layout or the simulation rules change in a way that breaks sync.</summary>
        // Exact web deadlines and publish snapshot checks change replayed simulation state.
        public const int Version = 4;
        public const int DefaultPort = 7777;
        public const int MaxPlayers = 4;               // host included
        public const int MaxClientFrame = 64 * 1024;   // clients send small messages; the largest is a saved web file
        public const int MaxHostFrame = 32 * 1024 * 1024;
        public const int MaxNameLength = 20;
        public const float CommandsPerSecond = 20f;    // per client, token bucket
        public const float CommandBurst = 40f;
        public const float HelloTimeoutSeconds = 10f;
        public const float ConnectTimeoutSeconds = 6f;
        /// <summary>Relay joins first sign in and look up the code, so they get longer.</summary>
        public const float LinkConnectTimeoutSeconds = 25f;

        public static string CleanName(string name, int fallbackId)
        {
            var sb = new StringBuilder();
            if (name != null)
                foreach (char ch in name.Trim())
                {
                    if (char.IsControl(ch) || ch == '<' || ch == '>') continue; // no rich-text tags in name plates
                    sb.Append(ch);
                    if (sb.Length >= MaxNameLength) break;
                }
            string s = sb.ToString().Trim();
            return s.Length == 0 ? $"Spieler {fallbackId + 1}" : s;
        }

        /// <summary>
        /// Cheap desync detector over integer state only. The RNG state is the strongest signal:
        /// any divergence in what the simulation did consumes random numbers differently.
        /// </summary>
        public static ulong StateHash(GameState s)
        {
            ulong h = 14695981039346656037UL;
            void Mix(long v) { unchecked { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (i * 8)); h *= 1099511628211UL; } } }
            Mix(s.minute);
            Mix(s.rng);
            Mix(s.nextId);
            Mix(s.company.moneyCents);
            Mix(s.company.xp);
            Mix(s.company.reputation);
            Mix(s.inventory.Count);
            Mix(s.computers.Count);
            Mix(s.jobs.Count);
            Mix(s.employees.Count);
            Mix(s.facility.devices.Count);
            Mix(s.facility.furniture.Count);
            Mix(s.contracts.Count);
            Mix(s.software.products.Count);
            Mix(s.market.branches.Count);
            Mix(s.market.tenders.Count);
            Mix(s.web.jobs.Count);
            Mix(s.web.sitesDone);
            foreach (var c in s.computers) { Mix(c.id); Mix((int)c.area); Mix(c.spot); Mix(c.carriedBy); }
            return h;
        }

        public static void WriteCommand(BinaryWriter w, Command c)
        {
            w.Write((int)c.type);
            w.Write(c.playerId);
            w.Write(c.target);
            w.Write(c.itemUid);
            w.Write((int)c.slot);
            w.Write((int)c.area);
            w.Write(c.spot);
            w.Write(c.defId != null);
            if (c.defId != null) w.Write(c.defId);
            w.Write(c.x); w.Write(c.z); w.Write(c.rot);
            w.Write(c.deviceB); w.Write(c.portB);
            w.Write(c.text != null);
            if (c.text != null) w.Write(c.text.Length > WebFiles.MaxChars ? c.text.Substring(0, WebFiles.MaxChars + 1) : c.text);
        }

        public static Command ReadCommand(BinaryReader r)
        {
            var c = new Command
            {
                type = (CommandType)r.ReadInt32(),
                playerId = r.ReadInt32(),
                target = r.ReadInt32(),
                itemUid = r.ReadInt32(),
                slot = (PartType)r.ReadInt32(),
                area = (SpotArea)r.ReadInt32(),
                spot = r.ReadInt32(),
            };
            if (r.ReadBoolean())
            {
                string d = r.ReadString();
                c.defId = d.Length > 64 ? d.Substring(0, 64) : d;
            }
            c.x = r.ReadInt32(); c.z = r.ReadInt32(); c.rot = r.ReadInt32();
            c.deviceB = r.ReadInt32(); c.portB = r.ReadInt32();
            if (r.ReadBoolean())
            {
                string t = r.ReadString();
                c.text = t.Length > WebFiles.MaxChars + 1 ? t.Substring(0, WebFiles.MaxChars + 1) : t;
            }
            return c;
        }

        public static bool IsKnown(CommandType t) => Enum.IsDefined(typeof(CommandType), t);

        /// <summary>Builds one frame. Use with `using (var m = NetProtocol.Begin(MsgType.X)) { m.W.Write(...); conn.Send(m.Frame()); }`.</summary>
        public static Msg Begin(MsgType type) => new Msg(type);

        public sealed class Msg : IDisposable
        {
            readonly MemoryStream _ms = new MemoryStream(64);
            public readonly BinaryWriter W;
            public Msg(MsgType type)
            {
                W = new BinaryWriter(_ms, Encoding.UTF8, true);
                W.Write(0);          // length placeholder
                W.Write((byte)type);
            }
            public byte[] Frame()
            {
                W.Flush();
                var bytes = _ms.ToArray();
                int len = bytes.Length - 4;
                bytes[0] = (byte)len; bytes[1] = (byte)(len >> 8); bytes[2] = (byte)(len >> 16); bytes[3] = (byte)(len >> 24);
                return bytes;
            }
            public void Dispose() { W.Dispose(); _ms.Dispose(); }
        }
    }

    public enum MsgType : byte
    {
        Hello = 1,      // c->h: version, build, name
        Welcome,        // h->c: playerId, snapshot
        Reject,         // h->c: reason, then the host closes
        Tick,           // h->c: target minute
        CmdRequest,     // c->h: seq, command
        CmdApplied,     // h->c: origin player, seq, command (player id already set by the host)
        CmdRefused,     // h->c: seq, reason (rate limit, not allowed)
        Hash,           // h->c: minute, state hash
        ResyncRequest,  // c->h
        Snapshot,       // h->c: full state
        Pose,           // both: playerId, x, y, z, yaw
        Players,        // h->c: count, (id, name)*
        Bye,            // both: reason
    }

    public struct NetPose
    {
        public float x, y, z, yaw;
        public bool valid;
    }

    public sealed class NetPlayer
    {
        public int id;
        public string name;
        public NetPose pose;
    }

    /// <summary>One connection with frame parsing, over any <see cref="INetLink"/>. Polled from the owner's update loop.</summary>
    public sealed class NetConnection : IDisposable
    {
        readonly INetLink _link;
        readonly int _maxFrame;
        byte[] _buf = new byte[16 * 1024];
        int _len;
        string _closeReason;

        public bool Closed { get; private set; }
        public string CloseReason => _closeReason ?? _link.CloseReason;

        public NetConnection(Socket socket, int maxIncomingFrame) : this(new SocketLink(socket), maxIncomingFrame) { }

        public NetConnection(INetLink link, int maxIncomingFrame)
        {
            _link = link ?? throw new ArgumentNullException(nameof(link));
            _maxFrame = maxIncomingFrame;
        }

        public string RemoteAddress => _link.RemoteAddress;

        public void Close(string reason)
        {
            if (Closed) return;
            Closed = true;
            _closeReason = reason;
            _link.Close();
        }

        public void Dispose() => Close("Verbindung beendet.");

        public void Send(byte[] frame)
        {
            if (Closed) return;
            _link.Send(frame);
            if (_link.State == NetLinkState.Closed) Close(_link.CloseReason ?? "Senden fehlgeschlagen.");
        }

        /// <summary>Reads what has arrived and appends complete messages. Returns false once the connection is gone.</summary>
        public bool Receive(List<KeyValuePair<MsgType, byte[]>> messages)
        {
            if (Closed) return false;
            try
            {
                while (true)
                {
                    if (_buf.Length - _len < 4096)
                    {
                        int size = Math.Max(_buf.Length * 2, _len + 4096);
                        if (size > _maxFrame + 4 + 64 * 1024) size = Math.Max(_len + 4096, _maxFrame + 5);
                        Array.Resize(ref _buf, size);
                    }
                    int n = _link.Read(_buf, _len, _buf.Length - _len);
                    if (n <= 0) break;
                    _len += n;
                    if (!Parse(messages)) return false;
                }
                if (_link.State == NetLinkState.Closed)
                {
                    Close(_link.CloseReason ?? "Gegenstelle hat die Verbindung getrennt.");
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Close("Verbindungsfehler: " + e.Message);
                return false;
            }
        }

        bool Parse(List<KeyValuePair<MsgType, byte[]>> messages)
        {
            int pos = 0;
            while (_len - pos >= 4)
            {
                int len = _buf[pos] | (_buf[pos + 1] << 8) | (_buf[pos + 2] << 16) | (_buf[pos + 3] << 24);
                if (len < 1 || len > _maxFrame) { Close($"Ungültige Nachrichtengröße ({len} Bytes)."); return false; }
                if (_len - pos - 4 < len) break;
                var type = (MsgType)_buf[pos + 4];
                var payload = new byte[len - 1];
                Buffer.BlockCopy(_buf, pos + 5, payload, 0, len - 1);
                messages.Add(new KeyValuePair<MsgType, byte[]>(type, payload));
                pos += 4 + len;
            }
            if (pos > 0)
            {
                Buffer.BlockCopy(_buf, pos, _buf, 0, _len - pos);
                _len -= pos;
            }
            return true;
        }
    }
}
