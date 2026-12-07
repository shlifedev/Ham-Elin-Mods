using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HamImproveAbilityWindow {
    // The ability window: a game layer in the middle of the screen, opened and closed with the toggle
    // key. Because it is a real layer, the game pauses, the map ignores clicks and the hot bar keys stay
    // with the window, and Esc or right-click closes it the way they close the game's own windows.
    // This file holds the state, keys and actions; AbilityView.cs builds and draws the parts.
    internal sealed partial class AbilityWindow : ELayer {
        internal static AbilityWindow Instance;
        static int toggleFrame = -1;

        List<Entry> entries = new List<Entry>();
        readonly List<Entry> shown = new List<Entry>();
        string tab = "all", query = "", selected, sortKey = "";
        // What the player typed since the search box took the keys; null when nothing was typed.
        string typed;
        int sortDir = 1;
        // The column Up and Down keep to across a shorter row of cards; -1 once the selection moved another way.
        int stepColumn = -1;
        // The hot bar page the cards were drawn for, and the frame in which the search box let go of the keys.
        int beltPage, searchEndFrame = -1;
        bool rowsView, searchFocused, sizeChanged;

        internal string Tab => tab;
        internal string Query => query;
        internal bool RowsView => rowsView;
        internal string Selected => selected;
        internal IReadOnlyList<Entry> Shown => shown;
        internal IReadOnlyList<Entry> Entries => entries;
        internal bool IsTop => EClass.ui && EClass.ui.TopLayer == this;
        // True in the frame the search box stopped taking keys. The Enter or Esc that ended the typing
        // does nothing more in that frame: it neither uses the selection nor closes the window.
        bool SearchJustEnded => searchEndFrame == Time.frameCount;

        // Runs every frame from Plugin.Update.
        internal static void Tick() {
            var plugin = Plugin.Instance;
            if (plugin == null || HamShared.HamKeyDialog.Busy || !HamShared.HamKeys.Down(plugin.ToggleKey.Value) || Time.frameCount == toggleFrame) return;
            if (EInput.isInputFieldActive || Instance && Instance.SearchJustEnded) return;
            toggleFrame = Time.frameCount;
            Toggle();
        }

        // What the toggle key does: close the window when it is on top, or open it when nothing is in the way.
        internal static void Toggle() {
            if (Instance) {
                if (Instance.IsTop && !Instance.Dragging) Instance.Close();
                return;
            }
            if (CanOpen()) Open();
        }

        // Only on the map with no other window, dialog, drag or build mode in the way.
        internal static bool CanOpen() {
            var core = EClass.core;
            if (!core || !core.IsGameStarted || EClass.game == null || EClass.game.isLoading || EClass.pc == null) return false;
            var ui = EClass.ui;
            if (!ui || ui.layers.Count > 0 || ui.contextMenu.isActive || ui.IsDragging || LayerDrama.Instance) return false;
            // An ability picked up from the game's own list waits for a slot. The game opens none of
            // its windows by key then (UI.BlockInput), and a click in this window would drop it with a beep.
            if (LayerAbility.hotElement) return false;
            var mode = EClass.scene ? EClass.scene.actionMode : null;
            return mode != null && !mode.IsBuildMode && mode.AllowGeneralInput;
        }

        internal static AbilityWindow Open() {
            if (Instance) return Instance;
            Ui.Load();
            var go = new GameObject("HamAbilityWindow", typeof(RectTransform));
            go.SetActive(false);
            go.layer = EClass.ui.gameObject.layer;
            var layer = go.AddComponent<AbilityWindow>();
            layer.option = new Option();
            var sounds = Ui.OptionSource;
            if (sounds != null) { layer.option.soundActivate = sounds.soundActivate; layer.option.soundDeactivate = sounds.soundDeactivate; }
            layer.onKill = new UnityEngine.Events.UnityEvent();
            EClass.ui.AddLayer(layer);
            return layer;
        }

        public override void OnAfterAddLayer() {
            base.OnAfterAddLayer();
            Instance = this;
            var plugin = Plugin.Instance;
            rowsView = plugin.View.Value == "list";
            tab = plugin.Tab.Value;
            SizeCards(plugin.IconSize.Value);
            beltPage = Belt.Page;
            Plugin.Guard("build window", () => {
                Build();
                Reload();
            });
        }

        public override void OnKill() {
            if (Dragging) Plugin.Guard("end drag", StopDrag);
            // The slider only sizes the cards; the size goes to the config file once, here.
            if (sizeChanged) Plugin.Guard("keep icon size", () => Plugin.Instance.IconSize.Value = (int)iconSize);
            if (Instance == this) Instance = null;
            base.OnKill();
        }

        void Update() {
            if (Dragging) Plugin.Guard("drag", TrackDrag);
            // A clicked button or slider stays selected in Unity's event system and would then take
            // Enter and the arrow keys for itself. Only the search box may hold the selection.
            var system = EventSystem.current;
            var held = system ? system.currentSelectedGameObject : null;
            if (held && held.transform.IsChildOf(transform) && (!search || held != search.gameObject) && !Input.GetMouseButton(0))
                system.SetSelectedGameObject(null);
            // The game turns the page of the hot bar on Ctrl, also while a window is open. The gold
            // keys on the cards are those of the page in view, so the cards are drawn again; once a
            // drag is over, not during it.
            if (!Dragging && EClass.game != null && beltPage != Belt.Page) {
                beltPage = Belt.Page;
                Plugin.Guard("hot bar page", () => Redraw(false));
            }
            // The game keeps IME composition off; allow it only while the search box has focus.
            if (!search) return;
            bool focused = search.isFocused;
            if (focused == searchFocused) return;
            searchFocused = focused;
            EInput.ToggleIME(focused);
        }

        public override bool OnBack() {
            bool used = false;
            Plugin.Guard("back", () => used = BackUsed());
            return used || base.OnBack();
        }

        // Whether Esc was used up before it closes the window: by a drag or by the search box.
        bool BackUsed() {
            // Esc during a drag gives the drag up and leaves the window open.
            if (Dragging || DragJustEnded) { CancelDrag(); return true; }
            // The Esc that just ended the typing in the search box does not close the window as well.
            if (SearchJustEnded) return true;
            if (search && search.isFocused) {
                // Ends the typing; SearchEnded lets go of the selection.
                search.DeactivateInputField();
                BaseCore.Instance.eventSystem.SetSelectedGameObject(null);
                return true;
            }
            return false;
        }

        // The game reports a right-click on mouse down and, when the player's "right-click closes windows"
        // option is on, closes the window before the card under the pointer would see the click. So the
        // click is handled here: on an ability it uses that ability, elsewhere it does what the game's windows do.
        public override void OnRightClick() {
            Plugin.Guard("right-click", () => {
                // A right-click during a drag gives the drag up, as it drops an ability picked up in the game.
                if (Dragging || DragJustEnded) { CancelDrag(); EInput.rightMouse.Consume(); return; }
                RightClick(Clicks.Under());
            });
        }

        internal void RightClick(string alias) {
            if (alias == null || Find(alias) == null) { base.OnRightClick(); return; }
            // The button is still down; keep the map from reading it once the window is gone.
            EInput.rightMouse.Consume();
            Select(alias);
            Use(alias);
        }

        // The window's keys are read like the Ham hotkeys (HamKeys.Down): a key answers alone, not
        // with Shift, Ctrl or Alt held, so Alt+Enter does not use an ability. What HamKeys.Down does
        // to stay quiet while the player types in a text field of another mod covers these keys too.
        static readonly KeyboardShortcut[] Keys = Array.ConvertAll(new[] {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
            KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.F,
            KeyCode.PageUp, KeyCode.PageDown, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow
        }, key => new KeyboardShortcut(key));

        public override void OnUpdateInput() {
            if (EInput.isInputFieldActive || Dragging || SearchJustEnded) return;
            foreach (var key in Keys)
                if (HamShared.HamKeys.Down(key)) {
                    var pressed = key.MainKey;
                    Plugin.Guard("key " + pressed, () => Press(pressed));
                    return;
                }
        }

        // The window's keys. The game keeps them from reaching the map while this layer is on top.
        internal void Press(KeyCode key) {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) { PutOnBelt(key == KeyCode.Alpha0 ? 9 : key - KeyCode.Alpha1); return; }
            switch (key) {
                case KeyCode.Return: case KeyCode.KeypadEnter: Use(selected); break;
                case KeyCode.F: ToggleFavorite(); break;
                case KeyCode.PageUp: CycleTab(-1); break;
                case KeyCode.PageDown: CycleTab(1); break;
                case KeyCode.LeftArrow: Step(-1); break;
                case KeyCode.RightArrow: Step(1); break;
                case KeyCode.UpArrow: StepRow(-1); break;
                case KeyCode.DownArrow: StepRow(1); break;
            }
        }

        // Reads the abilities again and redraws everything.
        internal void Reload() {
            entries = Abilities.Collect();
            if (tab != Abilities.ModTab && Array.IndexOf(Abilities.Tabs, tab) < 0) tab = "all";
            if (tab == Abilities.ModTab && !HasModAbilities) tab = "all";
            Redraw(true);
        }

        internal bool HasModAbilities {
            get { foreach (var entry in entries) if (!entry.Origin.Vanilla) return true; return false; }
        }

        void Filter() {
            shown.Clear();
            foreach (var entry in entries)
                if (Abilities.InTab(entry, tab) && Matches(entry)) shown.Add(entry);
            // The grid groups the game's spells, then its other abilities, then each mod; the list sorts by column.
            if (!rowsView || sortKey == "") shown.Sort((a, b) => {
                int ga = Group(a), gb = Group(b);
                if (ga != gb) return ga.CompareTo(gb);
                if (ga == 2) {
                    int byMod = string.Compare(a.Origin.Title, b.Origin.Title, StringComparison.OrdinalIgnoreCase);
                    if (byMod != 0) return byMod;
                }
                return a.Order.CompareTo(b.Order);
            });
            else shown.Sort((a, b) => sortDir * Compare(a, b, sortKey));
            if (selected == null || shown.Find(e => e.Alias == selected) == null) selected = shown.Count > 0 ? shown[0].Alias : null;
        }

        internal static int Group(Entry entry) => !entry.Origin.Vanilla ? 2 : entry.IsSpell ? 0 : 1;

        static int Compare(Entry a, Entry b, string key) {
            int result;
            switch (key) {
                case "lv": result = a.Element.Value.CompareTo(b.Element.Value); break;
                case "cost": result = a.Cost.cost.CompareTo(b.Cost.cost); break;
                case "stock": result = (a.IsSpell ? a.Stock : int.MaxValue).CompareTo(b.IsSpell ? b.Stock : int.MaxValue); break;
                case "source": result = string.Compare(a.Origin.Vanilla ? "" : a.Origin.Title, b.Origin.Vanilla ? "" : b.Origin.Title, StringComparison.OrdinalIgnoreCase); break;
                default: result = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); break;
            }
            return result != 0 ? result : a.Order.CompareTo(b.Order);
        }

        bool Matches(Entry entry) {
            if (query.Length == 0) return true;
            return (entry.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || (entry.Alias ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || !entry.Origin.Vanilla && entry.Origin.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal Entry Find(string alias) => alias == null ? null : entries.Find(e => e.Alias == alias);

        internal void SetTab(string id) {
            if (id == tab) return;
            tab = id;
            Plugin.Instance.Tab.Value = id;
            SE.Tab();
            Redraw(true);
        }

        internal void CycleTab(int step) {
            var ids = TabIds();
            int index = Math.Max(0, ids.IndexOf(tab));
            SetTab(ids[(index + step + ids.Count) % ids.Count]);
        }

        internal List<string> TabIds() {
            var ids = new List<string>(Abilities.Tabs);
            if (HasModAbilities) ids.Add(Abilities.ModTab);
            return ids;
        }

        internal void SetView(bool rows) {
            if (rows == rowsView) return;
            rowsView = rows;
            Plugin.Instance.View.Value = rows ? "list" : "grid";
            SE.Click();
            Redraw(true);
        }

        internal void SetSort(string key) {
            if (sortKey == key) sortDir = -sortDir;
            else { sortKey = key; sortDir = key == "lv" ? -1 : 1; }
            SE.Click();
            Redraw(false);
        }

        internal void SetQuery(string text) {
            text = (text ?? "").Trim();
            if (text == query) return;
            query = text;
            Redraw(true);
        }

        // The text of the search box changed.
        void SearchChanged(string value) {
            // On Esc Unity's input field first puts back the text it had when it took the keys and
            // then reports the end of the typing. SearchEnded restores what was typed, so the text
            // put back is not searched for.
            if (typed != null && !search.isFocused && search.wasCanceled) return;
            if (search.isFocused) typed = value;
            SetQuery(value);
        }

        // The search box stopped taking keys: on Enter, on Esc or on a click elsewhere. Unity's input
        // field stays the selected object of the event system after Enter and Esc, and while an input
        // field is selected the game reads no keys (EInput.isInputFieldActive): the window's keys, the
        // toggle key and Esc would be dead until a click. So the box lets go of the selection here, as
        // the game's own input field does (UiInputField).
        void SearchEnded() {
            searchEndFrame = Time.frameCount;
            string kept = typed;
            typed = null;
            // Esc only leaves the box: what was typed stays, and the list with it.
            if (search.wasCanceled && kept != null && search.text != kept) search.text = kept;
            var system = EventSystem.current;
            if (system && !system.alreadySelecting && system.currentSelectedGameObject == search.gameObject) system.SetSelectedGameObject(null);
        }

        internal void Select(string alias) {
            if (alias == null || alias == selected) return;
            selected = alias;
            stepColumn = -1;
            Mark();
            ShowDetail();
        }

        void Step(int delta) {
            if (shown.Count == 0) return;
            int index = shown.FindIndex(e => e.Alias == selected);
            index = Mathf.Clamp(index < 0 ? 0 : index + delta, 0, shown.Count - 1);
            Select(shown[index].Alias);
            Reveal(shown[index].Alias);
        }

        // Up and Down: the ability in the same column of the row above or below, or the last one of
        // a shorter row. The rows are those of the layout, so the short row a group ends with is not
        // skipped and the bands between the groups are passed over. A row of the List view is one line.
        void StepRow(int direction) {
            int index = shown.FindIndex(e => e.Alias == selected);
            if (index < 0 || !where.TryGetValue(selected, out var line)) { Step(0); return; }
            int column = stepColumn >= 0 ? stepColumn : index - line.First;
            for (int at = lines.IndexOf(line) + direction; at >= 0 && at < lines.Count; at += direction) {
                var next = lines[at];
                if (next.Count == 0) continue;
                string alias = shown[next.First + Math.Min(column, next.Count - 1)].Alias;
                Select(alias);
                // Select forgets the column; Up and Down keep to it across a shorter row.
                stepColumn = column;
                Reveal(alias);
                return;
            }
        }

        // Uses the ability the way the game's widget does: on oneself at once, or by picking a target.
        internal void Use(string alias) {
            var entry = Find(alias);
            if (entry == null) return;
            if (!EClass.pc.HasNoGoal) {
                SE.BeepSmall();
                Say(Tr.T("지금은 쓸 수 없다."), true);
                return;
            }
            var row = entry.Row;
            Close();
            EClass.core.actionsNextFrame.Add(() => Plugin.Guard("use " + row.alias, () => Perform(row)));
        }

        internal static void Perform(SourceElement.Row row) {
            var act = ACT.Create(row);
            if (act == null) { Plugin.Warn("No act for " + row.alias); return; }
            bool onSelf = act.TargetType.CanSelectSelf && (!EClass._zone.IsRegion || !act.LocalAct);
            Plugin.Note("Use " + row.alias + (onSelf ? " on self" : " with a target"));
            if (onSelf) ButtonAbility.TryUse(act);
            else {
                EClass.player.SetCurrentHotItem(new HotItemAct(row));
                SE.SelectHotitem();
            }
        }

        internal void ToggleFavorite() {
            var entry = Find(selected);
            if (entry == null) return;
            var favorites = EClass.player.favAbility;
            bool added = !favorites.Remove(entry.Element.id);
            if (added) favorites.Add(entry.Element.id);
            SE.Tab();
            LayerAbility.Redraw();
            Say(added ? Tr.T("{0}: 즐겨찾기에 넣었다.", entry.Name) : Tr.T("{0}: 즐겨찾기에서 뺐다.", entry.Name), false);
            Redraw(false);
        }

        internal Belt.Result PutOnBelt(int slot) {
            var entry = Find(selected);
            if (entry == null) { SE.BeepSmall(); return Belt.Result.NoSlot; }
            var result = Belt.Toggle(entry.Alias, slot);
            string key = ((slot + 1) % 10).ToString();
            switch (result) {
                case Belt.Result.Placed: SE.Equip(); Say(Tr.T("{0}: 단축바 {1}번에 넣었다.", entry.Name, key), false); break;
                case Belt.Result.Cleared: SE.Click(); Say(Tr.T("단축바 {0}번을 비웠다.", key), false); break;
                case Belt.Result.Tool: SE.BeepSmall(); Say(Tr.T("단축바 {0}번에는 도구가 있다.", key), true); break;
                default: SE.BeepSmall(); Say(Tr.T("단축바에 {0}번 칸이 없다.", key), true); break;
            }
            Redraw(false);
            return result;
        }
    }
}
