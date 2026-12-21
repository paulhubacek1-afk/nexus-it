using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Aims from the camera, finds the Interactable under the crosshair, and fires its options on E / F / R
    /// (with press-and-hold for long actions). The HUD reads <see cref="Current"/> to draw the prompt.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Transform aim;
        [SerializeField] float reach = 2.6f;
        [SerializeField] LayerMask mask = ~0;

        public Interactable Current { get; private set; }
        public readonly List<InteractOption> Options = new List<InteractOption>();
        public InteractKey? HoldingKey { get; private set; }
        public float HoldProgress { get; private set; }

        readonly RaycastHit[] _hits = new RaycastHit[8];
        float _holdTime, _holdDuration;
        Interactable _holdTarget;
        string _holdLabel;

        void Update()
        {
            var root = GameRoot.Instance;
            bool active = root != null && root.Shell == ShellState.Playing && !root.UiCapturesInput && !BuildModeController.Active;
            Current = active ? FindTarget() : null;
            Options.Clear();
            if (Current != null) Current.GetOptions(Options);

            if (!active) { ResetHold(); return; }

            HandleKey(InteractKey.Primary, NexusInput.Primary);
            HandleKey(InteractKey.Secondary, NexusInput.Secondary);
            HandleKey(InteractKey.Tertiary, NexusInput.Tertiary);
        }

        Interactable FindTarget()
        {
            var ray = new Ray(aim.position, aim.forward);
            int n = Physics.RaycastNonAlloc(ray, _hits, reach, mask, QueryTriggerInteraction.Collide);
            Interactable solid = null;
            float solidDist = float.MaxValue;
            float blocker = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue; // own body / carried item
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it == null)
                {
                    // Solid, non-interactive geometry (walls, furniture) blocks anything behind it.
                    if (!h.collider.isTrigger) blocker = Mathf.Min(blocker, h.distance);
                    continue;
                }
                if (!h.collider.isTrigger && h.distance < solidDist) { solid = it; solidDist = h.distance; }
            }

            // Trigger zones (shelf spots, empty sockets) lose to a solid interactable the ray reaches,
            // except zones that belong to that solid object (an empty socket inside the open PC is more specific).
            Interactable zone = null, ownZone = null;
            float zoneDist = float.MaxValue, ownZoneDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (!h.collider.isTrigger || h.collider.transform.IsChildOf(transform)) continue;
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it == null || h.distance > blocker + 0.01f) continue;
                if (solid != null && it != solid && it.transform.IsChildOf(solid.transform) && h.distance <= solidDist)
                {
                    if (h.distance < ownZoneDist) { ownZone = it; ownZoneDist = h.distance; }
                }
                else if (h.distance < zoneDist) { zone = it; zoneDist = h.distance; }
            }
            if (ownZone != null) return ownZone;
            if (solid != null && solidDist <= blocker + 0.01f) return solid;
            return zone;
        }

        void HandleKey(InteractKey key, UnityEngine.InputSystem.InputAction action)
        {
            InteractOption? opt = null;
            foreach (var o in Options) if (o.key == key) { opt = o; break; }

            if (HoldingKey == key)
            {
                if (!action.IsPressed() || opt == null || !opt.Value.enabled ||
                    Current != _holdTarget || opt.Value.label != _holdLabel || opt.Value.holdSeconds != _holdDuration)
                {
                    ResetHold();
                    return;
                }
                _holdTime += Time.deltaTime;
                HoldProgress = Mathf.Clamp01(_holdTime / _holdDuration);
                if (_holdTime >= _holdDuration)
                {
                    ResetHold();
                    opt.Value.action?.Invoke();
                }
                return;
            }

            if (HoldingKey.HasValue || !action.WasPressedThisFrame() || opt == null) return;
            if (!opt.Value.enabled)
            {
                Sfx.Play(SfxId.Error, 0.4f);
                return;
            }
            if (opt.Value.holdSeconds > 0f)
            {
                HoldingKey = key;
                _holdTarget = Current;
                _holdLabel = opt.Value.label;
                _holdDuration = opt.Value.holdSeconds;
                _holdTime = 0f;
                HoldProgress = 0f;
                Sfx.Play(SfxId.Click, 0.5f);
            }
            else
            {
                opt.Value.action?.Invoke();
            }
        }

        void ResetHold()
        {
            HoldingKey = null;
            _holdTarget = null;
            _holdLabel = null;
            _holdDuration = 0f;
            _holdTime = 0f;
            HoldProgress = 0f;
        }
    }
}
