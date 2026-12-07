using System;
using HamShared;
using UnityEngine;

namespace HamSmartAbilities {
    // The ability the player uses to open the Smart Craft window.
    public class ActSmartCraft : Ability {
        public override bool Perform() {
            // A failure while the window is built must not reach the game's ability code.
            Plugin.Guard("smart craft", SmartCraft.Open);
            return false;
        }
    }

    // Adds the ability to the element table as a copy of the game's Quick Craft row,
    // so cost, category and targeting follow the game's own ability.
    internal static class SmartAbility {
        internal const int ElementId = 961201;
        internal const string Alias = "ActSmartCraft";
        // The key in Card.mapStr under which a hot bar slot keeps the alias while the game writes a
        // save (HamAbilitySlots in shared/HamAbility). Stored in saves; never change it.
        internal const int OwnAliasKey = 961200;
        const string IconSheet = "Media/Graphics/Icon/Element/icon_ability";

        internal static void Register() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.rows == null || elements.map == null) return;
            if (!elements.map.TryGetValue(HamAbility.QuickCraftId, out var origin)) return;
            ClassCache.caches.dict[Alias] = () => new ActSmartCraft();
            var row = HamAbility.CloneRow(origin, ElementId, Alias, 1);
            ApplyNames();
            ACT.dict[Alias] = ACT.Create(row);
            var icon = SpriteSheet.Get(IconSheet, origin.alias);
            if (icon && !SpriteSheet.dict.ContainsKey(Alias)) SpriteSheet.dict[Alias] = RedIcon(icon) ?? icon;
        }

        // A red copy of the Quick Craft icon, so the two abilities can be told apart in the list and on the hot bar.
        internal static Sprite RedIcon(Sprite source) {
            try {
                Texture2D sheet = source.texture;
                var copy = HamAbility.Pixels(source);
                int width = copy.width, height = copy.height;
                var pixels = copy.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Redden(pixels[i]);
                copy.SetPixels32(pixels);
                copy.Apply();
                copy.name = Alias;
                copy.filterMode = sheet.filterMode;
                copy.wrapMode = TextureWrapMode.Clamp;
                copy.hideFlags = HideFlags.HideAndDontSave;
                var sprite = Sprite.Create(copy, new Rect(0, 0, width, height), new Vector2(.5f, .5f), source.pixelsPerUnit);
                sprite.name = Alias;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                return sprite;
            } catch (Exception e) {
                Plugin.Warn("Ability icon: " + e.Message);
                return null;
            }
        }

        // Turns the stone behind the hammer red and keeps its shading. The cool steel of the hammer head
        // and the skin of the hand, which is much redder than the stone, stay as they are.
        static Color32 Redden(Color32 c) {
            Color.RGBToHSV(c, out float hue, out float saturation, out float value);
            if (hue > .5f && hue < .85f && saturation > .08f) return c;
            if (c.r - c.g > 45 && value > .5f) return c;
            Color shade = Color.HSVToRGB(0f, Mathf.Clamp01(saturation * 1.2f + .45f), Mathf.Clamp01(value * 1.08f));
            shade.a = c.a / 255f;
            return shade;
        }

        // The element table has an English and a Japanese column. Every other language reads the
        // English column, which a language package overwrites with its own text.
        internal static void ApplyNames() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.map == null || !elements.map.TryGetValue(ElementId, out var row)) return;
            row.name_JP = SmartText.In("JP", "똑똑한 제작");
            row.detail_JP = SmartText.In("JP", "맵에 있는 모든 설비의 제조법을 한 화면에 모아 크래프트한다.");
            row.name = SmartText.T("똑똑한 제작");
            row.detail = SmartText.T("맵에 있는 모든 설비의 제조법을 한 화면에 모아 크래프트한다.");
        }

        internal static void Grant() { HamAbility.Grant(ElementId); }
    }
}
