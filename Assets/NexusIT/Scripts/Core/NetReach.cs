using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NexusIT.Core
{
    /// <summary>
    /// Short invite codes for an IPv4 address and port, e.g. "NX-2Q8K-1M7W-3G". Crockford base32 (no I, L, O, U), so a code
    /// read out loud or typed by hand survives case, dashes, spaces and O/0 or I/1 mix-ups.
    /// </summary>
    public static class InviteCode
    {
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string Encode(IPAddress address, int port)
        {
            var b = address.GetAddressBytes();
            if (b.Length != 4) throw new ArgumentException("Nur IPv4-Adressen haben einen Einladungscode.");
            ulong v = ((ulong)b[0] << 40) | ((ulong)b[1] << 32) | ((ulong)b[2] << 24) | ((ulong)b[3] << 16) | (ushort)port;
            var sb = new StringBuilder();
            for (int i = 9; i >= 0; i--) sb.Append(Alphabet[(int)((v >> (i * 5)) & 31)]);  // 10 × 5 bit = 50 bit ≥ 48
            int check = 0;
            foreach (char c in sb.ToString()) check = (check * 7 + Alphabet.IndexOf(c)) % 32;
            sb.Append(Alphabet[check]);
            string s = sb.ToString();
            return $"NX-{s.Substring(0, 4)}-{s.Substring(4, 4)}-{s.Substring(8)}";
        }

        public static bool TryDecode(string code, out IPAddress address, out int port)
        {
            address = null; port = 0;
            if (string.IsNullOrWhiteSpace(code)) return false;
            var clean = new StringBuilder();
            foreach (char raw in code.Trim().ToUpperInvariant())
            {
                char c = raw == 'O' ? '0' : raw == 'I' || raw == 'L' ? '1' : raw;
                if (c == '-' || c == ' ') continue;
                clean.Append(c);
            }
            string s = clean.ToString();
            if (!s.StartsWith("NX")) return false; // without the prefix it could be a host name
            s = s.Substring(2);
            if (s.Length != 11) return false;
            ulong v = 0;
            int check = 0;
            for (int i = 0; i < 10; i++)
            {
                int d = Alphabet.IndexOf(s[i]);
                if (d < 0) return false;
                v = (v << 5) | (uint)d;
                check = (check * 7 + d) % 32;
            }
            if (Alphabet.IndexOf(s[10]) != check || (v >> 48) != 0) return false;
            address = new IPAddress(new[] { (byte)(v >> 40), (byte)(v >> 32), (byte)(v >> 24), (byte)(v >> 16) });
            port = (int)(v & 0xFFFF);
            return port > 0;
        }
    }

    public enum AddressKind { Lan, Vpn, Public, Cgnat, Other }

    /// <summary>One of this PC's addresses as a friend would need it.</summary>
    public struct ReachAddress
    {
        public IPAddress address;
        public AddressKind kind;
        public string label;   // "Heimnetz", "Tailscale", "ZeroTier", ...
    }

    public static class NetReach
    {
        /// <summary>Names VPN adapters that make a "virtual LAN" between friends, by adapter name/description and address range.</summary>
        public static ReachAddress Classify(IPAddress ip, string adapterName, string adapterDescription)
        {
            string n = ((adapterName ?? "") + " " + (adapterDescription ?? "")).ToLowerInvariant();
            var b = ip.GetAddressBytes();
            string vpn = n.Contains("tailscale") ? "Tailscale"
                       : n.Contains("zerotier") || n.StartsWith("zt") ? "ZeroTier"
                       : n.Contains("radmin") || b[0] == 26 ? "Radmin VPN"
                       : n.Contains("hamachi") || b[0] == 25 ? "Hamachi"
                       : n.Contains("wireguard") || n.Contains("wg") && n.Length < 8 ? "WireGuard"
                       : null;
            if (vpn != null) return new ReachAddress { address = ip, kind = AddressKind.Vpn, label = vpn };
            if (IsPrivate(ip)) return new ReachAddress { address = ip, kind = AddressKind.Lan, label = "Heimnetz" };
            if (IsCgnat(ip)) return new ReachAddress { address = ip, kind = AddressKind.Cgnat, label = "Provider-NAT" };
            if (b[0] == 169 && b[1] == 254) return new ReachAddress { address = ip, kind = AddressKind.Other, label = "ohne Netz" };
            return new ReachAddress { address = ip, kind = AddressKind.Public, label = "Internet" };
        }

        public static bool IsPrivate(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168));
        }

        /// <summary>100.64.0.0/10: the provider shares one internet address between many customers (carrier-grade NAT).</summary>
        public static bool IsCgnat(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b.Length == 4 && b[0] == 100 && b[1] >= 64 && b[1] <= 127;
        }

        /// <summary>An internet address that friends can actually reach (not private, not shared by the provider).</summary>
        public static bool IsReachablePublic(IPAddress ip) =>
            ip != null && ip.AddressFamily == AddressFamily.InterNetwork && !IsPrivate(ip) && !IsCgnat(ip) && !IPAddress.IsLoopback(ip);
    }

    /// <summary>Outcome of asking the router to forward the game port.</summary>
    public sealed class PortMapResult
    {
        public bool mapped;
        public IPAddress externalAddress;
        public string message;
    }

    /// <summary>
    /// Minimal UPnP Internet Gateway Device client: finds the router (SSDP), asks it to forward a TCP port to this PC
    /// (AddPortMapping) and for its internet address (GetExternalIPAddress). No library, no outside service –
    /// only the router in the own network is contacted. Many routers have UPnP switched off; then the result says so.
    /// </summary>
    public sealed class UpnpPortMapper
    {
        public const string Description = "NEXUS IT";
        static readonly string[] ServiceTypes =
        {
            "urn:schemas-upnp-org:service:WANIPConnection:2",
            "urn:schemas-upnp-org:service:WANIPConnection:1",
            "urn:schemas-upnp-org:service:WANPPPConnection:1",
        };

        static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(4);
        string _controlUrl, _serviceType;
        int _mappedPort;
        public IPAddress LocalAddress { get; private set; }

        /// <summary>Discovers the router (or uses <paramref name="location"/>) and forwards <paramref name="port"/>.</summary>
        public async Task<PortMapResult> OpenAsync(int port, string location = null, CancellationToken ct = default)
        {
            try
            {
                location ??= await DiscoverAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
                if (location == null)
                    return new PortMapResult { message = "Kein Router mit UPnP gefunden (UPnP ist am Router wohl ausgeschaltet)." };
                var locUri = new Uri(location);
                var desc = await HttpAsync("GET", locUri, null, null, ct).ConfigureAwait(false);
                if (desc.status != 200) return new PortMapResult { message = $"Router antwortet nicht richtig (HTTP {desc.status})." };
                string xml = desc.body;
                if (!FindService(xml, locUri, out _serviceType, out _controlUrl))
                    return new PortMapResult { message = "Der Router bietet keine Portfreigabe per UPnP an." };

                LocalAddress = LocalAddressTowards(locUri.Host);
                if (LocalAddress == null) return new PortMapResult { message = "Eigene Adresse im Heimnetz nicht gefunden." };

                (bool ok, string body) add = (false, "");
                // Permanent first; some routers only accept a limited lease (then it is renewed on the next "Online öffnen").
                foreach (var lease in new[] { "0", "86400" })
                {
                    add = await SoapAsync("AddPortMapping", new[]
                    {
                        ("NewRemoteHost", ""), ("NewExternalPort", port.ToString()), ("NewProtocol", "TCP"),
                        ("NewInternalPort", port.ToString()), ("NewInternalClient", LocalAddress.ToString()), ("NewEnabled", "1"),
                        ("NewPortMappingDescription", Description), ("NewLeaseDuration", lease),
                    }, ct).ConfigureAwait(false);
                    if (add.ok) break;
                }
                IPAddress external = null;
                var ext = await SoapAsync("GetExternalIPAddress", Array.Empty<(string, string)>(), ct).ConfigureAwait(false);
                if (ext.ok) IPAddress.TryParse(Tag(ext.body, "NewExternalIPAddress") ?? "", out external);
                if (!add.ok)
                    return new PortMapResult { externalAddress = external, message = $"Der Router hat die Freigabe abgelehnt ({FaultText(add.body)})." };
                _mappedPort = port;
                return new PortMapResult { mapped = true, externalAddress = external, message = $"Router gibt Port {port} frei." };
            }
            catch (OperationCanceledException) { return new PortMapResult { message = "Abgebrochen." }; }
            catch (Exception e) { return new PortMapResult { message = "Router nicht erreichbar: " + e.Message }; }
        }

        /// <summary>Removes the forwarding again (when hosting stops).</summary>
        public async Task CloseAsync()
        {
            if (_mappedPort == 0 || _controlUrl == null) return;
            int port = _mappedPort;
            _mappedPort = 0;
            try
            {
                await SoapAsync("DeletePortMapping", new[] { ("NewRemoteHost", ""), ("NewExternalPort", port.ToString()), ("NewProtocol", "TCP") }, default).ConfigureAwait(false);
            }
            catch (Exception) { /* the lease ends when the router restarts anyway */ }
        }

        static async Task<string> DiscoverAsync(TimeSpan timeout, CancellationToken ct)
        {
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            var target = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            foreach (var st in new[] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2", ServiceTypes[1] })
            {
                string req = "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + st + "\r\n\r\n";
                var bytes = Encoding.ASCII.GetBytes(req);
                await udp.SendAsync(bytes, bytes.Length, target).ConfigureAwait(false);
            }
            var end = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < end)
            {
                var receive = udp.ReceiveAsync();
                var done = await Task.WhenAny(receive, Task.Delay(end - DateTime.UtcNow, ct)).ConfigureAwait(false);
                if (done != receive) break;
                string loc = ParseLocation(Encoding.ASCII.GetString(receive.Result.Buffer));
                if (loc != null) return loc;
            }
            return null;
        }

        async Task<(bool ok, string body)> SoapAsync(string action, (string name, string value)[] args, CancellationToken ct)
        {
            var body = new StringBuilder();
            body.Append("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>");
            body.Append("<u:").Append(action).Append(" xmlns:u=\"").Append(_serviceType).Append("\">");
            foreach (var (name, value) in args) body.Append('<').Append(name).Append('>').Append(WebUtility.HtmlEncode(value)).Append("</").Append(name).Append('>');
            body.Append("</u:").Append(action).Append("></s:Body></s:Envelope>");
            var res = await HttpAsync("POST", new Uri(_controlUrl), "SOAPAction: \"" + _serviceType + "#" + action + "\"", body.ToString(), ct).ConfigureAwait(false);
            return (res.status >= 200 && res.status < 300, res.body);
        }

        /// <summary>
        /// Minimal HTTP/1.1 over an IPv4 TCP connection. Routers only speak plain HTTP in the home network, and
        /// Unity's HttpClient insists on an IPv6 socket (fails on PCs with IPv6 switched off) and honours system proxies.
        /// </summary>
        static async Task<(int status, string body)> HttpAsync(string method, Uri uri, string extraHeader, string body, CancellationToken ct)
        {
            IPAddress ip = ResolveV4(uri.Host) ?? throw new Exception("Adresse " + uri.Host + " unbekannt");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(HttpTimeout);
            using var tcp = new TcpClient(AddressFamily.InterNetwork);
            using (cts.Token.Register(() => tcp.Close()))
            {
                try
                {
                    await tcp.ConnectAsync(ip, uri.Port).ConfigureAwait(false);
                    var stream = tcp.GetStream();
                    byte[] payload = body == null ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(body);
                    var head = new StringBuilder();
                    head.Append(method).Append(' ').Append(uri.PathAndQuery).Append(" HTTP/1.1\r\n");
                    head.Append("Host: ").Append(uri.Host).Append(':').Append(uri.Port).Append("\r\n");
                    head.Append("Connection: close\r\n");
                    if (body != null) head.Append("Content-Type: text/xml; charset=\"utf-8\"\r\nContent-Length: ").Append(payload.Length).Append("\r\n");
                    if (extraHeader != null) head.Append(extraHeader).Append("\r\n");
                    head.Append("\r\n");
                    byte[] h = Encoding.ASCII.GetBytes(head.ToString());
                    await stream.WriteAsync(h, 0, h.Length, cts.Token).ConfigureAwait(false);
                    if (payload.Length > 0) await stream.WriteAsync(payload, 0, payload.Length, cts.Token).ConfigureAwait(false);

                    var all = new System.IO.MemoryStream();
                    var buf = new byte[8192];
                    int n;
                    while ((n = await stream.ReadAsync(buf, 0, buf.Length, cts.Token).ConfigureAwait(false)) > 0) all.Write(buf, 0, n);
                    return ParseHttpResponse(all.ToArray());
                }
                catch (Exception) when (cts.IsCancellationRequested && !ct.IsCancellationRequested)
                {
                    throw new TimeoutException("Zeitüberschreitung");
                }
            }
        }

        /// <summary>Status code and body of a raw HTTP response (handles Content-Length and chunked bodies).</summary>
        public static (int status, string body) ParseHttpResponse(byte[] raw)
        {
            string ascii = Encoding.ASCII.GetString(raw);
            int headerEnd = ascii.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd < 0) return (0, "");
            string[] lines = ascii.Substring(0, headerEnd).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            int status = first.Length > 1 && int.TryParse(first[1], out int st) ? st : 0;
            bool chunked = false;
            foreach (var l in lines)
                if (l.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase) && l.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0) chunked = true;
            int start = headerEnd + 4;
            if (!chunked) return (status, Encoding.UTF8.GetString(raw, start, raw.Length - start));

            var bodyBytes = new System.IO.MemoryStream();
            int pos = start;
            while (pos < raw.Length)
            {
                int lineEnd = ascii.IndexOf("\r\n", pos, StringComparison.Ordinal);
                if (lineEnd < 0) break;
                string sizeText = ascii.Substring(pos, lineEnd - pos).Split(';')[0].Trim();
                if (!int.TryParse(sizeText, System.Globalization.NumberStyles.HexNumber, null, out int size) || size <= 0) break;
                pos = lineEnd + 2;
                bodyBytes.Write(raw, pos, Math.Min(size, raw.Length - pos));
                pos += size + 2;
            }
            return (status, Encoding.UTF8.GetString(bodyBytes.ToArray()));
        }

        static IPAddress ResolveV4(string host)
        {
            if (IPAddress.TryParse(host, out var parsed)) return parsed.AddressFamily == AddressFamily.InterNetwork ? parsed : null;
            foreach (var a in Dns.GetHostAddresses(host))
                if (a.AddressFamily == AddressFamily.InterNetwork) return a;
            return null;
        }

        static IPAddress LocalAddressTowards(string host)
        {
            // Connecting a UDP socket sends nothing; it only picks the interface the OS would use for that router.
            // Resolve to IPv4 ourselves: Unity's Mono may hand an IPv6 result to an IPv4 socket and fail.
            IPAddress target = ResolveV4(host);
            if (target == null) return null;
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect(new IPEndPoint(target, 1900));
            return (s.LocalEndPoint as IPEndPoint)?.Address;
        }

        // ------------------------------------------------------------------ parsing (public for tests)

        public static string ParseLocation(string ssdpResponse)
        {
            foreach (var line in ssdpResponse.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon > 0 && line.Substring(0, colon).Trim().Equals("LOCATION", StringComparison.OrdinalIgnoreCase))
                    return line.Substring(colon + 1).Trim();
            }
            return null;
        }

        /// <summary>Finds the WAN connection service and its absolute control URL in a device description.</summary>
        public static bool FindService(string xml, Uri location, out string serviceType, out string controlUrl)
        {
            serviceType = controlUrl = null;
            foreach (Match m in Regex.Matches(xml, "<service>(.*?)</service>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                string st = Tag(m.Groups[1].Value, "serviceType");
                string ctrl = Tag(m.Groups[1].Value, "controlURL");
                if (st == null || ctrl == null) continue;
                foreach (var wanted in ServiceTypes)
                {
                    if (!st.Equals(wanted, StringComparison.OrdinalIgnoreCase)) continue;
                    string baseUrl = Tag(xml, "URLBase");
                    var root = string.IsNullOrEmpty(baseUrl) ? location : new Uri(baseUrl);
                    serviceType = st;
                    controlUrl = new Uri(root, ctrl).ToString();
                    return true;
                }
            }
            return false;
        }

        public static string Tag(string xml, string name)
        {
            var m = Regex.Match(xml, "<(?:\\w+:)?" + name + "(?:\\s[^>]*)?>(.*?)</(?:\\w+:)?" + name + ">", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : null;
        }

        static string FaultText(string body)
        {
            string code = Tag(body, "errorCode"), desc = Tag(body, "errorDescription");
            if (code == "718") return "Port schon an ein anderes Gerät vergeben";
            if (code == "725") return "Router erlaubt nur zeitlich begrenzte Freigaben";
            return code != null ? $"Fehler {code} {desc}".Trim() : "unbekannter Fehler";
        }
    }
}
