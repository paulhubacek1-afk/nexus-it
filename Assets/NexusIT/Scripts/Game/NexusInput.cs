using UnityEngine;
using UnityEngine.InputSystem;

namespace NexusIT.Game
{
    /// <summary>All player input, defined in code with the Input System (keyboard/mouse + gamepad).</summary>
    public static class NexusInput
    {
        static InputActionMap _map;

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
