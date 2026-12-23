using System.Collections.Generic;
using System.IO;
using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 10: HTML/CSS engine, requirement checks and the website job flow.</summary>
    public class WebTests
    {
        static List<WebFile> Files(params (string name, string content)[] f) =>
            f.Select(x => new WebFile { name = x.name, content = x.content }).ToList();

        // ------------------------------------------------------------------ parser and debugger

        [Test]
        public void HtmlParserBuildsTreeAndDecodesEntities()
        {
            var issues = new List<WebIssue>();
            var doc = WebHtml.Parse("<html><body><h1 class=\"top big\">Caf&eacute; &amp; B&auml;ckerei</h1><ul><li>A<li>B</ul></body></html>", "index.html", issues);
            var h1 = doc.First("h1");
            Assert.IsTrue(h1.HasClass("big"));
            StringAssert.Contains("& Bäckerei", h1.InnerText());
            Assert.AreEqual(2, doc.First("ul").children.Count(c => c.tag == "li"), "offenes <li> wird vom nächsten geschlossen");
            Assert.IsFalse(issues.Any(i => i.error), string.Join("\n", issues));
        }

        [Test]
        public void HtmlMistakesAreReportedWithLines()
        {
            var issues = new List<WebIssue>();
            WebHtml.Parse("<body>\n<div>\n<p>Text</span>\n</body>\n<blink>x</blink>", "index.html", issues);
            Assert.IsTrue(issues.Any(i => i.error && i.line == 3 && i.message.Contains("</span>")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.error && i.line == 2 && i.message.Contains("<div>")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => !i.error && i.message.Contains("blink")));
        }

        [Test]
        public void CssMistakesAreReportedWithLines()
        {
            var issues = new List<WebIssue>();
            var rules = WebCss.Parse("h1 {\n  color: #12345z;\n  font-size 20px;\n  shadow: big;\n}\np { color: red; ", "style.css", issues);
            Assert.IsTrue(issues.Any(i => i.error && i.line == 2 && i.message.Contains("Farbe")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.error && i.line == 3 && i.message.Contains("Doppelpunkt")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => !i.error && i.line == 4 && i.message.Contains("shadow")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.error && i.line == 6 && i.message.Contains("}")), string.Join("\n", issues));
            Assert.AreEqual(2, rules.Count);
        }

        [Test]
        public void CascadeUsesSpecificityOrderAndInlineStyle()
        {
            var files = Files(
                ("index.html", "<html><head><link rel=\"stylesheet\" href=\"style.css\"><style>p { color: green; }</style></head>" +
                               "<body><nav><p id=\"x\" class=\"note\">a</p></nav><p class=\"note\" style=\"font-size: 2em\">b</p></body></html>"),
                ("style.css", "p { color: blue; font-size: 10px; }\n.note { color: #ff0000; }\nnav p { text-align: center; }\n#x { color: black; }\nbody { background: #fafafa; }"));
            var page = WebPage.Load(files, "index.html");
            Assert.IsFalse(page.issues.Any(i => i.error), string.Join("\n", page.issues));
            var body = page.doc.First("body");
            var bs = page.Style(body, null);
            Assert.IsTrue(bs.authorBackground);
            var ps = page.doc.Elements("p").ToList();
            var s0 = page.Style(ps[0], page.Style(ps[0].parent, bs));
            var s1 = page.Style(ps[1], bs);
            Assert.AreEqual("#000000", s0.color.Hex, "#id schlägt .class");
            Assert.AreEqual(WebAlign.Center, s0.align, "Nachfahren-Selektor nav p");
            Assert.AreEqual("#FF0000", s1.color.Hex, ".class schlägt Tag und <style>");
            Assert.AreEqual(32f, s1.fontSize, 0.01f, "Inline-Stil 2em vom Elternteil (16px)");
        }

        [Test]
        public void MissingStylesheetAndBrokenLinkAreErrors()
        {
            var files = Files(("index.html", "<html><head><title>T</title><link rel=\"stylesheet\" href=\"design.css\"></head><body><a href=\"kontakt.html\">K</a></body></html>"));
            var page = WebPage.Load(files, "index.html");
            Assert.IsTrue(page.issues.Any(i => i.error && i.message.Contains("design.css")));
            Assert.IsTrue(page.issues.Any(i => i.error && i.message.Contains("kontakt.html")));
        }

        [Test]
        public void FileNamesStaySimple()
        {
            Assert.IsTrue(WebFiles.ValidName("kontakt.html"));
            Assert.IsTrue(WebFiles.ValidName("my-style_2.css"));
            Assert.IsFalse(WebFiles.ValidName("../evil.html"));
            Assert.IsFalse(WebFiles.ValidName("script.js"));
            Assert.IsFalse(WebFiles.ValidName("Kontakt.HTML"));
            Assert.IsFalse(WebFiles.ValidName(".html"));
        }

        // ------------------------------------------------------------------ jobs

        static Simulation Studio()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 77, "Web-IT");
            var c = sim.State.company;
            c.level = 6;
            c.xp = Balance.XpForLevel(6);
            c.reputation = 50;
            c.nextRentMinute = long.MaxValue;
            return sim;
        }

        static WebJob Accepted(Simulation sim)
        {
            var job = sim.OfferWebJob();
            Assert.IsNotNull(job);
            Assert.IsTrue(sim.Execute(Command.AcceptWebJob(job.id)).ok);
            Assert.AreEqual(WebJobStatus.Active, job.status);
            Assert.AreEqual(2, job.files.Count);
            return job;
        }

        /// <summary>A site that fulfils every requirement kind for the job's customer.</summary>
        static (string index, string kontakt, string css) Solution(WebJob job)
        {
            var b = WebCatalog.Business(job.customer);
            string items = string.Join("", b.services.Select(s => $"<li>{s}</li>"));
            string index =
                $"<!DOCTYPE html>\n<html>\n<head>\n<title>{b.name} – Startseite</title>\n<link rel=\"stylesheet\" href=\"style.css\">\n</head>\n<body>\n" +
                $"<nav><a href=\"index.html\">Start</a> <a href=\"kontakt.html\">Kontakt</a></nav>\n" +
                $"<h1>Willkommen bei {b.name}</h1>\n<p>Wir sind Ihr {b.trade} in Wels.</p>\n<p>Geöffnet {b.hours}.</p>\n<p>Rufen Sie an: {b.phone}</p>\n" +
                $"<ul>{items}</ul>\n<p><a href=\"mailto:{b.email}\">E-Mail schreiben</a></p>\n" +
                $"<footer>© 2026 {b.name}</footer>\n</body>\n</html>\n";
            string kontakt = $"<html><head><title>Kontakt</title></head><body><h1>Kontakt</h1><p>{b.email}</p></body></html>";
            string css = "body {\n  background-color: #fdf6e3;\n  color: #333;\n}\nh1 { color: #8b4513; }\n";
            return (index, kontakt, css);
        }

        [Test]
        public void OffersOnlyFromLevel3AndInTheMorning()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5, "Klein");
            sim.State.company.nextRentMinute = long.MaxValue;
            sim.State.company.moneyCents = 10_000_00;
            sim.AdvanceMinutes(24 * 60 * 3);
            Assert.AreEqual(0, sim.State.web.jobs.Count);
            var c = sim.State.company;
            c.level = 3;
            c.xp = Balance.XpForLevel(3);
            WebJob j = null;
            for (int d = 0; d < 6; d++)
            {
                sim.AdvanceMinutes(24 * 60);
                Assert.LessOrEqual(sim.CountWebJobs(WebJobStatus.Offered), Balance.WebMaxOffers);
                if (j == null && sim.State.web.jobs.Count > 0) j = sim.State.web.jobs[0];
            }
            Assert.IsNotNull(j, "in 6 Tagen ab Level 3 kommt mindestens eine Anfrage");
            Assert.GreaterOrEqual(j.reqs.Count, 3);
            Assert.AreEqual(WebReqKind.TitleContains, j.reqs[0].kind);
            Assert.AreEqual(0, j.payCents % 1000, "auf 10 € gerundet");
        }

        [Test]
        public void StarterSiteIsRejectedAndCompleteSitePays()
        {
            var sim = Studio();
            var job = Accepted(sim);
            long before = sim.State.company.moneyCents;
            var r = sim.Execute(Command.PublishWebJob(job.id));
            Assert.IsFalse(r.ok, "Vorlage erfüllt die Wünsche nicht");
            StringAssert.Contains("nimmt die Website so nicht ab", r.message);

            var (index, kontakt, css) = Solution(job);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "index.html", index)).ok);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "kontakt.html", kontakt)).ok);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "style.css", css)).ok);
            var check = WebCatalog.Check(job);
            Assert.AreEqual(job.reqs.Count, check.met,
                string.Join("\n", check.reqs.Where(x => !x.Value).Select(x => WebCatalog.Describe(x.Key))) + "\n" + string.Join("\n", check.issues));
            Assert.AreEqual(0, check.errors, string.Join("\n", check.issues));
            Assert.AreEqual(100, check.score);

            int xp = sim.State.company.xp;
            r = sim.Execute(Command.PublishWebJob(job.id));
            Assert.IsTrue(r.ok, r.message);
            Assert.AreEqual(WebJobStatus.Done, job.status);
            Assert.AreEqual(before + job.payCents, sim.State.company.moneyCents);
            Assert.Greater(sim.State.company.xp, xp);
            Assert.AreEqual(1, sim.State.web.sitesDone);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "index.html", "x")).ok, "veröffentlicht = abgeschlossen");
        }

        [Test]
        public void ErrorsReducePay()
        {
            var sim = Studio();
            var job = Accepted(sim);
            var (index, kontakt, css) = Solution(job);
            sim.Execute(Command.SaveWebFile(job.id, "index.html", index.Replace("</h1>", "</h2>")));   // broken heading
            sim.Execute(Command.SaveWebFile(job.id, "kontakt.html", kontakt));
            sim.Execute(Command.SaveWebFile(job.id, "style.css", css + "\np { color: #zzz; }\n"));
            var check = WebCatalog.Check(job);
            Assert.GreaterOrEqual(check.errors, 2, string.Join("\n", check.issues));
            Assert.Less(check.score, 100);
            long before = sim.State.company.moneyCents;
            var r = sim.Execute(Command.PublishWebJob(job.id));
            if (check.score >= Balance.WebMinScore)
            {
                Assert.IsTrue(r.ok);
                Assert.AreEqual(before + job.payCents * check.score / 100, sim.State.company.moneyCents);
            }
            else Assert.IsFalse(r.ok);
        }

        [Test]
        public void FileRulesAreEnforced()
        {
            var sim = Studio();
            var job = Accepted(sim);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "../hack.html", "x")).ok);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "app.js", "x")).ok);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "big.html", new string('a', WebFiles.MaxChars + 1))).ok);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "Team.html", "<p>Team</p>")).ok, "Name wird klein geschrieben");
            Assert.IsNotNull(WebFiles.Find(job.files, "team.html"));
            for (int i = 0; i < 3; i++) sim.Execute(Command.SaveWebFile(job.id, $"s{i}.html", "x"));
            Assert.AreEqual(WebFiles.MaxFiles, job.files.Count);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "zuviel.html", "x")).ok);
            Assert.IsFalse(sim.Execute(Command.DeleteWebFile(job.id, "index.html")).ok);
            Assert.IsTrue(sim.Execute(Command.DeleteWebFile(job.id, "team.html")).ok);
        }

        [Test]
        public void MissedDeadlineFailsTheJob()
        {
            var sim = Studio();
            sim.AdvanceMinutes(4 * 60); // accept at noon, not the morning expiration check
            var job = Accepted(sim);
            int rep = sim.State.company.reputation;
            int until = (int)(job.deadlineMinute - sim.State.minute);
            sim.AdvanceMinutes(until - 1);
            Assert.AreEqual(WebJobStatus.Active, job.status);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "index.html", "letzter Entwurf")).ok);
            sim.AdvanceMinutes(1);
            Assert.AreEqual(WebJobStatus.Failed, job.status);
            Assert.AreEqual(rep - Balance.WebLateReputation, sim.State.company.reputation);
            Assert.IsFalse(sim.Execute(Command.SaveWebFile(job.id, "index.html", "zu spät")).ok);
            Assert.IsFalse(sim.Execute(Command.PublishWebJob(job.id)).ok);
            Assert.AreEqual("letzter Entwurf", WebFiles.Find(job.files, "index.html").content);
            sim.AdvanceMinutes(1);
            Assert.AreEqual(rep - Balance.WebLateReputation, sim.State.company.reputation, "only one late penalty");
            Assert.IsFalse(sim.Execute(Command.PublishWebJob(job.id)).ok);
        }

        [Test]
        public void PublishRequiresTheReviewedFileSnapshotAndPaysOnce()
        {
            var sim = Studio();
            var job = Accepted(sim);
            var (index, kontakt, css) = Solution(job);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "index.html", index)).ok);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "kontakt.html", kontakt)).ok);
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "style.css", css)).ok);
            string reviewed = WebFiles.Fingerprint(job.files);
            Assert.AreEqual(reviewed, WebFiles.Fingerprint(job.files.AsEnumerable().Reverse()));
            Assert.IsTrue(sim.Execute(Command.SaveWebFile(job.id, "style.css", css + "\n/* neue Änderung */")).ok);
            long before = sim.State.company.moneyCents;
            Assert.IsFalse(sim.Execute(Command.PublishWebJob(job.id, reviewed)).ok);
            Assert.AreEqual(WebJobStatus.Active, job.status);
            Assert.AreEqual(before, sim.State.company.moneyCents);
            Assert.IsTrue(sim.Execute(Command.PublishWebJob(job.id, WebFiles.Fingerprint(job.files))).ok);
            Assert.AreEqual(WebJobStatus.Done, job.status);
            Assert.IsFalse(sim.Execute(Command.PublishWebJob(job.id)).ok);
            Assert.AreEqual(before + job.paidCents, sim.State.company.moneyCents);
        }

        [Test]
        public void GuestAcknowledgmentDoesNotDiscardNewerOrRejectedEdits()
        {
            var host = Files(("index.html", "version 1"));
            Assert.IsFalse(WebFiles.EditConfirmed(false, host, "index.html", "version 1", "version 1"));
            Assert.IsFalse(WebFiles.EditConfirmed(true, host, "index.html", "version 1", "version 2"));
            Assert.IsFalse(WebFiles.EditConfirmed(true, host, "index.html", "version 2", "version 2"));
            Assert.IsTrue(WebFiles.EditConfirmed(true, host, "index.html", "version 1", "version 1"));
            Assert.IsFalse(WebFiles.EditConfirmed(true, host, "index.html", "version 1", "version 1", delete: true));
            host.Clear();
            Assert.IsTrue(WebFiles.EditConfirmed(true, host, "index.html", "version 1", "version 1", delete: true));
            Assert.IsFalse(WebFiles.EditConfirmed(true, host, "index.html", "version 1", "version 2", delete: true));
        }

        [Test]
        public void AtMostTwoActiveSites()
        {
            var sim = Studio();
            Accepted(sim);
            Accepted(sim);
            var third = sim.OfferWebJob();
            Assert.IsFalse(sim.Execute(Command.AcceptWebJob(third.id)).ok);
        }

        [Test]
        public void WebFileTravelsThroughTheNetProtocol()
        {
            var cmd = Command.SaveWebFile(42, "index.html", "<h1>Grüße & <b>mehr</b></h1>\n" + new string('x', 5000));
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) NetProtocol.WriteCommand(w, cmd);
            ms.Position = 0;
            using (var r = new BinaryReader(ms))
            {
                var back = NetProtocol.ReadCommand(r);
                Assert.AreEqual(cmd.text, back.text);
                Assert.AreEqual("index.html", back.defId);
                Assert.AreEqual(42, back.target);
            }
        }

        [Test]
        public void OldSavesGetAnEmptyWebStudio()
        {
            var sim = Studio();
            sim.State.web = null;
            sim.State.saveVersion = 8;
            var loaded = new Simulation(sim.State, DefaultContent.Build());
            Assert.IsNotNull(loaded.State.web);
            Assert.AreEqual(9, loaded.State.saveVersion);
        }
    }
}
