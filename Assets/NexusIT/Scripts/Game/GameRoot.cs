using System;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The shell's single state owner: Title -> Playing <-> Paused -> Ended.</summary>
    public enum ShellState { Title, Playing, Paused, Ended }

    /// <summary>NEXUS CONNECT role of this machine.</summary>
    public enum NetMode { Offline, Host, Client }

    /// <summary>
    /// Owns the running Simulation and the shell state. Every gameplay change goes through Execute(),
    /// which is the seam where a multiplayer client will forward the command to the host instead.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        [SerializeField] ContentDatabaseAsset contentAsset;
        [Tooltip("Game minutes between autosaves.")]
        [SerializeField] int autosaveEveryGameMinutes = 12 * 60;

        public Simulation Sim { get; private set; }
        public ContentDatabase Content { get; private set; }
        public ShellState Shell { get; private set; } = ShellState.Title;
        public NetMode Mode { get; private set; } = NetMode.Offline;
        public NetHost Host { get; private set; }
        public NetClient Client { get; private set; }
        public bool IsClient => Mode == NetMode.Client;
        public int LocalPlayerId => Mode == NetMode.Client && Client != null ? Math.Max(0, Client.PlayerId) : 0;
        /// <summary>Must match on host and client: game version plus protocol version.</summary>
        public static string BuildId => Application.version + "/p" + NetProtocol.Version;
        /// <summary>Why the last online session ended (shown in the menu), null if it ended normally.</summary>
        public string LastNetMessage { get; set; }
        /// <summary>True while a client swaps in a resync snapshot: views keep the player where they are.</summary>
        public bool KeepPlayerPosition { get; private set; }
        public event Action NetChanged;
        readonly System.Collections.Generic.HashSet<int> _loudSeqs = new System.Collections.Generic.HashSet<int>();

        /// <summary>True while a full-screen panel (terminal, inventory, menus) owns the mouse.</summary>
        public bool UiCapturesInput { get; set; }

        public event Action<ShellState> ShellChanged;
        public event Action<SimEvent> SimEvent;
        public event Action SimReplaced;
        /// <summary>Feedback for a command (message, success) — HUD toasts listen.</summary>
        public event Action<string, Tone> Feedback;

        long _lastAutosaveMinute;
        double _nextAutosaveAttempt;
        bool _autosaveErrorShown;

        void Awake()
        {
            Instance = this;
            Content = contentAsset != null ? contentAsset.Get() : DefaultContent.Build();
            NexusInput.Enable();
            GameSettings.Load();
            if (GetComponent<NetPresence>() == null) gameObject.AddComponent<NetPresence>();
            if (FindAnyObjectByType<WebStudioUI>() == null) new GameObject("WebStudio").AddComponent<WebStudioUI>();
        }

        void OnDestroy()
        {
            StopHosting();
            if (Client != null) { Client.Dispose(); Client = null; }
            RelayOnline.LeaveClient();
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        System.Collections.IEnumerator Start()
        {
            GameSettings.ApplyCameras();
            SetShell(ShellState.Title);
            // Optional: "NexusIT.exe -connect 192.168.0.20:7777 -name Ben" joins a host right after the intro.
            var args = Environment.GetCommandLineArgs();
            string address = null, playerName = "Techniker";
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-connect") address = args[i + 1];
                if (args[i] == "-name") playerName = args[i + 1];
            }
            if (address == null) yield break;
            while (BootSequence.Running) yield return null;
            if (!JoinOnline(address, playerName, out var err)) Notify(err, Tone.Bad);
        }

        void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            RelayOnline.Pump(now);
            if (Host != null) Host.Poll(now);
            if (Client != null)
            {
                Client.Poll(now);
                if (Client != null && (Client.Status == NetClientStatus.Failed || Client.Status == NetClientStatus.Closed))
                {
                    // Still in the menu (joining failed): stay there and show why.
                    LeaveOnline(Client.Error ?? "Verbindung zum Host verloren.", toTitle: Shell != ShellState.Title);
                    return;
                }
            }

            // Online the world keeps running while someone sits in the pause menu.
            bool running = Shell == ShellState.Playing || (Shell == ShellState.Paused && Mode != NetMode.Offline);
            if (running && Sim != null)
            {
                // A client never runs the clock itself: time arrives from the host with everything else.
                if (Mode != NetMode.Client)
                {
                    Sim.Tick(Time.deltaTime);
                    Host?.AfterTick();
                }
                if (Sim.State.company.bankrupt) { SetShell(ShellState.Ended); return; }
                if (Mode != NetMode.Client && now >= _nextAutosaveAttempt &&
                    (_nextAutosaveAttempt > 0 || Sim.State.minute - _lastAutosaveMinute >= autosaveEveryGameMinutes)) Autosave();
            }

            if (NexusInput.Pause.WasPressedThisFrame())
            {
                if (UiCapturesInput || BuildModeController.Active) return; // panels and build mode close themselves on Esc
                if (Shell == ShellState.Playing) SetShell(ShellState.Paused);
                else if (Shell == ShellState.Paused) SetShell(ShellState.Playing);
            }
        }

        // ------------------------------------------------------------------ session

        public bool NewGame(string companyName, out string error)
        {
            int seed = Environment.TickCount & 0x7FFFFFFF;
            var next = Simulation.NewGame(Content, seed, companyName);
            // Do not change the live session until the old save is archived and the new save is committed.
            if (!SaveSystem.SaveNewCompany(next.State, out error)) return false;
            if (IsClient) LeaveOnline(null, toTitle: false);
            StopHosting();
            LastNetMessage = null;
            UseSim(next);
            SetShell(ShellState.Playing);
            return true;
        }

        public bool LoadGame(int slot, out string error)
        {
            var state = SaveSystem.Load(slot, out error);
            if (state == null) return false;
            Simulation loaded;
            try
            {
                loaded = new Simulation(state, Content);
                loaded.ReleaseRemoteComputers();
            }
            catch (Exception e)
            {
                error = "Spielstand konnte nicht übernommen werden: " + e.Message;
                return false;
            }
            // Restoring an archived company is reversible: preserve the current autosave
            // as well, including current progress if we are restoring from the pause screen.
            if (slot == SaveSystem.PreviousCompanySlot)
            {
                if (Shell == ShellState.Paused && !TryAutosave(out error)) return false;
                if (!SaveSystem.SaveNewCompany(loaded.State, out error)) return false;
            }
            if (IsClient) LeaveOnline(null, toTitle: false);
            LastNetMessage = null;
            UseSim(loaded);
            Host?.ReplaceSim(Sim); // co-op partners get the loaded company
            SetShell(state.company.bankrupt ? ShellState.Ended : ShellState.Playing);
            return true;
        }

        public bool SaveGame(int slot, out string error)
        {
            error = "Kein laufendes Spiel.";
            if (IsClient) { error = "Im Online-Spiel speichert nur der Host."; return false; }
            return Sim != null && SaveSystem.Save(slot, Sim.State, out error);
        }

        public void Autosave()
        {
            if (TryAutosave(out var error) || _autosaveErrorShown) return;
            _autosaveErrorShown = true;
            Notify("Automatisches Speichern fehlgeschlagen: " + error, Tone.Warning);
        }

        bool TryAutosave(out string error)
        {
            error = null;
            if (Sim == null || Sim.State.company.bankrupt || IsClient) return true;
            if (!SaveSystem.Save(SaveSystem.AutosaveSlot, Sim.State, out error))
            {
                _nextAutosaveAttempt = Time.unscaledTimeAsDouble + 30;
                return false;
            }
            _lastAutosaveMinute = Sim.State.minute;
            _nextAutosaveAttempt = 0;
            _autosaveErrorShown = false;
            return true;
        }

        public bool QuitToTitle(out string error)
        {
            error = null;
            if (IsClient) { LeaveOnline(null); return true; }
            // Do not empty the live session until the promised save is actually on disk.
            if (Shell != ShellState.Ended && !TryAutosave(out error)) return false;
            StopHosting();
            UseSim(null);
            SetShell(ShellState.Title);
            return true;
        }

        void UseSim(Simulation sim)
        {
            if (Sim != null) Sim.Changed -= OnSimChanged;
            Sim = sim;
            if (Sim != null)
            {
                Sim.Changed += OnSimChanged;
                _lastAutosaveMinute = Sim.State.minute;
                _nextAutosaveAttempt = 0;
                _autosaveErrorShown = false;
            }
            SimReplaced?.Invoke();
        }

        public void SetShell(ShellState s)
        {
            Shell = s;
            bool freeze = s == ShellState.Paused && Mode == NetMode.Offline;
            Time.timeScale = freeze ? 0f : 1f;
            AudioListener.pause = freeze;
            NexusInput.SetCursorFree(s != ShellState.Playing || UiCapturesInput);
            ShellChanged?.Invoke(s);
        }

        void OnSimChanged(SimEvent e)
        {
            SimEvent?.Invoke(e);
            if (e.type == SimEventType.GarageUpgraded) Autosave();
        }

        // ------------------------------------------------------------------ commands

        /// <summary>
        /// Single entry point for player actions. Offline and on the host it runs on the local Simulation
        /// (the host also streams it to the clients); a client only sends it and the host decides.
        /// </summary>
        public event Action<int, CommandResult> ClientCommandFinished;

        public CommandResult Execute(Command cmd, bool quietSuccess = false) => Execute(cmd, out _, quietSuccess);

        public CommandResult Execute(Command cmd, out int sentSequence, bool quietSuccess = false)
        {
            sentSequence = -1;
            if (Sim == null || Shell != ShellState.Playing) return CommandResult.Fail("Kein laufendes Spiel.");
            cmd.playerId = LocalPlayerId;
            if (IsClient)
            {
                // The host decides. The answer comes back with OwnCommandApplied; until then this is "sent".
                int seq = Client.SendCommand(cmd);
                if (seq < 0) return CommandResult.Fail("Keine Verbindung zum Host.");
                sentSequence = seq;
                if (!quietSuccess) _loudSeqs.Add(seq);
                return CommandResult.Ok();
            }
            var r = Host != null ? Host.ExecuteLocal(cmd) : Sim.Execute(cmd);
            if (!r.ok)
            {
                Sfx.Play(SfxId.Error, 0.6f);
                Feedback?.Invoke(r.message, Tone.Bad);
            }
            else if (!quietSuccess && !string.IsNullOrEmpty(r.message))
            {
                Feedback?.Invoke(r.message, Tone.Neutral);
            }
            if (Sim.State.company.bankrupt) SetShell(ShellState.Ended);
            return r;
        }

        public void Notify(string message, Tone tone) => Feedback?.Invoke(message, tone);

        // ------------------------------------------------------------------ NEXUS CONNECT

        /// <summary>Opens the running game for co-op partners in the local network (or via port forwarding / VPN).</summary>
        public bool StartHosting(int port, string playerName, out string error)
        {
            error = null;
            if (Sim == null || IsClient) { error = "Kein eigenes Spiel geladen."; return false; }
            if (Host != null) return true;
            try
            {
                Host = new NetHost(Sim, NetSerializer.Write, playerName, BuildId, port);
            }
            catch (Exception e)
            {
                error = $"Port {port} lässt sich nicht öffnen: {e.Message}";
                return false;
            }
            Host.Info += msg => Notify(msg, Tone.Neutral);
            OnlineReach.Start(port); // asks the router (UPnP) in the background to forward the port
            RelayOnline.StartHost(link => Host?.Accept(link)); // join code for friends anywhere
            Mode = NetMode.Host;
            NetChanged?.Invoke();
            Autosave();
            return true;
        }

        public void StopHosting()
        {
            if (Host == null) return;
            Host.Dispose();
            Host = null;
            OnlineReach.Stop();
            RelayOnline.StopHost();
            if (Mode == NetMode.Host) Mode = NetMode.Offline;
            Sim?.ReleaseRemoteComputers();
            NetChanged?.Invoke();
        }

        /// <summary>Connects to a host. The game starts when the host's company arrives.</summary>
        public bool JoinOnline(string address, string playerName, out string error)
        {
            error = null;
            bool relay = RelayOnline.LooksLikeJoinCode(address);
            string hostName = null; int port = 0;
            if (!relay && !NetClient.ParseAddress(address, out hostName, out port)) { error = "Eingabe ungültig. Beispiel: Beitritts-Code K7QX2M, 192.168.0.20:7777 oder NX-…"; return false; }
            if (Client != null) LeaveOnline(null, toTitle: false);
            StopHosting();
            LastNetMessage = null;
            Client = new NetClient(Content, NetSerializer.Read, playerName, BuildId);
            Client.SimReplaced += OnClientSim;
            Client.OwnCommandApplied += OnOwnCommand;
            Client.CommandRefused += (seq, reason) =>
            {
                _loudSeqs.Remove(seq);
                Sfx.Play(SfxId.Error, 0.6f);
                Feedback?.Invoke(reason, Tone.Bad);
                ClientCommandFinished?.Invoke(seq, CommandResult.Fail(reason));
            };
            Client.PlayersChanged += () => NetChanged?.Invoke();
            Mode = NetMode.Client;
            if (relay) Client.Connect(RelayOnline.Join(address));
            else Client.Connect(hostName, port);
            NetChanged?.Invoke();
            return true;
        }

        public void LeaveOnline(string reason, bool toTitle = true)
        {
            if (Client == null) return;
            Client.Dispose();
            Client = null;
            RelayOnline.LeaveClient();
            _loudSeqs.Clear();
            Mode = NetMode.Offline;
            LastNetMessage = reason;
            if (toTitle)
            {
                UseSim(null);
                SetShell(ShellState.Title);
                if (!string.IsNullOrEmpty(reason)) Notify(reason, Tone.Bad);
            }
            NetChanged?.Invoke();
        }

        void OnClientSim(Simulation sim)
        {
            bool first = Sim == null || Shell == ShellState.Title;
            if (!first) Debug.Log($"[NEXUS CONNECT] Resync #{Client.Resyncs} bei Minute {sim.State.minute}");
            KeepPlayerPosition = !first;
            UseSim(sim);
            KeepPlayerPosition = false;
            if (first)
            {
                SetShell(ShellState.Playing);
                Notify($"Verbunden mit {sim.State.company.name}.", Tone.Good);
            }
        }

        void OnOwnCommand(int seq, Command cmd, CommandResult r)
        {
            bool loud = _loudSeqs.Remove(seq);
            ClientCommandFinished?.Invoke(seq, r);
            if (!r.ok)
            {
                Sfx.Play(SfxId.Error, 0.6f);
                Feedback?.Invoke(r.message, Tone.Bad);
            }
            else if (loud && !string.IsNullOrEmpty(r.message)) Feedback?.Invoke(r.message, Tone.Neutral);
            if (Sim != null && Sim.State.company.bankrupt) SetShell(ShellState.Ended);
        }
    }
}
