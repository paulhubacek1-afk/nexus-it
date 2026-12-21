using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 9: NEXUS CONNECT host/client over real TCP sockets on localhost.</summary>
    public class NetTests
    {
        const string Build = "test-build";

        static byte[] Serialize(GameState s)
        {
#if UNITY_5_3_OR_NEWER
            return Encoding.UTF8.GetBytes(UnityEngine.JsonUtility.ToJson(s));
#else
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(s, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }

        static GameState Deserialize(byte[] b)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<GameState>(Encoding.UTF8.GetString(b));
#else
            return System.Text.Json.JsonSerializer.Deserialize<GameState>(b, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }

        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static double Now => Clock.Elapsed.TotalSeconds;

        sealed class Session : IDisposable
        {
            public Simulation HostSim;
            public NetHost Host;
            public readonly ContentDatabase Content = DefaultContent.Build();

            public Session()
            {
                HostSim = Simulation.NewGame(Content, 4242, "Netz-IT");
                HostSim.State.company.moneyCents = 50_000_00;
                Host = new NetHost(HostSim, Serialize, "Chefin", Build, port: 0, loopbackOnly: true);
            }

            public NetClient Join(string name, string build = Build)
            {
                var c = new NetClient(Content, Deserialize, name, build);
                c.Connect("127.0.0.1", Host.Port);
                Pump(() => c.Status != NetClientStatus.Connecting, c);
                return c;
            }

            public void Pump(Func<bool> until, params NetClient[] clients)
            {
                var start = Now;
                while (!until())
                {
                    Host.Poll(Now);
                    foreach (var c in clients) c.Poll(Now);
                    if (Now - start > 5) Assert.Fail("Zeitüberschreitung im Netztest.");
                    System.Threading.Thread.Sleep(1);
                }
            }

            /// <summary>Lets every message in flight arrive.</summary>
            public void Settle(params NetClient[] clients)
            {
                for (int i = 0; i < 30; i++)
                {
                    Host.Poll(Now);
                    foreach (var c in clients) c.Poll(Now);
                    System.Threading.Thread.Sleep(2);
                }
            }

            public void Dispose() => Host.Dispose();
        }

        [Test]
        public void ClientJoinsOverALinkInsteadOfTcp()
        {
            using (var s = new Session())
            {
                var (hostSide, clientSide) = MemoryLink.Pair();
                s.Host.Accept(hostSide);
                var c = new NetClient(s.Content, Deserialize, "Relay-Rita", Build);
                c.Connect(clientSide);
                s.Pump(() => c.Status != NetClientStatus.Connecting, c);
                Assert.AreEqual(NetClientStatus.Joined, c.Status, c.Error);
                Assert.AreEqual(NetProtocol.StateHash(s.HostSim.State), NetProtocol.StateHash(c.Sim.State));

                // Time and commands flow over the link like over TCP.
                var job = s.HostSim.State.jobs.First(j => j.status == JobStatus.Offered);
                c.SendCommand(Command.AcceptJob(job.id));
                s.Pump(() => s.HostSim.State.jobs.First(j => j.id == job.id).status != JobStatus.Offered, c);
                s.HostSim.AdvanceMinutes(30);
                s.Host.AfterTick();
                s.Settle(c);
                Assert.AreEqual(NetProtocol.StateHash(s.HostSim.State), NetProtocol.StateHash(c.Sim.State));

                // The host leaving reaches the client.
                hostSide.Close();
                s.Pump(() => c.Status != NetClientStatus.Joined, c);
                Assert.AreEqual(NetClientStatus.Failed, c.Status);
                c.Dispose();
            }
        }

        [Test]
        public void SmallPacketsWithAFullSendWindowStillDeliverTheWholeSnapshot()
        {
            // Emulates a relay transport: unpaired links, the bytes move in 900-byte packets and at most 8 per pump.
            using (var s = new Session())
            {
                var hostSide = new MemoryLink();
                var clientSide = new MemoryLink();
                s.Host.Accept(hostSide);
                var c = new NetClient(s.Content, Deserialize, "Paula", Build);
                c.Connect(clientSide);
                int packets = 0;
                void Move(MemoryLink from, MemoryLink to)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        var part = from.TakeOutgoing(900);
                        if (part == null) return;
                        to.Deliver(part, 0, part.Length);
                        packets++;
                    }
                }
                var start = Now;
                while (c.Status == NetClientStatus.Connecting)
                {
                    s.Host.Poll(Now);
                    c.Poll(Now);
                    Move(clientSide, hostSide);
                    Move(hostSide, clientSide);
                    if (Now - start > 10) Assert.Fail("Zeitüberschreitung.");
                }
                Assert.AreEqual(NetClientStatus.Joined, c.Status, c.Error);
                Assert.Greater(packets, 4, "Der Spielstand sollte auf mehrere Pakete verteilt worden sein.");
                Assert.AreEqual(NetProtocol.StateHash(s.HostSim.State), NetProtocol.StateHash(c.Sim.State));

                // A packet the transport could not send goes back to the front and keeps the order.
                var q = new MemoryLink();
                q.Send(new byte[] { 1, 2, 3, 4 });
                q.Send(new byte[] { 5 });
                var p1 = q.TakeOutgoing(2);
                q.ReturnOutgoing(p1);
                Assert.AreEqual(5, q.PendingOut);
                var all = new System.Collections.Generic.List<byte>();
                for (byte[] part; (part = q.TakeOutgoing(3)) != null;) all.AddRange(part);
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, all);
                Assert.AreEqual(0, q.PendingOut);
                c.Dispose();
            }
        }

        [Test]
        public void ClientJoinsAndGetsTheHostState()
        {
            using (var s = new Session())
            using (var c = s.Join("Max"))
            {
                Assert.AreEqual(NetClientStatus.Joined, c.Status, c.Error);
                Assert.AreEqual(1, c.PlayerId);
                Assert.AreEqual(NetProtocol.StateHash(s.HostSim.State), NetProtocol.StateHash(c.Sim.State));
                Assert.AreEqual("Netz-IT", c.Sim.State.company.name);
                s.Pump(() => c.Players.Count() == 2, c);
                Assert.IsTrue(c.Players.Any(p => p.id == 0 && p.name == "Chefin"));
                Assert.AreEqual(1, s.Host.ClientCount);
            }
        }

        [Test]
        public void TimeAndCommandsStayInSyncForAGameDay()
        {
            using (var s = new Session())
            using (var a = s.Join("Anna"))
            using (var b = s.Join("Ben"))
            {
                for (int i = 0; i < 24 * 60; i++)
                {
                    s.HostSim.AdvanceMinutes(1);
                    s.Host.AfterTick();
                    if (i % 90 == 10)
                    {
                        var offer = s.HostSim.State.jobs.FirstOrDefault(j => j.status == JobStatus.Offered);
                        if (offer != null) a.SendCommand(Command.AcceptJob(offer.id));
                        b.SendCommand(Command.Buy("ram_t2"));
                        s.Host.ExecuteLocal(Command.Buy("psu_300"));
                    }
                    if (i % 30 == 0) s.Settle(a, b);
                }
                s.Settle(a, b);
                ulong h = NetProtocol.StateHash(s.HostSim.State);
                Assert.AreEqual(h, NetProtocol.StateHash(a.Sim.State));
                Assert.AreEqual(h, NetProtocol.StateHash(b.Sim.State));
                Assert.AreEqual(s.HostSim.State.company.moneyCents, a.Sim.State.company.moneyCents);
                Assert.AreEqual(0, a.Resyncs, "kein Resync nötig, wenn alles deterministisch läuft");
                Assert.Greater(a.HashChecks, 10);
            }
        }

        [Test]
        public void ClientCannotActAsAnotherPlayer()
        {
            using (var s = new Session())
            using (var c = s.Join("Mallory"))
            {
                // Put a device in the intake shelf and let the client pick it up while claiming to be the host.
                var pc = s.HostSim.State.computers.FirstOrDefault();
                if (pc == null)
                {
                    var job = s.HostSim.State.jobs.First(j => j.status == JobStatus.Offered);
                    s.Host.ExecuteLocal(Command.AcceptJob(job.id));
                    pc = s.HostSim.State.computers.First();
                }
                s.Settle(c);
                var cmd = Command.PickUp(pc.id);
                cmd.playerId = 0;
                c.SendCommand(cmd);
                s.Settle(c);
                Assert.AreEqual(SpotArea.Carried, pc.area);
                Assert.AreEqual(1, pc.carriedBy, "der Host setzt die Spieler-ID aus der Verbindung");
                Assert.AreEqual(1, c.Sim.State.Computer(pc.id).carriedBy);

                // When that player leaves, the device goes back on a shelf for everyone.
                c.Dispose();
                s.Pump(() => s.Host.ClientCount == 0);
                Assert.AreNotEqual(SpotArea.Carried, pc.area);
                Assert.AreEqual(-1, pc.carriedBy);
            }
        }

        [Test]
        public void HostOnlyCommandIsRefused()
        {
            using (var s = new Session())
            using (var c = s.Join("Eve"))
            {
                string refused = null;
                c.CommandRefused += (seq, reason) => refused = reason;
                c.SendCommand(Command.ReleaseCarried(0));
                s.Pump(() => refused != null, c);
                StringAssert.Contains("nicht erlaubt", refused);
            }
        }

        [Test]
        public void CommandFloodIsRateLimited()
        {
            using (var s = new Session())
            using (var c = s.Join("Spam"))
            {
                int refused = 0, applied = 0;
                c.CommandRefused += (seq, reason) => refused++;
                c.OwnCommandApplied += (seq, cmd, r) => applied++;
                for (int i = 0; i < 200; i++) c.SendCommand(Command.SellScrap());
                s.Pump(() => refused + applied == 200, c);
                Assert.Greater(refused, 100);
                Assert.LessOrEqual(applied, (int)NetProtocol.CommandBurst + 10);
                Assert.AreEqual(NetClientStatus.Joined, c.Status);
            }
        }

        [Test]
        public void OversizedMessageDisconnectsTheClient()
        {
            using (var s = new Session())
            using (var c = s.Join("Big"))
            {
                var frame = new byte[NetProtocol.MaxClientFrame + 100];
                int len = frame.Length - 4;
                frame[0] = (byte)len; frame[1] = (byte)(len >> 8); frame[2] = (byte)(len >> 16); frame[3] = (byte)(len >> 24);
                frame[4] = (byte)MsgType.CmdRequest;
                c.SendRaw(frame);
                s.Pump(() => s.Host.ClientCount == 0, c);
                s.Pump(() => c.Status == NetClientStatus.Failed, c);
            }
        }

        [Test]
        public void WrongVersionIsRejected()
        {
            using (var s = new Session())
            using (var c = s.Join("Alt", build: "0.0.1"))
            {
                Assert.AreEqual(NetClientStatus.Failed, c.Status);
                StringAssert.Contains("Spielversion", c.Error);
                Assert.AreEqual(0, s.Host.ClientCount);
            }
        }

        [Test]
        public void GameIsFullAfterMaxPlayers()
        {
            using (var s = new Session())
            {
                var clients = Enumerable.Range(0, NetProtocol.MaxPlayers - 1).Select(i => s.Join("P" + i)).ToList();
                Assert.IsTrue(clients.All(c => c.Status == NetClientStatus.Joined));
                using (var extra = s.Join("Zu viel"))
                {
                    Assert.AreEqual(NetClientStatus.Failed, extra.Status);
                    StringAssert.Contains("voll", extra.Error);
                }
                foreach (var c in clients) c.Dispose();
            }
        }

        [Test]
        public void DesyncIsDetectedAndRepairedBySnapshot()
        {
            using (var s = new Session())
            using (var c = s.Join("Drift"))
            {
                c.Sim.State.company.moneyCents += 12345; // simulate drift on the client
                s.HostSim.AdvanceMinutes(61);
                s.Host.AfterTick();
                s.Pump(() => c.Resyncs == 1, c);
                Assert.AreEqual(s.HostSim.State.company.moneyCents, c.Sim.State.company.moneyCents);
                Assert.AreEqual(NetProtocol.StateHash(s.HostSim.State), NetProtocol.StateHash(c.Sim.State));
            }
        }

        [Test]
        public void PosesAreRelayedAndNamesCleaned()
        {
            using (var s = new Session())
            using (var a = s.Join("  <b>Anna</b>\n  "))
            using (var b = s.Join(""))
            {
                s.Pump(() => b.Players.Count() == 3 && a.Players.Count() == 3, a, b);
                Assert.AreEqual("bAnna/b", b.Player(1).name);
                Assert.AreEqual("Spieler 3", a.Player(2).name);
                a.SendPose(new NetPose { x = 1, y = 2, z = 3, yaw = 90 });
                s.Host.SendHostPose(new NetPose { x = -1, y = 0, z = 0, yaw = 0 });
                s.Pump(() => b.Player(1).pose.valid && b.Player(0).pose.valid, a, b);
                Assert.AreEqual(3f, b.Player(1).pose.z);
                Assert.AreEqual(-1f, b.Player(0).pose.x);
            }
        }

        [Test]
        public void AddressParsing()
        {
            Assert.IsTrue(NetClient.ParseAddress("192.168.0.5", out var h, out var p));
            Assert.AreEqual("192.168.0.5", h); Assert.AreEqual(NetProtocol.DefaultPort, p);
            Assert.IsTrue(NetClient.ParseAddress("host.lan:9000", out h, out p));
            Assert.AreEqual("host.lan", h); Assert.AreEqual(9000, p);
            Assert.IsTrue(NetClient.ParseAddress("[::1]:7000", out h, out p));
            Assert.AreEqual("::1", h); Assert.AreEqual(7000, p);
            Assert.IsFalse(NetClient.ParseAddress("", out _, out _));
            Assert.IsFalse(NetClient.ParseAddress("x:abc", out _, out _));
        }

        [Test]
        public void HostLeavingEndsTheClientSession()
        {
            var s = new Session();
            var c = s.Join("Bye");
            s.Dispose();
            var start = Now;
            while (c.Status == NetClientStatus.Joined && Now - start < 5) { c.Poll(Now); System.Threading.Thread.Sleep(2); }
            Assert.AreNotEqual(NetClientStatus.Joined, c.Status);
            c.Dispose();
        }
    }
}
