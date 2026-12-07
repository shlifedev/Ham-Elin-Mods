using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace HamShared {
    // A guide: the pages of one mod. The mod that opens the window passes its own book, with the
    // words of the window in the language the guide shows; the window finds the books of other mods
    // in their packages (HamGuideWindow.Books).
    internal sealed class HamGuideBook {
        // The package id, as package.xml names it. A link mod:<id>/<page> opens a page of this book.
        internal string Id;
        // The name in the sidebar and the breadcrumb, asked each time it shows, so it follows the
        // language of the guide (HamGuideLanguage.T).
        internal Func<string> Title;
        // The Guide folder.
        internal string Folder;
        // The opening mod's book only: a word of the window in the language of the guide, or null
        // for the English one. The keys are the callout kinds ("note", "tip", ...), "not-installed",
        // the tip of a link to the guide of a mod that is not installed, "game-language", the
        // entry of the language menu that follows the game, "new", the badge of a guide the player
        // has not seen, and "home", the name of the home that lists every guide.
        internal Func<string, string> Label;

        internal string Name {
            get {
                string name = null;
                try { name = Title?.Invoke(); } catch { }
                return string.IsNullOrEmpty(name) ? Id : name;
            }
        }

        HamGuidePages pages;
        internal HamGuidePages Pages => pages ?? (pages = new HamGuidePages(Folder));

        // The mod's Workshop thumbnail, preview.jpg in the package folder that holds the Guide
        // folder, which the home shows on the guide's card; null when the package has none. Every
        // Workshop item ships one, so it is part of the contract between released mods as well.
        internal string Preview {
            get {
                try {
                    string package = Path.GetDirectoryName((Folder ?? "").TrimEnd('/', '\\'));
                    if (string.IsNullOrEmpty(package)) return null;
                    string file = Path.Combine(package, "preview.jpg");
                    return File.Exists(file) ? file : null;
                } catch {
                    return null;
                }
            }
        }
    }

    // The language the guide shows its pages in. The player picks it in the window's language menu;
    // until then, and after "game language", it follows the game. The choice is one line in
    // BepInEx/config/ham.guide.language.txt, a language code or "game", which every copy of the unit
    // reads when its window opens, so the guides of all mods show in the same language. The file
    // name and its content are a contract between released mods, like the Guide folder.
    internal static class HamGuideLanguage {
        // The language of a page without a language in its file name, and of every fallback.
        internal const string Base = "EN";
        const string FileName = "ham.guide.language.txt";
        static string chosen;
        static bool loaded;

        // The language the player picked, or null to follow the game.
        internal static string Chosen {
            get {
                if (!loaded) Reload();
                return chosen;
            }
            set {
                chosen = string.IsNullOrEmpty(value) ? null : HamText.Code(value);
                loaded = true;
                Save();
            }
        }

        // The game's language as a catalog code (KR, JP, CN, ZHTW, ...).
        internal static string Game {
            get {
                string code = HamText.Code(Lang.langCode);
                return string.IsNullOrEmpty(code) ? Base : code;
            }
        }

        // The language the guide shows now.
        internal static string Current => Chosen ?? Game;

        // A word of the mod in the language the guide shows, from the mod's catalogs (src/i18n),
        // with Korean as the source, as HamText.T is in the game's language.
        internal static string T(string korean) {
            return HamText.In(Current, korean);
        }

        // The name of a language as the game's language list shows it, in that language, or its
        // English name when no language package of the game has that code.
        internal static string Name(string code) {
            try {
                if (MOD.langs != null && MOD.langs.TryGetValue(code, out var setting) && setting != null && !string.IsNullOrEmpty(setting.name)) return setting.name;
            } catch { }
            switch (code) {
                case "EN": return "English";
                case "JP": return "Japanese";
                case "KR": return "Korean";
                case "CN": return "Chinese (Simplified)";
                case "ZHTW": return "Chinese (Traditional)";
                case "DE": return "German";
                case "ES": return "Spanish";
                case "FR": return "French";
                case "PTBR": return "Portuguese (Brazil)";
                case "RU": return "Russian";
                case "TR": return "Turkish";
                case "VN": return "Vietnamese";
                default: return code;
            }
        }

        static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, FileName);

        // Reads the choice again, which another mod's window may have changed.
        internal static void Reload() {
            loaded = true;
            chosen = null;
            try {
                string path = FilePath;
                if (!File.Exists(path)) return;
                string text = File.ReadAllText(path).Trim();
                if (text.Length > 0 && !text.Equals("game", StringComparison.OrdinalIgnoreCase)) chosen = HamText.Code(text);
            } catch (Exception e) {
                HamLog.Warn("Guide language: " + e.Message);
            }
        }

        static void Save() {
            try {
                File.WriteAllText(FilePath, chosen ?? "game");
            } catch (Exception e) {
                HamLog.Warn("Guide language: " + e.Message);
            }
        }
    }

    // The guides the player has seen, one package id per line in BepInEx/config/ham.guide.seen.txt.
    // A guide the player has not seen carries a badge on its card on the home and in the menu of
    // guides, so a guide installed later is pointed out. Showing the home or the menu counts every
    // guide in it as seen. Every copy reads the file when its window opens; the file
    // name and its content are a contract between released mods, like the language file.
    internal static class HamGuideSeen {
        const string FileName = "ham.guide.seen.txt";
        static readonly HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool Has(string id) {
            return !string.IsNullOrEmpty(id) && ids.Contains(id);
        }

        internal static string List => string.Join(",", ids.OrderBy(id => id, StringComparer.OrdinalIgnoreCase));

        static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, FileName);

        internal static void Reload() {
            ids.Clear();
            try {
                string path = FilePath;
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path)) {
                    string id = line.Trim();
                    if (id.Length > 0 && !id.StartsWith("#")) ids.Add(id);
                }
            } catch (Exception e) {
                HamLog.Warn("Seen guides: " + e.Message);
            }
        }

        internal static void Add(IEnumerable<string> list) {
            bool changed = false;
            foreach (string id in list)
                if (!string.IsNullOrEmpty(id) && ids.Add(id)) changed = true;
            if (!changed) return;
            try {
                File.WriteAllLines(FilePath, ids.OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
            } catch (Exception e) {
                HamLog.Warn("Seen guides: " + e.Message);
            }
        }

        // For the test entry: forget every guide, as for a player who never opened the window.
        internal static void Clear() {
            ids.Clear();
            try { File.Delete(FilePath); } catch { }
        }
    }

    // The pages of a guide on disk.
    //
    // A page is Guide/<id>.md in English, and Guide/<id>-<code>.md is the same page in the language
    // of a game language code, such as repeat-KR.md or repeat-JP.md (the codes of HamText.Code: KR,
    // JP, CN, ZHTW, DE, ES, FR, PTBR, RU, TR, VN). Guide/topics.txt orders the pages in the sidebar:
    // "$Title" starts a group, "id,Title" is a page; topics-<code>.txt is the sidebar in that
    // language. Where the shown language has no page or no sidebar, the English one stands in.
    // Pictures and clips sit in folders beside the pages, and every language links to the same
    // files. Other mods read the same folders, so the folder name, the file names, the format of
    // topics.txt and the Markdown the pages use are a contract between released mods.
    internal sealed class HamGuidePages {
        internal sealed class Entry {
            internal string Id, Title;
            internal bool Group;
        }

        // A file name that ends in a language code: "-" and two to four capital letters.
        static readonly Regex Coded = new Regex("^(.+)-([A-Z]{2,4})$", RegexOptions.CultureInvariant);

        internal readonly string Root;

        internal HamGuidePages(string root) {
            Root = root ?? "";
        }

        internal string Dir => Root;

        // The language code in a file name without its extension, or null for an English file.
        internal static string LanguageOf(string name, out string id) {
            var match = Coded.Match(name ?? "");
            id = match.Success ? match.Groups[1].Value : name;
            return match.Success ? match.Groups[2].Value : null;
        }

        // The languages this guide has pages in: English first, then the others by code.
        internal List<string> Languages() {
            var found = new SortedSet<string>(StringComparer.Ordinal);
            try {
                if (Directory.Exists(Root)) {
                    foreach (string file in Directory.GetFiles(Root, "*.md").Concat(Directory.GetFiles(Root, "topics-*.txt"))) {
                        string code = LanguageOf(Path.GetFileNameWithoutExtension(file), out _);
                        if (code != null && code != HamGuideLanguage.Base) found.Add(code);
                    }
                }
            } catch { }
            var list = new List<string> { HamGuideLanguage.Base };
            list.AddRange(found);
            return list;
        }

        // The file of a name in the language the guide shows, else the English one, else null.
        string Localized(string name, string extension) {
            string lang = HamGuideLanguage.Current;
            if (lang != HamGuideLanguage.Base) {
                string coded = Path.Combine(Root, name + "-" + lang + extension);
                if (File.Exists(coded)) return coded;
            }
            string plain = Path.Combine(Root, name + extension);
            return File.Exists(plain) ? plain : null;
        }

        // The sidebar: groups and pages in the order of topics.txt, or every page by file name.
        internal List<Entry> List() {
            var entries = new List<Entry>();
            if (!Directory.Exists(Root)) return entries;
            string list = Localized("topics", ".txt");
            if (list != null) {
                foreach (string raw in File.ReadAllLines(list)) {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    if (line.StartsWith("$")) { entries.Add(new Entry { Group = true, Title = line.Substring(1).Trim() }); continue; }
                    int comma = line.IndexOf(',');
                    if (comma <= 0) continue;
                    entries.Add(new Entry { Id = line.Substring(0, comma).Trim(), Title = line.Substring(comma + 1).Trim() });
                }
                return entries;
            }
            var ids = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(Root, "*.md")) {
                LanguageOf(Path.GetFileNameWithoutExtension(file), out string id);
                ids.Add(id);
            }
            foreach (string id in ids) {
                string path = PathOf(id);
                if (path != null) entries.Add(new Entry { Id = id, Title = Title(path, id) });
            }
            return entries;
        }

        internal string First() {
            return List().FirstOrDefault(e => !e.Group)?.Id;
        }

        internal string TitleOf(string id) {
            var entry = List().FirstOrDefault(e => !e.Group && e.Id == id);
            if (entry != null) return entry.Title;
            string path = PathOf(id);
            return path != null ? Title(path, id) : id;
        }

        static string Title(string file, string fallback) {
            foreach (string line in File.ReadLines(file)) {
                string t = line.Trim();
                if (t.StartsWith("# ")) return t.Substring(2).Trim();
            }
            return fallback;
        }

        // The file of a page in the language the guide shows: "lists", "lists.md" or "./lists.md".
        internal string PathOf(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            id = id.Trim();
            if (id.StartsWith("./")) id = id.Substring(2);
            if (id.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) id = id.Substring(0, id.Length - 3);
            if (id.Length == 0 || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return Localized(id, ".md");
        }
    }
}
