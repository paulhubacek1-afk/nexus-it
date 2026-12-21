using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    public class NetReachTests
    {
        [Test]
        public void InviteCode_RoundTripsAndSurvivesTypingMistakes()
        {
            var ip = IPAddress.Parse("85.127.3.200");
            string code = InviteCode.Encode(ip, 7777);
            StringAssert.StartsWith("NX-", code);
            Assert.IsTrue(InviteCode.TryDecode(code, out var back, out int port));
            Assert.AreEqual(ip, back);
            Assert.AreEqual(7777, port);

            // lower case, no dashes, spaces, O for 0 and l for 1 still work
            string sloppy = code.ToLowerInvariant().Replace("-", " ").Replace('0', 'o').Replace('1', 'l');
            Assert.IsTrue(InviteCode.TryDecode(sloppy, out back, out port), sloppy);
            Assert.AreEqual(ip, back);

            // one wrong character is caught by the check digit
            char[] c = code.ToCharArray();
            c[5] = c[5] == 'A' ? 'B' : 'A';
            Assert.IsFalse(InviteCode.TryDecode(new string(c), out _, out _));
            Assert.IsFalse(InviteCode.TryDecode("192.168.0.20", out _, out _));
            Assert.IsFalse(InviteCode.TryDecode("NX-1234", out _, out _));

            Assert.IsTrue(NetClient.ParseAddress(code, out var host, out port));
            Assert.AreEqual("85.127.3.200", host);
            Assert.AreEqual(7777, port);
            Assert.IsTrue(NetClient.ParseAddress("192.168.0.20:7777", out host, out _), "plain addresses keep working");
            Assert.AreEqual("192.168.0.20", host);
        }

        [Test]
        public void Addresses_AreSortedIntoHomeNetworkVpnAndInternet()
        {
            Assert.AreEqual(AddressKind.Lan, NetReach.Classify(IPAddress.Parse("192.168.178.20"), "Ethernet", "Intel").kind);
            Assert.AreEqual(AddressKind.Lan, NetReach.Classify(IPAddress.Parse("10.0.0.5"), "WLAN", "").kind);
            var ts = NetReach.Classify(IPAddress.Parse("100.101.4.7"), "Tailscale", "Tailscale Tunnel");
            Assert.AreEqual(AddressKind.Vpn, ts.kind);
            Assert.AreEqual("Tailscale", ts.label);
            Assert.AreEqual("Radmin VPN", NetReach.Classify(IPAddress.Parse("26.12.3.4"), "Ethernet 3", "Famatech Radmin VPN Ethernet Adapter").label);
            Assert.AreEqual("ZeroTier", NetReach.Classify(IPAddress.Parse("172.25.1.9"), "ZeroTier One [abc]", "ZeroTier Virtual Port").label);
            Assert.AreEqual(AddressKind.Cgnat, NetReach.Classify(IPAddress.Parse("100.70.1.1"), "eth0", "").kind);
            Assert.AreEqual(AddressKind.Public, NetReach.Classify(IPAddress.Parse("85.127.3.200"), "eth0", "").kind);
            Assert.IsFalse(NetReach.IsReachablePublic(IPAddress.Parse("100.70.1.1")), "provider NAT is not reachable from outside");
            Assert.IsTrue(NetReach.IsReachablePublic(IPAddress.Parse("85.127.3.200")));
        }

        [Test]
        public void RouterDescription_IsParsed()
        {
            Assert.AreEqual("http://192.168.0.1:5000/rootDesc.xml",
                UpnpPortMapper.ParseLocation("HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nLocation: http://192.168.0.1:5000/rootDesc.xml\r\nST: x\r\n\r\n"));
            Assert.IsNull(UpnpPortMapper.ParseLocation("HTTP/1.1 200 OK\r\n\r\n"));
            Assert.IsTrue(UpnpPortMapper.FindService(Description("/ctl/IPConn"), new System.Uri("http://192.168.0.1:5000/rootDesc.xml"), out var st, out var ctl));
            Assert.AreEqual("urn:schemas-upnp-org:service:WANIPConnection:1", st);
            Assert.AreEqual("http://192.168.0.1:5000/ctl/IPConn", ctl);
            Assert.IsFalse(UpnpPortMapper.FindService("<root><service><serviceType>urn:other</serviceType><controlURL>/x</controlURL></service></root>",
                new System.Uri("http://1.2.3.4/"), out _, out _));
        }

        [Test]
        public void PortForwarding_TalksToARouterAndRemovesTheForwardingAgain()
        {
            using var router = new FakeRouter(refuse: false);
            var mapper = new UpnpPortMapper();
            var result = mapper.OpenAsync(7777, router.Location).Result;
            Assert.IsTrue(result.mapped, result.message);
            Assert.AreEqual(IPAddress.Parse("85.127.3.200"), result.externalAddress);
            var add = router.Requests.Find(r => r.Contains("AddPortMapping"));
            Assert.IsNotNull(add);
            StringAssert.Contains("<NewExternalPort>7777</NewExternalPort>", add);
            StringAssert.Contains("<NewProtocol>TCP</NewProtocol>", add);
            StringAssert.Contains("<NewInternalClient>127.0.0.1</NewInternalClient>", add);
            StringAssert.Contains("SOAPAction: \"urn:schemas-upnp-org:service:WANIPConnection:1#AddPortMapping\"", add);

            mapper.CloseAsync().Wait();
            Assert.IsTrue(router.Requests.Exists(r => r.Contains("DeletePortMapping") && r.Contains("<NewExternalPort>7777</NewExternalPort>")));
        }

        [Test]
        public void PortForwarding_ReportsWhenTheRouterRefuses()
        {
            using var router = new FakeRouter(refuse: true);
            var result = new UpnpPortMapper().OpenAsync(7777, router.Location).Result;
            Assert.IsFalse(result.mapped);
            StringAssert.Contains("anderes Gerät", result.message);
            Assert.AreEqual(IPAddress.Parse("85.127.3.200"), result.externalAddress, "the internet address is still known");
        }

        [Test]
        public void HttpResponses_PlainAndChunked_AreRead()
        {
            var plain = UpnpPortMapper.ParseHttpResponse(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhallo"));
            Assert.AreEqual(200, plain.status);
            Assert.AreEqual("hallo", plain.body);
            var chunked = UpnpPortMapper.ParseHttpResponse(Encoding.ASCII.GetBytes("HTTP/1.1 500 Internal Server Error\r\nTransfer-Encoding: chunked\r\n\r\n4\r\n<a>x\r\n4\r\n</a>\r\n0\r\n\r\n"));
            Assert.AreEqual(500, chunked.status);
            Assert.AreEqual("<a>x</a>", chunked.body);
        }

        [Test]
        public void PortForwarding_WithoutARouter_SaysSo()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop(); // nothing listens there now
            var result = new UpnpPortMapper().OpenAsync(7777, $"http://127.0.0.1:{port}/desc.xml").Result;
            Assert.IsFalse(result.mapped);
            StringAssert.Contains("nicht erreichbar", result.message);
        }

        static string Description(string control) =>
            "<?xml version=\"1.0\"?><root xmlns=\"urn:schemas-upnp-org:device-1-0\"><device><deviceList><device><serviceList>" +
            "<service><serviceType>urn:schemas-upnp-org:service:WANCommonInterfaceConfig:1</serviceType><controlURL>/ctl/CmnIfCfg</controlURL></service>" +
            "<service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>" + control + "</controlURL></service>" +
            "</serviceList></device></deviceList></device></root>";

        /// <summary>A tiny HTTP server that answers like a home router with UPnP.</summary>
        sealed class FakeRouter : System.IDisposable
        {
            readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            readonly bool _refuse;
            readonly CancellationTokenSource _stop = new CancellationTokenSource();
            public readonly List<string> Requests = new List<string>();
            public string Location => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/rootDesc.xml";

            public FakeRouter(bool refuse)
            {
                _refuse = refuse;
                _listener.Start();
                Task.Run(Serve);
            }

            async Task Serve()
            {
                while (!_stop.IsCancellationRequested)
                {
                    TcpClient c;
                    try { c = await _listener.AcceptTcpClientAsync(); } catch { return; }
                    using (c)
                    {
                        var stream = c.GetStream();
                        string req = await ReadRequest(stream);
                        lock (Requests) Requests.Add(req);
                        string body; int status = 200;
                        if (req.StartsWith("GET")) body = Description("/ctl/IPConn");
                        else if (req.Contains("GetExternalIPAddress")) body = Soap("<u:GetExternalIPAddressResponse><NewExternalIPAddress>85.127.3.200</NewExternalIPAddress></u:GetExternalIPAddressResponse>");
                        else if (req.Contains("AddPortMapping") && _refuse) { status = 500; body = Soap("<s:Fault><detail><UPnPError><errorCode>718</errorCode><errorDescription>ConflictInMappingEntry</errorDescription></UPnPError></detail></s:Fault>"); }
                        else body = Soap("<u:OkResponse/>");
                        var bytes = Encoding.UTF8.GetBytes(body);
                        var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {(status == 200 ? "OK" : "Internal Server Error")}\r\nContent-Type: text/xml\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(head, 0, head.Length);
                        await stream.WriteAsync(bytes, 0, bytes.Length);
                    }
                }
            }

            static string Soap(string inner) => "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body>" + inner + "</s:Body></s:Envelope>";

            static async Task<string> ReadRequest(NetworkStream s)
            {
                var buf = new byte[65536];
                var sb = new StringBuilder();
                int contentLength = -1, headerEnd = -1;
                while (true)
                {
                    int n = await s.ReadAsync(buf, 0, buf.Length);
                    if (n <= 0) break;
                    sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                    string t = sb.ToString();
                    if (headerEnd < 0 && (headerEnd = t.IndexOf("\r\n\r\n")) >= 0)
                    {
                        foreach (var line in t.Substring(0, headerEnd).Split('\n'))
                            if (line.StartsWith("Content-Length:", System.StringComparison.OrdinalIgnoreCase)) contentLength = int.Parse(line.Substring(15).Trim());
                    }
                    if (headerEnd >= 0 && (contentLength < 0 || Encoding.UTF8.GetByteCount(t) - headerEnd - 4 >= contentLength)) return t;
                }
                return sb.ToString();
            }

            public void Dispose() { _stop.Cancel(); _listener.Stop(); }
        }
    }
}
