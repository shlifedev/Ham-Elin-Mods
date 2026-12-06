using System;
using System.Collections.Generic;
using System.Reflection;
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

    // Keeps a save usable after the mod is removed. An ability on the hot bar is a thing that
    // stores the alias of the ability, and the game turns an alias it does not know into self-harm
    // (TraitAbility.CreateAct, ACT.Create). So the mod's aliases never reach a save file: while the
    // game writes one, such a thing holds the alias of Quick Craft, which both abilities are copies
    // of, and its own alias under a key the game does not read. Without the mod the slot is a
    // Quick Craft slot. The learned elements need no such care: the game drops an element id it
    // does not know when it loads (ElementContainer.OnDeserialized).
    internal static class AbilitySlots {
        // The key in Card.mapStr for the alias that is put back. Stored in saves; never change it.
        internal const int OwnAliasKey = 961200;
        // True from the start of a save until the aliases are back.
        internal static bool Hidden;

        static bool Ours(string alias) { return alias == SmartAbility.Alias || alias == TrainAbility.Alias; }

        // The player's things that hold an ability and pass the test. The game lets nobody else hold one.
        static List<Thing> Slots(Func<Thing, bool> test) {
            var pc = EClass.pc;
            return pc == null || pc.things == null ? new List<Thing>() : pc.things.List(t => t.trait is TraitAbility && test(t));
        }

        // Before the game writes a save (event elin.game.pre_save).
        internal static void Hide() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || !elements.map.TryGetValue(SmartAbility.QuickCraftId, out var vanilla)) return;
            Hidden = true;
            foreach (var thing in Slots(t => Ours(t.c_idAbility))) {
                thing.SetStr(OwnAliasKey, thing.c_idAbility);
                thing.c_idAbility = vanilla.alias;
            }
        }

        // After the save is written (elin.game.post_save), and once for a loaded game.
        // loaded: the hot bar may have been drawn with Quick Craft in these slots already.
        internal static void Restore(bool loaded) {
            Hidden = false;
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null) return;
            bool any = false;
            foreach (var thing in Slots(t => Ours(t.GetStr(OwnAliasKey)))) {
                string alias = thing.GetStr(OwnAliasKey);
                // An ability that failed to register stays Quick Craft and keeps its note.
                if (!elements.alias.ContainsKey(alias)) continue;
                thing.c_idAbility = alias;
                thing.SetStr(OwnAliasKey, null);
                // The trait keeps the act it made first, so a slot that was drawn gets a new trait.
                if (loaded) thing.ApplyTrait();
                any = true;
            }
            if (!loaded || !any) return;
            WidgetCurrentTool.dirty = true;
            LayerInventory.SetDirtyAll();
        }

        // ---- test steps (scripts/qa) -------------------------------------------------------------

        static string Describe() {
            var parts = new List<string>();
            foreach (var thing in Slots(t => true)) {
                string own = thing.GetStr(OwnAliasKey);
                if (Ours(thing.c_idAbility) || own != null) parts.Add(thing.c_idAbility + (own == null ? "" : "(" + own + ")") + "@" + thing.invX + "," + thing.invY);
            }
            return parts.Count + " slots: " + string.Join(" ", parts);
        }

        internal static string Automate(string[] p) {
            switch (p[0]) {
                case "slots": return Describe();
                case "slots-put": {
                    // Both abilities on free hot bar slots, as a drop from the ability list makes them.
                    var pc = EClass.pc;
                    foreach (string alias in new[] { SmartAbility.Alias, TrainAbility.Alias }) {
                        if (Slots(t => t.c_idAbility == alias).Count > 0) continue;
                        int slot = 0;
                        while (slot < 9 && pc.things.Find(t => t.invY == 1 && t.invX == slot, false) != null) slot++;
                        if (slot == 9) return "ERROR no free hot bar slot";
                        CardBlueprint.SetNormalRarity();
                        Thing thing = ThingGen.Create("ability");
                        pc.AddThing(thing, false, slot, 1);
                        thing.c_idAbility = alias;
                        thing.invY = 1;
                        thing.invX = slot;
                    }
                    WidgetCurrentTool.dirty = true;
                    return Describe();
                }
                case "slots-check": {
                    // What a save would hold: no alias of the mod, and every one of them back afterwards.
                    int before = Slots(t => Ours(t.c_idAbility)).Count;
                    if (before == 0) return "ERROR no ability of the mod on the hot bar";
                    Hide();
                    string saved = Describe();
                    int leaked = Slots(t => Ours(t.c_idAbility)).Count, noted = Slots(t => Ours(t.GetStr(OwnAliasKey))).Count;
                    Restore(p.Length > 1 && p[1] == "loaded");
                    int after = Slots(t => Ours(t.c_idAbility)).Count, left = Slots(t => t.GetStr(OwnAliasKey) != null).Count;
                    bool ok = leaked == 0 && noted == before && after == before && left == 0;
                    return (ok ? "ok " : "ERROR ") + "saved [" + saved + "] restored [" + Describe() + "]";
                }
                default: return null;
            }
        }
    }

    // Adds the ability to the element table as a copy of the game's Quick Craft row,
    // so cost, category and targeting follow the game's own ability.
    internal static class SmartAbility {
        internal const int ElementId = 961201;
        internal const string Alias = "ActSmartCraft";
        internal const int QuickCraftId = 6012;
        const string IconSheet = "Media/Graphics/Icon/Element/icon_ability";

        internal static void Register() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || elements.rows == null || elements.map == null) return;
            if (!elements.map.TryGetValue(QuickCraftId, out var origin)) return;
            ClassCache.caches.dict[Alias] = () => new ActSmartCraft();
            var row = CloneRow(origin, ElementId, Alias, 1);
            ApplyNames();
            ACT.dict[Alias] = ACT.Create(row);
            var icon = SpriteSheet.Get(IconSheet, origin.alias);
            if (icon && !SpriteSheet.dict.ContainsKey(Alias)) SpriteSheet.dict[Alias] = RedIcon(icon) ?? icon;
        }

        // The row of one of the mod's abilities: a copy of the game's row under our id and alias.
        internal static SourceElement.Row CloneRow(SourceElement.Row origin, int id, string alias, int sortOffset) {
            var elements = EClass.sources.elements;
            if (elements.map.TryGetValue(id, out var row)) return row;
            row = new SourceElement.Row();
            foreach (FieldInfo field in typeof(SourceElement.Row).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(row, field.GetValue(origin));
            row.id = id;
            row.alias = alias;
            row.type = alias;
            row.sort = origin.sort + sortOffset;
            elements.rows.Add(row);
            elements.map[id] = row;
            elements.alias[alias] = row;
            Plugin.Note("Ability registered: " + alias + " (" + id + ")");
            return row;
        }

        // A red copy of the Quick Craft icon, so the two abilities can be told apart in the list and on the hot bar.
        // The icon sheet is not readable, so the pixels come through a render texture.
        internal static Sprite RedIcon(Sprite source) {
            try {
                Texture2D sheet = source.texture;
                var copy = Pixels(source);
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

        // A readable copy of the part of the sheet that the sprite shows.
        internal static Texture2D Pixels(Sprite source) {
            Texture2D sheet = source.texture;
            Rect rect = source.textureRect;
            var target = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(sheet, target);
            RenderTexture.active = target;
            var copy = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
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

        internal static void Grant() {
            if (EClass.pc == null || EClass.pc.elements == null) return;
            if (EClass.sources.elements.map.ContainsKey(ElementId) && !EClass.pc.elements.Has(ElementId))
                EClass.pc.elements.SetBase(ElementId, 1);
        }
    }
}
