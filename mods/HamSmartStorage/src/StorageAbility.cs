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

    // The ability as shared/HamAbility needs it: a copy of Quick Craft (6012), so it has no cost and
    // is used on local maps.
    internal static class StorageAbility {
        internal const int ElementId = 961204;
        internal const string Alias = "ActSmartStorage";
        // Card.mapStr key holding the alias while a save is written (see HamAbilitySlots).
        internal const int OwnAliasKey = 961205;

        internal static readonly HamAbilityDef Def = new HamAbilityDef {
            ElementId = ElementId, Alias = Alias, OwnAliasKey = OwnAliasKey, SortOffset = 3,
            Create = () => new ActSmartStorage(),
            Names = row => {
                row.name_JP = StorageText.In("JP", "똑똑한 창고");
                row.detail_JP = StorageText.In("JP", "거점의 상자를 한 창에서 보고 정리한다. 바깥에서는 방문한 거점의 기록을 본다.");
                row.name = StorageText.T("똑똑한 창고");
                row.detail = StorageText.T("거점의 상자를 한 창에서 보고 정리한다. 바깥에서는 방문한 거점의 기록을 본다.");
            },
            Icon = quickCraft => StorageIcon.Build(Alias),
        };
    }

    // Crimson-red blank ability stone overlaid with the game's chest card sprite tinted to warm
    // oak wood (raw chest sprites store grayscale wood planks so Elin can apply material colors
    // at draw time), scaled to fit inside the stone.
    internal static class StorageIcon {
        // Slightly cool crimson so the warm golden-oak chest separates cleanly from the stone.
        const float Hue = .985f;

        internal static Sprite Build(string name) {
            var raw = FindChestSprite();
            if (!raw) return null;
            Texture2D tintedTex = null;
            Sprite tintedSprite = null;
            try {
                tintedTex = TintChestWood(raw);
                tintedSprite = Sprite.Create(tintedTex, new Rect(0, 0, tintedTex.width, tintedTex.height), new Vector2(.5f, .5f), raw.pixelsPerUnit);
                return HamAbility.StoneIcon(name, tintedSprite, Hue, saturationGain: 1.05f, saturationLift: .30f, valueGain: 1.65f, rim: .28f, fit: true);
            } finally {
                if (tintedSprite) Object.Destroy(tintedSprite);
                if (tintedTex) Object.Destroy(tintedTex);
            }
        }

        static Texture2D TintChestWood(Sprite raw) {
            var tex = HamAbility.Pixels(raw);
            var pixels = tex.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) {
                Color32 c = pixels[i];
                if (c.a < 40) continue;
                Color.RGBToHSV(c, out _, out float s, out float v);
                if (s < .22f && v > .24f) {
                    // Preserve highlights and shading across grayscale planks while applying classic chest wood tones.
                    Color wood = new Color(Mathf.Clamp01(v * .92f), Mathf.Clamp01(v * .63f), Mathf.Clamp01(v * .30f), c.a / 255f);
                    pixels[i] = wood;
                } else if (s >= .22f) {
                    // Keep the brass lock clasp bright gold so it pops against both oak wood and dark straps.
                    Color clasp = new Color(Mathf.Clamp01((c.r / 255f) * 1.15f), Mathf.Clamp01((c.g / 255f) * 1.12f), Mathf.Clamp01((c.b / 255f) * .95f), c.a / 255f);
                    pixels[i] = clasp;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            return tex;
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
    }
}
