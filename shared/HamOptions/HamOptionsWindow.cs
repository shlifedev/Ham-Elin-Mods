using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamShared {
    // The settings window of the Ham mods, a game layer in the middle of the screen that looks like
    // the game's own settings window. On the left the mods stand as a tree with their pages under
    // them; in the middle are the options of the selected page, in framed groups. A change applies
    // at once, as in the game's settings. Because it is a real layer, the game pauses, the map
    // ignores clicks, and Esc or a right-click closes it the way they close the game's windows.
    // What it shows comes from the table in HamOptions; the copy of this class with the highest
    // version draws for every mod.
    internal sealed class HamOptionsWindow : ELayer {
        internal static HamOptionsWindow Instance;
        // The page shown last ("modId/pageId") and the mods folded in the tree, kept while the game runs.
        static string lastPath;
        static readonly HashSet<string> folded = new HashSet<string>();

        const float PrefWidth = 900, PrefHeight = 620, Margin = 22, Top = 54, SideWidth = 236, Gap = 14, TitleHeight = 40;

        // What a row can do, for the refresh of each frame and for the test entry.
        sealed class Row {
            internal string Kind;
            internal Func<string> Label, Value;
            internal Action Press, Refresh;
            internal Action<int> Slide;
        }

        float width, height, pageWidth;
        RectTransform window, treeContent, pageContent, bottomBar;
        Text pageTitle, pagePath;
        string modId, pageId;
        readonly List<Row> rows = new List<Row>();
        readonly List<Action> resets = new List<Action>();
        // A slider value that is written when the mouse button comes up, so a drag saves the config once.
        Action pending;
        Button resetButton;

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
            var root = (RectTransform)transform;
            var area = root.rect;
            width = Mathf.Clamp(area.width - 40, 700, PrefWidth);
            height = Mathf.Clamp(area.height - 190, 430, PrefHeight);
            pageWidth = width - Margin - SideWidth - Gap - Margin;

            // A light shade over the map; it also takes the clicks that miss the window.
            var shade = HamOptionsUi.Box(root, "Shade", new Color(0, 0, 0, .3f));
            shade.raycastTarget = true;
            shade.rectTransform.Stretch();

            window = HamOptionsUi.Node("Window", root);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            // A little above the middle, so the button that hangs under the window stays in view.
            window.anchoredPosition = new Vector2(0, 16);
            window.sizeDelta = new Vector2(width, height);
            HamOptionsUi.Paper(window);
            BuildCaption();

            var side = HamOptionsUi.Frame(window, "Side");
            side.rectTransform.At(Margin, Top, SideWidth, height - Top - Margin);
            var tree = HamOptionsUi.Node("Tree", side.transform).Stretch(6, 8, 4, 8);
            HamOptionsUi.Scroll(tree, out treeContent, 1);

            float pageX = Margin + SideWidth + Gap;
            pageTitle = HamOptionsUi.Label(window, "", 21, HamOptionsUi.Heading);
            pageTitle.fontStyle = FontStyle.Bold;
            pageTitle.rectTransform.At(pageX + 4, Top - 2, pageWidth - 8, TitleHeight - 8);
            pagePath = HamOptionsUi.Label(window, "", 13, HamOptionsUi.Dim, TextAnchor.LowerRight);
            pagePath.rectTransform.At(pageX + 4, Top - 2, pageWidth - 8 - HamOptionsUi.BarRoom, TitleHeight - 12);
            var rule = HamOptionsUi.Box(window, "Rule", new Color(HamOptionsUi.Tint.r, HamOptionsUi.Tint.g, HamOptionsUi.Tint.b, .35f));
            rule.rectTransform.At(pageX, Top + TitleHeight - 8, pageWidth - HamOptionsUi.BarRoom, 1);

            var view = HamOptionsUi.Node("Page", window).At(pageX, Top + TitleHeight, pageWidth, height - Top - TitleHeight - Margin);
            HamOptionsUi.Scroll(view, out pageContent, 8);

            // The reset button hangs under the window, as the buttons of the game's settings do.
            bottomBar = HamOptionsUi.Node("Bottom", window).At(Margin - 6, height - 12, width - 2 * Margin, 44);
            var bar = bottomBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            bar.childControlWidth = false; bar.childControlHeight = false;
            bar.childForceExpandWidth = false; bar.childForceExpandHeight = false;
            bar.childAlignment = TextAnchor.UpperLeft;
            bar.spacing = 6;
        }

        void BuildCaption() {
            var sprite = HamOptionsUi.CaptionSprite;
            var caption = HamOptionsUi.Box(window, "Caption", sprite ? Color.white : new Color(.63f, .53f, .38f, .42f), sprite);
            var name = HamOptionsUi.Label(caption.transform, HamOptions.Caption(), 16, HamOptionsUi.Heading);
            float captionWidth = name.preferredWidth + 52;
            caption.rectTransform.At(Margin - 10, 13, captionWidth, 30);
            name.rectTransform.Stretch(30, 0, 12, 0);
            var icon = HamOptionsUi.CaptionIcon;
            if (icon) {
                var gem = HamOptionsUi.Box(caption.transform, "Icon", Color.white, icon);
                gem.type = Image.Type.Simple;
                gem.preserveAspect = true;
                gem.rectTransform.At(9, 6, 16, 18);
            }
            var source = HamOptionsUi.CloseSource;
            if (source) {
                var copy = UnityEngine.Object.Instantiate(source.gameObject, window, false).GetComponent<Button>();
                copy.name = "Close";
                copy.gameObject.SetActive(true);
                copy.onClick = new Button.ButtonClickedEvent();
                copy.onClick.AddListener(() => HamLog.Guard("close", Close));
                var rect = (RectTransform)copy.transform;
                // The game anchors its close button to the top-right corner; keep that.
                if (rect.anchorMin != new Vector2(1, 1)) rect.At(width - 44, 10, 30, 30);
            } else {
                var cross = HamOptionsUi.Label(window, "×", 28, HamOptionsUi.Heading, TextAnchor.MiddleCenter);
                cross.raycastTarget = true;
                cross.rectTransform.At(width - 46, 8, 32, 32);
                var hit = cross.gameObject.AddComponent<Button>();
                hit.targetGraphic = cross;
                hit.onClick.AddListener(() => HamLog.Guard("close", Close));
            }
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
                var row = HamOptionsUi.Fixed(treeContent, "Mod", 32);
                var hit = HamOptionsUi.Box(row, "Hit", HamOptionsUi.Tint);
                hit.rectTransform.Stretch();
                string firstPage = Id(pages[0]);
                HamOptionsUi.Clickable(hit, () => {
                    if (single) { Turn(id + "/" + firstPage); return; }
                    if (!folded.Remove(id)) folded.Add(id);
                    SE.Click();
                    BuildTree();
                }, single && here);
                if (!single) {
                    // One glyph for both states: it points down when open and to the right when folded.
                    var arrow = HamOptionsUi.Label(row, "▼", 10, HamOptionsUi.Heading, TextAnchor.MiddleCenter);
                    arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0, .5f);
                    arrow.rectTransform.pivot = new Vector2(.5f, .5f);
                    arrow.rectTransform.anchoredPosition = new Vector2(14, 0);
                    arrow.rectTransform.sizeDelta = new Vector2(16, 16);
                    if (!open) arrow.rectTransform.localEulerAngles = new Vector3(0, 0, 90);
                }
                var title = HamOptionsUi.Label(row, HamOptions.Text(mod, "title"), 16, HamOptionsUi.Heading);
                title.fontStyle = FontStyle.Bold;
                // Every mod name starts at the same place, with or without an arrow in front of it.
                title.rectTransform.Band(26, 4, 28);
                HamOptionsUi.Fit(title, SideWidth - 26 - 22 - HamOptionsUi.BarRoom, 12);
                if (single || !open) continue;
                foreach (var page in pages) {
                    string path = id + "/" + Id(page);
                    bool selected = here && Id(page) == pageId;
                    var leaf = HamOptionsUi.Fixed(treeContent, "Page", 28);
                    var leafHit = HamOptionsUi.Box(leaf, "Hit", HamOptionsUi.Tint);
                    leafHit.rectTransform.Stretch(18, 0, 0, 0);
                    HamOptionsUi.Clickable(leafHit, () => Turn(path), selected);
                    if (selected) {
                        var mark = HamOptionsUi.Box(leaf, "Mark", HamOptionsUi.Heading);
                        mark.rectTransform.anchorMin = new Vector2(0, 0); mark.rectTransform.anchorMax = new Vector2(0, 1);
                        mark.rectTransform.pivot = new Vector2(0, .5f);
                        mark.rectTransform.anchoredPosition = new Vector2(18, 0); mark.rectTransform.sizeDelta = new Vector2(3, -6);
                    }
                    var name = HamOptionsUi.Label(leaf, HamOptions.Text(page, "title"), 15, selected ? HamOptionsUi.Heading : HamOptionsUi.Ink);
                    if (selected) name.fontStyle = FontStyle.Bold;
                    name.rectTransform.Band(32, 4, 26);
                    HamOptionsUi.Fit(name, SideWidth - 32 - 22 - HamOptionsUi.BarRoom, 11);
                }
            }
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
            HamOptionsUi.Clear(bottomBar);
            rows.Clear();
            resets.Clear();
            resetButton = null;
            Dictionary<string, object> mod = null, page = null;
            foreach (var each in SortedMods()) if (Id(each) == modId) { mod = each; break; }
            if (mod != null) foreach (var each in Pages(mod)) if (Id(each) == pageId) { page = each; break; }
            if (page == null) { pageTitle.text = ""; pagePath.text = ""; return; }
            bool single = Pages(mod).Count == 1;
            string title = single ? HamOptions.Text(mod, "title") : HamOptions.Text(page, "title");
            pageTitle.text = title;
            pagePath.text = single ? "" : HamOptions.Text(mod, "title");

            RectTransform group = null;
            foreach (var item in Expand(HamOptions.Read<List<Dictionary<string, object>>>(page, "items"))) {
                var entry = item;
                HamLog.Guard("settings row", () => {
                    string kind = HamOptions.Read<string>(entry, "kind") ?? "";
                    if (kind == "header") { group = Group(HamOptions.Text(entry, "label")); return; }
                    // A note before the first group is a line about the whole page and stands without a frame.
                    if (!group && kind == "note") { AddRow(pageContent, kind, entry); return; }
                    if (!group) group = Group(null);
                    AddRow(group, kind, entry);
                });
            }

            if (resets.Count > 0) {
                resetButton = HamOptionsUi.BottomButton(bottomBar, "resetConfigTab".lang(title), () => AskReset(title), out var label);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)resetButton.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(bottomBar);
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

        // A framed group, with a title when given.
        RectTransform Group(string topic) {
            bool titled = !string.IsNullOrEmpty(topic);
            var frame = HamOptionsUi.Frame(pageContent, "Group");
            var layout = frame.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            layout.spacing = 2;
            layout.padding = new RectOffset(10, 10, titled ? 42 : 10, 12);
            if (titled) {
                // Where the game's settings window writes the title of a group.
                var label = HamOptionsUi.Label(frame.transform, topic, 15, HamOptionsUi.Heading);
                label.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                label.rectTransform.At(22, 13, pageWidth - 64, 22);
            }
            return frame.rectTransform;
        }

        // The width a row has for its text.
        float RowWidth { get { return pageWidth - HamOptionsUi.BarRoom - 16; } }

        void AddRow(RectTransform group, string kind, Dictionary<string, object> item) {
            var row = new Row { Kind = kind, Label = () => HamOptions.Text(item, "label") };
            var reset = HamOptions.Read<Action>(item, "reset");
            if (reset != null) resets.Add(reset);
            bool rebuild = item.TryGetValue("rebuild", out var again) && again is bool && (bool)again;
            RectTransform made = null;
            switch (kind) {
                case "note": {
                    made = Note(group, HamOptions.Text(item, "label"), 14, 14);
                    break;
                }
                case "toggle": {
                    var get = HamOptions.Read<Func<bool>>(item, "get");
                    var set = HamOptions.Read<Action<bool>>(item, "set");
                    if (get == null || set == null) return;
                    made = HamOptionsUi.Fixed(group, "Toggle", 34);
                    Action<bool> mark = null;
                    bool shown = get();
                    row.Press = () => { shown = !get(); set(shown); mark(shown); };
                    var check = HamOptionsUi.Check(made, HamOptions.Text(item, "label"), out var label, out mark, row.Press);
                    ((RectTransform)check.transform).Stretch();
                    mark(shown);
                    HamOptionsUi.Fit(label, RowWidth - 56, 13);
                    row.Value = () => get() ? "on" : "off";
                    row.Refresh = () => { bool now = get(); if (now != shown) { shown = now; mark(now); } };
                    break;
                }
                case "slider": {
                    var get = HamOptions.Read<Func<int>>(item, "get");
                    var set = HamOptions.Read<Action<int>>(item, "set");
                    if (get == null || set == null) return;
                    int min = HamOptions.Number(item, "min", 0), max = HamOptions.Number(item, "max", 100);
                    made = HamOptionsUi.Fixed(group, "Slider", 56);
                    var holder = HamOptionsUi.Node("Holder", made).At(16, 4, Mathf.Min(320, RowWidth - 24), 48);
                    string name = HamOptions.Text(item, "label");
                    Text caption = null;
                    int shown = Mathf.Clamp(get(), min, max);
                    Slider slider = null;
                    slider = HamOptionsUi.Slide(holder, min, max, shown, out caption, value => {
                        shown = value;
                        if (caption) caption.text = name + " (" + value + ")";
                        pending = () => set(value);
                    });
                    if (caption) {
                        // The size that holds the name with the longest number, so the text does not jump while the handle moves.
                        caption.text = name + " (" + max + ")";
                        while (caption.fontSize > 12 && caption.preferredWidth > RowWidth - 24) caption.fontSize--;
                        caption.text = name + " (" + shown + ")";
                    }
                    row.Value = () => get().ToString();
                    row.Slide = value => { slider.value = Mathf.Clamp(value, min, max); Commit(); };
                    row.Refresh = () => {
                        // While the handle is dragged the slider is ahead of the config entry.
                        if (pending != null) return;
                        int now = Mathf.Clamp(get(), min, max);
                        if (now == shown) return;
                        shown = now;
                        slider.SetValueWithoutNotify(now);
                        if (caption) caption.text = name + " (" + now + ")";
                    };
                    break;
                }
                case "choice": {
                    var get = HamOptions.Read<Func<int>>(item, "get");
                    var set = HamOptions.Read<Action<int>>(item, "set");
                    var options = HamOptions.Read<Func<string[]>>(item, "options");
                    if (get == null || set == null || options == null) return;
                    var names = options() ?? new string[0];
                    made = HamOptionsUi.Fixed(group, "Choice", 28);
                    var head = HamOptionsUi.Label(made, HamOptions.Text(item, "label"), 16, HamOptionsUi.Ink);
                    head.rectTransform.Band(16, 6, 26);
                    var marks = new List<Action<bool>>();
                    int shown = get();
                    for (int i = 0; i < names.Length; i++) {
                        int index = i;
                        var line = HamOptionsUi.Fixed(group, "Option", 32);
                        Action<bool> mark = null;
                        var check = HamOptionsUi.Check(line, names[i], out var label, out mark, () => {
                            set(index);
                            shown = index;
                            for (int n = 0; n < marks.Count; n++) marks[n](n == index);
                        });
                        ((RectTransform)check.transform).Stretch(18, 0, 0, 0);
                        mark(i == shown);
                        marks.Add(mark);
                        HamOptionsUi.Fit(label, RowWidth - 74, 13);
                    }
                    row.Value = () => { int now = get(); return now >= 0 && now < names.Length ? names[now] : now.ToString(); };
                    row.Slide = value => {
                        if (value < 0 || value >= names.Length) return;
                        set(value);
                        shown = value;
                        for (int n = 0; n < marks.Count; n++) marks[n](n == value);
                    };
                    row.Refresh = () => {
                        int now = get();
                        if (now == shown) return;
                        shown = now;
                        for (int n = 0; n < marks.Count; n++) marks[n](n == now);
                    };
                    break;
                }
                case "key":
                case "button": {
                    var click = HamOptions.Read<Action>(item, "click");
                    if (click == null) return;
                    string name = HamOptions.Text(item, "label");
                    string shown = HamOptions.Text(item, "value");
                    made = HamOptionsUi.Fixed(group, kind == "key" ? "Key" : "Button", 42);
                    row.Press = () => {
                        click();
                        // The page is drawn again on the next frame: the clicked button is still in use now.
                        if (rebuild) EClass.core.actionsNextFrame.Add(() => { if (this) HamLog.Guard("redraw page", BuildPage); });
                    };
                    var button = HamOptionsUi.PaperButton(made, shown, row.Press, out var caption);
                    var rect = (RectTransform)button.transform;
                    if (name.Length > 0) {
                        // A text with its button at the end of the row.
                        float buttonWidth = kind == "key" ? 170 : Mathf.Clamp((caption ? caption.preferredWidth : 60) + 36, 90, 220);
                        rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
                        rect.pivot = new Vector2(1, .5f);
                        rect.anchoredPosition = new Vector2(-6, 0);
                        rect.sizeDelta = new Vector2(buttonWidth, 34);
                        var label = HamOptionsUi.Label(made, name, 17, HamOptionsUi.Ink);
                        label.rectTransform.Band(16, buttonWidth + 14, 30);
                        HamOptionsUi.Fit(label, RowWidth - buttonWidth - 34, 13);
                    } else {
                        rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
                        rect.pivot = new Vector2(0, .5f);
                        rect.anchoredPosition = new Vector2(14, 0);
                        rect.sizeDelta = new Vector2(Mathf.Clamp((caption ? caption.preferredWidth : 100) + 44, 150, RowWidth - 28), 34);
                        row.Label = () => HamOptions.Text(item, "value");
                    }
                    row.Value = () => HamOptions.Text(item, "value");
                    row.Refresh = () => {
                        string now = HamOptions.Text(item, "value");
                        if (now == shown) return;
                        shown = now;
                        if (caption) caption.text = now;
                    };
                    break;
                }
                default:
                    // A kind this window does not know, from a newer mod: the row is left out.
                    return;
            }
            rows.Add(row);
            string hint = HamOptions.Text(item, "hint");
            RectTransform under = hint.Length > 0 ? Note(group, hint, 13, kind == "toggle" ? 46 : 16) : null;
            var enabled = HamOptions.Read<Func<bool>>(item, "enabled");
            if (enabled != null && made) {
                var fade = made.gameObject.AddComponent<CanvasGroup>();
                var fadeUnder = under ? under.gameObject.AddComponent<CanvasGroup>() : null;
                var before = row.Refresh;
                bool? shownOn = null;
                row.Refresh = () => {
                    if (before != null) before();
                    bool on = enabled();
                    if (shownOn == on) return;
                    shownOn = on;
                    fade.alpha = on ? 1f : .45f; fade.blocksRaycasts = on;
                    if (fadeUnder) fadeUnder.alpha = on ? 1f : .45f;
                };
                row.Refresh();
            }
        }

        // A line of text that wraps and takes the height it needs.
        RectTransform Note(RectTransform group, string text, int size, int indent) {
            var holder = HamOptionsUi.Node("Note", group);
            var layout = holder.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            layout.padding = new RectOffset(indent, 8, 2, 4);
            var label = HamOptionsUi.Label(holder, text, size, HamOptionsUi.Dim, TextAnchor.UpperLeft, true);
            label.lineSpacing = 1.1f;
            return holder;
        }

        // ---- back to the defaults ----

        void AskReset(string title) {
            Dialog.YesNo("dialogResetConfigTab".lang(title), () => HamLog.Guard("reset page", ResetPage));
        }

        void ResetPage() {
            pending = null;
            foreach (var reset in resets.ToArray()) HamLog.Guard("reset option", reset);
            BuildPage();
        }

        // ---- test entry ----

        // Steps for the QA harness, reached through HamOptions.Automate from any mod's test entry:
        // open[|path], close, state, rows, parts, hit, select|path, fold|modId, press|label,
        // slide|label|value (also picks the option of a choice by its number), reset, reset-ask,
        // expect|text and expect-row|label|value. A label may be the start of a row's text, and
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
                    .Append(" title=[").Append(Instance.pageTitle ? Instance.pageTitle.text : "").Append(']')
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
