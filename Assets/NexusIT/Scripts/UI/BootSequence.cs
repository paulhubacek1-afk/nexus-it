using System;
using System.Collections;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace NexusIT.Game
{
    /// <summary>
    /// Start of the game: the studio logo video (Designix Development), then the NEXUS IT boot intro
    /// (console boot lines, scan line, logo decoding out of noise, light streak, tagline), then the title menu.
    /// Any key or click skips the current part. Runs once per launch.
    /// </summary>
    public class BootSequence : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static event Action Finished;

        [SerializeField] VideoClip studioClip;

        Canvas _canvas;
        CanvasGroup _group;
        RawImage _video;
        RenderTexture _rt;
        RectTransform _introRoot;
        TextMeshProUGUI _console, _logo, _tagline, _skip;
        Image _scan, _streak, _flash;
        bool _skipRequested;
        float _skipArmedAt;

        public void Configure(VideoClip clip) => studioClip = clip;

        void Awake()
        {
            Running = true;
            Build();
        }

        void OnDestroy()
        {
            Running = false;
            if (_rt != null) _rt.Release();
        }

        void Build()
        {
            _canvas = UiKit.CreateCanvas("Boot", 100);
            _canvas.transform.SetParent(transform, false);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            var root = _canvas.transform;

            var black = UiKit.Panel(root, "Black", Color.black, rounded: false);
            black.rectTransform.Stretch();

            var vgo = new GameObject("Video", typeof(RectTransform));
            vgo.transform.SetParent(root, false);
            _video = vgo.AddComponent<RawImage>();
            _video.rectTransform.Stretch();
            var fit = vgo.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            _video.color = new Color(1, 1, 1, 0);

            // NEXUS IT intro layer
            _introRoot = UiKit.Rect(root, "Intro").Stretch();
            var bg = UiKit.Panel(_introRoot, "Bg", Palette.Shadow * 0.55f, rounded: false);
            bg.rectTransform.Stretch();
            for (int i = 0; i < 90; i++) // static CRT scan lines
            {
                var l = UiKit.Panel(_introRoot, "Line", new Color(1, 1, 1, 0.018f), rounded: false);
                l.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -i * 12), new Vector2(0, 2));
            }
            _console = UiKit.Label(_introRoot, "Console", "", 22, Palette.Accent * 0.85f, TextAlignmentOptions.TopLeft);
            _console.rectTransform.Anchor(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(80, -70), new Vector2(900, 320));
            _console.lineSpacing = 12f;

            _streak = UiKit.Panel(_introRoot, "Streak", Palette.Accent, rounded: false);
            _streak.rectTransform.Anchor(new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 4));
            _streak.rectTransform.localScale = new Vector3(0f, 1f, 1f);

            _logo = UiKit.Label(_introRoot, "Logo", "NEXUS IT", 170, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            _logo.rectTransform.Anchor(new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 210));
            _logo.characterSpacing = 20f;
            _logo.textWrappingMode = TextWrappingModes.NoWrap;

            _tagline = UiKit.Label(_introRoot, "Tagline", "", 28, Palette.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            _tagline.rectTransform.Anchor(new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(1400, 44));
            _tagline.characterSpacing = 16f;

            _scan = UiKit.Panel(_introRoot, "Scan", new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f), rounded: false);
            _scan.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 6));

            _flash = UiKit.Panel(_introRoot, "Flash", new Color(1, 1, 1, 0), rounded: false);
            _flash.rectTransform.Stretch();
            _flash.raycastTarget = false;
            _introRoot.gameObject.SetActive(false);

            _skip = UiKit.Label(root, "Skip", "Beliebige Taste: überspringen", 16, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.BottomRight);
            _skip.rectTransform.Anchor(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 22), new Vector2(500, 30));
        }

        IEnumerator Start()
        {
            yield return null; // let GameRoot enter the title state first
            if (!StillTitle()) { End(); yield break; }

            yield return StudioSplash();
            if (!StillTitle()) { End(); yield break; }
            yield return NexusIntro();
            yield return Ease.Tween(0.7f, k => _group.alpha = 1f - k, Ease.OutCubic);
            End();
        }

        static bool StillTitle() => GameRoot.Instance == null || GameRoot.Instance.Shell == ShellState.Title;

        void End()
        {
            Running = false;
            Finished?.Invoke();
            Destroy(gameObject);
        }

        void Update()
        {
            if (Time.unscaledTime >= _skipArmedAt && NexusInput.AnyKeyThisFrame()) _skipRequested = true;
        }

        bool TakeSkip()
        {
            if (!_skipRequested) return false;
            _skipRequested = false;
            return true;
        }

        void ArmSkip()
        {
            _skipRequested = false;
            _skipArmedAt = Time.unscaledTime + 0.35f;
        }

        // ------------------------------------------------------------------ 1: studio logo video

        IEnumerator StudioSplash()
        {
            if (studioClip == null) yield break;
            ArmSkip();
            var vp = gameObject.AddComponent<VideoPlayer>();
            var audio = gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.volume = Sfx.SfxVolume;
            _rt = new RenderTexture((int)studioClip.width, (int)studioClip.height, 0) { name = "StudioIntro" };
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.clip = studioClip;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = _rt;
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.SetTargetAudioSource(0, audio);
            bool failed = false;
            vp.errorReceived += (_, msg) => { failed = true; Debug.LogWarning("[NEXUS IT] Intro-Video: " + msg); };
            _video.texture = _rt;

            vp.Prepare();
            float wait = 0f;
            while (!vp.isPrepared && !failed && wait < 4f && !TakeSkip()) { wait += Time.unscaledDeltaTime; yield return null; }
            if (!vp.isPrepared || failed) { Destroy(vp); yield break; }

            vp.Play();
            _video.color = Color.white;
            float length = (float)studioClip.length;
            float t = 0f;
            // Frame count is the reliable end signal; the timer is a fallback for decoders that stall.
            while (!failed && t < length + 1f && !TakeSkip())
            {
                t += Time.unscaledDeltaTime;
                if (vp.frame > 0 && (ulong)vp.frame >= vp.frameCount - 1) break;
                yield return null;
            }
            yield return Ease.Tween(0.3f, k => _video.color = new Color(1, 1, 1, 1f - k), Ease.OutCubic);
            vp.Stop();
            Destroy(vp);
            Destroy(audio);
            _video.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ 2: NEXUS IT boot intro

        IEnumerator NexusIntro()
        {
            ArmSkip();
            _introRoot.gameObject.SetActive(true);
            var glitch = GlitchText.Attach(_logo);
            glitch.Hide();
            var intro = StartCoroutine(IntroTimeline(glitch));
            bool done = false;
            var waiter = StartCoroutine(Wait(intro, () => done = true));
            while (!done)
            {
                if (TakeSkip())
                {
                    StopCoroutine(waiter);
                    StopCoroutine(intro);
                    ShowFinal();
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield break;
                }
                yield return null;
            }
        }

        IEnumerator Wait(Coroutine c, Action then)
        {
            yield return c;
            then();
        }

        void ShowFinal()
        {
            _console.text = "";
            _logo.text = "NEXUS IT";
            foreach (var t in _logo.GetComponentsInChildren<TextMeshProUGUI>()) if (t != _logo) t.alpha = 0f;
            _tagline.text = "BUILD YOUR OWN TECHNOLOGY EMPIRE";
            _tagline.maxVisibleCharacters = 99999;
            _scan.gameObject.SetActive(false);
            _streak.rectTransform.localScale = new Vector3(0f, 1f, 1f);
            _flash.color = new Color(1, 1, 1, 0);
        }

        IEnumerator IntroTimeline(GlitchText glitch)
        {
            Sfx.Play(SfxId.Boot, 0.8f, 0f);
            // scan line sweeps once over the screen
            StartCoroutine(Ease.Tween(0.9f, k => _scan.rectTransform.anchoredPosition = new Vector2(0, -k * 1100f), Ease.OutCubic));

            string[] lines =
            {
                "NEXUS OS 0.1  ·  BIOS 1998-2026",
                "Speichertest ........ 640 KB OK",
                "Werkzeug ............ verbunden",
                "Garage .............. bereit",
                "> starte NEXUS IT_",
            };
            string shown = "";
            foreach (var line in lines)
            {
                shown += line + "\n";
                _console.text = shown;
                Sfx.Play(SfxId.Beep, 0.12f, 0.1f);
                yield return new WaitForSecondsRealtime(0.17f);
            }
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Ease.Tween(0.25f, k => _console.alpha = 1f - k * 0.75f, Ease.OutCubic);

            // logo decodes out of noise, then a light streak and a flash
            yield return glitch.Decode(1.1f, n => { if (n > 0) Sfx.Play(SfxId.Click, 0.25f, 0.2f); });
            Sfx.Play(SfxId.Whoosh, 0.9f, 0f);
            StartCoroutine(Ease.Tween(0.18f, k => _flash.color = new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f * (1f - k)), Ease.OutCubic));
            StartCoroutine(Ease.Tween(0.6f, k =>
            {
                _streak.rectTransform.localScale = new Vector3(k, 1f, 1f);
                _streak.color = new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 1f - k);
            }, Ease.OutCubic));
            StartCoroutine(Ease.Tween(0.45f, k => _logo.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(1.12f, 1f, k), Ease.OutBack));

            yield return new WaitForSecondsRealtime(0.25f);
            yield return Typewriter.Type(_tagline, "BUILD YOUR OWN TECHNOLOGY EMPIRE", 38f, () => Sfx.Play(SfxId.Click, 0.08f, 0.2f));
            yield return new WaitForSecondsRealtime(0.35f);
            yield return glitch.Burst(0.2f);
            yield return new WaitForSecondsRealtime(0.6f);
        }
    }
}
