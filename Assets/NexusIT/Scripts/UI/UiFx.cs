using System.Collections;
using System.Text;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>Hover/press feel for every uGUI button: eases its scale, brightens an accent bar, ticks on hover.</summary>
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        Button _button;
        Image _bar;
        float _target = 1f, _scale = 1f;
        bool _hover;

        void Awake()
        {
            _button = GetComponent<Button>();
            _bar = UiKit.Panel(transform, "HoverBar", Palette.Accent, rounded: false);
            _bar.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(-24, 2));
            _bar.raycastTarget = false;
            _bar.rectTransform.localScale = new Vector3(0f, 1f, 1f);
        }

        void OnDisable()
        {
            _hover = false;
            _target = _scale = 1f;
            transform.localScale = Vector3.one;
            if (_bar != null) _bar.rectTransform.localScale = new Vector3(0f, 1f, 1f);
        }

        bool Live => _button == null || _button.interactable;

        public void OnPointerEnter(PointerEventData e)
        {
            if (!Live) return;
            _hover = true;
            _target = 1.035f;
            Sfx.Play(SfxId.Click, 0.18f, 0.12f);
        }

        public void OnPointerExit(PointerEventData e) { _hover = false; _target = 1f; }
        public void OnPointerDown(PointerEventData e) { if (Live) _target = 0.97f; }
        public void OnPointerUp(PointerEventData e) { _target = _hover ? 1.035f : 1f; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _scale = Mathf.Lerp(_scale, _target, 1f - Mathf.Exp(-18f * dt));
            transform.localScale = new Vector3(_scale, _scale, 1f);
            if (_bar != null)
            {
                var s = _bar.rectTransform.localScale;
                s.x = Mathf.Lerp(s.x, _hover && Live ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
                _bar.rectTransform.localScale = s;
            }
        }
    }

    /// <summary>
    /// Digital glitch for a TMP label: two colored ghost copies jitter around it and random characters flash in.
    /// Decode() reveals the text left to right out of noise.
    /// </summary>
    public class GlitchText : MonoBehaviour
    {
        const string Noise = "01#$%&@<>/\\|=+*NEXUSIT";

        TextMeshProUGUI _main, _ghostA, _ghostB;
        string _text;
        bool _busy;

        public static GlitchText Attach(TextMeshProUGUI label)
        {
            var g = label.gameObject.AddComponent<GlitchText>();
            g._main = label;
            g._text = label.text;
            g._ghostA = g.Ghost("GhostA", Palette.Warning);
            g._ghostB = g.Ghost("GhostB", Palette.Accent);
            return g;
        }

        TextMeshProUGUI Ghost(string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_main.transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.Stretch();
            t.font = _main.font;
            t.fontSize = _main.fontSize;
            t.fontStyle = _main.fontStyle;
            t.characterSpacing = _main.characterSpacing;
            t.alignment = _main.alignment;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(c.r, c.g, c.b, 0f);
            t.raycastTarget = false;
            t.text = _main.text;
            go.transform.SetAsFirstSibling();
            return t;
        }

        void SetAll(string s)
        {
            _main.text = s;
            _ghostA.text = s;
            _ghostB.text = s;
        }

        void Ghosts(float alpha, float spread)
        {
            _ghostA.alpha = alpha;
            _ghostB.alpha = alpha;
            _ghostA.rectTransform.anchoredPosition = new Vector2(Random.Range(-spread, spread), Random.Range(-spread, spread) * 0.3f);
            _ghostB.rectTransform.anchoredPosition = new Vector2(Random.Range(-spread, spread), Random.Range(-spread, spread) * 0.3f);
        }

        /// <summary>Reveals the text from noise over the given time (unscaled), with chromatic jitter.</summary>
        public IEnumerator Decode(float seconds, System.Action<int> onChar = null)
        {
            _busy = true;
            var sb = new StringBuilder();
            int lastShown = -1;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                int shown = Mathf.Clamp(Mathf.FloorToInt(t / seconds * _text.Length), 0, _text.Length);
                if (shown != lastShown) { lastShown = shown; onChar?.Invoke(shown); }
                sb.Clear();
                for (int i = 0; i < _text.Length; i++)
                {
                    if (i < shown || _text[i] == ' ') sb.Append(_text[i]);
                    else if (i < shown + 3) sb.Append(Noise[Random.Range(0, Noise.Length)]);
                    else sb.Append(' ');
                }
                SetAll(sb.ToString());
                Ghosts(0.55f * (1f - t / seconds), 14f);
                yield return null;
            }
            SetAll(_text);
            Ghosts(0f, 0f);
            _busy = false;
        }

        /// <summary>A short burst of glitch on the finished text.</summary>
        public IEnumerator Burst(float seconds = 0.22f)
        {
            if (_busy) yield break;
            _busy = true;
            float t = 0f;
            var chars = _text.ToCharArray();
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                var copy = (char[])chars.Clone();
                int swaps = Random.Range(0, 3);
                for (int i = 0; i < swaps; i++)
                {
                    int k = Random.Range(0, copy.Length);
                    if (copy[k] != ' ') copy[k] = Noise[Random.Range(0, Noise.Length)];
                }
                SetAll(new string(copy));
                Ghosts(0.6f, 18f);
                _main.rectTransform.anchoredPosition = new Vector2(Random.Range(-6f, 6f), 0f);
                yield return null;
            }
            SetAll(_text);
            Ghosts(0f, 0f);
            _main.rectTransform.anchoredPosition = Vector2.zero;
            _busy = false;
        }

        public void Hide() => SetAll("");
    }

    public static class Typewriter
    {
        /// <summary>Types a label's text character by character (unscaled time).</summary>
        public static IEnumerator Type(TextMeshProUGUI label, string text, float charsPerSecond, System.Action onChar = null)
        {
            label.text = text;
            label.maxVisibleCharacters = 0;
            float t = 0f;
            int last = 0;
            int total = text.Length;
            while (label != null && last < total)
            {
                t += Time.unscaledDeltaTime;
                int n = Mathf.Min(total, Mathf.FloorToInt(t * charsPerSecond));
                if (n != last) { last = n; label.maxVisibleCharacters = n; onChar?.Invoke(); }
                yield return null;
            }
            if (label != null) label.maxVisibleCharacters = 99999;
        }
    }
}
