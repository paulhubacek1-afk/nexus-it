using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Small digital readout of the server-room temperature (air conditioner panel).</summary>
    public class TempDisplay : MonoBehaviour
    {
        public TextMeshPro text;
        float _next;

        void Update()
        {
            if (text == null || Time.time < _next) return;
            _next = Time.time + 0.5f;
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            if (sim == null) return;
            var f = sim.State.facility;
            if (f.breakerTripped) { text.text = ""; return; }
            float t = f.roomTempC;
            text.color = t >= Core.Balance.ThrottleTempC ? Palette.Warning : t >= 30f ? new Color(1f, 0.8f, 0.3f) : new Color(0.4f, 0.9f, 1f);
            text.text = $"{t:0.0}°C";
        }
    }
}
