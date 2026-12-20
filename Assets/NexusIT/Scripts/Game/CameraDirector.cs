using Unity.Cinemachine;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Switches between the title orbit camera and the first-person camera by shell state (Cinemachine blends).</summary>
    public class CameraDirector : MonoBehaviour
    {
        public CinemachineCamera titleCamera;
        public CinemachineCamera playerCamera;

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.ShellChanged += Apply;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.ShellChanged -= Apply;
        }

        void Apply(ShellState s)
        {
            bool title = s == ShellState.Title;
            if (titleCamera != null) titleCamera.Priority.Value = title ? 20 : 0;
            if (playerCamera != null) playerCamera.Priority.Value = title ? 0 : 10;
        }
    }
}
