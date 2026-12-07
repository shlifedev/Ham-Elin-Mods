using System.Collections.Generic;
using System.Linq;

namespace HamAutoExploreWork {
    // The list of what exploring never picks up or gathers (Explore / Ignore): item ids, item
    // category ids and plant aliases. The player adds an item from its menu in the bag and takes
    // entries off in the settings. Ids do not change with the language of the game.
    internal static class Ignore {
        internal static List<string> Entries() {
            string text = Plugin.Instance.ExploreIgnore.Value ?? "";
            return text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToList();
        }

        internal static bool Has(string id) { return Entries().Contains(id); }

        internal static void Set(string id, bool ignored) {
            var entries = Entries();
            entries.Remove(id);
            if (ignored) entries.Add(id);
            Plugin.Instance.ExploreIgnore.Value = string.Join(",", entries.ToArray());
        }

        // What an entry is, for the settings: the name of the item, the category or the plant.
        internal static string Name(string id) {
            var sources = EClass.sources;
            SourceThing.Row thing;
            if (sources.things.map.TryGetValue(id, out thing)) return thing.GetName();
            SourceCategory.Row category;
            if (sources.categories.map.TryGetValue(id, out category)) return category.GetName();
            SourceObj.Row plant;
            if (sources.objs.alias.TryGetValue(id, out plant)) return plant.GetName();
            return id;
        }

        // Harmony postfix on InvOwner.ListInteractions(ButtonGrid, bool): the menu of an item in
        // the character's bag gets an entry that puts its kind on the list, or takes it off.
        static void ItemMenu(InvOwner __instance, bool context, InvOwner.ListInteraction __result) {
            try {
                var plugin = Plugin.Instance;
                if (!context || __result == null || !plugin || plugin.Off || !plugin.IgnoreMenu.Value) return;
                var thing = __result.thing;
                if (thing == null || __result.Count == 0 || InvOwner.HasTrader ||thing.GetRootCard() != EClass.pc) return;
                if (thing.trait is TraitAbility) return;
                string id = thing.id;
                bool listed = Has(id);
                string name = thing.source.GetName();
                __result.Add(AutoText.T(listed ? "탐험 중 다시 줍기" : "탐험 중 줍지 않기"), 1000, () => {
                    Set(id, !listed);
                    Indicator.Flash(AutoText.T(listed ? "탐험 중 다시 줍는다: {0}" : "탐험 중 줍지 않는다: {0}", name), listed ? Speech.Tone.Good : Speech.Tone.Warn);
                });
            } catch (System.Exception e) {
                Plugin.Warn("Item menu entry failed: " + e.Message);
            }
        }
    }
}
