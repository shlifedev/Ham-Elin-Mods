using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace HamShared {
    // The one ability of a mod, said once (HamAbility.Define).
    internal sealed class HamAbilityDef {
        // The element id and the alias, both stored in saves. A released mod never changes them.
        internal int ElementId;
        internal string Alias;
        // The key in Card.mapStr under which a hot bar slot keeps the alias while the game writes a
        // save (HamAbilitySlots). Stored in saves as well.
        internal int OwnAliasKey;
        // How many places after Quick Craft the ability stands in the game's list.
        internal int SortOffset;
        // A new act of the mod's Ability class.
        internal Func<object> Create;
        // Writes name, detail, name_JP and detail_JP of the row from the mod's catalogs. It runs
        // again when the game's language changes.
        internal Action<SourceElement.Row> Names;
        // The mod's icon, made from the game's art. It gets the Quick Craft icon, which can be
        // missing, and a null answer keeps that icon.
        internal Func<Sprite, Sprite> Icon;
    }

    // What a mod needs for an ability of its own that the character always knows: its row in the
    // element table, the pixels of the game's icons to make its own from, and the grant.
    //
    // A mod calls Define once in Awake and Tick every frame in Update. Each mod has its own copy of
    // this class, so one copy looks after one ability.
    internal static class HamAbility {
        // The game's Quick Craft: no cost, used on local maps. The abilities of the mods are copies of its row.
        internal const int QuickCraftId = 6012;
        // The sheet of the game's ability icons, and its blank stone that StoneIcon colors.
        internal const string IconSheet = "Media/Graphics/Icon/Element/icon_ability", BlankStone = "icon_ability_111";

        static HamAbilityDef own;
        static Game granted;

        // Registers the ability now and whenever the game reads its tables again, follows the
        // game's language, and keeps the alias out of save files (HamAbilitySlots).
        internal static void Define(HamAbilityDef def) {
            own = def;
            HamAbilitySlots.Use(def.OwnAliasKey, def.Alias);
            Subscribe("elin.source.imported", Register);
            Subscribe("elin.source.lang_set", ApplyNames);
            Subscribe("elin.game.pre_save", HamAbilitySlots.Hide);
            Subscribe("elin.game.post_save", () => HamAbilitySlots.Restore(false));
            HamLog.Guard("ability", Register);
        }

        // An event of the game's mod manager. A handler that fails is logged and the game goes on.
        internal static void Subscribe(string eventId, Action handler) {
            Action guarded = () => HamLog.Guard(eventId, handler);
            HamLog.Guard("subscribe " + eventId, () => BaseModManager.SubscribeEvent(eventId, guarded));
        }

        // Once a frame. The ability is always known: it is granted once per loaded game, whichever
        // way the game started, and the hot bar slots get their alias back. False while no game runs.
        // newGame: called first on the frame a loaded game is seen.
        internal static bool Tick(Action newGame = null) {
            if (!EClass.core || !EClass.core.IsGameStarted || EClass.game == null || EClass.game.isLoading) return false;
            if (!ReferenceEquals(granted, EClass.game) && EClass.pc != null) {
                granted = EClass.game;
                if (newGame != null) HamLog.Guard("new game", newGame);
                if (own != null) HamLog.Guard("grant", () => Grant(own.ElementId));
                HamLog.Guard("hot bar", () => HamAbilitySlots.Restore(true));
            } else if (HamAbilitySlots.Hidden) {
                // The game does not say that a save is done when the save failed.
                HamLog.Guard("hot bar", () => HamAbilitySlots.Restore(false));
            }
            return true;
        }

        // Adds the ability to the element table as a copy of the game's Quick Craft row, so cost,
        // category and targeting follow the game's own ability.
        static void Register() {
            var def = own;
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (def == null || elements == null || elements.rows == null || elements.map == null) return;
            if (!elements.map.TryGetValue(QuickCraftId, out var origin)) return;
            ClassCache.caches.dict[def.Alias] = def.Create;
            var row = CloneRow(origin, def.ElementId, def.Alias, def.SortOffset);
            ApplyNames();
            ACT.dict[def.Alias] = ACT.Create(row);
            if (SpriteSheet.dict.ContainsKey(def.Alias)) return;
            var quickCraft = SpriteSheet.Get(IconSheet, origin.alias);
            var icon = def.Icon != null ? def.Icon(quickCraft) : null;
            if (!icon) icon = quickCraft;
            if (icon) SpriteSheet.dict[def.Alias] = icon;
        }

        // The element table has an English and a Japanese column. Every other language reads the
        // English column, which a language package overwrites with its own text.
        static void ApplyNames() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (own == null || own.Names == null || elements == null || elements.map == null) return;
            if (elements.map.TryGetValue(own.ElementId, out var row)) own.Names(row);
        }

        // True when the ability shows an icon of the mod's own and not the Quick Craft icon.
        internal static bool HasOwnIcon() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (own == null || elements == null || !elements.map.TryGetValue(QuickCraftId, out var origin)) return false;
            var quickCraft = SpriteSheet.Get(IconSheet, origin.alias);
            return SpriteSheet.dict.TryGetValue(own.Alias, out var ours) && ours && ours != quickCraft;
        }

        // An icon put together from the game's art: its blank ability stone in another color, with
        // the drawn part of an emblem centered on it. Null when the art is missing.
        // hue: of the stone, 0..1. saturationGain, saturationLift, valueGain: how the stone's shading
        // is kept. rim: how dark the line around the emblem is. fit: scale an emblem that is larger
        // than the stone down to it.
        internal static Sprite StoneIcon(string name, Sprite emblemSprite, float hue, float saturationGain, float saturationLift, float valueGain, float rim, bool fit) {
            Texture2D canvas = null, emblem = null;
            try {
                var stoneSprite = SpriteSheet.Get(IconSheet, BlankStone);
                if (!stoneSprite || !emblemSprite) return null;
                canvas = Pixels(stoneSprite);
                emblem = Pixels(emblemSprite);
                int width = canvas.width, height = canvas.height;
                var pixels = canvas.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) {
                    Color32 c = pixels[i];
                    if (c.a == 0) continue;
                    Color.RGBToHSV(c, out _, out float saturation, out float value);
                    Color shade = Color.HSVToRGB(hue, Mathf.Clamp01(saturation * saturationGain + saturationLift), Mathf.Clamp01((value - .55f) * valueGain + .55f));
                    shade.a = c.a / 255f;
                    pixels[i] = shade;
                }
                // The blank stone has a soft edge. The stones of the other abilities have a dark one.
                var edge = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (pixels[at].a < 40) continue;
                        if (x == 0 || y == 0 || x == width - 1 || y == height - 1 || pixels[at - 1].a < 40 || pixels[at + 1].a < 40 || pixels[at - width].a < 40 || pixels[at + width].a < 40) edge.Add(at);
                    }
                foreach (int at in edge) pixels[at] = Darken(pixels[at], .5f);

                // The part of the emblem that is drawn.
                var ink = emblem.GetPixels32();
                int inkWidth = emblem.width, inkHeight = emblem.height;
                int minX = inkWidth, maxX = -1, minY = inkHeight, maxY = -1;
                for (int y = 0; y < inkHeight; y++)
                    for (int x = 0; x < inkWidth; x++) {
                        if (ink[y * inkWidth + x].a < 40) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                if (maxX < 0) return null;
                int sourceWidth = maxX - minX + 1, sourceHeight = maxY - minY + 1;
                float scale = 1f;
                if (fit) scale = Mathf.Min(1f, Mathf.Min((float)Mathf.Max(8, width - 10) / sourceWidth, (float)Mathf.Max(8, height - 10) / sourceHeight));
                int drawWidth = Mathf.Max(1, Mathf.RoundToInt(sourceWidth * scale)), drawHeight = Mathf.Max(1, Mathf.RoundToInt(sourceHeight * scale));
                int left = (width - drawWidth) / 2, bottom = (height - drawHeight) / 2;
                var covered = new bool[pixels.Length];
                for (int dy = 0; dy < drawHeight; dy++) {
                    int sy = minY + Mathf.Min(sourceHeight - 1, (int)(dy / scale));
                    for (int dx = 0; dx < drawWidth; dx++) {
                        int sx = minX + Mathf.Min(sourceWidth - 1, (int)(dx / scale));
                        Color32 c = ink[sy * inkWidth + sx];
                        int tx = left + dx, ty = bottom + dy;
                        if (c.a < 40 || tx < 0 || ty < 0 || tx >= width || ty >= height) continue;
                        int at = ty * width + tx;
                        if (pixels[at].a < 40) continue; // never paint outside the stone
                        pixels[at] = new Color32(c.r, c.g, c.b, pixels[at].a);
                        covered[at] = true;
                    }
                }
                // A dark rim around the emblem, as the game's own pictures have on their stones.
                var around = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) {
                        int at = y * width + x;
                        if (covered[at] || pixels[at].a < 40) continue;
                        if ((x > 0 && covered[at - 1]) || (x < width - 1 && covered[at + 1]) || (y > 0 && covered[at - width]) || (y < height - 1 && covered[at + width])) around.Add(at);
                    }
                foreach (int at in around) pixels[at] = Darken(pixels[at], rim);
                canvas.SetPixels32(pixels);
                canvas.Apply();
                canvas.name = name;
                canvas.filterMode = stoneSprite.texture.filterMode;
                canvas.wrapMode = TextureWrapMode.Clamp;
                canvas.hideFlags = HideFlags.HideAndDontSave;
                var sprite = Sprite.Create(canvas, new Rect(0, 0, width, height), new Vector2(.5f, .5f), stoneSprite.pixelsPerUnit);
                sprite.name = name;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                canvas = null;      // the sprite keeps it
                return sprite;
            } catch (Exception e) {
                HamLog.Warn("Ability icon " + name + ": " + e.Message);
                return null;
            } finally {
                if (canvas) UnityEngine.Object.Destroy(canvas);
                if (emblem) UnityEngine.Object.Destroy(emblem);
            }
        }

        static Color32 Darken(Color32 c, float factor) {
            return new Color32((byte)(c.r * factor), (byte)(c.g * factor), (byte)(c.b * factor), c.a);
        }

        // The row of an ability: a copy of the game's row under the mod's id and alias, listed
        // sortOffset places after the original.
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
            HamLog.Note("Ability registered: " + alias + " (" + id + ")");
            return row;
        }

        // A readable copy of the part of the sheet that the sprite shows. The game's icon sheets are
        // not readable, so the pixels come through a render texture.
        internal static Texture2D Pixels(Sprite source) {
            Texture2D sheet = source.texture;
            Rect rect = source.textureRect;
            var target = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try {
                Graphics.Blit(sheet, target);
                RenderTexture.active = target;
                var copy = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
                copy.Apply();
                return copy;
            } finally {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // The character of the loaded game knows the ability.
        internal static void Grant(int elementId) {
            if (EClass.pc == null || EClass.pc.elements == null) return;
            if (EClass.sources.elements.map.ContainsKey(elementId) && !EClass.pc.elements.Has(elementId))
                EClass.pc.elements.SetBase(elementId, 1);
        }
    }

    // Keeps a save usable after the mod is removed. An ability on the hot bar is a thing that
    // stores the alias of the ability, and the game turns an alias it does not know into self-harm
    // (TraitAbility.CreateAct, ACT.Create). So the mod's aliases never reach a save file: while the
    // game writes one, such a thing holds the alias of Quick Craft, which the abilities are copies
    // of, and its own alias under a key the game does not read. Without the mod the slot is a
    // Quick Craft slot. The learned elements need no such care: the game drops an element id it
    // does not know when it loads (ElementContainer.OnDeserialized).
    //
    // HamAbility.Define and HamAbility.Tick drive this: Use once, Hide on the event
    // elin.game.pre_save, Restore(false) on elin.game.post_save and, because the game does not say
    // so when a save failed, in the next frame while Hidden is still set, and Restore(true) once
    // for every loaded game. Each mod has its own copy of this class and its own key, so two mods
    // on one hot bar do not touch each other's slots.
    internal static class HamAbilitySlots {
        static int key;
        static string[] aliases = new string[0];
        // True from the start of a save until the aliases are back.
        internal static bool Hidden;

        // ownAliasKey: the key in Card.mapStr for the alias that is put back. It is stored in
        // saves, so a released mod never changes it.
        internal static void Use(int ownAliasKey, params string[] ownAliases) {
            key = ownAliasKey;
            aliases = ownAliases ?? new string[0];
        }

        static bool Ours(string alias) { return alias != null && Array.IndexOf(aliases, alias) >= 0; }

        // The player's things that hold an ability and pass the test. The game lets nobody else hold one.
        static List<Thing> Slots(Func<Thing, bool> test) {
            var pc = EClass.pc;
            return pc == null || pc.things == null ? new List<Thing>() : pc.things.List(t => t.trait is TraitAbility && test(t));
        }

        // Before the game writes a save.
        internal static void Hide() {
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null || !elements.map.TryGetValue(HamAbility.QuickCraftId, out var vanilla)) return;
            Hidden = true;
            foreach (var thing in Slots(t => Ours(t.c_idAbility))) {
                thing.SetStr(key, thing.c_idAbility);
                thing.c_idAbility = vanilla.alias;
            }
        }

        // After the save is written, and once for a loaded game.
        // loaded: the hot bar may have been drawn with Quick Craft in these slots already.
        internal static void Restore(bool loaded) {
            Hidden = false;
            var elements = EClass.sources ? EClass.sources.elements : null;
            if (elements == null) return;
            bool any = false;
            foreach (var thing in Slots(t => Ours(t.GetStr(key)))) {
                string alias = thing.GetStr(key);
                // An ability that failed to register stays Quick Craft and keeps its note.
                if (!elements.alias.ContainsKey(alias)) continue;
                thing.c_idAbility = alias;
                thing.SetStr(key, null);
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
                string own = thing.GetStr(key);
                if (Ours(thing.c_idAbility) || own != null) parts.Add(thing.c_idAbility + (own == null ? "" : "(" + own + ")") + "@" + thing.invX + "," + thing.invY);
            }
            return parts.Count + " slots: " + string.Join(" ", parts);
        }

        // The steps slots, slots-put and slots-check of a mod's test entry. Null for any other step.
        internal static string Automate(string[] p) {
            switch (p[0]) {
                case "slots": return Describe();
                case "slots-put": {
                    // Every ability of the mod on a free hot bar slot, as a drop from the ability list makes it.
                    var pc = EClass.pc;
                    foreach (string alias in aliases) {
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
                    int leaked = Slots(t => Ours(t.c_idAbility)).Count, noted = Slots(t => Ours(t.GetStr(key))).Count;
                    Restore(p.Length > 1 && p[1] == "loaded");
                    int after = Slots(t => Ours(t.c_idAbility)).Count, left = Slots(t => t.GetStr(key) != null).Count;
                    bool ok = leaked == 0 && noted == before && after == before && left == 0;
                    return (ok ? "ok " : "ERROR ") + "saved [" + saved + "] restored [" + Describe() + "]";
                }
                default: return null;
            }
        }
    }
}
