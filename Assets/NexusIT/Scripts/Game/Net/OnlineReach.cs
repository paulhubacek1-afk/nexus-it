using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using NexusIT.Core;

namespace NexusIT.Game
{
    /// <summary>
    /// How friends can reach the host: home network, VPN adapters (Tailscale, ZeroTier, Radmin VPN, …) and – if the
    /// router allows UPnP – the internet. The router request runs in the background; the menus read <see cref="Summary"/>.
    /// </summary>
    public static class OnlineReach
    {
        public enum RouterState { Idle, Asking, Mapped, Failed }

        public static RouterState Router { get; private set; }
        public static IPAddress ExternalAddress { get; private set; }
        public static string RouterMessage { get; private set; } = "";
        public static int Port { get; private set; }

        static UpnpPortMapper _mapper;
        static int _generation;

        public static void Start(int port)
        {
            Port = port;
            Router = RouterState.Asking;
            RouterMessage = "Router wird gefragt …";
            ExternalAddress = null;
            int gen = ++_generation;
            var mapper = _mapper = new UpnpPortMapper();
            Task.Run(async () =>
            {
                var r = await mapper.OpenAsync(port);
                if (gen != _generation) { if (r.mapped) await mapper.CloseAsync(); return; } // hosting already stopped
                ExternalAddress = r.externalAddress;
                RouterMessage = r.message;
                Router = r.mapped ? RouterState.Mapped : RouterState.Failed;
            });
        }

        public static void Stop()
        {
            _generation++;
            var m = _mapper;
            _mapper = null;
            Router = RouterState.Idle;
            if (m != null) Task.Run(m.CloseAsync);
        }

        /// <summary>This PC's IPv4 addresses with what they are good for (VPN first, then home network).</summary>
        public static List<ReachAddress> Addresses()
        {
            var list = new List<ReachAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                            list.Add(NetReach.Classify(a.Address, ni.Name, ni.Description));
                }
            }
            catch (Exception) { }
            list.Sort((x, y) => Rank(x.kind).CompareTo(Rank(y.kind)));
            return list;
        }

        static int Rank(AddressKind k) => k == AddressKind.Public ? 0 : k == AddressKind.Vpn ? 1 : k == AddressKind.Lan ? 2 : 3;

        /// <summary>The address to put into an invite code: internet if the router forwards, else VPN, else home network.</summary>
        public static IPAddress BestInviteAddress(List<ReachAddress> addresses)
        {
            if (Router == RouterState.Mapped && NetReach.IsReachablePublic(ExternalAddress)) return ExternalAddress;
            foreach (var a in addresses) if (a.kind == AddressKind.Public) return a.address;
            foreach (var a in addresses) if (a.kind == AddressKind.Vpn) return a.address;
            foreach (var a in addresses) if (a.kind == AddressKind.Lan) return a.address;
            return null;
        }

        public static string InviteCodeText()
        {
            var best = BestInviteAddress(Addresses());
            return best != null ? InviteCode.Encode(best, Port) : null;
        }

        /// <summary>Several lines for the pause menu: where friends can connect from, and what to do if not.</summary>
        public static string Summary(string dim, string good, string warn, bool compact = false)
        {
            var addrs = Addresses();
            var lines = new List<string>();
            foreach (var a in addrs)
            {
                if (a.kind == AddressKind.Lan) lines.Add($"Heimnetz: {a.address}:{Port}");
                else if (a.kind == AddressKind.Vpn) lines.Add($"<color={good}>{a.label}: {a.address}:{Port}</color>  <color={dim}>(Freunde im selben VPN)</color>");
                else if (a.kind == AddressKind.Public) lines.Add($"<color={good}>Internet: {a.address}:{Port}</color>");
            }
            switch (Router)
            {
                case RouterState.Asking:
                    lines.Add($"<color={dim}>Internet: Router wird nach einer Portfreigabe gefragt …</color>");
                    break;
                case RouterState.Mapped when NetReach.IsReachablePublic(ExternalAddress):
                    lines.Add($"<color={good}>Internet: {ExternalAddress}:{Port}</color>  <color={dim}>(Router-Freigabe automatisch per UPnP)</color>");
                    break;
                case RouterState.Mapped:
                case RouterState.Failed when ExternalAddress != null && !NetReach.IsReachablePublic(ExternalAddress):
                    lines.Add($"<color={(compact ? dim : warn)}>Internet direkt: nicht möglich – dein Anschluss hat keine eigene öffentliche Adresse (Provider-NAT).</color>");
                    if (!compact) lines.Add($"<color={dim}>Lösung: den Beitritts-Code nutzen, oder alle installieren dasselbe VPN (Tailscale, ZeroTier, Radmin VPN).</color>");
                    break;
                case RouterState.Failed:
                    lines.Add($"<color={(compact ? dim : warn)}>Internet direkt: {RouterMessage}</color>");
                    if (!compact) lines.Add($"<color={dim}>Lösung: den Beitritts-Code nutzen, Port {Port} (TCP) am Router freigeben oder ein VPN (Tailscale, ZeroTier, Radmin VPN).</color>");
                    break;
            }
            string code = InviteCodeText();
            if (code != null) lines.Add($"Einladungscode (direkt): <b>{code}</b>");
            return string.Join("\n", lines);
        }
    }
}
