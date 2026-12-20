using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The garage's old bulb: mostly steady, sometimes it stutters (with a buzz from its AudioSource).</summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        public float baseIntensity = 2.2f;
        public Renderer bulbRenderer;
        public Material bulbOn;
        public Material bulbOff;

        Light _light;
        float _nextFlicker;
        float _flickerUntil;

        void Awake()
        {
            _light = GetComponent<Light>();
            _nextFlicker = Time.time + Random.Range(4f, 10f);
        }

        void Start()
        {
            var src = GetComponent<AudioSource>();
            if (src != null && Sfx.Instance != null) Sfx.Instance.AttachHum(src);
        }

        void Update()
        {
            float t = Time.time;
            if (t >= _nextFlicker)
            {
                _flickerUntil = t + Random.Range(0.15f, 0.6f);
                _nextFlicker = t + Random.Range(5f, 14f);
            }
            bool off = t < _flickerUntil && Mathf.PerlinNoise(t * 25f, 0.3f) > 0.55f;
            float wobble = 1f + (Mathf.PerlinNoise(t * 1.3f, 7.1f) - 0.5f) * 0.08f;
            _light.intensity = off ? baseIntensity * 0.08f : baseIntensity * wobble;
            if (bulbRenderer != null && bulbOn != null && bulbOff != null) bulbRenderer.sharedMaterial = off ? bulbOff : bulbOn;
        }
    }
}
