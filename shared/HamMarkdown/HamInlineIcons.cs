using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace HamShared {
    // A game icon inside a sentence, as an image stands in a line of text on the web. TextMeshPro
    // draws pictures in text from sprite assets, so each icon gets a small sprite asset of its own
    // made from the readable copy of its pixels, registered under a name that the <sprite> tag of
    // the text finds. The icon stands a little taller than the letters and dips under the line.
    // A sprite asset without a version counts as one from an old TextMeshPro: the first lookup
    // rebuilds its tables from the legacy list, which is empty here, so the version is set first.
    // The names start with the prefix of the mod, as the fonts do, so each copy has its own.
    internal static class HamInlineIcons {
        static readonly Dictionary<string, TMP_SpriteAsset> assets = new Dictionary<string, TMP_SpriteAsset>();
        static readonly FieldInfo Version = typeof(TMP_SpriteAsset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic);

        // The rich text that draws the icon of a card id, or null when there is no such icon.
        internal static string Tag(string id) {
            var asset = Asset(id);
            return asset == null ? null : "<sprite=\"" + asset.name + "\" index=0>";
        }

        static TMP_SpriteAsset Asset(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            if (assets.TryGetValue(id, out var known)) return known;
            TMP_SpriteAsset asset = null;
            try { asset = Make(id); }
            catch (System.Exception e) { HamLog.Warn("Icon " + id + " in text failed: " + e); }
            return assets[id] = asset;
        }

        static TMP_SpriteAsset Make(string id) {
            var texture = HamPictures.GameIcon(id)?.Texture;
            var shader = HamWeb.Flat ? HamWeb.Flat.shader : null;
            if (texture == null || shader == null || Version == null) return null;
            int w = texture.width, h = texture.height;
            var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            Version.SetValue(asset, "1.1.0");
            asset.name = HamWebFonts.Prefix + "icon." + Hash(id);
            asset.hashCode = TMP_TextUtilities.GetSimpleHashCode(asset.name);
            asset.spriteSheet = texture;
            var material = new Material(shader) { name = asset.name };
            material.mainTexture = texture;
            asset.material = material;
            asset.materialHashCode = TMP_TextUtilities.GetSimpleHashCode(material.name);
            var glyph = new TMP_SpriteGlyph { index = 0, metrics = new GlyphMetrics(w, h, 0, h * .82f, w), glyphRect = new GlyphRect(0, 0, w, h), scale = 1 };
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = id, scale = 1.3f });
            asset.UpdateLookupTables();
            MaterialReferenceManager.AddSpriteAsset(asset);
            return asset;
        }

        // Card ids are plain words, but the name goes into a tag, so only letters and digits stay.
        static string Hash(string id) {
            var safe = new System.Text.StringBuilder(id.Length);
            foreach (char c in id) safe.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '_');
            return safe + "_" + (TMP_TextUtilities.GetSimpleHashCode(id) & 0x7fffffff).ToString("x");
        }
    }
}
