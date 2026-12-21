using System;
using System.Text;
using System.Threading.Tasks;
using NexusIT.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Online play through Unity Relay: the host gets a short join code, friends type it in. Both sides only
    /// connect outwards to Unity's relay servers, so no port forwarding, no VPN and no public IP is needed.
    /// Players sign in anonymously in the background; there are no accounts to create.
    /// Everything runs on the main thread (Unity Services expects that); call <see cref="Pump"/> every frame.
    /// </summary>
    public static class RelayOnline
    {
        public enum HostState { Off, Starting, Ready, Failed }

        /// <summary>Relay connection type: DTLS = encrypted UDP.</summary>
        const string Protocol = "dtls";

        static TransportPipe _hostPipe;
        static Action<INetLink> _accept;
        static int _hostRetries;
        static TransportPipe _clientPipe;
        static int _generation;

        public static HostState State { get; private set; } = HostState.Off;
        public static string JoinCode { get; private set; }
        public static string Message { get; private set; }

        // ------------------------------------------------------------------ host

        /// <summary>Starts relay hosting in the background; clients that arrive are handed to <paramref name="accept"/>.</summary>
        public static void StartHost(Action<INetLink> accept)
        {
            _hostRetries = 0;
            BeginHost(accept);
        }

        static async void BeginHost(Action<INetLink> accept)
        {
            StopHost();
            _accept = accept;
            int gen = ++_generation;
            State = HostState.Starting;
            Message = "Beitritts-Code wird erstellt …";
            try
            {
                await SignInAsync();
                if (gen != _generation) return;
                Allocation alloc = await RelayService.Instance.CreateAllocationAsync(NetProtocol.MaxPlayers - 1);
                string code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                if (gen != _generation) return;
                var pipe = TransportPipe.HostRelay(alloc.ToRelayServerData(Protocol));
                pipe.Accepted += accept;
                _hostPipe = pipe;
                JoinCode = code;
                State = HostState.Ready;
                Message = "Verbinde mit dem Vermittlungsserver …";
            }
            catch (Exception e)
            {
                if (gen != _generation) return;
                State = HostState.Failed;
                Message = Explain(e);
                Debug.LogWarning("[NEXUS CONNECT] Relay: " + e);
            }
        }

        public static void StopHost()
        {
            _generation++;
            _hostPipe?.Dispose();
            _hostPipe = null;
            JoinCode = null;
            Message = null;
            State = HostState.Off;
            _accept = null;
        }

        // ------------------------------------------------------------------ client

        /// <summary>
        /// Returns a link at once (still connecting); it opens when the code was found and the relay connected,
        /// or closes with a readable reason.
        /// </summary>
        public static INetLink Join(string code)
        {
            LeaveClient();
            var link = new PendingLink();
            JoinAsync(NormalizeCode(code), link, ++_generation);
            return link;
        }

        static async void JoinAsync(string code, PendingLink outer, int gen)
        {
            try
            {
                await SignInAsync();
                JoinAllocation alloc = await RelayService.Instance.JoinAllocationAsync(code);
                if (outer.State == NetLinkState.Closed) return;
                _clientPipe = TransportPipe.ClientRelay(alloc.ToRelayServerData(Protocol), out var inner);
                outer.Attach(inner);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[NEXUS CONNECT] Relay-Beitritt: " + e);
                outer.Fail(Explain(e));
            }
        }

        public static void LeaveClient()
        {
            _clientPipe?.Dispose();
            _clientPipe = null;
        }

        /// <summary>The code is shown only once the relay server accepted the host.</summary>
        public static bool HostReachable => State == HostState.Ready && _hostPipe != null && _hostPipe.RelayEstablished;

        public static void Pump(double now)
        {
            _hostPipe?.Pump(now);
            _clientPipe?.Pump(now);
            if (State == HostState.Ready && _hostPipe != null)
            {
                if (_hostPipe.RelayEstablished) Message = null;
                else if (_hostPipe.RelayFailed)
                {
                    // The relay server refused or dropped the host (no UDP, allocation timed out): one fresh try,
                    // then say so. Players already in the game are disconnected either way.
                    if (_hostRetries++ < 1) { Debug.LogWarning("[NEXUS CONNECT] Relay-Verbindung verloren, neuer Versuch."); BeginHost(_accept); }
                    else
                    {
                        var accept = _accept;
                        StopHost();
                        _accept = accept;
                        State = HostState.Failed;
                        Message = "Keine Verbindung zum Vermittlungsserver (blockiert eine Firewall UDP?). Direkte Verbindung geht weiterhin.";
                    }
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A join code is 6 letters/digits (Unity Relay); everything else is an address or an NX invite.</summary>
        public static bool LooksLikeJoinCode(string text)
        {
            string c = NormalizeCode(text);
            if (c.Length != 6) return false;
            foreach (char ch in c) if (!char.IsLetterOrDigit(ch)) return false;
            return true;
        }

        public static string NormalizeCode(string text)
        {
            var sb = new StringBuilder();
            foreach (char ch in text ?? "") if (!char.IsWhiteSpace(ch) && ch != '-') sb.Append(char.ToUpperInvariant(ch));
            return sb.ToString();
        }

        static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static string Explain(Exception e)
        {
            if (e is RelayServiceException r)
            {
                switch (r.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.EntityNotFound:
                    case RelayExceptionReason.InvalidRequest:
                        return "Diesen Beitritts-Code gibt es nicht (mehr). Bitte den Host nach dem aktuellen Code fragen.";
                    case RelayExceptionReason.AllocationNotFound:
                        return "Das Spiel des Hosts ist nicht mehr offen.";
                    case RelayExceptionReason.InactiveProject:
                    case RelayExceptionReason.Unauthorized:
                    case RelayExceptionReason.Forbidden:
                        return "Online-Dienst ist für dieses Spiel nicht freigeschaltet. Direkte Verbindung geht weiterhin.";
                    case RelayExceptionReason.RateLimited:
                        return "Zu viele Versuche. Bitte kurz warten.";
                    case RelayExceptionReason.NetworkError:
                        return "Keine Verbindung zum Vermittlungsserver. Ist das Internet da?";
                }
                return "Vermittlungsserver: " + r.Message;
            }
            if (e is AuthenticationException || e is RequestFailedException rf && rf.ErrorCode == CommonErrorCodes.TransportError)
                return "Anmeldung beim Online-Dienst fehlgeschlagen. Ist das Internet da?";
            if (e is ServicesInitializationException || e.Message.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Online-Dienst ist in dieser Version nicht eingerichtet. Direkte Verbindung geht weiterhin.";
            return "Online-Verbindung fehlgeschlagen: " + e.Message;
        }

        /// <summary>The link NetClient holds while the code is still being looked up; forwards to the real one.</summary>
        sealed class PendingLink : INetLink
        {
            INetLink _inner;
            string _reason;
            bool _closed;

            public NetLinkState State => _closed ? NetLinkState.Closed : _inner?.State ?? NetLinkState.Connecting;
            public string CloseReason => _reason ?? _inner?.CloseReason;
            public string RemoteAddress => "Relay";

            public void Attach(INetLink inner) { _inner = inner; if (_closed) inner.Close(); }
            public void Fail(string reason) { _reason ??= reason; Close(); }
            public void Send(byte[] data) => _inner?.Send(data);
            public int Read(byte[] buffer, int offset, int count) => _inner?.Read(buffer, offset, count) ?? 0;
            public void Close()
            {
                if (_closed) return;
                _closed = true;
                _inner?.Close();
            }
        }
    }
}
