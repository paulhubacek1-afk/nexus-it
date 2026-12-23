using NexusIT.Core;
using NexusIT.UI;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Terminal → Software, section "Webstudio" (phase 10): website orders and the way into the editor.</summary>
    public partial class TerminalUI
    {
        void BuildWebJobs(Simulation sim)
        {
            var s = sim.State;
            Section("Webstudio");
            if (!sim.WebUnlocked)
            {
                Note($"Ab <b>Level {Balance.WebUnlockLevel}</b> bestellen Betriebe aus der Gegend Websites bei dir. Du schreibst sie selbst in HTML und CSS – im eigenen Editor mit Vorschau.");
                return;
            }
            Note($"Websites für Betriebe aus der Gegend: selbst in HTML und CSS schreiben, die Wünsche des Kunden erfüllen, veröffentlichen. " +
                 $"Abnahme ab {Balance.WebMinScore} %, bezahlt wird anteilig; jeder Fehler im Code kostet 5 %. Bisher {s.web.sitesDone} {(s.web.sitesDone == 1 ? "Website" : "Websites")}, {Money.Format(s.web.earnedCents)} verdient.");

            bool any = false;
            foreach (var j in s.web.jobs)
            {
                if (j.status != WebJobStatus.Active) continue;
                any = true;
                var row = Row(78);
                long left = j.deadlineMinute - s.minute;
                var check = WebCatalog.Check(j);
                Text(row, $"<b>{j.customer}</b>  {Col("IN ARBEIT", Palette.Accent)}\n<size=16>{Dim($"{check.met}/{j.reqs.Count} Wünsche erfüllt · {check.errors} Fehler · zuletzt gespeichert {check.score} % · Abgabe in {left / 1440} T {left % 1440 / 60} Std {left % 60:00} Min · {Money.Format(j.payCents)}")}</size>",
                    19, Palette.Text, -1, 1);
                int id = j.id;
                UiKit.Button(row, "Im Webstudio öffnen", () => WebStudioUI.Instance?.Open(id), 280, 52, accent: true);
            }
            foreach (var j in s.web.jobs)
            {
                if (j.status != WebJobStatus.Offered) continue;
                any = true;
                var row = Row(118);
                long left = j.offeredUntilMinute - s.minute;
                Text(row, $"<b>{j.customer}</b>  ·  {Col(Money.Format(j.payCents), Palette.Money)}  ·  {j.reqs.Count} Wünsche  ·  {Balance.WebDeadlineDays} Tage Zeit\n" +
                          $"<size=16>{Dim(j.brief)}</size>\n<size=15>{Dim($"Anfrage gilt noch {left / 1440} T {left % 1440 / 60} Std")}</size>", 19, Palette.Text, -1, 1);
                int id = j.id;
                var b = UiKit.Button(row, "Annehmen", () =>
                {
                    var r = GameRoot.Instance.Execute(Command.AcceptWebJob(id));
                    if (r.ok) { Sfx.Play(SfxId.Confirm); WebStudioUI.Instance?.OpenWhenReady(id); }
                    else Show(Tab.Software);
                }, 200, 52);
                b.interactable = sim.CountWebJobs(WebJobStatus.Active) < Balance.WebMaxActive;
            }
            if (!any) Note("Gerade keine Anfrage. Neue kommen morgens.");
            foreach (var j in s.web.jobs)
            {
                if (j.status != WebJobStatus.Done && j.status != WebJobStatus.Failed) continue;
                var row = Row(46);
                Text(row, j.status == WebJobStatus.Done
                    ? $"{j.customer}  {Dim($"· online · {j.score} % · {Money.Format(j.paidCents)}")}"
                    : $"{j.customer}  {Col("· Abgabe verpasst", Palette.Warning)}", 17, Palette.Text, -1, 1);
                int id = j.id;
                UiKit.Button(row, "Entwurf ansehen / exportieren", () => WebStudioUI.Instance?.Open(id), 280, 40);
            }
        }
    }
}
