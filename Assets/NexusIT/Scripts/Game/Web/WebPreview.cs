using System;
using System.Collections.Generic;
using System.Text;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>
    /// Draws a page of the player's website with uGUI: block elements become boxes (background, padding, border),
    /// runs of inline content become one rich-text label (bold, italic, colours, sizes, clickable links).
    /// It covers the subset the studio teaches; it is not a full browser (no images, no JavaScript, no floats/grids).
    /// </summary>
    public static class WebPreview
    {
        const float Scale = 1f; // CSS px → preview units

        static readonly HashSet<string> Blocks = new HashSet<string>
        {
            "html", "body", "div", "section", "header", "nav", "main", "footer", "article", "aside", "p", "h1", "h2", "h3",
            "h4", "h5", "h6", "ul", "ol", "li", "blockquote", "pre", "table", "thead", "tbody", "tr", "hr", "address", "#document",
        };

        public static Color ToColor(WebColor c) => new Color32(c.r, c.g, c.b, c.a);

        /// <summary>Renders page into content and returns the page background colour.</summary>
        public static Color Render(RectTransform content, IReadOnlyList<WebFile> files, string pageName, Action<string> onLink)
        {
            UiKit.Clear(content);
            var page = WebPage.Load(files, pageName);
            var html = page.doc.First("html");
            var htmlStyle = html != null ? page.Style(html, null) : new WebStyle();
            var body = page.doc.First("body");
            var bodyStyle = body != null ? page.Style(body, htmlStyle) : DefaultBody();
            Color bg = Color.white;
            if (bodyStyle.authorBackground && bodyStyle.hasBackground) bg = ToColor(bodyStyle.background);
            else if (htmlStyle.authorBackground && htmlStyle.hasBackground) bg = ToColor(htmlStyle.background);

            var ctx = new Ctx { page = page, onLink = onLink };
            if (body != null) RenderChildren(content, body, bodyStyle, ctx, bodyStyle);
            else RenderChildren(content, page.doc, bodyStyle, ctx, bodyStyle);
            var pad = content.GetComponent<VerticalLayoutGroup>();
            if (pad != null)
            {
                pad.padding = new RectOffset(Px(bodyStyle.padLeft), Px(bodyStyle.padRight), Px(bodyStyle.padTop), Px(bodyStyle.padBottom));
            }
            if (content.childCount == 0)
            {
                var empty = Label(content, "<i>(Diese Seite ist leer.)</i>", new WebStyle { color = new WebColor(0x88, 0x88, 0x88) }, ctx);
                empty.alignment = TextAlignmentOptions.Center;
            }
            return bg;
        }

        static WebStyle DefaultBody() => new WebStyle { padTop = 12, padRight = 12, padBottom = 12, padLeft = 12 };

        sealed class Ctx
        {
            public WebPage page;
            public Action<string> onLink;
            public int nodes;
        }

        static int Px(float v) => Mathf.RoundToInt(v * Scale);

        static void RenderChildren(RectTransform parent, WebNode node, WebStyle style, Ctx ctx, WebStyle blockStyle, string prefix = null)
        {
            var run = new StringBuilder();
            bool runHasText = false;
            if (prefix != null) run.Append(prefix);

            void Flush()
            {
                if (runHasText) Label(parent, run.ToString().Trim(), blockStyle, ctx);
                run.Clear();
                runHasText = false;
            }

            int liIndex = 0;
            foreach (var c in node.children)
            {
                if (++ctx.nodes > 3000) break; // a runaway page must not freeze the game
                if (!c.IsText && Blocks.Contains(c.tag))
                {
                    var cs = ctx.page.Style(c, style);
                    if (cs.hidden) continue;
                    Flush();
                    string pre = null;
                    if (c.tag == "li") pre = node.tag == "ol" ? $"{++liIndex}. " : "•  ";
                    RenderBlock(parent, c, cs, ctx, pre);
                    continue;
                }
                runHasText |= Inline(run, c, style, ctx);
            }
            Flush();
        }

        static void RenderBlock(RectTransform parent, WebNode n, WebStyle s, Ctx ctx, string prefix)
        {
            if (s.marginTop > 0) Spacer(parent, s.marginTop);
            if (n.tag == "hr")
            {
                var line = UiKit.Panel(parent, "hr", new Color(0.7f, 0.7f, 0.7f), rounded: false);
                UiKit.Size(line, -1, 2);
                if (s.marginBottom > 0) Spacer(parent, s.marginBottom);
                return;
            }

            var box = UiKit.Rect(parent, n.tag);
            if (s.hasBackground || s.borderWidth > 0)
            {
                var img = box.gameObject.AddComponent<Image>();
                img.color = s.hasBackground ? ToColor(s.background) : new Color(0, 0, 0, 0);
                if (s.radius > 2) { img.sprite = UiKit.Rounded; img.type = Image.Type.Sliced; }
                img.raycastTarget = false;
                if (s.borderWidth > 0)
                {
                    var o = box.gameObject.AddComponent<Outline>();
                    o.effectColor = ToColor(s.borderColor);
                    o.effectDistance = new Vector2(Mathf.Max(1, s.borderWidth), -Mathf.Max(1, s.borderWidth));
                }
            }
            HorizontalOrVerticalLayoutGroup g;
            bool row = s.row || n.tag == "tr";
            if (row) g = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            else g = box.gameObject.AddComponent<VerticalLayoutGroup>();
            g.padding = new RectOffset(Px(s.padLeft), Px(s.padRight), Px(s.padTop), Px(s.padBottom));
            g.spacing = row ? 10 : 0;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = !row || n.tag == "tr";
            g.childForceExpandHeight = false;
            g.childAlignment = s.align == WebAlign.Center ? TextAnchor.UpperCenter : s.align == WebAlign.Right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            RenderChildren(box, n, s, ctx, s, prefix);
            if (box.childCount == 0 && !s.hasBackground) UnityEngine.Object.Destroy(box.gameObject);
            if (s.marginBottom > 0) Spacer(parent, s.marginBottom);
        }

        static void Spacer(RectTransform parent, float px)
        {
            var sp = UiKit.Rect(parent, "margin");
            UiKit.Size(sp, -1, Px(px));
        }

        /// <summary>Appends rich text for an inline node. Returns true if it produced visible content.</summary>
        static bool Inline(StringBuilder sb, WebNode n, WebStyle parent, Ctx ctx)
        {
            if (n.IsText)
            {
                string t = WebHtml.Collapse(n.text);
                sb.Append("<noparse>").Append(t.Replace("</noparse>", "")).Append("</noparse>");
                return t.Trim().Length > 0;
            }
            if (n.tag == "br") { sb.Append('\n'); return false; }
            var s = ctx.page.Style(n, parent);
            if (s.hidden || n.tag == "script" || n.tag == "style") return false;
            if (n.tag == "img")
            {
                string alt = n.Attr("alt");
                sb.Append($"<color=#888888><i>[Bild{(string.IsNullOrEmpty(alt) ? "" : ": " + alt)}]</i></color>");
                return true;
            }
            if (n.tag == "input")
            {
                sb.Append("<mark=#00000022><noparse> ").Append(n.Attr("placeholder") ?? n.Attr("value") ?? "          ").Append(" </noparse></mark>");
                return true;
            }

            var open = new StringBuilder();
            var close = new StringBuilder();
            void Wrap(string o, string c) { open.Append(o); close.Insert(0, c); }
            if (!SameColor(s.color, parent.color)) Wrap($"<color=#{s.color.r:X2}{s.color.g:X2}{s.color.b:X2}>", "</color>");
            if (Mathf.Abs(s.fontSize - parent.fontSize) > 0.5f) Wrap($"<size={s.fontSize * Scale:0.#}>", "</size>");
            if (s.bold && !parent.bold) Wrap("<b>", "</b>");
            if (s.italic && !parent.italic) Wrap("<i>", "</i>");
            if (s.underline) Wrap("<u>", "</u>");
            if (s.hasBackground) Wrap($"<mark=#{s.background.r:X2}{s.background.g:X2}{s.background.b:X2}66>", "</mark>");
            if (n.tag == "a" && n.Attr("href") != null) Wrap($"<link=\"{n.Attr("href").Replace("\"", "")}\">", "</link>");
            if (n.tag == "button") Wrap("<noparse> </noparse>", "<noparse> </noparse>");

            sb.Append(open);
            bool any = n.tag == "button";
            foreach (var c in n.children) any |= Inline(sb, c, s, ctx);
            sb.Append(close);
            return any;
        }

        static bool SameColor(WebColor a, WebColor b) => a.r == b.r && a.g == b.g && a.b == b.b;

        static TextMeshProUGUI Label(RectTransform parent, string rich, WebStyle s, Ctx ctx)
        {
            var t = UiKit.Label(parent, "text", rich, s.fontSize * Scale, ToColor(s.color));
            t.characterSpacing = 0f;
            t.richText = true;
            t.alignment = s.align == WebAlign.Center ? TextAlignmentOptions.TopGeoAligned : s.align == WebAlign.Right ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
            if (s.align == WebAlign.Center) t.alignment = TextAlignmentOptions.Top;
            var style = FontStyles.Normal;
            if (s.bold) style |= FontStyles.Bold;
            if (s.italic) style |= FontStyles.Italic;
            if (s.underline) style |= FontStyles.Underline;
            t.fontStyle = style;
            t.textWrappingMode = TextWrappingModes.Normal;
            if (rich.Contains("<link="))
            {
                t.raycastTarget = true;
                t.gameObject.AddComponent<WebLinkClick>().onLink = ctx.onLink;
            }
            return t;
        }
    }
}
