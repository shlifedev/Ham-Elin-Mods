using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartStorage {
    // Mirrors Elin's UIInventory.RefreshMenu() using the exact same ContextInteraction prefab,
    // hideOnMouseLeave behavior, child menu order and handlers (sort, magic-chest category type,
    // distribution priority / simple flag grid / advanced UIDistribution tree, autodump mode,
    // container config and window appearance) backed directly by Card.GetWindowSaveData().
    internal static class ContainerConfig {
        static UIList.SortMode[] cachedSorts;

        static readonly UIList.SortMode[] FallbackSorts = {
            UIList.SortMode.ByCategory,
            UIList.SortMode.ByNumber,
            UIList.SortMode.ByValue,
            UIList.SortMode.ByWeight,
            UIList.SortMode.ByName,
            UIList.SortMode.ByID
        };

        internal static bool CanConfigure(StorageBox box) {
            if (box == null || box.Owner == null || box.Owner.isDestroyed || box.Backing == null) return false;
            Card backing = box.Backing;
            return backing.isThing && !backing.isChara && !backing.isNPCProperty && !(backing.trait is TraitChestMerchant);
        }

        internal static bool Open(StorageBox box, Action onChanged) {
            return Open(box, onChanged, null);
        }

        internal static bool Open(StorageBox box, Action onChanged, Vector2? position) {
            if (!CanConfigure(box)) return false;
            if (UIContextMenu.Current) UIContextMenu.Current.Hide();

            Card backing = box.Backing;
            Thing owner = box.Owner;
            bool isMagicChest = backing.trait is TraitMagicChest;
            bool advMenu = EClass.core.config.game.advancedMenu;
            Window.SaveData data = backing.GetWindowSaveData();
            if (data == null) {
                data = new Window.SaveData();
                backing.c_windowSaveData = data;
            }
            if (data.cats == null) data.cats = new HashSet<int>();

            bool popLeft = !position.HasValue && Input.mousePosition.x > Screen.width * 0.55f;
            TextAnchor childAlign = popLeft ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            UIContextMenu menu = EClass.ui.CreateContextMenuInteraction();
            menu.layoutGroup.childAlignment = TextAnchor.UpperLeft;
            menu.alwaysPopLeft = popLeft;

            // 1. Sort
            var sortMenu = menu.AddChild("sort", childAlign);
            bool advSort = EClass.core.config.game.sortEach;
            UIList.SortMode activeSort = advSort ? data.sortMode : EClass.player.pref.sortInv;
            foreach (UIList.SortMode sortMode in ResolveSortModes()) {
                UIList.SortMode target = sortMode;
                string mark = activeSort == target ? "context_checker".lang() : "";
                sortMenu.AddButton(mark + target.ToString().lang(), () => {
                    if (!EClass.core.config.game.sortEach) EClass.player.pref.sortInv = target;
                    data.sortMode = target;
                    SortBacking(backing, data);
                    SE.Click();
                    onChanged?.Invoke();
                });
            }
            bool activeAsc = advSort ? data.sort_ascending : EClass.player.pref.sort_ascending;
            sortMenu.AddToggle("sort_ascending", activeAsc, a => {
                if (!EClass.core.config.game.sortEach) EClass.player.pref.sort_ascending = a;
                data.sort_ascending = a;
                SortBacking(backing, data);
                SE.Click();
                onChanged?.Invoke();
            });
            if (!isMagicChest) {
                sortMenu.AddToggle("sort_always", data.alwaysSort, a => {
                    data.alwaysSort = a;
                    if (data.alwaysSort) SortBacking(backing, data);
                    SE.Click();
                    onChanged?.Invoke();
                });
            }

            // 2. Magic chest category filter type
            if (isMagicChest) {
                var catMenu = menu.AddChild("catFilterType", childAlign);
                foreach (Window.SaveData.CategoryType item in Util.EnumToList<Window.SaveData.CategoryType>()) {
                    Window.SaveData.CategoryType target = item;
                    string mark = data.category == item ? "context_checker".lang() : "";
                    catMenu.AddButton(mark + ("catFilterType_" + target).lang(), () => {
                        data.category = target;
                        RefreshOpenVanillaInv(backing, false, true, true);
                        SE.Click();
                    });
                }
            }

            // 3. Distribution
            bool allowDist = (!backing.isNPCProperty && !backing.isChara
                && (backing.trait is TraitShippingChest
                    || (backing.GetRoot() is Zone && EClass._zone != null && EClass._zone.IsPCFaction)
                    || backing.GetRootCard() == EClass.pc))
                || EClass._zone is Zone_Tent;
            if (backing.IsPC || backing.trait is TraitChestMerchant) allowDist = false;

            if (allowDist) {
                var dis = menu.AddChild("distribution", childAlign);
                dis.AddSlider("priority_hint", a => a.ToString(), data.priority, a => {
                    data.priority = (int)a;
                }, -5f, 20f, isInt: true, hideOther: false);

                Transform dist = AddSimpleDistribution(dis, data);
                Transform distAdv = AddAdvDistribution(dis, backing, data);
                Action refreshDist = () => {
                    if (dist) dist.SetActive(!data.advDistribution);
                    if (distAdv) distAdv.SetActive(data.advDistribution);
                    if (dis.layoutGroup) dis.layoutGroup.RebuildLayout();
                };
                refreshDist();

                if (backing.trait.IsFridge || advMenu) {
                    dis.AddToggle("onlyRottable", data.onlyRottable, a => {
                        data.onlyRottable = a;
                        SE.ClickOk();
                    });
                }
                dis.AddToggle("noRotten", data.noRotten, a => {
                    data.noRotten = a;
                    SE.ClickOk();
                });
                dis.AddToggle("advDistribution", data.advDistribution, a => {
                    data.advDistribution = a;
                    refreshDist();
                    SE.ClickOk();
                });
                if (advMenu || !data.filter.IsEmpty()) {
                    dis.AddButton(data.filter.IsEmpty() ? "distFilter" : "distFilter2".lang(data.filter), () => {
                        Dialog.InputName("distFilter3", data.filter.IsEmpty(""), (cancel, s) => {
                            if (!cancel) {
                                data._filterStrs = null;
                                data.filter = s;
                                onChanged?.Invoke();
                            }
                        }, Dialog.InputType.DistributionFilter);
                    });
                }
            }

            // 4. Autodump
            if (backing.trait is TraitShippingChest
                || (owner.IsInstalled && EClass._zone != null && (EClass._zone.IsPCFaction || EClass._zone is Zone_Tent))) {
                var dump = menu.AddChild("autodump", childAlign);
                var flags = new[] { AutodumpFlag.existing, AutodumpFlag.sameCategory, AutodumpFlag.distribution, AutodumpFlag.none };
                foreach (AutodumpFlag flag in flags) {
                    AutodumpFlag target = flag;
                    string mark = data.autodump == target ? "context_checker".lang() : "";
                    var btn = dump.AddButton(mark + ("dump_" + target).lang(), () => {
                        SE.Click();
                        data.autodump = target;
                    });
                    if (target != AutodumpFlag.none && btn) {
                        btn.SetTooltipLang("dump_" + target + "_tip");
                    }
                }
            }

            // 5. Config
            var cfg = menu.AddChild("config", childAlign);
            cfg.AddToggle("toggleExcludeCraft", data.excludeCraft, a => {
                data.excludeCraft = a;
                SE.ClickOk();
            });
            if (backing.GetRootCard() == EClass.pc) {
                cfg.AddToggle("toggleDump", data.excludeDump, a => {
                    data.excludeDump = a;
                    SE.ClickOk();
                });
            }
            if (advMenu) {
                cfg.AddToggle("noRightClickClose", data.noRightClickClose, a => {
                    data.noRightClickClose = a;
                    SE.ClickOk();
                });
                cfg.AddToggle("fixedPos", data.fixedPos, a => {
                    data.fixedPos = a;
                    RefreshOpenVanillaInv(backing, true, false, false);
                    SE.ClickOk();
                });
                cfg.AddToggle("toggleItemCompress", data.compress, a => {
                    data.compress = a;
                    SE.ClickOk();
                });
                cfg.AddToggle("toggleShiftToShowMenu", data.shiftToShowMenu, a => {
                    data.shiftToShowMenu = a;
                    SE.ClickOk();
                });
            }
            if (!owner.isChara && (isMagicChest || !owner.trait.IsSpecialContainer)) {
                cfg.AddButton("changeName", () => {
                    Dialog.InputName("dialogChangeName", owner.c_altName.IsEmpty(""), (cancel, altName) => {
                        if (!cancel) {
                            string next = string.IsNullOrWhiteSpace(altName) ? null : altName.Trim();
                            owner.c_altName = next;
                            if (backing != owner) backing.c_altName = next;
                            StorageTransfer.MarkDirty(owner);
                            onChanged?.Invoke();
                        }
                    }, Dialog.InputType.Item);
                });
            }
            if (advMenu) {
                cfg.AddButton("copyContainer", () => {
                    SE.ClickOk();
                    EClass.player.windowDataCopy = IO.DeepCopy(data);
                    EClass.player.windowDataName = owner.Name;
                });
                if (EClass.player.windowDataCopy != null) {
                    cfg.AddButton("pasteContainer".lang(EClass.player.windowDataName), () => {
                        SE.ClickOk();
                        data.CopyFrom(EClass.player.windowDataCopy);
                        RefreshOpenVanillaInv(backing, true, true, false);
                        onChanged?.Invoke();
                    });
                }
            }

            // 6. Window appearance
            var app = menu.AddChild("appearanceWindow", childAlign);
            app.AddToggle("toggleBG", data.useBG, a => {
                data.useBG = a;
                data.color = GetInvStyle(backing, data).gridColor;
                RefreshOpenVanillaInv(backing, true, true, false);
                SE.ClickOk();
            });
            app.AddSlider("size", a => a.ToString(), data.size, num => {
                data.size = (int)num;
                RefreshOpenVanillaInv(backing, false, true, false);
            }, -25f, 25f, isInt: true, hideOther: false);
            if (advMenu && !isMagicChest) {
                app.AddSlider("columns", a => a.ToString(), data.columns, num => {
                    data.columns = (int)num;
                    RefreshOpenVanillaInv(backing, false, true, false);
                }, 0f, EClass.core.config.ui.maxInvColumn, isInt: true, hideOther: false);
            }
            app.AddButton("colorGrid", () => {
                Color resetColor = GetInvStyle(backing, data).gridColor;
                EClass.ui.AddLayer<LayerColorPicker>().SetColor(data.color, resetColor, (state, color) => {
                    data.color = color;
                    RefreshOpenVanillaGridColor(backing, data.color.a == 0 ? resetColor : color);
                });
            });
            if (!backing.isChara) {
                app.AddButton("changeIcon", () => {
                    if (EClass.ui.contextMenu && EClass.ui.contextMenu.currentMenu) {
                        EClass.ui.contextMenu.currentMenu.Hide();
                    }
                    UIContextMenu iconMenu = EClass.ui.CreateContextMenuInteraction();
                    GridLayoutGroup parent = iconMenu.AddGridLayout();
                    var sprites = EClass.core.refs.spritesContainerIcon;
                    for (int i = 0; i < sprites.Count; i++) {
                        int index = i;
                        UIButton btn = Util.Instantiate<UIButton>("UI/Element/Button/ButtonContainerIcon", parent);
                        btn.icon.sprite = sprites[index];
                        btn.SetOnClick(() => {
                            SE.Click();
                            owner.c_indexContainerIcon = index;
                            if (backing != owner) backing.c_indexContainerIcon = index;
                            LayerInventory.SetDirty(owner);
                            if (EClass.ui.contextMenu && EClass.ui.contextMenu.currentMenu) {
                                EClass.ui.contextMenu.currentMenu.Hide();
                            }
                            onChanged?.Invoke();
                        });
                    }
                    iconMenu.Show();
                });
            }
            if (advMenu) {
                var anchorMenu = menu.AddChild("anchor");
                foreach (RectPosition p in Util.EnumToList<RectPosition>()) {
                    RectPosition target = p;
                    anchorMenu.AddButton((data.customAnchor == target ? "★ " : "") + target.ToString().lang(), () => {
                        data.customAnchor = target;
                        RefreshOpenVanillaInv(backing, true, false, false);
                        SE.ClickGeneral();
                    });
                }
            }

            menu.onDestroy = () => {
                if (onChanged != null) Plugin.Guard("container config refresh", onChanged);
            };
            if (position.HasValue) menu.Show(position.Value);
            else menu.Show();
            menu.hideOnMouseLeave = false;
            return true;
        }

        static UIList.SortMode[] ResolveSortModes() {
            if (cachedSorts != null && cachedSorts.Length > 0) return cachedSorts;
            if (LayerInventory.listInv != null) {
                foreach (var layer in LayerInventory.listInv) {
                    if (!layer || layer.invs == null) continue;
                    foreach (var inv in layer.invs) {
                        if (inv && inv.list && inv.list.sorts != null && inv.list.sorts.Length > 0) {
                            cachedSorts = inv.list.sorts;
                            return cachedSorts;
                        }
                    }
                }
            }
            string[] paths = {
                "UI/Layer/LayerInventory/LayerInventoryGrid",
                "UI/Layer/LayerInventoryGrid",
                "UI/Layer/LayerInventory/LayerInventory",
                "UI/Layer/LayerInventory"
            };
            foreach (string path in paths) {
                var layer = Resources.Load<LayerInventory>(path);
                if (!layer) continue;
                var inv = layer.GetComponentInChildren<UIInventory>(true);
                if (inv && inv.list && inv.list.sorts != null && inv.list.sorts.Length > 0) {
                    cachedSorts = inv.list.sorts;
                    return cachedSorts;
                }
            }
            cachedSorts = FallbackSorts;
            return cachedSorts;
        }

        static CoreRef.InventoryStyle GetInvStyle(Card backing, Window.SaveData data) {
            var map = EClass.core.refs.invStyle;
            bool useBg = (data.useBG || backing.trait is TraitToolBelt) && !backing.trait.IDInvStyle.IsEmpty();
            string key = useBg ? backing.trait.IDInvStyle : "transparent";
            if (map.TryGetValue(key, out var style)) return style;
            if (map.TryGetValue("default", out var fallback)) return fallback;
            foreach (var kv in map) return kv.Value;
            return null;
        }

        static void SortBacking(Card backing, Window.SaveData data) {
            bool advSort = EClass.core.config.game.sortEach;
            UIList.SortMode mode = advSort ? data.sortMode : EClass.player.pref.sortInv;
            bool asc = advSort ? data.sort_ascending : EClass.player.pref.sort_ascending;
            bool handled = false;
            if (LayerInventory.listInv != null) {
                foreach (var layer in LayerInventory.listInv) {
                    if (!layer || layer.invs == null) continue;
                    foreach (var inv in layer.invs) {
                        if (inv && inv.owner != null && inv.owner.Container == backing) {
                            inv.Sort();
                            handled = true;
                        }
                    }
                }
            }
            if (!handled) {
                backing.things.Sort(mode, asc);
                if (backing.Thing != null) StorageTransfer.MarkDirty(backing.Thing);
            }
        }

        static void RefreshOpenVanillaInv(Card backing, bool window, bool grid, bool resetMagicCat) {
            if (LayerInventory.listInv == null) return;
            foreach (var layer in LayerInventory.listInv) {
                if (!layer || layer.invs == null) continue;
                foreach (var inv in layer.invs) {
                    if (!inv || inv.owner == null || inv.owner.Container != backing) continue;
                    if (resetMagicCat && inv.uiMagic) inv.uiMagic.idCat = "";
                    if (window) inv.RefreshWindow();
                    if (grid) inv.RefreshGrid();
                }
            }
        }

        static void RefreshOpenVanillaGridColor(Card backing, Color color) {
            if (LayerInventory.listInv == null) return;
            foreach (var layer in LayerInventory.listInv) {
                if (!layer || layer.invs == null) continue;
                foreach (var inv in layer.invs) {
                    if (inv && inv.owner != null && inv.owner.Container == backing && inv.list && inv.list.bgGrid) {
                        inv.list.bgGrid.color = color;
                    }
                }
            }
        }

        static Transform AddSimpleDistribution(UIContextMenu dis, Window.SaveData data) {
            var items = new List<UIContextMenuItem>();
            UIContextMenuItem itemAll = null;
            var flags = Util.EnumToList<ContainerFlag>();
            flags.Remove(ContainerFlag.none);
            GridLayoutGroup grid = dis.AddGridLayout("Context_LayoutDistribution");

            Action refresh = () => {
                bool allOn = true;
                foreach (var it in items) {
                    if (!it.toggle.isOn) { allOn = false; break; }
                }
                if (itemAll) itemAll.toggle.SetIsOnWithoutNotify(allOn);
            };

            itemAll = dis.AddToggle("all", false, on => {
                foreach (var it in items) it.toggle.isOn = on;
                refresh();
                SE.ClickOk();
            });
            foreach (ContainerFlag flag in flags) {
                if (!EClass.sources.categories.map.TryGetValue(flag.ToString(), out var row)) continue;
                ContainerFlag f = flag;
                items.Add(dis.AddToggle(row.GetName(), !data.flag.HasFlag(f), on => {
                    if (on) data.flag &= ~f;
                    else data.flag |= f;
                    refresh();
                    SE.ClickOk();
                }));
            }
            itemAll.transform.SetParent(grid.transform, false);
            var allText = itemAll.GetComponentInChildren<UIText>();
            if (allText) allText.SetText("all".lang(), FontColor.Topic);
            foreach (var it in items) it.transform.SetParent(grid.transform, false);
            refresh();
            return grid.transform;
        }

        static Transform AddAdvDistribution(UIContextMenu dis, Card backing, Window.SaveData data) {
            var ui = Util.Instantiate<UIDistribution>("UI/Layer/UIDistribution");
            if (!ui) return null;
            ui.SetContainer(backing, data);
            return dis.AddGameObject(ui).transform;
        }
    }
}
