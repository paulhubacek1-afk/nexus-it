using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    public enum SfxId { Click, Confirm, Error, Cash, LevelUp, Beep, Clunk, Screw, Door, Whoosh, Boot, Step, Notify, Keys }

    /// <summary>
    /// Synthesized placeholder audio (no asset files) plus the static gain layer
    /// (Music/SFX volume) the settings sliders bind to. Mixer authoring is a later, in-editor upgrade.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx Instance { get; private set; }

        public static float SfxVolume { get; private set; } = 0.8f;
        public static float AmbienceVolume { get; private set; } = 0.6f;

        const int Rate = 44100;
        readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        AudioSource _ui;
        AudioSource _ambience;
        AudioSource _hum;
        float _ambienceBase = 0.22f;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SfxVolume = PlayerPrefs.GetFloat("nx_sfx", 0.8f);
            AmbienceVolume = PlayerPrefs.GetFloat("nx_amb", 0.6f);

            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
            _ui.ignoreListenerPause = true;

            _clips[SfxId.Click] = Noise("click", 0.02f, 0.5f);
            _clips[SfxId.Confirm] = Sweep("confirm", 880, 1320, 0.09f);
            _clips[SfxId.Error] = Square("error", new[] { 180f, 140f }, 0.12f, 0.25f);
            _clips[SfxId.Cash] = Notes("cash", new[] { 1046f, 1318f, 1568f, 2093f }, 0.06f, 0.35f);
            _clips[SfxId.LevelUp] = Notes("levelup", new[] { 523f, 659f, 784f, 1046f }, 0.12f, 0.45f);
            _clips[SfxId.Beep] = Square("beep", new[] { 1000f }, 0.35f, 0.18f);
            _clips[SfxId.Clunk] = Thump("clunk", 90f, 0.18f);
            _clips[SfxId.Screw] = Ratchet("screw");
            _clips[SfxId.Door] = Thump("door", 55f, 0.6f);
            _clips[SfxId.Whoosh] = Noise("whoosh", 0.25f, 0.3f, lowpass: true);
            _clips[SfxId.Boot] = Sweep("boot", 220, 440, 0.4f);
            _clips[SfxId.Step] = Step("step");
            _clips[SfxId.Notify] = Notes("notify", new[] { 1318f, 1760f }, 0.07f, 0.25f);
            _clips[SfxId.Keys] = Keys("keys");
        }

        void Start()
        {
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.clip = RoomTone();
            _ambience.loop = true;
            _ambience.spatialBlend = 0f;
            _ambience.Play();
            ApplyVolumes();
        }

        public void AttachHum(AudioSource source)
        {
            _hum = source;
            _hum.clip = Hum();
            _hum.loop = true;
            _hum.spatialBlend = 1f;
            _hum.minDistance = 1f;
            _hum.maxDistance = 9f;
            _hum.Play();
            ApplyVolumes();
        }

        public static void SetVolumes(float sfx, float ambience)
        {
            SfxVolume = Mathf.Clamp01(sfx);
            AmbienceVolume = Mathf.Clamp01(ambience);
            PlayerPrefs.SetFloat("nx_sfx", SfxVolume);
            PlayerPrefs.SetFloat("nx_amb", AmbienceVolume);
            if (Instance != null) Instance.ApplyVolumes();
        }

        void ApplyVolumes()
        {
            if (_ambience != null) _ambience.volume = _ambienceBase * AmbienceVolume;
            if (_hum != null) _hum.volume = 0.12f * AmbienceVolume;
        }

        public static void Play(SfxId id, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (Instance == null || !Instance._clips.TryGetValue(id, out var clip)) return;
            Instance._ui.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            Instance._ui.PlayOneShot(clip, volume * SfxVolume);
        }

        public static void PlayAt(SfxId id, Vector3 pos, float volume = 1f)
        {
            if (Instance == null || !Instance._clips.TryGetValue(id, out var clip)) return;
            var go = new GameObject("sfx_" + id);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.minDistance = 1f;
            src.maxDistance = 12f;
            src.pitch = 1f + Random.Range(-0.06f, 0.06f);
            src.volume = volume * SfxVolume;
            src.Play();
            Destroy(go, clip.length + 0.1f);
        }

        // ------------------------------------------------------------------ synthesis

        static AudioClip Make(string name, float[] data)
        {
            Envelope(data);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Envelope(float[] d)
        {
            int fade = Mathf.Min(d.Length / 2, Rate / 200); // 5 ms
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] *= k;
                d[d.Length - 1 - i] *= k;
            }
        }

        static AudioClip Sweep(string name, float f0, float f1, float dur)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2 * Mathf.PI * Mathf.Lerp(f0, f1, t) / Rate;
                d[i] = Mathf.Sin((float)phase) * Mathf.Exp(-4f * t) * 0.6f;
            }
            return Make(name, d);
        }

        static AudioClip Notes(string name, float[] freqs, float noteDur, float amp)
        {
            int per = (int)(Rate * noteDur);
            int n = per * freqs.Length + per * 2;
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                int start = k * per;
                int len = per * 3;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Exp(-t * 9f);
                    float s = Mathf.Sin(2 * Mathf.PI * freqs[k] * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * freqs[k] * t);
                    d[start + i] += s * env * amp;
                }
            }
            return Make(name, d);
        }

        static AudioClip Square(string name, float[] freqs, float dur, float amp)
        {
            int per = (int)(Rate * dur);
            int gap = Rate / 20;
            var d = new float[(per + gap) * freqs.Length];
            for (int k = 0; k < freqs.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)Rate;
                    d[k * (per + gap) + i] = (Mathf.Sin(2 * Mathf.PI * freqs[k] * t) > 0 ? 1f : -1f) * amp;
                }
            return Make(name, d);
        }

        static AudioClip Noise(string name, float dur, float amp, bool lowpass = false)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * (lowpass ? 0.05f : 0.6f);
                float t = i / (float)n;
                float env = lowpass ? Mathf.Sin(t * Mathf.PI) : Mathf.Exp(-6f * t);
                d[i] = lp * env * amp * (lowpass ? 3f : 1f);
            }
            return Make(name, d);
        }

        static AudioClip Thump(string name, float freq, float dur)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 18f / dur);
                d[i] = (Mathf.Sin(2 * Mathf.PI * freq * t * (1f - t)) * 0.8f + (float)(rng.NextDouble() - 0.5) * 0.25f) * env * 0.7f;
            }
            return Make(name, d);
        }

        static AudioClip Ratchet(string name)
        {
            int n = (int)(Rate * 0.35f);
            var d = new float[n];
            var rng = new System.Random(3);
            int tick = Rate / 22;
            for (int i = 0; i < n; i++)
            {
                int local = i % tick;
                float env = Mathf.Exp(-local / (Rate * 0.004f));
                d[i] = (float)(rng.NextDouble() * 2 - 1) * env * 0.4f;
            }
            return Make(name, d);
        }

        static AudioClip Step(string name)
        {
            int n = (int)(Rate * 0.16f);
            var d = new float[n];
            var rng = new System.Random(19);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.08f;
                d[i] = (lp * 2.2f + Mathf.Sin(2 * Mathf.PI * 70 * t) * 0.5f) * Mathf.Exp(-t * 38f) * 0.5f;
            }
            return Make(name, d);
        }

        static AudioClip Keys(string name)
        {
            int n = (int)(Rate * 0.5f);
            var d = new float[n];
            var rng = new System.Random(23);
            int[] hits = { 0, 3300, 6100, 10400, 12900, 17600 };
            foreach (int h in hits)
                for (int i = 0; i < 900 && h + i < n; i++)
                {
                    float t = i / (float)Rate;
                    d[h + i] += (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 700f) * 0.45f + Mathf.Sin(2 * Mathf.PI * 2400 * t) * Mathf.Exp(-t * 400f) * 0.15f;
                }
            return Make(name, d);
        }

        static AudioClip RoomTone()
        {
            int n = Rate * 6;
            var d = new float[n];
            var rng = new System.Random(11);
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                brown = Mathf.Clamp(brown + (float)(rng.NextDouble() * 2 - 1) * 0.02f, -1f, 1f);
                float swell = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * i / n);
                d[i] = brown * 0.5f * (0.7f + 0.3f * swell);
            }
            // seamless loop: crossfade the tail into the head
            int x = Rate / 2;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                d[i] = d[i] * k + d[n - x + i] * (1f - k);
            }
            var clip = AudioClip.Create("roomtone", n - x, 1, Rate, false);
            var trimmed = new float[n - x];
            System.Array.Copy(d, trimmed, n - x);
            clip.SetData(trimmed, 0);
            return clip;
        }

        static AudioClip Hum()
        {
            int n = Rate; // 1 s loop, 50 Hz is periodic in 1 s
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2 * Mathf.PI * 50 * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 100 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 150 * t) * 0.1f) * 0.5f;
            }
            var clip = AudioClip.Create("hum", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
