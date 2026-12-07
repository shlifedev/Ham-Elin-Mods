using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace HamShared {
    // What a mod needs for an ability of its own that the character always knows: its row in the
    // element table, the pixels of the game's icons to make its own from, and the grant.
    internal static class HamAbility {
        // The game's Quick Craft: no cost, used on local maps. The abilities of the mods are copies of its row.
        internal const int QuickCraftId = 6012;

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
            Graphics.Blit(sheet, target);
            RenderTexture.active = target;
            var copy = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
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
    // A mod calls Use once, Hide on the event elin.game.pre_save and Restore(false) on
    // elin.game.post_save, and Restore(true) once for every loaded game. Each mod has its own copy
    // of this class and its own key, so two mods on one hot bar do not touch each other's slots.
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
