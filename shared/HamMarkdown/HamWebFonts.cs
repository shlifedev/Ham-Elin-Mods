using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HamShared {
    // The fonts of the guide window: the system fonts a browser on Windows shows a page in (Segoe
    // UI, Malgun Gothic and the CJK faces of the other languages, Consolas for code, the Segoe
    // icon font), made into TextMeshPro font assets that fill their atlas as text needs glyphs.
    // The CJK face of the language the guide shows comes first among the fallbacks (Prefer).
    //
    // TextMeshPro 3.0 loads a face only from a Font object with its data inside, which a system
    // font is not. Each face here has a placeholder Font, and the prefix on
    // FontEngine.LoadFontFace(Font, int) loads the font file behind it instead. Where the files
    // are missing, as on another system, the game's own TextMeshPro fonts stand in.
    //
    // Every mod that lists this unit has its own copy of it, and each copy names what it gives
    // TextMeshPro after the mod: font assets, materials and placeholder fonts all start with
    // Prefix. The tags <font="..."> find the assets of this copy through MaterialReferenceManager,
    // so two copies never answer for each other. TMP_Text.OnFontAssetRequest is not used: it is
    // one delegate for the whole game, and only its last subscriber's answer counts.
    internal static class HamWebFonts {
        internal static TMP_FontAsset Sans, Mono, Icons;
        internal static bool HasIcons => Icons != null;
        internal const string Prefix = "HamMd." + HamBuild.ResourcePrefix + ".";
        // The tags that switch to the code font and the icon font. Without the font, the text
        // stays in the font it is in; a lone </font> is harmless.
        internal static string MonoTag => Mono != null ? "<font=\"" + Mono.name + "\">" : "";
        internal static string IconTag => Icons != null ? "<font=\"" + Icons.name + "\">" : "";
        static readonly Dictionary<Font, string> files = new Dictionary<Font, string>();
        static readonly StringBuilder report = new StringBuilder();
        static bool tried;

        internal static string Report => report.ToString();

        internal static void Patch(Harmony harmony) {
            HamHooks.Patch(harmony, typeof(FontEngine), "LoadFontFace", typeof(HamWebFonts),
                prefix: nameof(BeforeLoadFontFace), args: new[] { typeof(Font), typeof(int) });
        }

        // The arguments bind by position (__0, __1): LoadFontFace has many overloads.
        static bool BeforeLoadFontFace(Font __0, int __1, ref FontEngineError __result) {
            if (__0 == null || !files.TryGetValue(__0, out string path)) return true;
            __result = FontEngine.LoadFontFace(path, __1);
            return false;
        }

        // Makes the font assets once, when the window first opens.
        internal static void Ensure() {
            if (tried) return;
            tried = true;
            try {
                Shaders();
                Build();
            } catch (Exception e) {
                report.Append(" error=").Append(e.Message);
                HamLog.Warn("Guide fonts failed: " + e);
            }
            if (Sans == null) Sans = GameFallback();
            Register(Mono);
            Register(Icons);
            HamLog.Note("Guide fonts:" + report);
        }

        // Makes a font asset of this copy known to the <font> tag by its name. The asset and its
        // material carry the hash of their own names, which are unique to this copy.
        static void Register(TMP_FontAsset asset) {
            if (asset == null) return;
            try {
                asset.hashCode = TMP_TextUtilities.GetSimpleHashCode(asset.name);
                if (asset.material != null) {
                    asset.material.name = asset.name + " Material";
                    asset.materialHashCode = TMP_TextUtilities.GetSimpleHashCode(asset.material.name);
                }
                MaterialReferenceManager.AddFontAsset(asset);
            } catch (Exception e) {
                report.Append(" register-").Append(asset.name).Append('=').Append(e.Message);
            }
        }

        // The CJK faces by the language code they suit, the fallbacks after them, and the faces of
        // this copy whose fallback tables Prefer orders. A game font that stands in is never changed.
        static readonly List<KeyValuePair<string, TMP_FontAsset>> cjkFaces = new List<KeyValuePair<string, TMP_FontAsset>>();
        static readonly List<TMP_FontAsset> lastFallbacks = new List<TMP_FontAsset>();
        static readonly List<TMP_FontAsset> mains = new List<TMP_FontAsset>();
        static string preferred;

        static void Build() {
            var cjk = new[] {
                new KeyValuePair<string, string[][]>("KR", new[] { new[] { "malgun.ttf" }, new[] { "malgunbd.ttf" } }),
                new KeyValuePair<string, string[][]>("JP", new[] { new[] { "YuGothR.ttc", "meiryo.ttc", "msgothic.ttc" }, new[] { "YuGothB.ttc", "meiryob.ttc" } }),
                new KeyValuePair<string, string[][]>("CN", new[] { new[] { "msyh.ttc", "msyh.ttf", "simsun.ttc" }, new[] { "msyhbd.ttc", "msyhbd.ttf" } }),
                new KeyValuePair<string, string[][]>("ZHTW", new[] { new[] { "msjh.ttc", "msjh.ttf", "mingliu.ttc" }, new[] { "msjhbd.ttc", "msjhbd.ttf" } }),
            };
            foreach (var pair in cjk) {
                var face = Face("cjk-" + pair.Key, pair.Value[0], pair.Value[1], null);
                if (face != null) cjkFaces.Add(new KeyValuePair<string, TMP_FontAsset>(pair.Key, face));
            }
            var symbol = Face("symbol", new[] { "seguisym.ttf" }, null, null);
            if (symbol != null) lastFallbacks.Add(symbol);
            var emoji = Face("emoji", new[] { "seguiemj.ttf" }, null, null);
            if (emoji != null) lastFallbacks.Add(emoji);
            var game = GameFallback();
            if (game != null) lastFallbacks.Add(game);

            Sans = Face("sans", new[] { "segoeui.ttf", "arial.ttf" }, new[] { "segoeuib.ttf", "arialbd.ttf" }, new[] { "seguisb.ttf" },
                new[] { "segoeuii.ttf" }, new[] { "segoeuiz.ttf" });
            Mono = Face("mono", new[] { "consola.ttf", "CascadiaMono.ttf", "cour.ttf" }, new[] { "consolab.ttf", "courbd.ttf" }, null,
                new[] { "consolai.ttf" }, new[] { "consolaz.ttf" });
            Icons = Face("icon", new[] { "SegoeIcons.ttf", "segmdl2.ttf" }, null, null);
            if (Sans != null) mains.Add(Sans);
            if (Mono != null) mains.Add(Mono);
            Prefer(HamGuideLanguage.Current);
        }

        // Puts the CJK face of a language first among the fallbacks, so the Han characters of a
        // page take the shapes of its language. The window calls it when the language changes.
        internal static void Prefer(string lang) {
            if (mains.Count == 0 || lang == preferred) return;
            preferred = lang;
            var table = cjkFaces.Where(f => f.Key == lang).Concat(cjkFaces.Where(f => f.Key != lang)).Select(f => f.Value).ToList();
            table.AddRange(lastFallbacks);
            foreach (var main in mains) main.fallbackFontAssetTable = new List<TMP_FontAsset>(table);
        }

        // A dynamic font asset for a font file, with its bold (700), semibold (600), italic and
        // bold italic faces in the weight table. Null when the regular file is missing.
        static TMP_FontAsset Face(string label, string[] regular, string[] bold, string[] semibold, string[] italic = null, string[] boldItalic = null) {
            var face = Load(label, regular);
            if (face == null) return null;
            var heavy = Load(label + "-bold", bold);
            var medium = Load(label + "-semibold", semibold) ?? heavy;
            var slant = Load(label + "-italic", italic);
            var heavySlant = Load(label + "-bolditalic", boldItalic);
            var table = face.fontWeightTable;
            if (table != null && table.Length > 7) {
                if (heavy != null) table[7].regularTypeface = heavy;
                if (medium != null) table[6].regularTypeface = medium;
                if (slant != null) table[4].italicTypeface = slant;
                if (heavySlant != null) table[7].italicTypeface = heavySlant;
            }
            return face;
        }

        static TMP_FontAsset Load(string label, string[] names) {
            if (names == null) return null;
            string path = names.Select(FontFile).FirstOrDefault(p => p != null);
            if (path == null) return null;
            var font = new Font(Prefix + label);
            files[font] = path;
            var asset = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (asset == null) {
                files.Remove(font);
                report.Append(' ').Append(label).Append("=failed:").Append(Path.GetFileName(path));
                return null;
            }
            asset.name = Prefix + label;
            asset.ReadFontAssetDefinition();
            report.Append(' ').Append(label).Append('=').Append(Path.GetFileName(path));
            return asset;
        }

        static string FontFile(string name) {
            foreach (string dir in new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
            }) {
                if (string.IsNullOrEmpty(dir)) continue;
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        // The game's own TextMeshPro font for its language, or TextMeshPro's default.
        static TMP_FontAsset GameFallback() {
            try {
                var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f => f != null && !f.name.StartsWith("HamMd.")).ToList();
                return all.FirstOrDefault(f => f.name.Contains("Boku2")) ?? TMP_Settings.defaultFontAsset ?? all.FirstOrDefault();
            } catch {
                return null;
            }
        }

        // CreateFontAsset makes its material with TextMeshPro's mobile SDF shader. Loading the game's
        // own TextMeshPro font brings that shader in; without it, the desktop SDF shader stands in.
        static void Shaders() {
            const string mobile = "TextMeshPro/Mobile/Distance Field";
            if (Shader.Find(mobile) == null) {
                var def = GameFallback();
                if (def != null && def.material != null) report.Append(" game-shader=").Append(def.material.shader.name);
            }
            var shader = Shader.Find(mobile);
            if (shader == null) {
                shader = Shader.Find("TextMeshPro/Distance Field")
                    ?? Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s => s.name.StartsWith("TextMeshPro/") && s.name.Contains("Distance Field"));
                if (shader != null) AccessTools.Field(typeof(ShaderUtilities), "k_ShaderRef_MobileSDF")?.SetValue(null, shader);
            }
            report.Append(" shader=").Append(shader != null ? shader.name : "none");
        }

        // Whether the icon font has a glyph for each code point, for the test entry.
        internal static string IconReport(IEnumerable<char> chars) {
            if (Icons == null) return "no icon font";
            var missing = chars.Where(c => !Icons.HasCharacter(c, false, true)).Select(c => ((int)c).ToString("X4")).ToList();
            return missing.Count == 0 ? "all icons found" : "missing icons " + string.Join(",", missing);
        }
    }
}
