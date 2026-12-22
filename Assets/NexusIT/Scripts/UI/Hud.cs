using System.Collections;
using System.Collections.Generic;
using System.Text;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>
    /// In-game HUD: money, clock, rent pressure, level/XP, reputation, the goal line, the interaction prompt,
    /// toasts and milestone moments. Everything is driven by the simulation; nothing here changes game state.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;

        public static Hud Instance { get; private set; }

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _cardL, _cardR, _goalBox;
        Vector2 _cardLPos, _cardRPos, _goalPos;
        TextMeshProUGUI _dayCard, _dayCardSub;
        int _lastDay = -1;
        bool _wasPlaying;
        TextMeshProUGUI _online;
        RectTransform _tipBox;
        TextMeshProUGUI _tipTitle, _tipText, _help, _fps;
        Image _tipProgress;
        TextMeshProUGUI _tipMarker;
        Camera _tipCamera;
        float _firstPayoutExpiry;
        long _firstPayout;
        int _tipStep = -1, _helpVersion = -1;
        float _fpsTimer, _fpsFrames;
        TextMeshProUGUI _company, _money, _clock, _rent, _level, _rep, _goal, _prompt, _promptTitle, _promptSub, _carry;
        Image _xpFill, _crosshair, _holdRing, _flash;
        RectTransform _toastRoot, _banner, _floatRoot;
        TextMeshProUGUI _bannerText, _bannerSub;
        float _xpShown;
        long _moneyShown;
        Coroutine _moneyTween;
        readonly StringBuilder _sb = new StringBuilder();

        public void Configure(PlayerInteractor i) => interactor = i;

        public static string FormatDuration(long gameMinutes)
        {
            if (gameMinutes <= 0) return "abgelaufen";
            long h = gameMinutes / 60, m = gameMinutes % 60;
            if (h >= 24) return $"{h / 24} T {h % 24} Std";
            return h > 0 ? $"{h} Std {m:00} Min" : $"{m} Min";
        }

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnEnable()
        {
            if (GameRoot.Instance == null) return;
            GameRoot.Instance.SimEvent += OnSimEvent;
            GameRoot.Instance.Feedback += Toast;
            GameRoot.Instance.ShellChanged += OnShell;
            GameRoot.Instance.SimReplaced += OnSimReplaced;
        }

        void OnDisable()
        {
            if (GameRoot.Instance == null) return;
            GameRoot.Instance.SimEvent -= OnSimEvent;
            GameRoot.Instance.Feedback -= Toast;
            GameRoot.Instance.ShellChanged -= OnShell;
            GameRoot.Instance.SimReplaced -= OnSimReplaced;
        }

        void Build()
        {
            _canvas = UiKit.CreateCanvas("HUD", 10);
            _canvas.transform.SetParent(transform, false);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            var root = _canvas.transform;

            // Top-left: company card
            var card = UiKit.Panel(root, "CompanyCard", Palette.PanelBg);
            card.rectTransform.Anchor(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(430, 176));
            _cardL = card.rectTransform; _cardLPos = _cardL.anchoredPosition;
            // NEXUS CONNECT roster under the card (only online)
            _online = UiKit.Label(card.transform, "Online", "", 17, Palette.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _online.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(4, -8), new Vector2(0, 26));
            _online.outlineWidth = 0.2f;
            _online.outlineColor = Palette.Shadow;
            UiKit.Border(card, Palette.PanelLine);
            _company = UiKit.Label(card.transform, "Company", "", 20, Palette.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold | FontStyles.UpperCase);
            _company.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -14), new Vector2(-44, 28));
            _money = UiKit.Label(card.transform, "Money", "", 46, Palette.Money, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _money.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -40), new Vector2(-44, 56));
            _money.outlineWidth = 0.15f;
            _money.outlineColor = Palette.Shadow;
            _clock = UiKit.Label(card.transform, "Clock", "", 21, Palette.Text, TextAlignmentOptions.TopLeft);
            _clock.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -100), new Vector2(-44, 28));
            _rent = UiKit.Label(card.transform, "Rent", "", 19, Palette.TextDim, TextAlignmentOptions.TopLeft);
            _rent.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -130), new Vector2(-44, 40));

            // Top-right: level, XP bar, reputation
            var prog = UiKit.Panel(root, "ProgressCard", Palette.PanelBg);
            _cardR = prog.rectTransform;
            prog.rectTransform.Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -28), new Vector2(380, 126));
            UiKit.Border(prog, Palette.PanelLine);
            _level = UiKit.Label(prog.transform, "Level", "", 26, Palette.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _level.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -14), new Vector2(-40, 34));
            var barBg = UiKit.Panel(prog.transform, "XpBarBg", new Color(1, 1, 1, 0.08f));
            barBg.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -54), new Vector2(-40, 14));
            _xpFill = UiKit.Panel(barBg.transform, "XpFill", Palette.Accent, rounded: false);
            _xpFill.rectTransform.Stretch();
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.fillAmount = 0f;
            _rep = UiKit.Label(prog.transform, "Rep", "", 20, Palette.Text, TextAlignmentOptions.TopLeft);
            _rep.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -78), new Vector2(-40, 34));
            _floatRoot = UiKit.Rect(prog.transform, "Floaters");
            _floatRoot.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 40));

            // Bottom: goal line
            var goalBg = UiKit.Panel(root, "Goal", Palette.PanelBg);
            goalBg.rectTransform.Anchor(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(1240, 46));
            _goalBox = goalBg.rectTransform; _goalPos = _goalBox.anchoredPosition;
            _goal = UiKit.Label(goalBg.transform, "GoalText", "", 20, Palette.Text, TextAlignmentOptions.Center);
            _goal.rectTransform.Stretch(6);

            // Center: crosshair, hold ring, prompt
            _crosshair = UiKit.Panel(root, "Crosshair", Palette.Text);
            _crosshair.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
            _holdRing = UiKit.Panel(root, "HoldBar", Palette.Accent, rounded: false);
            _holdRing.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -34), new Vector2(160, 6));
            _holdRing.type = Image.Type.Filled;
            _holdRing.fillMethod = Image.FillMethod.Horizontal;
            _holdRing.fillAmount = 0f;

            var promptBox = UiKit.Rect(root, "Prompt");
            promptBox.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(40, -16), new Vector2(620, 220));
            _promptTitle = UiKit.Label(promptBox, "Title", "", 24, Palette.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _promptTitle.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 32));
            _promptTitle.outlineWidth = 0.2f;
            _promptTitle.outlineColor = Palette.Shadow;
            _promptSub = UiKit.Label(promptBox, "Sub", "", 18, Palette.TextDim, TextAlignmentOptions.TopLeft);
            _promptSub.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -32), new Vector2(0, 52));
            _promptSub.outlineWidth = 0.2f;
            _promptSub.outlineColor = Palette.Shadow;
            _prompt = UiKit.Label(promptBox, "Keys", "", 21, Palette.Text, TextAlignmentOptions.TopLeft);
            _prompt.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -88), new Vector2(0, 120));
            _prompt.outlineWidth = 0.2f;
            _prompt.outlineColor = Palette.Shadow;

            _carry = UiKit.Label(root, "Carry", "", 20, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            _carry.rectTransform.Anchor(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(1500, 30));

            // Task card and landmark: show one next action during the first repair.
            var tip = UiKit.Panel(root, "FirstSteps", Palette.PanelBg);
            _tipBox = tip.rectTransform;
            _tipBox.Anchor(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -250), new Vector2(430, 120));
            UiKit.Border(tip, Palette.Accent, 2f);
            _tipTitle = UiKit.Label(tip.transform, "Title", "", 17, Palette.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _tipTitle.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -12), new Vector2(-36, 24));
            _tipText = UiKit.Label(tip.transform, "Text", "", 19, Palette.Text, TextAlignmentOptions.TopLeft);
            _tipText.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -52), new Vector2(-36, 80));
            var tipTrack = UiKit.Panel(tip.transform, "Progress", Palette.PanelLine, rounded: false);
            tipTrack.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -40), new Vector2(-36, 4));
            _tipProgress = UiKit.Panel(tipTrack.transform, "Fill", Palette.Accent, rounded: false);
            _tipProgress.rectTransform.Stretch();
            _tipProgress.type = Image.Type.Filled;
            _tipProgress.fillMethod = Image.FillMethod.Horizontal;
            tip.gameObject.SetActive(false);

            _tipMarker = UiKit.Label(root, "FirstStepsLandmark", "", 16, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            _tipMarker.rectTransform.sizeDelta = new Vector2(290, 48);
            _tipMarker.outlineColor = Palette.Shadow;
            _tipMarker.outlineWidth = 0.3f;
            _tipMarker.gameObject.SetActive(false);

            // FPS counter (Einstellungen → Anzeige)
            _fps = UiKit.Label(root, "Fps", "", 16, Palette.TextDim, TextAlignmentOptions.Top);
            _fps.rectTransform.Anchor(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(200, 24));

            // Help line
            var help = _help = UiKit.Label(root, "Help", "", 16, Palette.TextDim, TextAlignmentOptions.Bottom);
            help.rectTransform.Anchor(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(980, 24));

            // Toasts (right side)
            _toastRoot = UiKit.Rect(root, "Toasts");
            _toastRoot.Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -176), new Vector2(460, 600));
            var v = UiKit.VList(_toastRoot, 8, 0, TextAnchor.UpperRight);
            v.childForceExpandWidth = true;

            // Milestone overlay
            _flash = UiKit.Panel(root, "Flash", new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0f), rounded: false);
            _flash.rectTransform.Stretch();
            _flash.raycastTarget = false;
            _banner = UiKit.Rect(root, "Banner");
            _banner.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(1200, 170));
            _bannerText = UiKit.Label(_banner, "Text", "", 72, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.UpperCase);
            _bannerText.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 96));
            _bannerText.outlineWidth = 0.2f;
            _bannerText.outlineColor = Palette.Shadow;
            _bannerSub = UiKit.Label(_banner, "Sub", "", 26, Palette.Text, TextAlignmentOptions.Center);
            _bannerSub.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 64));
            _bannerSub.outlineWidth = 0.2f;
            _bannerSub.outlineColor = Palette.Shadow;
            _banner.localScale = Vector3.zero;

            // New day card (top center)
            _dayCard = UiKit.Label(root, "DayCard", "", 64, Palette.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            _dayCard.rectTransform.Anchor(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(900, 80));
            _dayCard.characterSpacing = 24f;
            _dayCard.outlineWidth = 0.2f;
            _dayCard.outlineColor = Palette.Shadow;
            _dayCard.alpha = 0f;
            _dayCardSub = UiKit.Label(root, "DayCardSub", "", 22, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            _dayCardSub.rectTransform.Anchor(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(900, 34));
            _dayCardSub.characterSpacing = 10f;
            _dayCardSub.alpha = 0f;
        }

        /// <summary>HUD panels slide in from the screen edges when play starts.</summary>
        IEnumerator SlideIn()
        {
            if (_cardRPos == Vector2.zero) _cardRPos = _cardR.anchoredPosition;
            _cardL.anchoredPosition = _cardLPos + new Vector2(-480, 0);
            _cardR.anchoredPosition = _cardRPos + new Vector2(480, 0);
            _goalBox.anchoredPosition = _goalPos + new Vector2(0, -120);
            yield return new WaitForSecondsRealtime(0.25f);
            StartCoroutine(Ease.Tween(0.55f, k => _cardL.anchoredPosition = _cardLPos + new Vector2(-480 * (1f - k), 0), Ease.OutBack));
            yield return new WaitForSecondsRealtime(0.08f);
            StartCoroutine(Ease.Tween(0.55f, k => _cardR.anchoredPosition = _cardRPos + new Vector2(480 * (1f - k), 0), Ease.OutBack));
            yield return new WaitForSecondsRealtime(0.08f);
            yield return Ease.Tween(0.5f, k => _goalBox.anchoredPosition = _goalPos + new Vector2(0, -120 * (1f - k)), Ease.OutCubic);
        }

        /// <summary>"TAG 5" with the weekday, typed in, held, faded out.</summary>
        IEnumerator DayCard(int day)
        {
            string[] names = { "MONTAG", "DIENSTAG", "MITTWOCH", "DONNERSTAG", "FREITAG", "SAMSTAG", "SONNTAG" };
            _dayCardSub.text = names[(day - 1) % 7];
            Sfx.Play(SfxId.Whoosh, 0.35f);
            StartCoroutine(Ease.Tween(0.4f, k => _dayCardSub.alpha = k, Ease.OutCubic));
            _dayCard.alpha = 1f;
            yield return Typewriter.Type(_dayCard, $"TAG {day}", 14f, () => Sfx.Play(SfxId.Beep, 0.1f, 0.2f));
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Ease.Tween(0.6f, k => { _dayCard.alpha = 1f - k; _dayCardSub.alpha = 1f - k; }, Ease.OutCubic);
        }

        void OnShell(ShellState s)
        {
            bool playing = s == ShellState.Playing;
            if (playing && !_wasPlaying && !BootSequence.Running && _lastShell == ShellState.Title) StartCoroutine(SlideIn());
            if (s != ShellState.Paused) _wasPlaying = playing;
            _lastShell = s;
            _group.alpha = playing ? 1f : 0f;
        }

        ShellState _lastShell = ShellState.Title;

        void OnSimReplaced()
        {
            _firstPayoutExpiry = 0f;
            _tipStep = -1;
            var sim = GameRoot.Instance.Sim;
            if (sim == null) return;
            _lastDay = sim.State.Day;
            _moneyShown = sim.State.company.moneyCents;
            _xpShown = XpFraction(sim.State.company);
            UiKit.Clear(_toastRoot);
        }

        static string OnlineLine(GameRoot root)
        {
            if (root.Mode == NetMode.Offline || NetPresence.Instance == null) return "";
            var sb = new System.Text.StringBuilder(root.Mode == NetMode.Host ? "<color=#9C9686>ONLINE · HOST</color>  " : "<color=#9C9686>ONLINE</color>  ");
            foreach (var p in NetPresence.Instance.Players())
                sb.Append($"<color={Palette.Rich(NetPresence.ColorOf(p.id))}>■ {p.name}</color>  ");
            return sb.ToString();
        }

        void Update()
        {
            var root = GameRoot.Instance;
            var sim = root != null ? root.Sim : null;
            if (sim == null || root.Shell == ShellState.Title) { _group.alpha = 0f; return; }
            if (root.Shell == ShellState.Playing) _group.alpha = 1f;
            var s = sim.State;
            if (s.Day != _lastDay)
            {
                if (_lastDay > 0 && s.Day == _lastDay + 1 && root.Shell == ShellState.Playing) StartCoroutine(DayCard(s.Day));
                _lastDay = s.Day;
            }
            var c = s.company;

            _company.text = c.name;
            if (_moneyTween == null) _moneyShown = c.moneyCents;
            _money.text = Money.Format(_moneyShown);
            _money.color = _moneyShown < 0 ? Palette.Warning : Palette.Money;
            _clock.text = $"Tag {s.Day} · {s.HourOfDay:00}:{s.MinuteOfHour:00} Uhr";
            _online.text = OnlineLine(root);

            long rentIn = c.nextRentMinute - s.minute;
            if (c.dunningStage > 0)
            {
                string stage = c.dunningStage == 1 ? "Zahlungserinnerung" : c.dunningStage == 2 ? "MAHNUNG" : "INKASSO";
                _rent.text = $"<color={Palette.Rich(Palette.Warning)}>{stage}: {Money.Format(c.debtCents)} offen</color>\nNächste Abbuchung in {FormatDuration(rentIn)}";
            }
            else
            {
                // Warn only when it matters (rent due within 12 h): a red line from minute one just reads as hostile.
                long missing = c.rentCents - c.moneyCents;
                bool tight = missing > 0 && rentIn <= 12 * 60;
                _rent.text = $"Miete {Money.Format(c.rentCents)} in {FormatDuration(rentIn)}" +
                             (tight ? $"\n<color={Palette.Rich(Palette.Warning)}>Es fehlen noch {Money.Format(missing)}!</color>"
                                    : c.loanBalanceCents > 0 ? $"\nKreditrate {Money.Format(System.Math.Min(c.loanInstallmentCents, c.loanBalanceCents))}/Tag" : "");
            }

            int lvlStart = Balance.XpForLevel(c.level), lvlNext = Balance.XpForLevel(c.level + 1);
            _level.text = $"LEVEL {c.level}   <size=18><color={Palette.Rich(Palette.TextDim)}>{c.xp - lvlStart}/{lvlNext - lvlStart} XP</color></size>";
            _xpShown = Mathf.MoveTowards(_xpShown, XpFraction(c), Time.unscaledDeltaTime * 1.5f);
            _xpFill.fillAmount = _xpShown;
            _rep.text = $"Ruf  {Stars(c.reputation)}  <color={Palette.Rich(Palette.TextDim)}>{c.reputation}/100</color>";
            if (c.level >= 2 && sim.XpAvailable > 0) _rep.text += $"   <color={Palette.Rich(Palette.Accent)}>{sim.XpAvailable} XP frei</color>";

            _goal.text = GoalText(sim);
            UpdateFirstSteps(sim, root);
            UpdateFpsAndHelp();

            // Carrying
            ComputerState carried = null;
            foreach (var pc in s.computers) if (pc.area == SpotArea.Carried && pc.carriedBy == root.LocalPlayerId) carried = pc;
            var cable = CableController.Instance;
            if (BuildModeController.Active) _carry.text = BuildModeController.Instance.Hint ?? "";
            else if (cable != null && cable.HasPending)
                _carry.text = $"Patchkabel von {sim.DeviceName(cable.PendingDevice)} Port {cable.PendingPort + 1} in der Hand  –  an einem freien Port mit {NexusInput.KeyName(InteractKey.Primary)} einstecken  ·  [{NexusInput.KeyName(InteractKey.Tertiary)}] fallen lassen";
            else _carry.text = carried != null ? $"Du trägst: {root.Content.Model(carried.modelId)?.name}  –  an einem freien Platz mit {NexusInput.KeyName(InteractKey.Primary)} abstellen" : "";

            UpdatePrompt();
        }

        static float XpFraction(CompanyState c)
        {
            int a = Balance.XpForLevel(c.level), b = Balance.XpForLevel(c.level + 1);
            return Mathf.Clamp01((c.xp - a) / (float)Mathf.Max(1, b - a));
        }

        static string Stars(int rep)
        {
            int full = Mathf.Clamp(Mathf.RoundToInt(rep / 20f), 0, 5);
            return $"<color={Palette.Rich(Palette.Accent)}>{new string('■', full)}</color><color={Palette.Rich(Palette.TextDim)}>{new string('□', 5 - full)}</color>";
        }

        void UpdateFirstSteps(Simulation sim, GameRoot root)
        {
            var step = GameSettings.ShowTips ? Tutorial.Step(sim, root.LocalPlayerId) : default;
            bool payout = GameSettings.ShowTips && Time.unscaledTime < _firstPayoutExpiry;
            if (GameSettings.ShowTips && !step.Active && !payout)
                step = Tutorial.ServerStep(sim, CableController.Instance != null && CableController.Instance.HasPending);
            bool placingRack = BuildModeController.Active && step.action == TutorialAction.PlaceRack;
            bool show = (step.Active || payout) && root.Shell == ShellState.Playing && !root.UiCapturesInput &&
                (!BuildModeController.Active || placingRack);
            if (_tipBox.gameObject.activeSelf != show) _tipBox.gameObject.SetActive(show);
            UpdateTutorialLandmark(show && step.Active && !placingRack, sim, step);
            if (!show) { _tipStep = -1; return; }

            int phase = step.Active ? step.index : Tutorial.Steps;
            int total = step.Active ? step.count : Tutorial.Steps;
            string title = step.Active ? step.title : "Erster Auftrag erledigt";
            string text = placingRack
                ? NexusInput.Fill("Schau auf eine freie Bodenfläche im Anbau. {R} drehen · {E} aufstellen · {F} abbrechen.")
                : step.Active ? NexusInput.Fill(step.text) : FirstPayoutText(sim);
            string heading = $"{title.ToUpperInvariant()}  <color={Palette.Rich(Palette.TextDim)}>{phase}/{total}</color>";
            if (_tipTitle.text != heading) _tipTitle.text = heading;
            _tipProgress.fillAmount = phase / (float)total;
            if (_tipText.text != text)
            {
                _tipText.text = text;
                float h = _tipText.GetPreferredValues(text, 394, 0).y;
                _tipText.rectTransform.sizeDelta = new Vector2(-36, h + 4);
                _tipBox.sizeDelta = new Vector2(430, h + 68);
            }
            if (_tipStep >= 0 && phase != _tipStep) Sfx.Play(SfxId.Click);
            _tipStep = phase;
        }

        string FirstPayoutText(Simulation sim)
        {
            var s = sim.State;
            long missing = s.company.rentCents + s.company.debtCents - s.company.moneyCents;
            string rent = missing > 0 ? $"Für Miete und offene Forderungen fehlen noch {Money.Format(missing)}."
                : "Die nächste Miete ist gedeckt.";
            bool active = s.jobs.Exists(job => job.status == JobStatus.Accepted || job.status == JobStatus.Repaired);
            string next = active ? "Schließ deinen nächsten Auftrag ab." : "Der nächste Auftrag wartet am Büro-PC.";
            return $"+{Money.Format(_firstPayout)} · {rent} {next}";
        }

        void UpdateTutorialLandmark(bool show, Simulation sim, TutorialStep step)
        {
            var world = WorldController.Instance;
            var landmark = show && world != null ? world.TutorialLandmark(sim, step) : null;
            bool visible = false;
            if (landmark != null)
            {
                if (_tipCamera == null || !_tipCamera.isActiveAndEnabled) _tipCamera = Camera.main;
                if (_tipCamera != null)
                {
                    bool precise = step.action == TutorialAction.RemovePart || step.action == TutorialAction.InstallPart ||
                        step.action == TutorialAction.Test || step.action == TutorialAction.InstallServer || step.action == TutorialAction.ConnectServer;
                    var markerPosition = landmark.position + (precise ? Vector3.zero : Vector3.up * 0.5f);
                    Vector3 screen = _tipCamera.WorldToScreenPoint(markerPosition);
                    visible = screen.z > (precise ? 0.15f : 1.2f) && screen.x > 40f && screen.x < Screen.width - 40f &&
                        screen.y > 55f && screen.y < Screen.height - 70f;
                    if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        (RectTransform)_canvas.transform, new Vector2(screen.x, screen.y), null, out var point))
                    {
                        _tipMarker.rectTransform.anchoredPosition = point + new Vector2(0, 24);
                        string label = step.title + "\n▼";
                        if (_tipMarker.text != label) _tipMarker.text = label;
                    }
                    else visible = false;
                }
            }
            if (_tipMarker.gameObject.activeSelf != visible) _tipMarker.gameObject.SetActive(visible);
        }

        void UpdateFpsAndHelp()
        {
            if (_helpVersion != NexusInput.BindingsVersion)
            {
                _helpVersion = NexusInput.BindingsVersion;
                _help.text = NexusInput.Fill("{MOVE} bewegen · {LOOK} umsehen · {E}/{F}/{R} interagieren · {INV} Inventar · {PAUSE} Pause");
            }
            if (!GameSettings.ShowFps) { if (_fps.text.Length > 0) _fps.text = ""; return; }
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _fps.text = $"{Mathf.RoundToInt(_fpsFrames / _fpsTimer)} FPS";
                _fpsFrames = 0; _fpsTimer = 0;
            }
        }

        static string GoalText(Simulation sim)
        {
            var c = sim.State.company;
            string ok(bool b) => b ? Palette.Rich(Palette.Money) : Palette.Rich(Palette.TextDim);
            if (GameSettings.ShowTips && c.garageLevel == 1 && sim.State.stats.jobsDelivered == 0 && !c.bankrupt)
                return "ERSTER AUFTRAG  ·  Annehmen → Diagnose → Reparatur → Test → Abgabe";
            if (GameSettings.ShowTips && c.garageLevel == 1 && sim.State.stats.jobsDelivered > 0 &&
                sim.State.Day <= Balance.RentIntervalDays && c.moneyCents < c.rentCents && !c.bankrupt)
                return $"NÄCHSTES ZIEL: Miete sichern  ·  Es fehlen {Money.Format(c.rentCents - c.moneyCents)}  ·  Aufträge am Büro-PC";
            if (c.garageLevel >= 3)
            {
                if (sim.State.facility.firstServerOnline)
                    return "Ziel erreicht: Der erste Server ist online! Mehr Server = mehr Hosting-Einnahmen. Ein Serveradmin (Terminal: Personal) passt auf die Sicherung auf.";
                return "ZIEL: Ersten Server online bringen  ·  Rack, Server und Kabel  →  Terminal: Ausbau";
            }
            if (c.garageLevel == 2 && sim.TechnicianCount == 0)
                return "ZIEL: Ersten Techniker einstellen  ·  er übernimmt Aufträge an Werkbank 2  →  Terminal: Personal";
            if (c.garageLevel == 2)
            {
                bool am = c.moneyCents >= Balance.AnnexCostCents, al = c.level >= Balance.AnnexMinLevel, ar = c.reputation >= Balance.AnnexMinReputation;
                return $"ZIEL: Anbau mit Serverraum  ·  <color={ok(am)}>{Money.Format(Balance.AnnexCostCents)}</color>  ·  " +
                       $"<color={ok(al)}>Level {Balance.AnnexMinLevel}</color>  ·  <color={ok(ar)}>Ruf {Balance.AnnexMinReputation}</color>  →  am Terminal";
            }
            bool m = c.moneyCents >= Balance.GarageUpgradeCostCents;
            bool l = c.level >= Balance.GarageUpgradeMinLevel;
            bool r = c.reputation >= Balance.GarageUpgradeMinReputation;
            return $"ZIEL: Garage renovieren  ·  <color={ok(m)}>{Money.Format(Balance.GarageUpgradeCostCents)}</color>  ·  " +
                   $"<color={ok(l)}>Level {Balance.GarageUpgradeMinLevel}</color>  ·  <color={ok(r)}>Ruf {Balance.GarageUpgradeMinReputation}</color>  →  am Terminal";
        }

        void UpdatePrompt()
        {
            var target = interactor != null ? interactor.Current : null;
            var opts = interactor != null ? interactor.Options : null;
            bool show = target != null && (opts.Count > 0 || !string.IsNullOrEmpty(target.Subtitle)) && !(target is SpotAnchor && opts.Count == 0);
            _crosshair.color = show && opts.Count > 0 ? Palette.Accent : new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f);
            _crosshair.rectTransform.sizeDelta = show && opts.Count > 0 ? new Vector2(12, 12) : new Vector2(7, 7);
            _holdRing.fillAmount = interactor != null ? interactor.HoldProgress : 0f;

            if (!show)
            {
                _promptTitle.text = _promptSub.text = _prompt.text = "";
                return;
            }
            _promptTitle.text = target.Title;
            _promptSub.text = target.Subtitle ?? "";
            _sb.Clear();
            foreach (var o in opts)
            {
                string key = InteractOption.KeyName(o.key);
                string hold = o.holdSeconds > 0.01f ? " (halten)" : "";
                if (o.enabled)
                    _sb.Append($"<color={Palette.Rich(Palette.Accent)}>[{key}]</color> {o.label}{hold}\n");
                else
                    _sb.Append($"<color={Palette.Rich(Palette.TextDim)}>[{key}] {o.label}</color>\n");
            }
            _prompt.text = _sb.ToString();
        }

        // ------------------------------------------------------------------ feedback

        void OnSimEvent(SimEvent e)
        {
            if (e.type == SimEventType.JobFinished && e.amount > 0 && GameSettings.ShowTips &&
                GameRoot.Instance.Sim.State.stats.jobsDelivered == 1)
            {
                _firstPayout = e.amount;
                _firstPayoutExpiry = Time.unscaledTime + 22f;
            }
            switch (e.type)
            {
                case SimEventType.MoneyChanged:
                    if (_moneyTween != null) StopCoroutine(_moneyTween);
                    _moneyTween = StartCoroutine(CountMoney(GameRoot.Instance.Sim.State.company.moneyCents));
                    if (e.amount > 0) Sfx.Play(SfxId.Cash, e.text == "Hosting-Einnahmen" ? 0.25f : 0.8f);
                    break;
                case SimEventType.XpGained:
                    Floater($"+{e.amount} XP", Palette.Accent);
                    break;
                case SimEventType.LevelUp:
                    Moment($"Level {e.amount}", "Neue Aufträge und Kunden werden freigeschaltet.");
                    break;
                case SimEventType.GarageUpgraded:
                    Moment(e.amount >= 3 ? "Anbau fertig!" : "Garage renoviert!", e.text);
                    break;
                case SimEventType.JobOffered:
                    Toast(e.text, Tone.Neutral);
                    Sfx.Play(SfxId.Notify, 0.45f, 0.02f);
                    break;
                case SimEventType.JobAccepted:
                case SimEventType.JobFinished:
                case SimEventType.RentPaid:
                case SimEventType.RentMissed:
                case SimEventType.Notice:
                case SimEventType.Bankrupt:
                case SimEventType.LoanChanged:
                case SimEventType.Seizure:
                case SimEventType.PowerChanged:
                case SimEventType.ServerStatus:
                case SimEventType.StaffChanged:
                case SimEventType.ContractsChanged:
                case SimEventType.PerkUnlocked:
                case SimEventType.DataCenter:
                case SimEventType.DroneFlight:
                case SimEventType.SoftwareChanged:
                case SimEventType.WorldMarket:
                case SimEventType.WebStudio:
                    if (string.IsNullOrEmpty(e.text)) break;
                    if (e.type == SimEventType.WebStudio && e.amount == 2) break; // file saves are not news
                    if (e.type == SimEventType.WebStudio && e.amount == 3) { Moment("Website online!", e.text); break; }
                    if (e.type == SimEventType.WorldMarket && e.amount == 9) { Moment("Marktführer!", e.text); break; }
                    if (e.type == SimEventType.WorldMarket && e.amount == 5) { Moment("Der Weltmarkt ruft", e.text); break; }
                    if (e.type == SimEventType.WorldMarket && e.amount == 3) { Moment("Übernahme!", e.text); break; }
                    if (e.type == SimEventType.WorldMarket && e.amount == 2) { Moment("Neuer Standort!", e.text); break; }
                    if (e.type == SimEventType.WorldMarket && e.amount == 1) { Moment("Zuschlag!", e.text); break; }
                    if (e.type == SimEventType.SoftwareChanged && e.amount == 9) { Moment("NEXUS AI ist live!", e.text); break; }
                    if (e.type == SimEventType.SoftwareChanged && e.amount == 2) { Moment("Veröffentlicht!", e.text); break; }
                    if (e.type == SimEventType.DroneFlight && e.amount == 2)
                    {
                        Moment("Lieferdrohne!", e.text);
                        break;
                    }
                    if (e.type == SimEventType.PerkUnlocked && e.amount >= 3)
                    {
                        Moment("Meister-Zweig!", e.text);
                        break;
                    }
                    if (e.type == SimEventType.StaffChanged && e.amount > 0 && GameRoot.Instance.Sim.State.employees.Count == 1)
                    {
                        Moment("Erster Mitarbeiter!", e.text);
                        break;
                    }
                    if (e.type == SimEventType.ServerStatus && e.text != null && e.text.StartsWith("Dein erster Server"))
                    {
                        Moment("Erster Server online!", e.text);
                        break;
                    }
                    Toast(e.text, e.tone);
                    if (e.tone == Tone.Bad || e.tone == Tone.Warning) Sfx.Play(SfxId.Error, 0.7f);
                    else if (e.tone == Tone.Good) Sfx.Play(SfxId.Confirm, 0.7f);
                    break;
                case SimEventType.TestResult:
                    if (e.tone == Tone.Good) Sfx.Play(SfxId.Confirm);
                    else if (e.tone == Tone.Bad) Sfx.Play(SfxId.Beep, 0.6f, 0f);
                    break;
            }
        }

        IEnumerator CountMoney(long target)
        {
            long from = _moneyShown;
            float pop = 1f;
            yield return Ease.Tween(0.45f, k =>
            {
                _moneyShown = from + (long)((target - from) * k);
                pop = 1f + 0.12f * Mathf.Sin(k * Mathf.PI);
                _money.rectTransform.localScale = Vector3.one * pop;
            }, Ease.OutCubic);
            _moneyShown = target;
            _money.rectTransform.localScale = Vector3.one;
            _moneyTween = null;
        }

        public void Toast(string text, Tone tone)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color line = tone == Tone.Good ? Palette.Money : tone == Tone.Bad ? Palette.Warning : tone == Tone.Warning ? Palette.Warning : Palette.Accent;
            var bg = UiKit.Panel(_toastRoot, "Toast", Palette.PanelBg);
            var stripe = UiKit.Panel(bg.transform, "Stripe", line, rounded: false);
            stripe.rectTransform.Anchor(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(5, -10));
            var label = UiKit.Label(bg.transform, "Text", text, 19, Palette.Text);
            label.rectTransform.Stretch(14);
            label.margin = new Vector4(6, 0, 0, 0);
            float h = Mathf.Max(52, label.GetPreferredValues(text, 420, 0).y + 30);
            UiKit.Size(bg, 460, h);
            bg.transform.SetAsFirstSibling();
            // Destroy() only happens at the end of the frame, so detach first; otherwise childCount never drops
            // and a burst of more than five messages in one frame would loop forever.
            while (_toastRoot.childCount > 5)
            {
                var oldest = _toastRoot.GetChild(_toastRoot.childCount - 1);
                oldest.SetParent(null, false);
                Destroy(oldest.gameObject);
            }
            StartCoroutine(ToastLife(bg));
        }

        IEnumerator ToastLife(Image bg)
        {
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            var rt = bg.rectTransform;
            yield return Ease.Tween(0.25f, k => { if (group) { group.alpha = k; rt.localScale = new Vector3(1f, Mathf.Lerp(0.6f, 1f, k), 1f); } }, Ease.OutBack);
            float until = Time.unscaledTime + 6f;
            while (Time.unscaledTime < until && group) yield return null;
            if (!group) yield break;
            yield return Ease.Tween(0.4f, k => { if (group) group.alpha = 1f - k; }, Ease.OutCubic);
            if (bg) Destroy(bg.gameObject);
        }

        void Floater(string text, Color color)
        {
            var t = UiKit.Label(_floatRoot, "Floater", text, 26, color, TextAlignmentOptions.Center, FontStyles.Bold);
            t.outlineWidth = 0.2f;
            t.outlineColor = Palette.Shadow;
            t.rectTransform.Anchor(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(300, 34));
            StartCoroutine(Ease.Tween(0.9f, k =>
            {
                if (!t) return;
                t.rectTransform.anchoredPosition = new Vector2(0, -10 - 50 * k);
                t.alpha = 1f - k * k;
            }, Ease.OutCubic));
            Destroy(t.gameObject, 1f);
        }

        /// <summary>Milestone moment: flash -> sting -> banner (OutBack) -> hold -> out. Input stays live.</summary>
        Coroutine _moment;

        public void Moment(string title, string sub)
        {
            if (_moment != null) StopCoroutine(_moment);
            _moment = StartCoroutine(MomentRoutine(title, sub));
        }

        IEnumerator MomentRoutine(string title, string sub)
        {
            Sfx.Play(SfxId.LevelUp, 1f, 0f);
            Music.Duck(0.3f, 3f);
            _bannerText.text = title;
            _bannerSub.text = sub ?? "";
            var c = Palette.Accent;
            StartCoroutine(Ease.Tween(0.12f, k => _flash.color = new Color(c.r, c.g, c.b, 0.5f * (1f - k)), Ease.OutCubic));
            yield return new WaitForSecondsRealtime(0.05f);
            yield return Ease.Tween(0.35f, k => _banner.localScale = Vector3.one * k, Ease.OutBack);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Ease.Tween(0.2f, k => _banner.localScale = Vector3.one * (1f - k), Ease.OutCubic);
        }
    }
}
