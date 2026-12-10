using System;
using HamShared;
using UnityEngine;

namespace HamSmartCrafting {
    // The ability the player uses to open the Smart Craft window.
    public class ActSmartCraft : Ability {
        public override bool Perform() {
            // A failure while the window is built must not reach the game's ability code.
            Plugin.Guard("smart craft", SmartCraft.Open);
            return false;
        }
    }

    // The ability as shared/HamAbility needs it: a copy of the game's Quick Craft row, so cost,
    // category and targeting follow the game's own ability.
    internal static class SmartAbility {
        internal const int ElementId = 961201;
        internal const string Alias = "ActSmartCraft";
        // The key in Card.mapStr under which a hot bar slot keeps the alias while the game writes a
        // save (HamAbilitySlots in shared/HamAbility). Stored in saves; never change it.
        internal const int OwnAliasKey = 961200;

        internal static readonly HamAbilityDef Def = new HamAbilityDef {
            ElementId = ElementId, Alias = Alias, OwnAliasKey = OwnAliasKey, SortOffset = 1,
            Create = () => new ActSmartCraft(),
            Names = row => {
                row.name_JP = SmartText.In("JP", "똑똑한 제작");
                row.detail_JP = SmartText.In("JP", "맵에 있는 모든 설비의 제조법을 한 화면에 모아 크래프트한다.");
                row.name = SmartText.T("똑똑한 제작");
                row.detail = SmartText.T("맵에 있는 모든 설비의 제조법을 한 화면에 모아 크래프트한다.");
            },
            Icon = quickCraft => quickCraft ? RedIcon(quickCraft) : null,
        };

        // A red copy of the Quick Craft icon, so the two abilities can be told apart in the list and on the hot bar.
        internal static Sprite RedIcon(Sprite source) {
            Texture2D copy = null;
            try {
                Texture2D sheet = source.texture;
                copy = HamAbility.Pixels(source);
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
                copy = null;        // the sprite keeps it
                return sprite;
            } catch (Exception e) {
                Plugin.Warn("Ability icon: " + e.Message);
                return null;
            } finally {
                if (copy) UnityEngine.Object.Destroy(copy);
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
    }
}
