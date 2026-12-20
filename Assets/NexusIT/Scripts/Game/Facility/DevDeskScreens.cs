using System.Text;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Scrolling code on a developer desk's monitors while its developer is working.</summary>
    public class DevDeskScreens : MonoBehaviour
    {
        public int deskUid;
        public TextMeshPro[] screens;

        static readonly string[] Lines =
        {
            "public class Invoice {", "  decimal Total => items.Sum(i => i.Price);", "}", "if (player.Speed > maxSpeed)", "  flags.Add(\"speedhack?\");",
            "await db.SaveAsync(order);", "// TODO: Rundung prüfen", "foreach (var t in tickets)", "  t.Status = Done;", "return report;",
            "var p95 = latency.Percentile(95);", "log.Info(\"build ok\");", "test PaymentTests ... OK", "git commit -m \"fix\"",
        };

        readonly StringBuilder[] _buf = new StringBuilder[2];
        float _next;
        int _line;

        void Update()
        {
            if (screens == null || Time.time < _next) return;
            _next = Time.time + Random.Range(0.25f, 0.6f);
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            bool working = false;
            if (sim != null)
                foreach (var e in sim.State.employees)
                    if (e.role == EmployeeRole.Developer && e.status == EmployeeStatus.Working && sim.DeveloperDesk(e)?.uid == deskUid) working = true;
            for (int i = 0; i < screens.Length && i < 2; i++)
            {
                if (screens[i] == null) continue;
                if (!working) { screens[i].text = i == 0 ? "<color=#5FA8B8>NEXUS IDE</color>" : ""; continue; }
                if (_buf[i] == null) _buf[i] = new StringBuilder();
                _buf[i].AppendLine(Lines[(_line + i * 5) % Lines.Length]);
                var all = _buf[i].ToString().Split('\n');
                if (all.Length > 9) { _buf[i].Clear(); for (int k = all.Length - 9; k < all.Length; k++) if (all[k].Length > 0) _buf[i].AppendLine(all[k]); }
                screens[i].text = _buf[i].ToString();
            }
            _line++;
        }
    }
}
