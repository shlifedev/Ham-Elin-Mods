using System;
using System.Collections.Generic;
using UnityEngine;

namespace HamSmartAbilities {
    // The ability the player uses to open the Smart Training window.
    public class ActSmartTrain : Ability {
        public override bool Perform() {
            // A failure while the window is built must not reach the game's ability code.
            Plugin.Guard("smart training", SmartTrain.Open);
            return false;
        }
    }

    // Adds the ability to the element table as a copy of the game's Quick Craft row, like Smart Craft:
    // no cost, used on local maps.
    internal static class TrainAbility {
        internal const int ElementId = 961202;
        internal const string Alias = "ActSmartTrain";
        const int QuickCraftId = 6012;
        const string IconSheet = "Media/Graphics/Icon/Element/icon_ability";

        internal static void Register() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.rows == null || elements.map == null) return;
            if (!elements.map.TryGetValue(QuickCraftId, out var origin)) return;
            ClassCache.caches.dict[Alias] = () => new ActSmartTrain();
            var row = SmartAbility.CloneRow(origin, ElementId, Alias, 2);
            ApplyNames();
            ACT.dict[Alias] = ACT.Create(row);
            var stone = SpriteSheet.Get(IconSheet, origin.alias);
            if (stone && !SpriteSheet.dict.ContainsKey(Alias)) SpriteSheet.dict[Alias] = TrainIcon.Build(stone, Alias) ?? stone;
        }

        internal static void ApplyNames() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.map == null || !elements.map.TryGetValue(ElementId, out var row)) return;
            row.name_JP = SmartText.In("JP", "똑똑한 훈련");
            row.detail_JP = SmartText.In("JP", "계약한 트레이너에게 어디서나 기술을 배우고 훈련받는다.");
            row.name = SmartText.T("똑똑한 훈련");
            row.detail = SmartText.T("계약한 트레이너에게 어디서나 기술을 배우고 훈련받는다.");
        }

        internal static void Grant() {
            if (EClass.pc == null || EClass.pc.elements == null) return;
            if (EClass.sources.elements.map.ContainsKey(ElementId) && !EClass.pc.elements.Has(ElementId))
                EClass.pc.elements.SetBase(ElementId, 1);
        }
    }

    // The picture of the ability, put together from the game's own art at startup: one of its blank
    // ability stones in another color, with the book of the Learning attribute on it.
    internal static class TrainIcon {
        const string AbilitySheet = "Media/Graphics/Icon/Element/icon_ability", ElementSheet = "Media/Graphics/Icon/Element/icon_elements";
        internal const string StoneName = "icon_ability_111", BookName = "ele_LER_m";
        internal const float Hue = .38f;

        // stone: used when the game no longer has the blank stone. Null when the art is missing.
        internal static Sprite Build(Sprite stone, string name, float hue = Hue) {
            try {
                var stoneSprite = SpriteSheet.Get(AbilitySheet, StoneName);
                var bookSprite = SpriteSheet.Get(ElementSheet, BookName);
                if (!stoneSprite || !bookSprite) return null;
                var canvas = SmartAbility.Pixels(stoneSprite);
                var book = SmartAbility.Pixels(bookSprite);
                int width = canvas.width, height = canvas.height;
                var pixels = canvas.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Tint(pixels[i], hue);
                // The blank stone has a soft edge. The stones of the other abilities have a dark one.
                var edge = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (pixels[at].a < 40) continue;
                        if (x == 0 || y == 0 || x == width - 1 || y == height - 1 || pixels[at - 1].a < 40 || pixels[at + 1].a < 40 || pixels[at - width].a < 40 || pixels[at + width].a < 40) edge.Add(at);
                    }
                foreach (int at in edge) pixels[at] = Darken(pixels[at], .5f);

                // The part of the book sprite that is drawn, centered on the stone.
                var ink = book.GetPixels32();
                int minX = book.width, maxX = -1, minY = book.height, maxY = -1;
                for (int y = 0; y < book.height; y++)
                    for (int x = 0; x < book.width; x++) {
                        if (ink[y * book.width + x].a < 40) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                if (maxX < 0) return null;
                int left = (width - (maxX - minX + 1)) / 2 - minX, bottom = (height - (maxY - minY + 1)) / 2 - minY;
                var covered = new bool[pixels.Length];
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++) {
                        Color32 c = ink[y * book.width + x];
                        int tx = x + left, ty = y + bottom;
                        if (c.a < 40 || tx < 0 || ty < 0 || tx >= width || ty >= height) continue;
                        int at = ty * width + tx;
                        if (pixels[at].a < 40) continue; // never paint outside the stone
                        pixels[at] = new Color32(c.r, c.g, c.b, pixels[at].a);
                        covered[at] = true;
                    }
                // A dark rim around the book, as the game's own pictures have on their stones.
                var rim = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (covered[at] || pixels[at].a < 40) continue;
                        if ((x > 0 && covered[at - 1]) || (x < width - 1 && covered[at + 1]) || (y > 0 && covered[at - width]) || (y < height - 1 && covered[at + width])) rim.Add(at);
                    }
                foreach (int at in rim) pixels[at] = Darken(pixels[at], .42f);
                canvas.SetPixels32(pixels);
                canvas.Apply();
                canvas.name = name;
                canvas.filterMode = stoneSprite.texture.filterMode;
                canvas.wrapMode = TextureWrapMode.Clamp;
                canvas.hideFlags = HideFlags.HideAndDontSave;
                var sprite = Sprite.Create(canvas, new Rect(0, 0, width, height), new Vector2(.5f, .5f), stoneSprite.pixelsPerUnit);
                sprite.name = name;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.Destroy(book);
                return sprite;
            } catch (Exception e) {
                Plugin.Warn("Training icon: " + e.Message);
                return null;
            }
        }

        // The stone in another color with its shading kept.
        static Color32 Tint(Color32 c, float hue) {
            if (c.a == 0) return c;
            Color.RGBToHSV(c, out _, out float saturation, out float value);
            Color shade = Color.HSVToRGB(hue, Mathf.Clamp01(saturation * 1.1f + .2f), Mathf.Clamp01((value - .55f) * 1.7f + .55f));
            shade.a = c.a / 255f;
            return shade;
        }

        static Color32 Darken(Color32 c, float factor) {
            return new Color32((byte)(c.r * factor), (byte)(c.g * factor), (byte)(c.b * factor), c.a);
        }
    }
}
