using System.Text;

namespace NexusIT.Game
{
    /// <summary>
    /// Syntax colours for the web studio editor. Returns TMP rich text where every piece of the player's code sits
    /// inside &lt;noparse&gt;, so the coloured copy has exactly the same glyphs as the text being typed.
    /// </summary>
    public static class WebSyntax
    {
        const string Tag = "#7DD3FC", Attr = "#C4B5FD", Str = "#FCD34D", Comment = "#6B7280", Text = "#E5E7EB",
                     Sel = "#F9A8D4", Prop = "#7DD3FC", Val = "#FCD34D", Punct = "#9CA3AF", Entity = "#86EFAC";

        public static string Highlight(string code, bool css)
        {
            var sb = new StringBuilder(code.Length * 2);
            if (css) Css(code, sb); else Html(code, sb);
            return sb.ToString();
        }

        static void Seg(StringBuilder sb, string color, string s)
        {
            if (s.Length == 0) return;
            // "</noparse>" typed by the player would end the literal block early; break it with a zero-width tag.
            s = s.Replace("</noparse>", "</no</noparse><noparse>parse>");
            sb.Append("<color=").Append(color).Append("><noparse>").Append(s).Append("</noparse></color>");
        }

        static void Html(string s, StringBuilder sb)
        {
            int i = 0, n = s.Length;
            while (i < n)
            {
                if (s[i] == '<')
                {
                    if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0)
                    {
                        int end = s.IndexOf("-->", i + 4, System.StringComparison.Ordinal);
                        end = end < 0 ? n : end + 3;
                        Seg(sb, Comment, s.Substring(i, end - i));
                        i = end;
                        continue;
                    }
                    int close = s.IndexOf('>', i);
                    int next = s.IndexOf('<', i + 1);
                    if (close < 0 || (next >= 0 && next < close)) close = (next < 0 ? n : next) - 1;
                    TagBody(s.Substring(i, close - i + 1), sb);
                    i = close + 1;
                    continue;
                }
                if (s[i] == '&')
                {
                    int semi = s.IndexOf(';', i);
                    if (semi > i && semi - i < 10) { Seg(sb, Entity, s.Substring(i, semi - i + 1)); i = semi + 1; continue; }
                }
                int stop = i;
                while (stop < n && s[stop] != '<' && s[stop] != '&') stop++;
                if (stop == i) stop++;
                Seg(sb, Text, s.Substring(i, stop - i));
                i = stop;
            }
        }

        static void TagBody(string t, StringBuilder sb)
        {
            // <name attr="value"> : name in tag colour, attributes and strings in their own colours.
            int i = 0, n = t.Length;
            int nameEnd = 1;
            while (nameEnd < n && (t[nameEnd] == '/' || t[nameEnd] == '!' || char.IsLetterOrDigit(t[nameEnd]) || t[nameEnd] == '-')) nameEnd++;
            Seg(sb, Tag, t.Substring(0, nameEnd));
            i = nameEnd;
            while (i < n)
            {
                char c = t[i];
                if (c == '"' || c == '\'')
                {
                    int end = t.IndexOf(c, i + 1);
                    end = end < 0 ? n : end + 1;
                    Seg(sb, Str, t.Substring(i, end - i));
                    i = end;
                }
                else if (c == '>' || c == '/' || c == '=')
                {
                    Seg(sb, c == '=' ? Punct : Tag, c.ToString());
                    i++;
                }
                else
                {
                    int stop = i;
                    while (stop < n && t[stop] != '"' && t[stop] != '\'' && t[stop] != '>' && t[stop] != '=' && t[stop] != '/') stop++;
                    Seg(sb, Attr, t.Substring(i, stop - i));
                    i = stop;
                }
            }
        }

        static void Css(string s, StringBuilder sb)
        {
            int i = 0, n = s.Length;
            bool inBlock = false, inValue = false;
            while (i < n)
            {
                if (i + 1 < n && s[i] == '/' && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, System.StringComparison.Ordinal);
                    end = end < 0 ? n : end + 2;
                    Seg(sb, Comment, s.Substring(i, end - i));
                    i = end;
                    continue;
                }
                char c = s[i];
                if (c == '{' || c == '}' || c == ':' || c == ';')
                {
                    if (c == '{') { inBlock = true; inValue = false; }
                    else if (c == '}') { inBlock = false; inValue = false; }
                    else if (c == ':' && inBlock) inValue = true;
                    else if (c == ';') inValue = false;
                    Seg(sb, Punct, c.ToString());
                    i++;
                    continue;
                }
                int stop = i;
                while (stop < n && "{}:;".IndexOf(s[stop]) < 0 && !(stop + 1 < n && s[stop] == '/' && s[stop + 1] == '*')) stop++;
                if (stop == i) stop++;
                Seg(sb, !inBlock ? Sel : inValue ? Val : Prop, s.Substring(i, stop - i));
                i = stop;
            }
        }
    }
}
