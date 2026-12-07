using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HamShared {
    // Icon: the link is a game icon inside the text, which is not underlined. Dead: the link leads
    // nowhere, as to the guide of a mod that is not installed; it is gray and not underlined.
    internal sealed class HamMdLink { internal string Text, Url, Title; internal bool Icon, Dead; }
    internal sealed class HamMdPicture { internal string Alt, Source, Title; }

    // Turns the inline marks of one block into TextMeshPro rich text: bold, italic, strikethrough,
    // code on a gray background in the code font, highlight, links that can be clicked and HTML
    // entities. Inline HTML that TextMeshPro also knows (<b>, <i>, <u>, <s>, <sup>, <sub>, <mark>,
    // <br>) works as it does on the web. A game icon inside a sentence stands in the line; other
    // pictures inside a paragraph are collected for the block to show after its text.
    internal static class HamMdInline {
        // Set by the window while it draws a page: the tip of a link that leads nowhere, or null.
        internal static System.Func<string, string> Broken;

        static readonly Regex Escape = new Regex(@"\\([!-/:-@\[-`{-~])");
        static readonly Regex CodeSpan = new Regex(@"(`+)(.+?)\1");
        static readonly Regex Entity = new Regex(@"&(#x[0-9A-Fa-f]{1,6}|#[0-9]{1,7}|[A-Za-z]{2,8});");
        static readonly Regex Image = new Regex(@"!\[([^\]]*)\]\(([^)\s]+)(?:\s+""([^""]*)"")?\)");
        static readonly Regex LinkMark = new Regex(@"\[([^\]]+)\]\(([^)\s]+)(?:\s+""([^""]*)"")?\)");
        static readonly Regex AutoLink = new Regex(@"<(https?://[^>\s]+)>");
        static readonly Regex BareLink = new Regex(@"(?<![\w/""'=])(https?://[^\s<>()]+[^\s<>().,;:!?""'])");
        static readonly Regex BoldItalic = new Regex(@"\*\*\*(?=\S)(.+?)(?<=\S)\*\*\*");
        // Underscores do not mark inside ASCII words, such as snake_case, but may touch Hangul,
        // because a Korean particle follows its word without a space, right after the closing __.
        static readonly Regex Bold = new Regex(@"\*\*(?=\S)(.+?)(?<=\S)\*\*|(?<![A-Za-z0-9_])__(?=\S)(.+?)(?<=\S)__(?![A-Za-z0-9_])");
        static readonly Regex Italic = new Regex(@"\*(?=[^\s*])(.+?)(?<=[^\s*])\*|(?<![A-Za-z0-9_])_(?=[^\s_])(.+?)(?<=[^\s_])_(?![A-Za-z0-9_])");
        static readonly Regex Strike = new Regex(@"~~(?=\S)(.+?)(?<=\S)~~");
        static readonly Regex Mark = new Regex(@"==(?=\S)(.+?)(?<=\S)==");
        static readonly Regex Kbd = new Regex(@"<kbd>(.+?)</kbd>", RegexOptions.IgnoreCase);
        static readonly Regex Slot = new Regex("\uE000(\\d+)\uE001");
        static readonly Regex Spaces = new Regex(@"[ ]{2,}");

        static readonly Dictionary<string, string> Named = new Dictionary<string, string> {
            { "amp", "&" }, { "lt", "<" }, { "gt", ">" }, { "quot", "\"" }, { "apos", "'" }, { "nbsp", "\u00A0" },
            { "copy", "©" }, { "reg", "®" }, { "trade", "™" }, { "hellip", "…" }, { "mdash", "—" }, { "ndash", "–" },
            { "middot", "·" }, { "times", "×" }, { "rarr", "→" }, { "larr", "←" }, { "uarr", "↑" }, { "darr", "↓" },
        };

        // links and pictures may be null when the caller does not show them. A link's text is
        // wrapped in <link="index"> with its index in links.
        internal static string Render(string text, List<HamMdLink> links, List<HamMdPicture> pictures) {
            return Render(text, links, pictures, new List<string>());
        }

        // The text of a link is rendered with the slots of its paragraph, so a slot made before
        // the link, such as code in the link's text, keeps its number.
        static string Render(string text, List<HamMdLink> links, List<HamMdPicture> pictures, List<string> slots) {
            string Keep(string rich) { slots.Add(rich); return "\uE000" + (slots.Count - 1) + "\uE001"; }

            text = Escape.Replace(text, m => Keep(Literal(m.Groups[1].Value)));
            text = CodeSpan.Replace(text, m => Keep(Code(m.Groups[2].Value.Trim())));
            text = Kbd.Replace(text, m => Keep("<size=85%><mark=#eaeef2 padding=\"0,0,10,10\">\u2009" + HamWebFonts.MonoTag + Literal(m.Groups[1].Value) + "</font>\u2009</mark></size>"));
            text = Entity.Replace(text, m => {
                string value = Decode(m.Groups[1].Value);
                return value == null ? m.Value : Keep(Literal(value));
            });
            text = Image.Replace(text, m => {
                string alt = m.Groups[1].Value, source = m.Groups[2].Value, title = m.Groups[3].Success ? m.Groups[3].Value : null;
                string icon = source.StartsWith("icon:") ? HamInlineIcons.Tag(source.Substring(5)) : null;
                if (icon != null) {
                    if (links == null) return Keep(icon);
                    links.Add(new HamMdLink { Text = alt, Url = source, Title = title, Icon = true });
                    return Keep("<link=\"" + (links.Count - 1) + "\">" + icon + "</link>");
                }
                pictures?.Add(new HamMdPicture { Alt = alt, Source = source, Title = title });
                return "";
            });
            text = LinkMark.Replace(text, m => Keep(LinkTag(links, m.Groups[2].Value, Render(m.Groups[1].Value, null, null, slots), m.Groups[1].Value,
                m.Groups[3].Success ? m.Groups[3].Value : null)));
            text = AutoLink.Replace(text, m => Keep(LinkTag(links, m.Groups[1].Value, Literal(m.Groups[1].Value), m.Groups[1].Value, null)));
            text = BareLink.Replace(text, m => Keep(LinkTag(links, m.Groups[1].Value, Literal(m.Groups[1].Value), m.Groups[1].Value, null)));
            // Markdown shows a run of spaces as one, which also closes the gap a picture leaves.
            text = Spaces.Replace(text, " ");
            text = BoldItalic.Replace(text, "<b><i>$1</i></b>");
            text = Bold.Replace(text, m => "<b>" + Group(m) + "</b>");
            text = Italic.Replace(text, m => "<i>" + Group(m) + "</i>");
            text = Strike.Replace(text, m => "<s>" + m.Groups[1].Value + "</s>");
            text = Mark.Replace(text, m => "<mark=" + HamWeb.MarkBack + " padding=\"8,8,4,4\">" + m.Groups[1].Value + "</mark>");
            // A slot can hold another slot, as a link's text holds its marks.
            for (int pass = 0; pass < 4 && text.IndexOf('\uE000') >= 0; pass++)
                text = Slot.Replace(text, m => slots[int.Parse(m.Groups[1].Value)]);
            return text;
        }

        // Inline code: the code font a little smaller, on a light gray background, as GitHub shows it.
        internal static string Code(string code) {
            // The thin spaces inside the mark make room for its background on both sides.
            return "<size=88%><mark=" + HamWeb.CodeBack + " padding=\"0,0,6,6\">\u2009" + HamWebFonts.MonoTag + Literal(code) + "</font>\u2009</mark></size>";
        }

        static string LinkTag(List<HamMdLink> links, string url, string rich, string plain, string title) {
            string dead = Broken?.Invoke(url);
            string color = dead != null ? HamWeb.MutedColor : HamWeb.LinkColor;
            if (links == null) return "<color=" + color + ">" + rich + "</color>";
            links.Add(new HamMdLink { Text = plain, Url = url, Title = dead ?? title, Dead = dead != null });
            return "<link=\"" + (links.Count - 1) + "\"><color=" + color + ">" + rich + "</color></link>";
        }

        static string Group(Match m) { return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; }

        static string Decode(string name) {
            try {
                if (name.StartsWith("#x") || name.StartsWith("#X")) return char.ConvertFromUtf32(int.Parse(name.Substring(2), NumberStyles.HexNumber));
                if (name.StartsWith("#")) return char.ConvertFromUtf32(int.Parse(name.Substring(1)));
            } catch {
                return null;
            }
            return Named.TryGetValue(name, out string value) ? value : null;
        }

        // Text that must not be read as a tag: each "<" is shown as itself.
        internal static string Literal(string text) {
            if (text.IndexOf('<') < 0) return text;
            var result = new StringBuilder(text.Length + 16);
            foreach (char c in text) {
                if (c == '<') result.Append("<noparse><</noparse>");
                else result.Append(c);
            }
            return result.ToString();
        }

        // The text without marks, for a heading id or a measure.
        internal static string Plain(string rich) {
            return Regex.Replace(rich, "<[^>]+>", "");
        }

        // Whether rich text shows anything: letters, or an icon.
        internal static bool Visible(string rich) {
            return Plain(rich).Trim().Length > 0 || rich.Contains("<sprite=");
        }
    }
}
