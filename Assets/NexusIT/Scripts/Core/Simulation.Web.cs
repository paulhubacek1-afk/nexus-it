using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 10: the web studio. Local businesses order websites with concrete requirements. The player writes
    /// real HTML/CSS files in the in-game editor; publishing checks the files against the requirements and the
    /// customer pays by how much was met (at least 60 %), minus deductions for HTML/CSS errors.
    /// </summary>
    public sealed partial class Simulation
    {
        WebState WB => State.web;

        public bool WebUnlocked => State.company.level >= Balance.WebUnlockLevel;

        public WebJob WebJob(int id)
        {
            foreach (var j in WB.jobs) if (j.id == id) return j;
            return null;
        }

        public int CountWebJobs(WebJobStatus status)
        {
            int n = 0;
            foreach (var j in WB.jobs) if (j.status == status) n++;
            return n;
        }

        void ExpireWebJobs()
        {
            var s = State;
            for (int i = WB.jobs.Count - 1; i >= 0; i--)
            {
                var job = WB.jobs[i];
                if (job.status == WebJobStatus.Offered && s.minute >= job.offeredUntilMinute)
                {
                    WB.jobs.RemoveAt(i);
                    Emit(SimEventType.WebStudio, job.id, 0, null, Tone.Neutral);
                }
                else if (job.status == WebJobStatus.Active && s.minute >= job.deadlineMinute)
                {
                    job.status = WebJobStatus.Failed;
                    AddReputation(-Balance.WebLateReputation);
                    Emit(SimEventType.WebStudio, job.id, 0, $"{job.customer}: Abgabetermin verpasst. Dein Entwurf bleibt exportierbar.", Tone.Bad);
                }
            }
        }

        void WebMorning()
        {
            if (!WebUnlocked) return;
            // Keep the list short: the newest finished projects stay as a portfolio.
            int finished = 0;
            for (int i = WB.jobs.Count - 1; i >= 0; i--)
            {
                var j = WB.jobs[i];
                if (j.status != WebJobStatus.Done && j.status != WebJobStatus.Failed) continue;
                if (++finished > Balance.WebKeepFinished) WB.jobs.RemoveAt(i);
            }
            while (CountWebJobs(WebJobStatus.Offered) < Balance.WebMaxOffers && NextRange(0, 100) < Balance.WebOfferChancePercent)
                OfferWebJob();
        }

        /// <summary>A new website order from a local business (also used by tests).</summary>
        public WebJob OfferWebJob()
        {
            var s = State;
            WebBusiness biz = null;
            for (int tries = 0; tries < 8 && biz == null; tries++)
            {
                var b = WebCatalog.Businesses[NextRange(0, WebCatalog.Businesses.Length)];
                bool busy = false;
                foreach (var j in WB.jobs) if (j.customer == b.name && (j.status == WebJobStatus.Offered || j.status == WebJobStatus.Active)) busy = true;
                if (!busy) biz = b;
            }
            if (biz == null) return null;

            int count = Math.Min(7, 3 + s.company.level / 3);
            var pool = new List<WebRequirement>
            {
                new WebRequirement { kind = WebReqKind.TitleContains, text = biz.name },
                new WebRequirement { kind = WebReqKind.HeadingContains, text = biz.name },
                new WebRequirement { kind = WebReqKind.ListItems, number = NextRange(3, 5) },
                new WebRequirement { kind = WebReqKind.MailtoLink, text = biz.email },
                new WebRequirement { kind = WebReqKind.PageLinked, text = "kontakt.html" },
                new WebRequirement { kind = WebReqKind.TextContains, text = NextRange(0, 2) == 0 ? biz.phone : biz.hours },
                new WebRequirement { kind = WebReqKind.BodyBackground },
                new WebRequirement { kind = WebReqKind.Paragraphs, number = NextRange(2, 4) },
                new WebRequirement { kind = WebReqKind.NavLinks, number = 2 },
                new WebRequirement { kind = WebReqKind.FooterContains, text = "© " + (2026 + (s.Day - 1) / 365) },
            };
            var job = new WebJob
            {
                id = s.nextId++,
                customer = biz.name,
                status = WebJobStatus.Offered,
                offeredUntilMinute = s.minute + Balance.WebOfferDays * 24 * 60,
            };
            // The first two are always the basics (title and heading), the rest is drawn at random.
            job.reqs.Add(pool[0]);
            job.reqs.Add(pool[1]);
            pool.RemoveRange(0, 2);
            while (job.reqs.Count < count && pool.Count > 0)
            {
                int k = NextRange(0, pool.Count);
                job.reqs.Add(pool[k]);
                pool.RemoveAt(k);
            }
            long pay = Balance.WebBasePayCents + Balance.WebPayPerReqCents * job.reqs.Count;
            pay = pay * (100 + Balance.WebPayPercentPerLevel * Math.Max(0, s.company.level - Balance.WebUnlockLevel)) / 100;
            job.payCents = pay / 1000 * 1000; // round to 10 €
            job.brief = $"{biz.name} ({biz.trade}) braucht eine Website. Leistungen: {string.Join(", ", biz.services)}. " +
                        $"Kontakt: {biz.email}, Tel. {biz.phone}, geöffnet {biz.hours}.";
            WB.jobs.Add(job);
            Emit(SimEventType.WebStudio, job.id, 0, $"Neue Website-Anfrage: {biz.name} ({Money.Format(job.payCents)}).", Tone.Neutral);
            return job;
        }

        CommandResult AcceptWebJob(int id)
        {
            if (!WebUnlocked) return CommandResult.Fail($"Webaufträge gibt es ab Level {Balance.WebUnlockLevel}.");
            var j = WebJob(id);
            if (j == null || j.status != WebJobStatus.Offered || State.minute >= j.offeredUntilMinute) return CommandResult.Fail("Diese Anfrage gibt es nicht mehr.");
            if (CountWebJobs(WebJobStatus.Active) >= Balance.WebMaxActive) return CommandResult.Fail($"Höchstens {Balance.WebMaxActive} Websites gleichzeitig.");
            j.status = WebJobStatus.Active;
            j.deadlineMinute = State.minute + Balance.WebDeadlineDays * 24 * 60;
            j.files.Clear();
            j.files.Add(new WebFile { name = "index.html", content = WebCatalog.StarterHtml });
            j.files.Add(new WebFile { name = "style.css", content = WebCatalog.StarterCss });
            Emit(SimEventType.WebStudio, j.id, 1, $"Auftrag angenommen: Website für {j.customer}. Abgabe in {Balance.WebDeadlineDays} Tagen.", Tone.Good);
            return CommandResult.Ok($"Website für {j.customer} angenommen – im Webstudio bearbeiten.");
        }

        WebJob ActiveWebJob(int id, out CommandResult fail)
        {
            fail = default;
            var j = WebJob(id);
            if (j == null || j.status != WebJobStatus.Active || State.minute >= j.deadlineMinute) { fail = CommandResult.Fail("Kein laufender Website-Auftrag."); return null; }
            return j;
        }

        CommandResult SaveWebFile(int id, string name, string content)
        {
            var j = ActiveWebJob(id, out var fail);
            if (j == null) return fail;
            name = (name ?? "").Trim().ToLowerInvariant();
            if (!WebFiles.ValidName(name)) return CommandResult.Fail("Dateiname ungültig: nur a–z, 0–9, - und _, Endung .html oder .css (z. B. kontakt.html).");
            content = content ?? "";
            if (content.Length > WebFiles.MaxChars) return CommandResult.Fail($"Datei zu groß (höchstens {WebFiles.MaxChars} Zeichen).");
            var f = WebFiles.Find(j.files, name);
            if (f == null)
            {
                if (j.files.Count >= WebFiles.MaxFiles) return CommandResult.Fail($"Höchstens {WebFiles.MaxFiles} Dateien pro Website.");
                j.files.Add(f = new WebFile { name = name });
            }
            f.content = content;
            Emit(SimEventType.WebStudio, j.id, 2, null, Tone.Neutral);
            return CommandResult.Ok();
        }

        CommandResult DeleteWebFile(int id, string name)
        {
            var j = ActiveWebJob(id, out var fail);
            if (j == null) return fail;
            var f = WebFiles.Find(j.files, name);
            if (f == null) return CommandResult.Fail("Datei nicht gefunden.");
            if (f.name == "index.html") return CommandResult.Fail("index.html ist die Startseite und bleibt.");
            j.files.Remove(f);
            Emit(SimEventType.WebStudio, j.id, 2, null, Tone.Neutral);
            return CommandResult.Ok($"{f.name} gelöscht.");
        }

        CommandResult PublishWebJob(int id, string expectedFiles)
        {
            var j = ActiveWebJob(id, out var fail);
            if (j == null) return fail;
            if (!string.IsNullOrEmpty(expectedFiles) && WebFiles.Fingerprint(j.files) != expectedFiles)
                return CommandResult.Fail("Die Website hat sich inzwischen geändert. Prüfe den aktuellen Entwurf und veröffentliche erneut.");
            var check = WebCatalog.Check(j);
            j.score = check.score;
            if (check.score < Balance.WebMinScore)
                return CommandResult.Fail($"{j.customer} nimmt die Website so nicht ab: {check.met}/{j.reqs.Count} Wünsche erfüllt, " +
                                          $"{check.errors} Fehler – {check.score} % (nötig: {Balance.WebMinScore} %).");
            long pay = j.payCents * check.score / 100;
            j.status = WebJobStatus.Done;
            j.paidCents = pay;
            WB.sitesDone++;
            WB.earnedCents += pay;
            Earn(pay, $"Website {j.customer}");
            GainXp(Balance.WebXpBase + Balance.WebXpPerReq * check.met);
            AddReputation(check.score >= 90 ? 2 : 1);
            Emit(SimEventType.WebStudio, j.id, 3, $"Website für {j.customer} online: {check.score} % – {Money.Format(pay)} bezahlt.", Tone.Good);
            return CommandResult.Ok($"Veröffentlicht! {j.customer} zahlt {Money.Format(pay)} ({check.score} %).");
        }
    }
}
