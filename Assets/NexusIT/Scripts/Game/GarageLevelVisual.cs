using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Makes the company's growth visible: an object is only active for a range of garage levels,
    /// and can swap its renderers' material per level (e.g. grimy walls -> freshly painted).
    /// </summary>
    public class GarageLevelVisual : MonoBehaviour
    {
        public int minLevel = 1;
        public int maxLevel = 99;
        [Tooltip("Optional: material per level (index 0 = level 1).")]
        public Material[] materialPerLevel;
        public Renderer[] renderers;

        public void Apply(int level)
        {
            bool active = level >= minLevel && level <= maxLevel;
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (materialPerLevel == null || materialPerLevel.Length == 0 || renderers == null) return;
            var m = materialPerLevel[Mathf.Clamp(level - 1, 0, materialPerLevel.Length - 1)];
            foreach (var r in renderers) if (r != null) r.sharedMaterial = m;
        }
    }
}
