using System;
using System.Collections;
using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// The monitor + keyboard at a workbench. The monitor shows the job and the last boot/diagnosis result as
    /// real world-space text; the keyboard runs the software jobs (OS install, virus scan) as hold actions.
    /// </summary>
    public class WorkbenchStation : Interactable
    {
        public int workbenchIndex;
        public TextMeshPro screen;
        public Renderer screenGlow;

        Coroutine _boot;
        bool _booting;
        string _lastText;

        ComputerState Pc => GameRoot.Instance?.Sim?.State.ComputerAt(SpotArea.Workbench, workbenchIndex);

        void Update()
        {
            if (screen == null || _booting) return;
            string text = BuildScreen();
            if (text != _lastText)
            {
                _lastText = text;
                screen.text = text;
            }
        }

        string BuildScreen()
        {
            var root = GameRoot.Instance;
            if (root?.Sim == null) return "<color=#9C9686>NEXUS DIAG v0.1\n\n_</color>";
            var pc = Pc;
            if (pc == null) return "<color=#9C9686>NEXUS DIAG v0.1\n\nKein Gerät angeschlossen.\nPC auf die Werkbank stellen.</color>";

            var job = root.Sim.State.Job(pc.jobId);
            string head = job != null
                ? $"<color={Palette.Rich(Palette.Accent)}>{job.customer}</color>  Frist {Hud.FormatDuration(job.deadlineMinute - root.Sim.State.minute)}\n"
                : "";
            string body = string.IsNullOrEmpty(pc.lastTestResult) ? "Bereit. Netzschalter drücken\noder Diagnose-Stick anschließen." : pc.lastTestResult;
            string color = pc.passedTest ? Palette.Rich(Palette.Money) : body.Contains("DEFEKT") || body.Contains("Piep") || body.Contains("Bluescreen") || body.Contains("Kein") || body.Contains("Keine")
                ? Palette.Rich(Palette.Warning) : Palette.Rich(Palette.Text);
            return head + $"<color={color}>{body}</color>";
        }

        public void ShowBoot(Action thenRun)
        {
            if (_boot != null) StopCoroutine(_boot);
            _boot = StartCoroutine(BootRoutine(thenRun));
        }

        IEnumerator BootRoutine(Action thenRun)
        {
            _booting = true;
            string[] frames = { "POST ...", "POST ...\nSpeichertest ...", "POST ...\nSpeichertest ...\nLaufwerke ..." };
            foreach (var f in frames)
            {
                if (screen != null) screen.text = $"<color={Palette.Rich(Palette.TextDim)}>NEXUS DIAG v0.1\n{f}</color>";
                yield return new WaitForSeconds(0.35f);
            }
            _booting = false;
            _lastText = null;
            thenRun?.Invoke();
            _boot = null;
        }

        public override string Title => "Werkbank-Tastatur";
        public override string Subtitle => Pc == null ? "Kein Gerät angeschlossen" : "Software-Reparaturen";

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            var pc = Pc;
            if (root?.Sim == null || pc == null) return;
            o.Add(InteractOption.Make(InteractKey.Primary, "Betriebssystem neu installieren", () =>
            {
                var r = root.Execute(Command.InstallOs(pc.id));
                if (r.ok) Sfx.Play(SfxId.Confirm);
            }, hold: 4f, enabled: root.Sim.HasTool(ToolKind.InstallUsb)));
            o.Add(InteractOption.Make(InteractKey.Secondary, root.Sim.HasTool(ToolKind.AntivirusUsb) ? "Virenscan starten" : "Virenscan (Antivirus-USB fehlt)", () =>
            {
                var r = root.Execute(Command.RemoveVirus(pc.id));
                if (r.ok) Sfx.Play(SfxId.Confirm);
            }, hold: 3f, enabled: root.Sim.HasTool(ToolKind.AntivirusUsb)));
        }
    }
}
