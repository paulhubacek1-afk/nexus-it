using UnityEngine;
using UnityEngine.InputSystem;

namespace NexusIT.Game
{
    /// <summary>All player input, defined in code with the Input System (keyboard/mouse + gamepad).</summary>
    public static class NexusInput
    {
        static InputActionMap _map;
        static bool _gamepadHints;

        public static InputAction Move { get; private set; }
        public static InputAction Look { get; private set; }
        public static InputAction Sprint { get; private set; }
        public static InputAction Primary { get; private set; }     // E
        public static InputAction Secondary { get; private set; }   // F
        public static InputAction Tertiary { get; private set; }    // R
        public static InputAction Inventory { get; private set; }   // Tab
        public static InputAction Pause { get; private set; }       // Esc

        public static void Enable()
        {
            if (_map == null) Build();
            _map.Enable();
        }

        static void Build()
        {
            _map = new InputActionMap("Player");

            Move = _map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick");

            Look = _map.AddAction("Look", InputActionType.Value);
            Look.AddBinding("<Mouse>/delta");
            Look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=12,y=12)");

            Sprint = _map.AddAction("Sprint", InputActionType.Button);
            Sprint.AddBinding("<Keyboard>/leftShift");
            Sprint.AddBinding("<Gamepad>/leftStickPress");

            Primary = _map.AddAction("Primary", InputActionType.Button);
            Primary.AddBinding("<Keyboard>/e");
            Primary.AddBinding("<Gamepad>/buttonSouth");

            Secondary = _map.AddAction("Secondary", InputActionType.Button);
            Secondary.AddBinding("<Keyboard>/f");
            Secondary.AddBinding("<Gamepad>/buttonWest");

            Tertiary = _map.AddAction("Tertiary", InputActionType.Button);
            Tertiary.AddBinding("<Keyboard>/r");
            Tertiary.AddBinding("<Gamepad>/buttonNorth");

            Inventory = _map.AddAction("Inventory", InputActionType.Button);
            Inventory.AddBinding("<Keyboard>/tab");
            Inventory.AddBinding("<Keyboard>/i");
            Inventory.AddBinding("<Gamepad>/select");

            Pause = _map.AddAction("Pause", InputActionType.Button);
            Pause.AddBinding("<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");

            string saved = PlayerPrefs.GetString(PrefsKey, "");
            if (!string.IsNullOrEmpty(saved))
            {
                try { _map.LoadBindingOverridesFromJson(saved); }
                catch (System.Exception e) { Debug.LogWarning("Tastenbelegung konnte nicht geladen werden: " + e.Message); _map.RemoveAllBindingOverrides(); }
            }
            foreach (var action in _map.actions) action.performed += OnPerformed;

            Rebindable = new[]
            {
                new RebindEntry("Interagieren 1", Primary, KeyboardBinding(Primary)),
                new RebindEntry("Interagieren 2", Secondary, KeyboardBinding(Secondary)),
                new RebindEntry("Interagieren 3", Tertiary, KeyboardBinding(Tertiary)),
                new RebindEntry("Inventar", Inventory, KeyboardBinding(Inventory)),
                new RebindEntry("Sprinten", Sprint, KeyboardBinding(Sprint)),
                new RebindEntry("Vorwärts", Move, 1),
                new RebindEntry("Rückwärts", Move, 2),
                new RebindEntry("Links", Move, 3),
                new RebindEntry("Rechts", Move, 4),
            };
        }

        // ------------------------------------------------------------------ key rebinding

        const string PrefsKey = "nx_binds";

        /// <summary>One keyboard binding the player may change (gamepad bindings stay fixed).</summary>
        public sealed class RebindEntry
        {
            public readonly string label;
            public readonly InputAction action;
            public readonly int bindingIndex;
            public RebindEntry(string label, InputAction action, int bindingIndex) { this.label = label; this.action = action; this.bindingIndex = bindingIndex; }
            public string Path => action.bindings[bindingIndex].effectivePath;
            public string KeyLabel => NexusInput.Label(action, bindingIndex);
        }

        public static RebindEntry[] Rebindable { get; private set; }
        /// <summary>Bumped whenever a binding changes, so texts that show keys can refresh.</summary>
        public static int BindingsVersion { get; private set; }
        public static bool Rebinding => _op != null;

