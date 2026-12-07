using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HamShared {
    // The pictures of a page: "icon:<card id>" is the sprite of an item or a character,
    // "res:<path>" a sprite of the game's resources, and anything else a PNG or JPG file beside
    // the page. A WebM or MP4 file is a clip, which HamClip plays instead.
    internal static class HamPictures {
        static readonly Dictionary<string, Sprite> files = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Icon> icons = new Dictionary<string, Icon>();

        // A game icon: the sprite trimmed on the game's atlas, and a readable copy of its pixels
        // for a sprite inside text (null when the copy failed).
        internal sealed class Icon {
            internal Sprite Sprite;
            internal Texture2D Texture;
        }

        internal static Icon GameIcon(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            if (icons.TryGetValue(id, out var known)) return known;
            Icon icon = null;
            var map = EClass.sources?.cards?.map;
            if (map != null && map.TryGetValue(id, out var row)) {
                var sprite = row.GetSprite();
                if (sprite != null) icon = Tight(sprite);
            }
            return icons[id] = icon;
        }

        // small: the picture shows far below its size, as a thumbnail does, so its texture gets
        // mipmaps and stays smooth instead of grainy.
        internal static Sprite Load(string source, string dir, bool small = false) {
            if (string.IsNullOrEmpty(source)) return null;
            if (source.StartsWith("icon:")) return GameIcon(source.Substring(5))?.Sprite;
            if (source.StartsWith("res:")) {
                string path = source.Substring(4);
                var sprite = Resources.Load<Sprite>(path);
                if (sprite != null) return sprite;
                var texture = Resources.Load<Texture2D>(path);
                return texture == null ? null : Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
            if (source.Contains("://")) return null;
            string file = Path.GetFullPath(Path.Combine(dir, source));
            if (!File.Exists(file)) return null;
            string key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks + (small ? "|small" : "");
            if (files.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, small);
            if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(file))) return null;
            if (small) tex.Apply(true);
            tex.filterMode = small ? FilterMode.Trilinear : tex.width <= 128 ? FilterMode.Point : FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return files[key] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        // A sprite of the game stands in a cell larger than its drawing, a character with empty
        // rows above its head. The texture is not readable, so the cell is copied into a small
        // render texture and read back to find the drawn part; the picture shows only that part.
        static Icon Tight(Sprite sprite) {
            var icon = new Icon { Sprite = sprite };
            RenderTexture rt = null, before = RenderTexture.active;
            Texture2D copy = null;
            try {
                var tex = sprite.texture;
                Rect cell = sprite.textureRect;
                int w = Mathf.RoundToInt(cell.width), h = Mathf.RoundToInt(cell.height);
                if (tex == null || w <= 2 || h <= 2 || w > 1024 || h > 1024) return icon;
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt, new Vector2(cell.width / tex.width, cell.height / tex.height), new Vector2(cell.x / tex.width, cell.y / tex.height));
                RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                var pixels = copy.GetPixels32();
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) {
                        if (pixels[y * w + x].a < 12) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                if (maxX < 0) return icon;
                int tw = maxX - minX + 1, th = maxY - minY + 1;
                if (tw < w || th < h) icon.Sprite = Sprite.Create(tex, new Rect(cell.x + minX, cell.y + minY, tw, th), new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit);
                var part = new Color32[tw * th];
                for (int y = 0; y < th; y++) Array.Copy(pixels, (minY + y) * w + minX, part, y * tw, tw);
                var crop = new Texture2D(tw, th, TextureFormat.RGBA32, false) { name = HamWebFonts.Prefix + "picture." + sprite.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                crop.SetPixels32(part);
                crop.Apply(false, true);
                icon.Texture = crop;
                return icon;
            } catch (Exception e) {
                HamLog.Warn("Trimming sprite " + sprite.name + " failed: " + e.Message);
                return icon;
            } finally {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.Destroy(copy);
            }
        }
    }
}
