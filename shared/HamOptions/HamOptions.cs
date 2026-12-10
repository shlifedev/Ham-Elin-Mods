using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace HamShared {
    // The settings window every Ham mod shares: the mods on the left as a tree, the options of the
    // selected page in the middle. A mod describes its pages here, and one window shows them all.
    //
    // The mods share this source and no DLL, so each DLL holds its own copy of these classes and
    // the copies cannot hand each other their own types. They meet in one table kept in the
    // AppDomain under the key "ham.options", made of types of the runtime only: dictionaries,
    // lists, strings, numbers and delegates. That table is the contract between the mods. A mod
    // released with it keeps working beside newer and older mods, so the rules are:
    //   - never rename or remove a key, and never change the type behind a key;
    //   - a new feature is a new key or a new "kind"; a window that does not know a key ignores it,
    //     and a row of a kind it does not know is left out;
    //   - the copy with the highest Version draws the window ("open", "close", "automate"), so a
    //     newer mod brings its window to the older ones.
    //
    // The table:
    //   "mods"     List<Dictionary<string, object>>   one entry per mod
    //   "version"  int                                 Version of the copy that draws
    //   "open"     Action<string>                      opens the window at "modId" or "modId/pageId"
    //   "close"    Action                              closes it
    //   "automate" Func<string, string>                test entry of the copy that draws
    // A mod:  "id" string, "title" Func<string>, "order" int, "pages" List<Dictionary<string, object>>
    // A page: "id" string, "title" Func<string>, "items" List<Dictionary<string, object>>
    // An item: "kind" string and, by kind,
    //   "header"  "label" Func<string>                                  starts a framed group
    //   "note"    "label" Func<string>                                  a line of text
    //   "toggle"  "label", "get" Func<bool>, "set" Action<bool>
    //   "slider"  "label", "get" Func<int>, "set" Action<int>, "min" int, "max" int
    //   "choice"  "label", "options" Func<string[]>, "get" Func<int>, "set" Action<int>
    //   "key"     "label", "value" Func<string>, "click" Action       a hotkey; click asks for the key
    //   "button"  "value" Func<string>, "click" Action, and "label" for a text in front of it
    //   "list"    "items" Func<List<Dictionary<string, object>>>       rows worked out when the page is drawn
    // Any item may have "hint" Func<string> (a line under it), "enabled" Func<bool>, "reset" Action
    // (back to the default; the page then offers the reset button) and "rebuild" bool (the page is
    // drawn again after a click).
    internal static class HamOptions {
        // 1: the window in the look of the game's settings window. 2: the look of the guide window.
        internal const int Version = 2;
        const string TableKey = "ham.options";
        // The name of the entry in the Ham submenu, so the copies of this class add it once.
        const string DoorName = "HamOptionsDoor";

        static Dictionary<string, object> Table {
            get {
                var table = AppDomain.CurrentDomain.GetData(TableKey) as Dictionary<string, object>;
                if (table == null) {
                    table = new Dictionary<string, object> { { "mods", new List<Dictionary<string, object>>() } };
                    AppDomain.CurrentDomain.SetData(TableKey, table);
                }
                return table;
            }
        }

        internal static List<Dictionary<string, object>> Mods {
            get {
                var table = Table;
                var mods = Read<List<Dictionary<string, object>>>(table, "mods");
                if (mods == null) table["mods"] = mods = new List<Dictionary<string, object>>();
                return mods;
            }
        }

        // The value behind a key when it has the expected type.
        internal static T Read<T>(Dictionary<string, object> from, string key) where T : class {
            return from != null && from.TryGetValue(key, out var value) ? value as T : null;
        }

        internal static int Number(Dictionary<string, object> from, string key, int fallback) {
            return from != null && from.TryGetValue(key, out var value) && value is int ? (int)value : fallback;
        }

        internal static string Text(Dictionary<string, object> from, string key) {
            var text = Read<Func<string>>(from, key);
            if (text == null) return "";
            // The game's interface font has no middle dot (U+00B7) and leaves a gap for it, so it is drawn as a slash.
            // The window's own font has the dot, but the key dialog and the game's dialogs show the same names in
            // the game's font, and a name reads the same in both places.
            try { return (text() ?? "").Replace('·', '/'); }
            catch (Exception e) { HamLog.Warn("Option text failed: " + e.Message); return ""; }
        }

        // A mod's entry in the tree. Calling it again with the same id replaces the entry.
        // order sorts the mods in the tree; mods with the same order sort by title.
        internal static HamOptionsMod Mod(string id, Func<string> title, int order = 100) {
            var data = new Dictionary<string, object> {
                { "id", id }, { "title", title }, { "order", order }, { "pages", new List<Dictionary<string, object>>() }
            };
            var mods = Mods;
            mods.RemoveAll(mod => Read<string>(mod, "id") == id);
            mods.Add(data);
            Claim();
            return new HamOptionsMod(data);
        }

        // The copy with the highest version draws the window for every mod.
        static void Claim() {
            var table = Table;
            if (Number(table, "version", 0) >= Version && table.ContainsKey("open")) return;
            table["version"] = Version;
            table["open"] = (Action<string>)HamOptionsWindow.Show;
            table["close"] = (Action)HamOptionsWindow.Hide;
            table["automate"] = (Func<string, string>)HamOptionsWindow.Automate;
        }

        // Opens the window, at a mod ("ham.auto") or a page of it ("ham.auto/explore") when given.
        internal static void Open(string path = null) {
            var open = Read<Action<string>>(Table, "open");
            if (open != null) HamLog.Guard("open options", () => open(path));
        }

        internal static void Close() {
            var close = Read<Action>(Table, "close");
            if (close != null) HamLog.Guard("close options", close);
        }

        // The test entry of the copy that draws the window, for the QA harness.
        internal static string Automate(string step) {
            var automate = Read<Func<string, string>>(Table, "automate");
            return automate == null ? "ERROR no options window" : automate(step);
        }

        // The entry that opens the window, first in the Ham submenu of the game's Esc menu. Every
        // mod calls this from its patch of the system menu; the first one adds the entry. The
        // label is the game's own "... settings" text, so it follows the game's language.
        internal static void Door(UIContextMenu systemMenu) {
            var ham = HamMenu.In(systemMenu);
            foreach (var item in ham.GetComponentsInChildren<UIContextMenuItem>(true))
                if (item.name == DoorName) return;
            var button = ham.AddButton(Caption(), () => {
                HamMenu.CloseAll(ham);
                // The window opens on the next frame: it refuses to open while a menu is still up.
                EClass.core.actionsNextFrame.Add(() => Open());
            }, false);
            // The menu is not active yet while the game creates it, and GetComponentInParent
            // skips objects that are not active, so the entry is found by walking up.
            UIContextMenuItem entry = null;
            for (var at = button.transform; at && !entry; at = at.parent) entry = at.GetComponent<UIContextMenuItem>();
            if (!entry) return;
            entry.name = DoorName;
            // First among the entries, not first among the children: a menu keeps children of its
            // own in front of the entries, such as its background, and children are drawn and hit
            // in their order. An entry moved before the background lies under it, where it still
            // shows through but no pointer reaches it.
            var list = entry.transform.parent;
            for (int i = 0; i < list.childCount; i++) {
                var child = list.GetChild(i);
                if (child == entry.transform || !child.GetComponent<UIContextMenuItem>()) continue;
                entry.transform.SetSiblingIndex(i);
                break;
            }
        }

        // "Ham settings" in the words of the game's own settings window.
        internal static string Caption() { return "_configOf".lang(HamMenu.Label); }
    }

    // A mod in the tree. Its pages are the rows under it.
    internal sealed class HamOptionsMod {
        readonly Dictionary<string, object> data;

        internal HamOptionsMod(Dictionary<string, object> data) { this.data = data; }

        internal HamOptionsPage Page(string id, Func<string> title) {
            var page = new Dictionary<string, object> {
                { "id", id }, { "title", title }, { "items", new List<Dictionary<string, object>>() }
            };
            HamOptions.Read<List<Dictionary<string, object>>>(data, "pages").Add(page);
            return new HamOptionsPage(page);
        }
    }

    // A page of options. Every method adds one row and returns the page.
    internal sealed class HamOptionsPage {
        readonly List<Dictionary<string, object>> items;
        Dictionary<string, object> last;

        internal HamOptionsPage(Dictionary<string, object> page) {
            items = HamOptions.Read<List<Dictionary<string, object>>>(page, "items");
        }

        HamOptionsPage Add(Dictionary<string, object> item) {
            items.Add(last = item);
            return this;
        }

        // A framed group with this title. The rows that follow stand in it.
        internal HamOptionsPage Header(Func<string> label) {
            return Add(new Dictionary<string, object> { { "kind", "header" }, { "label", label } });
        }

        internal HamOptionsPage Note(Func<string> label) {
            return Add(new Dictionary<string, object> { { "kind", "note" }, { "label", label } });
        }

        internal HamOptionsPage Toggle(Func<string> label, ConfigEntry<bool> entry) {
            return Add(new Dictionary<string, object> {
                { "kind", "toggle" }, { "label", label },
                { "get", (Func<bool>)(() => entry.Value) }, { "set", (Action<bool>)(on => entry.Value = on) },
                { "reset", (Action)(() => entry.Value = (bool)entry.DefaultValue) }
            });
        }

        internal HamOptionsPage Slider(Func<string> label, ConfigEntry<int> entry, int min, int max) {
            return Add(new Dictionary<string, object> {
                { "kind", "slider" }, { "label", label }, { "min", min }, { "max", max },
                { "get", (Func<int>)(() => entry.Value) }, { "set", (Action<int>)(value => entry.Value = value) },
                { "reset", (Action)(() => entry.Value = (int)entry.DefaultValue) }
            });
        }

        // One of a few named values, shown as a list to pick from.
        internal HamOptionsPage Choice(Func<string> label, Func<string[]> options, Func<int> get, Action<int> set, Action reset = null) {
            var item = new Dictionary<string, object> {
                { "kind", "choice" }, { "label", label }, { "options", options }, { "get", get }, { "set", set }
            };
            if (reset != null) item["reset"] = reset;
            return Add(item);
        }

        // A hotkey: value is the name of the key now, and click asks for another.
        internal HamOptionsPage Key(Func<string> label, Func<string> value, Action click, Action reset = null) {
            var item = new Dictionary<string, object> {
                { "kind", "key" }, { "label", label }, { "value", value }, { "click", click }
            };
            if (reset != null) item["reset"] = reset;
            return Add(item);
        }

        // A button with this text, and a label in front of it when given.
        internal HamOptionsPage Button(Func<string> value, Action click, Func<string> label = null, bool rebuild = false) {
            var item = new Dictionary<string, object> { { "kind", "button" }, { "value", value }, { "click", click } };
            if (label != null) item["label"] = label;
            if (rebuild) item["rebuild"] = true;
            return Add(item);
        }

        // Rows that are worked out each time the page is drawn, such as a list the player edits.
        internal HamOptionsPage List(Func<List<Dictionary<string, object>>> rows) {
            return Add(new Dictionary<string, object> { { "kind", "list" }, { "items", rows } });
        }

        // A line of smaller text under the row added last.
        internal HamOptionsPage Hint(Func<string> hint) {
            if (last != null) last["hint"] = hint;
            return this;
        }

        // The row added last is dimmed and takes no click while this is false.
        internal HamOptionsPage When(Func<bool> enabled) {
            if (last != null) last["enabled"] = enabled;
            return this;
        }

        // A row for a List: a label with a button behind it. The page is drawn again after the click.
        internal static Dictionary<string, object> Row(string label, string button, Action click) {
            return new Dictionary<string, object> {
                { "kind", "button" }, { "label", (Func<string>)(() => label) }, { "value", (Func<string>)(() => button) },
                { "click", click }, { "rebuild", true }
            };
        }

        internal static Dictionary<string, object> Line(string text) {
            return new Dictionary<string, object> { { "kind", "note" }, { "label", (Func<string>)(() => text) } };
        }
    }
}