        static InputActionRebindingExtensions.RebindingOperation _op;

        static int KeyboardBinding(InputAction a)
        {
            for (int i = 0; i < a.bindings.Count; i++)
                if (!a.bindings[i].isComposite && a.bindings[i].path.StartsWith("<Keyboard>")) return i;
            return 0;
        }

        static string Label(InputAction a, int index)
        {
            string s = a.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            // Some keys (Tab, Space) come back as the character itself; use the key's name instead.
            if (string.IsNullOrWhiteSpace(s) || s.Length == 1 && char.IsControl(s[0]))
                s = InputControlPath.ToHumanReadableString(a.bindings[index].effectivePath, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return string.IsNullOrWhiteSpace(s) ? "?" : s.Trim().ToUpperInvariant();
        }

        static void OnPerformed(InputAction.CallbackContext ctx)
        {
            var device = ctx.control?.device;
            if (!(device is Gamepad) && !(device is Keyboard) && !(device is Mouse)) return;
            bool usingGamepad = device is Gamepad;
            if (_gamepadHints == usingGamepad) return;
            _gamepadHints = usingGamepad;
            BindingsVersion++;
        }

        /// <summary>Key shown in prompts for an interaction key (E, F, R by default).</summary>
        public static string KeyName(InteractKey k)
        {
            if (_map == null) Build();
            int index = k == InteractKey.Primary ? 0 : k == InteractKey.Secondary ? 1 : 2;
            return _gamepadHints ? Label(Rebindable[index].action, 1) : Rebindable[index].KeyLabel;
        }

        /// <summary>Replaces {E}, {F}, {R}, {INV} and {MOVE} in a text with the keys currently bound.</summary>
        public static string Fill(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            if (_map == null) Build();
            return text.Replace("{E}", KeyName(InteractKey.Primary)).Replace("{F}", KeyName(InteractKey.Secondary))
                       .Replace("{R}", KeyName(InteractKey.Tertiary)).Replace("{INV}", _gamepadHints ? Label(Inventory, 2) : Rebindable[3].KeyLabel)
                       .Replace("{MOVE}", _gamepadHints ? "Linker Stick" :
                           Rebindable[5].KeyLabel + Rebindable[7].KeyLabel + Rebindable[6].KeyLabel + Rebindable[8].KeyLabel)
                       .Replace("{LOOK}", _gamepadHints ? "Rechter Stick" : "Maus")
                       .Replace("{PAUSE}", _gamepadHints ? Label(Pause, 1) : Label(Pause, 0));
        }

        /// <summary>Waits for the next key and binds it. Esc cancels. A key used elsewhere swaps places with this one.</summary>
        public static void StartRebind(RebindEntry entry, System.Action done)
        {
            if (_map == null) Build();
            if (_op != null) return;
            string before = entry.Path;
            _map.Disable();
            _op = entry.action.PerformInteractiveRebinding(entry.bindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithExpectedControlType("Key")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(op => { Finish(); SwapDuplicate(entry, before); Save(); done?.Invoke(); })
                .OnCancel(op => { Finish(); done?.Invoke(); });
            _op.Start();
        }

        static void Finish()
        {
            _op?.Dispose();
            _op = null;
            _map.Enable();
            BindingsVersion++;
        }

        static void SwapDuplicate(RebindEntry changed, string oldPath)
        {
            foreach (var other in Rebindable)
                if (other != changed && other.Path == changed.Path)
                    other.action.ApplyBindingOverride(other.bindingIndex, oldPath);
        }

        /// <summary>Binds a key directly (used by tests; the menu goes through <see cref="StartRebind"/>).</summary>
        public static void Bind(RebindEntry entry, string path)
        {
            string before = entry.Path;
            entry.action.ApplyBindingOverride(entry.bindingIndex, path);
            SwapDuplicate(entry, before);
            BindingsVersion++;
            Save();
        }

        public static void ResetBindings()
        {
            if (_map == null) Build();
            _map.RemoveAllBindingOverrides();
            BindingsVersion++;
            Save();
        }

        static void Save()
        {
            PlayerPrefs.SetString(PrefsKey, _map.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public static bool AnyKeyThisFrame()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame)
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                   || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        }

        public static void SetCursorFree(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }
    }
}
