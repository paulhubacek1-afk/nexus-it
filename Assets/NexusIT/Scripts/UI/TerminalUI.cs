using System.Collections;
using System.Collections.Generic;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace NexusIT.Game
{
    /// <summary>
    /// The screen of the old office PC in the garage: job board, parts shop and company/finances.
    /// It is a tool used inside the world (opened at the desk), not a replacement for the world.
    /// </summary>
    public partial class TerminalUI : MonoBehaviour
    {
        public static TerminalUI Instance { get; private set; }

        enum Tab { Jobs, Shop, Build, Staff, Software, Market, Career, Bank, Company }

        Canvas _canvas;
        RectTransform _content;
        TextMeshProUGUI _header;
        readonly Dictionary<Tab, Button> _tabButtons = new Dictionary<Tab, Button>();
        Tab _tab = Tab.Jobs;
        bool _open;
        RectTransform _win;
        Image _scan, _dim;
        CanvasGroup _body;
        Coroutine _crt;
        bool _dirty;
        float _refreshTimer;
        Button _firstJobButton, _starterJobButton;

        public bool IsOpen => _open;

        void Awake()
        {
            Instance = this;
            Build();
            _canvas.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent += OnSimEvent;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent -= OnSimEvent;
        }

        void OnSimEvent(SimEvent e) => _dirty = true;

        void Build()
        {
            _canvas = UiKit.CreateCanvas("Terminal", 20);
            _canvas.transform.SetParent(transform, false);
            var dim = UiKit.Panel(_canvas.transform, "Dim", new Color(Palette.Shadow.r, Palette.Shadow.g, Palette.Shadow.b, 0.7f), rounded: false);
            dim.rectTransform.Stretch();
            _dim = dim;

            var win = UiKit.Panel(_canvas.transform, "Window", new Color(0.06f, 0.075f, 0.09f, 0.98f));
            win.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
            UiKit.Border(win, Palette.PanelLine, 2f);
            _win = win.rectTransform;

            _header = UiKit.Label(win.transform, "Header", "", 22, Palette.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            _header.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(32, -22), new Vector2(-64, 32));

            var tabs = UiKit.Rect(win.transform, "Tabs");
            tabs.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(32, -70), new Vector2(-64, 56));
            UiKit.HList(tabs, 12);
            _tabButtons[Tab.Jobs] = UiKit.Button(tabs, "Aufträge", () => Show(Tab.Jobs), 150);
            _tabButtons[Tab.Shop] = UiKit.Button(tabs, "Teile", () => Show(Tab.Shop), 105);
            _tabButtons[Tab.Build] = UiKit.Button(tabs, "Ausbau", () => Show(Tab.Build), 120);
            _tabButtons[Tab.Staff] = UiKit.Button(tabs, "Personal", () => Show(Tab.Staff), 140);
            _tabButtons[Tab.Software] = UiKit.Button(tabs, "Software", () => Show(Tab.Software), 145);
            _tabButtons[Tab.Market] = UiKit.Button(tabs, "Markt", () => Show(Tab.Market), 110);
            _tabButtons[Tab.Career] = UiKit.Button(tabs, "Karriere", () => Show(Tab.Career), 140);
            _tabButtons[Tab.Bank] = UiKit.Button(tabs, "Bank", () => Show(Tab.Bank), 100);
            _tabButtons[Tab.Company] = UiKit.Button(tabs, "Finanzen", () => Show(Tab.Company), 140);
            var spacer = UiKit.Rect(tabs, "Spacer");
            UiKit.Size(spacer, -1, 10, 1);
            UiKit.Button(tabs, "[ESC]", Close, 100);

            var scrollHost = UiKit.Rect(win.transform, "Body");
            scrollHost.Anchor(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(-64, -190));
            _content = UiKit.ScrollList(scrollHost, "Scroll", 10);
            ((RectTransform)_content.parent.parent).Stretch();
            _body = scrollHost.gameObject.AddComponent<CanvasGroup>();

            // CRT power line: a bright horizontal beam the window opens out of
            _scan = UiKit.Panel(_canvas.transform, "CrtLine", new Color(0.85f, 0.97f, 1f, 0f), rounded: false);
            _scan.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 4));
            _scan.raycastTarget = false;
        }

        /// <summary>Old-monitor power on: a beam, then the picture unfolds vertically.</summary>
        IEnumerator PowerOn()
        {
            var c = _scan.color;
            _win.localScale = new Vector3(1f, 0.003f, 1f);
            _body.alpha = 0f;
            _dim.color = new Color(_dim.color.r, _dim.color.g, _dim.color.b, 0f);
            yield return Ease.Tween(0.09f, k =>
            {
                _scan.color = new Color(c.r, c.g, c.b, k);
                _scan.rectTransform.localScale = new Vector3(Mathf.Lerp(0.05f, 1f, k), 1f, 1f);
                _dim.color = new Color(_dim.color.r, _dim.color.g, _dim.color.b, 0.7f * k);
            }, Ease.OutCubic);
            yield return Ease.Tween(0.2f, k =>
            {
                _win.localScale = new Vector3(1f + 0.015f * (1f - k), Mathf.Max(0.003f, k), 1f);
                _scan.color = new Color(c.r, c.g, c.b, 1f - k);
            }, Ease.OutCubic);
            yield return Ease.Tween(0.18f, k => _body.alpha = k, Ease.OutCubic);
            _crt = null;
        }

        /// <summary>Power off: collapse to a line, then to a dot. Purely visual; the terminal is already closed.</summary>
        IEnumerator PowerOff()
        {
            var c = _scan.color;
            yield return Ease.Tween(0.12f, k =>
            {
                _win.localScale = new Vector3(1f, Mathf.Max(0.003f, 1f - k), 1f);
                _scan.color = new Color(c.r, c.g, c.b, k);
                _dim.color = new Color(_dim.color.r, _dim.color.g, _dim.color.b, 0.7f * (1f - k));
            }, Ease.OutCubic);
            _win.localScale = Vector3.zero;
            yield return Ease.Tween(0.1f, k =>
            {
                _scan.rectTransform.localScale = new Vector3(Mathf.Lerp(1f, 0f, k), 1f, 1f);
                _scan.color = new Color(c.r, c.g, c.b, 1f - k);
            }, Ease.OutCubic);
            _canvas.gameObject.SetActive(false);
            _crt = null;
        }

        IEnumerator FadeBody()
        {
            yield return Ease.Tween(0.16f, k => _body.alpha = k, Ease.OutCubic);
        }

        public void Open()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Sim == null || root.Shell != ShellState.Playing) return;
            _open = true;
            root.UiCapturesInput = true;
            NexusInput.SetCursorFree(true);
            _canvas.gameObject.SetActive(true);
            if (_crt != null) StopCoroutine(_crt);
            foreach (var g in _canvas.GetComponentsInChildren<GraphicRaycaster>()) g.enabled = true;
            _scan.rectTransform.localScale = Vector3.one;
            Show(_tab);
            // Wait for the opening input to be released so the same gamepad press cannot accept a job.
            StartCoroutine(FocusAfterOpen());
            _crt = StartCoroutine(PowerOn());
            Sfx.Play(SfxId.Beep, 0.35f, 0.02f);
        }

        IEnumerator FocusAfterOpen()
        {
            yield return null;
            while (_open && NexusInput.Primary.IsPressed()) yield return null;
            if (!_open || EventSystem.current == null) yield break;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(_canvas.transform)) yield break;
            var initial = _tab == Tab.Jobs ? (_starterJobButton != null ? _starterJobButton : _firstJobButton) : null;
            Focus(initial != null ? initial : _tabButtons[_tab]);
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(_canvas.transform))
                EventSystem.current.SetSelectedGameObject(null);
            if (_crt != null) StopCoroutine(_crt);
            if (isActiveAndEnabled && _canvas.gameObject.activeSelf) _crt = StartCoroutine(PowerOff());
            else _canvas.gameObject.SetActive(false);
            // While collapsing, the window must not take clicks.
            foreach (var g in _canvas.GetComponentsInChildren<GraphicRaycaster>()) g.enabled = false;
            var root = GameRoot.Instance;
            if (root != null)
            {
                root.UiCapturesInput = false;
                NexusInput.SetCursorFree(root.Shell != ShellState.Playing);
            }
        }

        void Update()
        {
            if (!_open) return;
            var root = GameRoot.Instance;
            if (root == null || root.Sim == null || root.Shell != ShellState.Playing) { Close(); return; }
            if (NexusInput.Pause.WasPressedThisFrame()) { Close(); return; }

            var s = root.Sim.State;
            _header.text = $"NEXUS OS 0.1  ·  {s.company.name}  ·  Tag {s.Day}, {s.HourOfDay:00}:{s.MinuteOfHour:00}  ·  Konto {Money.Format(s.company.moneyCents)}";
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_dirty || _refreshTimer <= 0f) Show(_tab);
        }

        void Show(Tab tab)
        {
            bool tabChanged = tab != _tab;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool hadContentFocus = selected != null && selected.transform.IsChildOf(_content);
            string selectedName = hadContentFocus ? selected.name : null;
            if (tabChanged)
            {
                var scroll = _content.GetComponentInParent<ScrollRect>();
                if (scroll != null) scroll.verticalNormalizedPosition = 1f;
                if (_open && _crt == null) StartCoroutine(FadeBody());
            }
            _tab = tab;
            _dirty = false;
            _refreshTimer = 5f; // deadlines and timers tick down
            foreach (var kv in _tabButtons)
                kv.Value.GetComponent<Image>().color = kv.Key == tab ? new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f) : new Color(1, 1, 1, 0.07f);
            _firstJobButton = _starterJobButton = null;
            UiKit.Clear(_content);
            var sim = GameRoot.Instance.Sim;
            switch (tab)
            {
                case Tab.Jobs: BuildJobs(sim); break;
                case Tab.Shop: BuildShop(sim); break;
                case Tab.Build: BuildExpansion(sim); break;
                case Tab.Staff: BuildStaff(sim); break;
                case Tab.Career: BuildCareer(sim); break;
                case Tab.Software: BuildSoftware(sim); break;
                case Tab.Market: BuildMarket(sim); break;
                case Tab.Bank: BuildBank(sim); break;
                case Tab.Company: BuildCompany(sim); break;
            }
            if (_open && hadContentFocus)
            {
                Button sameJob = null;
                if (!tabChanged && selectedName != null && selectedName.StartsWith("AcceptJob_"))
                    foreach (var b in _content.GetComponentsInChildren<Button>())
                        if (b.name == selectedName && b.interactable) { sameJob = b; break; }
                // Restore an offer by stable job ID, never by row number (offers may expire while focused).
                // Other rebuilt controls return to the tab, rather than selecting a different purchase.
                Focus(sameJob != null ? sameJob : _tabButtons[tab]);
            }
        }

        static void Focus(Button button)
        {
            if (button != null && button.interactable && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        // ------------------------------------------------------------------ rows

        RectTransform Row(float height)
        {
            var bg = UiKit.Panel(_content, "Row", new Color(1, 1, 1, 0.045f));
            UiKit.Size(bg, -1, height);
            var rt = bg.rectTransform;
            UiKit.HList(rt, 18, 16).childForceExpandHeight = true;
            return rt;
        }

        TextMeshProUGUI Text(Transform parent, string text, float size, Color color, float width = -1, float flex = -1)
        {
            var t = UiKit.Label(parent, "T", text, size, color);
            t.alignment = TextAlignmentOptions.MidlineLeft;
            UiKit.Size(t, width, -1, flex);
            return t;
        }

        void Section(string title)
        {
            var t = UiKit.Label(_content, "Section", title, 24, Palette.Accent, TextAlignmentOptions.BottomLeft, FontStyles.Bold | FontStyles.UpperCase);
            UiKit.Size(t, -1, 46);
        }

        void Note(string text)
        {
            text = NexusInput.Fill(text);
            var t = UiKit.Label(_content, "Note", text, 19, Palette.TextDim);
            UiKit.Size(t, -1, Mathf.Max(30, t.GetPreferredValues(text, 1370, 0).y + 6));
        }

        void BuildJobs(Simulation sim)
        {
            var s = sim.State;
            Section("Neue Anfragen");
            int offers = 0;
            foreach (var j in s.jobs)
            {
                if (j.status != JobStatus.Offered) continue;
                offers++;
                var model = sim.Content.Model(j.modelId);
                var row = Row(118);
                string tag = j.introductory ? $" <size=15><color={Palette.Rich(Palette.Accent)}>EINSTIEG</color></size>" :
                    j.regular ? $" <size=15><color={Palette.Rich(Palette.Money)}>STAMMKUNDE</color></size>" : "";
                Text(row, $"<b>{j.customer}</b>{tag}\n<color={Palette.Rich(Palette.TextDim)}>{model?.name}</color>\n<size=16>{Difficulty(j.difficulty)}</size>", 20, Palette.Text, 300);
                string intro = j.introductory ? "\n<size=16>Kein Einkauf nötig. Mehr Zeit zum Ausprobieren.</size>" : "";
                Text(row, $"<i>{j.symptom}</i>{intro}", 19, Palette.Text, -1, 1);
                Text(row, $"<color={Palette.Rich(Palette.Money)}><b>{Money.Format(j.budgetCents)}</b></color>\n<size=16>+{j.xpReward} XP\nläuft ab in {Hud.FormatDuration(j.offeredUntilMinute - s.minute)}</size>", 20, Palette.Text, 210);
                int id = j.id;
                var accept = UiKit.Button(row, "Annehmen", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.AcceptJob(id));
                    if (r.ok) Sfx.Play(SfxId.Confirm);
                    Show(Tab.Jobs);
                }, 180, 56, accent: true);
                accept.gameObject.name = "AcceptJob_" + id;
                var focusColors = accept.colors;
                focusColors.selectedColor = focusColors.highlightedColor;
                accept.colors = focusColors;
                if (_firstJobButton == null) _firstJobButton = accept;
                if (j.introductory && _starterJobButton == null) _starterJobButton = accept;
            }
            if (offers == 0) Note("Gerade keine Anfragen. Neue Kunden melden sich laufend – ein besserer Ruf bringt mehr Anfragen.");

            BuildContracts(sim);
            Section("Laufende Aufträge");
            int running = 0;
            foreach (var j in s.jobs)
            {
                if (j.status != JobStatus.Accepted && j.status != JobStatus.Repaired) continue;
                running++;
                var pc = s.Computer(j.computerId);
                string where = pc == null ? "Standort unbekannt" : pc.area == SpotArea.Intake ? "im Eingangsregal" :
                    pc.area == SpotArea.Workbench ? $"auf Werkbank {pc.spot + 1}" :
                    pc.area == SpotArea.Carried ? (pc.carriedBy < 0 ? "wartet auf freien Platz im Eingangsregal" : "wird getragen") : "im Abholregal";
                string status = j.status == JobStatus.Repaired
                    ? $"<color={Palette.Rich(Palette.Money)}>Repariert – ins Abholregal stellen</color>"
                    : "In Arbeit";
                long left = j.deadlineMinute - s.minute;
                var row = Row(92);
                Text(row, $"<b>{j.customer}</b>\n<color={Palette.Rich(Palette.TextDim)}>{sim.Content.Model(j.modelId)?.name}</color>", 20, Palette.Text, 300);
                Text(row, $"{status}\n<color={Palette.Rich(Palette.TextDim)}>Gerät {where} · Kundenangabe: {j.symptom}</color>", 18, Palette.Text, -1, 1);
                Text(row, $"Frist\n<color={(left < 120 ? Palette.Rich(Palette.Warning) : Palette.Rich(Palette.Text))}><b>{Hud.FormatDuration(left)}</b></color>", 20, Palette.Text, 200);
            }
            if (running == 0) Note("Keine laufenden Aufträge. Nimm oben eine Anfrage an – das Gerät landet im Eingangsregal neben dem Tor.");

            Section("So funktioniert's");
            Note("1. Auftrag annehmen und PC zur Werkbank tragen.  2. Am Gehäuse [{F}] für die Diagnose halten.  " +
                 "3. Hardware: [{E}] am Gehäuse und an den Teilen halten. Software: Tastatur an der Werkbank benutzen.  " +
                 "4. Gehäuse schließen, Netzschalter drücken.  5. PC ins Abholregal stellen und bezahlt werden.");
        }

        static string Difficulty(int d) => d <= 1 ? "Schwierigkeit: leicht" : d == 2 ? "Schwierigkeit: mittel" : "Schwierigkeit: schwer";

        void BuildShop(Simulation sim)
        {
            var s = sim.State;
            Section("Werkzeug");
            foreach (var t in sim.Content.tools)
            {
                bool owned = sim.HasTool(t.kind);
                var row = Row(70);
                Text(row, $"<b>{t.name}</b>", 20, Palette.Text, 320);
                Text(row, t.description, 18, Palette.TextDim, -1, 1);
                Text(row, Money.Format(t.priceCents), 20, Palette.Money, 140);
                string id = t.id;
                var b = UiKit.Button(row, owned ? "Vorhanden" : "Kaufen", () => { Buy(id); }, 180, 48, accent: !owned);
                b.interactable = !owned;
            }

            Note($"Teilepreise ändern sich jeden Morgen um 08:00. Gebrauchte Teile kosten {Balance.UsedPricePercent} % – etwa jedes {100 / Balance.UsedDefectChancePercent}. ist aber defekt, " +
                 "und das merkst du erst im PC (Diagnose-Stick oder Funktionstest).");
            foreach (PartType type in System.Enum.GetValues(typeof(PartType)))
            {
                int market = sim.MarketPercent(type);
                int trend = sim.MarketTrend(type);
                string trendText = trend == 0 ? "unverändert" : trend > 0 ? $"+{trend} % seit gestern" : $"{trend} % seit gestern";
                Color trendColor = trend > 0 ? Palette.Warning : trend < 0 ? Palette.Money : Palette.TextDim;
                Section($"{PartTypeNames.German(type)}   <size=18><color={Palette.Rich(Palette.TextDim)}>Marktpreis {market} %</color>  <color={Palette.Rich(trendColor)}>{trendText}</color></size>");
                foreach (var p in sim.Content.parts)
                {
                    if (p.type != type) continue;
                    int have = 0;
                    foreach (var i in s.inventory) if (i.defId == p.id && !i.KnownDefective) have++;
                    var row = Row(62);
                    Text(row, $"<b>{p.name}</b>", 20, Palette.Text, -1, 1);
                    string gen = type == PartType.Cpu || type == PartType.Ram ? $"Generation {p.tier} (muss zum Mainboard passen)" : $"Klasse {p.tier}";
                    Text(row, gen, 17, Palette.TextDim, 270);
                    Text(row, have > 0 ? $"im Lager: {have}" : "", 17, Palette.Accent, 120);
                    long price = sim.MarketPrice(p);
                    long used = sim.UsedPrice(p);
                    string id = p.id;
                    var b = UiKit.Button(row, $"Neu {Money.Format(price)}", () => Buy(id), 180, 44, accent: true);
                    b.interactable = s.company.moneyCents >= price;
                    var u = UiKit.Button(row, $"Gebraucht {Money.Format(used)}", () => BuyUsed(id), 250, 44);
                    u.interactable = s.company.moneyCents >= used;
                }
            }
        }

        void BuyUsed(string defId)
        {
            var r = GameRoot.Instance.Execute(Command.BuyUsed(defId));
            if (r.ok) Sfx.Play(SfxId.Confirm);
            Show(Tab.Shop);
        }

        void BuildExpansion(Simulation sim)
        {
            var s = sim.State;
            var c = s.company;
            string req(bool ok, string t) => $"<color={Palette.Rich(ok ? Palette.Money : Palette.Warning)}>{(ok ? "■" : "□")} {t}</color>";

            Section("Gebäude");
            if (c.garageLevel >= 3)
            {
                Note($"<b>Garage mit Anbau</b> – Büro und Serverraum hinter der Garage (Tür in der Rückwand). Miete {Money.Format(c.rentCents)} alle {Balance.RentIntervalDays} Tage. " +
                     "Weitere Gebäude kommen in einer späteren Phase.");
            }
            else
            {
                bool annex = c.garageLevel == 2;
                long cost = annex ? Balance.AnnexCostCents : Balance.GarageUpgradeCostCents;
                int lvl = annex ? Balance.AnnexMinLevel : Balance.GarageUpgradeMinLevel;
                int rep = annex ? Balance.AnnexMinReputation : Balance.GarageUpgradeMinReputation;
                var up = Row(140);
                string what = annex
                    ? $"<b>Anbau: Büro und Serverraum</b>\n{Balance.AnnexCellsX}×{Balance.AnnexCellsZ} m zum freien Einrichten, mit Glasfaser-Router und eigenem Stromkreis. Danach kostet die Miete {Money.Format(Balance.AnnexRentCents)}."
                    : $"<b>Garage renovieren</b>\nNeues LED-Licht statt der flackernden Glühbirne, frische Wände und eine zweite Werkbank. Danach kostet die Miete {Money.Format(Balance.RenovatedRentCents)}.";
                Text(up, what + "\n" +
                         $"{req(c.moneyCents >= cost, Money.Format(cost))}   {req(c.level >= lvl, "Firmenlevel " + lvl)}   " +
                         $"{req(c.reputation >= rep, "Ruf " + rep)}   {req(c.debtCents == 0, "keine Schulden")}", 19, Palette.Text, -1, 1);
                UiKit.Button(up, annex ? "Anbau bauen" : "Renovieren", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.UpgradeGarage());
                    if (r.ok) Close();
                    else Show(Tab.Build);
                }, 220, 56, accent: true);
            }
            // Delivery drone (phase 6)
            var drone = Row(110);
            if (c.dronePad)
                Text(drone, "<b>Lieferdrohne</b>  <size=16><color=" + Palette.Rich(Palette.Money) + ">startklar</color></size>\n<size=17><color=" + Palette.Rich(Palette.TextDim) +
                            $">Fernkunden aus ganz Österreich: Die Drohne holt ihre Geräte ab und bringt sie zurück. Sie zahlen {Balance.RemoteBudgetBonusPercent} % mehr.</color></size>", 20, Palette.Text, -1, 1);
            else
            {
                Text(drone, "<b>Lieferdrohne mit Landeplatz</b>\n<size=17><color=" + Palette.Rich(Palette.TextDim) +
                            $">Ein Landeplatz vor dem Garagentor. Bringt Fernkunden, die {Balance.RemoteBudgetBonusPercent} % mehr zahlen – die Drohne holt und bringt ihre Geräte.</color></size>\n" +
                            $"{req(c.moneyCents >= Balance.DronePadCostCents, Money.Format(Balance.DronePadCostCents))}   {req(c.level >= Balance.DronePadMinLevel, "Firmenlevel " + Balance.DronePadMinLevel)}", 19, Palette.Text, -1, 1);
                var db = UiKit.Button(drone, "Kaufen", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.BuyDronePad());
                    if (r.ok) Close();
                    else Show(Tab.Build);
                }, 220, 56, accent: true);
                db.interactable = c.moneyCents >= Balance.DronePadCostCents && c.level >= Balance.DronePadMinLevel;
            }

            if (!sim.HasAnnex)
            {
                Note("Möbel frei platzieren, Server-Racks, Switches und Server gibt es mit dem Anbau.");
                return;
            }

            Section("Einrichtung");
            Note("Möbel kaufst du hier und stellst sie im Anbau auf: Den Boden anschauen, [{R}] dreht, [{E}] stellt auf, [{F}] bricht ab. " +
                 $"Der Durchgang zur Garage bleibt frei. Abbauen bringt {Balance.FurnitureRefundPercent} % zurück.");
            foreach (var f in sim.Content.furniture)
            {
                int placed = 0;
                foreach (var pf in s.facility.furniture) if (pf.defId == f.id) placed++;
                var row = Row(80);
                string extra = f.coolingWatts > 0 ? $" · kühlt {f.coolingWatts} W · {f.watts} W Strom" : f.watts > 0 ? $" · {f.watts} W Strom" : "";
                if (c.level < f.minLevel) extra += $" · <color={Palette.Rich(Palette.Warning)}>ab Level {f.minLevel}</color>";
                Text(row, $"<b>{f.name}</b>  <size=16><color={Palette.Rich(Palette.TextDim)}>{f.sizeX}×{f.sizeZ} m{extra}{(placed > 0 ? $" · aufgestellt: {placed}" : "")}</color></size>\n<size=17><color={Palette.Rich(Palette.TextDim)}>{f.description}</color></size>", 20, Palette.Text, -1, 1);
                Text(row, Money.Format(f.priceCents), 20, Palette.Money, 130);
                string id = f.id;
                bool can = c.moneyCents >= f.priceCents && c.level >= f.minLevel;
                var b = UiKit.Button(row, "Platzieren", () =>
                {
                    Close();
                    BuildModeController.Instance?.Begin(id);
                }, 200, 48, accent: can);
                b.interactable = can;
            }

            Section("Netzwerk & Server");
            Note("Gekaufte Geräte liegen im Inventar. Am Rack: freien Einschub anschauen, [{E}] Server bzw. [{F}] Switch einbauen. " +
                 $"Dann ein Patchkabel ({Money.Format(Balance.CableCostCents)}) vom Gerät zum Glasfaser-Router an der Wand stecken – oder über einen Switch, wenn die {Balance.RouterPorts} Router-Ports nicht reichen.");
            foreach (var d in sim.Content.devices)
            {
                int stock = 0;
                foreach (var i in s.inventory) if (i.defId == d.id) stock++;
                var row = Row(80);
                string income = d.kind == DeviceKind.Server ? $" · {Money.Format(d.incomeCentsPerHour)}/h" : $" · {d.ports} Ports";
                string lvl = c.level < d.minLevel ? $" · <color={Palette.Rich(Palette.Warning)}>ab Level {d.minLevel}</color>" : "";
                Text(row, $"<b>{d.name}</b>  <size=16><color={Palette.Rich(Palette.TextDim)}>{sim.DeviceWatts(d)} W{income}{lvl}{(stock > 0 ? $" · im Lager: {stock}" : "")}</color></size>\n<size=17><color={Palette.Rich(Palette.TextDim)}>{d.description}</color></size>", 20, Palette.Text, -1, 1);
                Text(row, Money.Format(d.priceCents), 20, Palette.Money, 130);
                string id = d.id;
                var b = UiKit.Button(row, "Kaufen", () => Buy(id, Tab.Build), 200, 48, accent: true);
                b.interactable = c.moneyCents >= d.priceCents && c.level >= d.minLevel;
            }

            Section("Serverraum");
            var f2 = s.facility;
            int load = sim.PowerLoad, cap = sim.CircuitCapacity;
            long energyDay = (long)load * 24 * Balance.EnergyCentsPerKwh / 1000;
            var power = Row(110);
            Text(power, $"Stromkreis: <b>{load} W</b> von {cap} W{(f2.breakerTripped ? $"  <color={Palette.Rich(Palette.Warning)}>SICHERUNG AUSGELÖST – am Sicherungskasten wieder einschalten</color>" : "")}\n" +
                        $"Hosting: <color={Palette.Rich(Palette.Money)}>{Money.Format(sim.HostingIncomePerHour)}/h</color> · Strom etwa {Money.Format(energyDay)}/Tag ({Balance.EnergyCentsPerKwh} ct/kWh, morgens abgerechnet) · " +
                        $"bisher verdient: {Money.Format(f2.hostingEarnedCents)}", 19, Palette.Text, -1, 1);
            int next = f2.circuitLevel + 1;
            bool more = next < Balance.CircuitWatts.Length;
            var up2 = UiKit.Button(power, more ? $"Auf {Balance.CircuitWatts[next]} W ({Money.Format(Balance.CircuitUpgradeCents[next])})" : "Maximum", () =>
            {
                var r = GameRoot.Instance.Execute(Command.UpgradeCircuit());
                if (r.ok) Sfx.Play(SfxId.Confirm);
                Show(Tab.Build);
            }, 330, 56, accent: more);
            up2.interactable = more && c.moneyCents >= Balance.CircuitUpgradeCents[next];

            // Climate (phase 6)
            var climate = Row(96);
            float temp = f2.roomTempC;
            Color tc = temp >= Balance.ThrottleTempC ? Palette.Warning : temp >= 30f ? new Color(1f, 0.8f, 0.3f) : Palette.Money;
            string climateState = f2.overheated ? $"<color={Palette.Rich(Palette.Warning)}>NOTABSCHALTUNG – Server aus bis unter {Balance.RestartTempC:0} °C</color>"
                : f2.throttled ? $"<color={Palette.Rich(Palette.Warning)}>gedrosselt: Hosting nur {Balance.ThrottleIncomePercent} %</color>"
                : "normal";
            Text(climate, $"Raumtemperatur: <color={Palette.Rich(tc)}><b>{temp:0.0} °C</b></color> (Ziel {sim.TargetTempC:0} °C) · {climateState}\n" +
                          $"<size=17><color={Palette.Rich(Palette.TextDim)}>Abwärme {sim.HeatWatts} W, Kühlung {sim.CoolingWatts} W. Ab {Balance.ThrottleTempC:0} °C drosseln die Server, ab {Balance.ShutdownTempC:0} °C schalten sie ab. " +
                          $"Hitze lässt die Hardware schneller verschleißen.</color></size>", 19, Palette.Text, -1, 1);

            if (f2.devices.Count == 0) Note("Noch keine Geräte eingebaut.");
            foreach (var d in f2.devices)
            {
                var def = sim.Content.Device(d.defId);
                string reason = sim.OfflineReason(d);
                string state = reason == null ? $"<color={Palette.Rich(Palette.Money)}>ONLINE</color>" : $"<color={Palette.Rich(Palette.Warning)}>OFFLINE</color> – {reason}";
                long cost = sim.ServiceCost(d);
                var row = Row(56);
                Text(row, $"{def?.name} · Einschub {d.slot + 1} · {state}", 18, Palette.Text, -1, 1);
                Text(row, $"Zustand {Bar(d.health, 8)} {d.health:0} %", 17, d.health < 60f ? Palette.Warning : Palette.TextDim, 250);
                if (cost <= 0) continue;
                int uid = d.uid;
                var b = UiKit.Button(row, d.failed ? $"Reparieren {Money.Format(cost)}" : $"Warten {Money.Format(cost)}", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.ServiceDevice(uid));
                    if (r.ok) Sfx.Play(SfxId.Confirm);
                    Show(Tab.Build);
                }, 230, 44, accent: d.failed);
                b.interactable = c.moneyCents >= cost;
            }
            if (sim.HasRobot) Note($"Wartungsroboter: {RobotController.StatusText()}. Er repariert defekte Server und wartet alle unter {Balance.RobotServiceBelowHealth:0} % zum halben Teilepreis.");
        }

        static string Bar(float value, int width = 10)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(value / 100f * width), 0, width);
            return new string('█', n) + "<color=#FFFFFF30>" + new string('█', width - n) + "</color>";
        }

        static string Stars(int skill) => new string('■', skill) + "<color=#FFFFFF40>" + new string('■', Balance.MaxSkill - skill) + "</color>";

        void StaffAction(Command cmd)
        {
            var r = GameRoot.Instance.Execute(cmd);
            if (r.ok) Sfx.Play(SfxId.Confirm);
            Show(Tab.Staff);
        }

        void BuildStaff(Simulation sim)
        {
            var s = sim.State;
            if (!sim.StaffUnlocked)
            {
                Section("Personal");
                Note($"Ab Firmenlevel {Balance.StaffMinLevel} melden sich Bewerber. Techniker brauchen eine eigene Werkbank – " +
                     "die zweite gibt es mit der Garagen-Renovierung. Eine Werkbank bleibt immer für dich.");
                return;
            }

            Section($"Team ({s.employees.Count})");
            if (s.employees.Count == 0) Note("Noch niemand eingestellt. Techniker holen sich angenommene Aufträge aus dem Eingangsregal, reparieren sie an ihrer Werkbank und stellen sie ins Abholregal.");
            long payroll = 0;
            foreach (var e in s.employees)
            {
                payroll += e.salaryCents;
                var row = Row(132);
                var who = Text(row, $"<b>{e.name}</b>\n<color={Palette.Rich(Palette.Accent)}>{Simulation.RoleName(e.role)} · {Balance.Ranks[e.rank]}</color>\n" +
                                    $"<color={Palette.Rich(Palette.TextDim)}>{(e.role == EmployeeRole.Technician ? $"Werkbank {e.bench + 1} · " : "")}{e.jobsDone} Aufträge</color>", 19, Palette.Text, 270);
                Color mood = e.motivation >= 50 ? Palette.Money : e.motivation >= 25 ? Palette.Warning : new Color(1f, 0.35f, 0.3f);
                Text(row, $"Können {Stars(e.skill)}   Tempo {e.speedPercent} %\n" +
                          $"Motivation <color={Palette.Rich(mood)}>{Bar(e.motivation)}</color> {(int)e.motivation}\n" +
                          $"Müdigkeit {Bar(e.fatigue)} {(int)e.fatigue}\n" +
                          $"<color={Palette.Rich(Palette.TextDim)}>{Simulation.StatusText(e)} · Erfahrung {e.xp}/{sim.StaffXpForNextRank(e)} · {Money.Format(e.salaryCents)}/Tag</color>", 17, Palette.Text, -1, 1);
                var buttons = UiKit.Rect(row, "Buttons");
                UiKit.VList(buttons, 6, 0, TextAnchor.MiddleCenter);
                UiKit.Size(buttons, 230, -1);
                int id = e.id;
                bool canTrain = e.skill < Balance.MaxSkill && e.status != EmployeeStatus.Training && e.computerId == 0;
                var t = UiKit.Button(buttons, e.skill < Balance.MaxSkill ? $"Schulung {Money.Format(sim.TrainingCost(e))}" : "Ausgelernt",
                    () => StaffAction(Command.Train(id)), 230, 36, accent: canTrain && s.company.moneyCents >= sim.TrainingCost(e));
                t.interactable = canTrain;
                bool canPromote = sim.CanPromote(e, out _);
                var p = UiKit.Button(buttons, e.rank + 1 < Balance.Ranks.Length ? $"Befördern: {Balance.Ranks[e.rank + 1]}" : "Höchste Stufe",
                    () => StaffAction(Command.Promote(id)), 230, 36, accent: canPromote);
                p.interactable = canPromote;
                UiKit.Button(buttons, "Entlassen", () => StaffAction(Command.Fire(id)), 230, 36);
                foreach (var label in buttons.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) label.fontSize = 17;
            }
            if (payroll > 0) Note($"Gehälter zusammen: {Money.Format(payroll)} pro Tag, abgebucht um 08:00. Arbeitszeit {Balance.WorkStartHour}–{Balance.WorkEndHour} Uhr. " +
                                  "Bleibt das Gehalt aus, wird es eine Schuld wie die Miete und die Stimmung kippt. Bei Motivation 0 wird gekündigt.");

            Section("Bewerbungen von heute");
            if (s.applicants.Count == 0) Note("Heute keine Bewerbungen. Morgen früh kommen neue.");
            foreach (var a in s.applicants)
            {
                bool ok = sim.CanHire(a, out string reason);
                var row = Row(96);
                Text(row, $"<b>{a.name}</b>\n<color={Palette.Rich(Palette.Accent)}>{Simulation.RoleName(a.role)}</color>", 19, Palette.Text, 270);
                string what = a.role == EmployeeRole.ServerAdmin
                    ? $"Schaltet nach Überlast die Sicherung wieder ein (baut notfalls Server aus), +{Balance.AdminHostingBonusPercent} % Hosting, -{Balance.AdminEnergySavingPercent} % Strom."
                    : a.role == EmployeeRole.Developer
                    ? $"Programmiert am Entwickler-Arbeitsplatz eure Software – etwa {sim.DevPointsPerHour(a):0} Punkte pro Arbeitsstunde."
                    : "Repariert angenommene Aufträge selbstständig an der eigenen Werkbank.";
                Text(row, $"Können {Stars(a.skill)}   Tempo {a.speedPercent} %   Motivation {(int)a.motivation}\n<color={Palette.Rich(Palette.TextDim)}>{what}</color>\n" +
                          $"<color={Palette.Rich(ok ? Palette.TextDim : Palette.Warning)}>{(ok ? "Kann sofort anfangen" : reason)}</color>", 17, Palette.Text, -1, 1);
                Text(row, $"<b>{Money.Format(a.salaryCents)}</b>\n<color={Palette.Rich(Palette.TextDim)}>pro Tag</color>", 22, Palette.Money, 130);
                int id = a.id;
                var b = UiKit.Button(row, "Einstellen", () => StaffAction(Command.Hire(id)), 190, 56, accent: ok);
                b.interactable = ok;
            }
        }

        void BuildCareer(Simulation sim)
        {
            var c = sim.State.company;
            Section("Karriere & XP-Shop");
            Note($"<b><color={Palette.Rich(Palette.Accent)}>{sim.XpAvailable} XP frei</color></b> von {c.xp} verdienten XP. Freischaltungen sind dauerhaft und " +
                 "senken dein Level nicht. Die dritte Stufe ist ein Meister-Zweig – den gibt es nur in einem Zweig: Das ist deine Spezialisierung.");
            foreach (PerkBranch branch in System.Enum.GetValues(typeof(PerkBranch)))
            {
                Section(Perks.BranchName(branch));
                foreach (var p in Perks.All)
                {
                    if (p.branch != branch) continue;
                    bool owned = sim.HasPerk(p.id);
                    bool ok = sim.CanBuyPerk(p, out string reason);
                    var row = Row(96);
                    string tier = p.tier == 3 ? "MEISTER" : $"STUFE {p.tier}";
                    Text(row, $"<b>{p.name}</b>\n<size=15><color={Palette.Rich(p.tier == 3 ? Palette.Warning : Palette.Accent)}>{tier}</color></size>",
                        20, owned ? Palette.Money : Palette.Text, 250);
                    Text(row, $"{p.effect}\n<size=16><color={Palette.Rich(owned ? Palette.Money : ok ? Palette.TextDim : Palette.Warning)}>{(owned ? "Freigeschaltet" : ok ? "Verfügbar" : reason)}</color></size>",
                        18, Palette.Text, -1, 1);
                    string cost = $"<b>{p.xpCost} XP</b>" + (p.moneyCents > 0 ? $"\n<size=16>+ {Money.Format(p.moneyCents)}</size>" : "") + $"\n<size=15><color={Palette.Rich(Palette.TextDim)}>ab Level {p.minLevel}</color></size>";
                    Text(row, cost, 20, Palette.Accent, 130);
                    string id = p.id;
                    var b = UiKit.Button(row, owned ? "Aktiv" : "Freischalten", () =>
                    {
                        var r = GameRoot.Instance.Execute(Command.BuyPerk(id));
                        if (r.ok) Sfx.Play(SfxId.LevelUp, 0.8f);
                        Show(Tab.Career);
                    }, 180, 56, accent: ok);
                    b.interactable = ok;
                }
            }
        }

        static string Sla(HostingContract k) =>
            k.slaPercent > 0 ? $"  <size=15><color={Palette.Rich(Palette.Warning)}>SLA {k.slaPercent} %</color></size>" : "";

        void SoftwareAction(Command cmd)
        {
            var r = GameRoot.Instance.Execute(cmd);
            if (r.ok) Sfx.Play(SfxId.Confirm);
            Show(Tab.Software);
        }

        void BuildSoftware(Simulation sim)
        {
            var s = sim.State;
            var sw = s.software;
            var c = s.company;
            string dim(string t) => $"<color={Palette.Rich(Palette.TextDim)}>{t}</color>";

            BuildWebJobs(sim);
            Section("Entwicklerteam");
            int desks = sim.DevDesks.Count, devs = sim.DeveloperCount;
            var team = Row(96);
            string task = sw.hasTask
                ? $"Arbeitet an: <b>{sim.TaskName(sw.task)}</b>  {Bar(sw.task.progress / Mathf.Max(1f, sw.task.required) * 100f, 12)} {(int)(sw.task.progress / Mathf.Max(1f, sw.task.required) * 100)} %" +
                  (sim.TeamPointsPerHour > 0 ? dim($"  · noch etwa {Mathf.CeilToInt((sw.task.required - sw.task.progress) / sim.TeamPointsPerHour)} Arbeitsstunden") : "")
                : "Das Team hat gerade kein Projekt.";
            Text(team, $"{devs} Entwickler · {desks} Arbeitsplätze · {sim.TeamPointsPerHour:0} Punkte pro Arbeitsstunde (8–20 Uhr)\n{task}", 19, Palette.Text, -1, 1);
            if (devs == 0)
                Note("So geht's: Im Ausbau einen <b>Entwickler-Arbeitsplatz</b> aufstellen (ab Level 6), dann unter Personal einen <b>Entwickler</b> einstellen. Bewerber kommen jeden Morgen.");

            Section("Produkte");
            Note("Ein Projekt nach dem anderen. Fertige Produkte verkaufen sich jeden Morgen – Tag für Tag etwas weniger, bis ein Update kommt.");
            foreach (var def in SoftwareCatalog.Products)
            {
                if (def.antiCheat) continue;
                var p = sim.Product(def.id);
                var row = Row(84);
                string info = p != null
                    ? $"Version {p.version}.0 · Qualität {p.quality} % · heute etwa <color={Palette.Rich(Palette.Money)}>{Money.Format(sim.DailySales(p))}/Tag</color> · bisher {Money.Format(p.earnedCents)}"
                    : $"{def.devPoints} Punkte Arbeit · bis zu {Money.Format(def.baseDailyCents)} pro Tag" + (c.level < def.minLevel ? $" · <color={Palette.Rich(Palette.Warning)}>ab Level {def.minLevel}</color>" : "");
                Text(row, $"<b>{def.name}</b>\n<size=16>{dim(def.description)}</size>\n<size=16>{info}</size>", 19, Palette.Text, -1, 1);
                long cost = p != null ? sim.UpdateCost(def) : def.costCents;
                string id = def.id;
                var b = UiKit.Button(row, p != null ? $"Update {Money.Format(cost)}" : $"Entwickeln {Money.Format(cost)}", () => SoftwareAction(Command.StartSoftware(id)), 260, 52, accent: p == null);
                b.interactable = !sw.hasTask && devs > 0 && c.level >= def.minLevel && c.moneyCents >= cost;
            }
            var ai = sim.Product(SoftwareCatalog.NexusAi);
            if (ai != null)
            {
                var row = Row(64);
                Text(row, $"<b>{SoftwareCatalog.AiProduct.name}</b>  <size=15><color={Palette.Rich(Palette.Accent)}>AUS DEM KI-LABOR</color></size>\n" +
                          $"<size=16>heute etwa <color={Palette.Rich(Palette.Money)}>{Money.Format(sim.DailySales(ai))}/Tag</color> · bisher {Money.Format(ai.earnedCents)}</size>", 19, Palette.Text, -1, 1);
            }

            BuildGuard(sim, devs);
            BuildAiLab(sim);
        }

        void BuildGuard(Simulation sim, int devs)
        {
            var sw = sim.State.software;
            var def = SoftwareCatalog.Get(SoftwareCatalog.Guard);
            Section("NEXUS Guard – Anti-Cheat");
            if (sim.Product(SoftwareCatalog.Guard) == null)
            {
                var row = Row(100);
                Text(row, $"<b>{def.name}</b>\n<size=16><color={Palette.Rich(Palette.TextDim)}>{def.description}</color></size>\n<size=16>{def.devPoints} Punkte Arbeit" +
                          (sim.State.company.level < def.minLevel ? $" · <color={Palette.Rich(Palette.Warning)}>ab Level {def.minLevel}</color>" : "") + "</size>", 19, Palette.Text, -1, 1);
                var b = UiKit.Button(row, $"Entwickeln {Money.Format(def.costCents)}", () => SoftwareAction(Command.StartSoftware(def.id)), 260, 52, accent: true);
                b.interactable = !sw.hasTask && devs > 0 && sim.State.company.level >= def.minLevel && sim.State.company.moneyCents >= def.costCents;
                return;
            }

            float eff = sim.GuardEffectiveDetection;
            Color ec = eff >= 75f ? Palette.Money : eff >= 60f ? new Color(1f, 0.8f, 0.3f) : Palette.Warning;
            var stat = Row(110);
            Text(stat, $"Geschätzte Erkennungsrate: <color={Palette.Rich(ec)}><b>{eff:0} %</b></color> (Signaturen {sw.detection:0} %, möglich bis {sim.GuardCap} %) · " +
                       $"Fehlalarme bisher: {sw.falsePositives}\n<size=16><color={Palette.Rich(Palette.TextDim)}>Ehrlich gesagt: Kein Anti-Cheat erkennt alles. Die Rate ist eine Schätzung aus Testläufen und sinkt jeden Tag, " +
                       "weil Cheat-Entwickler ihre Programme anpassen. NEXUS Guard prüft nur Spielserver-Daten, nicht die PCs der Spieler.</color></size>", 19, Palette.Text, -1, 1);

            var strict = Row(64);
            Text(strict, $"Einstellung: <b>{SoftwareCatalog.StrictnessNames[sw.strictness]}</b>\n<size=16><color={Palette.Rich(Palette.TextDim)}>Strenger = mehr Cheater erwischt (+{Balance.StrictnessDetectionBonus} % je Stufe), aber mehr ehrliche Spieler gesperrt.</color></size>", 18, Palette.Text, -1, 1);
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                UiKit.Button(strict, SoftwareCatalog.StrictnessNames[i], () => SoftwareAction(Command.SetStrictness(level)), 185, 48, accent: sw.strictness == i);
            }

            var work = Row(64);
            Text(work, $"<size=17>Neue Signaturen: +{Balance.GuardSignatureGain} % ({Balance.GuardSignaturePoints} Punkte) · " +
                       (sw.heuristicLevel < Balance.GuardHeuristicPoints.Length ? $"Verhaltens-Erkennung: Obergrenze +8 % ({Balance.GuardHeuristicPoints[sw.heuristicLevel]} Punkte)" : "Verhaltens-Erkennung ausgereizt") + "</size>", 18, Palette.Text, -1, 1);
            var bs = UiKit.Button(work, "Signaturen", () => SoftwareAction(Command.StartGuardTask(0)), 180, 48, accent: true);
            bs.interactable = !sw.hasTask && devs > 0;
            var bh = UiKit.Button(work, "Erkennung", () => SoftwareAction(Command.StartGuardTask(1)), 180, 48);
            bh.interactable = !sw.hasTask && devs > 0 && sw.heuristicLevel < Balance.GuardHeuristicPoints.Length;

            foreach (var k in sw.clients)
            {
                var row = Row(56);
                Text(row, $"<b>{k.studio}</b>  <size=16><color={Palette.Rich(Palette.TextDim)}>{k.players / 1000}k Spieler</color></size>", 18, Palette.Text, 380);
                Text(row, $"Zufriedenheit {Bar(k.satisfaction, 8)} {k.satisfaction} %", 17, k.satisfaction < 40 ? Palette.Warning : Palette.TextDim, -1, 1);
                Text(row, $"{Money.Format(k.feePerDayCents)}/Tag", 19, Palette.Money, 150);
            }
            foreach (var o in sw.offers)
            {
                var row = Row(56);
                Text(row, $"<b>{o.studio}</b>  <size=15><color={Palette.Rich(Palette.Accent)}>ANFRAGE</color></size>  <size=16><color={Palette.Rich(Palette.TextDim)}>{o.players / 1000}k Spieler</color></size>", 18, Palette.Text, -1, 1);
                Text(row, $"{Money.Format(o.feePerDayCents)}/Tag", 19, Palette.Money, 150);
                int id = o.id;
                UiKit.Button(row, "Lizenz geben", () => SoftwareAction(Command.AcceptGuardClient(id)), 200, 46, accent: true);
            }
            if (sw.clients.Count == 0 && sw.offers.Count == 0) Note("Studios fragen jeden Morgen an, solange die Erkennungsrate über 55 % liegt.");
        }

        void BuildAiLab(Simulation sim)
        {
            var sw = sim.State.software;
            Section("KI-Labor");
            int clusters = sim.GpuClusters;
            var r = sim.NextResearch;
            var head = Row(80);
            Text(head, $"{clusters} GPU-Cluster · {sim.ResearchPerHour} Forschungspunkte pro Stunde (rund um die Uhr)\n<size=16><color={Palette.Rich(Palette.TextDim)}>" +
                       "GPU-Cluster stellst du im Ausbau auf (ab Level 9). Sie brauchen viel Strom und erzeugen viel Abwärme – ohne Kühlung rechnen sie bei Notabschaltung nicht.</color></size>", 19, Palette.Text, -1, 1);
            if (r != null)
            {
                var b = UiKit.Button(head, sw.researching ? "Läuft" : $"Starten {Money.Format(r.costCents)}", () => SoftwareAction(Command.StartResearch()), 240, 52, accent: !sw.researching);
                b.interactable = !sw.researching && clusters > 0 && sim.State.company.moneyCents >= r.costCents;
            }
            for (int i = 0; i < SoftwareCatalog.Research.Length; i++)
            {
                var d = SoftwareCatalog.Research[i];
                bool done = i < sw.researchIndex, current = i == sw.researchIndex;
                string state = done ? $"<color={Palette.Rich(Palette.Money)}>■ erforscht</color>"
                    : current && sw.researching ? $"{Bar(sw.researchPoints / d.points * 100f, 10)} {sw.researchPoints:0}/{d.points}"
                    : current ? $"{d.points} Punkte · {Money.Format(d.costCents)}"
                    : $"<color={Palette.Rich(Palette.TextDim)}>gesperrt</color>";
                var row = Row(62);
                Text(row, $"<b>{i + 1}. {d.name}</b>\n<size=16><color={Palette.Rich(Palette.TextDim)}>{d.description}</color></size>", 18, done || current ? Palette.Text : Palette.TextDim, -1, 1);
                Text(row, state, 17, Palette.Text, 300);
            }
        }

        static string HostingCapacityText(Simulation sim)
        {
            int free = sim.FreeHostingServers;
            return $"Server: {sim.OnlineServerCount} online · {sim.ReservedServers} vermietet · " +
                   $"{sim.MarketReservedServers} für Ausschreibungen gebunden · {System.Math.Max(0, free)} frei" +
                   (free < 0 ? $" · {Col($"FEHLEN: {-free}", Palette.Warning)}" : "") + ".";
        }

        void BuildContracts(Simulation sim)
        {
            var s = sim.State;
            if (!sim.HasPerk(Perks.HostingContracts)) return;
            Section("Hosting-Verträge");
            int free = sim.FreeHostingServers;
            Note(HostingCapacityText(sim));
            Note("Bezahlt wird jeden Morgen nach Verfügbarkeit; " +
                 "mehr als 2 Stunden Ausfall am Tag kosten Ruf. Wer bis zum Ende 95 % schafft, bekommt XP und Ruf.");
            foreach (var k in s.contracts)
            {
                var row = Row(80);
                int hours = k.hoursUp + k.hoursDown;
                string state = k.down ? $"<color={Palette.Rich(Palette.Warning)}>AUSFALL – Server nicht erreichbar</color>" : $"<color={Palette.Rich(Palette.Money)}>läuft</color>";
                Text(row, $"<b>{k.customer}</b>{Sla(k)}\n<size=16><color={Palette.Rich(Palette.TextDim)}>{k.servers} Server · noch {k.daysLeft} Tag(e)</color></size>", 19, Palette.Text, 330);
                Text(row, $"{state}\n<size=16><color={Palette.Rich(Palette.TextDim)}>heute {k.hoursUp}/{hours} h verfügbar</color></size>", 18, Palette.Text, -1, 1);
                Text(row, $"<b>{Money.Format(k.payPerDayCents)}</b>\n<size=15><color={Palette.Rich(Palette.TextDim)}>pro Tag</color></size>", 20, Palette.Money, 150);
            }
            foreach (var k in s.contractOffers)
            {
                var row = Row(80);
                bool ok = free >= k.servers;
                Text(row, $"<b>{k.customer}</b>  <size=15><color={Palette.Rich(Palette.Accent)}>ANGEBOT</color></size>{Sla(k)}\n<size=16><color={Palette.Rich(Palette.TextDim)}>{k.servers} Server für {k.days} Tage" +
                          (k.slaPercent > 0 ? $" · Strafe {Money.Format(k.penaltyPerHourCents)} pro Ausfallstunde" : "") + "</color></size>", 19, Palette.Text, 330);
                Text(row, ok ? $"<color={Palette.Rich(Palette.TextDim)}>Genug freie Server online.</color>"
                             : $"<color={Palette.Rich(Palette.Warning)}>Braucht {k.servers} freie Server online (frei: {System.Math.Max(0, free)}).</color>", 17, Palette.Text, -1, 1);
                Text(row, $"<b>{Money.Format(k.payPerDayCents)}</b>\n<size=15><color={Palette.Rich(Palette.TextDim)}>pro Tag</color></size>", 20, Palette.Money, 150);
                int id = k.id;
                var b = UiKit.Button(row, "Unterschreiben", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.AcceptContract(id));
                    if (r.ok) Sfx.Play(SfxId.Confirm);
                    Show(Tab.Jobs);
                }, 210, 56, accent: ok);
                b.interactable = ok;
            }
            if (s.contractOffers.Count == 0) Note("Neue Vertragsangebote kommen jeden Morgen.");
        }

        void BuildBank(Simulation sim)
        {
            var s = sim.State;
            var c = s.company;
            Section("Laufender Kredit");
            if (c.loanBalanceCents > 0)
            {
                var row = Row(120);
                long early = sim.EarlyRepayAmount();
                Text(row, $"Restschuld bei der Bank: <b>{Money.Format(c.loanBalanceCents)}</b>\n" +
                          $"Tagesrate {Money.Format(c.loanInstallmentCents)}, wird jeden Morgen um 08:00 abgebucht.\n" +
                          $"<color={Palette.Rich(Palette.TextDim)}>Platzt eine Rate, startet das Mahnwesen – genau wie bei der Miete.</color>", 19, Palette.Text, -1, 1);
                var b = UiKit.Button(row, $"Sofort tilgen ({Money.Format(early)})", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.RepayLoan());
                    if (r.ok) Sfx.Play(SfxId.Confirm);
                    Show(Tab.Bank);
                }, 340, 56, accent: c.moneyCents >= early);
                b.interactable = c.moneyCents >= early;
            }
            else Note("Kein laufender Kredit.");

            Section("Kreditangebote");
            Note($"Feste Zinsen von {Balance.LoanInterestPercent} %, zurückgezahlt in {Balance.LoanDays} Tagesraten. Immer nur ein Kredit gleichzeitig. " +
                 "Wer vorzeitig tilgt, bekommt die halben Restzinsen erlassen.");
            for (int i = 0; i < Balance.LoanAmountsCents.Length; i++)
            {
                int index = i;
                bool ok = sim.LoanAvailable(i, out string reason);
                var row = Row(92);
                Text(row, $"<b>{Money.Format(Balance.LoanAmountsCents[i])}</b>", 30, Palette.Money, 200);
                Text(row, $"Zurück: {Money.Format(Simulation.LoanTotal(i))} · Tagesrate {Money.Format(Simulation.LoanRate(i))}\n" +
                          $"<color={Palette.Rich(ok ? Palette.TextDim : Palette.Warning)}>{(ok ? "Verfügbar" : reason)}</color>", 19, Palette.Text, -1, 1);
                var b = UiKit.Button(row, "Kredit aufnehmen", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.TakeLoan(index));
                    if (r.ok) Sfx.Play(SfxId.Confirm);
                    Show(Tab.Bank);
                }, 260, 56, accent: ok);
                b.interactable = ok;
            }

            Section("Mahnwesen");
            Note("Geplatzte Miete oder Kreditrate: Zahlungserinnerung → Mahnung (+" + Money.Format(Balance.DunningFeeCents) + ") → Inkasso (+" +
                 Money.Format(Balance.CollectionFeeCents) + ") → Pfändung. Der Gerichtsvollzieher nimmt das Konto und Lagerteile zum halben Wert; " +
                 "Schraubendreher, Diagnose-Stick und Installations-USB sind als Arbeitswerkzeug geschützt. Reicht das nicht, ist die Firma insolvent.");
        }

        void Buy(string defId, Tab back = Tab.Shop)
        {
            var r = GameRoot.Instance.Execute(Command.Buy(defId));
            if (r.ok) Sfx.Play(SfxId.Confirm);
            Show(back);
        }

        void BuildCompany(Simulation sim)
        {
            var s = sim.State;
            var c = s.company;
            Section("Finanzen");
            var row = Row(150);
            Text(row, $"Kontostand\n<size=40><b><color={Palette.Rich(c.moneyCents >= 0 ? Palette.Money : Palette.Warning)}>{Money.Format(c.moneyCents)}</color></b></size>", 20, Palette.Text, 360);
            string dunning = c.dunningStage switch
            {
                0 => "keine",
                1 => "Zahlungserinnerung",
                2 => "Mahnung",
                3 => "Inkasso – nächste Stufe Pfändung!",
                _ => "Insolvenz",
            };
            Text(row, $"Garagenmiete: {Money.Format(c.rentCents)} alle {Balance.RentIntervalDays} Tage, nächste Abbuchung in {Hud.FormatDuration(c.nextRentMinute - s.minute)}\n" +
                      $"Offene Schulden: <color={Palette.Rich(c.debtCents > 0 ? Palette.Warning : Palette.Text)}>{Money.Format(c.debtCents)}</color>   ·   Mahnstufe: {dunning}\n" +
                      $"Verdient: {Money.Format(s.stats.earnedCents)}   ·   Ausgegeben: {Money.Format(s.stats.spentCents)}", 19, Palette.Text, -1, 1);
            var pay = UiKit.Button(row, "Schulden begleichen", () =>
            {
                GameRoot.Instance.Execute(Command.PayDebt());
                Show(Tab.Company);
            }, 260, 56, accent: c.debtCents > 0);
            pay.interactable = c.debtCents > 0;

            Section("Statistik");
            string avg = s.stats.ratingCount > 0 ? $"{s.stats.ratingSum / (float)s.stats.ratingCount:0.0}/5 aus {s.stats.ratingCount} Bewertungen" : "noch keine Bewertungen";
            Note($"Firmenlevel {c.level} · {c.xp} XP · Ruf {c.reputation}/100 · Kundenbewertung: {avg} · Stammkunden: {s.regulars.Count}\n" +
                 $"Aufträge erledigt: {s.stats.jobsDelivered} · verpasst: {s.stats.jobsFailed} · Teile getauscht: {s.stats.partsSwapped} · Pfändungen: {c.seizures}");

            Section("Kontobewegungen & Ereignisse");
            for (int i = s.log.Count - 1, n = 0; i >= 0 && n < 14; i--, n++)
            {
                var e = s.log[i];
                long day = e.minute / (24 * 60) + 1;
                Note($"Tag {day}, {e.minute / 60 % 24:00}:{e.minute % 60:00}  –  {e.text}");
            }
        }
    }
}
