using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamShared {
    // The settings window of the Ham mods, a game layer in the middle of the screen with the look of
    // the guide window (shared/HamMarkdown): a white page like a web site, a gray sidebar and thin
    // borders. The user asked for the guide's look on 2026-12-10, so a player who opens the guide
    // and then the settings sees one product. On the left the mods stand as a tree with their
    // pages under them; in the middle are the options of the selected page, in framed groups, and
    // under the page the button that puts it back to its defaults. A change applies at once, as in
    // the game's settings. Because it is a real layer, the game pauses, the map ignores clicks, and
    // Esc or a right-click closes it the way they close the game's windows. What it shows comes
    // from the table in HamOptions; the copy of this class with the highest version draws for
    // every mod.
    internal sealed class HamOptionsWindow : ELayer {
        internal static HamOptionsWindow Instance;
        // The page shown last ("modId/pageId") and the mods folded in the tree, kept while the game runs.
        static string lastPath;
        static readonly HashSet<string> folded = new HashSet<string>();

        // The frame has the measures of the guide window: its sidebar, its top bar and its margins.
        const float MaxWidth = 1040, MaxHeight = 800, SideWidth = 256, TopHeight = 56, FootHeight = 64;
        // Every row of a group is at least this high, whatever it holds, and its text starts this far in.
        const int RowHeight = 40, RowInset = 16;

        // What a row can do, for the refresh of each frame and for the test entry.
        sealed class Row {
            internal string Kind;
            internal Func<string> Label, Value;
            internal Action Press, Refresh;
            internal Action<int> Slide;
        }

        float width, height, pageWidth, columnWidth;
        int side;
        RectTransform treeContent, pageArea, pageContent, crumb, foot, footButtons;
        string modId, pageId, title = "";
        readonly List<Row> rows = new List<Row>();
        readonly List<Action> resets = new List<Action>();
        // A slider value that is written when the mouse button comes up, so a drag saves the config once.
        Action pending;
        Button resetButton;
        // The control the test entry put the pointer over.
        GameObject hovered;

        // ---- open and close ----

        // Opens the window, or turns the open window to a page. path: "modId" or "modId/pageId".
        internal static void Show(string path) {
            if (Instance) {
                if (!string.IsNullOrEmpty(path)) Instance.Go(path);
                return;
            }
            if (!CanOpen()) return;
            if (!string.IsNullOrEmpty(path)) lastPath = path;
            HamOptionsUi.Load();
            var go = new GameObject("HamOptionsWindow", typeof(RectTransform));
            go.SetActive(false);
            go.layer = EClass.ui.gameObject.layer;
            var layer = go.AddComponent<HamOptionsWindow>();
            layer.option = new Option();
            var sounds = HamOptionsUi.OptionSource;
            if (sounds != null) { layer.option.soundActivate = sounds.soundActivate; layer.option.soundDeactivate = sounds.soundDeactivate; }
            layer.onKill = new UnityEngine.Events.UnityEvent();
            EClass.ui.AddLayer(layer);
        }

        internal static void Hide() {
            if (Instance) Instance.Close();
        }

        // Only in a started game with no other window, menu or drag in the way.
        static bool CanOpen() {
            var core = EClass.core;
            if (!core || !core.IsGameStarted || EClass.game == null || EClass.game.isLoading || EClass.pc == null) return false;
            var ui = EClass.ui;
            return ui && ui.layers.Count == 0 && !ui.contextMenu.isActive && !ui.IsDragging && !LayerDrama.Instance;
        }

        public override void OnAfterAddLayer() {
            base.OnAfterAddLayer();
            Instance = this;
            HamLog.Guard("build settings window", () => {
                Build();
                Go(lastPath);
            });
        }

        public override void OnKill() {
            HamLog.Guard("keep slider value", Commit);
            if (Instance == this) Instance = null;
            base.OnKill();
        }

        void Update() {
            // A clicked button or slider stays selected in Unity's event system and would then take
            // Enter and the arrow keys for itself.
            var system = EventSystem.current;
            var held = system ? system.currentSelectedGameObject : null;
            bool mouseDown = Input.GetMouseButton(0);
            if (held && held.transform.IsChildOf(transform) && !mouseDown) system.SetSelectedGameObject(null);
            if (!mouseDown) HamLog.Guard("keep slider value", Commit);
            // A value can change behind the window: a key that was just chosen, a reset, a hotkey.
            foreach (var row in rows)
                if (row.Refresh != null) HamLog.Guard("refresh row", row.Refresh);
        }

        void Commit() {
            var write = pending;
            pending = null;
            if (write != null) write();
        }

        // ---- frame ----

        void Build() {
            // The window has a canvas of its own that draws every box and text on whole pixels,
            // whatever the player's UI scale is: at a scale such as 1.15 a thin line would else
            // fall between two pixels and show blurred or twice as thick. A canvas inside another
            // needs its own raycaster to take the pointer.
            var root = HamOptionsUi.Node("Canvas", transform).Stretch();
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overridePixelPerfect = true;
            canvas.pixelPerfect = true;
            root.gameObject.AddComponent<GraphicRaycaster>();
            HamOptionsUi.Grid(canvas.rootCanvas.scaleFactor);

            var area = ((RectTransform)transform).rect;
            width = HamOptionsUi.Snap(Mathf.Floor(Mathf.Clamp(area.width - 120, 760, MaxWidth)));
            height = HamOptionsUi.Snap(Mathf.Floor(Mathf.Clamp(area.height - 90, 480, MaxHeight)));
            float left = HamOptionsUi.Snap((area.width - width) / 2), top = HamOptionsUi.Snap((area.height - height) / 2);
            float hair = HamOptionsUi.Hair;
            pageWidth = width - SideWidth;

            // A shade over the map; it also takes the clicks that miss the window.
            var shade = HamOptionsUi.Box(root, "Shade", new Color(0, 0, 0, .4f));
            shade.raycastTarget = true;
            shade.rectTransform.Stretch();

            var shadow = HamOptionsUi.Box(root, "Shadow", new Color(0, 0, 0, .35f));
            shadow.sprite = HamOptionsUi.ShadowSprite;
            shadow.type = Image.Type.Sliced;
            shadow.rectTransform.At(left - 30, top - 22, width + 60, height + 60);

            var paper = HamOptionsUi.Box(root, "Window", HamOptionsUi.Page, 10);
            paper.raycastTarget = true;
            var window = paper.rectTransform.At(left, top, width, height);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            // Sidebar: the name of the window, and the tree of the mods under it.
            HamOptionsUi.Box(window, "Side", HamOptionsUi.Subtle).rectTransform.At(0, 0, SideWidth, height);
            HamOptionsUi.Box(window, "SideLine", HamOptionsUi.Border).rectTransform.At(SideWidth - hair, 0, hair, height);
            var brand = HamOptionsUi.Label(window, HamOptions.Caption(), 17, HamOptionsUi.Fg, true);
            brand.rectTransform.At(24, 14, SideWidth - 48, 34);
            var nav = HamOptionsUi.Node("Nav", window).At(12, 60, SideWidth - 24, height - 72);
            treeContent = HamOptionsUi.Scroll(nav, new RectOffset(0, 8, 0, 12), 2);

            // Top bar: where the page is, and the close button.
            crumb = HamOptionsUi.Node("Crumb", window).At(SideWidth + 32, 0, pageWidth - 32 - 72, TopHeight);
            HamOptionsUi.Across(crumb.gameObject, 0, 0, 0, 0, 8, TextAnchor.MiddleLeft);
            HamOptionsUi.Box(window, "TopLine", HamOptionsUi.BorderMuted).rectTransform.At(SideWidth, TopHeight, pageWidth, hair);
            var close = HamOptionsUi.Box(window, "Close", HamOptionsUi.Hover, 6);
            close.raycastTarget = true;
            close.rectTransform.At(width - 52, 12, 34, 34);
            HamOptionsUi.Glyph(close.transform, HamOptionsUi.IconClose, "×", 16, HamOptionsUi.Muted).rectTransform.Stretch();
            HamOptionsUi.Press(close.gameObject, close, Close);

            // The page: a column of reading width in the middle, as the guide has.
            columnWidth = Mathf.Min(pageWidth - 96, 720);
            side = Mathf.RoundToInt((pageWidth - columnWidth) / 2);
            columnWidth = pageWidth - 2 * side;
            pageArea = HamOptionsUi.Node("Page", window);
            pageContent = HamOptionsUi.Scroll(pageArea, new RectOffset(side, side, 32, 48), 0);

            // Under the page, the bar with the button that puts the page back to its defaults.
            foot = HamOptionsUi.Node("Foot", window).At(SideWidth, height - FootHeight, pageWidth, FootHeight);
            HamOptionsUi.Box(foot, "Line", HamOptionsUi.BorderMuted).rectTransform.At(0, 0, pageWidth, hair);
            footButtons = HamOptionsUi.Node("Buttons", foot).Stretch();
            ShowFoot(false);
        }

        // The page ends above the bar of the reset button while the page has one.
        void ShowFoot(bool shown) {
            foot.gameObject.SetActive(shown);
            pageArea.At(SideWidth, TopHeight + HamOptionsUi.Hair, pageWidth, height - TopHeight - HamOptionsUi.Hair - (shown ? FootHeight : 0));
        }

        // ---- what the mods registered ----

        static List<Dictionary<string, object>> SortedMods() {
            var mods = new List<Dictionary<string, object>>();
            foreach (var mod in HamOptions.Mods)
                if (Pages(mod).Count > 0) mods.Add(mod);
            mods.Sort((a, b) => {
                int byOrder = HamOptions.Number(a, "order", 100).CompareTo(HamOptions.Number(b, "order", 100));
                return byOrder != 0 ? byOrder : string.Compare(HamOptions.Text(a, "title"), HamOptions.Text(b, "title"), StringComparison.CurrentCultureIgnoreCase);
            });
            return mods;
        }

        static List<Dictionary<string, object>> Pages(Dictionary<string, object> mod) {
            return HamOptions.Read<List<Dictionary<string, object>>>(mod, "pages") ?? new List<Dictionary<string, object>>();
        }

        static string Id(Dictionary<string, object> entry) { return HamOptions.Read<string>(entry, "id") ?? ""; }

        // Turns to a page. An unknown or empty path shows the first page of the first mod.
        internal void Go(string path) {
            var mods = SortedMods();
            Dictionary<string, object> mod = null, page = null;
            string wantMod = path ?? "", wantPage = "";
            int cut = wantMod.IndexOf('/');
            if (cut >= 0) { wantPage = wantMod.Substring(cut + 1); wantMod = wantMod.Substring(0, cut); }
            foreach (var each in mods) if (Id(each) == wantMod) { mod = each; break; }
            if (mod == null && mods.Count > 0) mod = mods[0];
            if (mod != null) {
                var pages = Pages(mod);
                foreach (var each in pages) if (Id(each) == wantPage) { page = each; break; }
                if (page == null) page = pages[0];
            }
            modId = mod == null ? "" : Id(mod);
            pageId = page == null ? "" : Id(page);
            if (mod != null) folded.Remove(modId);
            lastPath = modId + "/" + pageId;
            BuildTree();
            BuildPage();
            // A page that was turned to starts at its top; one drawn again stays where it was.
            pageContent.anchoredPosition = Vector2.zero;
        }

        // ---- the tree on the left ----

        void BuildTree() {
            HamOptionsUi.Clear(treeContent);
            foreach (var mod in SortedMods()) {
                string id = Id(mod);
                var pages = Pages(mod);
                // A mod with one page is a row to select; with more it folds and its pages stand under it.
                bool single = pages.Count == 1, open = !folded.Contains(id);
                bool here = id == modId;
                string firstPage = Id(pages[0]);
                TreeRow("Mod", HamOptions.Text(mod, "title"), 0, true, single && here, single ? '\0' : open ? HamOptionsUi.IconDown : HamOptionsUi.IconRight, () => {
                    if (single) { Turn(id + "/" + firstPage); return; }
                    if (!folded.Remove(id)) folded.Add(id);
                    SE.Click();
                    BuildTree();
                });
                if (single || !open) continue;
                foreach (var page in pages) {
                    string path = id + "/" + Id(page);
                    bool selected = here && Id(page) == pageId;
                    TreeRow("Page", HamOptions.Text(page, "title"), 12, selected, selected, '\0', () => Turn(path));
                }
            }
        }

        // A row of the tree, as a row of the guide's sidebar: a light gray box under the pointer, and
        // for the page shown a darker one with a blue mark and bold text. Every mod name starts at
        // the same place, with or without an arrow in front of it, the pages of a mod stand a
        // step further in, and a long name wraps.
        void TreeRow(string name, string text, int indent, bool bold, bool selected, char arrow, Action press) {
            var item = HamOptionsUi.Box(treeContent, name, selected ? HamOptionsUi.Selected : HamOptionsUi.Hover, 6);
            item.raycastTarget = true;
            HamOptionsUi.Across(item.gameObject, 28 + indent, 8, 6, 6, 0, TextAnchor.MiddleLeft);
            HamOptionsUi.Size(item).minHeight = 32;
            var label = HamOptionsUi.Label(item.transform, text, 14, HamOptionsUi.Fg, bold, TextAnchor.MiddleLeft, true);
            HamOptionsUi.Size(label, flexWidth: 1);
            if (arrow != '\0') {
                var sign = HamOptionsUi.Glyph(item.transform, arrow, arrow == HamOptionsUi.IconDown ? "▾" : "▸", 11, HamOptionsUi.Muted);
                HamOptionsUi.Free(sign).rectTransform.At(6, 8, 16, 16);
            }
            if (selected) {
                var mark = HamOptionsUi.Free(HamOptionsUi.Box(item.transform, "Mark", HamOptionsUi.Accent, 2)).rectTransform;
                mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0, .5f);
                mark.anchoredPosition = Vector2.zero;
                mark.sizeDelta = new Vector2(3, 18);
            }
            HamOptionsUi.Press(item.gameObject, item, press, selected);
        }

        // A click in the tree.
        void Turn(string path) {
            if (path == modId + "/" + pageId) return;
            SE.Tab();
            Go(path);
        }

        // ---- the page in the middle ----

        void BuildPage() {
            Commit();
            HamOptionsUi.Clear(pageContent);
            HamOptionsUi.Clear(crumb);
            HamOptionsUi.Clear(footButtons);
            rows.Clear();
            resets.Clear();
            resetButton = null;
            title = "";
            Dictionary<string, object> mod = null, page = null;
            foreach (var each in SortedMods()) if (Id(each) == modId) { mod = each; break; }
            if (mod != null) foreach (var each in Pages(mod)) if (Id(each) == pageId) { page = each; break; }
            if (page == null) { ShowFoot(false); return; }
            bool single = Pages(mod).Count == 1;
            title = single ? HamOptions.Text(mod, "title") : HamOptions.Text(page, "title");

            // The way to the page in the top bar: the mod, then the page in the darker ink.
            if (!single) {
                HamOptionsUi.Label(crumb, HamOptions.Text(mod, "title"), 14, HamOptionsUi.Muted);
                HamOptionsUi.Label(crumb, "/", 14, HamOptionsUi.Faint);
            }
            HamOptionsUi.Label(crumb, title, 14, HamOptionsUi.Fg);

            // The title of the page with a rule under it, as a page of the guide begins.
            HamOptionsUi.Label(pageContent, title, 24, HamOptionsUi.Fg, true, TextAnchor.UpperLeft, true);
            HamOptionsUi.Space(pageContent, 8);
            HamOptionsUi.Rule(pageContent, HamOptionsUi.BorderMuted);

            RectTransform group = null;
            foreach (var item in Expand(HamOptions.Read<List<Dictionary<string, object>>>(page, "items"))) {
                var entry = item;
                HamLog.Guard("settings row", () => {
                    string kind = HamOptions.Read<string>(entry, "kind") ?? "";
                    if (kind == "header") { group = Group(HamOptions.Text(entry, "label")); return; }
                    // A note before the first group is a line about the whole page and stands without a frame.
                    if (!group && kind == "note") { AddRow(null, kind, entry); return; }
                    if (!group) group = Group(null);
                    AddRow(group, kind, entry);
                });
            }

            bool any = resets.Count > 0;
            ShowFoot(any);
            if (any) {
                string name = title;
                resetButton = HamOptionsUi.PushButton(footButtons, "resetConfigTab".lang(name), 14, () => AskReset(name), out var label);
                ((RectTransform)resetButton.transform).At(side, 16, Mathf.Min(label.preferredWidth + 34, columnWidth), 32);
            }
        }

        // The rows of a page with every "list" replaced by the rows it works out now.
        static List<Dictionary<string, object>> Expand(List<Dictionary<string, object>> items) {
            var all = new List<Dictionary<string, object>>();
            if (items == null) return all;
            foreach (var item in items) {
                if (HamOptions.Read<string>(item, "kind") != "list") { all.Add(item); continue; }
                var make = HamOptions.Read<Func<List<Dictionary<string, object>>>>(item, "items");
                if (make == null) continue;
                HamLog.Guard("settings list", () => { var made = make(); if (made != null) all.AddRange(made); });
            }
            return all;
        }

        // A framed group: its title when given, and under it a box with a thin border that holds
        // the rows, with a line between two rows.
        RectTransform Group(string topic) {
            bool titled = !string.IsNullOrEmpty(topic);
            HamOptionsUi.Space(pageContent, titled ? 24 : 16);
            if (titled) {
                HamOptionsUi.Label(pageContent, topic, 16, HamOptionsUi.Fg, true, TextAnchor.UpperLeft, true);
                HamOptionsUi.Space(pageContent, 8);
            }
            // The border lies behind the rows, which reach to its outer edge, as the lines between them do.
            var frame = HamOptionsUi.Node("Group", pageContent);
            HamOptionsUi.Down(frame.gameObject, 0, 0, 0, 0, 0);
            HamOptionsUi.Free(HamOptionsUi.Framed(frame, "Edge", HamOptionsUi.Border, HamOptionsUi.Page, 6, out _)).rectTransform.Stretch();
            var list = HamOptionsUi.Node("Rows", frame);
            HamOptionsUi.Down(list.gameObject, 0, 0, 0, 0, 0);
            return list;
        }

        // A row of a group: the name of the option on the left with its hint under it, taking the
        // width the control at the right leaves. A long name wraps and the row grows with it.
        RectTransform Line(RectTransform group, string name, string label, string hint, TextAnchor align, float spacing, int minHeight = RowHeight) {
            var row = HamOptionsUi.Node(name, group);
            HamOptionsUi.Across(row.gameObject, RowInset, RowInset, 0, 0, spacing, align);
            HamOptionsUi.Size(row).minHeight = HamOptionsUi.Snap(minHeight);
            var texts = HamOptionsUi.Node("Texts", row);
            // The texts are as high as the row at least, so the name starts at the same height in a
            // row that lines its parts up at the top and in one that centers them. One unit more
            // above than below puts Hangul and Latin capitals level with a check box or a button.
            int pad = (minHeight - 20) / 2;
            HamOptionsUi.Down(texts.gameObject, 0, 0, pad + 1, pad - 1, 3);
            HamOptionsUi.Size(texts, flexWidth: 1).minHeight = HamOptionsUi.Snap(minHeight);
            if (label.Length > 0) HamOptionsUi.Label(texts, label, 14, HamOptionsUi.Fg, false, TextAnchor.UpperLeft, true);
            if (hint.Length > 0) HamOptionsUi.Label(texts, hint, 13, HamOptionsUi.Muted, false, TextAnchor.UpperLeft, true);
            return row;
        }

        // Makes a whole row take the click, with the light gray of the guide's rows under the pointer.
        void Clickable(RectTransform row, Action press) {
            var catcher = row.gameObject.AddComponent<Image>();
            catcher.color = new Color(1, 1, 1, 0);
            var hover = HamOptionsUi.Free(HamOptionsUi.Box(row, "Hover", HamOptionsUi.Hover, 6));
            hover.rectTransform.Stretch(6, 3, 6, 3);
            hover.transform.SetAsFirstSibling();
            HamOptionsUi.Press(row.gameObject, hover, () => { SE.Click(); press(); });
        }

        // The box of a check row or of an option of a choice, level with the first line of its text.
        Action<bool> Mark(RectTransform row, bool round, int rowHeight) {
            var holder = HamOptionsUi.Node("Mark", row);
            HamOptionsUi.Size(holder, 16, rowHeight);
            holder.SetAsFirstSibling();
            HamOptionsUi.Check(holder, round, out var mark).At(0, (rowHeight - 16) / 2, 16, 16);
            return mark;
        }

        void AddRow(RectTransform group, string kind, Dictionary<string, object> item) {
            var row = new Row { Kind = kind, Label = () => HamOptions.Text(item, "label") };
            var reset = HamOptions.Read<Action>(item, "reset");
            bool rebuild = item.TryGetValue("rebuild", out var again) && again is bool && (bool)again;
            string hint = HamOptions.Text(item, "hint");
            RectTransform made = null;
            switch (kind) {
                case "note": {
                    if (!group) {
                        // A line about the whole page, under its title.
                        HamOptionsUi.Space(pageContent, 16);
                        var line = HamOptionsUi.Label(pageContent, HamOptions.Text(item, "label"), 14, HamOptionsUi.Muted, false, TextAnchor.UpperLeft, true);
                        made = line.rectTransform;
                        break;
                    }
                    made = Line(group, "Note", "", HamOptions.Text(item, "label"), TextAnchor.MiddleLeft, 0);
                    break;
                }
                case "toggle": {
                    var get = HamOptions.Read<Func<bool>>(item, "get");
                    var set = HamOptions.Read<Action<bool>>(item, "set");
                    if (get == null || set == null) return;
                    made = Line(group, "Toggle", HamOptions.Text(item, "label"), hint, TextAnchor.UpperLeft, 10);
                    var mark = Mark(made, false, RowHeight);
                    bool shown = get();
                    mark(shown);
                    row.Press = () => { shown = !get(); set(shown); mark(shown); };
                    Clickable(made, row.Press);
                    row.Value = () => get() ? "on" : "off";
                    row.Refresh = () => { bool now = get(); if (now != shown) { shown = now; mark(now); } };
                    break;
                }
                case "slider": {
                    var get = HamOptions.Read<Func<int>>(item, "get");
                    var set = HamOptions.Read<Action<int>>(item, "set");
                    if (get == null || set == null) return;
                    int min = HamOptions.Number(item, "min", 0), max = HamOptions.Number(item, "max", 100);
                    made = Line(group, "Slider", HamOptions.Text(item, "label"), hint, TextAnchor.MiddleLeft, 16);
                    int shown = Mathf.Clamp(get(), min, max);
                    Text number = null;
                    var slider = HamOptionsUi.Slide(made, min, max, shown, value => {
                        shown = value;
                        if (number) number.text = value.ToString();
                        pending = () => set(value);
                    });
                    HamOptionsUi.Size(slider, Mathf.Clamp(Mathf.Round(columnWidth * .3f), 120, 200), 20);
                    // The number has the width of the longest value, so the slider does not move while its knob does.
                    // It starts at the top of its box, which is 18 high and centered in the row: 11 under
                    // the top of a row of one line, where the name starts, so the two share a baseline.
                    number =HamOptionsUi.Label(made, max.ToString(), 14, HamOptionsUi.Fg, false, TextAnchor.UpperRight);
                    float room = number.preferredWidth;
                    number.text = min.ToString();
                    room = Mathf.Max(room, number.preferredWidth);
                    number.text = shown.ToString();
                    HamOptionsUi.Size(number, Mathf.Max(room, 26), 18);
                    row.Value = () => get().ToString();
                    row.Slide = value => { slider.value = Mathf.Clamp(value, min, max); Commit(); };
                    row.Refresh = () => {
                        // While the knob is dragged the slider is ahead of the config entry.
                        if (pending != null) return;
                        int now = Mathf.Clamp(get(), min, max);
                        if (now == shown) return;
                        shown = now;
                        slider.SetValueWithoutNotify(now);
                        number.text = now.ToString();
                    };
                    break;
                }
                case "choice": {
                    var get = HamOptions.Read<Func<int>>(item, "get");
                    var set = HamOptions.Read<Action<int>>(item, "set");
                    var options = HamOptions.Read<Func<string[]>>(item, "options");
                    if (get == null || set == null || options == null) return;
                    var names = options() ?? new string[0];
                    // The name of the choice, and its options under it, one to a line.
                    made = HamOptionsUi.Node("Choice", group);
                    HamOptionsUi.Down(made.gameObject, 0, 0, 0, 4, 0);
                    Line(made, "Head", HamOptions.Text(item, "label"), hint, TextAnchor.UpperLeft, 0, 36);
                    var marks = new List<Action<bool>>();
                    int shown = get();
                    Action<int> show = now => {
                        shown = now;
                        for (int n = 0; n < marks.Count; n++) marks[n](n == now);
                    };
                    for (int i = 0; i < names.Length; i++) {
                        int index = i;
                        var line = Line(made, "Option", names[i] ?? "", "", TextAnchor.UpperLeft, 10, 32);
                        marks.Add(Mark(line, true, 32));
                        Clickable(line, () => { set(index); show(index); });
                    }
                    show(shown);
                    row.Value = () => { int now = get(); return now >= 0 && now < names.Length ? names[now] : now.ToString(); };
                    row.Slide = value => {
                        if (value < 0 || value >= names.Length) return;
                        set(value);
                        show(value);
                    };
                    row.Refresh = () => { int now = get(); if (now != shown) show(now); };
                    break;
                }
                case "key":
                case "button": {
                    var click = HamOptions.Read<Action>(item, "click");
                    if (click == null) return;
                    string name = HamOptions.Text(item, "label");
                    string shown = HamOptions.Text(item, "value");
                    row.Press = () => {
                        click();
                        // The page is drawn again on the next frame: the clicked button is still in use now.
                        if (rebuild) EClass.core.actionsNextFrame.Add(() => { if (this) HamLog.Guard("redraw page", BuildPage); });
                    };
                    Action pressed = () => { SE.Click(); row.Press(); };
                    Button button;
                    Text caption;
                    // A key has room for a combination, so the buttons of a list of keys line up.
                    float least = kind == "key" ? 112 : 72;
                    if (name.Length > 0) {
                        // The name with its button at the end of the row.
                        made = Line(group, kind == "key" ? "Key" : "Button", name, hint, TextAnchor.MiddleLeft, 16);
                        button = HamOptionsUi.PushButton(made, shown, 13, pressed, out caption);
                    } else {
                        // A button alone starts the row.
                        made = HamOptionsUi.Node("Button", group);
                        HamOptionsUi.Down(made.gameObject, RowInset, RowInset, 6, 6, 4);
                        var holder = HamOptionsUi.Node("Holder", made);
                        HamOptionsUi.Across(holder.gameObject, 0, 0, 0, 0, 0, TextAnchor.MiddleLeft);
                        button = HamOptionsUi.PushButton(holder, shown, 13, pressed, out caption);
                        if (hint.Length > 0) HamOptionsUi.Label(made, hint, 13, HamOptionsUi.Muted, false, TextAnchor.UpperLeft, true);
                        row.Label = () => HamOptions.Text(item, "value");
                    }
                    Action fit = () => HamOptionsUi.Size(button, Mathf.Min(Mathf.Max(least, caption.preferredWidth + 26), columnWidth * .6f), 28);
                    fit();
                    row.Value = () => HamOptions.Text(item, "value");
                    row.Refresh = () => {
                        string now = HamOptions.Text(item, "value");
                        if (now == shown) return;
                        shown = now;
                        caption.text = now;
                        fit();
                    };
                    break;
                }
                default:
                    // A kind this window does not know, from a newer mod: the row is left out.
                    return;
            }
            if (reset != null) resets.Add(reset);
            rows.Add(row);
            // A thin line between two rows of a group.
            if (group && made.GetSiblingIndex() > 0)
                HamOptionsUi.Rule(group, HamOptionsUi.BorderMuted).transform.SetSiblingIndex(made.GetSiblingIndex());
            var enabled = HamOptions.Read<Func<bool>>(item, "enabled");
            if (enabled != null) {
                var fade = made.gameObject.AddComponent<CanvasGroup>();
                var before = row.Refresh;
                bool? shownOn = null;
                row.Refresh = () => {
                    if (before != null) before();
                    bool on = enabled();
                    if (shownOn == on) return;
                    shownOn = on;
                    fade.alpha = on ? 1f : .45f; fade.blocksRaycasts = on;
                };
                row.Refresh();
            }
        }

        // ---- back to the defaults ----

        void AskReset(string name) {
            Dialog.YesNo("dialogResetConfigTab".lang(name), () => HamLog.Guard("reset page", ResetPage));
        }

        void ResetPage() {
            pending = null;
            foreach (var reset in resets.ToArray()) HamLog.Guard("reset option", reset);
            BuildPage();
        }

        // ---- test entry ----

        // Steps for the QA harness, reached through HamOptions.Automate from any mod's test entry:
        // open[|path], close, state, rows, parts, hit, hover|name|n, select|path, fold|modId,
        // press|label, slide|label|value (also picks the option of a choice by its number), reset,
        // reset-ask, expect|text and expect-row|label|value. A label may be the start of a row's text, and
        // "key:label" names a row by its kind. An answer that starts with ERROR fails the step.
        // press and slide call what a click would call; hit is the step that asks whether a
        // pointer gets to the controls at all.
        internal static string Automate(string step) {
            var p = (step ?? "").Split('|');
            try {
                switch (p[0]) {
                    case "open": Show(p.Length > 1 ? p[1] : null); return State();
                    case "close": Hide(); return "closed";
                    case "state": return State();
                    case "parts": HamOptionsUi.Load(); return HamOptionsUi.Report();
                    case "expect": { string state = State(); return state.Contains(p[1]) ? "ok " + state : "ERROR expected " + p[1] + " in: " + state; }
                }
                if (!Instance) return "ERROR the settings window is not open";
                var window = Instance;
                switch (p[0]) {
                    case "rows": return window.RowList();
                    case "hit": return window.PointerReport();
                    case "select": window.Go(p[1]); return State();
                    case "fold": if (!folded.Remove(p[1])) folded.Add(p[1]); window.BuildTree(); return State();
                    case "press": {
                        var row = window.Find(p[1]);
                        if (row == null || row.Press == null) return "ERROR no row to press: " + p[1];
                        row.Press();
                        return row.Kind + " " + row.Label() + "=" + (row.Value != null ? row.Value() : "");
                    }
                    case "slide": {
                        var row = window.Find(p[1]);
                        if (row == null || row.Slide == null) return "ERROR no row to slide: " + p[1];
                        row.Slide(int.Parse(p[2]));
                        return row.Kind + " " + row.Label() + "=" + row.Value();
                    }
                    case "expect-row": {
                        var row = window.Find(p[1]);
                        if (row == null) return "ERROR no row: " + p[1];
                        string value = row.Value != null ? row.Value() : "";
                        return value == p[2] ? "ok " + row.Label() + "=" + value : "ERROR " + row.Label() + "=" + value + ", expected " + p[2];
                    }
                    case "reset": window.ResetPage(); return window.RowList();
                    // hover|name|n: puts the pointer over the n-th control in view with that object name
                    // (Mod, Page, Toggle, Option, Button, Slider, Close), as the event system does, so a
                    // capture shows the tint under the pointer. hover|off takes it away again.
                    case "hover": {
                        var system = EventSystem.current;
                        if (window.hovered) ExecuteEvents.Execute(window.hovered, new PointerEventData(system), ExecuteEvents.pointerExitHandler);
                        window.hovered = null;
                        if (p.Length < 2 || p[1] == "off") return "hover off";
                        int want = p.Length > 2 ? int.Parse(p[2]) : 0, seen = 0;
                        foreach (var control in window.GetComponentsInChildren<Selectable>(false)) {
                            if (control.name != p[1] || seen++ != want) continue;
                            ExecuteEvents.Execute(control.gameObject, new PointerEventData(system), ExecuteEvents.pointerEnterHandler);
                            window.hovered = control.gameObject;
                            return "hover " + window.PathOf(control.transform);
                        }
                        return "ERROR no control " + p[1] + " " + want;
                    }
                    case "reset-ask": {
                        if (!window.resetButton) return "ERROR this page has no reset button";
                        window.resetButton.onClick.Invoke();
                        return "asked";
                    }
                }
                return "ERROR unknown step " + p[0];
            } catch (Exception e) {
                return "ERROR " + e.Message;
            }
        }

        // The row with this label, or the first whose label starts with it. "key:label" asks for a
        // row of that kind, for a page where a button and a key carry the same words.
        Row Find(string label) {
            string kind = null;
            int cut = label.IndexOf(':');
            if (cut > 0 && Array.IndexOf(new[] { "toggle", "slider", "choice", "key", "button", "note" }, label.Substring(0, cut)) >= 0) {
                kind = label.Substring(0, cut);
                label = label.Substring(cut + 1);
            }
            foreach (var row in rows) if ((kind == null || row.Kind == kind) && row.Label() == label) return row;
            foreach (var row in rows) if ((kind == null || row.Kind == kind) && row.Label().StartsWith(label, StringComparison.Ordinal)) return row;
            return null;
        }

        // Fails with the buttons, check rows and sliders in view that a pointer over their middle
        // would not get to, because something lies over them. The harness cannot move the real
        // pointer, so the event system is asked, as it is for a hover and a click. A control that
        // is scrolled out of view or switched off with its row is left out.
        string PointerReport() {
            var system = EventSystem.current;
            if (!system) return "ERROR no event system";
            var canvas = GetComponentInParent<Canvas>();
            if (canvas) canvas = canvas.rootCanvas;
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var corners = new Vector3[4];
            var hits = new List<RaycastResult>();
            int reached = 0, skipped = 0;
            var missed = new StringBuilder();
            foreach (var control in GetComponentsInChildren<Selectable>(false)) {
                bool off = !control.IsInteractable();
                for (var at = control.transform; at && !off && at != transform; at = at.parent) {
                    var group = at.GetComponent<CanvasGroup>();
                    off = group && !group.blocksRaycasts;
                }
                ((RectTransform)control.transform).GetWorldCorners(corners);
                Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) * .5f);
                var scroll = control.GetComponentInParent<ScrollRect>();
                if (off || scroll && scroll.viewport && !RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, point, camera)) { skipped++; continue; }
                hits.Clear();
                system.RaycastAll(new PointerEventData(system) { position = point }, hits);
                var top = hits.Count > 0 ? hits[0].gameObject : null;
                if (top && ExecuteEvents.GetEventHandler<IPointerDownHandler>(top) == control.gameObject) { reached++; continue; }
                missed.Append(PathOf(control.transform)).Append(" is under ").Append(top ? PathOf(top.transform) : "nothing").Append("; ");
            }
            return missed.Length > 0 ? "ERROR a pointer does not reach: " + missed : "reached=" + reached + " skipped=" + skipped;
        }

        // The names from the window down to this object.
        string PathOf(Transform at) {
            string path = at.name;
            for (at = at.parent; at && at != transform; at = at.parent) path = at.name + "/" + path;
            return path;
        }

        string RowList() {
            var text = new StringBuilder();
            foreach (var row in rows)
                text.Append(row.Kind).Append(' ').Append(row.Label()).Append('=').Append(row.Value != null ? row.Value() : "").Append("; ");
            return text.ToString();
        }

        static string State() {
            var text = new StringBuilder();
            text.Append("open=").Append((bool)Instance);
            if (Instance) {
                text.Append(" page=").Append(Instance.modId).Append('/').Append(Instance.pageId)
                    .Append(" title=[").Append(Instance.title).Append(']')
                    .Append(" rows=").Append(Instance.rows.Count).Append(" reset=").Append((bool)Instance.resetButton);
            }
            text.Append(" tree=");
            foreach (var mod in SortedMods()) {
                text.Append(Id(mod)).Append(folded.Contains(Id(mod)) ? "(folded)" : "").Append('[');
                foreach (var page in Pages(mod)) text.Append(Id(page)).Append(',');
                text.Append("] ");
            }
            return text.ToString().TrimEnd();
        }
    }
}
