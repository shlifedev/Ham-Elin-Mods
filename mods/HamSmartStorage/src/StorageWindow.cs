using System;
using System.Collections.Generic;
using System.Linq;
using HamShared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamSmartStorage {
    internal enum PopoverKind { None, Status, Effect, Sort }

    // Modern, luminous grid-only unified storage window (~10% scaled native logical layout):
    // - Header shows the active scope/container icon and name (inline-editable for live containers),
    //   a compact visual capacity gauge bar badge, context actions, a settings gear button opening
    //   Smart Storage in the shared HamOptions window, and a close button (no bottom footer bar)
    // - Left sidebar rows reveal a gear icon on hover opening Elin's native container config menu
    // - 'All' view divides items into labeled per-container sections with direct drag-drop targeting
    //   and inline config gear buttons, virtualized cleanly via heterogeneous layout bands
    // - Draggable header bar and 4-corner / 4-edge resizing with persisted bounds and dynamic columns
    // - Horizontally grouped multi-select popovers for Status and Effect plus a matching Sort popover
    // - Vanilla-compatible Shift focus/sweep (respecting distribution rules when a container or
    //   category is selected), native DragItemCard drag-and-drop, Ctrl+click split and Alt+click drop
    internal sealed class StorageWindow : ELayer {
        internal static StorageWindow Instance;
        static int rightClickConsumedFrame = -1;
        static int dragEndedFrame = -1;
        static Vector3 dragStartPos;
        static bool usedDragSpecial;
        static bool refreshQueued;

        static string lastNode = "all";
        static string lastQuery = "";
        static readonly HashSet<string> selectedCategories = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<StatusFilter> selectedStatuses = new HashSet<StatusFilter>();
        static readonly HashSet<int> selectedEffects = new HashSet<int>();
        static bool matchAllStatuses;
        static bool matchAllEffects;
        static SortKind lastSort = SortKind.Category;
        static bool lastDescending;
        static float sideScrollY;
        static List<string> favorites;

        const int DefaultColumns = 12;
        const int DefaultRows = 10;
        // Nine columns is the narrowest window whose toolbar still holds the search box beside the four
        // buttons and Reset. At six the box lay under the Status button.
        const int MinColumns = 9;
        const int MinRows = 5;
        const float HeaderHeight = 42f;
        const float SideWidth = 198f;
        const float BodyPadX = 11f;
        const float BodyPadTop = 9f;
        const float BodyPadBottom = 10f;
        const float ToolbarHeight = 28f;
        const float WellPad = 6f;
        const float CellGap = 2f;
        const float BarGap = 6f;
        const float SideRowHeight = 26f;
        const float SideIconSize = 22f;
        const float SectionHeadHeight = 25f;
        const float SectionTitleLeft = 29f;
        const float TitleLeft = 41f;
        const float SectionHeadGap = 3f;
        const float SectionEmptyHeight = 26f;
        const float SectionGap = 11f;

        enum BandKind { SectionHeader, SlotRow, EmptyDrop }

        sealed class GridBand {
            internal BandKind Kind;
            internal float Y;
            internal float Height;
            internal StorageBox Box;
            internal int GroupOffset;
            internal int Count;
            internal int MatchCount;
        }

        struct SectionSpan {
            internal StorageBox Box;
            internal float TopY;
            internal float BottomY;
        }

        sealed class SlotRefs : MonoBehaviour {
            internal ButtonGrid Btn;
            internal Image Rim;
            internal RectTransform Bundle;
            internal Text BundleText;
        }

        sealed class SectionHeadRefs : MonoBehaviour {
            internal Image Bg;
            internal Image Icon;
            internal Text Title;
            internal RectTransform RuleRect;
            internal Image RuleImg;
            internal Text Cap;
            internal Button GearBtn;
            internal RowEvents Events;
        }

        sealed class EmptyDropRefs : MonoBehaviour {
            internal Image Bg;
            internal Image Rim;
            internal Text Label;
        }

        internal static void ConsumeRightClick() { rightClickConsumedFrame = Time.frameCount; }

        internal static void OnGlobalEndDrag() {
            dragEndedFrame = Time.frameCount;
            usedDragSpecial = false;
            if (Instance) {
                Instance.snapshotDirty = true;
                Instance.SetHoveredDropBox(null, null);
                Instance.SetHoveredSectionBox(null);
            }
            ScheduleRefresh(true);
        }

        static bool refreshFastOnly = true;

        internal static void ScheduleRefresh(bool transferOnly = false) {
            if (!transferOnly) refreshFastOnly = false;
            if (refreshQueued) return;
            refreshQueued = true;
            if (!EClass.core) { refreshQueued = false; return; }
            EClass.core.actionsNextFrame.Add(() => {
                bool fast = refreshFastOnly;
                refreshFastOnly = true;
                refreshQueued = false;
                if (!Instance) return;
                if (EClass.ui && EClass.ui.IsDragging) return;
                if (Instance.shiftPendingReload && (Input.GetMouseButton(0) || Input.GetMouseButton(1))) return;
                Plugin.Guard("post-transfer refresh", () => {
                    Instance.SweepDragPark();
                    LayerInventory.SetDirtyAll();
                    WidgetCurrentTool.dirty = true;
                    if (fast) Instance.ReloadAfterTransfer();
                    else Instance.ReloadAll();
                });
            });
        }

        internal static void ReopenIfOpen() {
            if (!Instance) return;
            Instance.Close();
            Open();
        }

        internal static List<string> Favorites {
            get {
                if (favorites == null) {
                    string raw = Plugin.Instance ? Plugin.Instance.Favorites.Value : "";
                    favorites = new List<string>((raw ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                }
                return favorites;
            }
        }

        internal static void ToggleFavorite(string key) {
            if (!Favorites.Remove(key)) Favorites.Add(key);
            if (Plugin.Instance) Plugin.Instance.Favorites.Value = string.Join(",", Favorites);
        }

        internal static void ClearFavorites() {
            favorites = new List<string>();
            if (Plugin.Instance) Plugin.Instance.Favorites.Value = "";
            if (Instance) Instance.RebuildSidebar();
        }

        internal static void Toggle() {
            if (Instance) { Instance.Close(); return; }
            Open();
        }

        internal static bool Open() {
            if (Instance) { Instance.ReloadAll(); return true; }
            if (!CanOpen()) return false;
            Ui.Load();
            var go = new GameObject("HamSmartStorageWindow", typeof(RectTransform));
            go.SetActive(false);
            go.layer = EClass.ui.gameObject.layer;
            var layer = go.AddComponent<StorageWindow>();
            layer.option = new Option { canClose = true, allowInventoryInteraction = true };
            var sounds = HamOptionsUi.OptionSource;
            if (sounds != null) {
                layer.option.soundActivate = sounds.soundActivate;
                layer.option.soundDeactivate = sounds.soundDeactivate;
            }
            layer.onKill = new UnityEngine.Events.UnityEvent();
            EClass.ui.AddLayer(layer);
            return Instance != null;
        }

        // For the test step: what keeps the window from opening right now.
        internal static string OpenBlocker() {
            var core = EClass.core;
            if (!core || !core.IsGameStarted || EClass.game == null || EClass.pc == null) return "no game";
            if (EClass.game.isLoading) return "game is loading";
            if (EClass._zone == null || EClass._zone.IsRegion) return "no local map";
            var ui = EClass.ui;
            if (!ui) return "no ui";
            if (ui.contextMenu.isActive) return "a context menu is open";
            if (ui.IsDragging) return "a drag is in progress";
            if (LayerDrama.Instance) return "a conversation is open";
            return "nothing";
        }

        static bool CanOpen() {
            var core = EClass.core;
            if (!core || !core.IsGameStarted || EClass.game == null || EClass.game.isLoading || EClass.pc == null) return false;
            if (EClass._zone == null || EClass._zone.IsRegion) {
                SE.Beep();
                return false;
            }
            var ui = EClass.ui;
            return ui && !ui.contextMenu.isActive && !ui.IsDragging && !LayerDrama.Instance;
        }

        // Data state
        internal bool IsLive { get; private set; }
        internal bool IsLiveDirect => IsLive && selectedSnapshot == null && !Plugin.ReadOnly;
        internal bool HasStrictShiftFilter => selectedBox != null || selectedCategories.Count > 0;
        internal bool IsSectionedView => IsLive && selectedSnapshot == null && selectedBox == null && selectedCategories.Count == 0;
        internal bool HasOpenPopover => openPopover != PopoverKind.None;
        internal PopoverKind OpenPopoverKind => openPopover;
        internal string ActiveNode => lastNode;
        internal string HeaderTitleText => titleLabel ? titleLabel.text : "";
        internal float CellSize => cellSize;
        internal int GridColumns => gridColumns;
        internal int SectionCount => sectionSpans.Count;
        internal float CurrentWidth => windowWidth;
        internal float CurrentHeight => windowHeight;
        internal int SelectedCategoryCount => selectedCategories.Count;
        internal int SelectedStatusCount => selectedStatuses.Count;
        internal int SelectedEffectCount => selectedEffects.Count;
        internal string SearchText => appliedQuery;
        internal List<StorageBox> Boxes { get; private set; } = new List<StorageBox>();
        internal List<StorageEntry> ScopeEntries { get; private set; } = new List<StorageEntry>();
        internal List<StorageEntry> VisibleEntries { get; private set; } = new List<StorageEntry>();
        internal List<StorageGroup> VisibleGroups { get; private set; } = new List<StorageGroup>();
        internal List<StorageCategory> ScopeCategories { get; private set; } = new List<StorageCategory>();
        List<EffectOption> effects = new List<EffectOption>();
        bool effectsDirty = true;
        internal List<EffectOption> Effects {
            get {
                if (effectsDirty) {
                    effects = StorageData.BuildEffects(ScopeEntries);
                    effectsDirty = false;
                }
                return effects;
            }
        }
        internal List<ZoneSnapshot> OtherSnapshots { get; private set; } = new List<ZoneSnapshot>();

        List<StorageEntry> allLiveEntries = new List<StorageEntry>();
        List<StorageCategory> allLiveCategories = new List<StorageCategory>();
        readonly List<GridBand> bands = new List<GridBand>();
        readonly List<SectionSpan> sectionSpans = new List<SectionSpan>();
        readonly Dictionary<string, StorageBoxInvOwner> boxOwners = new Dictionary<string, StorageBoxInvOwner>(StringComparer.Ordinal);
        readonly Dictionary<string, RowEvents> sideBoxRows = new Dictionary<string, RowEvents>(StringComparer.Ordinal);
        readonly HashSet<Thing> shiftMovedThings = new HashSet<Thing>();
        readonly List<int> effectDisplayOrder = new List<int>();
        readonly List<int> recycleBandIds = new List<int>();
        readonly List<GameObject> activeBagRejectMarks = new List<GameObject>();
        readonly HashSet<GameObject> createdBagRejectMarks = new HashSet<GameObject>();
        bool bagRejectMarksShown;
        int bagRejectMarksVersion;
        int lastBagRejectMarksVersion = -1;
        int lastBagRejectFrame = -100;
        bool shiftPendingReload;
        bool snapshotDirty;
        string pendingScrollBoxKey;
        int shiftReceiveFrame = -10;
        StorageBox shiftReceiveBox;
        StorageBox shiftPreviewBox;
        StorageBox shiftPreviewOverride;
        StorageBox shiftDestRenderedBox;
        bool shiftDestRenderedShown;
        float shiftDestRenderedWidth;
        Zone lastScanZone;
        int lastScanPcX = int.MinValue;
        int lastScanPcZ = int.MinValue;
        RowEvents shiftPreviewRow;
        Thing shiftCacheThing;
        StorageBox shiftCacheBox;
        StorageBox selectedBox;
        ZoneSnapshot selectedSnapshot;
        StorageBox hoveredDropBox;
        RowEvents hoveredDropRow;
        StorageBox hoveredSectionBox;
        string expandedGroupKey;
        string flashText;
        Color flashColor = Ui.Good;
        float flashUntil;
        float totalContentHeight;

        // Rename state
        bool renaming;
        bool renameCancelled;

        // Popover state
        PopoverKind openPopover = PopoverKind.None;
        string effectSearchQuery = "";
        string appliedEffectQuery = "";
        string popoverSearchTyped;
        float popoverScrollY;
        int activeEffectCols = 1;
        RectTransform popoverLayer, popoverCard, popoverListContent, popoverListViewport;
        ImeSafeInputField popoverSearchField;
        GameObject popoverSearchClear;
        Text popoverCountLabel;
        Button popoverClearBtn;
        Text popoverClearLabel;
        bool settingPopoverSearch;

        // Dimensions & UI nodes
        float cellSize = 40f, cellPitch = 42f;
        int gridColumns = DefaultColumns;
        int lastPoolColumns = DefaultColumns;
        float gridW, rightX, rightWidth, windowWidth, windowHeight;
        RectTransform rootRect, windowRect, sideContent, sideViewport, dragPark;
        RectTransform headerRect, titleBtnRect, renameRoot, actionBar, toolbarRect, searchRoot;
        RectTransform gaugeRoot, gaugeBarTrack, gaugeBarFill, filterBadgeRoot, toastRoot, shiftDestRoot;
        RectTransform groupStrip, stripScrollHost, groupStripContent, mainWell, mainScrollHost, mainViewport, mainContent;
        Image headerBg, windowRim, headerSep, emblemIcon, titleHoverBg, titlePencil;
        Image gaugeBarFillImg, toastBg, toastRim, shiftDestIcon;
        Image mainWellRim, mainWellShiftGlow, sectionFocusRim, searchRim, searchGlyph;
        TitleClickTrigger titleTrigger;
        ScrollRect mainScroll;
        Text titleLabel, gaugePrimary, gaugeSecondary, filterBadgeLabel, emptyLabel, stripTitle, toastLabel, shiftDestLabel;
        ImeSafeInputField renameField, searchField;
        GameObject clearSearchBtn;
        Button statusBtn, effectBtn, sortBtn, groupBtn, resetBtn;
        Text statusBtnLabel, effectBtnLabel, sortBtnLabel, groupBtnLabel, resetBtnLabel;
        Image statusBtnRim, effectBtnRim, sortBtnRim, groupBtnRim, resetBtnRim;
        Image statusChevron, effectChevron, sortChevron;
        bool settingSearch;
        bool searchWasFocused;
        bool anyFieldWasFocused;
        bool refreshImeOnFocus;
        int inputEndFrame = -1;
        int escConsumedFrame = -1;
        string searchTyped;
        string appliedQuery = "";
        float stripCloseWidth = 50f;
        float actionBarWidth;

        // Virtualized band pools
        readonly List<RectTransform> slotRowPool = new List<RectTransform>();
        readonly List<RectTransform> sectionHeadPool = new List<RectTransform>();
        readonly List<RectTransform> emptyDropPool = new List<RectTransform>();
        readonly Dictionary<int, RectTransform> activeBands = new Dictionary<int, RectTransform>();

        public override void OnAfterAddLayer() {
            base.OnAfterAddLayer();
            Instance = this;
            Plugin.Guard("build storage window", () => {
                BuildFrame();
                ReloadAll(false);
            });
        }

        public override void OnKill() {
            ClosePopover();
            if (renaming) FinishRename(true);
            if (EClass.ui && EClass.ui.currentDrag is DragItemCard active && IsOwnDrag(active)) {
                EClass.ui.EndDrag(true);
            }
            LayerInventory.highlightInv = null;
            Ui.HideTooltip();
            SetHoveredDropBox(null, null);
            hoveredSectionBox = null;
            shiftReceiveBox = null;
            shiftPreviewBox = null;
            shiftPreviewOverride = null;
            shiftDestRenderedBox = null;
            shiftDestRenderedShown = false;
            pendingScrollBoxKey = null;
            shiftPreviewRow = null;
            shiftCacheThing = null;
            shiftCacheBox = null;
            sideBoxRows.Clear();
            shiftMovedThings.Clear();
            shiftPendingReload = false;
            ClearAllBandPools(true);
            ClearGridChildren(groupStripContent, true);
            ClearBagShiftRejectMarks(true);
            SweepDragPark();
            boxOwners.Clear();
            if (searchField && searchField.isFocused) {
                searchField.DeactivateInputField();
                ClearSelectedIf(searchField.gameObject);
            }
            if (anyFieldWasFocused) {
                anyFieldWasFocused = false;
                EInput.DisableIME();
            }
            if (Plugin.Instance && Plugin.Instance.ClearSearchOnClose.Value) {
                lastQuery = "";
                appliedQuery = "";
            }
            if (IsLive && snapshotDirty) {
                snapshotDirty = false;
                Plugin.Guard("close snapshot", Snapshots.CaptureCurrentZone);
            }
            if (Instance == this) Instance = null;
            base.OnKill();
        }

        void OnApplicationFocus(bool focus) {
            if (focus) refreshImeOnFocus = true;
        }

        static void ClearSelectedIf(GameObject go) {
            var sys = EventSystem.current;
            if (go && sys && !sys.alreadySelecting && sys.currentSelectedGameObject == go) {
                sys.SetSelectedGameObject(null);
            }
        }

        static string LiveFieldText(ImeSafeInputField field, string committed) {
            if (!field || !field.isFocused) return committed ?? "";
            string comp = Input.compositionString;
            if (string.IsNullOrEmpty(comp)) return committed ?? "";
            string baseText = field.text ?? "";
            int pos = field.RawCaretPosition;
            return baseText.Substring(0, pos) + comp + baseText.Substring(pos);
        }

        public override bool OnBack() {
            if (!Layer.rightClicked) {
                if (Time.frameCount == escConsumedFrame || Time.frameCount == inputEndFrame) return true;
                if (renaming) {
                    renameCancelled = true;
                    FinishRename(true);
                    escConsumedFrame = Time.frameCount;
                    return true;
                }
                if (popoverSearchField && popoverSearchField.isFocused) {
                    popoverSearchField.DeactivateInputField();
                    ClearSelectedIf(popoverSearchField.gameObject);
                    escConsumedFrame = Time.frameCount;
                    return true;
                }
                if (HasOpenPopover) {
                    ClosePopover();
                    escConsumedFrame = Time.frameCount;
                    return true;
                }
                if (searchField && searchField.isFocused) {
                    searchField.DeactivateInputField();
                    ClearSelectedIf(searchField.gameObject);
                    escConsumedFrame = Time.frameCount;
                    return true;
                }
            }
            return base.OnBack();
        }

        public override void OnRightClick() {
            if (renaming) { FinishRename(true); return; }
            if (HasOpenPopover) { ClosePopover(); return; }
            if (Time.frameCount == rightClickConsumedFrame || Time.frameCount == dragEndedFrame || UIContextMenu.Current) return;
            if (EClass.ui && EClass.ui.IsDragging) return;
            if (InputModuleEX.GetComponentOf<ButtonGrid>() != null) return;
            // The game closes a window when the right button goes down, and a row opens its menu
            // when the button comes up: over such a row the press belongs to the row.
            var row = InputModuleEX.GetComponentOf<RowEvents>();
            if (row && row.OnRightClick != null) return;
            base.OnRightClick();
        }

        void Update() {
            if (flashText != null && Time.unscaledTime >= flashUntil) {
                flashText = null;
                UpdateToast();
            }

            bool focused = searchField && searchField.isFocused;
            if (focused != searchWasFocused) {
                searchWasFocused = focused;
                if (searchRim) searchRim.color = focused ? Ui.Accent : Ui.InputRim;
                if (searchGlyph) searchGlyph.color = focused ? Ui.Accent : Ui.TextSubtle;
            }

            // Elin's Core.OnApplicationFocus calls EInput.DisableIME() after Alt-Tab and context menus
            // call it on close, which leaves Korean/CJK IME off while an InputField is still focused.
            bool anyFieldFocused = focused
                || (renameField && renameField.isFocused)
                || (popoverSearchField && popoverSearchField.isFocused);
            if (refreshImeOnFocus) {
                refreshImeOnFocus = false;
                if (anyFieldFocused) {
                    EInput.ToggleIME(false);
                    EInput.ToggleIME(true);
                }
            }
            if (anyFieldFocused) {
                if (Input.imeCompositionMode != IMECompositionMode.On) EInput.ToggleIME(true);
            } else if (anyFieldWasFocused) {
                EInput.DisableIME();
            }
            anyFieldWasFocused = anyFieldFocused;

            // Reflect in-progress IME composition (e.g. Korean syllables and chosung) before commit.
            string liveQuery = LiveFieldText(searchField, lastQuery);
            if (!string.Equals(liveQuery, appliedQuery, StringComparison.Ordinal)) {
                appliedQuery = liveQuery;
                if (clearSearchBtn) clearSearchBtn.SetActive(!string.IsNullOrEmpty(appliedQuery));
                LayoutToolbar();
                ApplyFilterAndRender(true);
            }
            if (openPopover == PopoverKind.Effect) {
                string liveEff = LiveFieldText(popoverSearchField, effectSearchQuery);
                if (!string.Equals(liveEff, appliedEffectQuery, StringComparison.Ordinal)) {
                    appliedEffectQuery = liveEff;
                    popoverScrollY = 0f;
                    if (popoverSearchClear) popoverSearchClear.SetActive(!string.IsNullOrEmpty(appliedEffectQuery));
                    RebuildPopoverBody();
                }
            }

            if (Input.GetKeyDown(KeyCode.Escape) && Time.frameCount != escConsumedFrame && Time.frameCount != inputEndFrame
                && string.IsNullOrEmpty(Input.compositionString)) {
                if (renaming) {
                    renameCancelled = true;
                    FinishRename(true);
                    escConsumedFrame = Time.frameCount;
                    EInput.Consume();
                    return;
                }
                if (popoverSearchField && popoverSearchField.isFocused) {
                    popoverSearchField.DeactivateInputField();
                    ClearSelectedIf(popoverSearchField.gameObject);
                    escConsumedFrame = Time.frameCount;
                    EInput.Consume();
                    return;
                }
                if (HasOpenPopover) {
                    ClosePopover();
                    escConsumedFrame = Time.frameCount;
                    EInput.Consume();
                    return;
                }
                if (focused) {
                    searchField.DeactivateInputField();
                    ClearSelectedIf(searchField.gameObject);
                    escConsumedFrame = Time.frameCount;
                    EInput.Consume();
                    return;
                }
            }

            var sys = EventSystem.current;
            var sel = sys ? sys.currentSelectedGameObject : null;
            bool keepFocus = (searchField && sel == searchField.gameObject)
                || (renameField && sel == renameField.gameObject)
                || (popoverSearchField && sel == popoverSearchField.gameObject);
            if (sel && sel.transform.IsChildOf(transform) && !keepFocus && !Input.GetMouseButton(0) && !sys.alreadySelecting) {
                sys.SetSelectedGameObject(null);
            }

            // Support hold-drag-and-release over UI alongside Elin's native click-pick-click-drop.
            if (Input.GetMouseButtonUp(0) && !Input.GetMouseButton(1) && !usedDragSpecial
                && EClass.ui && EClass.ui.currentDrag is DragItemCard activeDrag && IsOwnDrag(activeDrag)
                && EClass.ui.dragDuration >= .12f && Vector2.Distance(Input.mousePosition, dragStartPos) >= 14f
                && EClass.ui.isPointerOverUI && InputModuleEX.GetComponentOf<ButtonHotItem>() == null) {
                Plugin.Guard("release drop", () => EClass.ui.EndDrag(false));
            }

            // Mirror vanilla Shift target highlight when hovering a Smart Storage slot or external player bag slot.
            if (EInput.isShiftDown && IsLiveDirect && !HasOpenPopover && EClass.ui && !EClass.ui.IsDragging) {
                var hoveredBtn = InputModuleEX.GetComponentOf<ButtonGrid>();
                if (hoveredBtn && hoveredBtn.invOwner is StorageBoxInvOwner boxInv && hoveredBtn.card != null) {
                    LayerInventory.highlightInv = boxInv.FindShiftDest(hoveredBtn.card.Thing);
                } else if (hoveredBtn && hoveredBtn.invOwner != null && IsExternalBagShiftItem(hoveredBtn.invOwner, hoveredBtn, false)) {
                    var t = hoveredBtn.card.Thing;
                    StorageBox target;
                    if (ReferenceEquals(t, shiftCacheThing)) {
                        target = shiftCacheBox;
                    } else {
                        target = ResolveExternalBagShiftTarget(hoveredBtn.invOwner, hoveredBtn, false);
                        shiftCacheThing = t;
                        shiftCacheBox = target;
                    }
                    if (target != null) {
                        LayerInventory.highlightInv = null;
                        MarkShiftReceiveHighlight(target);
                    }
                }
            }

            bool shiftActive = shiftPreviewOverride != null
                || (IsLiveDirect && EInput.isShiftDown && !HasOpenPopover && EClass.ui && !EClass.ui.IsDragging && Time.frameCount <= shiftReceiveFrame + 1);
            StorageBox desiredPreview = shiftPreviewOverride ?? (shiftActive ? shiftReceiveBox : null);
            SetShiftPreviewBox(desiredPreview);
            UpdateMainWellShiftGlow(shiftActive);
            bool shiftKeyHeld = EInput.isShiftDown || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool wantBagRejectMarks = IsLiveDirect && !HasOpenPopover && EClass.ui && !EClass.ui.IsDragging && (shiftKeyHeld || shiftPreviewOverride != null);
            UpdateBagShiftRejectMarks(wantBagRejectMarks);

            if (shiftPendingReload && !Input.GetMouseButton(0) && !Input.GetMouseButton(1)) {
                shiftPendingReload = false;
                shiftMovedThings.Clear();
                Plugin.Guard("post-sweep reload", () => {
                    LayerInventory.SetDirtyAll();
                    WidgetCurrentTool.dirty = true;
                    ReloadAfterTransfer();
                });
            }

            if (IsLive && (EClass._zone == null || !StorageData.IsLiveZone())) {
                ReloadAll();
            }
        }

        internal void MarkShiftReceiveHighlight(StorageBox target = null) {
            shiftReceiveFrame = Time.frameCount;
            shiftReceiveBox = target;
        }

        StorageBox ActiveFocusedSection => hoveredSectionBox ?? (IsSectionedView ? shiftPreviewBox : null);

        static bool SameBox(StorageBox a, StorageBox b) {
            if (ReferenceEquals(a, b)) return a != null;
            return a != null && b != null && string.Equals(a.Key, b.Key, StringComparison.Ordinal);
        }

        bool TryFindSectionSpan(StorageBox box, out SectionSpan found) {
            found = default(SectionSpan);
            if (box == null) return false;
            for (int i = 0; i < sectionSpans.Count; i++) {
                if (SameBox(sectionSpans[i].Box, box)) {
                    found = sectionSpans[i];
                    return true;
                }
            }
            return false;
        }

        // Marks the container an item of the bag would go to with Shift: its row on the left, the rim of
        // its section, and the strip under the grid when that section is out of view. Neither list
        // scrolls to it. They did once, and the user reported it as a bug: the grid ran off under the
        // pointer whenever Shift was held over the bag, and nobody had asked it to.
        void SetShiftPreviewBox(StorageBox box) {
            bool changed = !SameBox(shiftPreviewBox, box) && !(shiftPreviewBox == null && box == null);
            StorageBox nextBox = box;
            RowEvents nextRow = (nextBox != null && selectedBox == null && sideBoxRows.TryGetValue(nextBox.Key, out var r)) ? r : null;
            if (!changed && ReferenceEquals(shiftPreviewRow, nextRow)) return;

            if (shiftPreviewRow && shiftPreviewRow != hoveredDropRow && shiftPreviewRow != nextRow) {
                shiftPreviewRow.SetDropHighlight(false);
            }
            shiftPreviewBox = nextBox;
            shiftPreviewRow = nextRow;
            if (shiftPreviewRow) shiftPreviewRow.SetDropHighlight(true);
            RefreshSectionHighlights();
            UpdateShiftDestPill();
        }

        void RefreshSectionHighlights() {
            var focused = ActiveFocusedSection;
            foreach (var pair in activeBands) {
                if (pair.Key < 0 || pair.Key >= bands.Count) continue;
                var band = bands[pair.Key];
                bool lit = focused != null && SameBox(band.Box, focused);
                if (band.Kind == BandKind.SectionHeader) ApplySectionHeaderHighlight(pair.Value, band.Box, lit);
                else if (band.Kind == BandKind.EmptyDrop) ApplyEmptyDropHighlight(pair.Value, lit);
            }
            UpdateSectionFocusRim(focused);
        }

        bool UpdateSectionFocusRim(StorageBox focused) {
            if (!sectionFocusRim) return false;
            if (!IsSectionedView || focused == null || !TryFindSectionSpan(focused, out var sp)) {
                if (sectionFocusRim.enabled) sectionFocusRim.enabled = false;
                return false;
            }
            Ui.TopLeft(sectionFocusRim.rectTransform, 0f, sp.TopY, gridW, sp.BottomY - sp.TopY);
            if (!sectionFocusRim.enabled) sectionFocusRim.enabled = true;
            sectionFocusRim.transform.SetAsLastSibling();
            return true;
        }

        void UpdateMainWellShiftGlow(bool shiftActive) {
            if (!mainWellShiftGlow) return;
            bool sectionFocused = IsSectionedView && shiftPreviewBox != null && TryFindSectionSpan(shiftPreviewBox, out _);
            bool glow = shiftActive && !sectionFocused;
            if (mainWellShiftGlow.enabled != glow) mainWellShiftGlow.enabled = glow;
        }

        bool IsSectionVisibleInViewport(StorageBox box) {
            if (!IsSectionedView || box == null || !mainContent || !mainViewport) return false;
            if (!TryFindSectionSpan(box, out var sp)) return false;
            float curY = mainContent.anchoredPosition.y;
            float viewH = mainViewport.rect.height;
            return sp.TopY >= curY - 4f && sp.TopY + SectionHeadHeight <= curY + viewH + 4f;
        }

        void UpdateShiftDestPill() {
            if (!shiftDestRoot) return;
            bool show = selectedBox == null && shiftPreviewBox != null
                && !IsSectionVisibleInViewport(shiftPreviewBox)
                && (!EClass.ui || !EClass.ui.IsDragging);
            if (show == shiftDestRenderedShown && (!show || (SameBox(shiftDestRenderedBox, shiftPreviewBox) && Mathf.Abs(shiftDestRenderedWidth - rightWidth) < 1f))) return;
            shiftDestRenderedShown = show;
            shiftDestRenderedBox = show ? shiftPreviewBox : null;
            shiftDestRenderedWidth = rightWidth;
            shiftDestRoot.gameObject.SetActive(show);
            if (show) {
                Ui.DrawThingIcon(shiftDestIcon, shiftPreviewBox.Owner);
                shiftDestLabel.fontSize = 11;
                // The words the drag hint uses. An arrow glyph stood here before and read as a stray dash.
                shiftDestLabel.text = StorageText.T("{0}에 넣기", (shiftPreviewBox.Name ?? "").Replace('·', '/'));
                float maxW = Mathf.Max(120f, rightWidth - 28f);
                HamOptionsUi.Fit(shiftDestLabel, maxW - 42f, 9);
                float w = Mathf.Clamp(Mathf.Ceil(shiftDestLabel.preferredWidth) + 42f, 84f, maxW);
                shiftDestRoot.sizeDelta = new Vector2(w, 24f);
                shiftDestRoot.SetAsLastSibling();
            }
            if (toastRoot) {
                toastRoot.anchoredPosition = new Vector2(0f, show ? 36f : 8f);
            }
        }

        // Scrolls the All-view grid to bring a deposited container section into view (only after an actual deposit,
        // never on Shift hover). Keeps current scroll when the section already covers the viewport or shows its header and first row.
        bool ScrollToSection(string boxKey) {
            if (!IsSectionedView || string.IsNullOrEmpty(boxKey) || !mainContent || !mainViewport) return false;
            int foundIdx = -1;
            for (int i = 0; i < sectionSpans.Count; i++) {
                var b = sectionSpans[i].Box;
                if (b != null && string.Equals(b.Key, boxKey, StringComparison.Ordinal)) {
                    foundIdx = i;
                    break;
                }
            }
            if (foundIdx < 0) return false;
            var sp = sectionSpans[foundIdx];
            float viewH = mainViewport.rect.height > 40f
                ? mainViewport.rect.height
                : (DefaultRows * cellSize + (DefaultRows - 1) * CellGap);
            float curY = mainContent.anchoredPosition.y;
            bool coversViewport = sp.TopY <= curY + 2f && sp.BottomY >= curY + viewH - 2f;
            bool fitsFully = sp.TopY >= curY - 2f && sp.BottomY <= curY + viewH + 2f;
            float headPlusFirstRow = Mathf.Min(sp.BottomY, sp.TopY + SectionHeadHeight + SectionHeadGap + cellSize);
            bool headerAndRowVisible = sp.TopY >= curY - 2f && headPlusFirstRow <= curY + viewH + 2f;
            if (coversViewport || fitsFully || headerAndRowVisible) return false;
            float limit = Mathf.Max(0f, totalContentHeight - viewH);
            float targetY = Mathf.Clamp(sp.TopY, 0f, limit);
            mainContent.anchoredPosition = new Vector2(0f, targetY);
            return true;
        }

        internal bool IsBoxSectionVisibleForTest(string boxKey) {
            if (!IsSectionedView || string.IsNullOrEmpty(boxKey)) return false;
            for (int i = 0; i < sectionSpans.Count; i++) {
                var b = sectionSpans[i].Box;
                if (b != null && string.Equals(b.Key, boxKey, StringComparison.Ordinal)) {
                    return IsSectionVisibleInViewport(b);
                }
            }
            return false;
        }

        void UpdateBagShiftRejectMarks(bool wantMarks) {
            if (!wantMarks) {
                if (bagRejectMarksShown) ClearBagShiftRejectMarks(false);
                return;
            }
            if (bagRejectMarksShown && bagRejectMarksVersion == lastBagRejectMarksVersion && Time.frameCount - lastBagRejectFrame < 10) return;

            ClearBagShiftRejectMarks(false);
            bagRejectMarksShown = true;
            lastBagRejectMarksVersion = bagRejectMarksVersion;
            lastBagRejectFrame = Time.frameCount;

            if (LayerInventory.listInv == null) return;
            for (int li = 0; li < LayerInventory.listInv.Count; li++) {
                var layer = LayerInventory.listInv[li];
                if (!layer || !layer.gameObject.activeInHierarchy || layer.invs == null) continue;
                for (int ii = 0; ii < layer.invs.Count; ii++) {
                    var inv = layer.invs[ii];
                    if (!inv || !inv.gameObject.activeInHierarchy || inv.owner == null || inv.owner.owner == null) continue;
                    if (!inv.owner.owner.IsPC || inv.owner is InvOwnerHotbar || inv.owner is InvOwnerEquip) continue;
                    if (inv.list == null || inv.list.buttons == null) continue;
                    var buttons = inv.list.buttons;
                    for (int bi = 0; bi < buttons.Count; bi++) {
                        var btn = buttons[bi].component as ButtonGrid;
                        if (!btn || !btn.gameObject.activeInHierarchy || btn.card == null) continue;
                        var t = btn.card.Thing;
                        if (t == null || t.isDestroyed || t.Num <= 0) continue;
                        if (ResolveShiftDepositTarget(t) != null) continue;
                        var mark = GetOrCreateBagRejectMark(btn.transform);
                        if (mark) {
                            mark.SetActive(true);
                            mark.transform.SetAsLastSibling();
                            activeBagRejectMarks.Add(mark);
                        }
                    }
                }
            }
        }

        GameObject GetOrCreateBagRejectMark(Transform slot) {
            if (!slot) return null;
            var existing = slot.Find("HamShiftReject");
            if (existing) {
                createdBagRejectMarks.Add(existing.gameObject);
                return existing.gameObject;
            }
            var wash = Ui.Box(slot, "HamShiftReject", new Color(.58f, .16f, .16f, .19f), Ui.Rect4);
            Ui.Inset(wash.rectTransform, 1f, 1f, 1f, 1f);
            Ui.Rim(wash.rectTransform, "Rim", new Color(.82f, .34f, .32f, .52f), Ui.Border4);
            createdBagRejectMarks.Add(wash.gameObject);
            return wash.gameObject;
        }

        void ClearBagShiftRejectMarks(bool destroy) {
            for (int i = 0; i < activeBagRejectMarks.Count; i++) {
                var go = activeBagRejectMarks[i];
                if (go) go.SetActive(false);
            }
            activeBagRejectMarks.Clear();
            bagRejectMarksShown = false;
            if (destroy) {
                foreach (var go in createdBagRejectMarks) {
                    if (go) Destroy(go);
                }
                createdBagRejectMarks.Clear();
            }
        }

        internal string SetShiftPreviewForTest(Thing thing) {
            if (thing == null) {
                shiftPreviewOverride = null;
                shiftReceiveBox = null;
                shiftReceiveFrame = -10;
                SetShiftPreviewBox(null);
                UpdateMainWellShiftGlow(false);
                ClearBagShiftRejectMarks(false);
                return "preview=none";
            }
            var target = ResolveShiftDepositTarget(thing);
            shiftPreviewOverride = target;
            bagRejectMarksVersion++;
            SetShiftPreviewBox(target);
            UpdateMainWellShiftGlow(target != null);
            UpdateBagShiftRejectMarks(IsLiveDirect && !HasOpenPopover && target != null);
            return target != null ? "preview=" + target.Name : "preview=none";
        }

        static bool IsOwnDrag(DragItemCard drag) {
            return drag != null && drag.from != null && drag.from.invOwner is StorageBoxInvOwner;
        }

        static bool IsActiveDragSlot(Transform slot) {
            return slot && EClass.ui && EClass.ui.currentDrag is DragItemCard d && d.button && d.button.transform == slot;
        }

        StorageBoxInvOwner GetBoxInvOwner(StorageBox box) {
            if (!boxOwners.TryGetValue(box.Key, out var inv) || !ReferenceEquals(inv.Box, box) || inv.owner != box.Owner || inv.Container != box.Backing) {
                inv = new StorageBoxInvOwner(box);
                boxOwners[box.Key] = inv;
            }
            return inv;
        }

        void ParkOrDestroySlot(Transform slot, bool forceDestroy) {
            if (!slot) return;
            if (!forceDestroy && IsActiveDragSlot(slot) && dragPark) {
                slot.SetParent(dragPark, false);
                return;
            }
            ResetSlot(slot);
            slot.SetParent(null, false);
            Destroy(slot.gameObject);
        }

        void SweepDragPark() {
            if (!dragPark) return;
            for (int i = dragPark.childCount - 1; i >= 0; i--) {
                var child = dragPark.GetChild(i);
                if (IsActiveDragSlot(child)) continue;
                ResetSlot(child);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }

        void SetHoveredDropBox(StorageBox box, RowEvents row) {
            if (box == null && row != null && hoveredDropRow != row) return;
            if (hoveredDropRow && hoveredDropRow != row && hoveredDropRow != shiftPreviewRow) hoveredDropRow.SetDropHighlight(false);
            hoveredDropBox = box;
            hoveredDropRow = box != null ? row : null;
            if (hoveredDropRow) hoveredDropRow.SetDropHighlight(true);
        }

        void SetHoveredSectionBox(StorageBox box) {
            if (ReferenceEquals(hoveredSectionBox, box)) return;
            hoveredSectionBox = box;
            RefreshSectionHighlights();
        }

        StorageBox HitTestSectionBox() {
            if (!IsSectionedView || !IsPointerInside(mainViewport) || !mainContent || sectionSpans.Count == 0) return null;
            var cam = EClass.ui.canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mainContent, Input.mousePosition, cam, out var local)) return null;
            float y = -local.y;
            for (int i = 0; i < sectionSpans.Count; i++) {
                var sp = sectionSpans[i];
                if (y >= sp.TopY - 2f && y <= sp.BottomY + 2f) return sp.Box != null && sp.Box.Ready ? sp.Box : null;
            }
            return null;
        }

        // ---- vanilla-compatible Shift transfer & bidirectional Drag & Drop ----

        internal bool HandleShiftWithdrawSlot(StorageBox box, ButtonGrid btn, bool rightMouse) {
            if (!IsLiveDirect || box == null || !box.Ready || !btn) return false;
            var thing = btn.card != null ? btn.card.Thing : null;
            if (thing == null || thing.isDestroyed || thing.Num <= 0) return false;
            if (!ReferenceEquals(thing.parent, box.Backing) || shiftMovedThings.Contains(thing)) return false;

            string label = thing.GetName(NameStyle.Full, 1);
            int movedNum = thing.Num;

            if (rightMouse) {
                if (!EClass.pc.things.GetDest(thing, true).IsValid) {
                    SE.Beep();
                    Flash(StorageText.T("가방에 빈 칸이 없다."), Ui.Bad);
                    return false;
                }
                EClass.pc.Pick(thing, false);
                StorageTransfer.MarkDirty(box.Backing);
            } else {
                var boxInv = btn.invOwner as StorageBoxInvOwner ?? GetBoxInvOwner(box);
                var dest = boxInv.FindShiftDest(thing);
                if (dest != null && dest.Container != null && (dest.Container.IsPC || !dest.IsWeightOver(thing))) {
                    thing.PlaySoundDrop(false);
                    if (dest.Container.things.CanStack(thing) != thing) dest.Container.things.TryStack(thing);
                    else dest.Container.AddThing(thing);
                    StorageTransfer.MarkDirty(box.Backing);
                    StorageTransfer.MarkDirty(dest.Container as Thing);
                } else {
                    if (!EClass.pc.things.GetDest(thing, true).IsValid) {
                        SE.Beep();
                        Flash(StorageText.T("가방에 빈 칸이 없다."), Ui.Bad);
                        return false;
                    }
                    thing.PlaySoundDrop(false);
                    EClass.pc.Pick(thing, false);
                    StorageTransfer.MarkDirty(box.Backing);
                }
            }

            shiftMovedThings.Add(thing);
            shiftPendingReload = true;
            snapshotDirty = true;
            BindEmptySlot(btn.transform);
            Flash(StorageText.T("{0} x{1} 꺼냄", label, movedNum), Ui.Good);
            return true;
        }

        internal bool IsExternalBagShiftItem(InvOwner inv, ButtonGrid b, bool rightMouse) {
            if (!EInput.isShiftDown && !rightMouse) return false;
            if (!IsLiveDirect || HasOpenPopover || !b || b.card == null || b.card.Thing == null) return false;
            return inv != null && inv.owner != null && inv.owner.IsPC && !(inv is InvOwnerHotbar);
        }

        internal StorageBox ResolveExternalBagShiftTarget(InvOwner inv, ButtonGrid b, bool rightMouse) {
            if (!IsExternalBagShiftItem(inv, b, rightMouse)) return null;
            var t = b.card.Thing;
            if (t == null || t.isDestroyed || t.c_isImportant) return null;
            if (!ReferenceEquals(t.parent, inv.Container)) return null;
            return ResolveShiftDepositTarget(t);
        }

        internal bool CanAcceptExternalBag(InvOwner inv, ButtonGrid b, bool rightMouse) {
            return ResolveExternalBagShiftTarget(inv, b, rightMouse) != null;
        }

        internal StorageBox ResolveShiftDepositTarget(Thing t) {
            if (!IsLiveDirect || t == null || t.isDestroyed || t.c_isImportant) return null;
            if (!StorageTransfer.CanMoveFromBag(t, false)) return null;
            if (selectedBox != null) {
                return selectedBox.Ready && StorageTransfer.CanBoxHold(selectedBox, t) && StorageTransfer.AcceptsByDistribution(selectedBox, t)
                    ? selectedBox : null;
            }
            if (selectedCategories.Count > 0) {
                string rootId = t.category != null ? t.category.GetRoot().id : null;
                if (string.IsNullOrEmpty(rootId) || !selectedCategories.Contains(rootId)) return null;
            }
            return StorageTransfer.PickDepositTarget(t, Boxes, true);
        }

        internal bool CanAcceptShiftThing(Thing t) {
            return ResolveShiftDepositTarget(t) != null;
        }

        internal bool TryDepositExternalBag(InvOwner inv, ButtonGrid b, bool rightMouse) {
            var target = ResolveExternalBagShiftTarget(inv, b, rightMouse);
            if (target == null) return false;
            shiftCacheThing = null;
            shiftCacheBox = null;
            bool ok = DepositThing(b.card.Thing, b.card.Num, target, false, false, false, true, true);
            if (ok) ScheduleRefresh(true);
            return ok;
        }

        bool CanReceiveDraggedPlayerItem(InvOwner inv, Thing t) {
            if (!IsLiveDirect || t == null || t.isDestroyed) return false;
            if (inv == null || inv.owner == null || !inv.owner.IsPC) return false;
            return StorageTransfer.CanMoveFromBag(t, true);
        }

        bool IsPointerInside(RectTransform rect) {
            return rect && rect.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, EClass.ui.canvas.worldCamera);
        }

        bool CanDropIntoBox(Thing thing, StorageBox dest, bool allowImportant, out string reason) {
            reason = "";
            if (thing == null || thing.isDestroyed || dest == null || !dest.Ready) return false;
            if (!StorageTransfer.CanMoveFromBag(thing, true)) {
                reason = StorageText.T("넣을 수 없다.");
                return false;
            }
            if (!allowImportant && thing.c_isImportant) {
                reason = StorageText.T("중요 표시된 물건이다.");
                return false;
            }
            if (!StorageTransfer.CanBoxHold(dest, thing)) {
                reason = dest.Kind == ContainerKind.Shipping && !thing.trait.CanBeShipped
                    ? StorageText.T("출하할 수 없는 물건이다.")
                    : StorageText.T("상자에 빈 칸이 없다.");
                return false;
            }
            return true;
        }

        internal bool TryHandleExternalDrag(DragItemCard drag, bool execute, out bool result) {
            result = false;
            if (drag == null || drag.from == null || drag.from.thing == null) return false;
            if (!IsPointerInside(windowRect)) {
                SetHoveredDropBox(null, null);
                SetHoveredSectionBox(null);
                return false;
            }
            if (InputModuleEX.GetComponentOf<LayerInventory>() != null || InputModuleEX.GetComponentOf<ButtonHotItem>() != null) {
                SetHoveredDropBox(null, null);
                SetHoveredSectionBox(null);
                return false;
            }

            Thing thing = drag.from.thing;
            bool fromStorage = drag.from.invOwner is StorageBoxInvOwner;
            string qtyText = thing.Num > 1 ? thing.Num.ToString() : null;

            if (!IsLiveDirect) {
                SetHoveredSectionBox(null);
                if (fromStorage) {
                    if (!execute) { SetDragFeedback(StorageText.T("제자리에 놓기"), qtyText, true); return true; }
                    result = drag.from.invOwner.OnCancelDrag(drag.from);
                    return true;
                }
                SetDragFeedback("", null, false);
                return true;
            }

            var sectionBox = hoveredDropBox == null ? HitTestSectionBox() : null;
            SetHoveredSectionBox(sectionBox);
            var target = (hoveredDropBox != null && hoveredDropBox.Ready) ? hoveredDropBox : sectionBox;

            if (target != null) {
                if (fromStorage && ReferenceEquals(target.Backing, drag.from.container)) {
                    if (!execute) { SetDragFeedback(StorageText.T("제자리에 놓기"), qtyText, true); return true; }
                    result = drag.from.invOwner.OnCancelDrag(drag.from);
                    return true;
                }
                if (!CanDropIntoBox(thing, target, fromStorage, out string reason)) {
                    SetDragFeedback(reason, null, false);
                    return true;
                }
                if (!execute) { SetDragFeedback(StorageText.T("{0}에 넣기", target.Name), qtyText, true); return true; }
                bool droppedOnSidebar = hoveredDropBox != null && hoveredDropBox.Ready;
                result = DepositThing(thing, thing.Num, target, fromStorage, true, false, false, droppedOnSidebar);
                return true;
            }

            if (fromStorage) {
                if (!execute) { SetDragFeedback(StorageText.T("제자리에 놓기"), qtyText, true); return true; }
                result = drag.from.invOwner.OnCancelDrag(drag.from);
                return true;
            }

            if (!CanReceiveDraggedPlayerItem(drag.from.invOwner, thing)) {
                SetDragFeedback("", null, false);
                return true;
            }

            var explicitDest = selectedBox != null && selectedBox.Ready ? selectedBox : null;
            if (explicitDest != null && !CanDropIntoBox(thing, explicitDest, false, out string boxReason)) {
                SetDragFeedback(boxReason, null, false);
                return true;
            }
            string destName = explicitDest != null ? explicitDest.Name : StorageText.T("똑똑한 창고");
            if (!execute) { SetDragFeedback(StorageText.T("{0}에 넣기", destName), qtyText, true); return true; }
            result = DepositThing(thing, thing.Num, explicitDest, false, true, false);
            return true;
        }

        internal bool TryHandleExternalDragSpecial(DragItemCard drag, out bool result) {
            result = false;
            if (drag == null || drag.from == null || drag.from.thing == null) return false;
            Thing thing = drag.from.thing;
            bool fromStorage = drag.from.invOwner is StorageBoxInvOwner;

            if (IsPointerInside(windowRect) && InputModuleEX.GetComponentOf<LayerInventory>() == null && InputModuleEX.GetComponentOf<ButtonHotItem>() == null) {
                if (thing.Num <= 1 || !IsLiveDirect) return true;
                var target = (hoveredDropBox != null && hoveredDropBox.Ready) ? hoveredDropBox : HitTestSectionBox();
                if (target != null) {
                    if (fromStorage && ReferenceEquals(target.Backing, drag.from.container)) return true;
                    bool droppedOnSidebar = hoveredDropBox != null && hoveredDropBox.Ready;
                    result = DepositThing(thing, 1, target, fromStorage, true, false, false, droppedOnSidebar);
                } else if (!fromStorage && CanReceiveDraggedPlayerItem(drag.from.invOwner, thing)) {
                    var explicitDest = selectedBox != null && selectedBox.Ready ? selectedBox : null;
                    result = DepositThing(thing, 1, explicitDest, false, true, false, false, true);
                }
                if (result) {
                    usedDragSpecial = true;
                    RefreshDragCountText(thing);
                }
                return true;
            }

            if (fromStorage && thing.Num > 1) {
                var to = new DragItemCard.DragInfo(InputModuleEX.GetComponentOf<ButtonGrid>());
                if (to.button && to.button.interactable && to.invOwner != null
                    && !(to.invOwner is InvOwnerHotbar) && !(to.invOwner is InvOwnerEquip)
                    && to.invOwner.AllowTransfer && to.invOwner.owner == EClass.pc
                    && (to.thing == null || to.thing.CanStackTo(thing))) {
                    Thing one = thing.Split(1);
                    if (!to.invOwner.Container.IsPC && to.invOwner.IsWeightOver(one)) {
                        thing.ModNum(1);
                        one.Destroy();
                        return true;
                    }
                    SE.Play(one.material.GetSoundDrop(one.sourceCard));
                    if (to.thing != null) {
                        to.thing.ModNum(1);
                        one.Destroy();
                    } else {
                        to.invOwner.Container.AddThing(one, false);
                        one.invX = to.invX;
                        one.invY = to.invY;
                    }
                    StorageTransfer.MarkDirty(to.invOwner.Container as Thing);
                    usedDragSpecial = true;
                    RefreshDragCountText(thing);
                    result = true;
                    return true;
                }
            }
            return false;
        }

        static void SetDragFeedback(string text, string qty, bool valid) {
            EClass.ui.hud.SetDragText(text ?? "", qty);
            CursorSystem.SetCursor(valid ? null : CursorSystem.Invalid, 100);
        }

        static void RefreshDragCountText(Thing thing) {
            if (thing != null && EClass.ui && EClass.ui.hud != null) {
                EClass.ui.hud.SetDragText("", thing.Num > 1 ? thing.Num.ToString() : null);
            }
        }

        // ---- window sizing & chrome ----

        Vector2 ComputeMinWindowSize() {
            float minGridW = MinColumns * cellSize + (MinColumns - 1) * CellGap;
            float minW = SideWidth + BodyPadX * 2f + WellPad * 2f + BarGap + 2f + minGridW;
            float minGridH = MinRows * cellSize + (MinRows - 1) * CellGap + WellPad * 2f;
            float minH = HeaderHeight + BodyPadTop + ToolbarHeight + 9f + minGridH + BodyPadBottom;
            return new Vector2(minW, minH);
        }

        Vector2 ComputeDefaultWindowSize() {
            float defGridW = DefaultColumns * cellSize + (DefaultColumns - 1) * CellGap;
            float defW = SideWidth + BodyPadX * 2f + WellPad * 2f + BarGap + 2f + defGridW;
            float defGridH = DefaultRows * cellSize + (DefaultRows - 1) * CellGap + WellPad * 2f;
            float defH = HeaderHeight + BodyPadTop + ToolbarHeight + 9f + defGridH + BodyPadBottom;
            return new Vector2(defW, defH);
        }

        void BuildFrame() {
            rootRect = (RectTransform)transform;
            Ui.Inset(rootRect, 0, 0, 0, 0);
            Canvas.ForceUpdateCanvases();
            float canvasW = rootRect.rect.width > 100 ? rootRect.rect.width : Screen.width;
            float canvasH = rootRect.rect.height > 100 ? rootRect.rect.height : Screen.height;

            cellSize = Ui.ConfiguredSlotSize();
            cellPitch = cellSize + CellGap;

            var minSize = ComputeMinWindowSize();
            var defSize = ComputeDefaultWindowSize();
            float savedW = Plugin.Instance ? Plugin.Instance.WindowWidth.Value : 0f;
            float savedH = Plugin.Instance ? Plugin.Instance.WindowHeight.Value : 0f;
            windowWidth = Mathf.Clamp(savedW > 1f ? savedW : defSize.x, minSize.x, Mathf.Max(minSize.x, canvasW - 28f));
            windowHeight = Mathf.Clamp(savedH > 1f ? savedH : defSize.y, minSize.y, Mathf.Max(minSize.y, canvasH - 64f));

            windowRect = Ui.Node("Window", rootRect);
            float offsetX = ComputeHorizontalOffset(canvasW, windowWidth);
            Ui.Pin(windowRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(offsetX, 16f), new Vector2(windowWidth, windowHeight));
            Ui.AddWindowShell(windowRect, out windowRim, out var innerGlow);

            BuildDragPark();
            BuildHeader();
            BuildSidebar();
            BuildToolbar();
            BuildGroupStrip();
            BuildMainWell();
            BuildToast();
            if (innerGlow) innerGlow.transform.SetAsLastSibling();
            if (windowRim) windowRim.transform.SetAsLastSibling();
            BuildResizeHandles();
            BuildPopoverLayer();

            ApplyWindowSize(windowWidth, windowHeight, false);
        }

        void ApplyWindowSize(float w, float h, bool rerender) {
            windowWidth = w;
            windowHeight = h;
            rightX = SideWidth + BodyPadX;
            rightWidth = Mathf.Max(200f, windowWidth - SideWidth - BodyPadX * 2f);

            float availGridW = Mathf.Max(cellSize, rightWidth - WellPad * 2f - BarGap - 2f);
            gridColumns = Mathf.Max(4, Mathf.FloorToInt((availGridW + CellGap) / cellPitch));
            gridW = gridColumns * cellSize + (gridColumns - 1) * CellGap;
            float extraX = Mathf.Max(0f, Mathf.Floor((availGridW - gridW) * .5f));
            if (mainScrollHost) {
                Ui.Inset(mainScrollHost, WellPad + extraX, WellPad, WellPad - 2f + extraX, WellPad);
            }

            LayoutToolbar();
            LayoutRightColumn();
            LayoutHeaderTitleAndGauge();

            if (gridColumns != lastPoolColumns) {
                ClearAllBandPools(false);
                lastPoolColumns = gridColumns;
            }
            if (rerender) {
                RebuildBandsAndMetrics(false);
                RenderVisibleBands(true);
            }
        }

        internal void ResizeTo(float w, float h, bool save) {
            if (!windowRect || !rootRect) return;
            ClosePopover();
            var min = ComputeMinWindowSize();
            var def = ComputeDefaultWindowSize();
            float canvasW = rootRect.rect.width > 100 ? rootRect.rect.width : Screen.width;
            float canvasH = rootRect.rect.height > 100 ? rootRect.rect.height : Screen.height;
            float nw = Mathf.Round(Mathf.Clamp(w > 1f ? w : def.x, min.x, Mathf.Max(min.x, canvasW - 24f)));
            float nh = Mathf.Round(Mathf.Clamp(h > 1f ? h : def.y, min.y, Mathf.Max(min.y, canvasH - 48f)));
            windowRect.sizeDelta = new Vector2(nw, nh);
            float maxX = Mathf.Max(0f, (canvasW - nw) * .5f - 8f);
            float maxY = Mathf.Max(0f, (canvasH - nh) * .5f - 8f);
            windowRect.anchoredPosition = new Vector2(Mathf.Clamp(windowRect.anchoredPosition.x, -maxX, maxX), Mathf.Clamp(windowRect.anchoredPosition.y, -maxY, maxY));
            ApplyWindowSize(nw, nh, true);
            if (save && Plugin.Instance) {
                Plugin.Instance.WindowWidth.Value = w > 1f ? nw : 0f;
                Plugin.Instance.WindowHeight.Value = h > 1f ? nh : 0f;
            }
        }

        void SaveWindowSize() {
            if (!Plugin.Instance) return;
            Plugin.Instance.WindowWidth.Value = windowWidth;
            Plugin.Instance.WindowHeight.Value = windowHeight;
        }

        void BuildResizeHandles() {
            const float c = 16f;
            const float e = 6f;
            AddResizeHandle("ResizeN", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(-c * 2f, e), 0, 1, null);
            AddResizeHandle("ResizeS", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(-c * 2f, e), 0, -1, null);
            AddResizeHandle("ResizeW", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, new Vector2(e, -c * 2f), -1, 0, null);
            AddResizeHandle("ResizeE", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), Vector2.zero, new Vector2(e, -c * 2f), 1, 0, null);
            AddResizeHandle("ResizeNW", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(c, c), -1, 1, null);
            AddResizeHandle("ResizeNE", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(c, c), 1, 1, null);
            AddResizeHandle("ResizeSW", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(c, c), -1, -1, null);

            var grip = Ui.Box(windowRect, "ResizeGrip", Ui.TextSubtle, Ui.ResizeGripIcon);
            Ui.Pin(grip.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-4f, 4f), new Vector2(12f, 12f));
            AddResizeHandle("ResizeSE", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, new Vector2(c + 4f, c + 4f), 1, -1, grip);
        }

        void AddResizeHandle(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, int dx, int dy, Graphic visual) {
            var hit = Ui.Box(windowRect, name, new Color(0f, 0f, 0f, 0f));
            hit.raycastTarget = true;
            Ui.Pin(hit.rectTransform, aMin, aMax, pivot, pos, size);
            var h = hit.gameObject.AddComponent<WindowResizeHandle>();
            h.Target = windowRect;
            h.DirX = dx;
            h.DirY = dy;
            h.GetMinSize = ComputeMinWindowSize;
            h.GripVisual = visual;
            h.OnResized = (w, ht) => {
                ClosePopover();
                ApplyWindowSize(w, ht, true);
            };
            h.OnFinished = SaveWindowSize;
        }

        void BuildDragPark() {
            dragPark = Ui.Node("DragPark", windowRect);
            Ui.TopLeft(dragPark, -9999f, -9999f, 64f, 64f);
            var cg = dragPark.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;
            dragPark.gameObject.AddComponent<StorageSlotList>();
        }

        static float ComputeHorizontalOffset(float canvasW, float winW) {
            float halfCanvas = canvasW * .5f;
            float minLeft = halfCanvas;
            try {
                foreach (var inv in LayerInventory.listInv) {
                    if (!inv || !inv.IsFloat || inv.windows.Count == 0 || !inv.windows[0].gameObject.activeInHierarchy) continue;
                    var r = inv.windows[0].Rect();
                    var corners = new Vector3[4];
                    r.GetWorldCorners(corners);
                    var cam = EClass.ui.canvas.worldCamera;
                    Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)EClass.ui.canvas.transform, sp, cam, out var local);
                    if (local.x > 0f && local.x < minLeft) minLeft = local.x;
                }
            } catch (Exception) { }
            float desiredRight = minLeft - 16f;
            float offset = winW * .5f > desiredRight ? desiredRight - winW * .5f : 0f;
            float minOffset = -halfCanvas + winW * .5f + 14f;
            return Mathf.Max(minOffset, Mathf.Min(0f, offset));
        }

        void BuildHeader() {
            headerBg = Ui.Box(windowRect, "Header", Ui.HeaderBg, Ui.PanelGrad);
            headerBg.raycastTarget = true;
            headerRect = headerBg.rectTransform;
            headerRect.anchorMin = new Vector2(0, 1);
            headerRect.anchorMax = new Vector2(1, 1);
            headerRect.pivot = new Vector2(.5f, 1);
            headerRect.offsetMin = new Vector2(1f, -HeaderHeight);
            headerRect.offsetMax = new Vector2(-1f, -1f);

            var drag = headerBg.gameObject.AddComponent<WindowDragHandle>();
            drag.Target = windowRect;

            emblemIcon = Ui.Box(headerRect, "Icon", Color.white);
            Ui.DrawCardRowIcon(emblemIcon, "chest3");
            Ui.PinIcon(emblemIcon, new Vector2(0, .5f), new Vector2(23f, 0f), 28f);

            // Active scope / container title (click to rename inline when a live container is selected).
            titleHoverBg = Ui.Box(headerRect, "TitleGroup", new Color(0f, 0f, 0f, 0f), Ui.Rect4);
            titleHoverBg.raycastTarget = false;
            titleBtnRect = titleHoverBg.rectTransform;
            Ui.Pin(titleBtnRect, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(TitleLeft, 0f), new Vector2(150f, 26f));
            titleLabel = Ui.Label(titleBtnRect, "", 14, Ui.TextPrimary);
            titleLabel.fontStyle = FontStyle.Bold;
            Ui.Inset(titleLabel.rectTransform, 6f, 0f, 20f, 0f);
            titlePencil = Ui.Box(titleBtnRect, "Pencil", Ui.TextMuted, Ui.PencilIcon);
            Ui.Pin(titlePencil.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-5f, 0f), new Vector2(11f, 11f));
            titlePencil.gameObject.SetActive(false);
            titleTrigger = titleHoverBg.gameObject.AddComponent<TitleClickTrigger>();
            titleTrigger.PillBg = titleHoverBg;
            titleTrigger.Pencil = titlePencil;
            titleTrigger.OnEdit = BeginRename;

            // Inline container rename field.
            var rBg = Ui.Panel(headerRect, "RenameInput", Ui.InputBg, Ui.Accent, Ui.Rect4, Ui.Border4, out _);
            rBg.raycastTarget = true;
            renameRoot = rBg.rectTransform;
            Ui.Pin(renameRoot, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(TitleLeft + 2f, 0f), new Vector2(196f, 25f));
            var rText = Ui.Label(renameRoot, "", 13, Ui.TextPrimary);
            Ui.Inset(rText.rectTransform, 7f, 1f, 7f, 1f);
            var rHint = Ui.Label(renameRoot, "", 11, Ui.TextSubtle);
            Ui.Inset(rHint.rectTransform, 7f, 1f, 7f, 1f);
            renameField = rBg.gameObject.AddComponent<ImeSafeInputField>();
            renameField.textComponent = rText;
            renameField.placeholder = rHint;
            renameField.targetGraphic = rBg;
            renameField.lineType = InputField.LineType.SingleLine;
            renameField.characterLimit = 40;
            renameField.caretColor = Ui.Accent;
            renameField.customCaretColor = true;
            renameField.selectionColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, .34f);
            renameField.onEndEdit.AddListener(_ => {
                if (renaming) {
                    bool esc = renameCancelled || Input.GetKey(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Escape);
                    Plugin.Guard("commit rename", () => FinishRename(esc));
                }
            });
            renameRoot.gameObject.SetActive(false);

            // Unboxed capacity readout with thin flush underline bar (no pill capsule or status dots).
            headerSep = Ui.Box(headerRect, "TitleSep", Ui.Hairline);
            Ui.Pin(headerSep.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0f, 0f), new Vector2(1f, 14f));

            gaugeRoot = Ui.Node("CapacityReadout", headerRect);
            gaugePrimary = Ui.Label(gaugeRoot, "", 12, Ui.TextPrimary);
            gaugePrimary.fontStyle = FontStyle.Bold;
            gaugeSecondary = Ui.Label(gaugeRoot, "", 10, Ui.TextSubtle);
            var track = Ui.Panel(gaugeRoot, "Track", Ui.GaugeTrack, Ui.GaugeRim, null, Ui.Border4, out _);
            gaugeBarTrack = track.rectTransform;
            gaugeBarFillImg = Ui.Box(gaugeBarTrack, "Fill", Ui.Accent);
            gaugeBarFill = gaugeBarFillImg.rectTransform;
            Ui.Pin(gaugeBarFill, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, new Vector2(20f, 0f));

            var fBadge = Ui.Panel(headerRect, "FilterBadge", Ui.BtnAccentIdle, Ui.BtnAccentRim, Ui.Rect4, Ui.Border4, out _);
            filterBadgeRoot = fBadge.rectTransform;
            filterBadgeLabel = Ui.Label(filterBadgeRoot, "", 10, Ui.AccentText, TextAnchor.MiddleCenter);
            filterBadgeLabel.fontStyle = FontStyle.Bold;
            Ui.Inset(filterBadgeLabel.rectTransform, 6f, 0f, 6f, 0f);
            filterBadgeRoot.gameObject.SetActive(false);

            // Right utility controls: [Actions] | [Settings gear] [Close]
            var close = Ui.CloseButton(headerRect, 24f, Close);
            Ui.Pin((RectTransform)close.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-10f, 0f), new Vector2(24f, 24f));

            var gear = Ui.IconButton(headerRect, "SettingsBtn", 24f, Ui.GearIcon, 13f, Ui.TextBody, Ui.AccentText, OpenModSettings, true);
            Ui.Pin((RectTransform)gear.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-38f, 0f), new Vector2(24f, 24f));

            var sepD = Ui.Box(headerRect, "UtilSepD", Ui.GrooveDark);
            Ui.Pin(sepD.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-68f, 0f), new Vector2(1f, 16f));
            var sepL = Ui.Box(headerRect, "UtilSepL", Ui.GrooveLight);
            Ui.Pin(sepL.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-67f, 0f), new Vector2(1f, 16f));

            actionBar = Ui.Node("Actions", headerRect);
            Ui.Pin(actionBar, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-74f, 0f), new Vector2(200f, 24f));
            var h = actionBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleRight;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.spacing = 4f;

            Ui.AddGrooveH(windowRect, "HeaderGroove", 1f, 1f, HeaderHeight);
        }

        internal void OpenModSettings() {
            SE.Click();
            ClosePopover();
            if (renaming) FinishRename(false);
            if (Plugin.Instance) Plugin.Instance.ScheduleReopenAfterOptions();
            Close();
            EClass.core.actionsNextFrame.Add(() => Plugin.Guard("open mod settings", () => {
                HamOptions.Open(Hooks.OptionsId);
            }));
        }

        internal bool OpenBoxConfig(StorageBox box) {
            if (!ContainerConfig.CanConfigure(box)) return false;
            ClosePopover();
            SE.Click();
            return ContainerConfig.Open(box, () => {
                snapshotDirty = true;
                ScheduleRefresh();
            });
        }

        bool CanRenameSelectedBox => IsLive && selectedSnapshot == null && selectedBox != null && selectedBox.Owner != null && !selectedBox.Owner.isDestroyed;

        internal void BeginRename() {
            if (!CanRenameSelectedBox || renaming) return;
            ClosePopover();
            renaming = true;
            renameCancelled = false;
            titleHoverBg.gameObject.SetActive(false);
            renameRoot.gameObject.SetActive(true);
            string baseName = selectedBox.Owner.sourceCard != null ? selectedBox.Owner.sourceCard.GetName() : selectedBox.Name;
            if (renameField.placeholder is Text ph) ph.text = baseName ?? "";
            renameField.SetTextSafe(!string.IsNullOrEmpty(selectedBox.Owner.c_altName) ? selectedBox.Owner.c_altName : selectedBox.Name);
            LayoutHeaderTitleAndGauge();
            renameField.ActivateInputField();
            renameField.Select();
        }

        internal void FinishRename(bool cancel) {
            if (!renaming) return;
            renaming = false;
            renameCancelled = false;
            inputEndFrame = Time.frameCount;
            string submitted = renameField ? renameField.text : "";
            renameRoot.gameObject.SetActive(false);
            titleHoverBg.gameObject.SetActive(true);
            ClearSelectedIf(renameField ? renameField.gameObject : null);
            if (!cancel && CanRenameSelectedBox) {
                ApplyBoxRename(selectedBox, submitted);
            } else {
                LayoutHeaderTitleAndGauge();
            }
        }

        internal bool ApplyBoxRename(StorageBox box, string rawName) {
            if (box == null || box.Owner == null || box.Owner.isDestroyed) return false;
            string trimmed = (rawName ?? "").Trim();
            string defaultName = box.Owner.sourceCard != null ? (box.Owner.sourceCard.GetName() ?? "").Trim() : "";
            string nextAlt = string.IsNullOrEmpty(trimmed) || string.Equals(trimmed, defaultName, StringComparison.Ordinal) ? null : trimmed;
            string prevAlt = string.IsNullOrEmpty(box.Owner.c_altName) ? null : box.Owner.c_altName.Trim();
            if (string.Equals(prevAlt, nextAlt, StringComparison.Ordinal)) {
                LayoutHeaderTitleAndGauge();
                return false;
            }
            box.Owner.c_altName = nextAlt;
            snapshotDirty = true;
            StorageTransfer.MarkDirty(box.Owner);
            ReloadAll();
            Flash(StorageText.T("이름을 변경했다."), Ui.Good);
            return true;
        }

        void BuildSidebar() {
            var rail = Ui.Box(windowRect, "Sidebar", Ui.SidebarBg, Ui.PanelGrad);
            rail.raycastTarget = true;
            rail.rectTransform.anchorMin = new Vector2(0, 0);
            rail.rectTransform.anchorMax = new Vector2(0, 1);
            rail.rectTransform.pivot = new Vector2(0, .5f);
            rail.rectTransform.offsetMin = new Vector2(1f, 1f);
            rail.rectTransform.offsetMax = new Vector2(SideWidth, -(HeaderHeight + 2f));

            Ui.AddGrooveV(windowRect, "SidebarGroove", SideWidth, HeaderHeight + 2f, 1f);

            var inner = Ui.Node("Inner", rail.transform);
            Ui.Inset(inner, 6f, 7f, 5f, 7f);
            var scroll = Ui.MakeScroll(inner, "SideScroll", true, false, 5f, out sideViewport, out sideContent);
            var layout = sideContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 1f;
            sideContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.onValueChanged.AddListener(_ => { if (sideContent) sideScrollY = sideContent.anchoredPosition.y; });
        }

        void BuildToolbar() {
            toolbarRect = Ui.Node("Toolbar", windowRect);
            toolbarRect.anchorMin = new Vector2(0, 1);
            toolbarRect.anchorMax = new Vector2(1, 1);
            toolbarRect.pivot = new Vector2(.5f, 1);
            toolbarRect.offsetMin = new Vector2(SideWidth + BodyPadX, -(HeaderHeight + BodyPadTop + ToolbarHeight));
            toolbarRect.offsetMax = new Vector2(-BodyPadX, -(HeaderHeight + BodyPadTop));

            var sBg = Ui.Panel(toolbarRect, "SearchBox", Ui.InputBg, Ui.InputRim, Ui.Rect4, Ui.Border4, out searchRim);
            sBg.raycastTarget = true;
            searchRoot = sBg.rectTransform;
            var sInset = Ui.Box(sBg.transform, "TopShadow", Ui.GrooveDark);
            Ui.Pin(sInset.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0f, -1f), new Vector2(-2f, 1f));

            searchGlyph = Ui.Box(sBg.transform, "Glyph", Ui.TextSubtle, Ui.SearchIcon);
            Ui.Pin(searchGlyph.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(8f, 0f), new Vector2(12f, 12f));

            var stext = Ui.Label(sBg.transform, "", 12, Ui.TextPrimary);
            Ui.Inset(stext.rectTransform, 25f, 1f, 22f, 1f);
            var shint = Ui.Label(sBg.transform, StorageText.T("이름, 소재, 효과, 상자 검색"), 11, Ui.TextSubtle);
            Ui.Inset(shint.rectTransform, 25f, 1f, 22f, 1f);

            searchField = sBg.gameObject.AddComponent<ImeSafeInputField>();
            searchField.textComponent = stext;
            searchField.placeholder = shint;
            searchField.targetGraphic = sBg;
            searchField.lineType = InputField.LineType.SingleLine;
            searchField.caretColor = Ui.Accent;
            searchField.customCaretColor = true;
            searchField.selectionColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, .34f);
            appliedQuery = lastQuery;
            settingSearch = true;
            searchField.SetTextSafe(lastQuery);
            settingSearch = false;
            searchField.onValueChanged.AddListener(v => {
                if (settingSearch) return;
                // On Esc Unity's InputField restores m_OriginalText before firing onEndEdit; ignore that
                // rollback so the typed query and filtered list stay intact after leaving the field.
                if (searchTyped != null && !searchField.isFocused && searchField.wasCanceled) return;
                if (searchField.isFocused) searchTyped = v;
                Plugin.Guard("search", () => SetSearch(v));
            });
            searchField.onEndEdit.AddListener(_ => Plugin.Guard("search end", OnSearchEndEdit));

            var clear = Ui.Label(sBg.transform, "×", 14, Ui.TextMuted, TextAnchor.MiddleCenter);
            clear.raycastTarget = true;
            Ui.Pin(clear.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-1f, 0f), new Vector2(20f, 0f));
            var cbtn = clear.gameObject.AddComponent<Button>();
            cbtn.targetGraphic = clear;
            cbtn.navigation = new Navigation { mode = Navigation.Mode.None };
            cbtn.onClick.AddListener(() => Plugin.Guard("clear search", () => { SetSearch(""); SE.Click(); }));
            clearSearchBtn = clear.gameObject;
            clearSearchBtn.SetActive(!string.IsNullOrEmpty(lastQuery));

            statusBtn = Ui.DropdownButton(toolbarRect, "StatusBtn", "", 54f, ToolbarHeight, () => TogglePopover(PopoverKind.Status), out statusBtnLabel, out statusBtnRim, out statusChevron);
            effectBtn = Ui.DropdownButton(toolbarRect, "EffectBtn", "", 54f, ToolbarHeight, () => TogglePopover(PopoverKind.Effect), out effectBtnLabel, out effectBtnRim, out effectChevron);
            sortBtn = Ui.DropdownButton(toolbarRect, "SortBtn", "", 54f, ToolbarHeight, () => TogglePopover(PopoverKind.Sort), out sortBtnLabel, out sortBtnRim, out sortChevron);
            groupBtn = Ui.ChipButton(toolbarRect, "GroupBtn", "", 44f, ToolbarHeight, false, ToggleGroupMode, out groupBtnLabel, out groupBtnRim);
            resetBtn = Ui.ChipButton(toolbarRect, "ResetBtn", StorageText.T("초기화"), 48f, ToolbarHeight, false, ResetFilters, out resetBtnLabel, out resetBtnRim);
        }

        bool HasItemNarrowFilter => !string.IsNullOrEmpty(appliedQuery) || selectedStatuses.Count > 0 || selectedEffects.Count > 0;
        bool HasActiveFilters => HasItemNarrowFilter || selectedCategories.Count > 0 || lastSort != SortKind.Category || lastDescending;

        void LayoutToolbar() {
            if (!searchRoot) return;
            const float gap = 4f;
            bool showReset = HasActiveFilters;
            resetBtn.gameObject.SetActive(showReset);

            // Reset stands next to the search box, left of the filters. It comes and goes with the first
            // filter, and at the right end it pushed every filter button aside while its sheet was open,
            // so the sheet hung beside its button. For the same reason a sheet lines up with the right
            // edge of its button: the buttons right of it keep their width while it is open.
            float rightCursor = 0f;
            PlaceToolbarRight(groupBtn, ref rightCursor, gap);
            PlaceToolbarRight(sortBtn, ref rightCursor, gap);
            PlaceToolbarRight(effectBtn, ref rightCursor, gap);
            PlaceToolbarRight(statusBtn, ref rightCursor, gap);
            if (showReset) PlaceToolbarRight(resetBtn, ref rightCursor, gap);

            float searchW = Mathf.Max(60f, rightWidth - rightCursor - 2f);
            Ui.TopLeft(searchRoot, 0f, 0f, searchW, ToolbarHeight);
            if (searchField && searchField.placeholder is Text ph) {
                ph.fontSize = 11;
                HamOptionsUi.Fit(ph, Mathf.Max(40f, searchW - 44f), 9);
            }
        }

        static void PlaceToolbarRight(Button btn, ref float cursor, float gap) {
            var rt = (RectTransform)btn.transform;
            float w = rt.sizeDelta.x;
            Ui.Pin(rt, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-cursor, 0f), new Vector2(w, ToolbarHeight));
            cursor += w + gap;
        }

        internal void ResetFilters() {
            SE.Click();
            lastQuery = "";
            appliedQuery = "";
            searchTyped = null;
            selectedCategories.Clear();
            selectedStatuses.Clear();
            selectedEffects.Clear();
            matchAllStatuses = false;
            matchAllEffects = false;
            lastSort = SortKind.Category;
            lastDescending = false;
            if (searchField) {
                settingSearch = true;
                searchField.SetTextSafe("");
                settingSearch = false;
            }
            if (clearSearchBtn) clearSearchBtn.SetActive(false);
            RebuildToolbarLabels();
            RebuildSidebar();
            ApplyFilterAndRender(true);
            if (HasOpenPopover) RebuildPopoverBody();
        }

        void BuildGroupStrip() {
            var card = Ui.Panel(windowRect, "GroupStrip", Ui.StripBg, Ui.StripRim, Ui.Rect6, Ui.Border6, out _);
            groupStrip = card.rectTransform;

            stripTitle = Ui.Label(groupStrip, "", 12, Ui.AccentText);
            Ui.TopLeft(stripTitle.rectTransform, 11f, 6f, 400f, 20f);

            var close = Ui.ChipButton(groupStrip, "CloseStrip", StorageText.T("닫기"), 50f, 21f, false, () => {
                expandedGroupKey = null;
                RebuildGroupStrip();
                LayoutRightColumn();
                RebuildBandsAndMetrics(false);
                RenderVisibleBands(true);
            }, out _, out _);
            Ui.Pin((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8f, -5f), new Vector2(Ui.WidthOf(close), 21f));
            stripCloseWidth = Ui.WidthOf(close);

            stripScrollHost = Ui.Node("StripHost", groupStrip);
            Ui.Inset(stripScrollHost, 9f, 6f, 9f, 30f);
            Ui.MakeScroll(stripScrollHost, "StripScroll", false, true, 6f, out _, out groupStripContent);
            groupStripContent.gameObject.AddComponent<StorageSlotList>();
            var h = groupStripContent.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.spacing = CellGap;
            groupStripContent.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            groupStrip.gameObject.SetActive(false);
        }

        void BuildMainWell() {
            var well = Ui.Panel(windowRect, "MainWell", Ui.WellBg, Ui.WellRim, Ui.Rect4, Ui.Border4, out mainWellRim);
            mainWell = well.rectTransform;
            var wellTopLip = Ui.Box(mainWell, "TopLip", Ui.GrooveDark);
            Ui.Pin(wellTopLip.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0f, -1f), new Vector2(-2f, 1f));

            mainScrollHost = Ui.Node("ScrollHost", mainWell);
            Ui.Inset(mainScrollHost, WellPad, WellPad, WellPad - 2f, WellPad);
            mainScroll = Ui.MakeScroll(mainScrollHost, "MainScroll", true, false, BarGap, out mainViewport, out mainContent);
            mainContent.gameObject.AddComponent<StorageSlotList>();
            mainScroll.onValueChanged.AddListener(_ => Plugin.Guard("scroll items", () => {
                RenderVisibleBands(false);
                // The strip names a destination that is out of view, so it follows the scroll.
                if (shiftPreviewBox != null) UpdateShiftDestPill();
            }));

            sectionFocusRim = Ui.Box(mainContent, "SectionFocusRim", Ui.SectionDropRim, Ui.Border2);
            sectionFocusRim.raycastTarget = false;
            sectionFocusRim.enabled = false;

            emptyLabel = Ui.Label(mainWell, "", 13, Ui.TextMuted, TextAnchor.MiddleCenter, true);
            Ui.Inset(emptyLabel.rectTransform, 28f, 28f, 28f, 28f);

            mainWellShiftGlow = Ui.Rim(mainWell, "ShiftGlow", Ui.WellShiftRim, Ui.Border2);
            Ui.Inset(mainWellShiftGlow.rectTransform, -1f, -1f, -1f, -1f);
            mainWellShiftGlow.enabled = false;
        }

        void BuildToast() {
            toastBg = Ui.Panel(mainWell, "Toast", Ui.ToastBg, Ui.Hairline, Ui.Rect4, Ui.Border4, out toastRim);
            toastRoot = toastBg.rectTransform;
            Ui.Pin(toastRoot, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 8f), new Vector2(160f, 24f));
            toastLabel = Ui.Label(toastRoot, "", 11, Ui.TextPrimary, TextAnchor.MiddleCenter);
            Ui.Inset(toastLabel.rectTransform, 10f, 0f, 10f, 0f);
            toastRoot.gameObject.SetActive(false);

            var destBg = Ui.Panel(mainWell, "ShiftDestPill", Ui.ToastBg, Ui.WellShiftRim, Ui.Rect4, Ui.Border4, out _);
            shiftDestRoot = destBg.rectTransform;
            Ui.Pin(shiftDestRoot, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 8f), new Vector2(160f, 24f));
            shiftDestIcon = Ui.Box(shiftDestRoot, "Icon", Color.white);
            Ui.PinIcon(shiftDestIcon, new Vector2(0, .5f), new Vector2(16f, 0f), 18f);
            shiftDestLabel = Ui.Label(shiftDestRoot, "", 11, Ui.TextPrimary);
            shiftDestLabel.fontStyle = FontStyle.Bold;
            Ui.Inset(shiftDestLabel.rectTransform, 30f, 0f, 10f, 0f);
            shiftDestRoot.gameObject.SetActive(false);
        }

        void UpdateToast() {
            if (!toastRoot) return;
            if (string.IsNullOrEmpty(flashText)) {
                toastRoot.gameObject.SetActive(false);
                return;
            }
            toastRim.color = new Color(flashColor.r, flashColor.g, flashColor.b, .78f);
            toastLabel.fontSize = 11;
            toastLabel.color = flashColor == Ui.Bad ? Ui.Bad : Ui.TextPrimary;
            toastLabel.text = flashText.Replace('·', '/');
            float maxW = Mathf.Max(120f, rightWidth - 28f);
            float w = Mathf.Clamp(Mathf.Ceil(toastLabel.preferredWidth) + 24f, 76f, maxW);
            toastRoot.sizeDelta = new Vector2(w, 24f);
            HamOptionsUi.Fit(toastLabel, w - 18f, 9);
            toastRoot.gameObject.SetActive(true);
            toastRoot.SetAsLastSibling();
        }

        internal void Flash(string text, Color color) {
            flashText = text;
            flashColor = color;
            flashUntil = Time.unscaledTime + 2.2f;
            UpdateToast();
        }

        bool ShowGroupStrip => Plugin.Instance && Plugin.Instance.GroupSame.Value && FindExpandedGroup() != null;
        bool IsSnapshotView => !IsLive || selectedSnapshot != null;

        void LayoutRightColumn() {
            if (!mainWell) return;
            float y = HeaderHeight + BodyPadTop + ToolbarHeight + 7f;
            float bottomLimit = windowHeight - BodyPadBottom;

            if (ShowGroupStrip) {
                float stripH = 30f + cellSize + 14f;
                groupStrip.gameObject.SetActive(true);
                Ui.TopLeft(groupStrip, rightX, y, rightWidth, stripH);
                if (stripTitle) {
                    float titleRoom = Mathf.Max(90f, rightWidth - stripCloseWidth - 26f);
                    Ui.TopLeft(stripTitle.rectTransform, 11f, 6f, titleRoom, 20f);
                    HamOptionsUi.Fit(stripTitle, titleRoom, 10);
                }
                y += stripH + 9f;
            } else {
                groupStrip.gameObject.SetActive(false);
            }

            float availH = Mathf.Max(cellSize * 2f + WellPad * 2f, bottomLimit - y);
            Ui.TopLeft(mainWell, rightX, y, rightWidth, availH);
            if (mainWellRim) mainWellRim.color = IsSnapshotView ? Ui.WellSnapRim : Ui.WellRim;
            if (headerSep) headerSep.color = IsSnapshotView ? Ui.SnapHairline : Ui.Hairline;
            if (windowRim) windowRim.color = IsSnapshotView ? Ui.WindowSnapRim : Ui.WindowRim;
            if (headerBg) headerBg.color = IsSnapshotView ? Ui.HeaderSnapBg : Ui.HeaderBg;
            shiftDestRenderedBox = null;
        }

        // ---- custom elevated multi-select & sort dropdown popovers (~10% scaled) ----

        void BuildPopoverLayer() {
            popoverLayer = Ui.Node("PopoverLayer", rootRect);
            Ui.Inset(popoverLayer, 0f, 0f, 0f, 0f);
            var backdrop = Ui.Box(popoverLayer, "Backdrop", new Color(0f, 0f, 0f, 0f));
            backdrop.raycastTarget = true;
            Ui.Inset(backdrop.rectTransform, 0f, 0f, 0f, 0f);
            var btn = backdrop.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => Plugin.Guard("close popover", ClosePopover));
            popoverLayer.gameObject.SetActive(false);
        }

        internal void TogglePopover(PopoverKind kind) {
            if (openPopover == kind) {
                SE.Click();
                ClosePopover();
                return;
            }
            SE.Tab();
            OpenPopover(kind);
        }

        internal void OpenPopover(PopoverKind kind) {
            if (kind == PopoverKind.None) { ClosePopover(); return; }
            if (renaming) FinishRename(true);
            openPopover = kind;
            popoverScrollY = 0f;
            effectSearchQuery = "";
            appliedEffectQuery = "";
            popoverSearchTyped = null;
            if (kind == PopoverKind.Effect) {
                effectDisplayOrder.Clear();
                foreach (var e in Effects) if (selectedEffects.Contains(e.Id)) effectDisplayOrder.Add(e.Id);
                foreach (var e in Effects) if (!selectedEffects.Contains(e.Id)) effectDisplayOrder.Add(e.Id);
                int desiredCols = CountDistinctEffectGroups(Effects);
                if (desiredCols < 3 && Effects.Count >= 10) desiredCols = 3;
                activeEffectCols = Mathf.Clamp(Math.Max(1, desiredCols), 1, 4);
            }
            RebuildToolbarLabels();
            BuildPopoverCard();
        }

        internal void ClosePopover() {
            if (openPopover == PopoverKind.None && (!popoverLayer || !popoverLayer.gameObject.activeSelf)) return;
            openPopover = PopoverKind.None;
            if (popoverSearchField) ClearSelectedIf(popoverSearchField.gameObject);
            popoverSearchField = null;
            popoverSearchTyped = null;
            appliedEffectQuery = "";
            popoverSearchClear = null;
            popoverListContent = null;
            popoverListViewport = null;
            popoverCountLabel = null;
            popoverClearBtn = null;
            popoverClearLabel = null;
            if (popoverCard) {
                Destroy(popoverCard.gameObject);
                popoverCard = null;
            }
            if (popoverLayer) popoverLayer.gameObject.SetActive(false);
            RebuildToolbarLabels();
        }

        Button GetPopoverAnchorButton(PopoverKind kind) {
            switch (kind) {
                case PopoverKind.Status: return statusBtn;
                case PopoverKind.Effect: return effectBtn;
                case PopoverKind.Sort: return sortBtn;
                default: return null;
            }
        }

        static int CountDistinctEffectGroups(List<EffectOption> list) {
            var seen = new HashSet<EffectGroup>();
            foreach (var e in list) seen.Add(e.Group);
            return seen.Count;
        }

        List<KeyValuePair<EffectGroup, List<EffectOption>>> GroupEffectsForPopover() {
            var byId = new Dictionary<int, EffectOption>(Effects.Count);
            foreach (var e in Effects) byId[e.Id] = e;
            string q = StorageData.NormalizeSearchQuery(appliedEffectQuery);
            var buckets = new Dictionary<EffectGroup, List<EffectOption>>();
            foreach (int id in effectDisplayOrder) {
                if (!byId.TryGetValue(id, out var opt)) continue;
                if (!string.IsNullOrEmpty(q) && !StorageData.ContainsSearchText(opt.Name.ToLowerInvariant(), q)) continue;
                if (!buckets.TryGetValue(opt.Group, out var list)) {
                    list = new List<EffectOption>();
                    buckets[opt.Group] = list;
                }
                list.Add(opt);
            }
            var ordered = new List<KeyValuePair<EffectGroup, List<EffectOption>>>();
            foreach (EffectGroup g in Enum.GetValues(typeof(EffectGroup))) {
                if (buckets.TryGetValue(g, out var list) && list.Count > 0) {
                    ordered.Add(new KeyValuePair<EffectGroup, List<EffectOption>>(g, list));
                }
            }
            return ordered;
        }

        static void PartitionEffectGroups(List<KeyValuePair<EffectGroup, List<EffectOption>>> groups, int cols,
            out List<KeyValuePair<EffectGroup, List<EffectOption>>> compact,
            out List<KeyValuePair<EffectGroup, List<EffectOption>>> wide) {
            compact = new List<KeyValuePair<EffectGroup, List<EffectOption>>>();
            wide = new List<KeyValuePair<EffectGroup, List<EffectOption>>>();
            int wideThreshold = cols >= 2 ? Math.Max(9, cols * 3) : int.MaxValue;
            foreach (var g in groups) {
                if (g.Value.Count >= wideThreshold) wide.Add(g);
                else compact.Add(g);
            }
        }

        static List<List<KeyValuePair<EffectGroup, List<EffectOption>>>> PackCompactEffectColumns(
            List<KeyValuePair<EffectGroup, List<EffectOption>>> compact, int colCount) {
            var columns = new List<List<KeyValuePair<EffectGroup, List<EffectOption>>>>(colCount);
            var heights = new float[colCount];
            for (int c = 0; c < colCount; c++) columns.Add(new List<KeyValuePair<EffectGroup, List<EffectOption>>>());
            foreach (var g in compact) {
                int best = 0;
                for (int c = 1; c < colCount; c++) {
                    if (heights[c] < heights[best] - .01f) best = c;
                }
                if (columns[best].Count > 0) heights[best] += 8f;
                columns[best].Add(g);
                heights[best] += 23f + g.Value.Count * 24f + Math.Max(0, g.Value.Count - 1) * 1f;
            }
            return columns;
        }

        static float EstimateEffectBoardHeight(List<KeyValuePair<EffectGroup, List<EffectOption>>> groups, int colsPerRow) {
            if (groups.Count == 0) return 56f;
            int cols = Math.Max(1, colsPerRow);
            PartitionEffectGroups(groups, cols, out var compact, out var wide);
            float total = 10f;
            bool hasPrev = false;

            if (compact.Count > 0) {
                int colCount = Math.Min(cols, compact.Count);
                var packed = PackCompactEffectColumns(compact, colCount);
                float maxColH = 0f;
                for (int c = 0; c < packed.Count; c++) {
                    float h = 0f;
                    for (int j = 0; j < packed[c].Count; j++) {
                        int n = packed[c][j].Value.Count;
                        if (j > 0) h += 8f;
                        h += 23f + n * 24f + Math.Max(0, n - 1) * 1f;
                    }
                    if (h > maxColH) maxColH = h;
                }
                total += maxColH;
                hasPrev = true;
            }

            foreach (var w in wide) {
                int rowsPerCol = (w.Value.Count + cols - 1) / cols;
                float sectionH = 23f + rowsPerCol * 24f + Math.Max(0, rowsPerCol - 1) * 1f;
                if (hasPrev) total += 10f;
                total += sectionH;
                hasPrev = true;
            }
            return total;
        }

        void BuildPopoverCard() {
            if (!popoverLayer) return;
            if (popoverCard) { Destroy(popoverCard.gameObject); popoverCard = null; }
            var anchor = GetPopoverAnchorButton(openPopover);
            if (!anchor) { ClosePopover(); return; }

            popoverLayer.gameObject.SetActive(true);
            popoverLayer.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();

            float canvasW = rootRect.rect.width > 100f ? rootRect.rect.width : Screen.width;
            float canvasH = rootRect.rect.height > 100f ? rootRect.rect.height : Screen.height;
            bool isSort = openPopover == PopoverKind.Sort;
            bool isStatus = openPopover == PopoverKind.Status;
            bool isEffect = openPopover == PopoverKind.Effect;
            bool hasMatchMode = isStatus || isEffect;

            // A sheet stays inside the window: it opens under its button and never hangs over the
            // window's edge, where it looked like a second window that had come loose. The effect sheet
            // takes as many columns as the item column is wide and scrolls for the rest.
            float winLeft = windowRect.anchoredPosition.x - windowWidth * .5f;
            float winRight = winLeft + windowWidth;
            float winBottom = windowRect.anchoredPosition.y - windowHeight * .5f;

            int effCols = activeEffectCols;
            float cardW;
            float naturalListH;
            if (isStatus) {
                cardW = Mathf.Min(378f, windowWidth - 16f);
                naturalListH = 24f + 3 * 25f + 2 * 1f + 12f;
            } else if (isEffect) {
                float maxAllowedW = Mathf.Max(236f, Mathf.Min(rightWidth, canvasW - 24f));
                while (effCols > 1 && effCols * 144f + (effCols - 1) * 11f + 22f > maxAllowedW) effCols--;
                activeEffectCols = effCols;
                cardW = effCols <= 1 ? 242f : (effCols * 146f + (effCols - 1) * 11f + 22f);
                naturalListH = EstimateEffectBoardHeight(GroupEffectsForPopover(), effCols) + 12f;
            } else {
                cardW = 186f;
                int sortCount = Enum.GetValues(typeof(SortKind)).Length;
                naturalListH = sortCount * 26f + Math.Max(0, sortCount - 1) * 1f + 10f;
            }

            float headerH = 29f;
            float searchH = isEffect ? 33f : 0f;
            float footerH = 32f;

            var corners = new Vector3[4];
            ((RectTransform)anchor.transform).GetWorldCorners(corners);
            var cam = EClass.ui.canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, RectTransformUtility.WorldToScreenPoint(cam, corners[0]), cam, out var bl);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, RectTransformUtility.WorldToScreenPoint(cam, corners[3]), cam, out var br);

            float halfW = canvasW * .5f;
            float halfH = canvasH * .5f;
            float topY = bl.y - 5f;
            float floorY = Mathf.Max(-halfH + 10f, winBottom + BodyPadBottom);
            float maxCardH = Mathf.Max(160f, topY - floorY);
            float listH = Mathf.Min(naturalListH, Mathf.Max(82f, maxCardH - headerH - searchH - footerH));
            float cardH = headerH + searchH + listH + footerH;

            float leftX = br.x - cardW;
            float minLeft = Mathf.Max(-halfW + 10f, winLeft + 8f);
            float maxLeft = Mathf.Min(halfW - cardW - 10f, winRight - BodyPadX - cardW);
            leftX = Mathf.Clamp(leftX, minLeft, Mathf.Max(minLeft, maxLeft));
            if (topY - cardH < -halfH + 10f) topY = -halfH + 10f + cardH;

            popoverCard = Ui.Node("PopoverCard", popoverLayer);
            Ui.Pin(popoverCard, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0f, 1f), new Vector2(leftX, topY), new Vector2(cardW, cardH));

            var shadow = Ui.Box(popoverCard, "Shadow", Color.white, Ui.SoftShadow);
            Ui.Inset(shadow.rectTransform, -11f, -14f, -11f, -7f);
            var outer = Ui.Box(popoverCard, "OuterInk", Ui.WindowOuterInk, Ui.Rect6);
            Ui.Inset(outer.rectTransform, -1f, -1f, -1f, -1f);
            var body = Ui.Box(popoverCard, "Body", Ui.PopoverBg, Ui.PanelGrad);
            body.raycastTarget = true;
            Ui.Inset(body.rectTransform, 0f, 0f, 0f, 0f);

            var head = Ui.Box(popoverCard, "Head", Ui.PopoverHeaderBg, Ui.PanelGrad);
            Ui.TopLeft(head.rectTransform, 1f, 1f, cardW - 2f, headerH - 1f);

            popoverCountLabel = Ui.Label(head.transform, "", 11, Ui.TextBody);
            popoverCountLabel.fontStyle = FontStyle.Bold;
            Ui.Inset(popoverCountLabel.rectTransform, 9f, 0f, hasMatchMode ? 116f : 9f, 0f);
            if (hasMatchMode) BuildMatchModeToggle(head.transform, isEffect);

            Ui.AddGrooveH(popoverCard, "HeadGroove", 1f, 1f, headerH);

            float y = headerH + 2f;
            if (isEffect) {
                var sWrap = Ui.Node("SearchWrap", popoverCard);
                Ui.TopLeft(sWrap, 8f, y + 4f, cardW - 16f, 25f);
                var sBg = Ui.Panel(sWrap, "Input", Ui.InputBg, Ui.InputRim, Ui.Rect4, Ui.Border4, out _);
                sBg.raycastTarget = true;
                Ui.Inset(sBg.rectTransform, 0f, 0f, 0f, 0f);
                var glyph = Ui.Box(sBg.transform, "Glyph", Ui.TextSubtle, Ui.SearchIcon);
                Ui.Pin(glyph.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(7f, 0f), new Vector2(11f, 11f));
                var st = Ui.Label(sBg.transform, "", 11, Ui.TextPrimary);
                Ui.Inset(st.rectTransform, 23f, 1f, 20f, 1f);
                var sh = Ui.Label(sBg.transform, StorageText.T("효과 검색"), 11, Ui.TextSubtle);
                Ui.Inset(sh.rectTransform, 23f, 1f, 20f, 1f);

                popoverSearchField = sBg.gameObject.AddComponent<ImeSafeInputField>();
                popoverSearchField.textComponent = st;
                popoverSearchField.placeholder = sh;
                popoverSearchField.targetGraphic = sBg;
                popoverSearchField.lineType = InputField.LineType.SingleLine;
                popoverSearchField.caretColor = Ui.Accent;
                popoverSearchField.customCaretColor = true;
                popoverSearchField.selectionColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, .34f);
                appliedEffectQuery = effectSearchQuery;
                settingPopoverSearch = true;
                popoverSearchField.SetTextSafe(effectSearchQuery);
                settingPopoverSearch = false;
                popoverSearchField.onValueChanged.AddListener(v => {
                    if (settingPopoverSearch) return;
                    if (popoverSearchTyped != null && !popoverSearchField.isFocused && popoverSearchField.wasCanceled) return;
                    if (popoverSearchField.isFocused) popoverSearchTyped = v;
                    Plugin.Guard("effect filter search", () => {
                        effectSearchQuery = v ?? "";
                        appliedEffectQuery = LiveFieldText(popoverSearchField, effectSearchQuery);
                        popoverScrollY = 0f;
                        if (popoverSearchClear) popoverSearchClear.SetActive(!string.IsNullOrEmpty(appliedEffectQuery));
                        RebuildPopoverBody();
                    });
                });
                popoverSearchField.onEndEdit.AddListener(_ => Plugin.Guard("effect search end", OnPopoverSearchEndEdit));

                var clr = Ui.Label(sBg.transform, "×", 15, Ui.TextMuted, TextAnchor.MiddleCenter);
                clr.raycastTarget = true;
                Ui.Pin(clr.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-1f, 0f), new Vector2(22f, 0f));
                var cb = clr.gameObject.AddComponent<Button>();
                cb.targetGraphic = clr;
                cb.navigation = new Navigation { mode = Navigation.Mode.None };
                cb.onClick.AddListener(() => Plugin.Guard("clear effect search", () => {
                    effectSearchQuery = "";
                    appliedEffectQuery = "";
                    popoverSearchTyped = null;
                    settingPopoverSearch = true;
                    if (popoverSearchField) popoverSearchField.SetTextSafe("");
                    settingPopoverSearch = false;
                    if (popoverSearchClear) popoverSearchClear.SetActive(false);
                    popoverScrollY = 0f;
                    RebuildPopoverBody();
                }));
                popoverSearchClear = clr.gameObject;
                popoverSearchClear.SetActive(!string.IsNullOrEmpty(effectSearchQuery));
                y += searchH;
            }

            var listHost = Ui.Node("ListHost", popoverCard);
            Ui.TopLeft(listHost, 8f, y + 5f, cardW - (isStatus ? 16f : 11f), listH - 10f);
            var scroll = Ui.MakeScroll(listHost, "PopScroll", true, false, isStatus ? 0f : 6f, out popoverListViewport, out popoverListContent);
            scroll.vertical = !isStatus;
            var v = popoverListContent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.spacing = isEffect ? 10f : 1f;
            popoverListContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.onValueChanged.AddListener(_ => { if (popoverListContent) popoverScrollY = popoverListContent.anchoredPosition.y; });

            var fLineD = Ui.Box(popoverCard, "FootLineD", Ui.GrooveDark);
            Ui.Pin(fLineD.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, footerH), new Vector2(-2f, 1f));
            var foot = Ui.Box(popoverCard, "Foot", Ui.PopoverHeaderBg);
            Ui.Pin(foot.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 1f), new Vector2(-2f, footerH - 1f));

            if (isSort) {
                float halfBtn = (cardW - 20f) * .5f;
                var asc = Ui.ChipButton(foot.transform, "AscBtn", StorageText.T("오름차순"), halfBtn, 22f, !lastDescending, () => {
                    SE.Tab();
                    lastDescending = false;
                    RebuildToolbarLabels();
                    ApplyFilterAndRender(true);
                    BuildPopoverCard();
                }, out _, out _, true);
                Ui.Pin((RectTransform)asc.transform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(8f, 0f), new Vector2(halfBtn, 22f));
                var desc = Ui.ChipButton(foot.transform, "DescBtn", StorageText.T("내림차순"), halfBtn, 22f, lastDescending, () => {
                    SE.Tab();
                    lastDescending = true;
                    RebuildToolbarLabels();
                    ApplyFilterAndRender(true);
                    BuildPopoverCard();
                }, out _, out _, true);
                Ui.Pin((RectTransform)desc.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-8f, 0f), new Vector2(halfBtn, 22f));
            } else {
                var clrImg = Ui.Box(foot.transform, "ClearSel", Color.white, Ui.Rect4);
                clrImg.raycastTarget = true;
                Ui.Pin(clrImg.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(6f, 0f), new Vector2(72f, 22f));
                popoverClearBtn = clrImg.gameObject.AddComponent<Button>();
                popoverClearBtn.targetGraphic = clrImg;
                popoverClearBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                Ui.ApplyButtonColors(popoverClearBtn, new Color(0, 0, 0, 0), Ui.PopoverRowHover, Ui.BtnPress);
                popoverClearBtn.onClick.AddListener(() => Plugin.Guard("clear popover filter", ClearActivePopoverSelection));
                popoverClearLabel = Ui.Label(clrImg.transform, StorageText.T("선택 해제"), 11, Ui.TextMuted, TextAnchor.MiddleCenter);
                Ui.Inset(popoverClearLabel.rectTransform, 3f, 0f, 3f, 0f);
                clrImg.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(Mathf.Ceil(popoverClearLabel.preferredWidth) + 16f, 56f, 140f), 22f);

                var done = Ui.ChipButton(foot.transform, "DoneBtn", StorageText.T("완료"), 50f, 22f, true, ClosePopover, out _, out _);
                Ui.Pin((RectTransform)done.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-7f, 0f), new Vector2(Ui.WidthOf(done), 22f));
            }

            Ui.Rim(popoverCard, "Rim", Ui.PopoverRim, Ui.Border6);
            RebuildPopoverBody();
        }

        void BuildMatchModeToggle(Transform parent, bool forEffects) {
            bool all = forEffects ? matchAllEffects : matchAllStatuses;
            var seg = Ui.Panel(parent, "MatchSeg", Ui.InputBg, Ui.BtnRim, Ui.Rect4, Ui.Border4, out _);
            Ui.Pin(seg.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-6f, 0f), new Vector2(106f, 20f));

            AddSegHalf(seg.transform, "Any", StorageText.T("하나라도"), true, !all, () => {
                SE.Click();
                if (forEffects) matchAllEffects = false; else matchAllStatuses = false;
                ApplyFilterAndRender(true);
                BuildPopoverCard();
            });
            AddSegHalf(seg.transform, "All", StorageText.T("모두 일치"), false, all, () => {
                SE.Click();
                if (forEffects) matchAllEffects = true; else matchAllStatuses = true;
                ApplyFilterAndRender(true);
                BuildPopoverCard();
            });
        }

        static void AddSegHalf(Transform parent, string name, string text, bool left, bool active, Action onClick) {
            var img = Ui.Box(parent, name, Color.white, Ui.Rect4);
            img.raycastTarget = true;
            img.rectTransform.anchorMin = new Vector2(left ? 0f : .5f, 0f);
            img.rectTransform.anchorMax = new Vector2(left ? .5f : 1f, 1f);
            img.rectTransform.offsetMin = new Vector2(left ? 1f : .5f, 1f);
            img.rectTransform.offsetMax = new Vector2(left ? -.5f : -1f, -1f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            Ui.ApplyButtonColors(btn, active ? Ui.BtnAccentIdle : new Color(0, 0, 0, 0), active ? Ui.BtnAccentHover : Ui.PopoverRowHover, Ui.BtnPress);
            btn.onClick.AddListener(() => Plugin.Guard("match mode " + name, onClick));
            var lbl = Ui.Label(img.transform, text, 10, active ? Ui.AccentText : Ui.TextSubtle, TextAnchor.MiddleCenter);
            if (active) lbl.fontStyle = FontStyle.Bold;
            Ui.Inset(lbl.rectTransform, 2f, 0f, 2f, 0f);
            HamOptionsUi.Fit(lbl, 54f, 8);
        }

        void ClearActivePopoverSelection() {
            SE.Click();
            if (openPopover == PopoverKind.Status) selectedStatuses.Clear();
            else if (openPopover == PopoverKind.Effect) selectedEffects.Clear();
            RebuildToolbarLabels();
            ApplyFilterAndRender(true);
            RebuildPopoverBody();
        }

        RectTransform CreatePopoverTierRow() {
            var tier = Ui.Node("Tier", popoverListContent);
            var h = tier.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.spacing = 6f;
            return tier;
        }

        static void AddPopoverColumnRule(Transform tier) {
            var sep = Ui.Box(tier, "ColRule", Ui.PopoverRule);
            var le = sep.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 1f;
            le.preferredWidth = 1f;
            le.flexibleWidth = 0f;
        }

        static void AddPopoverTierSpacer(Transform tier) {
            var spacer = Ui.Node("Spacer", tier);
            var le = spacer.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 0f;
        }

        static RectTransform CreatePopoverColumnShell(Transform tier, bool leadingRule, float spacing = 1f) {
            if (leadingRule) AddPopoverColumnRule(tier);
            var col = Ui.Node("GroupCol", tier);
            var le = col.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 0f;

            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(2, 2, 1, 2);
            v.spacing = spacing;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return col;
        }

        static RectTransform AddPopoverGroupHeader(Transform parent, string title, int? count, float topSpace = 0f) {
            if (topSpace > 0f) {
                var gap = Ui.Node("GroupGap", parent);
                var gle = gap.gameObject.AddComponent<LayoutElement>();
                gle.minHeight = topSpace;
                gle.preferredHeight = topSpace;
            }
            var head = Ui.Node("GroupHead", parent);
            var hle = head.gameObject.AddComponent<LayoutElement>();
            hle.minHeight = 20f;
            hle.preferredHeight = 20f;

            float rightPad = 4f;
            if (count.HasValue) {
                var cnt = Ui.Label(head, count.Value.ToString(), 9, Ui.TextSubtle, TextAnchor.MiddleRight);
                Ui.Inset(cnt.rectTransform, 4f, 3f, 4f, 0f);
                rightPad = cnt.preferredWidth + 8f;
            }
            var lbl = Ui.Label(head, title, 10, Ui.Accent);
            lbl.fontStyle = FontStyle.Bold;
            Ui.Inset(lbl.rectTransform, 4f, 3f, rightPad, 0f);
            lbl.verticalOverflow = VerticalWrapMode.Truncate;

            var rule = Ui.Box(head, "Rule", Ui.PopoverRule);
            Ui.Pin(rule.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0f, 1f), new Vector2(-6f, 1f));
            return head;
        }

        static RectTransform CreatePopoverGroupColumn(Transform tier, string title, int? count, bool leadingRule) {
            var col = CreatePopoverColumnShell(tier, leadingRule);
            AddPopoverGroupHeader(col, title, count);
            return col;
        }

        static string EffectGroupLabel(EffectGroup group) {
            switch (group) {
                case EffectGroup.Attribute: return StorageText.T("능력치");
                case EffectGroup.Combat: return StorageText.T("전투");
                case EffectGroup.Resist: return StorageText.T("내성");
                case EffectGroup.Skill: return StorageText.T("기술");
                case EffectGroup.Food: return StorageText.T("음식");
                case EffectGroup.Enchant: return StorageText.T("인챈트");
                default: return StorageText.T("특수");
            }
        }

        void AddEffectCheckRow(Transform col, EffectOption opt) {
            int eid = opt.Id;
            bool on = selectedEffects.Contains(eid);
            AddCheckRow(col, opt.Name, opt.Count, on, null, 24f, () => {
                SE.Click();
                if (!selectedEffects.Remove(eid)) selectedEffects.Add(eid);
                RebuildToolbarLabels();
                ApplyFilterAndRender(true);
                RebuildPopoverBody();
            });
        }

        void AddStatusGroupCard(Transform tier, string title, bool leadingRule, StatusFilter[] items) {
            var col = CreatePopoverGroupColumn(tier, title, null, leadingRule);
            foreach (var st in items) {
                var s = st;
                bool on = selectedStatuses.Contains(s);
                int cnt = StorageData.CountStatus(ScopeEntries, s);
                AddCheckRow(col, StatusLabel(s), cnt, on, Ui.StatusDotColor(s), 25f, () => {
                    SE.Click();
                    if (!selectedStatuses.Remove(s)) selectedStatuses.Add(s);
                    RebuildToolbarLabels();
                    ApplyFilterAndRender(true);
                    RebuildPopoverBody();
                });
            }
        }

        void RebuildPopoverBody() {
            if (!popoverListContent || openPopover == PopoverKind.None) return;
            ClearPlainChildren(popoverListContent);
            fitLabels.Clear();
            int selCount = 0;

            if (openPopover == PopoverKind.Status) {
                selCount = selectedStatuses.Count;
                if (popoverCountLabel) popoverCountLabel.text = selCount > 0 ? StorageText.T("{0}개 선택", selCount) : StorageText.T("상태");
                var tier = CreatePopoverTierRow();
                AddStatusGroupCard(tier, StorageText.T("신앙/감정"), false, new[] { StatusFilter.Blessed, StatusFilter.Cursed, StatusFilter.Unidentified });
                AddStatusGroupCard(tier, StorageText.T("보존/표시"), true, new[] { StatusFilter.Rotting, StatusFilter.Important });
                AddStatusGroupCard(tier, StorageText.T("강화/특수"), true, new[] { StatusFilter.Socketed, StatusFilter.Gene });
            } else if (openPopover == PopoverKind.Effect) {
                selCount = selectedEffects.Count;
                if (popoverCountLabel) popoverCountLabel.text = selCount > 0 ? StorageText.T("{0}개 선택", selCount) : StorageText.T("효과");
                var groups = GroupEffectsForPopover();
                if (groups.Count == 0) {
                    AddPopoverEmpty(Effects.Count == 0 ? StorageText.T("효과가 있는 물건 없음") : StorageText.T("조건에 맞는 물건이 없다."));
                } else {
                    int cols = Math.Max(1, activeEffectCols);
                    PartitionEffectGroups(groups, cols, out var compact, out var wide);

                    if (compact.Count > 0) {
                        int colCount = Math.Min(cols, compact.Count);
                        var packed = PackCompactEffectColumns(compact, colCount);
                        var tier = CreatePopoverTierRow();
                        for (int c = 0; c < packed.Count; c++) {
                            var col = CreatePopoverColumnShell(tier, c > 0);
                            for (int gIdx = 0; gIdx < packed[c].Count; gIdx++) {
                                var pair = packed[c][gIdx];
                                AddPopoverGroupHeader(col, EffectGroupLabel(pair.Key), pair.Value.Count, gIdx > 0 ? 7f : 0f);
                                foreach (var opt in pair.Value) AddEffectCheckRow(col, opt);
                            }
                        }
                    }

                    foreach (var pair in wide) {
                        var section = Ui.Node("WideEffectSection", popoverListContent);
                        var sv = section.gameObject.AddComponent<VerticalLayoutGroup>();
                        sv.spacing = 2f;
                        sv.childControlWidth = true;
                        sv.childControlHeight = true;
                        sv.childForceExpandWidth = true;
                        sv.childForceExpandHeight = false;

                        AddPopoverGroupHeader(section, EffectGroupLabel(pair.Key), pair.Value.Count);

                        var rowTier = Ui.Node("WideCols", section);
                        var rh = rowTier.gameObject.AddComponent<HorizontalLayoutGroup>();
                        rh.childAlignment = TextAnchor.UpperLeft;
                        rh.childControlWidth = true;
                        rh.childControlHeight = true;
                        rh.childForceExpandWidth = false;
                        rh.childForceExpandHeight = true;
                        rh.spacing = 6f;

                        int totalItems = pair.Value.Count;
                        int basePerCol = totalItems / cols;
                        int extra = totalItems % cols;
                        int cursor = 0;
                        for (int c = 0; c < cols; c++) {
                            int take = basePerCol + (c < extra ? 1 : 0);
                            var col = CreatePopoverColumnShell(rowTier, c > 0);
                            for (int k = 0; k < take && cursor < totalItems; k++, cursor++) {
                                AddEffectCheckRow(col, pair.Value[cursor]);
                            }
                        }
                    }
                }
            } else if (openPopover == PopoverKind.Sort) {
                if (popoverCountLabel) popoverCountLabel.text = StorageText.T("정렬");
                foreach (SortKind kind in Enum.GetValues(typeof(SortKind))) {
                    var k = kind;
                    AddRadioRow(SortLabel(k), lastSort == k, () => {
                        SE.Tab();
                        lastSort = k;
                        RebuildToolbarLabels();
                        ApplyFilterAndRender(true);
                        RebuildPopoverBody();
                    });
                }
            }

            if (popoverClearBtn) popoverClearBtn.interactable = selCount > 0;
            if (popoverClearLabel) popoverClearLabel.color = selCount > 0 ? Ui.AccentText : Ui.TextSubtle;

            LayoutRebuilder.ForceRebuildLayoutImmediate(popoverListContent);
            FitCollectedLabels(10);
            float viewH = popoverListViewport ? popoverListViewport.rect.height : 200f;
            float limit = Mathf.Max(0f, popoverListContent.rect.height - viewH);
            popoverListContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(popoverScrollY, 0f, limit));
        }

        void AddCheckRow(Transform parent, string text, int count, bool checkedOn, Color? dotColor, float rowHeight, Action onClick) {
            var row = Ui.Node("Item", parent);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = rowHeight;
            le.preferredHeight = rowHeight;

            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rect4;
            bg.type = Image.Type.Sliced;
            bg.color = checkedOn ? Ui.PopoverRowChecked : new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;

            var ev = row.gameObject.AddComponent<PopoverRowEvents>();
            ev.Background = bg;
            ev.NormalColor = bg.color;
            ev.HoverColor = checkedOn ? Ui.PopoverRowCheckedHover : Ui.PopoverRowHover;
            ev.OnClick = onClick;

            var box = Ui.Panel(row, "Check", checkedOn ? Ui.CheckOnBg : Ui.CheckOffBg, checkedOn ? Ui.CheckOnRim : Ui.CheckOffRim, Ui.Rect4, Ui.Border4, out _);
            Ui.Pin(box.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(5f, 0f), new Vector2(13f, 13f));
            if (checkedOn) {
                var mark = Ui.Box(box.transform, "Mark", Ui.CheckMark, Ui.CheckIcon);
                Ui.Inset(mark.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);
            }

            var cnt = Ui.Label(row, count.ToString(), 10, checkedOn ? Ui.AccentText : Ui.TextSubtle, TextAnchor.MiddleRight);
            Ui.Inset(cnt.rectTransform, 2f, 0f, 5f, 0f);
            float rightPad = cnt.preferredWidth + 9f;

            bool dim = count == 0 && !checkedOn;
            Color textColor = checkedOn ? Ui.AccentText : (dim ? Ui.TextSubtle : (dotColor ?? Ui.TextBody));
            var lbl = Ui.Label(row, text, 11, textColor);
            if (checkedOn) lbl.fontStyle = FontStyle.Bold;
            Ui.Inset(lbl.rectTransform, 22f, 0f, rightPad, 0f);
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.verticalOverflow = VerticalWrapMode.Truncate;
            fitLabels.Add(lbl);
        }

        // A label that can be longer than its row is cut with ".." once the layout has given the row its
        // width. Until then it wraps and hides the rest, which cut a name between two words with no mark.
        readonly List<Text> fitLabels = new List<Text>();

        void FitCollectedLabels(int minSize) {
            foreach (var label in fitLabels) {
                if (!label) continue;
                float w = label.rectTransform.rect.width;
                if (w > 8f) HamOptionsUi.Fit(label, w, minSize);
            }
            fitLabels.Clear();
        }

        void AddRadioRow(string text, bool selected, Action onClick) {
            var row = Ui.Node("SortItem", popoverListContent);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 26f;
            le.preferredHeight = 26f;

            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rect4;
            bg.type = Image.Type.Sliced;
            bg.color = selected ? Ui.PopoverRowChecked : new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;

            var ev = row.gameObject.AddComponent<PopoverRowEvents>();
            ev.Background = bg;
            ev.NormalColor = bg.color;
            ev.HoverColor = selected ? Ui.PopoverRowCheckedHover : Ui.PopoverRowHover;
            ev.OnClick = onClick;

            if (selected) {
                var mark = Ui.Box(row, "Mark", Ui.Accent, Ui.CheckIcon);
                Ui.Pin(mark.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(8f, 0f), new Vector2(11f, 11f));
            }

            var lbl = Ui.Label(row, text, 11, selected ? Ui.AccentText : Ui.TextBody);
            if (selected) lbl.fontStyle = FontStyle.Bold;
            Ui.Inset(lbl.rectTransform, 25f, 0f, 9f, 0f);
        }

        void AddPopoverEmpty(string text) {
            var row = Ui.Node("Empty", popoverListContent);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 44f;
            le.preferredHeight = 44f;
            var lbl = Ui.Label(row, text, 12, Ui.TextSubtle, TextAnchor.MiddleCenter);
            Ui.Inset(lbl.rectTransform, 8f, 0f, 8f, 0f);
        }

        // ---- data loading & band layout ----

        internal void ReloadAll() {
            ReloadAll(false);
        }

        void ReloadAll(bool resetScroll) {
            if (EClass._zone == null) return;
            shiftCacheThing = null;
            shiftCacheBox = null;
            shiftDestRenderedBox = null;
            IsLive = StorageData.IsLiveZone();

            if (IsLive) {
                Boxes = StorageData.ScanBoxes(true);
                RecordScanPosition();
            } else {
                Boxes = new List<StorageBox>();
                lastScanZone = null;
            }
            OtherSnapshots = Snapshots.ListOtherZones();

            allLiveEntries = IsLive ? StorageData.CollectLiveEntries(Boxes) : new List<StorageEntry>();
            allLiveCategories = StorageData.BuildCategories(allLiveEntries);

            ApplySelectionAndRender(resetScroll);
        }

        void RecordScanPosition() {
            lastScanZone = EClass._zone;
            if (EClass.pc != null && EClass.pc.pos != null) {
                lastScanPcX = EClass.pc.pos.x;
                lastScanPcZ = EClass.pc.pos.z;
            } else {
                lastScanPcX = int.MinValue;
                lastScanPcZ = int.MinValue;
            }
        }

        bool CanReuseScannedBoxes() {
            if (!IsLive || !StorageData.IsLiveZone()) return false;
            if (!ReferenceEquals(EClass._zone, lastScanZone)) return false;
            if (EClass.pc == null || EClass.pc.pos == null || EClass.pc.pos.x != lastScanPcX || EClass.pc.pos.z != lastScanPcZ) return false;
            for (int i = 0; i < Boxes.Count; i++) {
                var b = Boxes[i];
                if (b == null || b.Owner == null || b.Owner.isDestroyed || !b.Owner.IsInstalled || b.Backing == null || b.Backing.things == null) return false;
                bool lockedNow = b.Owner.c_lockLv > 0;
                if (lockedNow != (b.State == BoxState.Locked)) return false;
            }
            return true;
        }

        // Fast reload after an item transfer when the player has not moved and containers are intact,
        // avoiding A* pathfinding across every container in the base on each moved stack.
        internal void ReloadAfterTransfer() {
            if (!CanReuseScannedBoxes()) {
                ReloadAll(false);
                return;
            }
            shiftCacheThing = null;
            shiftCacheBox = null;
            shiftDestRenderedBox = null;
            for (int i = 0; i < Boxes.Count; i++) {
                var b = Boxes[i];
                b.Used = b.Backing.things.Count;
                b.Capacity = b.Backing.things.MaxCapacity;
            }
            allLiveEntries = StorageData.CollectLiveEntries(Boxes);
            allLiveCategories = StorageData.BuildCategories(allLiveEntries);
            ApplySelectionAndRender(false);
        }

        bool BoxesStillMatch() {
            if (IsLive != StorageData.IsLiveZone()) return false;
            if (IsLive) {
                if (!ReferenceEquals(EClass._zone, lastScanZone)) return false;
                if (EClass.pc == null || EClass.pc.pos == null || EClass.pc.pos.x != lastScanPcX || EClass.pc.pos.z != lastScanPcZ) return false;
            }
            for (int i = 0; i < Boxes.Count; i++) {
                var b = Boxes[i];
                if (b == null || b.Owner == null || b.Owner.isDestroyed || !b.Owner.IsInstalled || b.Backing == null || b.Backing.things == null) return false;
                if (b.Backing.things.Count != b.Used) return false;
                if ((b.Owner.c_lockLv > 0) != (b.State == BoxState.Locked)) return false;
            }
            return true;
        }

        void ApplySelectionChange(bool resetScroll) {
            if (!BoxesStillMatch()) {
                ReloadAll(resetScroll);
                return;
            }
            shiftCacheThing = null;
            shiftCacheBox = null;
            ApplySelectionAndRender(resetScroll);
        }

        void ApplySelectionAndRender(bool resetScroll) {
            ResolveSelection(allLiveEntries);
            ScopeCategories = selectedBox == null && selectedSnapshot == null && IsLive
                ? allLiveCategories
                : StorageData.BuildCategories(ScopeEntries);
            selectedCategories.RemoveWhere(id => !ScopeCategories.Any(c => c.Id == id));

            effectsDirty = true;
            if (selectedEffects.Count > 0) {
                var available = Effects;
                selectedEffects.RemoveWhere(id => !available.Any(e => e.Id == id));
            }

            if (renaming && !CanRenameSelectedBox) FinishRename(true);

            RebuildToolbarLabels();
            RebuildSidebar(allLiveEntries.Count);
            RebuildActionBar();
            ApplyFilterAndRender(resetScroll);
            if (HasOpenPopover) RebuildPopoverBody();
        }

        void ResolveSelection(List<StorageEntry> allLive) {
            selectedBox = null;
            selectedSnapshot = null;

            if (!string.IsNullOrEmpty(lastNode) && lastNode.StartsWith("snap:", StringComparison.Ordinal)) {
                string raw = lastNode.Substring(5);
                selectedSnapshot = OtherSnapshots.Find(s => s.ZoneUid.ToString() == raw);
                if (selectedSnapshot != null) {
                    ScopeEntries = Snapshots.ToEntries(selectedSnapshot);
                    return;
                }
            }

            if (IsLive) {
                if (!string.IsNullOrEmpty(lastNode) && lastNode.StartsWith("box:", StringComparison.Ordinal)) {
                    selectedBox = Boxes.Find(b => b.Key == lastNode);
                    if (selectedBox != null) {
                        ScopeEntries = allLive.FindAll(e => e.Box == selectedBox);
                        return;
                    }
                }
                lastNode = "all";
                ScopeEntries = allLive;
                return;
            }

            if (OtherSnapshots.Count > 0) {
                selectedSnapshot = OtherSnapshots[0];
                lastNode = "snap:" + selectedSnapshot.ZoneUid;
                ScopeEntries = Snapshots.ToEntries(selectedSnapshot);
            } else {
                lastNode = "none";
                ScopeEntries = new List<StorageEntry>();
            }
        }

        void ApplyFilterAndRender(bool resetScroll) {
            VisibleEntries = StorageData.FilterAndSort(ScopeEntries, selectedCategories, appliedQuery, selectedStatuses, matchAllStatuses, selectedEffects, matchAllEffects, lastSort, lastDescending);
            bool collapse = Plugin.Instance && Plugin.Instance.GroupSame.Value;

            if (IsSectionedView) {
                VisibleGroups = new List<StorageGroup>();
                var byBox = new Dictionary<StorageBox, List<StorageEntry>>();
                foreach (var e in VisibleEntries) {
                    if (e.Box == null) continue;
                    if (!byBox.TryGetValue(e.Box, out var list)) {
                        list = new List<StorageEntry>();
                        byBox[e.Box] = list;
                    }
                    list.Add(e);
                }
                bool filtering = HasItemNarrowFilter;
                foreach (var box in Boxes) {
                    if (box.State == BoxState.Locked) continue;
                    byBox.TryGetValue(box, out var list);
                    int count = list != null ? list.Count : 0;
                    if (filtering && count == 0) continue;
                    if (!box.Ready && count == 0) continue;
                    if (count > 0) VisibleGroups.AddRange(StorageData.GroupEntries(list, collapse));
                }
            } else {
                VisibleGroups = StorageData.GroupEntries(VisibleEntries, collapse);
            }

            if (expandedGroupKey != null && FindExpandedGroup() == null) expandedGroupKey = null;
            RebuildGroupStrip();
            LayoutRightColumn();
            UpdateHeaderGauge();
            RebuildBandsAndMetrics(resetScroll);
            if (resetScroll) {
                pendingScrollBoxKey = null;
            } else if (!string.IsNullOrEmpty(pendingScrollBoxKey)) {
                string scrollKey = pendingScrollBoxKey;
                pendingScrollBoxKey = null;
                ScrollToSection(scrollKey);
            }
            UpdateEmptyText();
            bagRejectMarksVersion++;
            RenderVisibleBands(true);
        }

        float MainViewportHeight() {
            if (mainViewport && mainViewport.rect.height > 40f) return mainViewport.rect.height;
            if (mainWell && mainWell.sizeDelta.y > 40f + WellPad * 2f) return mainWell.sizeDelta.y - WellPad * 2f;
            return DefaultRows * cellSize + (DefaultRows - 1) * CellGap;
        }

        void RebuildBandsAndMetrics(bool resetScroll) {
            bands.Clear();
            sectionSpans.Clear();
            hoveredSectionBox = null;
            if (!mainContent) return;

            float viewH = MainViewportHeight();
            float y = 0f;

            if (IsSectionedView) {
                bool filtering = HasItemNarrowFilter;
                var ranges = new Dictionary<StorageBox, int[]>();
                for (int i = 0; i < VisibleGroups.Count; i++) {
                    var box = VisibleGroups[i].Lead.Box;
                    if (box == null) continue;
                    if (!ranges.TryGetValue(box, out var r)) ranges[box] = new[] { i, 1 };
                    else r[1]++;
                }
                foreach (var box in Boxes) {
                    if (box.State == BoxState.Locked) continue;
                    bool has = ranges.TryGetValue(box, out var range);
                    int count = has ? range[1] : 0;
                    if (filtering && count == 0) continue;
                    if (!box.Ready && count == 0) continue;

                    if (bands.Count > 0) y += SectionGap;
                    float topY = y;
                    bands.Add(new GridBand { Kind = BandKind.SectionHeader, Y = y, Height = SectionHeadHeight, Box = box, MatchCount = count });
                    y += SectionHeadHeight + SectionHeadGap;

                    if (count > 0) {
                        int offset = range[0];
                        int rows = Mathf.CeilToInt((float)count / gridColumns);
                        for (int r = 0; r < rows; r++) {
                            int rowOffset = offset + r * gridColumns;
                            int rowCount = Math.Min(gridColumns, count - r * gridColumns);
                            bands.Add(new GridBand { Kind = BandKind.SlotRow, Y = y, Height = cellSize, Box = box, GroupOffset = rowOffset, Count = rowCount });
                            y += cellSize + (r + 1 < rows ? CellGap : 0f);
                        }
                    } else {
                        bands.Add(new GridBand { Kind = BandKind.EmptyDrop, Y = y, Height = SectionEmptyHeight, Box = box });
                        y += SectionEmptyHeight;
                    }
                    sectionSpans.Add(new SectionSpan { Box = box, TopY = topY, BottomY = y });
                }
            } else if (VisibleGroups.Count > 0) {
                int minRows = Mathf.Max(1, Mathf.FloorToInt((viewH + CellGap) / cellPitch));
                int dataRows = Mathf.CeilToInt((float)VisibleGroups.Count / gridColumns);
                int totalRows = Mathf.Max(minRows, dataRows);
                for (int r = 0; r < totalRows; r++) {
                    int rowOffset = r * gridColumns;
                    int rowCount = Math.Max(0, Math.Min(gridColumns, VisibleGroups.Count - rowOffset));
                    bands.Add(new GridBand { Kind = BandKind.SlotRow, Y = y, Height = cellSize, Box = selectedBox, GroupOffset = rowOffset, Count = rowCount });
                    y += cellSize + (r + 1 < totalRows ? CellGap : 0f);
                }
            }

            totalContentHeight = y;
            mainContent.sizeDelta = new Vector2(0f, totalContentHeight);
            if (resetScroll) mainContent.anchoredPosition = Vector2.zero;
            else {
                float limit = Mathf.Max(0f, totalContentHeight - viewH);
                mainContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(mainContent.anchoredPosition.y, 0f, limit));
            }
        }

        void UpdateEmptyText() {
            if (bands.Count > 0) { emptyLabel.text = ""; return; }
            if (!IsLive && OtherSnapshots.Count == 0) {
                emptyLabel.text = StorageText.T("아직 기록된 거점이 없다. 내 거점에서 똑똑한 창고를 열면 기록된다.");
            } else if (selectedBox != null && selectedBox.State == BoxState.Locked) {
                emptyLabel.text = StorageText.T("잠겨 있는 상자다. 자물쇠를 열어야 볼 수 있다.");
            } else if (ScopeEntries.Count == 0) {
                emptyLabel.text = StorageText.T("비어 있다.");
            } else {
                emptyLabel.text = StorageText.T("조건에 맞는 물건이 없다.");
            }
        }

        // ---- header identity & refined capacity gauge ----

        bool gaugeShowsBar;
        bool filterNarrowed;
        float gaugeRatio;

        void ResolveHeaderIdentity(out string title) {
            if (selectedSnapshot != null) {
                title = selectedSnapshot.IsTent ? StorageText.T("[텐트] {0}", selectedSnapshot.ZoneName) : selectedSnapshot.ZoneName;
                Ui.DrawCardRowIcon(emblemIcon, selectedSnapshot.IsTent ? "tent" : "chest3");
                return;
            }
            if (!IsLive) {
                title = StorageText.T("다른 거점");
                Ui.DrawCardRowIcon(emblemIcon, "chest3");
                return;
            }
            if (selectedBox != null) {
                title = selectedBox.Name;
                Ui.DrawThingIcon(emblemIcon, selectedBox.Owner);
                return;
            }
            if (selectedCategories.Count > 0) {
                var first = ScopeCategories.Find(c => selectedCategories.Contains(c.Id));
                if (first != null) {
                    title = selectedCategories.Count == 1
                        ? first.Name
                        : StorageText.T("{0} 외 {1}건", first.Name, selectedCategories.Count - 1);
                    if (first.SampleThing != null) Ui.DrawThingIcon(emblemIcon, first.SampleThing);
                    else if (first.SampleRow != null) Ui.DrawRenderRowIcon(emblemIcon, first.SampleRow, first.SampleTint);
                    else Ui.DrawCardRowIcon(emblemIcon, "chest3");
                    return;
                }
            }
            title = StorageText.T("모두");
            Ui.DrawCardRowIcon(emblemIcon, "chest3");
        }

        void UpdateHeaderGauge() {
            ResolveHeaderIdentity(out string title);
            if (titleLabel) titleLabel.text = title.Replace('·', '/');

            bool narrowed = IsLive && selectedSnapshot == null && VisibleEntries.Count != ScopeEntries.Count;
            filterNarrowed = narrowed;
            filterBadgeRoot.gameObject.SetActive(narrowed);
            if (narrowed) {
                filterBadgeLabel.text = StorageText.T("{0}개 표시", VisibleEntries.Count);
            }

            if (selectedSnapshot != null) {
                gaugeShowsBar = false;
                gaugePrimary.color = Ui.Info;
                gaugePrimary.text = selectedSnapshot.IsTent ? StorageText.T("텐트 기록") : StorageText.T("읽기 전용");
                gaugeSecondary.color = Ui.TextMuted;
                // The date stands in brackets: after a slash, "165 / 486/4/28" read as a count out of a total.
                gaugeSecondary.text = StorageText.T("{0}개", VisibleEntries.Count)
                    + (string.IsNullOrEmpty(selectedSnapshot.CapturedDate) ? "" : "  (" + selectedSnapshot.CapturedDate + ")");
            } else if (!IsLive) {
                gaugeShowsBar = false;
                gaugePrimary.color = Ui.Info;
                gaugePrimary.text = StorageText.T("읽기 전용");
                gaugeSecondary.text = "";
            } else if (selectedBox != null && !selectedBox.Ready) {
                gaugeShowsBar = false;
                gaugePrimary.color = Ui.Bad;
                gaugeSecondary.color = Ui.TextMuted;
                if (selectedBox.State == BoxState.Locked) {
                    gaugePrimary.text = StorageText.T("잠김");
                    gaugeSecondary.text = "";
                } else {
                    gaugePrimary.text = StorageText.T("길 막힘");
                    gaugeSecondary.text = selectedBox.Used + " / " + selectedBox.Capacity;
                }
            } else {
                int used = 0, cap = 0;
                if (selectedBox != null) {
                    used = selectedBox.Used;
                    cap = selectedBox.Capacity;
                } else {
                    foreach (var b in Boxes) {
                        if (!b.Ready) continue;
                        used += b.Used;
                        cap += b.Capacity;
                    }
                }
                gaugeShowsBar = true;
                gaugeRatio = cap > 0 ? Mathf.Clamp01((float)used / cap) : 0f;
                gaugeBarFillImg.color = Ui.CapacityBarColor(gaugeRatio);
                gaugePrimary.color = Ui.TextPrimary;
                gaugePrimary.text = used.ToString();
                gaugeSecondary.color = Ui.TextSubtle;
                gaugeSecondary.text = "/ " + cap;
            }
            LayoutHeaderTitleAndGauge();
        }

        void LayoutHeaderTitleAndGauge() {
            if (!titleBtnRect || !gaugeRoot) return;
            bool editable = CanRenameSelectedBox;
            if (titleHoverBg) titleHoverBg.raycastTarget = editable;
            if (titleTrigger) {
                titleTrigger.Editable = editable;
                titleTrigger.ApplyIdle();
            }
            if (titlePencil) titlePencil.gameObject.SetActive(editable);
            if (titleLabel) Ui.Inset(titleLabel.rectTransform, 6f, 0f, editable ? 20f : 6f, 0f);

            // Close, the gear and their divider, then the action buttons at the width their words take.
            float rightReserve = 78f + (actionBarWidth > 0f ? actionBarWidth + 4f : 0f);

            gaugeBarTrack.gameObject.SetActive(gaugeShowsBar);
            gaugePrimary.fontSize = gaugeShowsBar ? 12 : 11;
            gaugeSecondary.fontSize = 10;
            float pW = Mathf.Ceil(gaugePrimary.preferredWidth);
            float sW = string.IsNullOrEmpty(gaugeSecondary.text) ? 0f : Mathf.Ceil(gaugeSecondary.preferredWidth);
            float secGap = sW > 0f ? (gaugeShowsBar ? 3f : 6f) : 0f;
            float gaugeW = Mathf.Max(gaugeShowsBar ? 48f : 0f, pW + secGap + sW);
            if (gaugeShowsBar) {
                float fillW = gaugeRatio <= 0f ? 0f : Mathf.Max(2f, Mathf.Round(gaugeW * gaugeRatio));
                Ui.Pin(gaugeBarTrack, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0f, -8f), new Vector2(gaugeW, 3f));
                gaugeBarFill.sizeDelta = new Vector2(fillW, 0f);
            }

            // Asked of the filter, not of the tag: a window too narrow for the tag hides it, and the tag
            // has to come back when the window grows again.
            bool showFilter = filterBadgeRoot && filterNarrowed;
            float filterW = showFilter ? Mathf.Ceil(filterBadgeLabel.preferredWidth) + 12f : 0f;

            float avail = Mathf.Max(130f, windowWidth - TitleLeft - rightReserve - 10f);
            float titleW;
            if (renaming) {
                titleW = Mathf.Clamp(196f, 100f, Mathf.Max(100f, avail - gaugeW - 14f));
                renameRoot.sizeDelta = new Vector2(titleW, 25f);
            } else {
                titleLabel.fontSize = 14;
                float pad = editable ? 26f : 12f;
                float maxTitleW = Mathf.Max(72f, avail - gaugeW - (showFilter ? filterW + 8f : 0f) - 16f);
                titleW = Mathf.Clamp(Mathf.Ceil(titleLabel.preferredWidth) + pad, 44f, maxTitleW);
                titleBtnRect.sizeDelta = new Vector2(titleW, 26f);
                HamOptionsUi.Fit(titleLabel, Mathf.Max(34f, titleW - pad + 2f), 10);
            }

            float sepX = TitleLeft + titleW + 6f;
            float gx = sepX + 9f;
            float maxGaugeW = Mathf.Max(48f, windowWidth - gx - rightReserve - 6f);
            bool hideGauge = maxGaugeW < gaugeW - 4f;
            if (headerSep) {
                headerSep.gameObject.SetActive(!hideGauge);
                headerSep.rectTransform.anchoredPosition = new Vector2(sepX, 0f);
            }
            gaugeRoot.gameObject.SetActive(!hideGauge);
            if (!hideGauge) {
                float textY = gaugeShowsBar ? 3f : 0f;
                Ui.Pin(gaugeRoot, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(gx, 0f), new Vector2(gaugeW, 26f));
                Ui.Pin(gaugePrimary.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0f, textY), new Vector2(pW + 2f, 18f));
                if (sW > 0f) {
                    Ui.Pin(gaugeSecondary.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(pW + secGap, textY - .5f), new Vector2(sW + 2f, 18f));
                }
            }
            if (showFilter) {
                float fx = hideGauge ? (TitleLeft + titleW + 8f) : (gx + gaugeW + 9f);
                bool fits = fx + filterW <= windowWidth - rightReserve - 4f;
                filterBadgeRoot.gameObject.SetActive(fits);
                if (fits) {
                    Ui.Pin(filterBadgeRoot, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(fx, 0f), new Vector2(filterW, 19f));
                }
            }
        }

        // ---- toolbar labels & actions ----

        void RebuildToolbarLabels() {
            float maxChip = windowWidth < 620f ? 74f : 104f;

            string stText = StorageText.T("상태");
            if (selectedStatuses.Count == 1) stText = StatusLabel(selectedStatuses.First());
            else if (selectedStatuses.Count > 1) stText = StorageText.T("상태") + " (" + selectedStatuses.Count + ")";
            Ui.RestyleDropdown(statusBtn, statusBtnLabel, statusBtnRim, statusChevron, stText, selectedStatuses.Count > 0, openPopover == PopoverKind.Status, 48f, maxChip);

            string effText = StorageText.T("효과");
            if (selectedEffects.Count == 1) {
                int id = selectedEffects.First();
                if (EClass.sources.elements.map.TryGetValue(id, out var row)) effText = row.GetName();
            } else if (selectedEffects.Count > 1) {
                effText = StorageText.T("효과") + " (" + selectedEffects.Count + ")";
            }
            Ui.RestyleDropdown(effectBtn, effectBtnLabel, effectBtnRim, effectChevron, effText, selectedEffects.Count > 0, openPopover == PopoverKind.Effect, 48f, maxChip);

            bool customSort = lastSort != SortKind.Category || lastDescending;
            string sortText = customSort ? SortLabel(lastSort) + (lastDescending ? " ↓" : "") : StorageText.T("정렬");
            Ui.RestyleDropdown(sortBtn, sortBtnLabel, sortBtnRim, sortChevron, sortText, customSort, openPopover == PopoverKind.Sort, 48f, maxChip);

            bool grouped = Plugin.Instance && Plugin.Instance.GroupSame.Value;
            Ui.RestyleChip(groupBtn, groupBtnLabel, groupBtnRim, StorageText.T("묶기"), grouped);
            if (resetBtn) Ui.RestyleChip(resetBtn, resetBtnLabel, resetBtnRim, StorageText.T("초기화"), false);
            LayoutToolbar();
        }

        static string SortLabel(SortKind sort) {
            switch (sort) {
                case SortKind.Name: return StorageText.T("이름");
                case SortKind.Count: return StorageText.T("개수");
                case SortKind.Value: return StorageText.T("가치");
                case SortKind.Weight: return StorageText.T("무게");
                case SortKind.Quality: return StorageText.T("품질");
                case SortKind.Freshness: return StorageText.T("신선도");
                case SortKind.Container: return StorageText.T("상자");
                default: return StorageText.T("분류");
            }
        }

        static string StatusLabel(StatusFilter status) {
            switch (status) {
                case StatusFilter.Blessed: return StorageText.T("축복");
                case StatusFilter.Cursed: return StorageText.T("저주");
                case StatusFilter.Unidentified: return StorageText.T("미감정");
                case StatusFilter.Rotting: return StorageText.T("상함");
                case StatusFilter.Important: return StorageText.T("중요");
                case StatusFilter.Socketed: return StorageText.T("소켓");
                case StatusFilter.Gene: return StorageText.T("유전자");
                default: return StorageText.T("모두");
            }
        }

        void OnSearchEndEdit() {
            inputEndFrame = Time.frameCount;
            string kept = searchTyped;
            searchTyped = null;
            if (searchField && searchField.wasCanceled && kept != null && searchField.text != kept) {
                settingSearch = true;
                searchField.SetTextSafe(kept);
                settingSearch = false;
                lastQuery = kept;
                appliedQuery = kept;
            }
            ClearSelectedIf(searchField ? searchField.gameObject : null);
        }

        void OnPopoverSearchEndEdit() {
            inputEndFrame = Time.frameCount;
            string kept = popoverSearchTyped;
            popoverSearchTyped = null;
            if (popoverSearchField && popoverSearchField.wasCanceled && kept != null && popoverSearchField.text != kept) {
                settingPopoverSearch = true;
                popoverSearchField.SetTextSafe(kept);
                settingPopoverSearch = false;
                effectSearchQuery = kept;
                appliedEffectQuery = kept;
            }
            ClearSelectedIf(popoverSearchField ? popoverSearchField.gameObject : null);
        }

        internal void SetSearch(string value) {
            lastQuery = value ?? "";
            if (searchField && searchField.text != lastQuery) {
                settingSearch = true;
                searchField.SetTextSafe(lastQuery);
                settingSearch = false;
            }
            if (!searchField || !searchField.isFocused) searchTyped = null;
            appliedQuery = LiveFieldText(searchField, lastQuery);
            if (clearSearchBtn) clearSearchBtn.SetActive(!string.IsNullOrEmpty(appliedQuery));
            LayoutToolbar();
            ApplyFilterAndRender(true);
        }

        internal void SetGroupMode(bool on) {
            if (!Plugin.Instance) return;
            Plugin.Instance.GroupSame.Value = on;
            if (!on) expandedGroupKey = null;
            RebuildToolbarLabels();
            ApplyFilterAndRender(false);
        }

        void ToggleGroupMode() {
            SE.Tab();
            SetGroupMode(!(Plugin.Instance && Plugin.Instance.GroupSame.Value));
        }

        void RebuildActionBar() {
            ClearPlainChildren(actionBar);
            actionBarWidth = 0f;
            if (IsLive) {
                var made = new List<Button>();
                if (selectedBox != null && selectedBox.State != BoxState.Locked) {
                    var box = selectedBox;
                    if (box.Ready && !Plugin.ReadOnly)
                        made.Add(Ui.ChipButton(actionBar, "OpenBoxBtn", StorageText.T("열기"), 42f, 24f, false, () => OpenVanillaBox(box), out _, out _));
                    made.Add(Ui.ChipButton(actionBar, "WalkBoxBtn", StorageText.T("이동"), 42f, 24f, false, () => WalkToBox(box, false), out _, out _));
                }
                if (selectedSnapshot == null && !Plugin.ReadOnly) {
                    made.Add(Ui.ChipButton(actionBar, "DumpBtn", StorageText.T("일괄 정리"), 56f, 24f, false, DoBulkDump, out _, out _));
                }
                foreach (var b in made) actionBarWidth += Ui.WidthOf(b);
                actionBarWidth += Mathf.Max(0, made.Count - 1) * 4f;
            }
            actionBar.sizeDelta = new Vector2(Mathf.Max(1f, actionBarWidth), 24f);
            LayoutHeaderTitleAndGauge();
        }

        // ---- sidebar ----

        sealed class SideSpec {
            internal string Key, Name, Right;
            internal Thing IconThing;
            internal RenderRow IconRow;
            internal int IconTint;
            internal Color Color;
            internal Color RightColor;
            internal bool Star;
            internal bool Selected;
            internal bool IsSnapshot;
            internal StorageBox DropBox;
            internal StorageBox ConfigBox;
            internal StorageBox WalkBox;
            internal Action OnClick, OnRightClick;
        }

        void RebuildSidebar(int totalLive = -1) {
            if (!sideContent) return;
            SetHoveredDropBox(null, null);
            shiftPreviewRow = null;
            sideBoxRows.Clear();
            ClearPlainChildren(sideContent);
            fitLabels.Clear();
            if (totalLive < 0) {
                totalLive = 0;
                foreach (var b in Boxes) if (b.State != BoxState.Locked) totalLive += b.Used;
            }

            bool inAllScope = IsLive && selectedBox == null && selectedSnapshot == null;
            var boxSpecs = new List<SideSpec>();
            foreach (var box in Boxes) {
                var target = box;
                bool selected = selectedBox != null && selectedBox.Key == box.Key;
                bool filtered = StorageTransfer.HasCustomDistribution(box);
                string right = box.State == BoxState.Locked ? StorageText.T("잠김")
                    : box.State == BoxState.Blocked ? StorageText.T("길 막힘")
                    : box.Used + "/" + box.Capacity;
                boxSpecs.Add(new SideSpec {
                    Key = box.Key,
                    Name = box.Name,
                    Right = right,
                    IconThing = box.Owner,
                    IconRow = box.Owner.sourceRenderCard,
                    IconTint = box.Owner.colorInt,
                    Color = box.Ready ? Ui.TextBody : Ui.Bad,
                    RightColor = !box.Ready ? Ui.Bad : (filtered ? Ui.Accent : (selected ? Ui.TextBody : Ui.TextSubtle)),
                    Star = true,
                    Selected = selected,
                    DropBox = box.Ready ? box : null,
                    ConfigBox = ContainerConfig.CanConfigure(box) ? box : null,
                    WalkBox = box.State != BoxState.Locked ? box : null,
                    OnClick = () => SelectNode(target.Key),
                    OnRightClick = () => OpenBoxContextMenu(target)
                });
            }

            var catSpecs = new List<SideSpec>();
            foreach (var cat in allLiveCategories) {
                string cid = cat.Id;
                bool selected = inAllScope && selectedCategories.Contains(cid);
                catSpecs.Add(new SideSpec {
                    Key = "cat:" + cid,
                    Name = cat.Name,
                    Right = cat.Count.ToString(),
                    IconThing = cat.SampleThing,
                    IconRow = cat.SampleRow,
                    IconTint = cat.SampleTint,
                    Color = Ui.TextBody,
                    RightColor = selected ? Ui.TextBody : Ui.TextSubtle,
                    Star = true,
                    Selected = selected,
                    OnClick = () => OnSidebarCategoryClick(cid)
                });
            }

            var snapSpecs = new List<SideSpec>();
            EClass.sources.cards.map.TryGetValue("chest3", out var chestRow);
            EClass.sources.cards.map.TryGetValue("tent", out var tentRow);
            foreach (var snap in OtherSnapshots) {
                var target = snap;
                bool selected = selectedSnapshot != null && selectedSnapshot.ZoneUid == snap.ZoneUid;
                var row = snap.IsTent && tentRow != null ? tentRow : chestRow;
                snapSpecs.Add(new SideSpec {
                    Key = "snap:" + snap.ZoneUid,
                    Name = snap.IsTent ? StorageText.T("[텐트] {0}", snap.ZoneName) : snap.ZoneName,
                    Right = Snapshots.CountVisibleItems(snap).ToString(),
                    IconRow = row,
                    IconTint = row != null ? row.GetColorInt(row.DefaultMaterial) : 0,
                    Color = Ui.Info,
                    RightColor = selected ? Ui.Info : Ui.TextSubtle,
                    Star = false,
                    Selected = selected,
                    IsSnapshot = true,
                    OnClick = () => SelectNode("snap:" + target.ZoneUid),
                    OnRightClick = () => OpenSnapshotContextMenu(target)
                });
            }

            if (IsLive) {
                bool allSel = inAllScope && selectedCategories.Count == 0;
                AddSideRow(new SideSpec {
                    Key = "all",
                    Name = StorageText.T("모두"),
                    Right = totalLive.ToString(),
                    Color = Ui.TextPrimary,
                    RightColor = allSel ? Ui.TextBody : Ui.TextSubtle,
                    Star = false,
                    Selected = allSel,
                    OnClick = () => SelectNode("all")
                });
                var starred = new List<SideSpec>();
                foreach (string key in Favorites) {
                    var found = boxSpecs.Find(s => s.Key == key) ?? catSpecs.Find(s => s.Key == key);
                    if (found != null) starred.Add(found);
                }
                AddSideSection(StorageText.T("즐겨찾기"), starred);
                AddSideSection(StorageText.T("상자"), boxSpecs);
                AddSideSection(StorageText.T("분류"), catSpecs, StorageText.T("Ctrl+클릭: 다중"));
            }
            AddSideSection(StorageText.T("다른 거점"), snapSpecs);

            LayoutRebuilder.ForceRebuildLayoutImmediate(sideContent);
            FitCollectedLabels(11);
            float limit = Mathf.Max(0f, sideContent.rect.height - (sideViewport ? sideViewport.rect.height : 400f));
            sideContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(sideScrollY, 0f, limit));
        }

        void OnSidebarCategoryClick(string catId) {
            ClosePopover();
            if (renaming) FinishRename(false);
            pendingScrollBoxKey = null;
            bool additive = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            lastNode = "all";
            expandedGroupKey = null;
            if (additive) {
                if (!selectedCategories.Remove(catId)) selectedCategories.Add(catId);
            } else {
                selectedCategories.Clear();
                selectedCategories.Add(catId);
            }
            ApplySelectionChange(true);
        }

        void AddSideSection(string title, List<SideSpec> specs, string hint = null) {
            if (specs.Count == 0) return;
            var header = Ui.Node("Section", sideContent);
            var le = header.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 23f;
            le.preferredHeight = 23f;
            var label = Ui.Label(header, title, 10, Ui.TextSubtle, TextAnchor.LowerLeft);
            label.fontStyle = FontStyle.Bold;
            Ui.Inset(label.rectTransform, 6f, 4f, 6f, 0f);
            if (!string.IsNullOrEmpty(hint)) {
                var hLbl = Ui.Label(header, hint, 9, new Color(Ui.TextSubtle.r, Ui.TextSubtle.g, Ui.TextSubtle.b, .72f), TextAnchor.LowerRight);
                Ui.Inset(hLbl.rectTransform, 44f, 4f, 5f, 0f);
            }
            var rule = Ui.Box(header, "Rule", new Color(Ui.Hairline.r, Ui.Hairline.g, Ui.Hairline.b, .62f));
            Ui.Pin(rule.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0f, 1f), new Vector2(-10f, 1f));
            foreach (var spec in specs) AddSideRow(spec);
        }

        void AddSideRow(SideSpec spec) {
            bool selected = spec.Selected;
            var row = Ui.Node(spec.Key, sideContent);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = SideRowHeight;
            le.preferredHeight = SideRowHeight;

            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = selected ? Ui.PanelGrad : Ui.Rect4;
            bg.type = selected ? Image.Type.Simple : Image.Type.Sliced;
            bg.raycastTarget = true;

            Image dropRim = null;
            if (spec.DropBox != null) {
                dropRim = Ui.Rim(row, "DropRim", Ui.SideDropRim, Ui.Border4);
                dropRim.enabled = false;
            }

            if (selected) {
                var topLine = Ui.Box(row, "SelTop", spec.IsSnapshot ? Ui.SideSnapTop : Ui.SideSelectedTop);
                Ui.Pin(topLine.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0f, 1f));
                var botLine = Ui.Box(row, "SelBot", Ui.GrooveDark);
                Ui.Pin(botLine.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0f, 1f));
            }

            var ev = row.gameObject.AddComponent<RowEvents>();
            ev.Background = bg;
            ev.DropRim = dropRim;
            ev.DropTargetBox = spec.DropBox;
            ev.NormalColor = selected ? (spec.IsSnapshot ? Ui.SideSnapSelected : Ui.SideSelected) : new Color(0f, 0f, 0f, 0f);
            ev.HoverColor = selected ? ev.NormalColor : Ui.SideHover;
            ev.DropColor = Ui.SideDropBg;
            ev.OnLeftClick = () => { SE.Tab(); spec.OnClick(); };
            ev.OnRightClick = spec.OnRightClick;
            ev.OnDragHover = SetHoveredDropBox;
            if (spec.DropBox != null) {
                sideBoxRows[spec.DropBox.Key] = ev;
            }

            var right = Ui.Label(row, spec.Right, 10, spec.RightColor, TextAnchor.MiddleRight);
            Ui.Inset(right.rectTransform, 3f, 0f, 7f, 0f);
            float rightPad = Mathf.Max(spec.ConfigBox != null ? 24f : 0f, right.preferredWidth + 10f);

            // Hovering a container row swaps its count for the Walk and gear buttons.
            float hoverPad = 0f;
            if (spec.ConfigBox != null || spec.WalkBox != null) {
                var actions = Ui.Node("Actions", row);
                Ui.Inset(actions, 0f, 0f, 0f, 0f);
                float x = 3f;
                if (spec.ConfigBox != null) {
                    var cfgTarget = spec.ConfigBox;
                    var gearBtn = Ui.IconButton(actions, "Gear", 20f, Ui.GearIcon, 12f, Ui.TextMuted, Ui.Accent, () => {
                        if (EClass.ui && EClass.ui.IsDragging) return;
                        Ui.HideTooltip();
                        OpenBoxConfig(cfgTarget);
                    }, false);
                    Ui.Pin((RectTransform)gearBtn.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-x, 0f), new Vector2(20f, 20f));
                    x += 20f + 2f;
                }
                if (spec.WalkBox != null) {
                    var walkTarget = spec.WalkBox;
                    var walkBtn = Ui.ChipButton(actions, "Walk", StorageText.T("이동"), 30f, 18f, false, () => {
                        if (EClass.ui && EClass.ui.IsDragging) return;
                        Ui.HideTooltip();
                        WalkToBox(walkTarget, false);
                    }, out _, out _);
                    var walkRect = (RectTransform)walkBtn.transform;
                    float w = walkRect.sizeDelta.x;
                    Ui.Pin(walkRect, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-x, 0f), new Vector2(w, 18f));
                    x += w;
                }
                hoverPad = x + 4f;
                actions.gameObject.SetActive(false);
                ev.HoverShowObj = actions.gameObject;
                ev.HoverHideObj = right.gameObject;
            }

            float leftPad = spec.Star ? 18f : 7f;
            if (spec.IconRow != null || spec.IconThing != null) {
                var icon = Ui.Box(row, "Icon", Color.white);
                if (spec.IconThing != null) Ui.DrawThingIcon(icon, spec.IconThing);
                else Ui.DrawRenderRowIcon(icon, spec.IconRow, spec.IconTint);
                Ui.PinIcon(icon, new Vector2(0, .5f), new Vector2(leftPad + SideIconSize * .5f, 0f), SideIconSize);
                leftPad += SideIconSize + 5f;
            }

            Color textCol = spec.Color == Ui.Bad ? Ui.Bad : (selected ? (spec.IsSnapshot ? Ui.Info : Ui.TextPrimary) : spec.Color);
            var label = Ui.Label(row, spec.Name, 12, textCol);
            if (selected) label.fontStyle = FontStyle.Bold;
            Ui.Inset(label.rectTransform, leftPad, 0f, rightPad, 0f);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            fitLabels.Add(label);
            if (hoverPad > rightPad) {
                // The buttons are wider than the count: cut the name shorter while they show.
                string fullName = spec.Name;
                float idleLeft = leftPad, idleRight = rightPad;
                ev.OnHoverSwap = showing => {
                    if (!label) return;
                    label.text = fullName;
                    label.fontSize = 12;
                    Ui.Inset(label.rectTransform, idleLeft, 0f, showing ? hoverPad : idleRight, 0f);
                    float w = label.rectTransform.rect.width;
                    if (w > 8f) HamOptionsUi.Fit(label, w, 11);
                };
            }

            if (spec.Star) {
                string key = spec.Key;
                bool on = Favorites.Contains(key);
                var star = Ui.Label(row, "★", 10, on ? Ui.StarOn : Ui.TextMuted, TextAnchor.MiddleCenter);
                star.raycastTarget = true;
                Ui.Pin(star.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(2f, 0f), new Vector2(14f, 0f));
                ev.HoverReveal = star;
                ev.RevealIdleAlpha = on ? 1f : 0f;
                var sbtn = star.gameObject.AddComponent<Button>();
                sbtn.targetGraphic = star;
                sbtn.navigation = new Navigation { mode = Navigation.Mode.None };
                sbtn.onClick.AddListener(() => Plugin.Guard("favorite", () => {
                    if (EClass.ui && EClass.ui.IsDragging) return;
                    SE.Click();
                    ToggleFavorite(key);
                    RebuildSidebar();
                }));
            }
            ev.ApplyIdle();
            if (spec.DropBox != null && selectedBox == null && SameBox(spec.DropBox, shiftPreviewBox)) {
                shiftPreviewRow = ev;
                ev.SetDropHighlight(true);
            }
        }

        internal void SelectNode(string key) {
            shiftPreviewOverride = null;
            pendingScrollBoxKey = null;
            ClosePopover();
            if (renaming) FinishRename(false);
            string k = key ?? "all";
            if (k.StartsWith("cat:", StringComparison.Ordinal)) {
                lastNode = "all";
                selectedCategories.Clear();
                selectedCategories.Add(k.Substring(4));
            } else {
                lastNode = k;
                selectedCategories.Clear();
            }
            expandedGroupKey = null;
            selectedEffects.Clear();
            ApplySelectionChange(true);
        }

        // ---- inline expanded bundle strip ----

        StorageGroup FindExpandedGroup() {
            if (string.IsNullOrEmpty(expandedGroupKey)) return null;
            var g = VisibleGroups.Find(x => x.Key == expandedGroupKey);
            return g != null && g.HasMultiple ? g : null;
        }

        void RebuildGroupStrip() {
            ClearGridChildren(groupStripContent, false);
            var group = FindExpandedGroup();
            if (group == null) return;
            stripTitle.fontSize = 12;
            stripTitle.text = StorageText.T("{0} ({1}묶음) - 드래그하거나 Shift+클릭", group.Lead.NameSingle, group.Entries.Count);
            HamOptionsUi.Fit(stripTitle, Mathf.Max(90f, rightWidth - stripCloseWidth - 26f), 10);

            foreach (var entry in group.Entries) {
                var slot = SpawnSlot(groupStripContent);
                if (!entry.IsSnapshot && entry.Thing != null && shiftMovedThings.Contains(entry.Thing)) BindEmptySlot(slot);
                else BindEntrySlot(slot, entry, 1, entry.Num, entry.Charges, false);
            }
        }

        internal bool ExpandGroupAt(int groupIndex) {
            if (groupIndex < 0 || groupIndex >= VisibleGroups.Count) return false;
            var g = VisibleGroups[groupIndex];
            if (!g.HasMultiple) return false;
            expandedGroupKey = expandedGroupKey == g.Key ? null : g.Key;
            RebuildGroupStrip();
            LayoutRightColumn();
            RebuildBandsAndMetrics(false);
            RenderVisibleBands(true);
            return expandedGroupKey != null;
        }

        // ---- virtualized bands (container headers, slot rows, empty drop bars) ----

        RectTransform PopFrom(List<RectTransform> pool, Func<RectTransform> factory) {
            if (pool.Count == 0) return factory();
            int last = pool.Count - 1;
            var rt = pool[last];
            pool.RemoveAt(last);
            return rt;
        }

        void RecycleBand(RectTransform rt) {
            BandKind kind = rt.name == "SecHead" ? BandKind.SectionHeader
                : (rt.name == "EmptyDrop" ? BandKind.EmptyDrop : BandKind.SlotRow);
            if (kind == BandKind.SlotRow) {
                for (int i = rt.childCount - 1; i >= 0; i--) {
                    var child = rt.GetChild(i);
                    if (IsActiveDragSlot(child) && dragPark) child.SetParent(dragPark, false);
                    else ResetSlot(child);
                }
                rt.gameObject.SetActive(false);
                slotRowPool.Add(rt);
            } else if (kind == BandKind.SectionHeader) {
                rt.gameObject.SetActive(false);
                sectionHeadPool.Add(rt);
            } else {
                rt.gameObject.SetActive(false);
                emptyDropPool.Add(rt);
            }
        }

        void ClearAllBandPools(bool forceDestroy) {
            foreach (var pair in activeBands) {
                var rt = pair.Value;
                if (rt.name == "GridRow") {
                    for (int i = rt.childCount - 1; i >= 0; i--) ParkOrDestroySlot(rt.GetChild(i), forceDestroy);
                }
                Destroy(rt.gameObject);
            }
            activeBands.Clear();
            foreach (var rt in slotRowPool) {
                for (int i = rt.childCount - 1; i >= 0; i--) ParkOrDestroySlot(rt.GetChild(i), forceDestroy);
                Destroy(rt.gameObject);
            }
            slotRowPool.Clear();
            foreach (var rt in sectionHeadPool) Destroy(rt.gameObject);
            sectionHeadPool.Clear();
            foreach (var rt in emptyDropPool) Destroy(rt.gameObject);
            emptyDropPool.Clear();
        }

        int lastVisFirst = -1, lastVisLast = -1;

        void RenderVisibleBands(bool force) {
            if (!mainViewport || !mainContent) return;
            float scrollY = Mathf.Max(0f, mainContent.anchoredPosition.y);
            float viewH = Mathf.Max(80f, MainViewportHeight());
            float minY = scrollY - cellPitch;
            float maxY = scrollY + viewH + cellPitch;

            int first = -1, last = -1;
            int lo = 0, hi = bands.Count;
            while (lo < hi) {
                int mid = lo + ((hi - lo) >> 1);
                if (bands[mid].Y + bands[mid].Height < minY) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo; i < bands.Count; i++) {
                var b = bands[i];
                if (b.Y > maxY) break;
                if (first < 0) first = i;
                last = i;
            }
            if (!force && first == lastVisFirst && last == lastVisLast) return;

            recycleBandIds.Clear();
            foreach (var pair in activeBands) {
                if (force || first < 0 || pair.Key < first || pair.Key > last) recycleBandIds.Add(pair.Key);
            }
            for (int i = 0; i < recycleBandIds.Count; i++) {
                int idx = recycleBandIds[i];
                var rt = activeBands[idx];
                activeBands.Remove(idx);
                RecycleBand(rt);
            }

            if (first >= 0) {
                for (int i = first; i <= last; i++) {
                    if (activeBands.ContainsKey(i)) continue;
                    var band = bands[i];
                    RectTransform rt;
                    if (band.Kind == BandKind.SectionHeader) {
                        rt = PopFrom(sectionHeadPool, CreateSectionHeader);
                        rt.gameObject.SetActive(true);
                        Ui.TopLeft(rt, 0f, band.Y, gridW, band.Height);
                        BindSectionHeader(rt, band);
                    } else if (band.Kind == BandKind.EmptyDrop) {
                        rt = PopFrom(emptyDropPool, CreateEmptyDrop);
                        rt.gameObject.SetActive(true);
                        Ui.TopLeft(rt, 0f, band.Y, gridW, band.Height);
                        ApplyEmptyDropHighlight(rt, ActiveFocusedSection != null && SameBox(band.Box, ActiveFocusedSection));
                    } else {
                        rt = PopFrom(slotRowPool, CreateSlotRow);
                        EnsureRowCells(rt);
                        rt.gameObject.SetActive(true);
                        Ui.TopLeft(rt, 0f, band.Y, gridW, band.Height);
                        BindSlotRow(rt, band);
                    }
                    activeBands[i] = rt;
                }
            }
            lastVisFirst = first;
            lastVisLast = last;
            UpdateSectionFocusRim(ActiveFocusedSection);
            UpdateShiftDestPill();
        }

        RectTransform CreateSectionHeader() {
            var bg = Ui.Box(mainContent, "SecHead", Ui.SectionHeadBg);
            bg.raycastTarget = true;
            var rt = bg.rectTransform;
            rt.gameObject.AddComponent<ScrollRelay>();
            var ev = rt.gameObject.AddComponent<RowEvents>();

            var icon = Ui.Box(rt, "Icon", Color.white);
            Ui.PinIcon(icon, new Vector2(0, .5f), new Vector2(14f, 0f), 20f);

            var title = Ui.Label(rt, "", 12, Ui.TextBody);
            title.name = "Title";
            title.fontStyle = FontStyle.Bold;
            title.verticalOverflow = VerticalWrapMode.Truncate;

            var rule = Ui.Box(rt, "Rule", Ui.SectionHeadRule);

            var cap = Ui.Label(rt, "", 10, Ui.TextSubtle, TextAnchor.MiddleRight);
            cap.name = "Cap";

            var gear = Ui.IconButton(rt, "Gear", 20f, Ui.GearIcon, 12f, Ui.TextSubtle, Ui.Accent, null, false);
            Ui.Pin((RectTransform)gear.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-3f, 0f), new Vector2(20f, 20f));

            var refs = rt.gameObject.AddComponent<SectionHeadRefs>();
            refs.Bg = bg;
            refs.Icon = icon;
            refs.Title = title;
            refs.RuleRect = rule.rectTransform;
            refs.RuleImg = rule;
            refs.Cap = cap;
            refs.GearBtn = gear;
            refs.Events = ev;
            return rt;
        }

        void BindSectionHeader(RectTransform rt, GridBand band) {
            var box = band.Box;
            var refs = rt.GetComponent<SectionHeadRefs>();
            var icon = refs ? refs.Icon : rt.Find("Icon").GetComponent<Image>();
            Ui.DrawThingIcon(icon, box.Owner);

            string heading = box.Name;
            if (!box.Ready) heading += "  [" + StorageText.T("길 막힘") + "]";

            bool canCfg = ContainerConfig.CanConfigure(box);
            var cap = refs ? refs.Cap : rt.Find("Cap").GetComponent<Text>();
            cap.color = box.Ready ? (StorageTransfer.HasCustomDistribution(box) ? Ui.Accent : Ui.TextSubtle) : Ui.Bad;
            cap.text = box.Used + "/" + box.Capacity;
            float capRight = canCfg ? 26f : 6f;
            float capW = Mathf.Ceil(cap.preferredWidth) + 2f;
            Ui.Pin(cap.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-capRight, 0f), new Vector2(capW, 0f));

            var title = refs ? refs.Title : rt.Find("Title").GetComponent<Text>();
            title.color = box.Ready ? Ui.TextBody : Ui.Bad;
            title.text = heading.Replace('·', '/');
            float maxTitleW = Mathf.Max(60f, gridW - SectionTitleLeft - capRight - capW - 14f);
            float titleW = Mathf.Min(Mathf.Ceil(title.preferredWidth) + 2f, maxTitleW);
            Ui.Inset(title.rectTransform, SectionTitleLeft, 0f, gridW - SectionTitleLeft - titleW, 0f);

            var rule = refs ? refs.RuleRect : rt.Find("Rule").GetComponent<RectTransform>();
            float ruleLeft = SectionTitleLeft + titleW + 8f;
            float ruleRight = capRight + capW + 8f;
            bool showRule = gridW - ruleLeft - ruleRight > 12f;
            rule.gameObject.SetActive(showRule);
            if (showRule) {
                rule.anchorMin = new Vector2(0, .5f);
                rule.anchorMax = new Vector2(1, .5f);
                rule.pivot = new Vector2(.5f, .5f);
                rule.offsetMin = new Vector2(ruleLeft, -.5f);
                rule.offsetMax = new Vector2(-ruleRight, .5f);
            }

            var gearBtn = refs ? refs.GearBtn : rt.Find("Gear").GetComponent<Button>();
            gearBtn.gameObject.SetActive(canCfg);
            gearBtn.onClick.RemoveAllListeners();
            if (canCfg) {
                var target = box;
                gearBtn.onClick.AddListener(() => Plugin.Guard("section gear", () => {
                    if (EClass.ui && EClass.ui.IsDragging) return;
                    Ui.HideTooltip();
                    OpenBoxConfig(target);
                }));
            }

            var ev = refs ? refs.Events : rt.GetComponent<RowEvents>();
            ev.Background = refs ? refs.Bg : rt.GetComponent<Image>();
            ev.NormalColor = Ui.SectionHeadBg;
            ev.HoverColor = Ui.SectionHeadHover;
            ev.OnLeftClick = () => { SE.Tab(); SelectNode(box.Key); };
            ev.OnRightClick = () => OpenBoxContextMenu(box);
            ApplySectionHeaderHighlight(rt, box, ActiveFocusedSection != null && SameBox(box, ActiveFocusedSection));
        }

        static void ApplySectionHeaderHighlight(RectTransform rt, StorageBox box, bool lit) {
            var refs = rt.GetComponent<SectionHeadRefs>();
            var bg = refs ? refs.Bg : rt.GetComponent<Image>();
            var rule = refs ? refs.RuleImg : rt.Find("Rule")?.GetComponent<Image>();
            var title = refs ? refs.Title : rt.Find("Title")?.GetComponent<Text>();
            if (bg) bg.color = lit ? Ui.SectionDropBg : Ui.SectionHeadBg;
            if (rule) rule.color = lit ? Ui.SectionDropRim : (box != null && !box.Ready ? Ui.SlotBlockedRim : Ui.SectionHeadRule);
            if (title) title.color = lit ? Ui.AccentText : (box != null && !box.Ready ? Ui.Bad : Ui.TextBody);
        }

        RectTransform CreateEmptyDrop() {
            var bg = Ui.Panel(mainContent, "EmptyDrop", Ui.SlotEmptyBg, Ui.SlotEmptyRim, Ui.SlotFill, Ui.Border4, out var rim);
            bg.raycastTarget = true;
            var rt = bg.rectTransform;
            rt.gameObject.AddComponent<ScrollRelay>();
            var lbl = Ui.Label(rt, StorageText.T("비어 있음 / 여기에 끌어다 놓기"), 10, new Color(Ui.TextSubtle.r, Ui.TextSubtle.g, Ui.TextSubtle.b, .68f), TextAnchor.MiddleCenter);
            lbl.name = "Label";
            Ui.Inset(lbl.rectTransform, 8f, 0f, 8f, 0f);
            var refs = rt.gameObject.AddComponent<EmptyDropRefs>();
            refs.Bg = bg;
            refs.Rim = rim;
            refs.Label = lbl;
            return rt;
        }

        static void ApplyEmptyDropHighlight(RectTransform rt, bool lit) {
            var refs = rt.GetComponent<EmptyDropRefs>();
            var bg = refs ? refs.Bg : rt.GetComponent<Image>();
            var rim = refs ? refs.Rim : rt.Find("Rim")?.GetComponent<Image>();
            var lbl = refs ? refs.Label : rt.Find("Label")?.GetComponent<Text>();
            if (bg) bg.color = lit ? new Color(Ui.SectionDropBg.r, Ui.SectionDropBg.g, Ui.SectionDropBg.b, .65f) : Ui.SlotEmptyBg;
            if (rim) rim.color = lit ? Ui.SectionDropRim : Ui.SlotEmptyRim;
            if (lbl) lbl.color = lit ? Ui.AccentText : new Color(Ui.TextSubtle.r, Ui.TextSubtle.g, Ui.TextSubtle.b, .72f);
        }

        RectTransform CreateSlotRow() {
            var row = Ui.Node("GridRow", mainContent);
            EnsureRowCells(row);
            return row;
        }

        void EnsureRowCells(RectTransform row) {
            while (row.childCount < gridColumns) SpawnSlot(row);
            for (int i = row.childCount - 1; i >= gridColumns; i--) ParkOrDestroySlot(row.GetChild(i), false);
            for (int c = 0; c < gridColumns; c++) {
                Ui.TopLeft((RectTransform)row.GetChild(c), c * cellPitch, 0f, cellSize, cellSize);
            }
        }

        void BindSlotRow(RectTransform row, GridBand band) {
            for (int c = 0; c < gridColumns; c++) {
                var slot = (RectTransform)row.GetChild(c);
                slot.gameObject.SetActive(true);
                if (c >= band.Count || band.GroupOffset + c >= VisibleGroups.Count) {
                    BindEmptySlot(slot);
                    continue;
                }
                var group = VisibleGroups[band.GroupOffset + c];
                if (!group.HasMultiple && !group.Lead.IsSnapshot && group.Lead.Thing != null && shiftMovedThings.Contains(group.Lead.Thing)) {
                    BindEmptySlot(slot);
                    continue;
                }
                bool selected = group.HasMultiple && group.Key == expandedGroupKey;
                if (group.HasMultiple) BindBundleSlot(slot, group, selected);
                else BindEntrySlot(slot, group.Lead, 1, group.Lead.Num, group.Lead.Charges, false);
            }
        }

        // ---- native ButtonGrid slots ----

        RectTransform SpawnSlot(Transform parent) {
            var mold = Ui.GridMold;
            if (mold) {
                var btn = Instantiate(mold, parent, false);
                btn.name = "Slot";
                btn.gameObject.SetActive(true);
                btn.invOwner = null;
                btn.keepBg = true;
                btn.transition = Selectable.Transition.ColorTint;
                if (btn.image) {
                    btn.image.sprite = Ui.SlotFill;
                    btn.image.type = Image.Type.Simple;
                    btn.image.color = Color.white;
                }
                if (!btn.GetComponent<ScrollRelay>()) btn.gameObject.AddComponent<ScrollRelay>();
                var rect = (RectTransform)btn.transform;
                rect.sizeDelta = new Vector2(cellSize, cellSize);

                var rim = Ui.Rim(rect, "HamRim", Ui.SlotRim, Ui.Border4);

                // A plain dark tag: with a gold frame on every stack the grid looked like it was full of warnings.
                var badge = Ui.Box(rect, "HamBundle", new Color(.09f, .075f, .06f, .88f), Ui.Rect4);
                Ui.Pin(badge.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(1f, -1f), new Vector2(20f, 13f));
                var bt = Ui.Label(badge.transform, "", 10, Ui.TextBody, TextAnchor.MiddleCenter);
                bt.name = "Text";
                bt.fontStyle = FontStyle.Bold;
                Ui.Inset(bt.rectTransform, 0f, 0f, 0f, 0f);
                badge.gameObject.SetActive(false);

                var refs = rect.gameObject.AddComponent<SlotRefs>();
                refs.Btn = btn;
                refs.Rim = rim;
                refs.Bundle = badge.rectTransform;
                refs.BundleText = bt;
                return rect;
            }

            var fallback = Ui.Node("Slot", parent);
            fallback.sizeDelta = new Vector2(cellSize, cellSize);
            var bg = fallback.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rect4;
            bg.type = Image.Type.Sliced;
            bg.color = Ui.SlotBg;
            bg.raycastTarget = true;
            var fbRim = Ui.Rim(fallback, "HamRim", Ui.SlotRim, Ui.Border4);
            var icon = Ui.Box(fallback, "Icon", Color.white);
            Ui.Inset(icon.rectTransform, 4f, 4f, 4f, 4f);
            var count = Ui.Label(fallback, "", 11, Color.white, TextAnchor.LowerRight);
            count.name = "Count";
            Ui.Inset(count.rectTransform, 2f, 1f, 2f, 1f);
            var fbRefs = fallback.gameObject.AddComponent<SlotRefs>();
            fbRefs.Rim = fbRim;
            return fallback;
        }

        static void StyleSlot(Transform slot, Color bg, Color hover, Color press, Color rim, bool interactable, bool keepDisabledAlpha = false) {
            var refs = slot.GetComponent<SlotRefs>();
            var btn = refs ? refs.Btn : slot.GetComponent<ButtonGrid>();
            if (btn) {
                btn.keepBg = true;
                btn.interactable = interactable;
                if (btn.image) {
                    btn.image.sprite = Ui.SlotFill;
                    btn.image.type = Image.Type.Simple;
                    btn.image.color = Color.white;
                    btn.image.raycastTarget = interactable;
                }
                Ui.ApplyButtonColors(btn, bg, hover, press, keepDisabledAlpha);
            }
            var rimImg = refs ? refs.Rim : slot.Find("HamRim")?.GetComponent<Image>();
            if (rimImg) rimImg.color = rim;
        }

        void ApplySlotScale(ButtonGrid btn) {
            if (!btn) return;
            float s = cellSize / 40f;
            if (btn.icon) btn.icon.rectTransform.localScale = new Vector3(s, s, 1f);
            if (btn.mainText) {
                int baseSize = Mathf.Max(9, Mathf.RoundToInt(Ui.MoldMainFontSize * s));
                int len = string.IsNullOrEmpty(btn.mainText.text) ? 0 : btn.mainText.text.Length;
                if (len >= 5) baseSize = Mathf.Max(9, Mathf.RoundToInt(baseSize * .72f));
                else if (len == 4) baseSize = Mathf.Max(9, Mathf.RoundToInt(baseSize * .84f));
                btn.mainText.fontSize = baseSize;
            }
        }

        static void ResetSlot(Transform slot) {
            if (!slot) return;
            var refs = slot.GetComponent<SlotRefs>();
            var btn = refs ? refs.Btn : slot.GetComponent<ButtonGrid>();
            if (btn) {
                btn.keepBg = true;
                btn.Reset();
                btn.card = null;
                btn.invOwner = null;
                btn.onRightClick = null;
                btn.onClick.RemoveAllListeners();
                btn.SetTooltip(null, false);
                if (btn.icon) btn.icon.color = Color.white;
                if (btn.mainText) btn.mainText.text = "";
            }
            var badge = refs ? refs.Bundle : slot.Find("HamBundle");
            if (badge && badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
        }

        void BindEmptySlot(Transform slot) {
            ResetSlot(slot);
            var refs = slot.GetComponent<SlotRefs>();
            var btn = refs ? refs.Btn : slot.GetComponent<ButtonGrid>();
            if (btn && btn.icon && EClass.core && EClass.core.refs != null) {
                btn.icon.sprite = EClass.core.refs.icons.trans;
            }
            StyleSlot(slot, Ui.SlotEmptyBg, Ui.SlotEmptyBg, Ui.SlotEmptyBg, Ui.SlotEmptyRim, false, true);
        }

        void ClearGridChildren(Transform parent, bool forceDestroy) {
            if (!parent) return;
            for (int i = parent.childCount - 1; i >= 0; i--) {
                ParkOrDestroySlot(parent.GetChild(i), forceDestroy);
            }
        }

        static void ClearPlainChildren(Transform parent) {
            if (!parent) return;
            for (int i = parent.childCount - 1; i >= 0; i--) {
                var child = parent.GetChild(i);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }

        void BindBundleSlot(RectTransform slot, StorageGroup group, bool selected) {
            BindEntryVisualOnSlot(slot, group.Lead, group.Entries.Count, group.TotalNum, group.TotalCharges, selected, false, n => {
                n.Space(4);
                n.AddText("NoteText_topic", StorageText.T("{0}묶음 / 총 {1}개 (클릭해서 펼치기)", group.Entries.Count, group.TotalNum));
            });
            Action toggle = () => {
                if (EClass.ui && EClass.ui.IsDragging) return;
                SE.Tab();
                expandedGroupKey = expandedGroupKey == group.Key ? null : group.Key;
                RebuildGroupStrip();
                LayoutRightColumn();
                RebuildBandsAndMetrics(false);
                RenderVisibleBands(true);
            };
            var btn = slot.GetComponent<ButtonGrid>();
            if (btn) {
                btn.SetOnClick(() => Plugin.Guard("expand bundle", toggle));
                btn.onRightClick = () => { ConsumeRightClick(); Plugin.Guard("expand bundle", toggle); };
            }
        }

        void BindEntrySlot(RectTransform slot, StorageEntry entry, int bundleCount, int num, int charges, bool selected) {
            bool liveInteractive = !entry.IsSnapshot && entry.Thing != null && entry.Box != null && entry.Box.Ready
                && !Plugin.ReadOnly;
            BindEntryVisualOnSlot(slot, entry, bundleCount, num, charges, selected, liveInteractive, n => {
                n.Space(4);
                n.AddText("NoteText_topic", StorageText.T("상자: {0}", entry.ContainerName));
            });
            var btn = slot.GetComponent<ButtonGrid>();
            if (btn) {
                btn.SetOnClick(() => Plugin.Guard("slot click", () => OnEntryLeftClick(btn, entry)));
                btn.onRightClick = () => {
                    if ((EClass.ui && EClass.ui.IsDragging) || EInput.rightMouse.dragging2) return;
                    ConsumeRightClick();
                    Plugin.Guard("slot menu", () => OpenEntryContextMenu(entry));
                };
            }
        }

        void BindEntryVisualOnSlot(RectTransform slot, StorageEntry entry, int bundleCount, int totalNum, int totalCharges, bool selected, bool attachInvOwner, Action<UINote> extraNote) {
            var btn = slot.GetComponent<ButtonGrid>();
            if (!btn) return;
            btn.keepBg = true;
            btn.invOwner = attachInvOwner && entry.Box != null ? GetBoxInvOwner(entry.Box) : null;

            if (!entry.IsSnapshot && entry.Thing != null) {
                btn.SetCard(entry.Thing, ButtonGrid.Mode.Grid, extraNote);
                ApplySlotScale(btn);
                bool ready = entry.Box == null || entry.Box.Ready;
                if (btn.icon && !ready) btn.icon.color = new Color(btn.icon.color.r, btn.icon.color.g, btn.icon.color.b, .48f);
            } else {
                btn.Reset();
                btn.card = null;
                if (btn.icon) {
                    Ui.DrawCardRowIcon(btn.icon, entry.CardId, entry.MatId);
                    ApplySlotScale(btn);
                }
                if (!entry.IsIdentified) btn.Attach("status_unidentified");
                else if (entry.IsBlessed) btn.Attach("status_Blessed");
                else if (entry.IsCursed) btn.Attach("status_Cursed");
                if (entry.IsDecayed) btn.Attach("rotten");
                else if (entry.IsRotting) btn.Attach("rotting");
                if (entry.IsImportant) btn.Attach("important");
                if (btn.mainText) {
                    btn.mainText.text = totalNum > 1 ? totalNum.ToString() : (entry.Charges > 0 ? "(" + entry.Charges + ")" : "");
                }
                btn.SetTooltip("note", tip => {
                    var skin = SkinManager.tempSkin;
                    try { Ui.WriteSnapshotNote(tip.note, entry, bundleCount); }
                    catch (Exception e) { SkinManager.tempSkin = skin; Plugin.Warn("Snapshot note: " + e.Message); }
                });
            }

            Ui.GetSlotPalette(entry, selected, out var bg, out var hover, out var rim);
            StyleSlot(slot, bg, hover, Ui.SlotPress, rim, true);

            if (bundleCount > 1 && btn.mainText) {
                btn.mainText.text = totalCharges > 0 && totalNum == bundleCount ? "(" + totalCharges + ")" : totalNum.ToString();
            }

            var refs = slot.GetComponent<SlotRefs>();
            var rimTr = refs && refs.Rim ? refs.Rim.transform : slot.Find("HamRim");
            if (rimTr) rimTr.SetAsLastSibling();

            var badge = refs ? refs.Bundle : slot.Find("HamBundle") as RectTransform;
            if (badge) {
                if (bundleCount > 1) {
                    badge.gameObject.SetActive(true);
                    badge.SetAsLastSibling();
                    var badgeText = refs && refs.BundleText ? refs.BundleText : badge.Find("Text").GetComponent<Text>();
                    badgeText.text = "×" + bundleCount;
                    badge.sizeDelta = new Vector2(Mathf.Max(18f, Mathf.Ceil(badgeText.preferredWidth) + 6f), 13f);
                } else if (badge.gameObject.activeSelf) {
                    badge.gameObject.SetActive(false);
                }
            }
        }

        // ---- item / box actions ----

        void OnEntryLeftClick(ButtonGrid btn, StorageEntry entry) {
            if (Time.frameCount == dragEndedFrame || (EClass.ui && EClass.ui.IsDragging)) return;
            if (entry.IsSnapshot) {
                SE.BeepSmall();
                Flash(StorageText.T("{0} / {1} (보기 전용)", entry.ZoneName, entry.ContainerName), Ui.Info);
                return;
            }
            if (entry.Box == null || !entry.Box.Ready) {
                SE.Beep();
                Flash(StorageText.T("걸어갈 수 없는 상자다."), Ui.Bad);
                return;
            }
            if (Plugin.ReadOnly) {
                WalkToBox(entry.Box, true, entry.Thing);
                return;
            }
            if (entry.Thing == null || entry.Thing.isDestroyed || entry.Thing.Num <= 0 || !ReferenceEquals(entry.Thing.parent, entry.Box.Backing)) {
                if (!shiftMovedThings.Contains(entry.Thing)) {
                    ReloadAll();
                    Flash(StorageText.T("물건 위치가 바뀌었다."), Ui.Bad);
                }
                return;
            }
            var inv = GetBoxInvOwner(entry.Box);
            btn.invOwner = inv;
            btn.card = entry.Thing;

            if (EInput.isShiftDown) {
                if (inv.CanShiftClick(btn, false)) HandleShiftWithdrawSlot(entry.Box, btn, false);
                else SE.BeepSmall();
                EInput.Consume();
                return;
            }
            if (EInput.isCtrlDown) {
                if (inv.CanCtrlClick(btn)) inv.OnCtrlClick(btn);
                else SE.BeepSmall();
                EInput.Consume();
                return;
            }
            if (EInput.isAltDown) {
                if (inv.CanAltClick(btn)) inv.OnAltClick(btn);
                else SE.BeepSmall();
                EInput.Consume();
                return;
            }

            BeginNativeDrag(btn);
        }

        static void BeginNativeDrag(ButtonGrid btn) {
            if (!btn || btn.card == null || btn.invOwner == null || !EClass.ui) return;
            Ui.HideTooltip();
            dragStartPos = Input.mousePosition;
            usedDragSpecial = false;
            var drag = new DragItemCard(btn);
            EClass.ui.StartDrag(drag);
            EInput.Consume();
            if (btn.icon) btn.icon.color = new Color(btn.icon.color.r, btn.icon.color.g, btn.icon.color.b, .24f);
            if (btn.mainText) btn.mainText.text = "";
        }

        internal bool WithdrawEntry(StorageEntry entry, int amount) {
            bool ok = StorageTransfer.Withdraw(entry.Box, entry.Thing, amount, out string msg);
            if (ok) snapshotDirty = true;
            ReloadAfterTransfer();
            Flash(msg, ok ? Ui.Good : Ui.Bad);
            return ok;
        }

        internal bool DepositThing(Thing thing, int amount, StorageBox overrideTarget = null, bool allowImportant = false, bool allowHotItem = false, bool reloadNow = true, bool requireDistribution = false, bool scrollToBox = true) {
            var explicitTarget = overrideTarget ?? (selectedBox != null && selectedBox.Ready ? selectedBox : null);
            bool ok = StorageTransfer.Deposit(thing, amount, explicitTarget, Boxes, out string msg, out var destBox, allowImportant, allowHotItem, requireDistribution);
            if (ok) {
                snapshotDirty = true;
                if (scrollToBox && destBox != null && IsSectionedView) pendingScrollBoxKey = destBox.Key;
            }
            if (reloadNow) ReloadAfterTransfer();
            if (!string.IsNullOrEmpty(msg)) Flash(msg, ok ? Ui.Good : Ui.Bad);
            return ok;
        }

        internal void DoBulkDump() {
            bool alsoMatch = Plugin.Instance && Plugin.Instance.DumpMode.Value == 1;
            StorageTransfer.BulkDump(Boxes, alsoMatch, out int stacks, out int total);
            if (stacks > 0) snapshotDirty = true;
            ReloadAfterTransfer();
            Flash(stacks > 0 ? StorageText.T("{0}묶음 (총 {1}개) 정리함", stacks, total) : StorageText.T("정리할 물건이 없다."), stacks > 0 ? Ui.Good : Ui.TextMuted);
        }

        void OpenEntryContextMenu(StorageEntry entry) {
            ClosePopover();
            var menu = EClass.ui.CreateContextMenu();
            if (entry.IsSnapshot) {
                menu.AddButton(StorageText.T("위치: {0} / {1}", entry.ZoneName, entry.ContainerName), () => { }, true);
                menu.Show();
                return;
            }
            if (entry.Box != null && entry.Box.Ready && !Plugin.ReadOnly) {
                menu.AddButton(StorageText.T("전부 꺼내기"), () => WithdrawEntry(entry, entry.Num), true);
                if (entry.Num > 1) {
                    menu.AddButton(StorageText.T("절반 꺼내기 ({0})", entry.Num / 2), () => WithdrawEntry(entry, Math.Max(1, entry.Num / 2)), true);
                    menu.AddButton(StorageText.T("1개 꺼내기"), () => WithdrawEntry(entry, 1), true);
                }
                menu.AddSeparator();
                menu.AddButton(StorageText.T("원본 상자 열기 ({0})", entry.ContainerName), () => OpenVanillaBox(entry.Box), true);
            }
            if (entry.Box != null) {
                menu.AddButton(StorageText.T("상자로 이동 ({0})", entry.ContainerName), () => WalkToBox(entry.Box, true, entry.Thing), true);
            }
            menu.Show();
        }

        void OpenBoxContextMenu(StorageBox box) {
            ClosePopover();
            var menu = EClass.ui.CreateContextMenu();
            if (ContainerConfig.CanConfigure(box)) {
                menu.AddButton(StorageText.T("상자 설정"), () => OpenBoxConfig(box), true);
            }
            menu.AddButton(StorageText.T("이름 바꾸기"), () => {
                SelectNode(box.Key);
                BeginRename();
            }, true);
            if (box.Ready && !Plugin.ReadOnly)
                menu.AddButton(StorageText.T("원본 상자 열기 ({0})", box.Name), () => OpenVanillaBox(box), true);
            menu.AddButton(StorageText.T("상자로 이동 ({0})", box.Name), () => WalkToBox(box, true), true);
            menu.Show();
        }

        void OpenSnapshotContextMenu(ZoneSnapshot snap) {
            ClosePopover();
            var menu = EClass.ui.CreateContextMenu();
            menu.AddButton(StorageText.T("기록 삭제"), () => {
                Snapshots.Remove(snap.ZoneUid);
                if (lastNode == "snap:" + snap.ZoneUid) lastNode = "all";
                ReloadAll();
            }, true);
            menu.Show();
        }

        void OpenVanillaBox(StorageBox box) {
            if (box == null || box.Owner == null || box.Owner.isDestroyed) return;
            var owner = box.Owner;
            Close();
            EClass.core.actionsNextFrame.Add(() => Plugin.Guard("open box", () => {
                if (!owner.isDestroyed && owner.trait is TraitContainer c) c.TryOpen();
            }));
        }

        void WalkToBox(StorageBox box, bool openOnArrival, Thing focus = null) {
            if (box == null || box.Owner == null || box.Owner.isDestroyed) return;
            var owner = box.Owner;
            Close();
            EClass.core.actionsNextFrame.Add(() => Plugin.Guard("walk box", () => {
                if (Plugin.Instance) Plugin.Instance.StartWalkTo(owner, openOnArrival, focus);
            }));
        }

        // ---- automation helpers ----

        ButtonGrid FindRenderedSlot(int groupIndex) {
            if (groupIndex < 0 || groupIndex >= VisibleGroups.Count) return null;
            foreach (var pair in activeBands) {
                var b = bands[pair.Key];
                if (b.Kind != BandKind.SlotRow) continue;
                int col = groupIndex - b.GroupOffset;
                if (col >= 0 && col < b.Count && col < pair.Value.childCount) {
                    return pair.Value.GetChild(col).GetComponent<ButtonGrid>();
                }
            }
            return null;
        }

        internal string StartDragAt(int groupIndex) {
            if (groupIndex < 0 || groupIndex >= VisibleGroups.Count) return "ERROR invalid group index";
            var group = VisibleGroups[groupIndex];
            if (group.HasMultiple) return "ERROR cannot drag collapsed bundle";
            var btn = FindRenderedSlot(groupIndex);
            if (!btn) return "ERROR slot row not rendered";
            OnEntryLeftClick(btn, group.Lead);
            if (!(EClass.ui && EClass.ui.currentDrag is DragItemCard drag)) return "ERROR drag did not start";
            return "dragging=" + drag.from.thing.id + " owner=" + (drag.from.invOwner != null) + " list=" + (drag.from.list != null);
        }

        // A left click on an item, as the player gives it. Read-only containers walk instead of dragging.
        internal string ClickEntryAt(int groupIndex, out Thing thing) {
            thing = null;
            if (groupIndex < 0 || groupIndex >= VisibleGroups.Count) return "ERROR invalid group index";
            var group = VisibleGroups[groupIndex];
            if (group.HasMultiple) return "ERROR collapsed bundle";
            var btn = FindRenderedSlot(groupIndex);
            if (!btn) return "ERROR slot row not rendered";
            thing = group.Lead.Thing;
            var owner = group.Lead.Box != null ? group.Lead.Box.Owner : null;
            int dist = owner != null && EClass.pc != null ? EClass.pc.pos.Distance(owner.pos) : -1;
            OnEntryLeftClick(btn, group.Lead);
            bool dragging = EClass.ui && EClass.ui.IsDragging;
            if (dragging) EClass.ui.EndDrag(true);
            return "clicked " + (thing != null ? thing.id : "?") + " in " + group.Lead.ContainerName + " dist=" + dist + " dragging=" + dragging;
        }

        RowEvents FindSideRow(StorageBox box) {
            if (!sideContent || box == null) return null;
            foreach (Transform child in sideContent) {
                if (child.name == box.Key) return child.GetComponent<RowEvents>();
            }
            return null;
        }

        // The game closes a window on the press of the right button, before the row gets its click.
        internal string RightClickRowForTest(StorageBox box) {
            var ev = FindSideRow(box);
            if (!ev) return "ERROR row not built";
            var saved = InputModuleEX.list;
            InputModuleEX.list = new List<GameObject> { ev.gameObject };
            try { OnRightClick(); } finally { InputModuleEX.list = saved; }
            if (Instance != this) return "ERROR the press closed the window";
            if (ev.OnRightClick == null) return "ERROR the row has no menu";
            ev.OnRightClick();
            var menu = UIContextMenu.Current;
            if (!menu) return "ERROR no menu after the click";
            int count = menu.layoutGroup ? menu.layoutGroup.transform.childCount : 0;
            menu.Hide();
            return Instance == this ? "ok window stays, menu items=" + count : "ERROR the menu closed the window";
        }

        // A pointer over a container row: the count gives way to the Walk and gear buttons.
        internal string HoverRowForTest(StorageBox box, bool on) {
            var ev = FindSideRow(box);
            if (!ev) return "ERROR row not built";
            if (on) ev.OnPointerEnter(null); else ev.OnPointerExit(null);
            var walk = ev.transform.Find("Actions/Walk");
            var gear = ev.transform.Find("Actions/Gear");
            string name = "";
            foreach (Transform child in ev.transform) {
                var t = child.GetComponent<Text>();
                if (t && t.fontSize >= 11 && t.text != "★") { name = t.text; break; }
            }
            bool walkShown = walk && walk.gameObject.activeInHierarchy;
            bool gearShown = gear && gear.gameObject.activeInHierarchy;
            string text = "walk=" + walkShown + " gear=" + gearShown + " name=[" + name + "]";
            return on == walkShown ? "ok " + text : "ERROR " + text;
        }

        internal string WalkRowForTest(StorageBox box) {
            var ev = FindSideRow(box);
            if (!ev) return "ERROR row not built";
            ev.OnPointerEnter(null);
            var walk = ev.transform.Find("Actions/Walk");
            var btn = walk ? walk.GetComponent<Button>() : null;
            if (!btn) return "ERROR no Walk button";
            btn.onClick.Invoke();
            return "walking to " + box.Name;
        }

        internal string ShiftWithdrawAt(int groupIndex) {
            if (groupIndex < 0 || groupIndex >= VisibleGroups.Count) return "ERROR invalid group index";
            var group = VisibleGroups[groupIndex];
            if (group.HasMultiple || group.Lead.Box == null) return "ERROR invalid live entry";
            var btn = FindRenderedSlot(groupIndex);
            if (!btn) return "ERROR slot row not rendered";
            bool ok = HandleShiftWithdrawSlot(group.Lead.Box, btn, false);
            bool vacated = btn.card == null;
            return ok && vacated ? "ok vacated=True allowInv=" + EClass.ui.AllowInventoryInteractions : "ERROR shift withdraw failed";
        }

        internal bool ToggleCategoryAt(int index) {
            if (index < 0 || index >= ScopeCategories.Count) return false;
            string id = ScopeCategories[index].Id;
            if (!selectedCategories.Remove(id)) selectedCategories.Add(id);
            RebuildToolbarLabels();
            RebuildSidebar();
            ApplyFilterAndRender(true);
            if (HasOpenPopover) RebuildPopoverBody();
            return true;
        }

        internal void ToggleStatus(StatusFilter status) {
            if (status == StatusFilter.All) selectedStatuses.Clear();
            else if (!selectedStatuses.Remove(status)) selectedStatuses.Add(status);
            RebuildToolbarLabels();
            ApplyFilterAndRender(true);
            if (HasOpenPopover) RebuildPopoverBody();
        }

        internal bool ToggleEffectAt(int index) {
            if (index < 0 || index >= Effects.Count) return false;
            int id = Effects[index].Id;
            if (!selectedEffects.Remove(id)) selectedEffects.Add(id);
            RebuildToolbarLabels();
            ApplyFilterAndRender(true);
            if (HasOpenPopover) RebuildPopoverBody();
            return true;
        }

        // Presses the first drawn slot and moves the pointer by deltaY screen pixels, through the same
        // handler lookup the event system does, and reports how far the list moved. A player who drags
        // an item, or sweeps with Shift held, must not pull the list along.
        internal string DragPanForTest(float deltaY) {
            if (!mainContent || !mainViewport) return "ERROR no grid";
            if (totalContentHeight <= mainViewport.rect.height + 1f) return "ERROR the list does not scroll, so the check proves nothing";
            if (!EventSystem.current) return "ERROR no event system";
            // A slot takes the drag itself, a container heading leaves it to whatever is above it, and
            // the viewport is what a press between two slots hits.
            Transform slot = null, heading = null;
            foreach (var pair in activeBands) {
                var kind = bands[pair.Key].Kind;
                if (kind == BandKind.SlotRow && !slot && pair.Value.childCount > 0) slot = pair.Value.GetChild(0);
                else if (kind == BandKind.SectionHeader && !heading) heading = pair.Value;
            }
            if (!slot) return "ERROR no slot drawn";
            var cam = EClass.ui.canvas.worldCamera;
            string text = "";
            float worst = 0f;
            foreach (var target in new[] { slot, heading, mainViewport }) {
                if (!target) continue;
                Vector2 start = RectTransformUtility.WorldToScreenPoint(cam, target.position);
                var data = new PointerEventData(EventSystem.current) {
                    button = PointerEventData.InputButton.Left, position = start, pressPosition = start
                };
                float before = mainContent.anchoredPosition.y;
                var handler = ExecuteEvents.GetEventHandler<IDragHandler>(target.gameObject);
                if (handler) {
                    ExecuteEvents.Execute(handler, data, ExecuteEvents.initializePotentialDrag);
                    ExecuteEvents.Execute(handler, data, ExecuteEvents.beginDragHandler);
                    data.position = start + new Vector2(0f, deltaY);
                    data.delta = new Vector2(0f, deltaY);
                    ExecuteEvents.Execute(handler, data, ExecuteEvents.dragHandler);
                    ExecuteEvents.Execute(handler, data, ExecuteEvents.endDragHandler);
                }
                float moved = mainContent.anchoredPosition.y - before;
                worst = Mathf.Max(worst, Mathf.Abs(moved));
                mainContent.anchoredPosition = new Vector2(0f, before);
                text += " " + target.name + ":" + (handler ? handler.name : "none") + "=" + moved.ToString("0.#");
            }
            RenderVisibleBands(false);
            return worst > .5f ? "ERROR the list moved with the drag:" + text : "ok" + text;
        }

        internal float MainScrollY => mainContent ? mainContent.anchoredPosition.y : 0f;
        internal bool ShiftDestShown => shiftDestRoot && shiftDestRoot.gameObject.activeSelf;

        internal string RenameSelected(string name) {
            if (!CanRenameSelectedBox) return "ERROR no live container selected";
            ApplyBoxRename(selectedBox, name);
            return "title=" + HeaderTitleText;
        }

        internal void SetSort(SortKind sort, bool desc) {
            lastSort = sort;
            lastDescending = desc;
            RebuildToolbarLabels();
            ApplyFilterAndRender(true);
            if (HasOpenPopover) RebuildPopoverBody();
        }

        internal string FocusSearchForTest() {
            if (!searchField) return "ERROR no search field";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(searchField.gameObject);
            searchField.ActivateInputField();
            return "selected=" + (EventSystem.current && EventSystem.current.currentSelectedGameObject == searchField.gameObject);
        }

        internal string CheckImeRecoveryForTest(bool triggerAltTab) {
            if (!searchField) return "ERROR no search field";
            if (triggerAltTab) {
                EInput.DisableIME();
                OnApplicationFocus(true);
                return "disabled ime=" + Input.imeCompositionMode + " focused=" + searchField.isFocused;
            }
            bool ok = searchField.isFocused && Input.imeCompositionMode == IMECompositionMode.On;
            return (ok ? "ok" : "ERROR") + " focused=" + searchField.isFocused + " ime=" + Input.imeCompositionMode;
        }

        internal string UnfocusSearchEscForTest() {
            if (!searchField) return "ERROR no search field";
            if (!searchField.isFocused) return "ERROR search not focused";
            string before = searchField.text;
            searchTyped = before;
            searchField.DeactivateInputField();
            // Same-frame OnBack must be swallowed so the first Esc only unfocuses.
            OnBack();
            bool stillOpen = Instance == this;
            bool deselected = !EventSystem.current || EventSystem.current.currentSelectedGameObject != searchField.gameObject;
            bool textKept = string.Equals(searchField.text, before, StringComparison.Ordinal);
            string summary = "open=" + stillOpen + " deselected=" + deselected + " kept=" + textKept + " text=[" + searchField.text + "]";
            return stillOpen && deselected && textKept ? "ok " + summary : "ERROR " + summary;
        }

        internal string BackCloseForTest() {
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == (searchField ? searchField.gameObject : null)) {
                return "ERROR search field is still selected in EventSystem";
            }
            bool prevRight = Layer.rightClicked;
            Layer.rightClicked = false;
            try { OnBack(); } finally { Layer.rightClicked = prevRight; }
            return Instance == null ? "ok closed via OnBack" : "ERROR window still open after OnBack";
        }

        internal string TestImeAppendForTest() {
            if (!searchField) return "ERROR no search field";
            string prev = searchField.text;
            string res = searchField.TestSelectionAppendSafety();
            SetSearch(prev);
            return res;
        }
    }
}
