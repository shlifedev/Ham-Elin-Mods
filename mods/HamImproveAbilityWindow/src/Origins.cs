using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace HamImproveAbilityWindow {
    // Where an ability comes from: the game itself or a mod.
    internal sealed class Origin {
        internal readonly string Key, Title, Mark;
        internal readonly bool Vanilla;
        internal readonly Color Color;

        internal Origin(string key, string title, bool vanilla) {
            Key = key; Title = title; Vanilla = vanilla;
            Mark = vanilla ? "" : Initials(title);
            Color = vanilla ? Color.clear : Palette[Hash(key) % Palette.Length];
        }

        // A few distinct, darkish colors that read on parchment and behind white letters.
        static readonly Color[] Palette = {
            new Color(.62f, .27f, .18f), new Color(.20f, .42f, .58f), new Color(.30f, .48f, .24f),
            new Color(.52f, .30f, .58f), new Color(.66f, .48f, .12f), new Color(.18f, .48f, .46f),
            new Color(.58f, .24f, .38f), new Color(.36f, .36f, .58f)
        };

        // Stable across runs, unlike string.GetHashCode on some runtimes.
        static int Hash(string text) {
            unchecked {
                uint h = 2166136261;
                foreach (char c in text ?? "") { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }

        // "Ham Smart Crafting" -> "SC", "AutoAct" -> "AA", "Search" -> "SE".
        static string Initials(string title) {
            var words = (title ?? "?").Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "?";
            int start = words.Length >= 3 ? 1 : 0;
            if (words.Length - start >= 2) return (Char.ToUpperInvariant(words[start][0]).ToString() + Char.ToUpperInvariant(words[start + 1][0])).ToString();
            string word = words[start];
            for (int i = 1; i < word.Length; i++)
                if (Char.IsUpper(word[i])) return Char.ToUpperInvariant(word[0]).ToString() + word[i];
            return word.Length >= 2 ? Char.ToUpperInvariant(word[0]) + word.Substring(1, 1).ToUpperInvariant() : word.ToUpperInvariant();
        }
    }

    // Names the mod behind an element row. A row the game had before any mod loaded is the game's own.
    // A newer row belongs to the mod whose sheet imported it (EMod.sourceRows) or whose DLL holds its
    // act class. A mod that only rewrites the values of one of the game's rows leaves it a game
    // ability; one that gives it an act class of its own makes it that mod's.
    internal static class Origins {
        static HashSet<int> vanilla;
        static readonly Dictionary<int, Origin> cache = new Dictionary<int, Origin>();
        static readonly Dictionary<string, Origin> byKey = new Dictionary<string, Origin>(StringComparer.Ordinal);
        static Origin game;

        internal static Origin Game => game ?? (game = new Origin("", "Elin", true));
        internal static int VanillaCount => vanilla?.Count ?? -1;

        internal static void Snapshot() {
            if (vanilla != null) return;
            var rows = EClass.core ? EClass.core.sources?.elements?.rows : null;
            if (rows == null || rows.Count == 0) return;
            var ids = new HashSet<int>();
            foreach (var row in rows) if (row != null) ids.Add(row.id);
            vanilla = ids;
            Plugin.Note("Game elements recorded: " + ids.Count);
        }

        // The source tables were rebuilt; owners are worked out again on demand.
        internal static void Forget() => cache.Clear();

        internal static Origin Of(SourceElement.Row row) {
            if (row == null) return Game;
            if (cache.TryGetValue(row.id, out var known)) return known;
            Origin origin;
            try { origin = Find(row); }
            catch (Exception e) { Plugin.Warn("Origin of " + row.alias + ": " + e.Message); origin = Game; }
            return cache[row.id] = origin;
        }

        static Origin Find(SourceElement.Row row) {
            // The class is asked first on purpose. The record of the game's rows is taken when this
            // plugin starts, and a mod that started earlier and adds its ability in code (as Ham
            // Smart Crafting does) is in the table by then; its class still gives it away. The price:
            // a game ability that a mod runs with a class of its own is named as that mod's.
            var dll = ActAssembly(row);
            if (dll == null && vanilla != null && vanilla.Contains(row.id)) return Game;
            EMod bySheet = null, byDll = null;
            var manager = ModManager.Instance;
            if (manager != null)
                foreach (var package in manager.packages) {
                    if (!(package is EMod mod) || !mod.activated || mod.builtin) continue;
                    if (dll != null && byDll == null && Holds(mod, dll)) byDll = mod;
                    if (bySheet == null && mod.sourceRows.Contains(row)) bySheet = mod;
                }
            var owner = byDll ?? bySheet;
            if (owner != null) return ForMod(owner);
            if (dll != null) return ForKey("dll:" + dll.GetName().Name, dll.GetName().Name);
            // Without a record of the game's rows, an unclaimed row is taken for the game's own.
            if (vanilla == null) return Game;
            return ForKey("?", Tr.T("알 수 없는 모드"));
        }

        static Origin ForMod(EMod mod) {
            string title = string.IsNullOrWhiteSpace(mod.title) ? mod.id : mod.title.Trim();
            return ForKey("mod:" + (mod.id ?? title), title);
        }

        static Origin ForKey(string key, string title) {
            if (!byKey.TryGetValue(key, out var origin)) byKey[key] = origin = new Origin(key, title, false);
            return origin;
        }

        // The assembly of the row's act class, or null for the game's own classes.
        static Assembly ActAssembly(SourceElement.Row row) {
            try {
                var act = ACT.Create(row);
                if (act == null) return null;
                var assembly = act.GetType().Assembly;
                return assembly == typeof(Act).Assembly ? null : assembly;
            } catch (Exception) { return null; }
        }

        static bool Holds(EMod mod, Assembly assembly) {
            try {
                string location = assembly.Location, folder = mod.dirInfo?.FullName;
                if (string.IsNullOrEmpty(location) || string.IsNullOrEmpty(folder)) return false;
                string full = Path.GetFullPath(location), root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            } catch (Exception) { return false; }
        }
    }
}
