using System;
using System.Collections.Generic;
using HamShared;
using UnityEngine;

namespace HamSmartStorage {
    // Ability used to open the Smart Storage window.
    public class ActSmartStorage : Ability {
        public override bool Perform() {
            Plugin.Guard("smart storage", StorageWindow.Toggle);
            return false;
        }
    }

    // Registers ActSmartStorage cloned from Quick Craft (6012): no cost, local maps only.
    internal static class StorageAbility {
        internal const int ElementId = 961204;
        internal const string Alias = "ActSmartStorage";
        // Card.mapStr key holding the alias while a save is written (see HamAbilitySlots).
        internal const int OwnAliasKey = 961205;
        const string IconSheet = "Media/Graphics/Icon/Element/icon_ability";

        internal static void Register() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.rows == null || elements.map == null) return;
            if (!elements.map.TryGetValue(HamAbility.QuickCraftId, out var origin)) return;
            ClassCache.caches.dict[Alias] = () => new ActSmartStorage();
            var row = HamAbility.CloneRow(origin, ElementId, Alias, 3);
            ApplyNames();
            ACT.dict[Alias] = ACT.Create(row);
            var fallback = SpriteSheet.Get(IconSheet, origin.alias);
            if (!SpriteSheet.dict.ContainsKey(Alias)) {
                var built = StorageIcon.Build(Alias);
                if (built) SpriteSheet.dict[Alias] = built;
                else if (fallback) SpriteSheet.dict[Alias] = fallback;
            }
        }

        internal static void ApplyNames() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.map == null || !elements.map.TryGetValue(ElementId, out var row)) return;
            row.name_JP = StorageText.In("JP", "똑똑한 창고");
            row.detail_JP = StorageText.In("JP", "거점의 상자를 한 창에서 보고 정리한다. 바깥에서는 방문한 거점의 기록을 본다.");
            row.name = StorageText.T("똑똑한 창고");
            row.detail = StorageText.T("거점의 상자를 한 창에서 보고 정리한다. 바깥에서는 방문한 거점의 기록을 본다.");
        }

        internal static void Grant() { HamAbility.Grant(ElementId); }

        internal static bool HasCustomIcon() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || !elements.map.TryGetValue(HamAbility.QuickCraftId, out var origin)) return false;
            var fallback = SpriteSheet.Get(IconSheet, origin.alias);
            return SpriteSheet.dict.TryGetValue(Alias, out var ours) && ours && ours != fallback;
        }
    }

    // Blue-tinted blank ability stone overlaid with the game's wooden chest card sprite.
    internal static class StorageIcon {
        const string AbilitySheet = "Media/Graphics/Icon/Element/icon_ability";
        const string StoneName = "icon_ability_111";
        const float Hue = .58f;

        internal static Sprite Build(string name) {
            Texture2D canvas = null;
            Texture2D emblem = null;
            try {
                var stoneSprite = SpriteSheet.Get(AbilitySheet, StoneName);
                if (!stoneSprite) return null;
                Sprite chestSprite = FindChestSprite();
                if (!chestSprite) return null;

                canvas = HamAbility.Pixels(stoneSprite);
                emblem = HamAbility.Pixels(chestSprite);
                int width = canvas.width, height = canvas.height;
                var pixels = canvas.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Tint(pixels[i], Hue);

                // Darken outer border so the stone matches Elin's built-in ability buttons.
                var edge = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (pixels[at].a < 40) continue;
                        if (x == 0 || y == 0 || x == width - 1 || y == height - 1
                            || pixels[at - 1].a < 40 || pixels[at + 1].a < 40
                            || pixels[at - width].a < 40 || pixels[at + width].a < 40)
                            edge.Add(at);
                    }
                foreach (int at in edge) pixels[at] = Darken(pixels[at], .5f);

                // Crop emblem to non-transparent bounds and fit cleanly inside the stone.
                var ink = emblem.GetPixels32();
                int ew = emblem.width, eh = emblem.height;
                int minX = ew, maxX = -1, minY = eh, maxY = -1;
                for (int y = 0; y < eh; y++)
                    for (int x = 0; x < ew; x++) {
                        if (ink[y * ew + x].a < 40) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                if (maxX < 0) return null;

                int srcW = maxX - minX + 1, srcH = maxY - minY + 1;
                int maxDrawW = Mathf.Max(8, width - 10), maxDrawH = Mathf.Max(8, height - 10);
                float scale = Mathf.Min(1f, Mathf.Min((float)maxDrawW / srcW, (float)maxDrawH / srcH));
                int dstW = Mathf.Max(1, Mathf.RoundToInt(srcW * scale));
                int dstH = Mathf.Max(1, Mathf.RoundToInt(srcH * scale));
                int left = (width - dstW) / 2, bottom = (height - dstH) / 2;

                var covered = new bool[pixels.Length];
                for (int dy = 0; dy < dstH; dy++) {
                    int sy = minY + Mathf.Min(srcH - 1, (int)(dy / scale));
                    for (int dx = 0; dx < dstW; dx++) {
                        int sx = minX + Mathf.Min(srcW - 1, (int)(dx / scale));
                        Color32 c = ink[sy * ew + sx];
                        int tx = left + dx, ty = bottom + dy;
                        if (c.a < 40 || tx < 0 || ty < 0 || tx >= width || ty >= height) continue;
                        int at = ty * width + tx;
                        if (pixels[at].a < 40) continue;
                        pixels[at] = new Color32(c.r, c.g, c.b, pixels[at].a);
                        covered[at] = true;
                    }
                }

                // Thin dark outline around the emblem so it separates from the tinted stone.
                var rim = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (covered[at] || pixels[at].a < 40) continue;
                        if ((x > 0 && covered[at - 1]) || (x < width - 1 && covered[at + 1])
                            || (y > 0 && covered[at - width]) || (y < height - 1 && covered[at + width]))
                            rim.Add(at);
                    }
                foreach (int at in rim) pixels[at] = Darken(pixels[at], .4f);

                canvas.SetPixels32(pixels);
                canvas.Apply();
                canvas.name = name;
                canvas.filterMode = stoneSprite.texture.filterMode;
                canvas.wrapMode = TextureWrapMode.Clamp;
                canvas.hideFlags = HideFlags.HideAndDontSave;
                var sprite = Sprite.Create(canvas, new Rect(0, 0, width, height), new Vector2(.5f, .5f), stoneSprite.pixelsPerUnit);
                sprite.name = name;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                canvas = null;
                return sprite;
            } catch (Exception e) {
                Plugin.Warn("Storage icon: " + e.Message);
                return null;
            } finally {
                if (canvas) UnityEngine.Object.Destroy(canvas);
                if (emblem) UnityEngine.Object.Destroy(emblem);
            }
        }

        static Sprite FindChestSprite() {
            var cards = EClass.sources ? EClass.sources.cards : null;
            if (cards == null || cards.map == null) return null;
            foreach (string id in new[] { "chest3", "chest", "container_magic", "box" }) {
                if (cards.map.TryGetValue(id, out var row)) {
                    var sprite = row.GetSprite();
                    if (sprite) return sprite;
                }
            }
            return null;
        }

        static Color32 Tint(Color32 c, float hue) {
            if (c.a == 0) return c;
            Color.RGBToHSV(c, out _, out float saturation, out float value);
            Color shade = Color.HSVToRGB(hue, Mathf.Clamp01(saturation * 1.05f + .26f), Mathf.Clamp01((value - .55f) * 1.65f + .55f));
            shade.a = c.a / 255f;
            return shade;
        }

        static Color32 Darken(Color32 c, float factor) {
            return new Color32((byte)(c.r * factor), (byte)(c.g * factor), (byte)(c.b * factor), c.a);
        }
    }
}
