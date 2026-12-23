using System;
using System.Collections;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>Title, pause, save/load slots, settings and the end (insolvency) screen. All screens cross a 0.3 s fade.</summary>
    public class MenuUI : MonoBehaviour
    {
        Canvas _canvas;
        Image _fade;
        RectTransform _title, _pause, _slots, _settings, _ended, _newGame, _connect, _keys;
        RectTransform _keyList;
        TextMeshProUGUI _keyNote;
        Button _copyBtn;
        LayoutElement _onlineStatusSize;
        TMP_InputField _nameInput, _addressInput;
        TextMeshProUGUI _connectStatus, _onlineStatus, _titleNote;
        Button _onlineBtn, _saveBtn, _loadBtn, _menuBtn;
        RectTransform _pauseBox;
        float _nextStatus;
        TextMeshProUGUI _prompt, _slotsTitle, _slotsNote, _pauseNote, _endStats;
        RectTransform _slotList;
        TMP_InputField _companyInput;
        Button _continueBtn, _startNewBtn;
        TextMeshProUGUI _newGameNote;
        bool _transitioning;
        bool _slotsForSave;
        RectTransform _returnTo;
        TextMeshProUGUI _name, _tag;
        GlitchText _nameGlitch;
        RectTransform _buttons;
        Coroutine _titleIntro;
        float _nextGlitch;
        bool _introRunning;

        void Awake() => Build();

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.ShellChanged += OnShell;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.ShellChanged -= OnShell;
        }

        void Build()
        {
            _canvas = UiKit.CreateCanvas("Menus", 30);
            _canvas.transform.SetParent(transform, false);
            var root = _canvas.transform;

            // ---------------- Title: game name at ~60 % height over the live garage
            _title = Screen(root, "Title", 0.25f);
            var name = _name = UiKit.Label(_title, "Name", "NEXUS IT", 150, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            name.rectTransform.Anchor(new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 180));
            name.characterSpacing = 18f;
            name.outlineWidth = 0.18f;
            name.outlineColor = Palette.Shadow;
            var tag = _tag = UiKit.Label(_title, "Tagline", "BUILD YOUR OWN TECHNOLOGY EMPIRE", 26, Palette.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            tag.rectTransform.Anchor(new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0, -104), new Vector2(1200, 40));
            tag.characterSpacing = 14f;
            tag.alpha = 0.8f;

            _nameGlitch = GlitchText.Attach(name);
            _titleNote = UiKit.Label(_title, "NetNote", "", 20, Palette.Warning, TextAlignmentOptions.Center, FontStyles.Bold);
            _titleNote.rectTransform.Anchor(new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(1100, 30));
            var buttons = _buttons = UiKit.Rect(_title, "Buttons");
            buttons.Anchor(new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(380, 430));
            UiKit.VList(buttons, 12, 0, TextAnchor.UpperCenter);
            _continueBtn = UiKit.Button(buttons, "Fortsetzen", ContinueLatest, 380, 58, accent: true);
            UiKit.Button(buttons, "Neues Spiel", OpenNewGame, 380, 58);
            UiKit.Button(buttons, "Spielstand laden", () => OpenSlots(false, _title), 380, 58);
            UiKit.Button(buttons, "NEXUS CONNECT", OpenConnect, 380, 58);
            UiKit.Button(buttons, "Einstellungen", () => OpenSettings(_title), 380, 58);
            UiKit.Button(buttons, "Beenden", Quit, 380, 58);
            _prompt = UiKit.Label(_title, "Version", "Prototyp · Phase 12 · Modelle & Online", 16, Palette.TextDim, TextAlignmentOptions.Center);
            _prompt.rectTransform.Anchor(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(800, 30));

            // ---------------- New game: company name
            _newGame = Screen(root, "NewGame", 0.75f);
            var ngBox = Box(_newGame, new Vector2(760, 450), "NEUES UNTERNEHMEN");
            var hint = UiKit.Label(ngBox, "Hint", "Wie heißt deine Firma? Du startest in einer heruntergekommenen Garage mit 250 € und ohne Kunden.", 20, Palette.TextDim);
            UiKit.Size(hint, -1, 60);
            _companyInput = Input(ngBox, "Garagen-IT");
            _newGameNote = UiKit.Label(ngBox, "ArchiveWarning", "", 19, Palette.Warning, TextAlignmentOptions.Center);
            _newGameNote.richText = false;
            UiKit.Size(_newGameNote, -1, 94);
            var ngRow = UiKit.Rect(ngBox, "Row");
            UiKit.HList(ngRow, 16, 0, TextAnchor.MiddleCenter);
            UiKit.Size(ngRow, -1, 60);
            UiKit.Button(ngRow, "Zurück", () => Show(_title), 220);
            _startNewBtn = UiKit.Button(ngRow, "Garage aufsperren", StartNew, 340, 56, accent: true);

            // ---------------- NEXUS CONNECT: join a co-op game
            _connect = Screen(root, "Connect", 0.8f);
            var cBox = Box(_connect, new Vector2(820, 700), "NEXUS CONNECT");
            var cHint = UiKit.Label(cBox, "Hint",
                "Koop mit bis zu 4 Spielern in derselben Firma. Beitreten: den 6-stelligen Beitritts-Code des Hosts eingeben (z. B. K7QX2M) – oder für eine direkte Verbindung NX-… bzw. 192.168.0.20:7777.\n" +
                "Hosten: eigenes Spiel starten oder laden, dann im Pausemenü „Online öffnen“.", 19, Palette.TextDim);
            UiKit.Size(cHint, -1, 84);
            UiKit.Size(UiKit.Label(cBox, "NameL", "Dein Name", 18, Palette.Text), -1, 24);
            _nameInput = Input(cBox, PlayerPrefs.GetString("nx_name", "Techniker"));
            _nameInput.characterLimit = NetProtocol.MaxNameLength;
            UiKit.Size(UiKit.Label(cBox, "AddrL", "Beitritts-Code (oder Adresse des Hosts)", 18, Palette.Text), -1, 24);
            _addressInput = Input(cBox, PlayerPrefs.GetString("nx_addr", "127.0.0.1:" + NetProtocol.DefaultPort));
            _addressInput.characterLimit = 64;
            _connectStatus = UiKit.Label(cBox, "Status", "", 19, Palette.Accent, TextAlignmentOptions.Center);
            UiKit.Size(_connectStatus, -1, 56);
            var cRow = UiKit.Rect(cBox, "Row");
            UiKit.HList(cRow, 16, 0, TextAnchor.MiddleCenter);
            UiKit.Size(cRow, -1, 60);
            UiKit.Button(cRow, "Zurück", () => { if (GameRoot.Instance.IsClient) GameRoot.Instance.LeaveOnline(null, toTitle: false); Show(_title); }, 220);
            UiKit.Button(cRow, "Beitreten", Join, 300, 56, accent: true);
            var cNote = UiKit.Label(cBox, "Note",
                "Beitritts-Code: läuft über Unitys Vermittlungsserver, klappt mit jedem Internetanschluss – ohne Portfreigabe und ohne VPN. " +
                "Direkt (Heimnetz, NX-Code, IP): ganz ohne Online-Dienst. " +
                "Der Host entscheidet über alles – spiele nur mit Leuten, denen du vertraust.", 16, Palette.TextDim);
            UiKit.Size(cNote, -1, 60);

            // ---------------- Pause
            _pause = Screen(root, "Pause", 0.7f);
            var pBox = _pauseBox = Box(_pause, new Vector2(520, 640), "PAUSE");
            UiKit.Button(pBox, "Weiter", () => GameRoot.Instance.SetShell(ShellState.Playing), 380, 56, accent: true);
            _saveBtn = UiKit.Button(pBox, "Speichern", () => OpenSlots(true, _pause), 380, 56);
            _loadBtn = UiKit.Button(pBox, "Laden", () => OpenSlots(false, _pause), 380, 56);
            _onlineBtn = UiKit.Button(pBox, "Online öffnen", ToggleHosting, 380, 56);
            UiKit.Button(pBox, "Einstellungen", () => OpenSettings(_pause), 380, 56);
            _menuBtn = UiKit.Button(pBox, "Hauptmenü", ReturnToTitle, 380, 56);
            _copyBtn = UiKit.Button(pBox, "Code kopieren", CopyInvite, 380, 48);
            _copyBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 20;
            _onlineStatus = UiKit.Label(pBox, "Online", "", 17, Palette.TextDim, TextAlignmentOptions.Center);
            _onlineStatusSize = UiKit.Size(_onlineStatus, -1, 70);
            _pauseNote = UiKit.Label(pBox, "SaveWarning", "", 17, Palette.Warning, TextAlignmentOptions.Center);
            _pauseNote.richText = false;
            UiKit.Size(_pauseNote, -1, 72);
            _pauseNote.gameObject.SetActive(false);

            // ---------------- Slots
            _slots = Screen(root, "Slots", 0.8f);
            var sBox = Box(_slots, new Vector2(820, 700), "");
            _slotsTitle = sBox.GetChild(0).GetComponent<TextMeshProUGUI>();
            _slotList = UiKit.Rect(sBox, "List");
            UiKit.VList(_slotList, 10);
            UiKit.Size(_slotList, -1, 350);
            _slotsNote = UiKit.Label(sBox, "SlotStatus", "", 19, Palette.Warning, TextAlignmentOptions.Center);
            _slotsNote.richText = false;
            UiKit.Size(_slotsNote, -1, 72);
            UiKit.Button(sBox, "Zurück", () => Show(_returnTo), 380, 52);

            // ---------------- Settings
            _settings = Screen(root, "Settings", 0.8f);
            var setBox = Box(_settings, new Vector2(820, 710), "EINSTELLUNGEN");
            UiKit.Slider(setBox, "Musik", Music.MusicVolume, Music.SetVolume);
            UiKit.Slider(setBox, "Effekte", Sfx.SfxVolume, v => Sfx.SetVolumes(v, Sfx.AmbienceVolume));
            UiKit.Slider(setBox, "Atmosphäre", Sfx.AmbienceVolume, v => Sfx.SetVolumes(Sfx.SfxVolume, v));
            UiKit.Slider(setBox, "Mausempfindlichkeit", Mathf.InverseLerp(0.02f, 0.3f, FirstPersonController.MouseSensitivity),
                v => FirstPersonController.SetSensitivity(Mathf.Lerp(0.02f, 0.3f, v)));
            var gfxHead = UiKit.Label(setBox, "GfxHead", "GRAFIK & ANZEIGE", 20, Palette.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            UiKit.Size(gfxHead, -1, 34);
            var rowA = OptionRow(setBox);
            Toggle(rowA, () => "Grafik: " + GameSettings.QualityNames[GameSettings.Quality], () => GameSettings.SetQuality((GameSettings.Quality + 1) % 3));
            Toggle(rowA, () => "Vollbild: " + OnOff(GameSettings.Fullscreen), () => GameSettings.SetFullscreen(!GameSettings.Fullscreen));
            var rowB = OptionRow(setBox);
            Toggle(rowB, () => "VSync: " + OnOff(GameSettings.VSync), () => GameSettings.SetVSync(!GameSettings.VSync));
            Toggle(rowB, () => "FPS-Anzeige: " + OnOff(GameSettings.ShowFps), () => GameSettings.SetShowFps(!GameSettings.ShowFps));
            var rowC = OptionRow(setBox);
            Toggle(rowC, () => "Erste Schritte: " + OnOff(GameSettings.ShowTips), () => GameSettings.SetShowTips(!GameSettings.ShowTips));
            UiKit.Button(rowC, "Tastenbelegung …", OpenKeys, 360, 52).GetComponentInChildren<TextMeshProUGUI>().fontSize = 21;
            var gfxNote = UiKit.Label(setBox, "GfxNote", "„Niedrig“: geringere Auflösung, kürzere Schatten, ohne Nachbearbeitung – für schwächere PCs.", 17, Palette.TextDim, TextAlignmentOptions.Center);
            UiKit.Size(gfxNote, -1, 28);
            UiKit.Button(setBox, "Fertig", () => { PlayerPrefs.Save(); Show(_returnTo); }, 380, 52, accent: true);

            // ---------------- Key bindings
            _keys = Screen(root, "Keys", 0.8f);
            var keyBox = Box(_keys, new Vector2(820, 730), "TASTENBELEGUNG");
            _keyNote = UiKit.Label(keyBox, "Note", "", 18, Palette.TextDim, TextAlignmentOptions.Center);
            UiKit.Size(_keyNote, -1, 30);
            _keyList = UiKit.Rect(keyBox, "List");
            UiKit.VList(_keyList, 8);
            UiKit.Size(_keyList, -1, 9 * 56);
            var keyRow = OptionRow(keyBox);
            UiKit.Button(keyRow, "Standard", () => { NexusInput.ResetBindings(); RebuildKeys(); }, 360, 52);
            UiKit.Button(keyRow, "Zurück", () => { if (!NexusInput.Rebinding) Show(_settings); }, 360, 52, accent: true);

            // ---------------- Ended (insolvency)
            _ended = Screen(root, "Ended", 0.85f);
            var eTitle = UiKit.Label(_ended, "Title", "INSOLVENZ", 120, Palette.Warning, TextAlignmentOptions.Center, FontStyles.Bold);
            eTitle.rectTransform.Anchor(new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 150));
            eTitle.characterSpacing = 16f;
            eTitle.outlineWidth = 0.18f;
            eTitle.outlineColor = Palette.Shadow;
            _endStats = UiKit.Label(_ended, "Stats", "", 24, Palette.Text, TextAlignmentOptions.Center);
            _endStats.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1100, 160));
            var eRow = UiKit.Rect(_ended, "Row");
            eRow.Anchor(new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 60));
            UiKit.HList(eRow, 20, 0, TextAnchor.MiddleCenter);
            UiKit.Button(eRow, "Neu anfangen", OpenNewGame, 320, 58, accent: true);
            UiKit.Button(eRow, "Hauptmenü", ReturnToTitle, 320, 58);

            // ---------------- Fade overlay (palette shadow, never pure black)
            _fade = UiKit.Panel(root, "Fade", new Color(Palette.Shadow.r, Palette.Shadow.g, Palette.Shadow.b, 0f), rounded: false);
            _fade.rectTransform.Stretch();
            _fade.raycastTarget = false;

            HideAll();
        }

        RectTransform Screen(Transform root, string name, float scrim)
        {
            var bg = UiKit.Panel(root, name, new Color(Palette.Shadow.r, Palette.Shadow.g, Palette.Shadow.b, scrim), rounded: false);
            bg.rectTransform.Stretch();
            return bg.rectTransform;
        }

        RectTransform Box(RectTransform screen, Vector2 size, string title)
        {
            var box = UiKit.Panel(screen, "Box", Palette.PanelBg);
            box.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UiKit.Border(box, Palette.PanelLine, 2f);
            var v = UiKit.VList(box.rectTransform, 14, 32, TextAnchor.UpperCenter);
            v.childForceExpandWidth = true;
            var t = UiKit.Label(box.transform, "Title", title, 34, Palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UiKit.Size(t, -1, 52);
            return box.rectTransform;
        }

        TMP_InputField Input(Transform parent, string value)
        {
            var bg = UiKit.Panel(parent, "Input", new Color(1, 1, 1, 0.08f));
            UiKit.Size(bg, -1, 60);
            var area = UiKit.Rect(bg.transform, "TextArea").Stretch(14);
            area.gameObject.AddComponent<RectMask2D>();
            var text = UiKit.Label(area, "Text", "", 26, Palette.Text, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Stretch();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var field = bg.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.characterLimit = 28;
            field.text = value;
            field.caretColor = Palette.Accent;
            field.selectionColor = new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f);
            return field;
        }

        // ------------------------------------------------------------------ flow

        void OnShell(ShellState s)
        {
            switch (s)
            {
                case ShellState.Title:
                    _continueBtn.gameObject.SetActive(SaveSystem.AnyExists());
                    var why = GameRoot.Instance.LastNetMessage;
                    _titleNote.text = string.IsNullOrEmpty(why) ? "" : "NEXUS CONNECT: " + why;
                    Show(_title);
                    if (_titleIntro != null) StopCoroutine(_titleIntro);
                    _titleIntro = StartCoroutine(TitleIntro());
                    break;
                case ShellState.Playing:
                    HideAll();
                    break;
                case ShellState.Paused:
                    _pauseNote.gameObject.SetActive(false);
                    RefreshPause();
                    Show(_pause);
                    break;
                case ShellState.Ended:
                    var st = GameRoot.Instance.Sim?.State;
                    if (st != null)
                        _endStats.text = $"{st.company.name} hat nach {st.Day} Tagen aufgegeben.\nOffene Schulden: {Money.Format(st.company.debtCents)} · Aufträge erledigt: {st.stats.jobsDelivered} · Level {st.company.level}\n" +
                                         $"<color={Palette.Rich(Palette.TextDim)}>Tipp: Miete im Blick behalten, Altteile verkaufen, nur Aufträge annehmen, die du schaffst.</color>";
                    Show(_ended);
                    Sfx.Play(SfxId.Door, 1f, 0f);
                    break;
            }
        }

        void HideAll()
        {
            foreach (var s in new[] { _title, _pause, _slots, _settings, _ended, _newGame, _connect, _keys }) s.gameObject.SetActive(false);
        }

        void Show(RectTransform screen)
        {
            HideAll();
            if (screen == null) return;
            screen.gameObject.SetActive(true);
            if (!screen.TryGetComponent<CanvasGroup>(out var group)) group = screen.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(Ease.Tween(0.3f, k => { if (group) group.alpha = k; }, Ease.OutCubic));
        }

        /// <summary>Title entrance: the logo drops in and decodes, the tagline fades up, the buttons rise one after another.</summary>
        IEnumerator TitleIntro()
        {
            _introRunning = true;
            var buttons = new System.Collections.Generic.List<CanvasGroup>();
            foreach (Transform child in _buttons)
            {
                if (!child.TryGetComponent<CanvasGroup>(out var g)) g = child.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0f;
                buttons.Add(g);
            }
            _name.alpha = 0f;
            _tag.alpha = 0f;
            _prompt.alpha = 0f;
            var basePos = new Vector2(0, 0);
            _buttons.anchoredPosition = basePos + new Vector2(0, -40);
            while (BootSequence.Running) yield return null;

            _name.alpha = 1f;
            StartCoroutine(Ease.Tween(0.7f, k => _name.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, k), Ease.OutCubic));
            yield return _nameGlitch.Decode(0.7f, i => { if (i % 3 == 0) Sfx.Play(SfxId.Beep, 0.08f, 0.3f); });
            StartCoroutine(Ease.Tween(0.5f, k => _tag.alpha = 0.8f * k, Ease.OutCubic));
            StartCoroutine(Ease.Tween(0.6f, k => _buttons.anchoredPosition = basePos + new Vector2(0, -40f * (1f - k)), Ease.OutCubic));
            for (int i = 0; i < buttons.Count; i++)
            {
                var g = buttons[i];
                StartCoroutine(Ease.Tween(0.35f, k => { if (g) g.alpha = k; }, Ease.OutCubic));
                yield return new WaitForSecondsRealtime(0.07f);
            }
            StartCoroutine(Ease.Tween(0.6f, k => _prompt.alpha = k, Ease.OutCubic));
            _nextGlitch = Time.unscaledTime + UnityEngine.Random.Range(4f, 7f);
            _introRunning = false;
            _titleIntro = null;
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextStatus)
            {
                _nextStatus = Time.unscaledTime + 0.25f;
                if (_connect != null && _connect.gameObject.activeInHierarchy) RefreshConnect();
                if (_pause != null && _pause.gameObject.activeInHierarchy) RefreshPause();
            }
            if (_title == null || !_title.gameObject.activeInHierarchy || _introRunning) return;
            if (Time.unscaledTime < _nextGlitch) return;
            _nextGlitch = Time.unscaledTime + UnityEngine.Random.Range(5f, 8f);
            StartCoroutine(_nameGlitch.Burst());
        }

        void FadeThen(Action action)
        {
            if (_transitioning) return;
            _transitioning = true;
            _fade.raycastTarget = true;
            StartCoroutine(FadeRoutine(action));
        }

        IEnumerator FadeRoutine(Action action)
        {
            var c = Palette.Shadow;
            yield return Ease.Tween(0.3f, k => _fade.color = new Color(c.r, c.g, c.b, k), Ease.OutCubic);
            action?.Invoke();
            yield return Ease.Tween(0.3f, k => _fade.color = new Color(c.r, c.g, c.b, 1f - k), Ease.OutCubic);
            _fade.raycastTarget = false;
            _transitioning = false;
        }

        void OpenNewGame()
        {
            if (_transitioning) return;
            var old = SaveSystem.Info(SaveSystem.AutosaveSlot);
            bool exists = SaveSystem.HasAutosaveFile;
            _newGameNote.text = exists
                ? (old.exists ? $"Der Autosave von {old.company} (Tag {old.day}) wird ersetzt." : "Der vorhandene Autosave wird ersetzt.") +
                  "\nEr bleibt als Sicherheitskopie unter „Spielstand laden“ erhalten. Manuelle Slots bleiben bestehen."
                : "Dieses Unternehmen erhält einen neuen Autosave.";
            UiKit.SetButtonLabel(_startNewBtn, exists ? "Sichern & neu starten" : "Garage aufsperren");
            Show(_newGame);
        }

        void StartNew()
        {
            if (_transitioning) return;
            _startNewBtn.interactable = false;
            string name = _companyInput.text;
            FadeThen(() =>
            {
                bool ok = GameRoot.Instance.NewGame(name, out var error);
                _startNewBtn.interactable = true;
                if (ok) return;
                _newGameNote.text = "Neustart fehlgeschlagen. Das bisherige Spiel bleibt erhalten. " + error;
                Sfx.Play(SfxId.Error);
            });
        }

        void ContinueLatest()
        {
            int slot = SaveSystem.MostRecentSlot();
            if (slot < 0) return;
            FadeThen(() =>
            {
                if (GameRoot.Instance.LoadGame(slot, out var err)) return;
                _titleNote.text = "Laden fehlgeschlagen: " + err;
                Sfx.Play(SfxId.Error);
            });
        }

        // ------------------------------------------------------------------ NEXUS CONNECT

        void OpenConnect()
        {
            RefreshConnect();
            Show(_connect);
        }

        void Join()
        {
            var root = GameRoot.Instance;
            PlayerPrefs.SetString("nx_name", _nameInput.text);
            PlayerPrefs.SetString("nx_addr", _addressInput.text);
            if (!root.JoinOnline(_addressInput.text, _nameInput.text, out var err))
            {
                Sfx.Play(SfxId.Error);
                _connectStatus.text = $"<color={Palette.Rich(Palette.Warning)}>{err}</color>";
                return;
            }
            Sfx.Play(SfxId.Confirm);
            RefreshConnect();
        }

        void RefreshConnect()
        {
            var root = GameRoot.Instance;
            if (root.IsClient && root.Client != null && root.Client.Status == NetClientStatus.Connecting)
                _connectStatus.text = (RelayOnline.LooksLikeJoinCode(_addressInput.text) ? "Suche das Spiel zum Code " : "Verbinde mit dem Host ")
                                      + new string('.', 1 + (int)(Time.unscaledTime * 3) % 3);
            else if (!string.IsNullOrEmpty(root.LastNetMessage))
                _connectStatus.text = $"<color={Palette.Rich(Palette.Warning)}>{root.LastNetMessage}</color>";
            else if (!root.IsClient) _connectStatus.text = "";
        }

        void ToggleHosting()
        {
            var root = GameRoot.Instance;
            if (root.Host != null) { root.StopHosting(); Sfx.Play(SfxId.Click); RefreshPause(); return; }
            string name = PlayerPrefs.GetString("nx_name", "Chef");
            if (root.StartHosting(NetProtocol.DefaultPort, name, out var err)) Sfx.Play(SfxId.Confirm);
            else { Sfx.Play(SfxId.Error); root.Notify(err, Tone.Bad); }
            RefreshPause();
        }

        void RefreshPause()
        {
            var root = GameRoot.Instance;
            bool client = root.IsClient;
            _saveBtn.gameObject.SetActive(!client);
            _loadBtn.gameObject.SetActive(!client);
            _onlineBtn.gameObject.SetActive(!client);
            _copyBtn.gameObject.SetActive(root.Host != null);
            UiKit.SetButtonLabel(_menuBtn, client ? "Verbindung trennen" : "Hauptmenü");
            UiKit.SetButtonLabel(_onlineBtn, root.Host != null ? "Online schließen" : "Online öffnen");
            string players = "";
            var list = NetPresence.Instance != null ? NetPresence.Instance.Players() : null;
            if (list != null && list.Count > 0)
            {
                var names = new System.Collections.Generic.List<string>();
                foreach (var p in list) names.Add(p.name);
                players = $"\n{list.Count} Spieler: {string.Join(", ", names)}";
            }
            if (client)
                _onlineStatus.text = $"Online als Gast · die Zeit läuft weiter · Speichern macht der Host{players}";
            else if (root.Host != null)
                _onlineStatus.text = $"<color={Palette.Rich(Palette.Accent)}>Online · die Zeit läuft weiter</color>{players}\n" +
                                     RelayLine() + "\n" +
                                     $"<color={Palette.Rich(Palette.TextDim)}><size=85%>Direkt ohne Online-Dienst:</size></color>\n" +
                                     OnlineReach.Summary(Palette.Rich(Palette.TextDim), Palette.Rich(Palette.Money), Palette.Rich(Palette.Warning),
                                                         compact: RelayOnline.HostReachable);
            else
                _onlineStatus.text = "Offline · „Online öffnen“ lässt bis zu 3 Mitspieler beitreten – im Heimnetz, per VPN oder übers Internet.";
            float width = root.Host != null ? 980 : 520;
            float h = _onlineStatus.GetPreferredValues(_onlineStatus.text, width - 64, 0).y + 8;
            _onlineStatusSize.preferredHeight = h;
            int buttons = client ? 3 : root.Host != null ? 7 : 6;
            _pauseBox.sizeDelta = new Vector2(width, 32 + 52 + 14 + buttons * (56 + 14) + h + 40 +
                (_pauseNote.gameObject.activeSelf ? 86f : 0f));
        }

        static string RelayLine()
        {
            switch (RelayOnline.State)
            {
                case RelayOnline.HostState.Ready when !RelayOnline.HostReachable:
                    return $"<color={Palette.Rich(Palette.TextDim)}>{RelayOnline.Message}</color>";
                case RelayOnline.HostState.Ready:
                    return $"Beitritts-Code: <size=150%><b><color={Palette.Rich(Palette.Money)}>{RelayOnline.JoinCode}</color></b></size>\n" +
                           $"<color={Palette.Rich(Palette.TextDim)}>Freunde geben ihn unter NEXUS CONNECT ein – klappt mit jedem Internetanschluss.</color>";
                case RelayOnline.HostState.Starting:
                    return $"<color={Palette.Rich(Palette.TextDim)}>{RelayOnline.Message}</color>";
                case RelayOnline.HostState.Failed:
                    return $"<color={Palette.Rich(Palette.Warning)}>Beitritts-Code: {RelayOnline.Message}</color>";
                default:
                    return "";
            }
        }

        void CopyInvite()
        {
            bool relay = RelayOnline.HostReachable;
            string code = relay ? RelayOnline.JoinCode : OnlineReach.InviteCodeText();
            if (code == null) { Sfx.Play(SfxId.Error); return; }
            GUIUtility.systemCopyBuffer = code;
            Sfx.Play(SfxId.Confirm);
            GameRoot.Instance.Notify(relay ? $"Beitritts-Code {code} kopiert – schick ihn deinen Mitspielern."
                                           : $"Einladungscode {code} kopiert – schick ihn deinen Mitspielern.", Tone.Good);
        }


        static string OnOff(bool on) => on ? "An" : "Aus";

        RectTransform OptionRow(RectTransform box)
        {
            var row = UiKit.Rect(box, "Row");
            UiKit.HList(row, 20, 0, TextAnchor.MiddleCenter);
            UiKit.Size(row, -1, 52);
            return row;
        }

        /// <summary>A button that shows its current value and changes it on click.</summary>
        void Toggle(RectTransform row, System.Func<string> label, System.Action change)
        {
            Button b = null;
            b = UiKit.Button(row, label(), () => { change(); UiKit.SetButtonLabel(b, label()); }, 360, 52);
            b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 21;
        }

        void OpenKeys()
        {
            RebuildKeys();
            Show(_keys);
        }

        void RebuildKeys()
        {
            UiKit.Clear(_keyList);
            _keyNote.text = "Taste anklicken, dann die neue drücken – Esc bricht ab. Gamepad bleibt fest.";
            foreach (var e in NexusInput.Rebindable)
            {
                var entry = e;
                var row = UiKit.Rect(_keyList, "Key_" + e.label);
                UiKit.HList(row, 20, 0, TextAnchor.MiddleCenter);
                UiKit.Size(row, -1, 48);
                var l = UiKit.Label(row, "Label", e.label, 22, Palette.Text, TextAlignmentOptions.MidlineLeft);
                UiKit.Size(l, 360, 48);
                Button b = null;
                b = UiKit.Button(row, e.KeyLabel, () =>
                {
                    if (NexusInput.Rebinding) return;
                    UiKit.SetButtonLabel(b, "…");
                    _keyNote.text = $"Neue Taste für „{entry.label}“ drücken …";
                    NexusInput.StartRebind(entry, RebuildKeys);
                }, 220, 48);
            }
        }

        void OpenSettings(RectTransform returnTo)
        {
            _returnTo = returnTo;
            Show(_settings);
        }

        void OpenSlots(bool forSave, RectTransform returnTo)
        {
            _slotsForSave = forSave;
            _slotsNote.color = Palette.TextDim;
            _slotsNote.text = forSave ? "" : "„Vorherige Firma“ lädt die letzte Sicherheitskopie und sichert dabei auch den aktuellen Autosave.";
            _returnTo = returnTo;
            _slotsTitle.text = forSave ? "SPIELSTAND SPEICHERN" : "SPIELSTAND LADEN";
            RebuildSlots();
            Show(_slots);
        }

        void RebuildSlots()
        {
            UiKit.Clear(_slotList);
            for (int i = forSaveStart(); i < (_slotsForSave ? SaveSystem.SlotCount : SaveSystem.PreviousCompanySlot + 1); i++)
            {
                var info = SaveSystem.Info(i);
                string label = (i == SaveSystem.AutosaveSlot ? "Autosave" : i == SaveSystem.PreviousCompanySlot ? "Vorherige Firma" : $"Slot {i}") + "  ·  " +
                               (info.exists ? $"{info.company} · Tag {info.day} · {Money.Format(info.moneyCents)} · Lv {info.level} · {info.savedAt.ToLocalTime():dd.MM. HH:mm}" : "leer");
                int slot = i;
                var b = UiKit.Button(_slotList, label, () => OnSlot(slot), 740, 60);
                b.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineLeft;
                b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 21;
                b.interactable = _slotsForSave || info.exists;
            }

            int forSaveStart() => _slotsForSave ? 1 : 0; // the autosave slot can't be overwritten by hand
        }

        void OnSlot(int slot)
        {
            var root = GameRoot.Instance;
            if (_slotsForSave)
            {
                if (root.SaveGame(slot, out var err))
                {
                    Sfx.Play(SfxId.Confirm);
                    RebuildSlots();
                    _slotsNote.color = Palette.Money;
                    _slotsNote.text = $"In Slot {slot} gespeichert.";
                }
                else SlotError("Speichern fehlgeschlagen: " + err);
                return;
            }
            FadeThen(() =>
            {
                if (!root.LoadGame(slot, out var err)) SlotError("Laden fehlgeschlagen: " + err);
            });
        }

        void SlotError(string message)
        {
            _slotsNote.color = Palette.Warning;
            _slotsNote.text = message;
            Sfx.Play(SfxId.Error);
        }

        void ReturnToTitle() => FadeThen(() =>
        {
            if (GameRoot.Instance.QuitToTitle(out var error)) return;
            _pauseNote.text = "Automatisches Speichern fehlgeschlagen. Dein laufendes Spiel bleibt offen. " + error;
            _pauseNote.gameObject.SetActive(true);
            RefreshPause();
            Sfx.Play(SfxId.Error);
        });

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
