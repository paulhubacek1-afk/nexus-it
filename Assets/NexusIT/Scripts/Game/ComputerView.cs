using System.Collections;
using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// The physical customer PC. Built from primitives at runtime, mirrors a ComputerState and never changes it:
    /// every action goes back through GameRoot.Execute as a Command.
    /// </summary>
    public class ComputerView : Interactable
    {
        public const float Width = 0.22f, Height = 0.46f, Depth = 0.48f;

        public int ComputerId { get; private set; }
        public ComputerState State => GameRoot.Instance?.Sim?.State.Computer(ComputerId);

        Transform _panel;
        Vector3 _panelClosedPos;
        Coroutine _panelTween;
        bool _panelShownOpen;
        Renderer _powerLed;
        readonly Dictionary<PartType, PartSocketView> _sockets = new Dictionary<PartType, PartSocketView>();
        readonly List<Collider> _shellColliders = new List<Collider>();

        public static ComputerView Create(ComputerState state, ContentDatabase content)
        {
            var go = new GameObject($"PC #{state.id}");
            var view = go.AddComponent<ComputerView>();
            view.ComputerId = state.id;
            view.Build(content.Model(state.modelId));
            view.Refresh(instant: true);
            return view;
        }

        void Build(ComputerModel model)
        {
            bool gamer = model != null && model.boardTier >= 2 && model.id.Contains("gamer");
            var shell = Mats.Get(gamer ? Palette.MetalDark : Palette.Beige, 0.35f);
            var trim = Mats.Get(gamer ? Palette.Accent * 0.6f : Palette.TextDim, gamer ? Palette.Accent * 0.8f : Color.black);
            var board = Mats.Get(new Color(0.12f, 0.23f, 0.18f), 0.4f);
            var t = transform;
            float w = Width, h = Height, d = Depth, th = 0.008f;

            _shellColliders.Add(Prim.Box(t, "Left", new Vector3(-w / 2 + th / 2, h / 2, 0), new Vector3(th, h, d), shell).GetComponent<Collider>());
            _shellColliders.Add(Prim.Box(t, "Top", new Vector3(0, h - th / 2, 0), new Vector3(w, th, d), shell).GetComponent<Collider>());
            _shellColliders.Add(Prim.Box(t, "Bottom", new Vector3(0, th / 2, 0), new Vector3(w, th, d), shell).GetComponent<Collider>());
            _shellColliders.Add(Prim.Box(t, "Front", new Vector3(0, h / 2, d / 2 - th / 2), new Vector3(w, h, th), shell).GetComponent<Collider>());
            _shellColliders.Add(Prim.Box(t, "Back", new Vector3(0, h / 2, -d / 2 + th / 2), new Vector3(w, h, th), Mats.Get(Palette.MetalDark)).GetComponent<Collider>());
            Prim.Box(t, "FrontTrim", new Vector3(0, h * 0.62f, d / 2 + 0.001f), new Vector3(w * 0.8f, 0.006f, 0.004f), trim, false);
            Prim.Box(t, "DriveBay", new Vector3(0, h * 0.8f, d / 2 + 0.001f), new Vector3(w * 0.7f, 0.04f, 0.004f), Mats.Get(Palette.Shadow), false);
            Prim.Box(t, "Board", new Vector3(-w / 2 + th + 0.004f, h * 0.52f, -0.02f), new Vector3(0.006f, 0.36f, 0.36f), board, false);
            for (int i = 0; i < 4; i++)
                Prim.Box(t, "Foot", new Vector3((i % 2 == 0 ? -1 : 1) * (w / 2 - 0.02f), -0.006f, (i < 2 ? -1 : 1) * (d / 2 - 0.04f)),
                    new Vector3(0.03f, 0.012f, 0.03f), Mats.Get(Palette.Shadow), false);

            var panel = Prim.Box(t, "SidePanel", new Vector3(w / 2 - th / 2, h / 2, 0), new Vector3(th, h - 0.004f, d - 0.004f), shell);
            _panel = panel.transform;
            _panelClosedPos = _panel.localPosition;
            _shellColliders.Add(panel.GetComponent<Collider>());
            Prim.Box(_panel, "Vent", new Vector3(0.6f, 0.1f, -0.15f), new Vector3(0.4f, 0.25f, 0.3f), Mats.Get(Palette.Shadow), false);

            var power = Prim.Cylinder(t, "PowerButton", new Vector3(w * 0.25f, h * 0.9f, d / 2 + 0.006f), new Vector3(0.03f, 0.006f, 0.03f), Mats.Get(Palette.Shadow));
            power.transform.localRotation = Quaternion.Euler(90, 0, 0);
            power.transform.localScale = new Vector3(0.045f, 0.01f, 0.045f); // easier to aim at than the real thing
            power.AddComponent<PowerButtonView>().Init(this);
            _powerLed = Prim.Box(t, "PowerLed", new Vector3(-w * 0.25f, h * 0.9f, d / 2 + 0.002f), new Vector3(0.012f, 0.012f, 0.004f), Mats.Get(Palette.Shadow), false).GetComponent<Renderer>();

            // Part sockets (positions inside the case; the cooler physically covers the CPU like in a real PC)
            AddSocket(PartType.Psu, new Vector3(0.01f, h - 0.06f, -d / 2 + 0.085f), new Vector3(0.15f, 0.085f, 0.14f));
            AddSocket(PartType.Cpu, new Vector3(-w / 2 + 0.022f, h * 0.68f, -0.02f), new Vector3(0.012f, 0.05f, 0.05f));
            AddSocket(PartType.Cooler, new Vector3(-w / 2 + 0.06f, h * 0.68f, -0.02f), new Vector3(0.065f, 0.075f, 0.075f));
            AddSocket(PartType.Ram, new Vector3(-w / 2 + 0.035f, h * 0.68f, 0.075f), new Vector3(0.035f, 0.095f, 0.012f));
            AddSocket(PartType.Gpu, new Vector3(-w / 2 + 0.05f, h * 0.36f, 0.02f), new Vector3(0.06f, 0.03f, 0.26f));
            AddSocket(PartType.Storage, new Vector3(0.0f, 0.055f, d / 2 - 0.1f), new Vector3(0.1f, 0.03f, 0.14f));
        }

        void AddSocket(PartType type, Vector3 pos, Vector3 size)
        {
            var go = new GameObject("Socket_" + type);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var s = go.AddComponent<PartSocketView>();
            s.Init(this, type, size);
            _sockets[type] = s;
        }

        public void Refresh(bool instant = false)
        {
            var st = State;
            if (st == null) return;
            var content = GameRoot.Instance.Content;
            foreach (var p in st.parts)
                if (_sockets.TryGetValue(p.slot, out var socket)) socket.Show(p, content, st.caseOpen);

            if (st.caseOpen != _panelShownOpen || instant) AnimatePanel(st.caseOpen, instant);
            _powerLed.sharedMaterial = st.passedTest ? Mats.Get(Palette.Money, Palette.Money * 2f) : Mats.Get(Palette.Shadow);
        }

        void AnimatePanel(bool open, bool instant)
        {
            _panelShownOpen = open;
            Vector3 openPos = _panelClosedPos + new Vector3(0.18f, -0.02f, 0.05f);
            Quaternion openRot = Quaternion.Euler(0, 0, -14f);
            if (_panelTween != null) StopCoroutine(_panelTween);
            if (instant || !isActiveAndEnabled)
            {
                _panel.localPosition = open ? openPos : _panelClosedPos;
                _panel.localRotation = open ? openRot : Quaternion.identity;
                return;
            }
            Vector3 fromP = _panel.localPosition;
            Quaternion fromR = _panel.localRotation;
            _panelTween = StartCoroutine(Ease.Tween(0.35f, k =>
            {
                _panel.localPosition = Vector3.LerpUnclamped(fromP, open ? openPos : _panelClosedPos, k);
                _panel.localRotation = Quaternion.SlerpUnclamped(fromR, open ? openRot : Quaternion.identity, k);
            }, Ease.OutBack, unscaled: false));
        }

        public void SetCarried(bool carried)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = !carried && (IsShell(c) || (State?.caseOpen ?? false));
            if (!carried) Refresh(instant: false);
        }

        bool IsShell(Collider c) => _shellColliders.Contains(c) || c.GetComponent<PowerButtonView>() != null;

        public void Pop()
        {
            if (!isActiveAndEnabled) return;
            var baseScale = Vector3.one;
            StartCoroutine(Ease.Tween(0.18f, k => transform.localScale = baseScale * (1f + 0.08f * Mathf.Sin(k * Mathf.PI)), x => x, unscaled: false));
        }

        // ------------------------------------------------------------------ interaction

        public override string Title
        {
            get
            {
                var st = State;
                var model = st != null ? GameRoot.Instance.Content.Model(st.modelId) : null;
                return model != null ? model.name : "Computer";
            }
        }

        public override string Subtitle
        {
            get
            {
                var root = GameRoot.Instance;
                var st = State;
                if (st == null || root?.Sim == null) return null;
                var job = root.Sim.State.Job(st.jobId);
                if (job == null) return null;
                long left = job.deadlineMinute - root.Sim.State.minute;
                string status = job.status == JobStatus.Repaired ? "<color=" + Palette.Rich(Palette.Money) + ">repariert – ins Abholregal</color>" : job.symptom;
                return $"{job.customer} · Frist {Hud.FormatDuration(left)}\n{status}";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            var st = State;
            if (st == null || root?.Sim == null) return;
            if (st.area == SpotArea.Carried) return;

            if (st.area == SpotArea.Workbench)
            {
                bool screwdriver = root.Sim.HasTool(ToolKind.Screwdriver);
                o.Add(InteractOption.Make(InteractKey.Primary, st.caseOpen ? "Seitenwand montieren" : "Seitenwand abschrauben",
                    () =>
                    {
                        Sfx.PlayAt(SfxId.Screw, transform.position);
                        root.Execute(Command.ToggleCase(ComputerId), quietSuccess: true);
                    }, hold: 0.7f, enabled: screwdriver));
                o.Add(InteractOption.Make(InteractKey.Secondary, "Diagnose-Stick anschließen", () =>
                {
                    var r = root.Execute(Command.Diagnose(ComputerId));
                    if (r.ok) Sfx.PlayAt(SfxId.Beep, transform.position, 0.6f);
                }, hold: 1.5f, enabled: root.Sim.HasTool(ToolKind.DiagnosticStick)));
                o.Add(InteractOption.Make(InteractKey.Tertiary, "Aufheben", PickUp));
            }
            else if (st.area == SpotArea.Intake)
            {
                o.Add(InteractOption.Make(InteractKey.Primary, "Aufheben", PickUp));
            }
        }

        void PickUp()
        {
            var r = GameRoot.Instance.Execute(Command.PickUp(ComputerId), quietSuccess: true);
            if (r.ok) Sfx.Play(SfxId.Whoosh, 0.5f);
        }
    }
}
