using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 10: a small, honest HTML/CSS engine for the in-game web studio. It parses the player's real files,
    /// reports mistakes with line numbers (the "debugger"), computes styles, and lets customer requirements be checked.
    /// It is a subset on purpose: common tags, simple selectors, the usual text/box properties. JavaScript is not run.
    /// Pure C#, deterministic, no engine types — the renderer lives in the Game layer.
    /// </summary>
    public sealed class WebNode
    {
        public string tag;              // lower case; null for a text node; "#document" for the root
        public string text;             // text nodes only (entities already decoded)
        public List<KeyValuePair<string, string>> attrs;
        public readonly List<WebNode> children = new List<WebNode>();
        public WebNode parent;
        public int line;

        public bool IsText => tag == null;

        public string Attr(string name)
        {
            if (attrs == null) return null;
            foreach (var a in attrs) if (a.Key == name) return a.Value;
            return null;
        }

        public bool HasClass(string cls)
        {
            var c = Attr("class");
            if (string.IsNullOrEmpty(c)) return false;
            foreach (var part in c.Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                if (part == cls) return true;
            return false;
        }

        public IEnumerable<WebNode> Descendants()
        {
            foreach (var c in children)
            {
                yield return c;
                foreach (var d in c.Descendants()) yield return d;
            }
        }

        public IEnumerable<WebNode> Elements(string tagName)
        {
            foreach (var d in Descendants()) if (d.tag == tagName) yield return d;
        }

        public WebNode First(string tagName)
        {
            foreach (var d in Elements(tagName)) return d;
            return null;
        }

        /// <summary>All text inside, whitespace collapsed.</summary>
        public string InnerText()
        {
            var sb = new StringBuilder();
            Collect(this, sb);
            return WebHtml.Collapse(sb.ToString()).Trim();
        }

        static void Collect(WebNode n, StringBuilder sb)
        {
            if (n.IsText) { sb.Append(n.text); return; }
            if (n.tag == "br") sb.Append(' ');
            if (n.tag == "script" || n.tag == "style") return;
            foreach (var c in n.children) Collect(c, sb);
        }
    }

    public struct WebIssue
    {
        public string file;
        public int line;
        public bool error;              // false = warning (no penalty)
        public string message;

        public override string ToString() => $"{file}:{line} {(error ? "Fehler" : "Hinweis")}: {message}";
    }

    // ====================================================================== HTML

    public static class WebHtml
    {
        static readonly HashSet<string> VoidTags = new HashSet<string> { "br", "hr", "img", "meta", "link", "input" };

        public static readonly HashSet<string> KnownTags = new HashSet<string>
        {
            "html", "head", "title", "meta", "link", "style", "script", "body", "header", "nav", "main", "section", "article",
            "aside", "footer", "div", "span", "p", "h1", "h2", "h3", "h4", "h5", "h6", "ul", "ol", "li", "a", "b", "strong",
            "i", "em", "u", "small", "br", "hr", "img", "button", "table", "thead", "tbody", "tr", "td", "th", "blockquote",
            "code", "pre", "label", "input", "address", "mark",
        };

        public static WebNode Parse(string html, string file, List<WebIssue> issues)
        {
            var root = new WebNode { tag = "#document", line = 1 };
            var stack = new List<WebNode> { root };
            html = html ?? "";
            int i = 0, line = 1, n = html.Length;
            var text = new StringBuilder();
            int textLine = 1;

            void Issue(int ln, bool err, string msg) => issues?.Add(new WebIssue { file = file, line = ln, error = err, message = msg });
            WebNode Top() => stack[stack.Count - 1];
            void FlushText()
            {
                if (text.Length == 0) return;
                Top().children.Add(new WebNode { text = Decode(text.ToString()), parent = Top(), line = textLine });
                text.Clear();
            }
            void Advance(int to)
            {
                for (; i < to && i < n; i++) if (html[i] == '\n') line++;
            }

            while (i < n)
            {
                char ch = html[i];
                if (ch != '<')
                {
                    if (text.Length == 0) textLine = line;
                    text.Append(ch);
                    if (ch == '\n') line++;
                    i++;
                    continue;
                }

                // Comment
                if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
                {
                    FlushText();
                    int end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                    if (end < 0) { Issue(line, true, "Kommentar <!-- wird nicht mit --> geschlossen."); Advance(n); break; }
                    Advance(end + 3);
                    continue;
                }
                // Doctype and other declarations
                if (i + 1 < n && html[i + 1] == '!')
                {
                    FlushText();
                    int end = html.IndexOf('>', i);
                    Advance(end < 0 ? n : end + 1);
                    continue;
                }

                bool closing = i + 1 < n && html[i + 1] == '/';
                int nameStart = i + (closing ? 2 : 1);
                if (nameStart >= n || !char.IsLetter(html[nameStart]))
                {
                    // A lone '<' in text, e.g. "3 < 5".
                    if (text.Length == 0) textLine = line;
                    text.Append(ch);
                    i++;
                    continue;
                }

                FlushText();
                int tagLine = line;
                int close = FindTagEnd(html, nameStart);
                if (close < 0)
                {
                    Issue(tagLine, true, "Tag ohne schließendes '>'.");
                    Advance(n);
                    break;
                }
                string inside = html.Substring(nameStart, close - nameStart);
                Advance(close + 1);

                int nameEnd = 0;
                while (nameEnd < inside.Length && (char.IsLetterOrDigit(inside[nameEnd]) || inside[nameEnd] == '-')) nameEnd++;
                string name = inside.Substring(0, nameEnd).ToLowerInvariant();

                if (closing)
                {
                    if (VoidTags.Contains(name)) continue; // </br> and friends: harmless
                    int at = -1;
                    for (int k = stack.Count - 1; k > 0; k--) if (stack[k].tag == name) { at = k; break; }
                    if (at < 0) { Issue(tagLine, true, $"</{name}> ohne öffnendes <{name}>."); continue; }
                    for (int k = stack.Count - 1; k > at; k--)
                        if (!OptionalClose(stack[k].tag))
                            Issue(stack[k].line, true, $"<{stack[k].tag}> (Zeile {stack[k].line}) wird nicht geschlossen, bevor </{name}> kommt.");
                    stack.RemoveRange(at, stack.Count - at);
                    continue;
                }

                bool selfClosing = inside.EndsWith("/");
                var node = new WebNode { tag = name, line = tagLine, parent = Top(), attrs = ParseAttrs(inside.Substring(nameEnd).TrimEnd('/'), tagLine, file, issues) };
                if (!KnownTags.Contains(name)) Issue(tagLine, false, $"Unbekanntes Tag <{name}> – die Vorschau zeigt nur seinen Inhalt.");

                // <li> and <p> close an open sibling of the same kind, like a browser does.
                if ((name == "li" || name == "p") && Top().tag == name) stack.RemoveAt(stack.Count - 1);
                node.parent = Top();
                Top().children.Add(node);

                if (name == "style" || name == "script")
                {
                    string endTag = "</" + name;
                    int end = html.IndexOf(endTag, i, StringComparison.OrdinalIgnoreCase);
                    if (end < 0) { Issue(tagLine, true, $"<{name}> wird nicht geschlossen."); end = n; }
                    node.children.Add(new WebNode { text = html.Substring(i, end - i), parent = node, line = line });
                    Advance(end);
                    int gt = end < n ? html.IndexOf('>', end) : -1;
                    Advance(gt < 0 ? n : gt + 1);
                    if (name == "script") Issue(tagLine, false, "JavaScript wird in der Vorschau nicht ausgeführt (im echten Browser schon).");
                    continue;
                }
                if (!selfClosing && !VoidTags.Contains(name)) stack.Add(node);
            }
            FlushText();
            for (int k = stack.Count - 1; k > 0; k--)
                if (!OptionalClose(stack[k].tag)) Issue(stack[k].line, true, $"<{stack[k].tag}> aus Zeile {stack[k].line} wird nie geschlossen.");
            return root;
        }

        static bool OptionalClose(string tag) => tag == "html" || tag == "body" || tag == "head" || tag == "li" || tag == "p";

        static int FindTagEnd(string s, int from)
        {
            char quote = '\0';
            for (int k = from; k < s.Length; k++)
            {
                char c = s[k];
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (c == '"' || c == '\'') quote = c;
                else if (c == '>') return k;
                else if (c == '<') return -1;
            }
            return -1;
        }

        static List<KeyValuePair<string, string>> ParseAttrs(string s, int line, string file, List<WebIssue> issues)
        {
            var list = new List<KeyValuePair<string, string>>();
            int i = 0;
            while (i < s.Length)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                int start = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '=') i++;
                if (i == start) { i++; continue; }
                string key = s.Substring(start, i - start).ToLowerInvariant();
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                string value = "";
                if (i < s.Length && s[i] == '=')
                {
                    i++;
                    while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                    if (i < s.Length && (s[i] == '"' || s[i] == '\''))
                    {
                        char q = s[i++];
                        int end = s.IndexOf(q, i);
                        if (end < 0) { issues?.Add(new WebIssue { file = file, line = line, error = true, message = $"Anführungszeichen bei {key}= wird nicht geschlossen." }); end = s.Length; }
                        value = s.Substring(i, end - i);
                        i = end + 1;
                    }
                    else
                    {
                        int vs = i;
                        while (i < s.Length && !char.IsWhiteSpace(s[i])) i++;
                        value = s.Substring(vs, i - vs);
                    }
                }
                list.Add(new KeyValuePair<string, string>(key, Decode(value)));
            }
            return list;
        }

        public static string Collapse(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (c == ' ' || c == '\n' || c == '\r' || c == '\t') { if (!space) sb.Append(' '); space = true; }
                else { sb.Append(c); space = false; }
            }
            return sb.ToString();
        }

        static readonly Dictionary<string, string> Entities = new Dictionary<string, string>
        {
            { "amp", "&" }, { "lt", "<" }, { "gt", ">" }, { "quot", "\"" }, { "apos", "'" }, { "nbsp", "\u00A0" },
            { "copy", "©" }, { "euro", "€" }, { "auml", "ä" }, { "ouml", "ö" }, { "uuml", "ü" }, { "Auml", "Ä" },
            { "Ouml", "Ö" }, { "Uuml", "Ü" }, { "szlig", "ß" }, { "ndash", "–" }, { "mdash", "—" }, { "middot", "·" },
        };

        public static string Decode(string s)
        {
            if (s.IndexOf('&') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '&')
                {
                    int semi = s.IndexOf(';', i + 1);
                    if (semi > i + 1 && semi - i <= 10)
                    {
                        string name = s.Substring(i + 1, semi - i - 1);
                        string rep = null;
                        if (name.StartsWith("#x") || name.StartsWith("#X"))
                        {
                            if (int.TryParse(name.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp) && cp > 0 && cp < 0x110000) rep = char.ConvertFromUtf32(cp);
                        }
                        else if (name.StartsWith("#"))
                        {
                            if (int.TryParse(name.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cp) && cp > 0 && cp < 0x110000) rep = char.ConvertFromUtf32(cp);
                        }
                        else Entities.TryGetValue(name, out rep);
                        if (rep != null) { sb.Append(rep); i = semi; continue; }
                    }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }

    // ====================================================================== CSS

    public sealed class CssCompound
    {
        public string tag;              // null or "*" = any
        public string id;
        public readonly List<string> classes = new List<string>();
        public bool never;              // pseudo-classes like :hover never match in the static preview

        public bool Matches(WebNode n)
        {
            if (never || n == null || n.IsText) return false;
            if (tag != null && tag != "*" && n.tag != tag) return false;
            if (id != null && n.Attr("id") != id) return false;
            foreach (var c in classes) if (!n.HasClass(c)) return false;
            return true;
        }
    }

    public sealed class CssSelector
    {
        public readonly List<CssCompound> parts = new List<CssCompound>();   // descendant chain, last = subject
        public int specificity;

        public bool Matches(WebNode n)
        {
            if (parts.Count == 0 || !parts[parts.Count - 1].Matches(n)) return false;
            var cur = n.parent;
            for (int k = parts.Count - 2; k >= 0; k--)
            {
                while (cur != null && !parts[k].Matches(cur)) cur = cur.parent;
                if (cur == null) return false;
                cur = cur.parent;
            }
            return true;
        }
    }

    public sealed class CssRule
    {
        public readonly List<CssSelector> selectors = new List<CssSelector>();
        public readonly List<KeyValuePair<string, string>> decls = new List<KeyValuePair<string, string>>();
        public int order;
        public int line;
        public string file;
    }

    public static class WebCss
    {
        public static readonly HashSet<string> KnownProps = new HashSet<string>
        {
            "color", "background", "background-color", "font-size", "font-weight", "font-style", "font-family", "text-align",
            "text-decoration", "padding", "padding-top", "padding-right", "padding-bottom", "padding-left", "margin",
            "margin-top", "margin-bottom", "margin-left", "margin-right", "border", "border-radius", "border-color",
            "border-width", "display", "line-height", "width", "max-width", "height", "list-style", "letter-spacing",
            "text-transform", "box-shadow", "gap", "cursor",
        };

        public static List<CssRule> Parse(string css, string file, List<WebIssue> issues, int startLine = 1, int orderBase = 0)
        {
            var rules = new List<CssRule>();
            css = css ?? "";
            int i = 0, line = startLine, n = css.Length, order = orderBase;
            void Issue(int ln, bool err, string msg) => issues?.Add(new WebIssue { file = file, line = ln, error = err, message = msg });

            while (i < n)
            {
                SkipSpaceAndComments(css, ref i, ref line, issues, file);
                if (i >= n) break;
                int ruleLine = line;
                if (css[i] == '}') { Issue(line, true, "'}' ohne passende '{'."); i++; continue; }

                if (css[i] == '@')
                {
                    // At-rules are skipped: @media / @import etc. are not part of the preview.
                    int brace = css.IndexOf('{', i), semi = css.IndexOf(';', i);
                    string at = css.Substring(i, Math.Max(0, Math.Min(brace < 0 ? n : brace, semi < 0 ? n : semi) - i)).Trim();
                    Issue(ruleLine, false, $"{at.Split(' ')[0]} wird in der Vorschau ignoriert.");
                    if (semi >= 0 && (brace < 0 || semi < brace)) { Count(css, i, semi + 1, ref line); i = semi + 1; continue; }
                    if (brace < 0) { Count(css, i, n, ref line); i = n; break; }
                    int depth = 0, k = brace;
                    for (; k < n; k++) { if (css[k] == '{') depth++; else if (css[k] == '}' && --depth == 0) break; }
                    Count(css, i, Math.Min(n, k + 1), ref line);
                    i = Math.Min(n, k + 1);
                    continue;
                }

                int open = css.IndexOf('{', i);
                int stray = css.IndexOf('}', i);
                if (open < 0 || (stray >= 0 && stray < open))
                {
                    Issue(ruleLine, true, "Selektor ohne '{'.");
                    int stop = stray < 0 ? n : stray + 1;
                    Count(css, i, stop, ref line);
                    i = stop;
                    continue;
                }
                string selText = css.Substring(i, open - i);
                Count(css, i, open + 1, ref line);
                i = open + 1;
                int endBrace = css.IndexOf('}', i);
                bool unclosed = endBrace < 0;
                if (unclosed) { Issue(ruleLine, true, "Regel wird nicht mit '}' geschlossen."); endBrace = n; }
                string body = css.Substring(i, endBrace - i);

                var rule = new CssRule { order = order++, line = ruleLine, file = file };
                foreach (var raw in selText.Split(','))
                {
                    var sel = ParseSelector(raw.Trim());
                    if (sel == null) { Issue(ruleLine, true, $"Ungültiger Selektor „{raw.Trim()}“."); continue; }
                    rule.selectors.Add(sel);
                }
                ParseDecls(body, line, file, issues, rule.decls);
                Count(css, i, Math.Min(n, endBrace + 1), ref line);
                i = Math.Min(n, endBrace + 1);
                if (rule.selectors.Count > 0) rules.Add(rule);
            }
            return rules;
        }

        /// <summary>Declarations of a rule body or a style="" attribute.</summary>
        public static void ParseDecls(string body, int line, string file, List<WebIssue> issues, List<KeyValuePair<string, string>> into)
        {
            body = StripComments(body);
            int ln = line;
            foreach (var part in body.Split(';'))
            {
                int here = ln;
                foreach (char c in part) if (c == '\n') ln++;
                string d = part.Trim();
                if (d.Length == 0) continue;
                int colon = d.IndexOf(':');
                int declLine = here + CountLeadingNewlines(part);
                if (colon <= 0) { issues?.Add(new WebIssue { file = file, line = declLine, error = true, message = $"„{Short(d)}“: Doppelpunkt fehlt (Eigenschaft: Wert;)." }); continue; }
                string prop = d.Substring(0, colon).Trim().ToLowerInvariant();
                string val = d.Substring(colon + 1).Trim();
                if (val.EndsWith("!important")) val = val.Substring(0, val.Length - 10).Trim();
                if (val.Length == 0) { issues?.Add(new WebIssue { file = file, line = declLine, error = true, message = $"{prop}: Wert fehlt." }); continue; }
                if (!KnownProps.Contains(prop)) issues?.Add(new WebIssue { file = file, line = declLine, error = false, message = $"Unbekannte Eigenschaft „{prop}“ – wird ignoriert." });
                else if ((prop == "color" || prop == "background-color") && !WebColor.TryParse(val, out _))
                    issues?.Add(new WebIssue { file = file, line = declLine, error = true, message = $"„{val}“ ist keine gültige Farbe." });
                into.Add(new KeyValuePair<string, string>(prop, val));
            }
        }

        static int CountLeadingNewlines(string s)
        {
            int c = 0;
            foreach (char ch in s) { if (ch == '\n') c++; else if (!char.IsWhiteSpace(ch)) break; }
            return c;
        }

        static string Short(string s) => s.Length > 30 ? s.Substring(0, 30) + "…" : s;

        static CssSelector ParseSelector(string s)
        {
            if (s.Length == 0) return null;
            var sel = new CssSelector();
            foreach (var token in s.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token == ">" || token == "+" || token == "~") continue; // treated as descendant: close enough for the preview
                var c = new CssCompound();
                string t = token;
                int colon = t.IndexOf(':');
                if (colon >= 0) { c.never = true; t = t.Substring(0, colon); }
                int k = 0;
                while (k < t.Length)
                {
                    char kind = t[k];
                    int start = kind == '.' || kind == '#' ? k + 1 : k;
                    int end = start;
                    while (end < t.Length && t[end] != '.' && t[end] != '#') end++;
                    string name = t.Substring(start, end - start);
                    if (name.Length == 0 && kind != '*') return null;
                    foreach (char ch in name) if (!(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '*')) return null;
                    if (kind == '.') { c.classes.Add(name); sel.specificity += 10; }
                    else if (kind == '#') { c.id = name; sel.specificity += 100; }
                    else { c.tag = name.ToLowerInvariant(); if (name != "*") sel.specificity += 1; }
                    k = end;
                }
                sel.parts.Add(c);
            }
            return sel.parts.Count > 0 ? sel : null;
        }

        static void SkipSpaceAndComments(string s, ref int i, ref int line, List<WebIssue> issues, string file)
        {
            while (i < s.Length)
            {
                if (s[i] == '\n') { line++; i++; }
                else if (char.IsWhiteSpace(s[i])) i++;
                else if (i + 1 < s.Length && s[i] == '/' && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0) { issues?.Add(new WebIssue { file = file, line = line, error = true, message = "Kommentar /* wird nicht mit */ geschlossen." }); Count(s, i, s.Length, ref line); i = s.Length; return; }
                    Count(s, i, end + 2, ref line);
                    i = end + 2;
                }
                else return;
            }
        }

        static string StripComments(string s)
        {
            if (s.IndexOf("/*", StringComparison.Ordinal) < 0) return s;
            var sb = new StringBuilder();
            int i = 0;
            while (i < s.Length)
            {
                int st = s.IndexOf("/*", i, StringComparison.Ordinal);
                if (st < 0) { sb.Append(s, i, s.Length - i); break; }
                sb.Append(s, i, st - i);
                int end = s.IndexOf("*/", st + 2, StringComparison.Ordinal);
                if (end < 0) break;
                for (int k = st; k < end; k++) if (s[k] == '\n') sb.Append('\n'); // keep line numbers
                i = end + 2;
            }
            return sb.ToString();
        }

        static void Count(string s, int from, int to, ref int line)
        {
            for (int k = from; k < to && k < s.Length; k++) if (s[k] == '\n') line++;
        }
    }

    // ====================================================================== styles

    public struct WebColor
    {
        public byte r, g, b, a;

        public WebColor(byte r, byte g, byte b, byte a = 255) { this.r = r; this.g = g; this.b = b; this.a = a; }

        public string Hex => $"#{r:X2}{g:X2}{b:X2}";

        static readonly Dictionary<string, string> Named = new Dictionary<string, string>
        {
            { "black", "#000000" }, { "white", "#ffffff" }, { "red", "#ff0000" }, { "green", "#008000" }, { "blue", "#0000ff" },
            { "yellow", "#ffff00" }, { "orange", "#ffa500" }, { "purple", "#800080" }, { "gray", "#808080" }, { "grey", "#808080" },
            { "silver", "#c0c0c0" }, { "navy", "#000080" }, { "teal", "#008080" }, { "maroon", "#800000" }, { "olive", "#808000" },
            { "lime", "#00ff00" }, { "aqua", "#00ffff" }, { "fuchsia", "#ff00ff" }, { "pink", "#ffc0cb" }, { "brown", "#a52a2a" },
            { "beige", "#f5f5dc" }, { "gold", "#ffd700" }, { "darkgreen", "#006400" }, { "darkblue", "#00008b" },
            { "lightgray", "#d3d3d3" }, { "lightgrey", "#d3d3d3" }, { "darkgray", "#a9a9a9" }, { "whitesmoke", "#f5f5f5" },
            { "crimson", "#dc143c" }, { "tomato", "#ff6347" }, { "skyblue", "#87ceeb" }, { "steelblue", "#4682b4" },
            { "forestgreen", "#228b22" }, { "ivory", "#fffff0" }, { "linen", "#faf0e6" }, { "wheat", "#f5deb3" },
            { "chocolate", "#d2691e" }, { "coral", "#ff7f50" }, { "indigo", "#4b0082" }, { "transparent", "#00000000" },
        };

        public static bool TryParse(string s, out WebColor c)
        {
            c = default;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().ToLowerInvariant();
            if (Named.TryGetValue(s, out var hex)) s = hex;
            if (s.StartsWith("rgb"))
            {
                int a = s.IndexOf('('), b = s.IndexOf(')');
                if (a < 0 || b < a) return false;
                var p = s.Substring(a + 1, b - a - 1).Split(',');
                if (p.Length < 3) return false;
                if (!byte.TryParse(p[0].Trim(), out var rr) || !byte.TryParse(p[1].Trim(), out var gg) || !byte.TryParse(p[2].Trim(), out var bb)) return false;
                byte aa = 255;
                if (p.Length > 3 && float.TryParse(p[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var af)) aa = (byte)Math.Max(0, Math.Min(255, (int)(af * 255)));
                c = new WebColor(rr, gg, bb, aa);
                return true;
            }
            if (!s.StartsWith("#")) return false;
            s = s.Substring(1);
            if (s.Length == 3) s = $"{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}";
            if (s.Length != 6 && s.Length != 8) return false;
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return false;
            if (s.Length == 6) c = new WebColor((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            else c = new WebColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }
    }

    public enum WebAlign { Left, Center, Right }

    public sealed class WebStyle
    {
        // inherited
        public WebColor color = new WebColor(0x22, 0x22, 0x22);
        public float fontSize = 16f;
        public bool bold, italic, underline;
        public WebAlign align;
        // not inherited
        public bool hasBackground;
        public bool authorBackground;   // set by the page's own CSS, not by the browser defaults
        public WebColor background;
        public float padTop, padRight, padBottom, padLeft, marginTop, marginBottom;
        public float borderWidth;
        public WebColor borderColor = new WebColor(0x88, 0x88, 0x88);
        public float radius;
        public bool hidden;
        public bool inlineBlock;        // display: inline-block (buttons, nav links laid out in a row)
        public bool row;                // display: flex → children side by side

        public WebStyle InheritFrom()
        {
            return new WebStyle { color = color, fontSize = fontSize, bold = bold, italic = italic, underline = false, align = align };
        }
    }

    /// <summary>A parsed page with its stylesheets (from &lt;style&gt; and linked .css files of the project).</summary>
    public sealed class WebPage
    {
        public string file;
        public WebNode doc;
        public readonly List<CssRule> rules = new List<CssRule>();
        public readonly List<WebIssue> issues = new List<WebIssue>();
        public string Title => doc.First("title")?.InnerText() ?? "";
        public WebNode Body => doc.First("body") ?? doc;

        public static WebPage Load(IReadOnlyList<WebFile> files, string name)
        {
            var page = new WebPage { file = name };
            var f = WebFiles.Find(files, name);
            page.doc = WebHtml.Parse(f?.content ?? "", name, page.issues);
            int order = 0;
            foreach (var n in page.doc.Descendants())
            {
                if (n.tag == "style" && n.children.Count > 0)
                {
                    var r = WebCss.Parse(n.children[0].text, name, page.issues, n.line, order);
                    order += r.Count;
                    page.rules.AddRange(r);
                }
                else if (n.tag == "link" && (n.Attr("rel") ?? "").ToLowerInvariant() == "stylesheet")
                {
                    string href = n.Attr("href") ?? "";
                    var css = WebFiles.Find(files, href);
                    if (css == null) { page.issues.Add(new WebIssue { file = name, line = n.line, error = true, message = $"Stylesheet „{href}“ gibt es im Projekt nicht." }); continue; }
                    var r = WebCss.Parse(css.content, css.name, page.issues, 1, order);
                    order += r.Count;
                    page.rules.AddRange(r);
                }
                else if (n.tag == "a")
                {
                    string href = n.Attr("href");
                    if (href == null) page.issues.Add(new WebIssue { file = name, line = n.line, error = false, message = "Link ohne href." });
                    else if (WebFiles.IsLocalPage(href) && WebFiles.Find(files, href) == null)
                        page.issues.Add(new WebIssue { file = name, line = n.line, error = true, message = $"Link auf „{href}“ – diese Seite gibt es nicht." });
                }
                else if (n.tag == "img" && string.IsNullOrEmpty(n.Attr("alt")))
                    page.issues.Add(new WebIssue { file = name, line = n.line, error = false, message = "Bild ohne alt-Text (wichtig für Barrierefreiheit)." });
            }
            if (page.doc.First("title") == null) page.issues.Add(new WebIssue { file = name, line = 1, error = false, message = "Kein <title> im <head>." });
            return page;
        }

        static readonly Dictionary<string, Action<WebStyle>> Defaults = new Dictionary<string, Action<WebStyle>>
        {
            { "body", s => { s.padTop = s.padRight = s.padBottom = s.padLeft = 12; s.hasBackground = true; s.background = new WebColor(255, 255, 255); } },
            { "h1", s => { s.fontSize = 32; s.bold = true; s.marginTop = 10; s.marginBottom = 10; } },
            { "h2", s => { s.fontSize = 24; s.bold = true; s.marginTop = 10; s.marginBottom = 8; } },
            { "h3", s => { s.fontSize = 19; s.bold = true; s.marginTop = 8; s.marginBottom = 6; } },
            { "h4", s => { s.fontSize = 16; s.bold = true; s.marginTop = 6; s.marginBottom = 4; } },
            { "h5", s => { s.fontSize = 14; s.bold = true; } },
            { "h6", s => { s.fontSize = 12; s.bold = true; } },
            { "p", s => { s.marginTop = 6; s.marginBottom = 6; } },
            { "ul", s => { s.padLeft = 22; s.marginTop = 6; s.marginBottom = 6; } },
            { "ol", s => { s.padLeft = 22; s.marginTop = 6; s.marginBottom = 6; } },
            { "li", s => { s.marginBottom = 2; } },
            { "a", s => { s.color = new WebColor(0x06, 0x45, 0xad); s.underline = true; } },
            { "b", s => s.bold = true }, { "strong", s => s.bold = true },
            { "i", s => s.italic = true }, { "em", s => s.italic = true }, { "u", s => s.underline = true },
            { "small", s => s.fontSize *= 0.82f },
            { "blockquote", s => { s.italic = true; s.padLeft = 18; s.marginTop = 6; s.marginBottom = 6; } },
            { "button", s => { s.hasBackground = true; s.background = new WebColor(0xe4, 0xe4, 0xe4); s.padTop = s.padBottom = 5; s.padLeft = s.padRight = 12; s.borderWidth = 1; s.inlineBlock = true; } },
            { "code", s => { s.hasBackground = true; s.background = new WebColor(0xf0, 0xf0, 0xf0); } },
            { "pre", s => { s.hasBackground = true; s.background = new WebColor(0xf0, 0xf0, 0xf0); s.padTop = s.padBottom = s.padLeft = s.padRight = 8; } },
            { "td", s => { s.padTop = s.padBottom = 3; s.padLeft = s.padRight = 6; } },
            { "th", s => { s.bold = true; s.padTop = s.padBottom = 3; s.padLeft = s.padRight = 6; } },
            { "mark", s => { s.hasBackground = true; s.background = new WebColor(255, 240, 100); } },
        };

        /// <summary>Computed style of an element given its parent's computed style.</summary>
        public WebStyle Style(WebNode n, WebStyle parent)
        {
            var s = parent != null ? parent.InheritFrom() : new WebStyle();
            if (n.tag == "head" || n.tag == "title" || n.tag == "style" || n.tag == "script" || n.tag == "meta" || n.tag == "link") s.hidden = true;
            if (Defaults.TryGetValue(n.tag ?? "", out var def)) def(s);

            // Cascade: specificity, then source order; the style attribute wins.
            var matched = new List<KeyValuePair<int, CssRule>>();
            foreach (var r in rules)
            {
                int best = -1;
                foreach (var sel in r.selectors) if (sel.Matches(n) && sel.specificity > best) best = sel.specificity;
                if (best >= 0) matched.Add(new KeyValuePair<int, CssRule>(best, r));
            }
            matched.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.order.CompareTo(b.Value.order));
            foreach (var m in matched) foreach (var d in m.Value.decls) Apply(s, d.Key, d.Value, parent);
            var inline = n.Attr("style");
            if (!string.IsNullOrEmpty(inline))
            {
                var decls = new List<KeyValuePair<string, string>>();
                WebCss.ParseDecls(inline, n.line, file, null, decls);
                foreach (var d in decls) Apply(s, d.Key, d.Value, parent);
            }
            return s;
        }

        static void Apply(WebStyle s, string prop, string val, WebStyle parent)
        {
            float pf = parent?.fontSize ?? 16f;
            string v = val.ToLowerInvariant();
            switch (prop)
            {
                case "color": if (WebColor.TryParse(val, out var c)) s.color = c; break;
                case "background":
                case "background-color":
                    foreach (var token in prop == "background" ? val.Split(' ') : new[] { val })
                        if (WebColor.TryParse(token, out var bg)) { s.background = bg; s.hasBackground = bg.a > 0; s.authorBackground = true; break; }
                    break;
                case "font-size": if (Length(v, pf, out var fs) && fs > 0) s.fontSize = Math.Min(96f, fs); break;
                case "font-weight": s.bold = v == "bold" || v == "bolder" || (int.TryParse(v, out var w) && w >= 600); break;
                case "font-style": s.italic = v == "italic" || v == "oblique"; break;
                case "text-decoration": s.underline = v.Contains("underline"); break;
                case "text-align": s.align = v == "center" ? WebAlign.Center : v == "right" ? WebAlign.Right : WebAlign.Left; break;
                case "display":
                    s.hidden = v == "none";
                    s.inlineBlock = v == "inline-block" || v == "inline";
                    s.row = v == "flex";
                    break;
                case "padding": Box(v, s.fontSize, out s.padTop, out s.padRight, out s.padBottom, out s.padLeft); break;
                case "padding-top": Length(v, s.fontSize, out s.padTop); break;
                case "padding-right": Length(v, s.fontSize, out s.padRight); break;
                case "padding-bottom": Length(v, s.fontSize, out s.padBottom); break;
                case "padding-left": Length(v, s.fontSize, out s.padLeft); break;
                case "margin": Box(v, s.fontSize, out s.marginTop, out _, out s.marginBottom, out _); break;
                case "margin-top": Length(v, s.fontSize, out s.marginTop); break;
                case "margin-bottom": Length(v, s.fontSize, out s.marginBottom); break;
                case "border":
                    if (v == "none" || v == "0") { s.borderWidth = 0; break; }
                    foreach (var t in val.Split(' '))
                    {
                        if (Length(t.ToLowerInvariant(), s.fontSize, out var bw)) s.borderWidth = bw;
                        else if (WebColor.TryParse(t, out var bc)) s.borderColor = bc;
                    }
                    if (s.borderWidth <= 0) s.borderWidth = 1;
                    break;
                case "border-width": Length(v, s.fontSize, out s.borderWidth); break;
                case "border-color": if (WebColor.TryParse(val, out var bcol)) s.borderColor = bcol; break;
                case "border-radius": Length(v, s.fontSize, out s.radius); break;
            }
        }

        static void Box(string v, float em, out float t, out float r, out float b, out float l)
        {
            var p = v.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var x = new float[p.Length];
            for (int i = 0; i < p.Length; i++) Length(p[i], em, out x[i]);
            t = r = b = l = 0;
            if (p.Length == 1) t = r = b = l = x[0];
            else if (p.Length == 2) { t = b = x[0]; r = l = x[1]; }
            else if (p.Length == 3) { t = x[0]; r = l = x[1]; b = x[2]; }
            else if (p.Length >= 4) { t = x[0]; r = x[1]; b = x[2]; l = x[3]; }
        }

        public static bool Length(string v, float em, out float px)
        {
            px = 0;
            v = v.Trim();
            if (v == "0" || v == "auto") return true;
            float mul = 1f;
            string num = v;
            if (v.EndsWith("px")) num = v.Substring(0, v.Length - 2);
            else if (v.EndsWith("rem")) { num = v.Substring(0, v.Length - 3); mul = 16f; }
            else if (v.EndsWith("em")) { num = v.Substring(0, v.Length - 2); mul = em; }
            else if (v.EndsWith("pt")) { num = v.Substring(0, v.Length - 2); mul = 4f / 3f; }
            else if (v.EndsWith("%")) return false;
            if (!float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return false;
            px = Math.Max(0f, Math.Min(400f, f * mul));
            return true;
        }
    }

    public static class WebFiles
    {
        public const int MaxFiles = 6;
        public const int MaxChars = 12000;

        /// <summary>A deterministic snapshot identifier; a submission may not silently publish someone else's newer edit.</summary>
        public static string Fingerprint(IEnumerable<WebFile> files)
        {
            var ordered = new List<WebFile>(files);
            ordered.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream, Encoding.UTF8, true))
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                foreach (var f in ordered)
                {
                    writer.Write(f.name ?? "");
                    writer.Write(f.content ?? "");
                }
                writer.Flush();
                return Convert.ToBase64String(hash.ComputeHash(stream.ToArray()));
            }
        }

        /// <summary>A host acknowledgment must match both the sent content and the current local buffer.</summary>
        public static bool EditConfirmed(bool accepted, IReadOnlyList<WebFile> files, string name, string sent, string local, bool delete = false)
        {
            if (!accepted || sent != local) return false;
            var file = Find(files, name);
            return delete ? file == null : file != null && (file.content ?? "") == sent;
        }

        public static WebFile Find(IReadOnlyList<WebFile> files, string name)
        {
            if (files == null || string.IsNullOrEmpty(name)) return null;
            name = name.Trim();
            if (name.StartsWith("./")) name = name.Substring(2);
            foreach (var f in files) if (string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        public static bool IsLocalPage(string href) =>
            href != null && href.EndsWith(".html", StringComparison.OrdinalIgnoreCase) && href.IndexOf(':') < 0 && href.IndexOf('/') < 0;

        /// <summary>File names stay simple, so they map 1:1 to real files on disk: kontakt.html, style.css.</summary>
        public static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 32) return false;
            int dot = name.LastIndexOf('.');
            if (dot <= 0) return false;
            string ext = name.Substring(dot + 1);
            if (ext != "html" && ext != "css") return false;
            for (int i = 0; i < dot; i++)
            {
                char c = name[i];
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')) return false;
            }
            return true;
        }
    }
}
