using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace HamShared {
    internal enum HamMdBlockKind { Heading, Paragraph, List, Item, Quote, Callout, Code, Table, Rule, Image }

    // One block of a Markdown document. Inline marks stay in Text and are turned into rich text
    // by Inline when the block is drawn.
    internal sealed class HamMdBlock {
        internal HamMdBlockKind Kind;
        internal int Level;                 // Heading: 1 to 6. List: the first number of an ordered list.
        internal bool Ordered;              // List
        internal bool? Task;                // Item: null for a plain item, else whether it is checked
        internal string Text;               // Heading, Paragraph, Code; Image: its title
        internal string Info;               // Code: the language. Callout: the kind. Image: the source.
        internal string Title;              // Callout: the title after the kind. Image: the alt text.
        internal char Fold;                 // Callout: '+' folds open, '-' folds closed, '\0' does not fold
        internal List<HamMdBlock> Children = new List<HamMdBlock>();   // Quote, Callout and Item: blocks. List: items.
        internal List<string[]> Rows;       // Table: the header row first
        internal int[] Align;               // Table: 0 left, 1 center, 2 right
    }

    // A small Markdown reader for guide pages: ATX headings, paragraphs with hard breaks, bullet,
    // ordered and task lists that nest by indentation, quotes, callouts in the GitHub form
    // (> [!NOTE]) and the Obsidian form (> [!tip]- Title), fenced code, pipe tables, rules,
    // images on a line of their own and HTML comments. Setext headings, reference links and
    // HTML blocks are left out on purpose.
    internal static class HamMdParser {
        static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})(?:[ ]+(.*?))?(?:[ ]+#+)?[ ]*$");
        static readonly Regex Rule = new Regex(@"^ {0,3}([-*_])(?:[ ]*\1){2,}[ ]*$");
        static readonly Regex Fence = new Regex(@"^( {0,3})(`{3,}|~{3,})[ ]*([^`]*)$");
        static readonly Regex Quote = new Regex(@"^ {0,3}>[ ]?(.*)$");
        static readonly Regex ListItem = new Regex(@"^( *)([-*+]|\d{1,9}[.)])(?:[ ]+(.*))?$");
        static readonly Regex CalloutHead = new Regex(@"^\[!([A-Za-z-]+)\]([+-]?)[ ]*(.*)$");
        static readonly Regex TableDelim = new Regex(@"^ *\|? *:?-+:? *(\| *:?-+:? *)*\|? *$");
        static readonly Regex ImageOnly = new Regex(@"^ {0,3}!\[([^\]]*)\]\(([^)\s]+)(?:\s+""([^""]*)"")?\)[ ]*$");
        static readonly Regex TaskMark = new Regex(@"^\[([ xX])\][ ]+(.*)$");

        internal static List<HamMdBlock> Parse(string text) {
            var lines = new List<string>();
            bool comment = false;
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) {
                string line = ExpandTabs(raw);
                // HTML comments are notes for the writer and never shown.
                if (comment) { if (line.Contains("-->")) comment = false; continue; }
                string trimmed = line.Trim();
                if (trimmed.StartsWith("<!--")) { if (!trimmed.Contains("-->")) comment = true; continue; }
                lines.Add(line);
            }
            return Blocks(lines);
        }

        static string ExpandTabs(string line) {
            if (line.IndexOf('\t') < 0) return line;
            var text = new StringBuilder();
            foreach (char c in line) {
                if (c != '\t') { text.Append(c); continue; }
                do text.Append(' '); while (text.Length % 4 != 0);
            }
            return text.ToString();
        }

        static bool Blank(string s) { return s.Trim().Length == 0; }
        static int Indent(string s) { int n = 0; while (n < s.Length && s[n] == ' ') n++; return n; }

        // True when line i starts a block other than a paragraph, so it ends the paragraph before it.
        static bool StartsBlock(List<string> lines, int i) {
            string line = lines[i];
            return Heading.IsMatch(line) || Rule.IsMatch(line) || Fence.IsMatch(line) || Quote.IsMatch(line)
                || ListItem.IsMatch(line) || IsTable(lines, i) || ImageOnly.IsMatch(line);
        }

        static bool IsTable(List<string> lines, int i) {
            return i + 1 < lines.Count && lines[i].Contains("|") && lines[i + 1].Contains("|") && lines[i + 1].Contains("-")
                && TableDelim.IsMatch(lines[i + 1]);
        }

        static List<HamMdBlock> Blocks(List<string> lines) {
            var blocks = new List<HamMdBlock>();
            int i = 0;
            while (i < lines.Count) {
                string line = lines[i];
                if (Blank(line)) { i++; continue; }
                Match m;
                if ((m = Fence.Match(line)).Success) {
                    char mark = m.Groups[2].Value[0];
                    int length = m.Groups[2].Length, indent = m.Groups[1].Length;
                    var code = new List<string>();
                    for (i++; i < lines.Count; i++) {
                        string t = lines[i].Trim();
                        if (t.Length >= length && t.Trim(mark).Length == 0) { i++; break; }
                        code.Add(lines[i].Substring(Math.Min(indent, Indent(lines[i]))));
                    }
                    blocks.Add(new HamMdBlock { Kind = HamMdBlockKind.Code, Info = m.Groups[3].Value.Trim(), Text = string.Join("\n", code) });
                    continue;
                }
                if ((m = Heading.Match(line)).Success) {
                    blocks.Add(new HamMdBlock { Kind = HamMdBlockKind.Heading, Level = m.Groups[1].Length, Text = m.Groups[2].Value });
                    i++;
                    continue;
                }
                if (Rule.IsMatch(line)) { blocks.Add(new HamMdBlock { Kind = HamMdBlockKind.Rule }); i++; continue; }
                if (Quote.IsMatch(line)) { blocks.Add(ParseQuote(lines, ref i)); continue; }
                if (IsTable(lines, i)) { blocks.Add(ParseTable(lines, ref i)); continue; }
                if (ListItem.IsMatch(line)) { blocks.Add(ParseList(lines, ref i)); continue; }
                if ((m = ImageOnly.Match(line)).Success) {
                    blocks.Add(new HamMdBlock { Kind = HamMdBlockKind.Image, Title = m.Groups[1].Value, Info = m.Groups[2].Value, Text = m.Groups[3].Value });
                    i++;
                    continue;
                }
                blocks.Add(ParseParagraph(lines, ref i));
            }
            return blocks;
        }

        // Lines join with a space. Two spaces or a backslash at the end of a line break it there.
        static HamMdBlock ParseParagraph(List<string> lines, ref int i) {
            var text = new StringBuilder();
            bool hard = false;
            for (int first = i; i < lines.Count && !Blank(lines[i]) && (i == first || !StartsBlock(lines, i)); i++) {
                string line = lines[i];
                string t = line.Trim();
                if (text.Length > 0) text.Append(hard ? "\n" : " ");
                hard = line.EndsWith("  ") || t.EndsWith("\\");
                text.Append(t.EndsWith("\\") ? t.Substring(0, t.Length - 1) : t);
            }
            return new HamMdBlock { Kind = HamMdBlockKind.Paragraph, Text = text.ToString() };
        }

        static HamMdBlock ParseQuote(List<string> lines, ref int i) {
            var inner = new List<string>();
            for (; i < lines.Count; i++) {
                var q = Quote.Match(lines[i]);
                if (q.Success) inner.Add(q.Groups[1].Value);
                else if (!Blank(lines[i]) && inner.Count > 0 && !Blank(inner[inner.Count - 1]) && !StartsBlock(lines, i)) inner.Add(lines[i]);
                else break;
            }
            var head = inner.Count > 0 ? CalloutHead.Match(inner[0].Trim()) : Match.Empty;
            if (!head.Success) return new HamMdBlock { Kind = HamMdBlockKind.Quote, Children = Blocks(inner) };
            inner.RemoveAt(0);
            return new HamMdBlock {
                Kind = HamMdBlockKind.Callout,
                Info = head.Groups[1].Value.ToLowerInvariant(),
                Fold = head.Groups[2].Length > 0 ? head.Groups[2].Value[0] : '\0',
                Title = head.Groups[3].Value.Trim(),
                Children = Blocks(inner),
            };
        }

        static HamMdBlock ParseTable(List<string> lines, ref int i) {
            var rows = new List<string[]> { Cells(lines[i]) };
            string[] delim = Cells(lines[i + 1]);
            var align = new int[delim.Length];
            for (int c = 0; c < delim.Length; c++) {
                string d = delim[c].Trim();
                bool left = d.StartsWith(":"), right = d.EndsWith(":");
                align[c] = left && right ? 1 : right ? 2 : 0;
            }
            for (i += 2; i < lines.Count && !Blank(lines[i]) && lines[i].Contains("|"); i++) rows.Add(Cells(lines[i]));
            return new HamMdBlock { Kind = HamMdBlockKind.Table, Rows = rows, Align = align };
        }

        // The cells of a table row. A pipe inside backticks or after a backslash belongs to the cell.
        static string[] Cells(string line) {
            string t = line.Trim();
            if (t.StartsWith("|")) t = t.Substring(1);
            if (t.EndsWith("|") && !t.EndsWith("\\|")) t = t.Substring(0, t.Length - 1);
            var cells = new List<string>();
            var cell = new StringBuilder();
            bool code = false;
            for (int k = 0; k < t.Length; k++) {
                char c = t[k];
                if (c == '\\' && k + 1 < t.Length && t[k + 1] == '|') { cell.Append('|'); k++; continue; }
                if (c == '`') code = !code;
                if (c == '|' && !code) { cells.Add(cell.ToString().Trim()); cell.Clear(); continue; }
                cell.Append(c);
            }
            cells.Add(cell.ToString().Trim());
            return cells.ToArray();
        }

        // An item owns the lines indented deeper than its marker, blank lines followed by such a
        // line, and unindented lines that continue its paragraph.
        static HamMdBlock ParseList(List<string> lines, ref int i) {
            var first = ListItem.Match(lines[i]);
            int indent = first.Groups[1].Length;
            bool ordered = char.IsDigit(first.Groups[2].Value[0]);
            var list = new HamMdBlock { Kind = HamMdBlockKind.List, Ordered = ordered };
            if (ordered) list.Level = int.Parse(first.Groups[2].Value.TrimEnd('.', ')'));
            while (i < lines.Count) {
                var m = ListItem.Match(lines[i]);
                if (!m.Success || m.Groups[1].Length != indent || char.IsDigit(m.Groups[2].Value[0]) != ordered) break;
                int offset = indent + m.Groups[2].Length + 1;
                var content = new List<string> { m.Groups[3].Value };
                for (i++; i < lines.Count; i++) {
                    string line = lines[i];
                    if (Blank(line)) {
                        int j = i + 1;
                        while (j < lines.Count && Blank(lines[j])) j++;
                        if (j < lines.Count && Indent(lines[j]) > indent) { content.Add(""); continue; }
                        break;
                    }
                    int ind = Indent(line);
                    if (ind > indent) { content.Add(line.Substring(Math.Min(ind, offset))); continue; }
                    if (!StartsBlock(lines, i) && !Blank(content[content.Count - 1])) { content.Add(line.Trim()); continue; }
                    break;
                }
                var item = new HamMdBlock { Kind = HamMdBlockKind.Item };
                var task = TaskMark.Match(content[0]);
                if (task.Success) { item.Task = task.Groups[1].Value != " "; content[0] = task.Groups[2].Value; }
                item.Children = Blocks(content);
                list.Children.Add(item);
                // Blank lines between two items of the same list do not end it.
                int k = i;
                while (k < lines.Count && Blank(lines[k])) k++;
                if (k > i && k < lines.Count) {
                    var next = ListItem.Match(lines[k]);
                    if (next.Success && next.Groups[1].Length == indent && char.IsDigit(next.Groups[2].Value[0]) == ordered) i = k;
                }
            }
            return list;
        }
    }
}
