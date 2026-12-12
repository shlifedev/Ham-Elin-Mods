using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamSmartStorage {
    // Entry point for Ham Smart Storage. Grants the Smart Storage ability, manages settings in the
    // shared Ham options window, records per-save snapshots on save or zone change, hooks Shift+click
    // and drag-drop from the player's floating bags, and drives the walk-and-open follow-up.
    [BepInPlugin(Id, "Ham Smart Storage", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.smartstorage";
        internal static Plugin Instance;
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal static string DataDir => Path.Combine(CorePath.RootData, "HamSmartStorage");

        internal ConfigEntry<KeyboardShortcut> Hotkey;
        internal ConfigEntry<int> AccessMode;          // old switch, carried over into ReadOnlyContainers
        internal ConfigEntry<bool> ReadOnlyContainers; // the window only finds items; the character walks to the container
        internal ConfigEntry<int> SlotSize;            // 0 = small (36px), 1 = medium (40px), 2 = large (44px)
        internal ConfigEntry<bool> GroupSame;          // visually group items sharing card + material + id state
        internal ConfigEntry<bool> ClearSearchOnClose; // clear the search box when Smart Storage closes
        internal ConfigEntry<int> DumpMode;            // 0 = vanilla autodump only, 1 = autodump + stackable matches
        internal ConfigEntry<bool> SaveSnapshots;
        internal ConfigEntry<bool> IncludeTentSnapshots;

        internal ConfigEntry<bool> IncludeCoolers;
        internal ConfigEntry<bool> IncludeShared;
        internal ConfigEntry<bool> IncludeShop;
        internal ConfigEntry<bool> IncludeShipping;
        internal ConfigEntry<bool> IncludeDelivery;
        internal ConfigEntry<bool> IncludeSalary;
        internal ConfigEntry<bool> IncludeDeposit;
        internal ConfigEntry<bool> IncludeProcessors;
        internal ConfigEntry<bool> IncludeMannequins;

        internal ConfigEntry<string> Favorites;
        internal ConfigEntry<float> WindowWidth;
        internal ConfigEntry<float> WindowHeight;

        Harmony harmony;
        Thing pendingOpenBox;
        Thing pendingFocus;
        Thing focusThing;
        AI_Goto pendingWalk;
        Zone pendingZone;
        float focusDeadline;
        bool reopenAfterOptions;
        bool sawOptionsLayer;
        float reopenDeadline;

        // The window shows where items are and never moves them; an item is fetched by walking to its
        // container. The settings call this a matter of world balance.
        internal static bool ReadOnly => Instance && Instance.ReadOnlyContainers != null && Instance.ReadOnlyContainers.Value;

        internal void ScheduleReopenAfterOptions() {
            reopenAfterOptions = true;
            sawOptionsLayer = false;
            reopenDeadline = Time.unscaledTime + 1.2f;
        }

        void Awake() {
            Instance = this;
            Hotkey = Config.Bind("General", "Hotkey", new KeyboardShortcut(KeyCode.None), "Optional hotkey to open or close Smart Storage.");
            AccessMode = Config.Bind("General", "AccessMode", 0, "Replaced by Balance.ReadOnlyContainers. 1 is carried over to it once and set back to 0.");
            ReadOnlyContainers = Config.Bind("Balance", "ReadOnlyContainers", false, "The window only shows where items are. Clicking an item walks to its container, opens it and points at the item.");
            if (AccessMode.Value == 1) {
                ReadOnlyContainers.Value = true;
                AccessMode.Value = 0;
            }
            ReadOnlyContainers.SettingChanged += (s, e) => { if (StorageWindow.Instance) StorageWindow.Instance.ReloadAll(); };
            SlotSize = Config.Bind("General", "SlotSize", 1, "0: small (36px), 1: medium (40px), 2: large (44px) grid slots.");
            GroupSame = Config.Bind("General", "GroupSame", false, "Visually group items sharing the same kind, material and identified state without altering real slots.");
            ClearSearchOnClose = Config.Bind("General", "ClearSearchOnClose", false, "Clear the search query when Smart Storage closes.");
            DumpMode = Config.Bind("General", "DumpMode", 0, "0: honor vanilla container autodump rules only. 1: also deposit items that stack with an existing pile.");
            SaveSnapshots = Config.Bind("General", "SaveSnapshots", true, "Save read-only snapshots of visited player bases so they can be searched from anywhere.");
            IncludeTentSnapshots = Config.Bind("General", "IncludeTentSnapshots", true, "Include visited tents in the read-only snapshot list.");

            IncludeCoolers = Config.Bind("Containers", "IncludeCoolers", true, "Include fridges, cooler boxes and cooled storage chests.");
            IncludeShared = Config.Bind("Containers", "IncludeShared", false, "Include shared containers used by residents and allies.");
            IncludeShop = Config.Bind("Containers", "IncludeShop", false, "Include shop containers and containers marked for sale.");
            IncludeShipping = Config.Bind("Containers", "IncludeShipping", false, "Include the shipping chest.");
            IncludeDelivery = Config.Bind("Containers", "IncludeDelivery", false, "Include the delivery chest.");
            IncludeSalary = Config.Bind("Containers", "IncludeSalary", false, "Include salary chests.");
            IncludeDeposit = Config.Bind("Containers", "IncludeDeposit", false, "Include the bank deposit box.");
            IncludeProcessors = Config.Bind("Containers", "IncludeProcessors", false, "Include processing containers such as barrels and beehives.");
            IncludeMannequins = Config.Bind("Containers", "IncludeMannequins", false, "Include mannequins.");

            Favorites = Config.Bind("State", "Favorites", "", "Comma-separated sidebar keys pinned under Favorites.");
            WindowWidth = Config.Bind("State", "WindowWidth", 0f, "Saved window width (0 uses the default 12-column width).");
            WindowHeight = Config.Bind("State", "WindowHeight", 0f, "Saved window height (0 uses the default 10-row height).");

            harmony = new Harmony(Id);
            // The ability's row, names and icon, and a save file that never holds it as a hot bar
            // slot; see shared/HamAbility.
            HamAbility.Define(StorageAbility.Def);
            HamAbility.Subscribe("elin.game.pre_save", Snapshots.CaptureCurrentZoneSync);
            HamAbility.Subscribe("elin.game.post_load", ResetCaches);
            HamAbility.Subscribe("elin.game.start_new", ResetCaches);
            Hooks.Install(this);
            Guard("settings page", () => Hooks.RegisterOptions(this));
            Guard("guide", () => {
                HamMarkdown.Patch(harmony);
                Guide.Init();
            });
            HamMod.Ready();
        }

        static void ResetCaches() {
            Snapshots.ResetCache();
            StorageData.ResetScanCache();
        }

        internal static void Guard(string what, Action action) { HamLog.Guard(what, action); }
        internal static void Warn(string text) { HamLog.Warn(text); }
        internal static void Note(string text) { HamLog.Note(text); }

        internal void Hook(Type type, string method, string prefix = null, string postfix = null, Type[] args = null, bool getter = false) {
            HamHooks.Patch(harmony, type, method, typeof(Hooks), prefix, postfix, args: args, getter: getter);
        }

        // Walks to a container and, when asked, opens it on arrival. With a thing to focus, the
        // container's window then points at that thing with the game's own guide mark.
        internal void StartWalkTo(Thing owner, bool openOnArrival, Thing focus = null) {
            ClearPendingWalk();
            focusThing = null;
            var pc = EClass.pc;
            if (pc == null || owner == null || owner.isDestroyed || !owner.pos.IsValid) return;
            if (pc.pos.Distance(owner.pos) <= 1) {
                if (openOnArrival) OpenAndFocus(owner, focus);
                return;
            }
            var walk = new AI_Goto(owner.pos.Copy(), 1);
            pc.SetAIImmediate(walk);
            if (openOnArrival) {
                pendingOpenBox = owner;
                pendingFocus = focus;
                pendingWalk = walk;
                pendingZone = EClass._zone;
            }
        }

        void ClearPendingWalk() {
            pendingOpenBox = null; pendingFocus = null; pendingWalk = null; pendingZone = null;
        }

        void TickPendingWalk() {
            if (pendingOpenBox == null) return;
            var pc = EClass.pc;
            if (pc == null || EClass._zone != pendingZone || pendingOpenBox.isDestroyed || !pendingOpenBox.IsInstalled) {
                ClearPendingWalk();
                return;
            }
            if (pc.pos.Distance(pendingOpenBox.pos) <= 1) {
                var target = pendingOpenBox;
                var focus = pendingFocus;
                ClearPendingWalk();
                OpenAndFocus(target, focus);
                return;
            }
            if (!ReferenceEquals(pc.ai, pendingWalk)) ClearPendingWalk();
        }

        void OpenAndFocus(Thing owner, Thing focus) {
            if (!(owner.trait is TraitContainer c)) return;
            c.TryOpen();
            if (focus == null || focus.isDestroyed) return;
            focusThing = focus;
            focusDeadline = Time.unscaledTime + 1.5f;
        }

        // The container's window builds its slots after it opens, so the mark waits for them. A magic
        // chest shows one page of its items: turn to the page that holds the thing first.
        void TickFocus() {
            if (focusThing == null) return;
            if (focusThing.isDestroyed || Time.unscaledTime > focusDeadline) { focusThing = null; return; }
            var slot = FindFocusSlot(focusThing, out var inv);
            if (slot) {
                if (!HasGuideMark(slot)) slot.Attach("guide", false);
                focusThing = null;
                return;
            }
            var magic = inv != null && inv.IsMagicChest ? inv.uiMagic : null;
            if (magic) {
                int index = magic.filteredList.IndexOf(focusThing);
                int size = Math.Max(1, magic.GridSize);
                if (index >= 0 && magic.page != index / size) {
                    magic.page = index / size;
                    magic.Redraw();
                }
            }
        }

        static bool HasGuideMark(ButtonGrid slot) {
            foreach (var t in slot.listAttach) if (t && t.name == "guide") return true;
            return false;
        }

        // The slot of an open container window that shows the thing, and that window.
        internal static ButtonGrid FindFocusSlot(Thing thing, out UIInventory owner) {
            owner = null;
            if (thing == null || thing.parent == null) return null;
            foreach (var layer in LayerInventory.listInv) {
                if (!layer) continue;
                foreach (var inv in layer.invs) {
                    if (!inv || inv.owner == null || !ReferenceEquals(inv.owner.Container, thing.parent)) continue;
                    owner = inv;
                    if (!inv.list) continue;
                    foreach (var pair in inv.list.buttons) {
                        var b = pair.component as ButtonGrid;
                        if (b && ReferenceEquals(b.card, thing)) return b;
                    }
                }
            }
            return null;
        }

        internal static bool IsFocusMarked(Thing thing) {
            var slot = FindFocusSlot(thing, out _);
            return slot && HasGuideMark(slot);
        }

        void Update() {
            HamKeyDialog.Tick();
            // The ability is granted once per loaded game, which also starts with no snapshots read.
            if (!HamAbility.Tick(ResetCaches)) return;
            Guard("walk target", TickPendingWalk);
            Guard("focus item", TickFocus);
            if (reopenAfterOptions && EClass.ui) {
                if (EClass.ui.layers.Count > 0) {
                    sawOptionsLayer = true;
                } else if (sawOptionsLayer) {
                    reopenAfterOptions = false;
                    sawOptionsLayer = false;
                    Guard("reopen after options", () => StorageWindow.Open());
                } else if (Time.unscaledTime > reopenDeadline) {
                    reopenAfterOptions = false;
                }
            }
            if (!HamKeyDialog.Busy && !EInput.isInputFieldActive && HamKeys.Down(Hotkey.Value)) {
                Guard("hotkey", StorageWindow.Toggle);
            }
        }
    }

    internal static class Hooks {
        internal const string OwnMenu = "Smart Storage", OptionsId = "ham.smartstorage";

        internal static void Install(Plugin plugin) {
            plugin.Hook(typeof(UIContextMenuManager), "Create", postfix: nameof(AfterCreateMenu));
            plugin.Hook(typeof(Zone), "Deactivate", prefix: nameof(BeforeZoneDeactivate));
            plugin.Hook(typeof(InvOwner), "CanShiftClick", postfix: nameof(AfterCanShiftClick));
            plugin.Hook(typeof(InvOwner), "OnShiftClick", prefix: nameof(BeforeOnShiftClick));
            plugin.Hook(typeof(DragItemCard), "OnDrag", prefix: nameof(BeforeOnDrag));
            plugin.Hook(typeof(DragItemCard), "OnDragSpecial", prefix: nameof(BeforeOnDragSpecial));
            plugin.Hook(typeof(DragItemCard), "OnEndDrag", postfix: nameof(AfterEndDrag));
        }

        internal static void RegisterOptions(Plugin plugin) {
            HamOptions.Mod(OptionsId, () => OwnMenu).Page("general", () => OwnMenu)
                .Header(() => StorageText.T("일반"))
                .Key(() => StorageText.T("여는 단축키"), () => HamKeys.Name(plugin.Hotkey.Value), () => {
                    HamKeyDialog.Show(
                        StorageText.T("사용할 키를 누르자. Esc와 Enter는 지정할 수 없다."),
                        StorageText.T("비우기"),
                        false,
                        key => plugin.Hotkey.Value = key);
                }, () => plugin.Hotkey.Value = new KeyboardShortcut(KeyCode.None))
                .Choice(() => StorageText.T("슬롯 크기"),
                    () => new[] { StorageText.T("작게 (36)"), StorageText.T("보통 (40)"), StorageText.T("크게 (44)") },
                    () => Mathf.Clamp(plugin.SlotSize.Value, 0, 2),
                    v => { plugin.SlotSize.Value = v; StorageWindow.ReopenIfOpen(); },
                    () => { plugin.SlotSize.Value = 1; StorageWindow.ReopenIfOpen(); })
                .Toggle(() => StorageText.T("같은 아이템 묶어 보기"), plugin.GroupSame)
                .Hint(() => StorageText.T("실제 칸은 그대로 두고 같은 종류의 물건을 한 칸으로 겹쳐 표시한다."))
                .Toggle(() => StorageText.T("창을 닫을 때 검색어 초기화"), plugin.ClearSearchOnClose)
                .Choice(() => StorageText.T("일괄 정리 기준"),
                    () => new[] { StorageText.T("상자 자동 정리 규칙만"), StorageText.T("규칙 + 같은 물건 겹치기") },
                    () => Mathf.Clamp(plugin.DumpMode.Value, 0, 1),
                    v => plugin.DumpMode.Value = v,
                    () => plugin.DumpMode.Value = 0)
                .When(() => !Plugin.ReadOnly)
                .Header(() => StorageText.T("세계 밸런스"))
                .Toggle(() => StorageText.T("상자를 읽기 전용으로 사용"), plugin.ReadOnlyContainers)
                .Hint(() => StorageText.T("창에서는 물건을 꺼내거나 넣지 않는다. 아이템을 누르면 그 상자로 걸어가 열고 아이템 칸을 가리킨다."))
                .Header(() => StorageText.T("다른 거점 기록"))
                .Toggle(() => StorageText.T("방문한 거점 읽기 전용으로 기록"), plugin.SaveSnapshots)
                .Toggle(() => StorageText.T("텐트 기록도 표시"), plugin.IncludeTentSnapshots)
                .When(() => plugin.SaveSnapshots.Value)
                .Hint(() => StorageText.T("텐트 안에서는 바로 입출고하고, 밖에서는 마지막 방문 기록만 본다."))
                .Header(() => StorageText.T("포함할 상자"))
                .Toggle(() => StorageText.T("냉장고와 쿨러박스"), plugin.IncludeCoolers)
                .Toggle(() => StorageText.T("공유 상자"), plugin.IncludeShared)
                .Toggle(() => StorageText.T("판매 상자와 판매 표시 상자"), plugin.IncludeShop)
                .Toggle(() => StorageText.T("출하함"), plugin.IncludeShipping)
                .Toggle(() => StorageText.T("택배함"), plugin.IncludeDelivery)
                .Toggle(() => StorageText.T("급여함"), plugin.IncludeSalary)
                .Toggle(() => StorageText.T("은행 금고"), plugin.IncludeDeposit)
                .Toggle(() => StorageText.T("양조통과 양봉통"), plugin.IncludeProcessors)
                .Toggle(() => StorageText.T("마네킹"), plugin.IncludeMannequins);
        }

        static void AfterCreateMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
            Plugin.Guard("system menu", () => HamOptions.Door(__result));
            Plugin.Guard("guide entry", () => Guide.Door(__result));
        }

        static void BeforeZoneDeactivate() {
            Plugin.Guard("zone snapshot", Snapshots.CaptureCurrentZone);
            StorageData.ResetScanCache();
        }

        static void AfterCanShiftClick(InvOwner __instance, ButtonGrid b, bool rightMouse, ref bool __result) {
            var win = StorageWindow.Instance;
            if (!win || __instance is StorageBoxInvOwner) return;
            try {
                if (!win.IsExternalBagShiftItem(__instance, b, rightMouse)) return;
                var target = win.ResolveExternalBagShiftTarget(__instance, b, rightMouse);
                if (target != null) {
                    __result = true;
                    if (EInput.isShiftDown) {
                        LayerInventory.highlightInv = null;
                        win.MarkShiftReceiveHighlight(target);
                    }
                } else if (win.HasStrictShiftFilter) {
                    // Ignore items rejected by the active container or category distribution rules
                    // rather than leaking them sideways into another open player bag.
                    __result = false;
                    if (EInput.isShiftDown) LayerInventory.highlightInv = null;
                }
            } catch (Exception e) {
                Plugin.Warn("CanShiftClick check failed: " + e.Message);
            }
        }

        static bool BeforeOnShiftClick(InvOwner __instance, ButtonGrid b, bool rightMouse) {
            if (!StorageWindow.Instance || __instance is StorageBoxInvOwner) return true;
            try {
                if (StorageWindow.Instance.TryDepositExternalBag(__instance, b, rightMouse)) return false;
            } catch (Exception e) {
                Plugin.Warn("OnShiftClick deposit failed: " + e.Message);
            }
            return true;
        }

        static bool BeforeOnDrag(DragItemCard __instance, bool execute, bool cancel, ref bool __result) {
            if (cancel || !StorageWindow.Instance) return true;
            try {
                if (StorageWindow.Instance.TryHandleExternalDrag(__instance, execute, out bool res)) {
                    __result = res;
                    return false;
                }
            } catch (Exception e) {
                Plugin.Warn("OnDrag deposit failed: " + e.Message);
            }
            return true;
        }

        static bool BeforeOnDragSpecial(DragItemCard __instance, ref bool __result) {
            if (!StorageWindow.Instance) return true;
            try {
                if (StorageWindow.Instance.TryHandleExternalDragSpecial(__instance, out bool res)) {
                    __result = res;
                    return false;
                }
            } catch (Exception e) {
                Plugin.Warn("OnDragSpecial deposit failed: " + e.Message);
            }
            return true;
        }

        static void AfterEndDrag() {
            Plugin.Guard("end drag refresh", StorageWindow.OnGlobalEndDrag);
        }
    }
}
