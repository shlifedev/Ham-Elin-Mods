using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamAbilityWindow {
    // Test entry for the QA harness (scripts/qa: `call|HamAbilityWindow.Automation|Run|<step>`).
    // It drives the same code paths as the player's keys and clicks and never runs on its own.
    public static class Automation {
        static string DataDir => Path.Combine(CorePath.RootData, "HamImproveAbilityWindow");

        public static string Run(string step) {
            var p = (step ?? "").Split('|');
            string arg = p.Length > 1 ? p[1] : "";
            var window = AbilityWindow.Instance;
            switch (p[0]) {
                // guide|step: the test entry of the guide window (HamGuideWindow.Automate) with this mod's guide:
                // open[|page], close, state, books, book|id[|page], menu[|off], seen[|clear], doors, lang[|code], clips and more.
                case "guide": return HamShared.HamGuideWindow.Automate(Guide.Book, p.Length < 2 ? "state" : step.Substring(step.IndexOf('|') + 1));
                case "prefabs": {
                    Ui.Load();
                    string report = Ui.Report();
                    return (report.Contains("False") ? "ERROR missing game parts: " : "") + report;
                }
                case "open":
                    if (window) return "already open";
                    if (!AbilityWindow.CanOpen()) return "ERROR the window cannot open now (layers=" + EClass.ui.layers.Count + ")";
                    AbilityWindow.Open();
                    return AbilityWindow.Instance ? "opened" : "ERROR not opened";
                case "close":
                    if (!window) return "already closed";
                    window.Close();
                    return "closed";
                case "toggle":
                    // The toggle key's handler. The isolated player gets posted keys only while it has focus.
                    AbilityWindow.Toggle();
                    return "open=" + (bool)AbilityWindow.Instance;
                case "expect-open":
                    return (window ? "" : "ERROR ") + "open=" + (bool)window;
                case "expect-closed":
                    return (window ? "ERROR " : "") + "open=" + (bool)window;
                case "origins": {
                    var lines = Abilities.Collect().Where(e => !e.Origin.Vanilla).Select(e => e.Alias + "=" + e.Origin.Title + " [" + e.Origin.Mark + "]");
                    return "game rows=" + Origins.VanillaCount + " mod abilities: " + string.Join(", ", lines);
                }
                case "layers": {
                    // The game windows that are open, the held hot item and the game's ability-use lock.
                    var names = EClass.ui.layers.Select(l => l ? l.GetType().Name : "null");
                    var held = EClass.player.currentHotItem;
                    return "layers=[" + string.Join(",", names) + "] held=" + (held == null ? "-" : held.GetType().Name + ":" + held.Name)
                        + " lockUse=" + ButtonAbility.lockUse + " noGoal=" + EClass.pc.HasNoGoal;
                }
                case "expect-layer": {
                    bool found = EClass.ui.layers.Any(l => l && l.GetType().Name == arg);
                    return (found ? "" : "ERROR no " + arg + " in ") + "layers=[" + string.Join(",", EClass.ui.layers.Select(l => l ? l.GetType().Name : "null")) + "]";
                }
                case "belt": {
                    // What each slot of the bar in view holds: an ability alias, a thing id or nothing.
                    var text = new StringBuilder("slots=" + Belt.Slots + ":");
                    int first = (WidgetCurrentTool.Instance ? WidgetCurrentTool.Instance.page : EClass.player.hotbarPage) * WidgetCurrentTool.SlotsPerPage;
                    for (int i = 0; i < Belt.Slots; i++) {
                        var thing = EClass.pc.things.Find(t => t.invY == 1 && t.invX == first + i);
                        text.Append(' ').Append((i + 1) % 10).Append('=').Append(thing == null ? "-" : thing.trait is TraitAbility ? "ability:" + thing.c_idAbility : thing.id);
                    }
                    return text.ToString();
                }
                case "picked": {
                    // Nothing may stay picked up once a drag is over: no ability at the pointer, no register layer.
                    bool held = LayerAbility.hotElement, bars = EClass.ui.GetLayer<LayerRegisterHotbar>(), icon = EClass.ui.hud.imageDrag.gameObject.activeSelf;
                    return (held || bars || icon || WidgetHotbar.registering ? "ERROR " : "") + "picked=" + held + " registerLayer=" + bars + " dragIcon=" + icon + " registering=" + WidgetHotbar.registering;
                }
                case "expect-belt": {
                    // expect-belt|<key>|<alias>: the slot of that number key holds the ability; "-" for an empty slot.
                    if (!int.TryParse(arg, out int key) || key < 0 || key > 9) return "ERROR slot key 0-9";
                    var button = Belt.Button(key == 0 ? 9 : key - 1);
                    if (!button) return "ERROR the bar has no slot " + arg;
                    var thing = button.card as Thing;
                    string have = thing == null ? "-" : thing.trait is TraitAbility ? thing.c_idAbility : thing.id;
                    string want = p.Length > 2 ? p[2] : "-";
                    return (have == want ? "" : "ERROR ") + "slot " + arg + "=" + have;
                }
                case "bars": {
                    // The game's widgets, and for each hot bar whether the player can put things on it.
                    var text = new StringBuilder("widgets:");
                    foreach (var widget in EClass.ui.widgets.list) {
                        text.Append(' ').Append(widget.name);
                        if (widget is WidgetHotbar bar) text.Append("(bar ").Append(bar.idHotbar).Append(bar.CanRegisterItem && !bar.hotbar.IsLocked ? " user" : "").Append(bar.Visible ? "" : " hidden").Append(' ').Append(bar.buttons.Count).Append(" slots)");
                    }
                    return text.ToString();
                }
                case "bar-on": {
                    // bar-on|<widget id>: shows one of the game's widgets, such as a hot bar the save copy has off.
                    EClass.ui.widgets.Activate(arg);
                    return "activated " + arg;
                }
                case "expect-bar": {
                    // expect-bar|alias: a hot bar the player can fill holds the ability.
                    var row = EClass.sources.elements.alias.TryGetValue(arg, out var found) ? found : null;
                    if (row == null) return "ERROR no element " + arg;
                    foreach (var widget in EClass.ui.widgets.list)
                        if (widget is WidgetHotbar bar && bar.CanRegisterItem)
                            foreach (var button in bar.buttons)
                                if (button.item is HotItemAct act && act.id == row.id) return arg + " is on " + bar.name + " slot " + button.index;
                    return "ERROR " + arg + " is on no hot bar";
                }
                case "grant": {
                    // grant|<n>: teaches the character up to n spells and n abilities it lacks, the way a
                    // spellbook does, so screenshots show a full window. For save copies only.
                    int want = int.TryParse(arg, out int n) ? n : 8, spells = 0, others = 0;
                    foreach (var row in EClass.sources.elements.rows) {
                        bool spell = row.group == "SPELL";
                        if ((!spell && row.group != "ABILITY") || row.aliasRef == "mold" || Array.IndexOf(Abilities.Groups, row.categorySub) < 0) continue;
                        if (EClass.pc.elements.Has(row.id) || (spell ? spells : others) >= want) continue;
                        try { EClass.pc.GainAbility(row.id, 100); } catch (Exception) { continue; }
                        if (spell) spells++; else others++;
                    }
                    if (window) window.Reload();
                    return "granted spells=" + spells + " abilities=" + others + " known=" + Abilities.Collect().Count;
                }
                case "expect-origin": {
                    // expect-origin|alias|title: works for any element row, known by the player or not.
                    var row = EClass.sources.elements.alias.TryGetValue(arg, out var found) ? found : null;
                    if (row == null) return "ERROR no element " + arg;
                    var origin = Origins.Of(row);
                    string want = p.Length > 2 ? p[2] : "Elin";
                    return (origin.Title == want ? "" : "ERROR ") + arg + " comes from " + origin.Title + (origin.Vanilla ? " (game)" : " (mod)");
                }
            }
            if (!window) return "ERROR the window is not open";
            switch (p[0]) {
                case "state": return State(window);
                case "expect": {
                    string state = State(window);
                    return (state.Contains(arg) ? "" : "ERROR expected " + arg + " in ") + state;
                }
                case "tab": window.SetTab(arg); return State(window);
                case "next-tab": window.CycleTab(1); return State(window);
                case "view": window.SetView(arg == "list"); return State(window);
                case "sort": window.SetSort(arg); return State(window);
                case "search": {
                    var field = window.SearchField;
                    if (field) field.text = arg; else window.SetQuery(arg);
                    return State(window);
                }
                case "search-focus": {
                    // What a click on the search box does. The box takes the keys at the end of the
                    // frame, so wait a few frames before search|text and search-key.
                    var field = window.SearchField;
                    var system = EventSystem.current;
                    if (!field || !system) return "ERROR no search box";
                    system.SetSelectedGameObject(field.gameObject);
                    return State(window);
                }
                case "search-key": {
                    // search-key|Return or search-key|Escape: ends the typing the way Unity's input field
                    // does on that key. Fails when the box keeps the keyboard, which would leave the
                    // window's keys dead.
                    var field = window.SearchField;
                    if (!field || !field.isFocused) return "ERROR the search box is not taking keys; use search-focus and wait";
                    if (!Enum.TryParse(arg, out KeyCode key)) return "ERROR unknown key " + arg;
                    field.ProcessEvent(new UnityEngine.Event { type = UnityEngine.EventType.KeyDown, keyCode = key });
                    field.DeactivateInputField();
                    string state = State(window);
                    return (state.Contains("search=off") ? "" : "ERROR the search box kept the keyboard: ") + state;
                }
                case "walk": {
                    // Presses Down from the first ability until the selection stops, and fails unless
                    // it stopped once on every row of abilities.
                    if (window.Shown.Count == 0) return "ERROR nothing listed";
                    window.Select(window.Shown[0].Alias);
                    int stops = 1;
                    for (string at = window.Selected; ; at = window.Selected) {
                        window.Press(KeyCode.DownArrow);
                        if (window.Selected == at) break;
                        stops++;
                    }
                    return (stops == window.RowCount ? "" : "ERROR ") + "rows=" + window.RowCount + " stops=" + stops + " | " + State(window);
                }
                case "select": {
                    if (window.Shown.All(e => e.Alias != arg)) return "ERROR " + arg + " is not listed: " + string.Join(",", window.Shown.Select(e => e.Alias));
                    window.Select(arg);
                    window.RevealSelected();
                    return State(window);
                }
                case "select-first":
                    if (window.Shown.Count == 0) return "ERROR nothing listed";
                    window.Select(window.Shown[0].Alias);
                    return State(window);
                case "slot": {
                    // slot|<key>: the number key 1-9 or 0, as the player presses it.
                    if (!int.TryParse(arg, out int key) || key < 0 || key > 9) return "ERROR slot key 0-9";
                    var result = window.PutOnBelt(key == 0 ? 9 : key - 1);
                    return result + " | " + window.StatusText;
                }
                case "expect-slot": {
                    // expect-slot|alias|key, or key "none" when the ability should not be on the bar.
                    int slot = Belt.SlotOf(arg);
                    string have = slot < 0 ? "none" : ((slot + 1) % 10).ToString();
                    string want = p.Length > 2 ? p[2] : "none";
                    return (have == want ? "" : "ERROR ") + arg + " slot=" + have;
                }
                case "press": {
                    // press|<KeyCode>: a key of the window, such as Alpha8, Return, F, PageDown or DownArrow.
                    if (!Enum.TryParse(arg, out KeyCode key)) return "ERROR unknown key " + arg;
                    window.Press(key);
                    return AbilityWindow.Instance ? State(window) : "open=False";
                }
                case "back": {
                    // What Esc and right-click do: leave the search box first, otherwise close.
                    bool handled = window.OnBack();
                    return "handled=" + handled + " open=" + (bool)AbilityWindow.Instance;
                }
                case "icon": {
                    // icon|<size>: what the icon size slider does.
                    if (!int.TryParse(arg, out int size)) return "ERROR icon size " + AbilityWindow.IconMin + "-" + AbilityWindow.IconMax;
                    window.SetIconSize(size);
                    return "icon=" + window.IconSize + " | " + State(window);
                }
                case "time": {
                    // How long a full redraw of the list takes, for windows with very many abilities.
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    window.Redraw(false);
                    return "redraw " + watch.ElapsedMilliseconds + " ms for " + window.Shown.Count + " abilities, view=" + (window.RowsView ? "list" : "grid");
                }
                case "right": {
                    // right|alias: a right-click on that ability's card. right| alone: a right-click on the
                    // paper, which closes the window when the game's "right-click closes windows" option is on.
                    window.RightClick(arg.Length > 0 ? arg : null);
                    return "open=" + (bool)AbilityWindow.Instance + " closeOnRightClick=" + Layer.closeOnRightClick;
                }
                case "drag": {
                    // drag|alias: picks the ability up as a drag from its card does. End it with drop.
                    if (window.Find(arg) == null) return "ERROR " + arg + " is not known";
                    window.BeginDrag(arg, null, true);
                    return "drag=" + (window.DragAlias ?? "-") + " picked=" + (LayerAbility.hotElement ? LayerAbility.hotElement.source.alias : "-")
                        + " bars=" + (bool)EClass.ui.GetLayer<LayerRegisterHotbar>();
                }
                case "drop": {
                    // drop|<key>: releases the dragged ability on that slot (1-9, 0) of the bottom bar.
                    // drop| alone releases it on nothing, which gives the drag up.
                    if (!window.Dragging) return "ERROR nothing is being dragged";
                    Component slot = null;
                    if (arg == "bar") {
                        // The first free slot of a hot bar the player can fill.
                        foreach (var widget in EClass.ui.widgets.list)
                            if (!slot && widget is WidgetHotbar bar && bar.CanRegisterItem && !bar.hotbar.IsLocked)
                                slot = bar.buttons.Find(b => b.item == null);
                        if (!slot) return "ERROR no hot bar with a free slot";
                    } else if (arg.Length > 0) {
                        if (!int.TryParse(arg, out int key) || key < 0 || key > 9) return "ERROR slot key 0-9";
                        slot = Belt.Button(key == 0 ? 9 : key - 1);
                        if (!slot) return "ERROR the bar has no slot " + arg;
                    }
                    bool placed = window.DropOn(slot);
                    return "placed=" + placed + " drag=" + (window.DragAlias ?? "-") + " picked=" + (LayerAbility.hotElement ? "yes" : "-") + " | " + window.StatusText;
                }
                case "fav": window.ToggleFavorite(); return window.StatusText + " | favorites=" + string.Join(",", EClass.player.favAbility);
                case "use": {
                    string alias = arg.Length > 0 ? arg : window.Selected;
                    window.Use(alias);
                    return "use " + alias + " | open=" + (bool)AbilityWindow.Instance + " | " + (AbilityWindow.Instance ? window.StatusText : "");
                }
                case "dump": {
                    Directory.CreateDirectory(DataDir);
                    string path = Path.Combine(DataDir, (arg.Length > 0 ? arg : "window") + ".txt");
                    var text = new StringBuilder();
                    Dump(window.transform, 0, text, p.Length > 2 ? int.Parse(p[2]) : 99);
                    File.WriteAllText(path, text.ToString());
                    return "dumped to " + path;
                }
                default: return "ERROR unknown step " + p[0];
            }
        }

        static string State(AbilityWindow window) {
            var entry = window.Find(window.Selected);
            // The search box: typing (it takes the keys), held (it does not, but is still the selected
            // object of the event system, which keeps the game from reading keys) or off.
            var field = window.SearchField;
            var system = EventSystem.current;
            string box = !field ? "-" : field.isFocused ? "typing" : system && system.currentSelectedGameObject == field.gameObject ? "held" : "off";
            return "tab=" + window.Tab + " view=" + (window.RowsView ? "list" : "grid") + " icon=" + window.IconSize + " drag=" + (window.DragAlias ?? "-") + " shown=" + window.Shown.Count + "/" + window.Entries.Count
                + " selected=" + (window.Selected ?? "-") + (entry != null ? " (" + entry.Name + ", " + (entry.Origin.Vanilla ? "Elin" : entry.Origin.Title) + ")" : "")
                + " search=" + box + " query=[" + window.Query + "]"
                + " tabs=" + string.Join(",", window.TabIds()) + " status=" + window.StatusText;
        }

        static void Dump(Transform t, int depth, StringBuilder text, int maxDepth) {
            text.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(off) ").Append(t.name);
            if (t is RectTransform r)
                text.Append("  pos=").Append(r.anchoredPosition).Append(" size=").Append(r.rect.size).Append(" anchor=").Append(r.anchorMin).Append(r.anchorMax).Append(" pivot=").Append(r.pivot);
            foreach (var c in t.GetComponents<Component>()) {
                if (!c || c is Transform || c is CanvasRenderer) continue;
                text.Append("  [").Append(c.GetType().Name);
                if (c is Text label) text.Append(" \"").Append((label.text ?? "").Replace("\n", "\\n")).Append("\" size=").Append(label.fontSize).Append(" color=").Append(ColorUtility.ToHtmlStringRGBA(label.color));
                else if (c is Image image) text.Append(" sprite=").Append(image.sprite ? image.sprite.name : "-").Append(" color=").Append(ColorUtility.ToHtmlStringRGBA(image.color)).Append(" type=").Append(image.type);
                text.Append(']');
            }
            text.Append('\n');
            if (depth >= maxDepth) return;
            for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), depth + 1, text, maxDepth);
        }
    }
}
