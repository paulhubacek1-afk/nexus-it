using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// First-person movement on a CharacterController. The camera itself is a Cinemachine camera that
    /// hard-locks to <see cref="head"/>; this script only rotates the body (yaw) and the head (pitch)
    /// and adds a subtle, speed-driven head bob that settles instead of freezing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] float walkSpeed = 3.0f;
        [SerializeField] float sprintSpeed = 4.8f;
        [SerializeField] float acceleration = 14f;
        [SerializeField] float gravity = -18f;
        [SerializeField] float eyeHeight = 1.62f;
        [Header("Look")]
        [SerializeField] float maxPitch = 85f;
        [Header("Head bob")]
        [SerializeField] float bobAmplitude = 0.035f;
        [SerializeField] float bobFrequency = 1.9f;
        [SerializeField] float breatheAmplitude = 0.006f;

        public static float MouseSensitivity { get; private set; } = 0.09f;

        CharacterController _cc;
        Vector3 _velocity;
        float _pitch;
        float _bobPhase;
        float _bobBlend;

        public Transform Head => head;
        public Vector3 Velocity => _cc != null ? _cc.velocity : Vector3.zero;

        public static void SetSensitivity(float s)
        {
            MouseSensitivity = Mathf.Clamp(s, 0.02f, 0.3f);
            PlayerPrefs.SetFloat("nx_sens", MouseSensitivity);
        }

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            MouseSensitivity = PlayerPrefs.GetFloat("nx_sens", 0.09f);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _cc.enabled = true;
            _pitch = 0f;
            _velocity = Vector3.zero;
            head.localRotation = Quaternion.identity;
        }

        /// <summary>Turns body and head to face a world point (used by scripted camera moments and play tests).</summary>
        public void LookAt(Vector3 point)
        {
            Vector3 d = point - head.position;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            float flat = new Vector2(d.x, d.z).magnitude;
            _pitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void Update()
        {
            var root = GameRoot.Instance;
            bool canControl = root != null && root.Shell == ShellState.Playing && !root.UiCapturesInput;

            // Look
            if (canControl)
            {
                Vector2 look = NexusInput.Look.ReadValue<Vector2>() * MouseSensitivity;
                transform.Rotate(0f, look.x, 0f, Space.Self);
                _pitch = Mathf.Clamp(_pitch - look.y, -maxPitch, maxPitch);
            }

            // Move
            Vector2 input = canControl ? Vector2.ClampMagnitude(NexusInput.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            bool sprint = canControl && NexusInput.Sprint.IsPressed();
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * (sprint ? sprintSpeed : walkSpeed);
            Vector3 horizontal = new Vector3(_velocity.x, 0f, _velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, wish, acceleration * Time.deltaTime);
            _velocity.x = horizontal.x;
            _velocity.z = horizontal.z;
            _velocity.y = _cc.isGrounded ? -2f : _velocity.y + gravity * Time.deltaTime;
            _cc.Move(_velocity * Time.deltaTime);

            // Head: pitch + bob (driven by normalized speed, blends out over ~0.3 s, idle breathing stays)
            float speedN = Mathf.Clamp01(horizontal.magnitude / sprintSpeed);
            _bobBlend = Mathf.MoveTowards(_bobBlend, speedN > 0.05f ? 1f : 0f, Time.deltaTime / 0.3f);
            float before = _bobPhase;
            _bobPhase += Time.deltaTime * bobFrequency * Mathf.Lerp(0.8f, 1.4f, speedN) * Mathf.PI * 2f;
            if (_bobBlend > 0.5f && Mathf.Floor(before / Mathf.PI) != Mathf.Floor(_bobPhase / Mathf.PI))
                Sfx.PlayAt(SfxId.Step, transform.position, 0.35f + 0.25f * speedN);
            float bobY = Mathf.Sin(_bobPhase) * bobAmplitude * _bobBlend * Mathf.Max(0.5f, speedN);
            float roll = Mathf.Sin(_bobPhase * 0.5f) * 0.8f * _bobBlend;
            float breathe = Mathf.Sin(Time.time * Mathf.PI * 2f / 3.2f) * breatheAmplitude;

            head.localPosition = new Vector3(0f, eyeHeight + bobY + breathe, 0f);
            head.localRotation = Quaternion.Euler(_pitch, 0f, roll);
        }
    }
}
