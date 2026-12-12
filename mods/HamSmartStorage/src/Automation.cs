using System;
using System.IO;
using System.Linq;
using HamShared;

namespace HamSmartStorage {
    // QA harness entry: `call|HamSmartStorage.Automation|Run|<step>`.
    public static class Automation {
        static Thing focusThing;
        static Thing walkTarget;

        public static string Run(string step) {
            var p = (step ?? "").Split('|');
            var slotResult = HamAbilitySlots.Automate(p);
            if (slotResult != null) return slotResult;

            switch (p[0]) {
                case "guide":
                    return HamGuideWindow.Automate(Guide.Book, p.Length < 2 ? "state" : step.Substring(step.IndexOf('|') + 1));
                case "hooks":
                    return Plugin.HookFailures.Count == 0
                        ? "all hooks installed"
                        : "ERROR failed hooks: " + string.Join(", ", Plugin.HookFailures);
                case "ability": {
                    bool row = EClass.sources.elements.map.ContainsKey(StorageAbility.ElementId);
                    bool known = EClass.pc != null && EClass.pc.elements.Has(StorageAbility.ElementId);
                    return row && known ? "ok ability registered and known" : "ERROR row=" + row + " known=" + known;
                }
                case "icon":
                    return HamAbility.HasOwnIcon() ? "ok custom chest icon" : "ERROR fallback icon";
                case "open":
                    return StorageWindow.Open() ? "opened" : "ERROR could not open";
                case "use": {
                    if (!ACT.dict.TryGetValue(StorageAbility.Alias, out var act)) return "ERROR missing act";
                    if (StorageWindow.Instance) return "ERROR the window was open before the ability ran";
                    act.Perform();
                    return StorageWindow.Instance ? "opened via ability" : "ERROR ability did not open window: " + StorageWindow.OpenBlocker();
                }
                case "close":
                    if (StorageWindow.Instance) StorageWindow.Instance.Close();
                    return "closed";
                case "state": {
                    var w = StorageWindow.Instance;
                    if (!w) return "closed";
                    return "live=" + w.IsLive + " node=" + w.ActiveNode
                        + " title=[" + w.HeaderTitleText + "]"
                        + " boxes=" + w.Boxes.Count + " ready=" + w.Boxes.Count(b => b.Ready)
                        + " scope=" + w.ScopeEntries.Count + " visible=" + w.VisibleEntries.Count
                        + " groups=" + w.VisibleGroups.Count + " sections=" + w.SectionCount
                        + " snaps=" + w.OtherSnapshots.Count
                        + " cols=" + w.GridColumns + " size=" + (int)w.CurrentWidth + "x" + (int)w.CurrentHeight
                        + " slot=" + (int)w.CellSize + " group=" + Plugin.Instance.GroupSame.Value
                        + " cats=" + w.SelectedCategoryCount + " statuses=" + w.SelectedStatusCount
                        + " effects=" + w.SelectedEffectCount + " pop=" + w.OpenPopoverKind
                        + " allowInv=" + (EClass.ui && EClass.ui.AllowInventoryInteractions)
                        + " dragging=" + (EClass.ui && EClass.ui.IsDragging);
                }
                case "select":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.SelectNode(p.Length > 1 ? p[1] : "all");
                    return Run("state");
                case "select-box": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    w.SelectNode(w.Boxes[idx].Key);
                    return Run("state");
                }
                case "select-snap": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.OtherSnapshots.Count) return "ERROR snap index " + idx;
                    w.SelectNode("snap:" + w.OtherSnapshots[idx].ZoneUid);
                    return Run("state");
                }
                case "search":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.SetSearch(p.Length > 1 ? p[1] : "");
                    return Run("state");
                case "search-text":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return "search=[" + StorageWindow.Instance.SearchText + "]";
                case "clear-search-on-close":
                    Plugin.Instance.ClearSearchOnClose.Value = p.Length > 1 && p[1] == "on";
                    return "clearSearchOnClose=" + Plugin.Instance.ClearSearchOnClose.Value;
                case "focus-search":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.FocusSearchForTest();
                case "ime-alt-tab":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.CheckImeRecoveryForTest(p.Length > 1 && p[1] == "trigger");
                case "esc-unfocus":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.UnfocusSearchEscForTest();
                case "esc-close":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.BackCloseForTest();
                case "test-ime-append":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.TestImeAppendForTest();
                case "test-chosung": {
                    // Build Hangul fixtures from char codes so CheckLanguages.ps1 only sees real UI strings.
                    string potion = new string(new[] { (char)0xCE58, (char)0xC720, (char)0xC758, ' ', (char)0xD3EC, (char)0xC158 });
                    string ingot = new string(new[] { (char)0xAC15, (char)0xCCA0, ' ', (char)0xC8FC, (char)0xAD34 });
                    string bee = new string(new[] { (char)0xAFC0, (char)0xBC8C });
                    string mixed1 = new string(new[] { (char)0xAC15, (char)0x314A });
                    string mixed2 = new string(new[] { (char)0x3131, (char)0xCCA0 });
                    bool pure = StorageData.ContainsSearchText(potion, "\u314A\u3147") && StorageData.ContainsSearchText(potion, "\u314D\u3145");
                    bool mixed = StorageData.ContainsSearchText(ingot, mixed1) && StorageData.ContainsSearchText(ingot, mixed2);
                    bool doubleCons = StorageData.ContainsSearchText(bee, "\u3132\u3142") && !StorageData.ContainsSearchText(bee, "\u3131\u3142");
                    bool miss = !StorageData.ContainsSearchText(ingot, "\u3134\u3141");
                    var sample = new StorageEntry { SearchBlob = potion + " " + ingot };
                    bool multi = StorageData.MatchesSearch(sample, "\u314A\u3147 \u314D\u3145");
                    bool neg = StorageData.MatchesSearch(sample, "\u3131\u314A -\u3134\u3141") && !StorageData.MatchesSearch(sample, "\u3131\u314A -\u314D\u3145");
                    // Japanese Hiragana <-> Katakana folding, full-width space/minus, and Chinese terms.
                    var jpSample = new StorageEntry { SearchBlob = "\u708E\u306E\u30DD\u30FC\u30B7\u30E7\u30F3 iron ingot" };
                    bool jpKana = StorageData.MatchesSearch(jpSample, "\u307D\u30FC\u3057\u3087\u3093")
                        && StorageData.MatchesSearch(jpSample, "\u708E\u3000\u307D\u30FC\u3057\u3087\u3093")
                        && !StorageData.MatchesSearch(jpSample, "\uFF0D\u307D\u30FC\u3057\u3087\u3093");
                    bool fullWidthAscii = StorageData.MatchesSearch(jpSample, "\uFF29\uFF32\uFF2F\uFF2E");
                    var cnSample = new StorageEntry { SearchBlob = "\u706B\u7130 \u836F\u6C34 \u85E5\u6C34" };
                    bool cnMatch = StorageData.MatchesSearch(cnSample, "\u706B\u7130\u3000\u836F\u6C34")
                        && StorageData.MatchesSearch(cnSample, "\u85E5\u6C34");
                    bool ascii = StorageData.ContainsSearchText("iron ingot", "ingot");
                    bool all = pure && mixed && doubleCons && miss && multi && neg && jpKana && fullWidthAscii && cnMatch && ascii;
                    string detail = "pure=" + pure + " mixed=" + mixed + " double=" + doubleCons + " miss=" + miss
                        + " multi=" + multi + " neg=" + neg + " jpKana=" + jpKana + " fw=" + fullWidthAscii + " cn=" + cnMatch + " ascii=" + ascii;
                    return all ? "ok " + detail : "ERROR " + detail;
                }
                case "slot-size":
                    Plugin.Instance.SlotSize.Value = p.Length > 1 ? Math.Max(0, Math.Min(2, int.Parse(p[1]))) : 1;
                    StorageWindow.ReopenIfOpen();
                    return Run("state");
                case "drag-start":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.StartDragAt(p.Length > 1 ? int.Parse(p[1]) : 0);
                case "drag-cancel":
                    if (!EClass.ui || !EClass.ui.IsDragging) return "ERROR not dragging";
                    EClass.ui.EndDrag(true);
                    return EClass.ui.IsDragging ? "ERROR drag still active" : "cancelled";
                case "group":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.SetGroupMode(p.Length > 1 && p[1] == "on");
                    return Run("state");
                case "shift-withdraw":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.ShiftWithdrawAt(p.Length > 1 ? int.Parse(p[1]) : 0);
                case "resize": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    float rw = p.Length > 1 ? float.Parse(p[1]) : 0f;
                    float rh = p.Length > 2 ? float.Parse(p[2]) : 0f;
                    w.ResizeTo(rw, rh, true);
                    return Run("state");
                }
                case "rename":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.RenameSelected(p.Length > 1 ? p[1] : "");
                case "popover": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    string kind = p.Length > 1 ? p[1].ToLowerInvariant() : "close";
                    if (kind == "status") w.OpenPopover(PopoverKind.Status);
                    else if (kind == "effect") w.OpenPopover(PopoverKind.Effect);
                    else if (kind == "sort") w.OpenPopover(PopoverKind.Sort);
                    else w.ClosePopover();
                    return Run("state");
                }
                case "toggle-cat": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    return w.ToggleCategoryAt(p.Length > 1 ? int.Parse(p[1]) : 0) ? Run("state") : "ERROR cat index";
                }
                case "toggle-effect": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    return w.ToggleEffectAt(p.Length > 1 ? int.Parse(p[1]) : 0) ? Run("state") : "ERROR effect index";
                }
                case "clear-filters":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.ResetFilters();
                    return Run("state");
                case "box-config": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    bool keep = p.Length > 2 && p[2] == "keep";
                    UnityEngine.Vector2? pos = keep
                        ? (UnityEngine.Vector2?)(p.Length > 5
                            ? new UnityEngine.Vector2(float.Parse(p[4]), float.Parse(p[5]))
                            : new UnityEngine.Vector2(500f, 520f))
                        : null;
                    bool ok = ContainerConfig.Open(w.Boxes[idx], w.ReloadAll, pos);
                    var cur = UIContextMenu.Current;
                    bool active = cur != null;
                    if (active && keep && p.Length > 3 && !string.IsNullOrEmpty(p[3])) {
                        var child = cur.AddOrGetChild(p[3]);
                        if (child && child.popper) child.popper.Pop();
                    }
                    int count = active && cur.layoutGroup ? cur.layoutGroup.transform.childCount : 0;
                    string menuName = active ? cur.name : "none";
                    if (active && !keep) cur.Hide();
                    return ok && active ? "ok menu=" + menuName + " items=" + count : "ERROR config menu did not open";
                }
                case "box-config-close":
                    if (UIContextMenu.Current) UIContextMenu.Current.Hide();
                    return "closed config";
                case "shift-preview": {
                    // What Shift over an item of the bag does. The list must stay where the player left it.
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    if (p.Length > 1 && p[1] == "off") return w.SetShiftPreviewForTest(null);
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    var bag = StorageTransfer.ListBagItems();
                    if (idx < 0 || idx >= bag.Count) return "ERROR bag index " + idx;
                    float before = w.MainScrollY;
                    string preview = w.SetShiftPreviewForTest(bag[idx]);
                    float moved = w.MainScrollY - before;
                    string text = preview + " moved=" + moved.ToString("0.#") + " pill=" + w.ShiftDestShown;
                    return Math.Abs(moved) > .5f ? "ERROR the list scrolled by itself: " + text : text;
                }
                case "drag-pan": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    return w.DragPanForTest(p.Length > 1 ? float.Parse(p[1]) : 120f);
                }
                case "check-dist-shift": {
                    var w = StorageWindow.Instance;
                    if (!w || w.Boxes.Count == 0) return "ERROR no boxes";
                    var box = w.Boxes[0];
                    var prev = box.Backing.c_windowSaveData;
                    try {
                        var data = new Window.SaveData { flag = ContainerFlag.resource };
                        box.Backing.c_windowSaveData = data;
                        w.SelectNode(box.Key);
                        var ingot = ThingGen.Create("ingot");
                        var apple = ThingGen.Create("apple");
                        bool rejectIngot = !w.CanAcceptShiftThing(ingot);
                        bool acceptApple = w.CanAcceptShiftThing(apple);
                        ingot.Destroy();
                        apple.Destroy();
                        w.SelectNode("cat:food");
                        var ingot2 = ThingGen.Create("ingot");
                        bool rejectCatMismatch = !w.CanAcceptShiftThing(ingot2);
                        ingot2.Destroy();
                        w.SelectNode("all");
                        return rejectIngot && acceptApple && rejectCatMismatch
                            ? "ok rejectIngot=True acceptApple=True rejectCatMismatch=True"
                            : "ERROR rejectIngot=" + rejectIngot + " acceptApple=" + acceptApple + " rejectCatMismatch=" + rejectCatMismatch;
                    } finally {
                        box.Backing.c_windowSaveData = prev;
                        w.ReloadAll();
                    }
                }
                case "open-settings": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    w.OpenModSettings();
                    return "opening settings";
                }
                case "close-settings":
                    HamOptions.Close();
                    return "closed settings";
                case "expand":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    return StorageWindow.Instance.ExpandGroupAt(p.Length > 1 ? int.Parse(p[1]) : 0) ? "expanded" : "ERROR cannot expand";
                case "expand-first": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = w.VisibleGroups.FindIndex(g => g.HasMultiple);
                    if (idx < 0) return "ERROR no multi-item group";
                    return w.ExpandGroupAt(idx) ? "expanded group " + idx + " (" + w.VisibleGroups[idx].Lead.NameSingle + ", " + w.VisibleGroups[idx].Entries.Count + ")" : "ERROR cannot expand";
                }
                case "status":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.ToggleStatus((StatusFilter)Enum.Parse(typeof(StatusFilter), p[1], true));
                    return Run("state");
                case "sort":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.SetSort((SortKind)Enum.Parse(typeof(SortKind), p[1], true), p.Length > 2 && p[2] == "desc");
                    return Run("state");
                case "access":
                case "readonly":
                    // `access|walk` is the old name of `readonly|on`.
                    Plugin.Instance.ReadOnlyContainers.Value = p.Length > 1 && (p[1] == "walk" || p[1] == "on");
                    return "readonly=" + Plugin.ReadOnly + " " + Run("state");
                case "click-entry": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    string res = w.ClickEntryAt(p.Length > 1 ? int.Parse(p[1]) : 0, out focusThing);
                    if (res.StartsWith("ERROR")) return res;
                    // Read-only: the window closes (next frame) and the character walks; otherwise the click starts a drag.
                    return Plugin.ReadOnly != res.Contains("dragging=True") ? "ok " + res : "ERROR " + res;
                }
                case "focus-state": {
                    if (focusThing == null) return "ERROR no item was clicked";
                    UIInventory inv;
                    bool slot = Plugin.FindFocusSlot(focusThing, out inv) != null;
                    bool marked = Plugin.IsFocusMarked(focusThing);
                    bool storage = StorageWindow.Instance != null;
                    string text = "window=" + (inv != null) + " slot=" + slot + " marked=" + marked + " storage=" + storage + " item=" + focusThing.id;
                    return inv != null && marked && !storage ? "ok " + text : "ERROR " + text;
                }
                case "close-layers":
                    if (EClass.ui) EClass.ui.CloseLayers();
                    return "closed layers";
                case "right-click-row": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    return w.RightClickRowForTest(w.Boxes[idx]);
                }
                case "hover-row": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    return w.HoverRowForTest(w.Boxes[idx], !(p.Length > 2 && p[2] == "off"));
                }
                case "walk-row": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    walkTarget = w.Boxes[idx].Owner;
                    return w.WalkRowForTest(w.Boxes[idx]);
                }
                case "walk-state": {
                    if (walkTarget == null || EClass.pc == null) return "ERROR no walk";
                    int dist = EClass.pc.pos.Distance(walkTarget.pos);
                    return dist <= 1 ? "ok arrived dist=" + dist + " window=" + (StorageWindow.Instance != null) : "ERROR dist=" + dist;
                }
                case "withdraw": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.VisibleEntries.Count) return "ERROR entry index " + idx;
                    var e = w.VisibleEntries[idx];
                    int amt = p.Length > 2 ? int.Parse(p[2]) : e.Num;
                    return w.WithdrawEntry(e, amt) ? "ok " + Run("state") : "ERROR withdraw failed";
                }
                case "deposit": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    var bag = StorageTransfer.ListBagItems();
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= bag.Count) return "ERROR bag index " + idx;
                    var t = bag[idx];
                    int amt = p.Length > 2 ? int.Parse(p[2]) : t.Num;
                    return w.DepositThing(t, amt) ? "ok scroll=" + w.MainScrollY.ToString("0.#") + " " + Run("state") : "ERROR deposit failed";
                }
                case "deposit-scroll": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    w.SelectNode("all");
                    float before = w.MainScrollY;
                    var bag = StorageTransfer.ListBagItems();
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= bag.Count) return "ERROR bag index " + idx;
                    var t = bag[idx];
                    var expectedDest = StorageTransfer.PickDepositTarget(t, w.Boxes, false);
                    if (!w.DepositThing(t, 1)) return "ERROR deposit failed";
                    float after = w.MainScrollY;
                    bool visible = expectedDest != null && w.IsBoxSectionVisibleForTest(expectedDest.Key);
                    return visible
                        ? "ok dest=" + expectedDest.Name + " before=" + before.ToString("0.#") + " after=" + after.ToString("0.#")
                        : "ERROR deposited section not visible: dest=" + (expectedDest != null ? expectedDest.Name : "none") + " before=" + before.ToString("0.#") + " after=" + after.ToString("0.#");
                }
                case "dump":
                    if (!StorageWindow.Instance) return "ERROR not open";
                    StorageWindow.Instance.DoBulkDump();
                    return Run("state");
                case "dump-mode":
                    Plugin.Instance.DumpMode.Value = p.Length > 1 && p[1] == "1" ? 1 : 0;
                    return "dump-mode=" + Plugin.Instance.DumpMode.Value;
                case "star": {
                    var w = StorageWindow.Instance;
                    if (!w) return "ERROR not open";
                    int idx = p.Length > 1 ? int.Parse(p[1]) : 0;
                    if (idx < 0 || idx >= w.Boxes.Count) return "ERROR box index " + idx;
                    StorageWindow.ToggleFavorite(w.Boxes[idx].Key);
                    w.ReloadAll();
                    return "favorites=" + string.Join(",", StorageWindow.Favorites);
                }
                case "zone-name": {
                    if (EClass._zone == null) return "ERROR no zone";
                    EClass._zone.name = p.Length > 1 ? p[1] : "";
                    return "zone=" + EClass._zone.Name;
                }
                case "tooltips": {
                    bool on = p.Length > 1 && p[1] == "on";
                    if (TooltipManager.Instance) {
                        if (!on) TooltipManager.Instance.HideTooltips(true);
                        TooltipManager.Instance.gameObject.SetActive(on);
                    }
                    return "tooltips=" + (on ? "on" : "off");
                }
                case "snapshot-save":
                    Snapshots.CaptureCurrentZoneSync();
                    return "saved";
                case "seed-sample": {
                    // For isolated QA save copies: places sample chests with varied charges/states near the player.
                    var pc = EClass.pc;
                    if (pc == null || !StorageData.IsLiveZone()) return "ERROR not in live base";
                    var p1 = pc.pos.GetNearestPoint(false, false, false) ?? pc.pos;
                    var chestA = ThingGen.Create("chest3");
                    chestA.c_lockLv = 0;
                    chestA.things.DestroyAll();
                    chestA.c_altName = "Gear & Wands";
                    EClass._zone.AddCard(chestA, p1).Install();
                    var rod1 = ThingGen.Create("rod", 10); rod1.c_charges = 3; rod1.c_IDTState = 0; rod1.refVal = 50400; rod1.ChangeMaterial("oak"); chestA.AddThing(rod1, false);
                    var rod2 = ThingGen.Create("rod", 10); rod2.c_charges = 7; rod2.c_IDTState = 0; rod2.refVal = 50400; rod2.ChangeMaterial("oak"); chestA.AddThing(rod2, false);
                    var rod3 = ThingGen.Create("rod", 10); rod3.c_charges = 2; rod3.c_IDTState = 0; rod3.refVal = 50400; rod3.ChangeMaterial("oak"); chestA.AddThing(rod3, false);
                    var pot1 = ThingGen.Create("potion", 10); pot1.SetNum(6); pot1.blessedState = BlessedState.Blessed; pot1.c_IDTState = 0; pot1.ChangeMaterial("glass"); chestA.AddThing(pot1, false);
                    var pot2 = ThingGen.Create("potion", 10); pot2.SetNum(14); pot2.c_IDTState = 0; pot2.ChangeMaterial("glass"); chestA.AddThing(pot2, false);
                    var pot3 = ThingGen.Create("potion", 10); pot3.SetNum(2); pot3.blessedState = BlessedState.Cursed; pot3.c_IDTState = 0; pot3.ChangeMaterial("glass"); chestA.AddThing(pot3, false);
                    var ingot = ThingGen.Create("ingot"); ingot.SetNum(28); ingot.ChangeMaterial("iron"); chestA.AddThing(ingot, false);
                    var sword = ThingGen.Create("sword_long"); sword.c_IDTState = 0; sword.encLV = 3; chestA.AddThing(sword, false);

                    var p2 = pc.pos.GetNearestPoint(false, false, false) ?? pc.pos;
                    var chestB = ThingGen.Create("fridge");
                    chestB.things.DestroyAll();
                    chestB.c_altName = "Kitchen";
                    EClass._zone.AddCard(chestB, p2).Install();
                    var apple = ThingGen.Create("apple"); apple.SetNum(12); chestB.AddThing(apple, false);
                    var log = ThingGen.Create("log"); log.SetNum(15); log.ChangeMaterial("oak"); chestB.AddThing(log, false);

                    var bagIngot = ThingGen.Create("ingot"); bagIngot.SetNum(4); bagIngot.ChangeMaterial("iron"); pc.AddThing(bagIngot, false);
                    var bagLog = ThingGen.Create("log"); bagLog.SetNum(9); bagLog.ChangeMaterial("oak"); pc.AddThing(bagLog, false);
                    return "seeded 2 containers";
                }
                case "clear-favorites":
                    StorageWindow.ClearFavorites();
                    return "cleared";
                case "clear-snaps": {
                    Snapshots.ResetCache();
                    if (Directory.Exists(Plugin.DataDir))
                        foreach (string f in Directory.GetFiles(Plugin.DataDir, "snapshots-*.json")) File.Delete(f);
                    return "cleared snaps";
                }
                default:
                    return "ERROR unknown step: " + step;
            }
        }
    }
}
