using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace HamShared {
    // Translation lookup. Korean is the source language: each catalog in the mod's src/i18n maps
    // a Korean string to its translation and is embedded in the DLL as <resourcePrefix>.<CODE>.json.
    // A language without a catalog reads the English one, and a string without a translation
    // stays Korean.
    internal static class HamText {
        static readonly Dictionary<string, Dictionary<string, string>> catalogs = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        // The catalog code of a language code of the game, such as KR for ko.
        internal static string Code(string gameCode) {
            string code = (gameCode ?? "").ToUpperInvariant();
            switch (code) {
                case "KO": return "KR";
                case "JA": return "JP";
                case "ZH": case "ZH-CN": return "CN";
                case "ZH-TW": case "TW": return "ZHTW";
                case "PT-BR": case "BR": return "PTBR";
                case "VI": return "VN";
            }
            return code;
        }

        // The embedded catalog of one code as written, or null when the mod has none for it.
        // Throws when the catalog cannot be read.
        internal static Dictionary<string, string> Read(string code) {
            using (var stream = typeof(HamText).Assembly.GetManifestResourceStream(HamBuild.ResourcePrefix + "." + code + ".json")) {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
            }
        }

        static Dictionary<string, string> Catalog(string code) {
            if (code == "KR") return null;
            if (catalogs.TryGetValue(code, out var table)) return table;
            try { table = Read(code); }
            catch (Exception e) { HamLog.Warn("Catalog " + code + " failed: " + e.Message); }
            if (table == null && code != "EN") table = Catalog("EN");
            return catalogs[code] = table;
        }

        // The text in the language of a catalog code.
        internal static string In(string code, string korean) {
            var table = Catalog(code);
            return table != null && table.TryGetValue(korean, out var text) && !string.IsNullOrEmpty(text) ? text : korean;
        }

        // The text in the language of the game.
        internal static string T(string korean) { return In(Code(Lang.langCode), korean); }
        internal static string T(string korean, params object[] args) { return string.Format(T(korean), args); }
    }
}
