using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Wall display in the server room: temperature with trend, heat versus cooling, server health.</summary>
    public class ServerRoomMonitor : Interactable
    {
        public TextMeshPro text;
        public Renderer frame;
        float _next, _lastTemp;

        public override string Title => "Serverraum-Monitor";
        public override string Subtitle
        {
            get
            {
                var sim = GameRoot.Instance?.Sim;
                return sim == null ? null : $"Ziel: {sim.TargetTempC:0} °C bei {sim.HeatWatts} W Abwärme und {sim.CoolingWatts} W Kühlung";
            }
        }
        public override void GetOptions(System.Collections.Generic.List<InteractOption> o) { }

        void Update()
        {
            if (text == null || Time.time < _next) return;
            _next = Time.time + 0.5f;
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            if (sim == null || !sim.HasAnnex) { text.text = ""; return; }
            var f = sim.State.facility;
            if (f.breakerTripped) { text.text = $"<color={Palette.Rich(Palette.Warning)}>KEIN STROM</color>"; return; }

            float t = f.roomTempC;
            string trend = t > _lastTemp + 0.01f ? "steigt" : t < _lastTemp - 0.01f ? "sinkt" : "stabil";
            _lastTemp = t;
            Color tc = f.overheated || t >= Balance.ThrottleTempC ? Palette.Warning : t >= 30f ? new Color(1f, 0.8f, 0.3f) : Palette.Money;
            int servers = 0, online = 0, failed = 0;
            float worst = 100f;
            foreach (var d in f.devices)
            {
                var def = sim.Content.Device(d.defId);
                if (def == null || def.kind != DeviceKind.Server) continue;
                servers++;
                if (d.online) online++;
                if (d.failed) failed++;
                worst = Mathf.Min(worst, d.health);
            }
            string state = f.overheated ? "NOTABSCHALTUNG" : f.throttled ? "GEDROSSELT" : "OK";
            string dim = Palette.Rich(Palette.TextDim);
            text.text =
                $"<size=50%><color={dim}>SERVERRAUM · {state}</color></size>\n" +
                $"<size=170%><color={Palette.Rich(tc)}><b>{t:0.0} °C</b></color></size> <size=55%><color={Palette.Rich(tc)}>{trend}</color></size>\n" +
                $"<size=55%>Abwärme {sim.HeatWatts} W · Kühlung {sim.CoolingWatts} W\n" +
                $"Server {online}/{servers} online{(failed > 0 ? $" · <color={Palette.Rich(Palette.Warning)}>{failed} defekt</color>" : "")}\n" +
                (servers > 0 ? $"<color={dim}>schwächster Zustand {worst:0} %</color>" : "") + "</size>";
            if (frame != null)
            {
                var c = f.overheated || failed > 0 ? Palette.Warning : f.throttled ? new Color(1f, 0.8f, 0.3f) : Palette.Accent;
                frame.sharedMaterial = Mats.Get(c * 0.5f, c * (f.overheated || failed > 0 ? 1.2f + Mathf.Sin(Time.time * 6f) * 0.6f : 0.6f), 0.4f);
            }
        }
    }
}
