using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>When the breaker trips, the annex lights stutter and drop to a dim level while a red warning light pulses.</summary>
    public class AnnexPower : MonoBehaviour
    {
        public Light[] mainLights;
        public Light warningLight;
        public Renderer[] panels;

        float[] _base;
        bool _tripped;
        float _since;

        void Awake()
        {
            _base = new float[mainLights.Length];
            for (int i = 0; i < mainLights.Length; i++) _base[i] = mainLights[i].intensity;
            if (warningLight != null) warningLight.intensity = 0f;
        }

        void Update()
        {
            var sim = GameRoot.Instance?.Sim;
            bool tripped = sim != null && sim.State.facility.breakerTripped;
            if (tripped != _tripped) { _tripped = tripped; _since = 0f; }
            _since += Time.deltaTime;

            float level;
            if (_tripped)
                level = _since < 0.7f ? (Mathf.PerlinNoise(_since * 30f, 0.3f) > 0.5f ? 1f : 0.1f) : 0.22f;
            else
                level = _since < 0.5f ? Mathf.Lerp(0.22f, 1f, (Mathf.PerlinNoise(_since * 25f, 0.7f) > 0.4f ? 1f : 0.4f) * (_since / 0.5f)) : 1f;
            for (int i = 0; i < mainLights.Length; i++) if (mainLights[i] != null) mainLights[i].intensity = _base[i] * level;

            if (warningLight != null)
                warningLight.intensity = _tripped ? 1.6f * (0.55f + 0.45f * Mathf.Sin(Time.time * 6f)) : Mathf.MoveTowards(warningLight.intensity, 0f, Time.deltaTime * 4f);
        }
    }
}
