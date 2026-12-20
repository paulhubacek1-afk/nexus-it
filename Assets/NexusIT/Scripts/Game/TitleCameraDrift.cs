using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Slow idle sway of the title camera over the live garage (~5°/s), on unscaled time.</summary>
    public class TitleCameraDrift : MonoBehaviour
    {
        public Transform lookTarget;
        public float yawRange = 14f;
        public float period = 18f;

        Vector3 _pivot;
        Vector3 _offset;

        void Start()
        {
            _pivot = lookTarget != null ? lookTarget.position : transform.position + transform.forward * 4f;
            _offset = transform.position - _pivot;
        }

        void LateUpdate()
        {
            float yaw = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / period) * yawRange;
            transform.position = _pivot + Quaternion.Euler(0f, yaw, 0f) * _offset;
            transform.rotation = Quaternion.LookRotation(_pivot - transform.position, Vector3.up);
        }
    }
}
