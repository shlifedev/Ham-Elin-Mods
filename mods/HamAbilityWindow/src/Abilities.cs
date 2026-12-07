using System;
using System.Collections.Generic;

namespace HamAbilityWindow {
    // One ability the player knows, with what the window shows about it.
    internal sealed class Entry {
        internal Element Element;
        internal Act Act;
        internal Origin Origin;
        internal Act.Cost Cost;
        internal string Name;
        internal int Order;

        internal SourceElement.Row Row => Element.source;
        internal string Alias => Element.source.alias;
        internal bool IsSpell => Element is Spell;
        internal int Stock => Element.vPotential;

        // Mana can be overdrawn at the cost of HP, so a short ability stays usable; the window only warns.
        internal bool Short {
            get {
                var pc = EClass.pc;
                if (Cost.cost <= 0) return false;
                if (Cost.type == Act.CostType.MP) return pc.mana.value < Cost.cost;
                if (Cost.type == Act.CostType.SP) return pc.stamina.value < Cost.cost;
                return false;
            }
        }
    }

    internal static class Abilities {
        // The categories of the game's ability widget, in its tab order (LayerAbility.idGroup).
        internal static readonly string[] Groups = { "attack", "defense", "util", "ability" };
        internal static readonly string[] Tabs = { "all", "attack", "defense", "util", "ability", "favAbility" };
        internal const string ModTab = "mod";

        // The same abilities as the game's widget lists, in the order the player chose for it.
        internal static List<Entry> Collect() {
            var list = new List<Entry>();
            var pc = EClass.pc;
            var player = EClass.player;
            bool hideDepleted = player.layerAbilityConfig != null && player.layerAbilityConfig.hideDepletedSpell;
            foreach (Element element in pc.elements.dict.Values) {
                if (element?.source == null || element.Value == 0 || !(element is Act)) continue;
                // A mod's ability is listed even when its category is not one of the widget's tabs.
                if (Array.IndexOf(Groups, element.source.categorySub) < 0 && !player.favAbility.Contains(element.id) && Origins.Of(element.source).Vanilla) continue;
                if (hideDepleted && !((!element.PotentialAsStock || element.vPotential > 0 || pc.ability.Has(element.id)) && (element.vPotential >= 0 || element.HasTag("dontForget")))) continue;
                if (element.id == 6020 && !pc.HasElement(1216)) continue;
                Act act;
                try { act = ACT.Create(element.source); } catch (Exception) { act = null; }
                if (act == null) continue;
                var entry = new Entry { Element = element, Act = act, Name = element.Name, Origin = Origins.Of(element.source) };
                try { entry.Cost = element.GetCost(pc); } catch (Exception) { }
                list.Add(entry);
            }
            var mode = player.pref.sortAbility;
            list.Sort((a, b) => {
                int byGame = Sort(a.Element, mode).CompareTo(Sort(b.Element, mode));
                return byGame != 0 ? byGame : a.Element.id.CompareTo(b.Element.id);
            });
            for (int i = 0; i < list.Count; i++) list[i].Order = i;
            return list;
        }

        static int Sort(Element element, UIList.SortMode mode) {
            try { return element.GetSortVal(mode); } catch (Exception) { return element.id; }
        }

        internal static bool InTab(Entry entry, string tab) {
            switch (tab) {
                case "all": return Array.IndexOf(Groups, entry.Row.categorySub) >= 0 || !entry.Origin.Vanilla;
                case "favAbility": return EClass.player.favAbility.Contains(entry.Element.id);
                case ModTab: return !entry.Origin.Vanilla;
                default: return entry.Row.categorySub == tab;
            }
        }

        internal static string TabName(string tab) {
            if (tab == ModTab) return Tr.T("모드");
            string key = "cat_" + tab;
            return Lang.Has(key) ? key.lang() : tab;
        }
    }
}
