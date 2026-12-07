using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamShared {
    // Draws a parsed Markdown page the way GitHub shows a README: margins in em, headings with a
    // rule under the first two levels, lists in a 2em gutter, quotes and alerts with a bar on the
    // left, code on a light gray card with syntax colors and a copy button, tables with thin
    // borders and striped rows. Every container is a layout group whose children size their own
    // height, so a page grows with its text.
    internal sealed class HamWebView {
        sealed class Kind {
            internal string Id, Title, Fallback;
            internal Color Color;
            internal char Icon;
        }

        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>();
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string> {
            { "summary", "abstract" }, { "tldr", "abstract" }, { "hint", "tip" }, { "check", "success" }, { "done", "success" },
            { "help", "question" }, { "faq", "question" }, { "attention", "warning" }, { "fail", "failure" }, { "missing", "failure" },
            { "error", "danger" }, { "cite", "quote" },
        };

        static HamWebView() {
            // GitHub's five alerts in GitHub's colors, then the other kinds of Obsidian. The titles
            // are English; the mod passes the titles of the player's language in as a label.
            Add("note", "Note", "0969da", '\uE946', "ⓘ");
            Add("tip", "Tip", "1a7f37", '\uEA80', "★");
            Add("important", "Important", "8250df", '\uE8BD', "❗");
            Add("warning", "Warning", "9a6700", '\uE7BA', "▲");
            Add("caution", "Caution", "d1242f", '\uE783', "⛔");
            Add("info", "Info", "0969da", '\uE946', "ⓘ");
            Add("todo", "To do", "0969da", '\uE73A', "☑");
            Add("abstract", "Summary", "1b7c83", '\uE8A5', "≡");
            Add("success", "Success", "1a7f37", '\uE930', "✔");
            Add("question", "Question", "bc4c00", '\uE9CE', "?");
            Add("failure", "Failure", "d1242f", '\uE711', "✖");
            Add("danger", "Danger", "d1242f", '\uE945', "⚡");
            Add("bug", "Bug", "d1242f", '\uEBE8', "✖");
            Add("example", "Example", "8250df", '\uE8FD', "≡");
            Add("quote", "Quote", "59636e", '\0', "“");
        }

        static void Add(string id, string title, string color, char icon, string fallback) {
            Kinds[id] = new Kind { Id = id, Title = title, Color = HamWeb.Hex(color), Icon = icon, Fallback = fallback };
        }

        // The code points of the icon font the page uses, for the test entry.
        internal static IEnumerable<char> IconChars => Kinds.Values.Select(k => k.Icon).Where(c => c != '\0')
            .Concat(new[] { Icon.Copy, Icon.Check, Icon.Right, Icon.Down, Icon.Box, Icon.BoxChecked, Icon.Close, Icon.Photo, Icon.Globe });

        internal static class Icon {
            internal const char Copy = '\uE8C8', Check = '\uE73E', Right = '\uE76C', Down = '\uE70D', Box = '\uE739', BoxChecked = '\uE73D', Close = '\uE711', Photo = '\uEB9F', Globe = '\uE774';
        }

        static readonly string[] Bullets = { "•", "◦", "▪" };

        readonly string dir;
        readonly Action<string> open;
        readonly Func<string, string> label;
        internal readonly List<Action> Folds = new List<Action>();
        internal readonly List<Action> Copies = new List<Action>();
        internal readonly List<GameObject> CopyButtons = new List<GameObject>();
        internal readonly List<string> Links = new List<string>();
        internal readonly Dictionary<string, RectTransform> Anchors = new Dictionary<string, RectTransform>();
        internal readonly List<HamTipSpot> Tips = new List<HamTipSpot>();
        internal int Missing;
        internal readonly List<HamClip> Clips = new List<HamClip>();

        // label turns the id of a callout kind ("note", "tip", ...) into its title, or gives null
        // for the English one.
        internal HamWebView(string dir, Action<string> open, Func<string, string> label) {
            this.dir = dir;
            this.open = open;
            this.label = label;
        }

        internal void Draw(Transform body, List<HamMdBlock> blocks, float width) {
            Blocks(body, blocks, width, HamWeb.Fg, 0, false);
        }

        // ---- blocks and margins ----

        // Margins collapse as on the web: the gap between two blocks is the larger of the bottom
        // margin of the first and the top margin of the second. Inside a list item the blocks
        // stand closer, and a nested list follows its item's text at once.
        void Blocks(Transform into, List<HamMdBlock> blocks, float width, Color color, int depth, bool inItem) {
            float pending = -1;
            foreach (var b in blocks) {
                float top, bottom;
                switch (b.Kind) {
                    case HamMdBlockKind.Heading: top = HamWeb.Em(1.5f); bottom = HamWeb.Em(1f); break;
                    case HamMdBlockKind.Rule: top = bottom = HamWeb.Em(1.5f); break;
                    default: top = 0; bottom = HamWeb.Em(1f); break;
                }
                if (inItem) {
                    top = b.Kind == HamMdBlockKind.List ? 0 : HamWeb.Em(.5f);
                    bottom = 0;
                }
                if (pending >= 0) {
                    float gap = Mathf.Max(pending, top);
                    if (gap > 0) HamWeb.Space(into, gap);
                }
                HamLog.Guard("draw " + b.Kind, () => DrawBlock(into, b, width, color, depth));
                pending = bottom;
            }
        }

        void DrawBlock(Transform into, HamMdBlock b, float w, Color color, int depth) {
            switch (b.Kind) {
                case HamMdBlockKind.Heading: Heading(into, b); break;
                case HamMdBlockKind.Paragraph: Paragraph(into, b.Text, w, color); break;
                case HamMdBlockKind.List: List(into, b, w, color, depth); break;
                case HamMdBlockKind.Quote: Quote(into, b, w, depth); break;
                case HamMdBlockKind.Callout: Callout(into, b, w, depth); break;
                case HamMdBlockKind.Code: Code(into, b); break;
                case HamMdBlockKind.Table: Table(into, b, w); break;
                case HamMdBlockKind.Rule: HamWeb.Size(HamWeb.Box(into, "Rule", HamWeb.Border), height: HamWeb.Em(.25f)); break;
                case HamMdBlockKind.Image: Pictures(into, new List<HamMdPicture> { new HamMdPicture { Alt = b.Title, Source = b.Info, Title = b.Text } }, w); break;
            }
        }

        // ---- text ----

        static readonly float[] HeadingEm = { 2f, 1.5f, 1.25f, 1f, .875f, .85f };

        void Heading(Transform into, HamMdBlock b) {
            int level = Mathf.Clamp(b.Level, 1, 6);
            var links = new List<HamMdLink>();
            var box = HamWeb.Column(into, "H" + level);
            float size = HamWeb.Em(HeadingEm[level - 1]);
            var t = HamWeb.Text(box.transform, HamMdInline.Render(b.Text, links, null), size, level == 6 ? HamWeb.Muted : HamWeb.Fg, 1.25f);
            t.fontWeight = FontWeight.SemiBold;
            Linkable(t, links);
            if (level <= 2) {
                HamWeb.Space(box.transform, size * .3f);
                HamWeb.Size(HamWeb.Box(box.transform, "Line", HamWeb.BorderMuted), height: 1);
            }
            string slug = Slug(b.Text);
            if (slug.Length > 0 && !Anchors.ContainsKey(slug)) Anchors[slug] = (RectTransform)box.transform;
        }

        // The id GitHub gives a heading: lowercase, marks dropped, spaces as hyphens.
        internal static string Slug(string text) {
            string plain = Regex.Replace(text ?? "", @"[`*_~=\[\]()!<>#]", "").Trim().ToLowerInvariant();
            plain = Regex.Replace(plain, @"[^\p{L}\p{N}\s-]", "");
            return Regex.Replace(plain, @"\s", "-");
        }

        void Paragraph(Transform into, string text, float w, Color color) {
            var links = new List<HamMdLink>();
            var pictures = new List<HamMdPicture>();
            string rich = HamMdInline.Render(text, links, pictures);
            if (HamMdInline.Visible(rich)) {
                var t = HamWeb.Text(into, rich, HamWeb.Base, color);
                Linkable(t, links);
                if (pictures.Count > 0) HamWeb.Space(into, HamWeb.Em(.5f));
            }
            if (pictures.Count > 0) Pictures(into, pictures, w);
        }

        void Linkable(TMP_Text t, List<HamMdLink> links) {
            if (links.Count == 0) return;
            for (int i = 0; i < links.Count; i++) {
                Links.Add(links[i].Url);
                var tip = HamTip.ForLink(links[i]);
                int index = i;
                if (tip != null) Tips.Add(new HamTipSpot { Tip = tip, Target = t.rectTransform, World = () => HamLinkClick.Point(t, index) });
            }
            t.raycastTarget = true;
            var click = t.gameObject.AddComponent<HamLinkClick>();
            click.Init(t, links, open);
        }

        // ---- lists ----

        void List(Transform into, HamMdBlock list, float w, Color color, int depth) {
            var box = HamWeb.Column(into, list.Ordered ? "Ordered" : "Bullets", null, HamWeb.Em(.25f));
            int number = list.Ordered ? list.Level : 0;
            float gutter = HamWeb.Em(2f), gap = HamWeb.Em(.45f);
            foreach (var item in list.Children) {
                var row = HamWeb.Row(box.transform, "Item", null, gap);
                row.childForceExpandHeight = false;
                row.childAlignment = TextAnchor.UpperLeft;
                string mark;
                if (item.Task != null) mark = Checkbox(item.Task.Value);
                else if (list.Ordered) mark = (number++) + ".";
                else mark = Bullets[Math.Min(depth, Bullets.Length - 1)];
                var m = HamWeb.Text(row.transform, mark, HamWeb.Base, color);
                m.alignment = TextAlignmentOptions.TopRight;
                HamWeb.Size(m, width: gutter - gap);
                var body = HamWeb.Column(row.transform, "Body");
                HamWeb.Size(body, flexWidth: 1);
                Blocks(body.transform, item.Children, w - gutter, color, depth + 1, true);
            }
        }

        // GitHub's check box: a blue filled box with a white check, or an empty gray box.
        static string Checkbox(bool done) {
            if (!HamWebFonts.HasIcons) return done ? "<color=" + HamWeb.LinkColor + ">☑</color>" : "☐";
            return done
                ? HamWebFonts.IconTag + "<size=90%><voffset=-0.1em><color=" + HamWeb.LinkColor + ">" + Icon.BoxChecked + "</color></voffset></size></font>"
                : HamWebFonts.IconTag + "<size=90%><voffset=-0.1em><color=#59636e>" + Icon.Box + "</color></voffset></size></font>";
        }

        // ---- quotes and alerts ----

        void Quote(Transform into, HamMdBlock b, float w, int depth) {
            var row = HamWeb.Row(into, "Quote");
            HamWeb.Size(HamWeb.Box(row.transform, "Bar", HamWeb.Border), width: HamWeb.Em(.25f));
            var body = HamWeb.Column(row.transform, "Body", new RectOffset(Mathf.RoundToInt(HamWeb.Em(1f)), 0, 0, 0));
            HamWeb.Size(body, flexWidth: 1);
            Blocks(body.transform, b.Children, w - HamWeb.Em(1.25f), HamWeb.Muted, depth, false);
        }

        void Callout(Transform into, HamMdBlock b, float w, int depth) {
            string id = b.Info;
            if (Aliases.TryGetValue(id, out string alias)) id = alias;
            if (!Kinds.TryGetValue(id, out var kind)) kind = Kinds["note"];
            var row = HamWeb.Row(into, "Alert");
            HamWeb.Size(HamWeb.Box(row.transform, "Bar", kind.Color), width: HamWeb.Em(.25f));
            int pad = Mathf.RoundToInt(HamWeb.Em(1f)), padY = Mathf.RoundToInt(HamWeb.Em(.5f));
            var body = HamWeb.Column(row.transform, "Body", new RectOffset(pad, pad, padY, padY));
            HamWeb.Size(body, flexWidth: 1);

            string title = b.Title.Length > 0 ? HamMdInline.Render(b.Title, null, null) : HamMdInline.Literal(label?.Invoke(kind.Id) ?? kind.Title);
            string icon = kind.Icon != '\0' && HamWebFonts.HasIcons
                ? HamWebFonts.IconTag + "<voffset=-0.12em>" + kind.Icon + "</voffset></font>"
                : "<b>" + kind.Fallback + "</b>";
            var head = HamWeb.Text(body.transform, icon + "<space=0.5em>" + title, HamWeb.Base, kind.Color, 1.25f);
            head.fontWeight = FontWeight.SemiBold;

            var content = HamWeb.Column(body.transform, "Content");
            HamWeb.Space(content.transform, HamWeb.Em(.5f));
            Blocks(content.transform, b.Children, w - HamWeb.Em(2.25f), HamWeb.Fg, depth, false);
            if (b.Children.Count == 0) content.gameObject.SetActive(false);
            if (b.Fold == '\0') return;

            // A foldable callout opens and closes when its title is clicked; the chevron shows which.
            bool openNow = b.Fold == '+';
            string baseText = head.text;
            void Show() {
                content.gameObject.SetActive(openNow && b.Children.Count > 0);
                char chevron = openNow ? Icon.Down : Icon.Right;
                head.text = baseText + "<space=0.4em>" + (HamWebFonts.HasIcons
                    ? HamWebFonts.IconTag + "<size=70%><voffset=0.05em><color=#59636e>" + chevron + "</color></voffset></size></font>"
                    : "<color=#59636e>" + (openNow ? "▾" : "▸") + "</color>");
                var page = into.GetComponentInParent<ScrollRect>();
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)(page ? page.content : into));
            }
            Action toggle = () => { openNow = !openNow; Show(); };
            Show();
            head.raycastTarget = true;
            var button = head.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => toggle());
            Folds.Add(toggle);
        }

        // ---- code ----

        void Code(Transform into, HamMdBlock b) {
            int pad = Mathf.RoundToInt(HamWeb.Em(1f));
            var box = HamWeb.Column(into, "Code", new RectOffset(pad, pad + 28, pad, pad));
            var back = HamWeb.Paint(box.gameObject);
            back.color = HamWeb.Subtle;
            HamWeb.Round(back, 6);
            var font = HamWebFonts.Mono ?? HamWebFonts.Sans;
            var t = HamWeb.Text(box.transform, HamMdHighlight.Render(b.Text, b.Info), HamWeb.Em(.85f), HamWeb.Fg, 1.45f, font);
            t.enableWordWrapping = true;

            // The copy button in the top right corner, shown while the pointer is over the code.
            var button = HamWeb.Node("Copy", box.transform);
            button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(1, 1);
            button.anchoredPosition = new Vector2(-8, -8);
            button.sizeDelta = new Vector2(30, 30);
            var frame = HamWeb.Paint(button.gameObject);
            frame.color = HamWeb.Border;
            HamWeb.Round(frame, 6);
            var fill = HamWeb.Box(button, "Fill", HamWeb.Subtle, 5);
            fill.rectTransform.Fill(1, 1, 1, 1);
            var glyph = HamWeb.Text(button, Glyph(Icon.Copy, "⧉"), 15, HamWeb.Muted, 1f);
            glyph.alignment = TextAlignmentOptions.Center;
            glyph.rectTransform.Fill();
            var copy = button.gameObject.AddComponent<Button>();
            copy.targetGraphic = frame;
            string code = b.Text;
            var state = button.gameObject.AddComponent<HamCopyState>();
            state.Glyph = glyph;
            Action press = () => {
                GUIUtility.systemCopyBuffer = code;
                state.Copied();
            };
            copy.onClick.AddListener(() => press());
            Copies.Add(press);
            CopyButtons.Add(button.gameObject);
            box.gameObject.AddComponent<HamHoverShow>().Target = button.gameObject;
            button.gameObject.SetActive(false);
        }

        internal static string Glyph(char icon, string fallback) {
            return HamWebFonts.HasIcons ? HamWebFonts.IconTag + icon + "</font>" : fallback;
        }

        // ---- tables ----

        void Table(Transform into, HamMdBlock b, float w) {
            int cols = b.Rows.Max(r => r.Length);
            var rich = b.Rows.Select(r => Enumerable.Range(0, cols).Select(c => c < r.Length ? HamMdInline.Render(r[c], new List<HamMdLink>(), null) : "").ToArray()).ToList();
            float padX = HamWeb.Em(.8125f), padY = HamWeb.Em(.375f);
            // Natural widths, measured on a text that is removed again.
            var probe = HamWeb.Text(into, "", HamWeb.Base, HamWeb.Fg);
            probe.enableWordWrapping = false;
            var widths = new float[cols];
            for (int r = 0; r < rich.Count; r++) {
                probe.fontWeight = r == 0 ? FontWeight.SemiBold : FontWeight.Regular;
                for (int c = 0; c < cols; c++)
                    widths[c] = Mathf.Max(widths[c], probe.GetPreferredValues(rich[r][c]).x + 2 * padX + 2);
            }
            UnityEngine.Object.DestroyImmediate(probe.gameObject);
            float room = w - (cols + 1), total = widths.Sum();
            if (total > room) {
                float min = HamWeb.Em(5f), reducible = widths.Sum(x => Mathf.Max(0, x - min)), excess = total - room;
                if (reducible > 0)
                    for (int c = 0; c < cols; c++) widths[c] -= Mathf.Min(Mathf.Max(0, widths[c] - min), excess * Mathf.Max(0, widths[c] - min) / reducible);
            }

            var holder = HamWeb.Row(into, "TableRow");
            holder.childForceExpandHeight = false;
            var table = HamWeb.Column(holder.transform, "Table", new RectOffset(1, 1, 1, 1), 1);
            var lines = HamWeb.Paint(table.gameObject);
            lines.color = HamWeb.Border;
            lines.raycastTarget = false;
            HamWeb.Size(table, width: widths.Sum() + cols + 1, flexWidth: 0);
            for (int r = 0; r < rich.Count; r++) {
                var row = HamWeb.Row(table.transform, r == 0 ? "Head" : "Row", null, 1);
                for (int c = 0; c < cols; c++) {
                    var cell = HamWeb.Column(row.transform, "Cell", new RectOffset(Mathf.RoundToInt(padX), Mathf.RoundToInt(padX), Mathf.RoundToInt(padY), Mathf.RoundToInt(padY)));
                    var fill = HamWeb.Paint(cell.gameObject);
                    fill.color = r >= 2 && r % 2 == 0 ? HamWeb.Subtle : HamWeb.Page;
                    fill.raycastTarget = false;
                    HamWeb.Size(cell, width: widths[c], flexWidth: 0);
                    var links = new List<HamMdLink>();
                    string text = c < b.Rows[r].Length ? HamMdInline.Render(b.Rows[r][c], links, null) : "";
                    var t = HamWeb.Text(cell.transform, text, HamWeb.Base, HamWeb.Fg);
                    if (r == 0) t.fontWeight = FontWeight.SemiBold;
                    int align = b.Align != null && c < b.Align.Length ? b.Align[c] : 0;
                    t.alignment = align == 1 ? TextAlignmentOptions.Top : align == 2 ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
                    Linkable(t, links);
                }
            }
        }

        // ---- pictures ----

        void Pictures(Transform into, List<HamMdPicture> pictures, float w) {
            var row = HamWeb.Row(into, "Pictures", null, HamWeb.Em(.5f));
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.UpperLeft;
            foreach (var p in pictures) PictureBox(row.transform, p, w);
        }

        // "alt|240" in the alt text sets the width. A picture that cannot be loaded shows its alt
        // text in a frame, as a browser does.
        void PictureBox(Transform into, HamMdPicture p, float w) {
            string alt = p.Alt ?? "";
            int wanted = 0;
            int bar = alt.LastIndexOf('|');
            if (bar >= 0 && int.TryParse(alt.Substring(bar + 1), out wanted)) alt = alt.Substring(0, bar);
            Sprite sprite = null;
            if (HamClip.IsClip(p.Source)) {
                string file = Path.GetFullPath(Path.Combine(dir, p.Source));
                if (File.Exists(file)) {
                    var clip = HamClip.Create(into, file, wanted, w);
                    Clips.Add(clip);
                    Tipped(clip.Image, p);
                    return;
                }
            } else {
                try { sprite = HamPictures.Load(p.Source, dir); }
                catch (Exception e) { HamLog.Warn("Picture " + p.Source + " failed: " + e.Message); }
            }
            if (sprite == null) {
                Missing++;
                var frame = HamWeb.Column(into, "Missing", new RectOffset(10, 10, 6, 6));
                var line = HamWeb.Paint(frame.gameObject);
                line.color = HamWeb.Border;
                HamWeb.Round(line, 6);
                var inner = HamWeb.Box(frame.transform, "Fill", HamWeb.Page, 5);
                inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                inner.rectTransform.Fill(1, 1, 1, 1);
                HamWeb.Text(frame.transform, Glyph(Icon.Photo, "▣") + "<space=0.4em>" + HamMdInline.Literal(alt.Length > 0 ? alt : p.Source), HamWeb.Em(.875f), HamWeb.Muted, 1.3f);
                return;
            }
            Vector2 native = sprite.rect.size;
            float scale = wanted > 0 ? wanted / native.x : native.x <= 64 ? 2 : 1;
            if (native.x * scale > w) scale = w / native.x;
            var image = HamWeb.Paint(HamWeb.Node("Picture", into).gameObject);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            HamWeb.Size(image, native.x * scale, native.y * scale);
            Tipped(image, p);
        }

        // A picture or a clip with a title shows it as a tip while the pointer is over it.
        void Tipped(Graphic image, HamMdPicture p) {
            var tip = HamTip.ForPicture(p);
            if (tip == null) return;
            image.raycastTarget = true;
            image.gameObject.AddComponent<HamHoverTip>().Tip = tip;
            var rect = image.rectTransform;
            Tips.Add(new HamTipSpot { Tip = tip, Target = rect, World = () => rect.TransformPoint(rect.rect.center) });
        }
    }

    // Opens the link under the pointer when a text is clicked, and underlines it while the pointer
    // is over it, as a browser does. A link with a tip, such as a game icon in the text or a link
    // with a title, shows the tip while the pointer is over it.
    internal sealed class HamLinkClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler {
        TMP_Text text;
        List<HamMdLink> links;
        Action<string> open;
        Camera eventCamera;
        bool inside;
        int hovered = -1;
        string plain;

        internal void Init(TMP_Text t, List<HamMdLink> l, Action<string> o) {
            text = t;
            links = l;
            open = o;
            plain = t.text;
        }

        public void OnPointerClick(PointerEventData e) {
            if (e.button != PointerEventData.InputButton.Left) return;
            int i = TMP_TextUtilities.FindIntersectingLink(text, e.position, e.pressEventCamera);
            if (i < 0) return;
            if (int.TryParse(text.textInfo.linkInfo[i].GetLinkID(), out int index) && index < links.Count)
                HamLog.Guard("open link", () => open(links[index].Url));
        }

        public void OnPointerEnter(PointerEventData e) { inside = true; eventCamera = e.enterEventCamera; }
        public void OnPointerExit(PointerEventData e) { inside = false; Underline(-1); }
        void OnDisable() { HamHoverCard.Hide(this); }

        void Update() {
            if (!inside) return;
            Underline(TMP_TextUtilities.FindIntersectingLink(text, Input.mousePosition, eventCamera));
        }

        void Underline(int i) {
            if (i == hovered) return;
            hovered = i;
            HamMdLink link = null;
            if (i >= 0 && int.TryParse(text.textInfo.linkInfo[i].GetLinkID(), out int index) && index < links.Count) link = links[index];
            var tip = link != null ? HamTip.ForLink(link) : null;
            if (tip != null) HamHoverCard.Show(tip, this);
            else HamHoverCard.Hide(this);
            if (link == null || link.Icon || link.Dead) { text.text = plain; return; }
            string id = text.textInfo.linkInfo[i].GetLinkID();
            string open = "<link=\"" + id + "\">";
            int start = plain.IndexOf(open, StringComparison.Ordinal);
            int end = start < 0 ? -1 : plain.IndexOf("</link>", start, StringComparison.Ordinal);
            if (end < 0) return;
            text.text = plain.Substring(0, start + open.Length) + "<u>" + plain.Substring(start + open.Length, end - start - open.Length) + "</u>" + plain.Substring(end);
        }

        // The middle of the first letter of a link, in world space, for the test entry.
        internal static Vector3 Point(TMP_Text t, int index) {
            t.ForceMeshUpdate();
            var info = t.textInfo;
            string id = index.ToString();
            for (int k = 0; k < info.linkCount; k++) {
                if (info.linkInfo[k].GetLinkID() != id) continue;
                var c = info.characterInfo[info.linkInfo[k].linkTextfirstCharacterIndex];
                return t.transform.TransformPoint((c.bottomLeft + c.topRight) / 2);
            }
            return t.transform.position;
        }
    }

    // Shows a child, such as the copy button of a code block, while the pointer is over its parent.
    internal sealed class HamHoverShow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        internal GameObject Target;
        public void OnPointerEnter(PointerEventData e) { if (Target) Target.SetActive(true); }
        public void OnPointerExit(PointerEventData e) { if (Target) Target.SetActive(false); }
    }

    // The copy button's glyph turns into a green check for a moment after a copy.
    internal sealed class HamCopyState : MonoBehaviour {
        internal TMP_Text Glyph;
        float until;
        string normal;

        internal void Copied() {
            if (normal == null) normal = Glyph.text;
            Glyph.text = HamWebView.Glyph(HamWebView.Icon.Check, "✔");
            Glyph.color = HamWeb.Success;
            until = Time.unscaledTime + 1.5f;
        }

        void Update() {
            if (normal == null || until == 0 || Time.unscaledTime < until) return;
            until = 0;
            Glyph.text = normal;
            Glyph.color = HamWeb.Muted;
        }
    }
}
