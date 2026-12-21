using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    public enum WebJobStatus { Offered, Active, Done, Failed }

    /// <summary>What a customer wants on their website. Every kind is checked on the real files, never faked.</summary>
    public enum WebReqKind
    {
        TitleContains,      // <title> contains text
        HeadingContains,    // an <h1> on index.html contains text
        ListItems,          // a list (ul/ol) on index.html with at least number entries
        MailtoLink,         // a link mailto:text on any page
        PageLinked,         // page text exists and index.html links to it
        TextContains,       // text appears on any page (phone, opening hours)
        BodyBackground,     // body gets its own background colour from the page's CSS
        Paragraphs,         // index.html has at least number paragraphs with text
        NavLinks,           // a <nav> with at least number links
        FooterContains,     // a <footer> containing text
    }

    [Serializable]
    public class WebRequirement
    {
        public WebReqKind kind;
        public string text;
        public int number;
    }

    [Serializable]
    public class WebFile
    {
        public string name;
        public string content;
    }

    [Serializable]
    public class WebJob
    {
        public int id;
        public string customer;
        public string brief;
        public WebJobStatus status;
        public long offeredUntilMinute;
        public long deadlineMinute;
        public long payCents;
        public int score;               // last published / checked score
        public long paidCents;
        public List<WebRequirement> reqs = new List<WebRequirement>();
        public List<WebFile> files = new List<WebFile>();
    }

    [Serializable]
    public class WebState
    {
        public List<WebJob> jobs = new List<WebJob>();
        public int sitesDone;
        public long earnedCents;
    }

    public sealed class WebCheckResult
    {
        public readonly List<KeyValuePair<WebRequirement, bool>> reqs = new List<KeyValuePair<WebRequirement, bool>>();
        public readonly List<WebIssue> issues = new List<WebIssue>();
        public int met;
        public int errors;
        public int score;               // 0..100
    }

    public sealed class WebBusiness
    {
        public string name, trade, email, phone, hours;
        public string[] services;
    }

    public static class WebCatalog
    {
        public static readonly WebBusiness[] Businesses =
        {
            new WebBusiness { name = "Bäckerei Huber", trade = "Bäckerei", email = "info@baeckerei-huber.at", phone = "07242 41 50", hours = "Mo–Sa 6–12 Uhr", services = new[] { "Bauernbrot", "Kipferl", "Torten auf Bestellung", "Frühstück" } },
            new WebBusiness { name = "Physiotherapie Lang", trade = "Praxis", email = "termin@physio-lang.at", phone = "07242 88 12", hours = "Mo–Fr 8–18 Uhr", services = new[] { "Heilmassage", "Lymphdrainage", "Rückentraining", "Hausbesuche" } },
            new WebBusiness { name = "Fahrradladen Speiche", trade = "Fahrradgeschäft", email = "hallo@speiche-wels.at", phone = "07242 30 77", hours = "Di–Sa 9–18 Uhr", services = new[] { "Reparatur", "E-Bike-Service", "Leihräder", "Zubehör" } },
            new WebBusiness { name = "Café Zentral", trade = "Café", email = "tisch@cafe-zentral.at", phone = "07242 22 01", hours = "täglich 8–20 Uhr", services = new[] { "Frühstück", "Mittagsmenü", "Kuchen", "Feiern" } },
            new WebBusiness { name = "Tischlerei Holzmann", trade = "Tischlerei", email = "anfrage@holzmann-moebel.at", phone = "07242 65 40", hours = "Mo–Fr 7–16 Uhr", services = new[] { "Küchen", "Einbauschränke", "Reparaturen", "Massivholztische" } },
            new WebBusiness { name = "Hundesalon Pfote", trade = "Hundesalon", email = "pfote@hundesalon.at", phone = "0660 123 45 67", hours = "Mo–Fr 9–17 Uhr", services = new[] { "Baden", "Scheren", "Krallen schneiden", "Pflegeberatung" } },
            new WebBusiness { name = "Steuerberatung Gruber", trade = "Kanzlei", email = "office@gruber-steuer.at", phone = "07242 90 90", hours = "Mo–Do 8–17 Uhr", services = new[] { "Buchhaltung", "Lohnverrechnung", "Jahresabschluss", "Gründungsberatung" } },
            new WebBusiness { name = "Musikschule Takt", trade = "Musikschule", email = "kontakt@musikschule-takt.at", phone = "07242 14 14", hours = "Mo–Fr 13–20 Uhr", services = new[] { "Klavier", "Gitarre", "Schlagzeug", "Gesang" } },
            new WebBusiness { name = "Blumen Rosalie", trade = "Blumengeschäft", email = "bestellung@blumen-rosalie.at", phone = "07242 55 31", hours = "Mo–Sa 8–18 Uhr", services = new[] { "Sträuße", "Hochzeitsfloristik", "Trauerkränze", "Lieferservice" } },
            new WebBusiness { name = "Autowerkstatt Kraft", trade = "Werkstatt", email = "service@kraft-kfz.at", phone = "07242 70 70", hours = "Mo–Fr 7–17 Uhr", services = new[] { "Pickerl-Überprüfung", "Reifenwechsel", "Ölservice", "Klimaservice" } },
        };

        public static WebBusiness Business(string name)
        {
            foreach (var b in Businesses) if (b.name == name) return b;
            return null;
        }

        public const string StarterHtml =
            "<!DOCTYPE html>\n<html>\n<head>\n  <title>Neue Website</title>\n  <link rel=\"stylesheet\" href=\"style.css\">\n</head>\n<body>\n" +
            "  <h1>Überschrift</h1>\n  <p>Hier steht ein erster Absatz.</p>\n</body>\n</html>\n";

        public const string StarterCss =
            "body {\n  font-family: sans-serif;\n  color: #222222;\n}\n\nh1 {\n  color: #1a5fb4;\n}\n";

        public static string Describe(WebRequirement r)
        {
            switch (r.kind)
            {
                case WebReqKind.TitleContains: return $"Seitentitel (<title>) enthält „{r.text}“";
                case WebReqKind.HeadingContains: return $"Hauptüberschrift (<h1>) auf index.html enthält „{r.text}“";
                case WebReqKind.ListItems: return $"Liste der Leistungen (<ul> oder <ol>) mit mindestens {r.number} Punkten";
                case WebReqKind.MailtoLink: return $"E-Mail-Link: <a href=\"mailto:{r.text}\">";
                case WebReqKind.PageLinked: return $"Eigene Seite {r.text}, von index.html aus verlinkt";
                case WebReqKind.TextContains: return $"Text „{r.text}“ steht auf der Website";
                case WebReqKind.BodyBackground: return "Eigene Hintergrundfarbe für den <body> per CSS";
                case WebReqKind.Paragraphs: return $"Mindestens {r.number} Absätze (<p>) auf index.html";
                case WebReqKind.NavLinks: return $"Navigation (<nav>) mit mindestens {r.number} Links";
                case WebReqKind.FooterContains: return $"Fußzeile (<footer>) mit „{r.text}“";
            }
            return r.kind.ToString();
        }

        /// <summary>Checks a project against its requirements. Each error in HTML/CSS costs 5 points (at most 30).</summary>
        public static WebCheckResult Check(WebJob job, IReadOnlyList<WebFile> files = null)
        {
            files = files ?? job.files;
            var res = new WebCheckResult();
            var pages = new Dictionary<string, WebPage>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                if (!f.name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) continue;
                var p = WebPage.Load(files, f.name);
                pages[f.name] = p;
                foreach (var i in p.issues) if (!Contains(res.issues, i)) res.issues.Add(i);
            }
            // CSS files nobody links are still checked, so their errors show up in the console.
            foreach (var f in files)
            {
                if (!f.name.EndsWith(".css", StringComparison.OrdinalIgnoreCase)) continue;
                var tmp = new List<WebIssue>();
                WebCss.Parse(f.content, f.name, tmp);
                foreach (var i in tmp) if (!Contains(res.issues, i)) res.issues.Add(i);
            }
            pages.TryGetValue("index.html", out var index);

            foreach (var r in job.reqs)
            {
                bool ok = index != null && Met(r, index, pages);
                res.reqs.Add(new KeyValuePair<WebRequirement, bool>(r, ok));
                if (ok) res.met++;
            }
            foreach (var i in res.issues) if (i.error) res.errors++;
            int baseScore = job.reqs.Count == 0 ? 100 : res.met * 100 / job.reqs.Count;
            res.score = Math.Max(0, baseScore - Math.Min(30, res.errors * 5));
            return res;
        }

        static bool Contains(List<WebIssue> list, WebIssue i)
        {
            foreach (var x in list) if (x.file == i.file && x.line == i.line && x.message == i.message) return true;
            return false;
        }

        /// <summary>Case-insensitive; "–" and "-" count as the same, so "Mo-Fr" matches "Mo–Fr".</summary>
        static bool Has(string hay, string needle) =>
            hay != null && needle != null &&
            hay.Replace('–', '-').Replace('\u00A0', ' ').IndexOf(needle.Replace('–', '-'), StringComparison.OrdinalIgnoreCase) >= 0;

        static bool Met(WebRequirement r, WebPage index, Dictionary<string, WebPage> pages)
        {
            var doc = index.doc;
            switch (r.kind)
            {
                case WebReqKind.TitleContains: return Has(index.Title, r.text);
                case WebReqKind.HeadingContains:
                    foreach (var h in doc.Elements("h1")) if (Has(h.InnerText(), r.text)) return true;
                    return false;
                case WebReqKind.ListItems:
                    foreach (var l in doc.Descendants())
                    {
                        if (l.tag != "ul" && l.tag != "ol") continue;
                        int n = 0;
                        foreach (var c in l.children) if (c.tag == "li" && c.InnerText().Length > 0) n++;
                        if (n >= r.number) return true;
                    }
                    return false;
                case WebReqKind.MailtoLink:
                    foreach (var p in pages.Values)
                        foreach (var a in p.doc.Elements("a"))
                            if (string.Equals((a.Attr("href") ?? "").Trim(), "mailto:" + r.text, StringComparison.OrdinalIgnoreCase)) return true;
                    return false;
                case WebReqKind.PageLinked:
                    if (!pages.TryGetValue(r.text, out var target) || target.Body.InnerText().Length == 0) return false;
                    foreach (var a in doc.Elements("a")) if (string.Equals((a.Attr("href") ?? "").Trim(), r.text, StringComparison.OrdinalIgnoreCase)) return true;
                    return false;
                case WebReqKind.TextContains:
                    foreach (var p in pages.Values) if (Has(p.Body.InnerText(), r.text)) return true;
                    return false;
                case WebReqKind.BodyBackground:
                {
                    var html = doc.First("html");
                    var hs = html != null ? index.Style(html, null) : null;
                    var body = doc.First("body");
                    if (body == null) return false;
                    var bs = index.Style(body, hs);
                    return (bs.authorBackground && bs.hasBackground) || (hs != null && hs.authorBackground && hs.hasBackground);
                }
                case WebReqKind.Paragraphs:
                {
                    int n = 0;
                    foreach (var p in doc.Elements("p")) if (p.InnerText().Length > 0) n++;
                    return n >= r.number;
                }
                case WebReqKind.NavLinks:
                    foreach (var nav in doc.Elements("nav"))
                    {
                        int n = 0;
                        foreach (var a in nav.Elements("a")) if (!string.IsNullOrEmpty(a.Attr("href"))) n++;
                        if (n >= r.number) return true;
                    }
                    return false;
                case WebReqKind.FooterContains:
                    foreach (var p in pages.Values)
                        foreach (var f in p.doc.Elements("footer")) if (Has(f.InnerText(), r.text)) return true;
                    return false;
            }
            return false;
        }
    }
}
