using System.Collections.Generic;
using System.Linq;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>
    /// NEXUS WEBSTUDIO (phase 10): code editor with syntax colours and line numbers, project files, a console with
    /// the HTML/CSS mistakes (the debugger), the customer's wish list checked live, and a preview of the page.
    /// Files are saved through Commands (so they are in the save game and work in co-op) and also written to disk
    /// as real files that open in any browser.
    /// </summary>
    public class WebStudioUI : MonoBehaviour
    {
        public static WebStudioUI Instance { get; private set; }

        Canvas _canvas;
        RectTransform _win, _tabs, _checks, _console, _page, _jobRow;
        TextMeshProUGUI _header, _brief, _score, _gutter, _overlay, _address, _folder;
        TMP_InputField _input, _newFile;
        RectTransform _gutterRect, _textRect;
        Image _pageBg;
        Button _deleteBtn;

        int _jobId = -1;
        readonly Dictionary<string, string> _buffers = new Dictionary<string, string>();
        readonly HashSet<string> _dirty = new HashSet<string>();
        string _file = "index.html", _previewPage = "index.html";
        float _refreshAt = -1f;
        bool _loading;

        public bool IsOpen => _canvas != null && _canvas.gameObject.activeSelf;

        void Awake()
        {
            Instance = this;
            Build();
            _canvas.gameObject.SetActive(false);
        }

        void OnEnable() { if (GameRoot.Instance != null) GameRoot.Instance.SimEvent += OnSim; }
        void OnDisable() { if (GameRoot.Instance != null) GameRoot.Instance.SimEvent -= OnSim; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        WebJob Job => GameRoot.Instance?.Sim?.WebJob(_jobId);

        // ------------------------------------------------------------------ layout

        static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static TextMeshProUGUI Caption(Transform parent, string text, float x, float y, float w)
        {
            var t = UiKit.Label(parent, "Caption", text, 16, Palette.Accent, TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.UpperCase);
            Place(t.rectTransform, x, y, w, 24);
            return t;
        }

        void Build()
        {
            _canvas = UiKit.CreateCanvas("WebStudio", 21);
            _canvas.transform.SetParent(transform, false);
            var dim = UiKit.Panel(_canvas.transform, "Dim", new Color(Palette.Shadow.r, Palette.Shadow.g, Palette.Shadow.b, 0.8f), rounded: false);
            dim.rectTransform.Stretch();

            var win = UiKit.Panel(_canvas.transform, "Window", new Color(0.055f, 0.065f, 0.08f, 0.99f));
            win.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1820, 990));
            UiKit.Border(win, Palette.PanelLine, 2f);
            _win = win.rectTransform;

            _header = UiKit.Label(_win, "Header", "", 22, Palette.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(_header.rectTransform, 24, 16, 1100, 34);
            _jobRow = Place(UiKit.Rect(_win, "Jobs"), 1130, 12, 540, 44);
            UiKit.HList(_jobRow, 10, 0, TextAnchor.MiddleRight);
            var close = UiKit.Button(_win, "[ESC]", Close, 110, 44);
            Place((RectTransform)close.transform, 1690, 12, 110, 44);

            // ---------------- left: order, wishes, actions
            Caption(_win, "Auftrag", 24, 70, 360);
            _brief = UiKit.Label(_win, "Brief", "", 16, Palette.Text);
            Place(_brief.rectTransform, 24, 98, 360, 150);
            Caption(_win, "Wünsche des Kunden", 24, 256, 360);
            var checksHost = Place(UiKit.Rect(_win, "Checks"), 24, 284, 360, 330);
            _checks = UiKit.ScrollList(checksHost, "List", 6);
            ((RectTransform)_checks.parent.parent).Stretch();
            _score = UiKit.Label(_win, "Score", "", 18, Palette.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(_score.rectTransform, 24, 622, 360, 52);
            var actions = Place(UiKit.Rect(_win, "Actions"), 24, 680, 360, 230);
            UiKit.VList(actions, 10);
            UiKit.Button(actions, "Speichern  (Strg+S)", Save, 360, 48);
            UiKit.Button(actions, "Im Browser öffnen", OpenInBrowser, 360, 48);
            UiKit.Button(actions, "Veröffentlichen", Publish, 360, 52, accent: true);
            _folder = UiKit.Label(_win, "Folder", "", 13, Palette.TextDim);
            Place(_folder.rectTransform, 24, 916, 360, 60);

            // ---------------- middle: files, editor, console
            _tabs = Place(UiKit.Rect(_win, "Files"), 404, 70, 740, 44);
            UiKit.HList(_tabs, 6);
            var newRow = Place(UiKit.Rect(_win, "NewFile"), 404, 118, 740, 36);
            UiKit.HList(newRow, 8);
            _newFile = SmallInput(newRow, "neue-seite.html", 260);
            SmallText(UiKit.Button(newRow, "+ Datei", AddFile, 120, 34));
            _deleteBtn = UiKit.Button(newRow, "Datei löschen", DeleteFile, 170, 34);
            SmallText(_deleteBtn);

            var edBg = UiKit.Panel(_win, "Editor", new Color(0.03f, 0.035f, 0.045f, 1f), rounded: false);
            Place(edBg.rectTransform, 404, 160, 740, 560);
            UiKit.Border(edBg, new Color(1, 1, 1, 0.08f), 1f);
            BuildEditor(edBg.rectTransform);

            Caption(_win, "Konsole", 404, 728, 740);
            var conBg = UiKit.Panel(_win, "ConsoleBg", new Color(0.03f, 0.035f, 0.045f, 1f), rounded: false);
            Place(conBg.rectTransform, 404, 756, 740, 214);
            _console = UiKit.ScrollList(conBg.rectTransform, "List", 2);
            ((RectTransform)_console.parent.parent).Stretch(6);

            // ---------------- right: preview
            var bar = UiKit.Panel(_win, "Address", new Color(1, 1, 1, 0.07f));
            Place(bar.rectTransform, 1164, 70, 636, 44);
            _address = UiKit.Label(bar.transform, "Url", "", 15, Palette.Text, TextAlignmentOptions.MidlineLeft);
            _address.rectTransform.Stretch(12);
            _address.textWrappingMode = TextWrappingModes.NoWrap;
            _address.overflowMode = TextOverflowModes.Ellipsis;
            var pageHost = Place(UiKit.Rect(_win, "Preview"), 1164, 122, 636, 848);
            _page = UiKit.ScrollList(pageHost, "Page", 0);
            ((RectTransform)_page.parent.parent).Stretch();
            _pageBg = _page.parent.GetComponent<Image>();
        }

        void BuildEditor(RectTransform host)
        {
            const float size = 17f;
            // Line numbers in their own masked column; their y follows the editor's scroll.
            var gutterMask = Place(UiKit.Rect(host, "Gutter"), 0, 0, 52, 560);
            gutterMask.gameObject.AddComponent<RectMask2D>();
            _gutter = UiKit.Label(gutterMask, "Numbers", "1", size, new Color(1, 1, 1, 0.28f), TextAlignmentOptions.TopRight);
            _gutterRect = Place(_gutter.rectTransform, 0, 10, 44, 20000);
            _gutter.characterSpacing = 0;
            _gutter.textWrappingMode = TextWrappingModes.NoWrap;

            var area = Place(UiKit.Rect(host, "Input"), 56, 0, 684, 560);
            var bg = area.gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.001f);
            var viewport = UiKit.Rect(area, "Viewport").Stretch();
            viewport.offsetMin = new Vector2(0, 10);
            viewport.offsetMax = new Vector2(-8, -10);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = UiKit.Label(viewport, "Text", "", size, new Color(1, 1, 1, 0f), TextAlignmentOptions.TopLeft);
            text.rectTransform.Stretch();
            text.characterSpacing = 0;
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            _textRect = text.rectTransform;

            // The coloured copy sits on the (invisible) typed text and moves with it.
            _overlay = UiKit.Label(text.rectTransform, "Highlight", "", size, Color.white, TextAlignmentOptions.TopLeft);
            _overlay.rectTransform.Stretch();
            _overlay.characterSpacing = 0;
            _overlay.richText = true;
            _overlay.textWrappingMode = TextWrappingModes.NoWrap;

            _input = area.gameObject.AddComponent<TMP_InputField>();
            _input.textViewport = viewport;
            _input.textComponent = text;
            _input.lineType = TMP_InputField.LineType.MultiLineNewline;
            _input.richText = false;
            _input.characterLimit = WebFiles.MaxChars;
            _input.caretColor = Palette.Accent;
            _input.customCaretColor = true;
            _input.caretWidth = 2;
            _input.selectionColor = new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.3f);
            _input.scrollSensitivity = 3f;
            _input.onFocusSelectAll = false;
            _input.resetOnDeActivation = false;
            _input.onValueChanged.AddListener(OnEdit);
        }

        static void SmallText(Button b)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            t.fontSize = 17;
        }

        TMP_InputField SmallInput(Transform parent, string placeholder, float width)
        {
            var bg = UiKit.Panel(parent, "Input", new Color(1, 1, 1, 0.08f));
            UiKit.Size(bg, width, 34);
            var area = UiKit.Rect(bg.transform, "TextArea").Stretch(8);
            area.gameObject.AddComponent<RectMask2D>();
            var text = UiKit.Label(area, "Text", "", 17, Palette.Text, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Stretch();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var ph = UiKit.Label(area, "Placeholder", placeholder, 17, Palette.TextDim, TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
            ph.rectTransform.Stretch();
            var field = bg.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = 32;
            field.caretColor = Palette.Accent;
            return field;
        }

        // ------------------------------------------------------------------ open / close

        public void Open(int jobId)
        {
            var root = GameRoot.Instance;
            var job = root?.Sim?.WebJob(jobId);
            if (job == null || job.status != WebJobStatus.Active || root.Shell != ShellState.Playing) return;
            if (TerminalUI.Instance != null && TerminalUI.Instance.IsOpen) TerminalUI.Instance.Close();
            _canvas.gameObject.SetActive(true); // activate first: TMP measures text only once its components are awake
            if (_jobId != jobId || _buffers.Count == 0) LoadJob(job);
            RebuildJobButtons();
            root.UiCapturesInput = true;
            NexusInput.SetCursorFree(true);
            _win.localScale = new Vector3(0.96f, 0.96f, 1f);
            StartCoroutine(Ease.Tween(0.18f, k => _win.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k), Ease.OutCubic));
            Sfx.Play(SfxId.Boot, 0.25f, 0.02f);
            Refresh();
            _input.ActivateInputField();
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_dirty.Count > 0 && Job != null && Job.status == WebJobStatus.Active) Save(); // never lose typing
            _canvas.gameObject.SetActive(false);
            var root = GameRoot.Instance;
            if (root != null)
            {
                root.UiCapturesInput = false;
                NexusInput.SetCursorFree(root.Shell != ShellState.Playing);
            }
        }

        void LoadJob(WebJob job)
        {
            _jobId = job.id;
            _buffers.Clear();
            _dirty.Clear();
            foreach (var f in job.files) _buffers[f.name] = f.content ?? "";
            _previewPage = "index.html";
            SelectFile("index.html");
            WebExport.Write(job, Files(), out _);
        }

        List<WebFile> Files()
        {
            var list = new List<WebFile>();
            // index.html first, then the rest in a stable order
            foreach (var kv in _buffers.OrderBy(k => k.Key == "index.html" ? "" : k.Key))
                list.Add(new WebFile { name = kv.Key, content = kv.Value });
            return list;
        }

        void SelectFile(string name)
        {
            if (!_buffers.ContainsKey(name)) return;
            _file = name;
            if (name.EndsWith(".html")) _previewPage = name;
            _loading = true;
            _input.text = _buffers[name];
            _input.caretPosition = 0;
            _loading = false;
            _textRect.anchoredPosition = Vector2.zero;
            UpdateHighlight();
            BuildTabs();
            Refresh();
        }

        void BuildTabs()
        {
            UiKit.Clear(_tabs);
            foreach (var f in Files())
            {
                string name = f.name;
                bool cur = name == _file;
                var b = UiKit.Button(_tabs, (_dirty.Contains(name) ? "● " : "") + name, () => SelectFile(name), Mathf.Clamp(name.Length * 11 + 50, 110, 200), 40, accent: cur);
                b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17;
            }
            _deleteBtn.interactable = _file != "index.html";
        }

        // ------------------------------------------------------------------ editing

        void OnEdit(string value)
        {
            if (_loading) return;
            _buffers[_file] = value;
            if (_dirty.Add(_file)) BuildTabs();
            UpdateHighlight();
            _refreshAt = Time.unscaledTime + 0.35f;
        }

        void UpdateHighlight()
        {
            string code = _input.text ?? "";
            _overlay.text = WebSyntax.Highlight(code, _file.EndsWith(".css"));
            int lines = 1;
            foreach (char c in code) if (c == '\n') lines++;
            var sb = new System.Text.StringBuilder();
            for (int i = 1; i <= lines; i++) sb.Append(i).Append('\n');
            _gutter.text = sb.ToString();
        }

        void Update()
        {
            if (!IsOpen) return;
            var root = GameRoot.Instance;
            var job = Job;
            if (root == null || root.Sim == null || root.Shell == ShellState.Title || root.Shell == ShellState.Ended || job == null || job.status != WebJobStatus.Active)
            {
                Close();
                return;
            }
            if (NexusInput.Pause.WasPressedThisFrame()) { Close(); return; }
            var kb = Keyboard.current;
            if (kb != null && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed) && kb.sKey.wasPressedThisFrame) Save();

            // Line numbers follow the editor's scroll position.
            _gutterRect.anchoredPosition = new Vector2(0, -10 + _textRect.anchoredPosition.y);
            if (_refreshAt > 0 && Time.unscaledTime >= _refreshAt) { _refreshAt = -1; Refresh(); }

            var s = root.Sim.State;
            long left = job.deadlineMinute - s.minute;
            _header.text = $"NEXUS WEBSTUDIO  ·  {job.customer}  ·  {Money.Format(job.payCents)}  ·  Abgabe in {left / 1440} T {left % 1440 / 60} Std" +
                           (root.Mode != NetMode.Offline ? "  ·  <size=16>Koop: zuletzt gespeichert gewinnt</size>" : "");
        }

        int _pendingOpen = -1;

        /// <summary>Opens as soon as the job is active (in co-op the host's confirmation arrives a moment later).</summary>
        public void OpenWhenReady(int jobId)
        {
            var job = GameRoot.Instance?.Sim?.WebJob(jobId);
            if (job != null && job.status == WebJobStatus.Active) Open(jobId);
            else _pendingOpen = jobId;
        }

        void OnSim(SimEvent e)
        {
            if (e.type == SimEventType.WebStudio && e.amount == 1 && e.id == _pendingOpen) { _pendingOpen = -1; Open(e.id); return; }
            if (e.type != SimEventType.WebStudio || e.id != _jobId || !IsOpen) return;
            if (e.amount == 2)
            {
                // A co-op partner saved: take over their version of every file we are not editing right now.
                var job = Job;
                if (job == null) return;
                bool changed = false;
                foreach (var f in job.files)
                    if (!_dirty.Contains(f.name) && (!_buffers.TryGetValue(f.name, out var cur) || cur != f.content)) { _buffers[f.name] = f.content; changed = true; }
                foreach (var name in _buffers.Keys.ToList())
                    if (!_dirty.Contains(name) && WebFiles.Find(job.files, name) == null) { _buffers.Remove(name); changed = true; }
                if (!changed) return;
                if (!_buffers.ContainsKey(_file)) SelectFile("index.html");
                else if (!_dirty.Contains(_file) && _input.text != _buffers[_file]) SelectFile(_file);
                else { BuildTabs(); Refresh(); }
            }
        }

        // ------------------------------------------------------------------ checks, console, preview

        void Refresh()
        {
            var job = Job;
            if (job == null) return;
            var files = Files();
            var check = WebCatalog.Check(job, files);

            _brief.text = job.brief;
            UiKit.Clear(_checks);
            foreach (var r in check.reqs)
            {
                var t = UiKit.Label(_checks, "Req", $"<color={Palette.Rich(r.Value ? Palette.Money : Palette.Warning)}>■</color>  {Escape(WebCatalog.Describe(r.Key))}", 16, r.Value ? Palette.Text : Palette.TextDim);
                UiKit.Size(t, -1, Mathf.Max(24, t.GetPreferredValues(t.text, 340, 0).y + 2));
            }
            var tone = check.score >= Balance.WebMinScore ? Palette.Money : Palette.Warning;
            _score.text = $"{check.met}/{job.reqs.Count} erfüllt · {check.errors} Fehler  →  <color={Palette.Rich(tone)}>{check.score} %</color>\n" +
                          $"<size=14><color={Palette.Rich(Palette.TextDim)}>Abnahme ab {Balance.WebMinScore} % · Bezahlung anteilig</color></size>";

            UiKit.Clear(_console);
            if (check.issues.Count == 0)
            {
                var ok = UiKit.Label(_console, "Ok", "Keine Fehler gefunden.", 16, Palette.Money);
                UiKit.Size(ok, -1, 24);
            }
            foreach (var i in check.issues.OrderBy(x => x.error ? 0 : 1).ThenBy(x => x.file).ThenBy(x => x.line).Take(40))
            {
                var issue = i;
                var b = UiKit.Button(_console, "", () => JumpTo(issue), 720, 28);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.text = $"<color={Palette.Rich(issue.error ? Palette.Warning : Palette.TextDim)}>{(issue.error ? "FEHLER" : "Hinweis")}</color>  {issue.file}:{issue.line}  {Escape(issue.message)}";
                label.fontSize = 15;
                label.fontStyle = FontStyles.Normal;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.rectTransform.offsetMin = new Vector2(10, 0);
                label.rectTransform.offsetMax = new Vector2(-10, 0);
                b.GetComponent<Image>().color = new Color(1, 1, 1, 0.02f);
            }

            if (!_buffers.ContainsKey(_previewPage)) _previewPage = "index.html";
            var dir = WebExport.Folder(job);
            _address.text = $"<color={Palette.Rich(Palette.TextDim)}>Vorschau  ·</color>  {_previewPage}  <color={Palette.Rich(Palette.TextDim)}>({WebPage.Load(files, _previewPage).Title})</color>";
            _folder.text = $"Echte Dateien: {dir}";
            var bg = WebPreview.Render(_page, files, _previewPage, OnPreviewLink);
            if (_pageBg != null) _pageBg.color = bg;
        }

        static string Escape(string s) => "<noparse>" + s.Replace("</noparse>", "") + "</noparse>";

        void JumpTo(WebIssue issue)
        {
            if (_buffers.ContainsKey(issue.file) && issue.file != _file) SelectFile(issue.file);
            string code = _input.text;
            int pos = 0, line = 1;
            while (pos < code.Length && line < issue.line) { if (code[pos] == '\n') line++; pos++; }
            _input.ActivateInputField();
            _input.caretPosition = pos;
            _input.selectionAnchorPosition = pos;
            _input.selectionFocusPosition = pos;
        }

        void OnPreviewLink(string href)
        {
            href = (href ?? "").Trim();
            if (href.StartsWith("mailto:")) { GameRoot.Instance.Notify($"E-Mail-Link: {href.Substring(7)} (öffnet im echten Browser das Mailprogramm)", Tone.Neutral); return; }
            if (WebFiles.IsLocalPage(href))
            {
                if (_buffers.ContainsKey(href)) { _previewPage = href; Sfx.Play(SfxId.Click); Refresh(); }
                else GameRoot.Instance.Notify($"Die Seite {href} gibt es noch nicht.", Tone.Bad);
                return;
            }
            GameRoot.Instance.Notify($"Externer Link: {href}", Tone.Neutral);
        }

        // ------------------------------------------------------------------ actions

        void Save()
        {
            var job = Job;
            if (job == null) return;
            var root = GameRoot.Instance;
            bool allOk = true;
            foreach (var name in _dirty.ToList())
            {
                var r = root.Execute(Command.SaveWebFile(job.id, name, _buffers[name]), quietSuccess: true);
                if (r.ok) _dirty.Remove(name); else allOk = false;
            }
            var dir = WebExport.Write(job, Files(), out var err);
            if (dir == null) root.Notify("Dateien konnten nicht auf die Festplatte geschrieben werden: " + err, Tone.Bad);
            else if (allOk) { Sfx.Play(SfxId.Confirm, 0.5f); root.Notify("Gespeichert.", Tone.Neutral); }
            BuildTabs();
        }

        void OpenInBrowser()
        {
            var job = Job;
            if (job == null) return;
            if (_dirty.Count > 0) Save();
            var dir = WebExport.Write(job, Files(), out var err);
            if (dir == null) { GameRoot.Instance.Notify("Export fehlgeschlagen: " + err, Tone.Bad); return; }
            Application.OpenURL(WebExport.FileUrl(dir, _previewPage));
            GameRoot.Instance.Notify($"{_previewPage} im Browser geöffnet.", Tone.Neutral);
        }

        void Publish()
        {
            var job = Job;
            if (job == null) return;
            if (_dirty.Count > 0) Save();
            var r = GameRoot.Instance.Execute(Command.PublishWebJob(job.id));
            if (r.ok && job.status == WebJobStatus.Done) Sfx.Play(SfxId.Cash);
        }

        void AddFile()
        {
            string name = (_newFile.text ?? "").Trim().ToLowerInvariant();
            if (name.Length > 0 && !name.Contains('.')) name += ".html";
            if (!WebFiles.ValidName(name)) { GameRoot.Instance.Notify("Dateiname: nur a–z, 0–9, - und _, Endung .html oder .css.", Tone.Bad); Sfx.Play(SfxId.Error); return; }
            if (_buffers.ContainsKey(name)) { _newFile.text = ""; SelectFile(name); return; }
            if (_buffers.Count >= WebFiles.MaxFiles) { GameRoot.Instance.Notify($"Höchstens {WebFiles.MaxFiles} Dateien.", Tone.Bad); return; }
            _buffers[name] = name.EndsWith(".css") ? "" :
                "<!DOCTYPE html>\n<html>\n<head>\n  <title>" + name.Replace(".html", "") + "</title>\n  <link rel=\"stylesheet\" href=\"style.css\">\n</head>\n<body>\n  <h1></h1>\n  <p><a href=\"index.html\">Zur Startseite</a></p>\n</body>\n</html>\n";
            _dirty.Add(name);
            _newFile.text = "";
            SelectFile(name);
        }

        void DeleteFile()
        {
            var job = Job;
            if (job == null || _file == "index.html") return;
            string name = _file;
            if (WebFiles.Find(job.files, name) != null && !GameRoot.Instance.Execute(Command.DeleteWebFile(job.id, name)).ok) return;
            _buffers.Remove(name);
            _dirty.Remove(name);
            WebExport.Write(job, Files(), out _);
            SelectFile("index.html");
        }

        public void SwitchTo(int jobId) => Open(jobId);

        /// <summary>Header buttons to switch between the (at most two) running website jobs.</summary>
        public void RebuildJobButtons()
        {
            UiKit.Clear(_jobRow);
            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return;
            foreach (var j in sim.State.web.jobs)
            {
                if (j.status != WebJobStatus.Active) continue;
                int id = j.id;
                var b = UiKit.Button(_jobRow, j.customer, () => { if (_dirty.Count > 0) Save(); LoadJob(sim.WebJob(id)); Refresh(); RebuildJobButtons(); }, 260, 44, accent: id == _jobId);
                b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 17;
            }
        }
    }
}
