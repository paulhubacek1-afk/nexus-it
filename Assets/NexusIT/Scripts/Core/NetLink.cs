using System;
using System.Collections.Generic;
using System.Net.Sockets;

namespace NexusIT.Core
{
    public enum NetLinkState { Connecting, Open, Closed }

    /// <summary>
    /// An ordered, reliable byte pipe between host and one client. NEXUS CONNECT frames travel over it unchanged.
    /// Implementations: <see cref="SocketLink"/> (direct TCP), <see cref="MemoryLink"/> (tests) and, in the game,
    /// a relay link over Unity Transport. All calls come from the owner's update loop; nothing here blocks.
    /// </summary>
    public interface INetLink
    {
        NetLinkState State { get; }
        string CloseReason { get; }
        string RemoteAddress { get; }
        /// <summary>Queues the bytes; they arrive complete and in order, or the link closes.</summary>
        void Send(byte[] data);
        /// <summary>Copies up to <paramref name="count"/> received bytes; 0 when nothing is waiting.</summary>
        int Read(byte[] buffer, int offset, int count);
        void Close();
    }

    /// <summary>A connected TCP socket.</summary>
    public sealed class SocketLink : INetLink
    {
        readonly Socket _socket;
        public NetLinkState State { get; private set; } = NetLinkState.Open;
        public string CloseReason { get; private set; }

        public SocketLink(Socket socket)
        {
            _socket = socket;
            _socket.NoDelay = true;
            _socket.SendTimeout = 3000;
        }

        public string RemoteAddress
        {
            get { try { return _socket.RemoteEndPoint?.ToString() ?? "?"; } catch { return "?"; } }
        }

        public void Send(byte[] data)
        {
            if (State == NetLinkState.Closed) return;
            try
            {
                int sent = 0;
                while (sent < data.Length) sent += _socket.Send(data, sent, data.Length - sent, SocketFlags.None);
            }
            catch (Exception e) { Fail("Senden fehlgeschlagen: " + e.Message); }
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            if (State == NetLinkState.Closed || count <= 0) return 0;
            try
            {
                int avail = _socket.Available;
                if (avail == 0)
                {
                    // Readable with nothing to read = the peer closed the connection.
                    if (_socket.Poll(0, SelectMode.SelectRead) && _socket.Available == 0) Fail("Gegenstelle hat die Verbindung getrennt.");
                    return 0;
                }
                int n = _socket.Receive(buffer, offset, Math.Min(avail, count), SocketFlags.None);
                if (n <= 0) Fail("Gegenstelle hat die Verbindung getrennt.");
                return Math.Max(n, 0);
            }
            catch (Exception e) { Fail("Verbindungsfehler: " + e.Message); return 0; }
        }

        void Fail(string reason)
        {
            if (State == NetLinkState.Closed) return;
            CloseReason = reason;
            Close();
        }

        public void Close()
        {
            if (State == NetLinkState.Closed) return;
            State = NetLinkState.Closed;
            try { _socket.Shutdown(SocketShutdown.Both); } catch { }
            try { _socket.Close(); } catch { }
        }
    }

    /// <summary>
    /// In-memory link pair. Used by tests and as the shared buffer logic of packet-based links:
    /// <see cref="TakeOutgoing"/> hands queued bytes to a transport, <see cref="Deliver"/> feeds received ones in.
    /// </summary>
    public sealed class MemoryLink : INetLink
    {
        readonly Queue<byte[]> _in = new Queue<byte[]>();
        readonly LinkedList<byte[]> _out = new LinkedList<byte[]>();
        byte[] _head;
        int _headPos;
        MemoryLink _peer;

        public NetLinkState State { get; set; } = NetLinkState.Open;
        public string CloseReason { get; set; }
        public string RemoteAddress { get; set; } = "speicher";
        /// <summary>Bytes queued by Send and not yet taken by the transport.</summary>
        public int PendingOut { get; private set; }

        /// <summary>Two links wired to each other (what one sends, the other reads).</summary>
        public static (MemoryLink a, MemoryLink b) Pair()
        {
            var a = new MemoryLink();
            var b = new MemoryLink();
            a._peer = b; b._peer = a;
            return (a, b);
        }

        public void Send(byte[] data)
        {
            if (State == NetLinkState.Closed || data.Length == 0) return;
            var copy = (byte[])data.Clone();
            if (_peer != null) { if (_peer.State != NetLinkState.Closed) _peer.Deliver(copy, 0, copy.Length); return; }
            _out.AddLast(copy);
            PendingOut += copy.Length;
        }

        /// <summary>Removes up to <paramref name="max"/> queued outgoing bytes (null when nothing is queued).</summary>
        public byte[] TakeOutgoing(int max)
        {
            if (_out.Count == 0) return null;
            var first = _out.First.Value;
            _out.RemoveFirst();
            if (first.Length <= max) { PendingOut -= first.Length; return first; }
            var part = new byte[max];
            Buffer.BlockCopy(first, 0, part, 0, max);
            var rest = new byte[first.Length - max];
            Buffer.BlockCopy(first, max, rest, 0, rest.Length);
            _out.AddFirst(rest);
            PendingOut -= max;
            return part;
        }

        /// <summary>Puts bytes back at the front of the outgoing queue (the transport could not send them yet).</summary>
        public void ReturnOutgoing(byte[] data)
        {
            _out.AddFirst(data);
            PendingOut += data.Length;
        }

        public void Deliver(byte[] data, int offset, int count)
        {
            if (count <= 0) return;
            var copy = new byte[count];
            Buffer.BlockCopy(data, offset, copy, 0, count);
            _in.Enqueue(copy);
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            int done = 0;
            while (done < count)
            {
                if (_head == null)
                {
                    if (_in.Count == 0) break;
                    _head = _in.Dequeue();
                    _headPos = 0;
                }
                int n = Math.Min(count - done, _head.Length - _headPos);
                Buffer.BlockCopy(_head, _headPos, buffer, offset + done, n);
                done += n;
                _headPos += n;
                if (_headPos >= _head.Length) _head = null;
            }
            return done;
        }

        public void Close() => Close(null);

        public void Close(string reason)
        {
            if (State == NetLinkState.Closed) return;
            State = NetLinkState.Closed;
            CloseReason ??= reason;
            if (_peer != null && _peer.State != NetLinkState.Closed) _peer.Close("Gegenstelle hat die Verbindung getrennt.");
        }
    }
}
