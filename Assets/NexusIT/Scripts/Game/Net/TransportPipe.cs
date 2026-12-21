using System;
using System.Collections.Generic;
using NexusIT.Core;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;

namespace NexusIT.Game
{
    /// <summary>
    /// Carries NEXUS CONNECT byte streams over Unity Transport (UDP, optionally through Unity Relay).
    /// Each connection gets a <see cref="MemoryLink"/>: what the game sends is cut into packets on a reliable,
    /// ordered pipeline; what arrives is appended to the link. Pump once per frame on the main thread.
    /// </summary>
    public sealed class TransportPipe : IDisposable
    {
        /// <summary>Payload per packet. Below the ~1400-byte MTU with room for relay, DTLS and reliability headers.</summary>
        const int ChunkSize = 1100;
        /// <summary>Reliable packets in flight per connection (both ends must agree).</summary>
        const int Window = 128;

        sealed class Peer
        {
            public NetworkConnection conn;
            public MemoryLink link;
            public double closedAt = -1;
        }

        NetworkDriver _driver;
        NetworkPipeline _pipe;
        readonly bool _isHost;
        readonly List<Peer> _peers = new List<Peer>();
        readonly byte[] _buf = new byte[64 * 1024];

        /// <summary>Host side: a client connected; hand its link to the NetHost.</summary>
        public event Action<INetLink> Accepted;
        public bool IsHost => _isHost;
        public int ConnectionCount => _peers.Count;
        /// <summary>Relay only: the connection to the relay server is up.</summary>
        public bool RelayEstablished => _driver.IsCreated && _driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established;
        /// <summary>Relay only: the relay server refused or dropped us; a new allocation is needed.</summary>
        public bool RelayFailed => _driver.IsCreated && _driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid;

        TransportPipe(NetworkDriver driver, bool isHost)
        {
            _driver = driver;
            _isHost = isHost;
            _pipe = _driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
        }

        static NetworkSettings Settings()
        {
            var s = new NetworkSettings();
            s.WithReliableStageParameters(windowSize: Window);
            s.WithNetworkConfigParameters(disconnectTimeoutMS: 15000, heartbeatTimeoutMS: 1000);
            return s;
        }

        // ------------------------------------------------------------------ creation

        public static TransportPipe HostRelay(RelayServerData relay)
        {
            var s = Settings();
            s.WithRelayParameters(ref relay);
            var pipe = new TransportPipe(NetworkDriver.Create(s), true);
            pipe.BindAndListen(NetworkEndpoint.AnyIpv4);
            return pipe;
        }

        public static TransportPipe ClientRelay(RelayServerData relay, out MemoryLink link)
        {
            var s = Settings();
            s.WithRelayParameters(ref relay);
            var pipe = new TransportPipe(NetworkDriver.Create(s), false);
            if (pipe._driver.Bind(NetworkEndpoint.AnyIpv4) != 0) { pipe.Dispose(); throw new Exception("Netzwerk lässt sich nicht öffnen."); }
            link = pipe.Open(pipe._driver.Connect(relay.Endpoint), "Relay");
            return pipe;
        }

        /// <summary>Without relay, straight UDP (used to test the pipe on one machine).</summary>
        public static TransportPipe HostDirect(ushort port)
        {
            var pipe = new TransportPipe(NetworkDriver.Create(Settings()), true);
            pipe.BindAndListen(NetworkEndpoint.LoopbackIpv4.WithPort(port));
            return pipe;
        }

        public static TransportPipe ClientDirect(ushort port, out MemoryLink link)
        {
            var pipe = new TransportPipe(NetworkDriver.Create(Settings()), false);
            link = pipe.Open(pipe._driver.Connect(NetworkEndpoint.LoopbackIpv4.WithPort(port)), "udp:" + port);
            return pipe;
        }

        void BindAndListen(NetworkEndpoint ep)
        {
            if (_driver.Bind(ep) != 0 || _driver.Listen() != 0) { Dispose(); throw new Exception("Netzwerk lässt sich nicht öffnen."); }
        }

        MemoryLink Open(NetworkConnection conn, string address)
        {
            var link = new MemoryLink { State = NetLinkState.Connecting, RemoteAddress = address };
            _peers.Add(new Peer { conn = conn, link = link });
            return link;
        }

        // ------------------------------------------------------------------ per frame

        public void Pump(double now)
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (_isHost)
            {
                NetworkConnection c;
                while ((c = _driver.Accept()) != default)
                {
                    var link = Open(c, "Relay-Spieler");
                    link.State = NetLinkState.Open;
                    Accepted?.Invoke(link);
                }
            }

            for (int i = _peers.Count - 1; i >= 0; i--)
            {
                var p = _peers[i];
                NetworkEvent.Type ev;
                while ((ev = _driver.PopEventForConnection(p.conn, out var reader)) != NetworkEvent.Type.Empty)
                {
                    if (ev == NetworkEvent.Type.Connect) p.link.State = NetLinkState.Open;
                    else if (ev == NetworkEvent.Type.Data)
                    {
                        int n = reader.Length;
                        var span = new Span<byte>(_buf, 0, n);
                        reader.ReadBytes(span);
                        p.link.Deliver(_buf, 0, n);
                    }
                    else if (ev == NetworkEvent.Type.Disconnect)
                    {
                        p.link.Close(p.link.State == NetLinkState.Connecting
                            ? "Host nicht erreichbar (Verbindung über den Vermittlungsserver fehlgeschlagen)."
                            : "Gegenstelle hat die Verbindung getrennt.");
                        p.conn = default;
                    }
                }

                if (p.conn != default) Flush(p);

                // Closed by our side: give the last message (Bye) a moment, then hang up.
                if (p.link.State == NetLinkState.Closed)
                {
                    if (p.closedAt < 0) p.closedAt = now;
                    if (p.conn == default || p.link.PendingOut == 0 && now - p.closedAt > 0.2 || now - p.closedAt > 2)
                    {
                        if (p.conn != default) _driver.Disconnect(p.conn);
                        _peers.RemoveAt(i);
                    }
                }
            }
        }

        void Flush(Peer p)
        {
            if (_driver.GetConnectionState(p.conn) != NetworkConnection.State.Connected) return;
            byte[] part;
            while ((part = p.link.TakeOutgoing(ChunkSize)) != null)
            {
                int begin = _driver.BeginSend(_pipe, p.conn, out var writer);
                if (begin != 0) { p.link.ReturnOutgoing(part); if (!Busy(begin)) p.link.Close("Senden fehlgeschlagen (" + begin + ")."); return; }
                writer.WriteBytes(new Span<byte>(part));
                int end = _driver.EndSend(writer);
                if (end < 0) { p.link.ReturnOutgoing(part); if (!Busy(end)) p.link.Close("Senden fehlgeschlagen (" + end + ")."); return; }
            }
        }

        static bool Busy(int code) => code == (int)Unity.Networking.Transport.Error.StatusCode.NetworkSendQueueFull
                                   || code == (int)Unity.Networking.Transport.Error.StatusCode.NetworkDriverParallelForErr;

        public void Dispose()
        {
            if (!_driver.IsCreated) return;
            foreach (var p in _peers)
            {
                if (p.conn != default)
                {
                    Flush(p);
                    _driver.Disconnect(p.conn);
                }
                p.link.Close("Verbindung beendet.");
            }
            _peers.Clear();
            _driver.ScheduleUpdate().Complete();
            _driver.Dispose();
        }
    }
}
