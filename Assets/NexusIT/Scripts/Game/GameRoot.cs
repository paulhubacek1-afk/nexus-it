using System;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The shell's single state owner: Title -> Playing <-> Paused -> Ended.</summary>
    public enum ShellState { Title, Playing, Paused, Ended }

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
        public int LocalPlayerId => 0;

        /// <summary>True while a full-screen panel (terminal, inventory, menus) owns the mouse.</summary>
        public bool UiCapturesInput { get; set; }

        public event Action<ShellState> ShellChanged;
        public event Action<SimEvent> SimEvent;
        public event Action SimReplaced;
        /// <summary>Feedback for a command (message, success) — HUD toasts listen.</summary>
        public event Action<string, Tone> Feedback;

        long _lastAutosaveMinute;

        void Awake()
        {
            Instance = this;
            Content = contentAsset != null ? contentAsset.Get() : DefaultContent.Build();
            NexusInput.Enable();
            Application.targetFrameRate = 144;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Start() => SetShell(ShellState.Title);

        void Update()
        {
            if (Shell == ShellState.Playing && Sim != null)
            {
                Sim.Tick(Time.deltaTime);
                if (Sim.State.company.bankrupt) { SetShell(ShellState.Ended); return; }
                if (Sim.State.minute - _lastAutosaveMinute >= autosaveEveryGameMinutes) Autosave();
            }

            if (NexusInput.Pause.WasPressedThisFrame())
            {
                if (UiCapturesInput || BuildModeController.Active) return; // panels and build mode close themselves on Esc
                if (Shell == ShellState.Playing) SetShell(ShellState.Paused);
                else if (Shell == ShellState.Paused) SetShell(ShellState.Playing);
            }
        }

        // ------------------------------------------------------------------ session

        public void NewGame(string companyName)
        {
            int seed = Environment.TickCount & 0x7FFFFFFF;
            UseSim(Simulation.NewGame(Content, seed, companyName));
            SetShell(ShellState.Playing);
            Autosave();
        }

        public bool LoadGame(int slot, out string error)
        {
            var state = SaveSystem.Load(slot, out error);
            if (state == null) return false;
            UseSim(new Simulation(state, Content));
            SetShell(state.company.bankrupt ? ShellState.Ended : ShellState.Playing);
            return true;
        }

        public bool SaveGame(int slot, out string error)
        {
            error = "Kein laufendes Spiel.";
            return Sim != null && SaveSystem.Save(slot, Sim.State, out error);
        }

        public void Autosave()
        {
            if (Sim == null || Sim.State.company.bankrupt) return;
            _lastAutosaveMinute = Sim.State.minute;
            SaveSystem.Save(SaveSystem.AutosaveSlot, Sim.State, out _);
        }

        public void QuitToTitle()
        {
            if (Shell != ShellState.Ended) Autosave();
            UseSim(null);
            SetShell(ShellState.Title);
        }

        void UseSim(Simulation sim)
        {
            if (Sim != null) Sim.Changed -= OnSimChanged;
            Sim = sim;
            if (Sim != null)
            {
                Sim.Changed += OnSimChanged;
                _lastAutosaveMinute = Sim.State.minute;
            }
            SimReplaced?.Invoke();
        }

        public void SetShell(ShellState s)
        {
            Shell = s;
            Time.timeScale = s == ShellState.Paused ? 0f : 1f;
            AudioListener.pause = s == ShellState.Paused;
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
        /// Single entry point for player actions. Singleplayer executes locally; the multiplayer layer
        /// (Phase 7) replaces this with a ServerRpc and the host's result.
        /// </summary>
        public CommandResult Execute(Command cmd, bool quietSuccess = false)
        {
            if (Sim == null || Shell != ShellState.Playing) return CommandResult.Fail("Kein laufendes Spiel.");
            cmd.playerId = LocalPlayerId;
            var r = Sim.Execute(cmd);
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
    }
}
