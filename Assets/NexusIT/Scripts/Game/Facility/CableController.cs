using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// The cable in the player's hand: one end is plugged into a port, the other follows the hand until it is
    /// plugged into a second port (that is when the command runs). R drops it.
    /// </summary>
    public class CableController : MonoBehaviour
    {
        public static CableController Instance { get; private set; }

        [SerializeField] Transform hand;
        [SerializeField] PlayerInteractor interactor;

        public bool HasPending { get; private set; }
        public int PendingDevice { get; private set; }
        public int PendingPort { get; private set; }

        PortView _start;
        LineRenderer _line;

        public void Configure(Transform holdPoint, PlayerInteractor playerInteractor)
        {
            hand = holdPoint;
            interactor = playerInteractor;
        }

        void Awake() => Instance = this;

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimReplaced += Cancel;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimReplaced -= Cancel;
        }

        public void Begin(int device, int port, PortView start)
        {
            HasPending = true;
            PendingDevice = device;
            PendingPort = port;
            _start = start;
            if (_line == null)
            {
                _line = FacilityController.CableLine("Cable in hand", start.CablePoint, hand.position,
                    Mats.Get(FacilityController.CableColor, FacilityController.CableColor * 0.4f, 0.4f), transform);
            }
            _line.gameObject.SetActive(true);
            Sfx.PlayAt(SfxId.Click, start.transform.position, 0.8f);
        }

        public void Finish(int device, int port, Vector3? at = null)
        {
            if (!HasPending) return;
            var from = _start != null ? _start.CablePoint : (Vector3?)null;
            var r = GameRoot.Instance.Execute(Command.ConnectCable(PendingDevice, PendingPort, device, port));
            if (r.ok)
            {
                Sfx.Play(SfxId.Confirm, 0.7f);
                var spark = new Color(1f, 0.75f, 0.3f);
                if (at.HasValue) Fx.Sparks(at.Value, spark);
                if (from.HasValue) Fx.Sparks(from.Value, spark, 8, 0.8f);
                Cancel();
            }
        }

        public void Cancel()
        {
            HasPending = false;
            _start = null;
            if (_line != null) _line.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!HasPending) return;
            var root = GameRoot.Instance;
            if (root == null || root.Sim == null || _start == null || !_start.gameObject.activeInHierarchy) { Cancel(); return; }
            if (root.Shell == ShellState.Playing && !root.UiCapturesInput && NexusInput.Tertiary.WasPressedThisFrame() && !HasOption(InteractKey.Tertiary))
            {
                Sfx.Play(SfxId.Click, 0.5f);
                Cancel();
                return;
            }
            FacilityController.SetCurve(_line, _start.CablePoint, hand.position);
        }

        bool HasOption(InteractKey key)
        {
            if (interactor == null) return false;
            foreach (var o in interactor.Options) if (o.key == key) return true;
            return false;
        }
    }
}
