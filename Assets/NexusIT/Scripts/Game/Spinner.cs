using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Spins a transform around a local axis (fan blades, drone rotors). Speed can be eased by other scripts.</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float degreesPerSecond = 360f;
        public bool needsPower = true;   // stops when the annex breaker is out

        float _speed;

        void Update()
        {
            float target = degreesPerSecond;
            if (needsPower)
            {
                var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
                if (sim != null && sim.State.facility.breakerTripped) target = 0f;
            }
            _speed = Mathf.MoveTowards(_speed, target, Time.deltaTime * Mathf.Max(200f, degreesPerSecond * 0.8f));
            transform.Rotate(axis, _speed * Time.deltaTime, Space.Self);
        }
    }
}
