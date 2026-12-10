# Ham Smart Storage instructions

These rules apply to `mods/HamSmartStorage/` and add to the repository instructions in the root `AGENTS.md`. The mod adds the **Smart Storage** ability, which opens one modern unified grid window with native drag-and-drop over reachable containers on your current player-owned base or inside a tent, plus read-only snapshots of other visited bases and tents.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, guarded `Hook` helper, ability grant, optional hotkey, walk-and-open watcher and `HamOptions` page |
| `src/StorageAbility.cs` | The `ActSmartStorage` ability (element `961204`, alias backup key `961205`), cloned from Quick Craft (`6012`), and its blue chest icon |
| `src/StorageData.cs` | Container scan, ownership/reachability checks, special container classification, item entry indexing, grouping, sorting, filtering, deposit routing and bulk dump |
| `src/Snapshots.cs` | Per-save JSON read-only snapshots for visited player bases and tents |
| `src/StorageWindow.cs` | Standalone luminous warm-slate grid-only `ELayer` window (`allowInventoryInteraction = true`) with active-scope header, inline container rename, capacity gauge pill, settings gear shortcut, corner/edge resize with dynamic column reflow, custom multi-select filter popovers, sidebar drop targets with hover gear buttons, virtualized grid viewport (divided into per-container drop sections in `All` view), inline expanded group strip, floating transient toast, vanilla Shift-focus/sweep and native `DragItemCard` drag-and-drop |
| `src/ContainerConfig.cs` | Mirrors `UIInventory.RefreshMenu()` via `CreateContextMenuInteraction()` (`hideOnMouseLeave = false`), covering sort, magic-chest category filter type, distribution priority / simple flag grid / advanced `UIDistribution` prefab tree, rot rules, autodump, container config and window appearance |
| `src/Ui.cs` | Luminous warm stone-slate uGUI primitives, procedural anti-aliased sprites/icons, `StorageSlotList` (`BaseList` shim), `StorageBoxInvOwner` (Shift/Ctrl/Alt overrides), resize handle and pointer components |
| `src/StorageText.cs` | Forwarding wrapper for `HamText` in `shared/HamCore`; catalogs in `src/i18n/` |
| `src/Guide.cs` | Player guide book (`HamGuideBook`), **Ham Guide** entry (`HamGuideWindow.Door`) and localized guide window labels |
| `src/Automation.cs` | Test entry for the QA harness (`call|HamSmartStorage.Automation|Run|<step>`) |

## Design decisions

- Restrained walnut-ironstone uGUI `ELayer` designed as a compact RPG inventory window rather than a pill-and-dot dashboard: near-square corners (`0.8–2.2 px`), triple 1px outer frame (`WindowOuterInk`, brass-pewter rim, inner highlight) with a smooth soft shadow, subtle vertical luminance gradients on panels and beveled buttons (`PanelGrad`, `BtnFill`), double recessed groove dividers, and inset-shaded inventory slots (`SlotFill`). Slots default to `40x40` (selectable `36 / 40 / 44 px` in settings, preserving 1:1 native item sprites at default size) with a tight `2 px` gap. Status messages use a brief flat bordered floating strip with no permanent footer bar.
- Header shows the active scope or container sprite unboxed beside its name (with inline editing backed by `Card.c_altName` when a live container is selected), a clean unboxed capacity readout paired with a flush `3 px` underline fill bar (plus a compact square filtered-count tag when narrowed), and a top-right gear button next to the action buttons that opens this mod's page in the shared `HamOptions` window (reopening Smart Storage automatically once settings close). The window can be moved by its header and resized from any corner or edge (persisted in `WindowWidth` / `WindowHeight`), dynamically recomputing grid columns.
- In `All` view, the grid is virtualized into per-container sections separated by clean flat divider headers (icon, name, horizontal rule stretching to capacity, and gear button), followed by item rows or an inset empty drop strip. Dragging an item over any part of a section frames and targets that container directly. Hovering a live container row in the sidebar (or inspecting its section header) exposes a gear icon that opens Elin's native container configuration menu (`ContainerConfig.Open`).
- Categories live once in the left sidebar (`Ctrl+click` toggles multi-select), with beveled selection washes and no vertical accent bar. Custom floating multi-select filter sheets use a single framed panel separated by thin vertical column rules and underlined headers (no nested cards or decorative bullet dots) for `Status` (3 columns with subtly tinted semantic labels) and `Effect` (up to 4 columns grouped by `SourceElement.Row.category` / `primary` tag, with `Any` / `All` mode and live search), paired with a matching single-select `Sort` sheet (`Asc` / `Desc`).
- `option.allowInventoryInteraction = true` keeps vanilla Elin inventory input active while open. `StorageBoxInvOwner` overrides `CanShiftClick`/`OnShiftClick`, `CanCtrlClick`/`OnCtrlClick` (native `ShowSplitMenu`) and `CanAltClick`/`OnAltClick` so Shift-hover highlights the target floating bag via `LayerInventory.highlightInv`, hovering a floating bag item with `Shift` held highlights the exact resolved destination container (sidebar row, full golden section rim, and a strip at the bottom of the grid with the container icon and `Put in <name>` when its section is out of view and no single container is locked), and `Shift+click` / `Shift+drag-sweep` (or right-drag-sweep) transfers items seamlessly while vacating slots in place until mouse release. When a specific container or category filter is selected on the left, `Shift+click` / `Shift+drag` from the player's inventory enforces container distribution rules (ignoring non-matching items without falling through to another open floating bag); normal manual drag-and-drop still allows placing any holdable item intentionally.
- Live deposit and withdraw are allowed only when `EClass._zone.IsPCFactionOrTent && !EClass._zone.IsRegion`, and only for unlocked, non-NPC-property containers with a walking path (`PathManager.Instance.RequestPathImmediate`). No balance changes: slot caps, cooling, decay, stacking, carry weight and filters remain vanilla.
- Shipping (`TraitShippingChest`), delivery (`TraitDeliveryChest`) and deposit (`TraitDeposit`) containers resolve to `EClass.game.cards.container_shipping`, `container_deliver` and `container_deposit`, deduplicated by backing instance and excluded from per-zone snapshots and automatic deposit routing.
- Tents (`TraitTent` / `Zone_Tent`) are external zones whose weight is recalculated on exit. Standing inside a tent gives live transfers; inspecting a visited tent from outside uses its read-only snapshot (toggleable in settings).
- Grid-only view; visual grouping (collapsing items with the same card ID, material, `refVal` and identified state into one cell with an inline variant picker strip) is toggleable both on the toolbar and in settings.
- Element ID `961204`, alias `ActSmartStorage` and hot bar backup key `961205` (next after `HamSmartCrafting`'s `961200`/`961201` and `HamSmartTraining`'s `961202`/`961203`) are registered with `HamAbilitySlots.Use`.
- The window never scrolls by itself and never pans with a drag. The user reported the grid sliding down while holding `Shift` to move an item as a bug: do not bring back scroll-into-view for the Shift destination, name it in the strip instead. `Ui.MakeScroll` adds `WheelScrollRect`, a `ScrollRect` whose drag handlers are empty, because a pan under the pointer reads as the item drag misfiring. The `drag-pan` and `shift-preview` test steps fail when the list moves.
- A filter sheet stays inside the window and lines up with the right edge of its button (`BuildPopoverCard`). `Reset` stands left of the filter buttons, since it comes and goes and would push them aside under an open sheet. `MinColumns` is nine, the narrowest window whose toolbar holds the search box and every button.
- Icons of the game go through `Ui.PinIcon`. A sprite of the game is a whole map tile with the object in a part of it, and `RenderRow.SetImage` moves the pivot of the image, so an icon scaled into a row was a speck that slid off its spot. `PinIcon` lays the icon out by the part of the sprite that has pixels (`DrawnPart`, read once per sprite through a render texture) and keeps it centered in its square.
- Text decides the width: `Ui.ChipButton` sizes a button to its label unless `fixedWidth` is set, and a label that can outgrow its row is added to `fitLabels` and cut with `..` after layout. Container names come from `GetName(NameStyle.FullNoArticle, 1)`. Special containers carry no letter mark: one Korean syllable per kind read as a glitch.
- Avoid `U+00B7` (`·`) in in-game strings because Elin's UI font lacks it. Do not define extension methods named `At`, `Stretch`, `Band`, `Place` or `Fill` in `Ui.cs`.

## Guide

The mod carries `shared/HamMarkdown` and ships its player guide in `package/Guide/` (`start`, `moving`, `search`, `snapshots` and `topics*.txt` in EN, KR, JP, CN and ZHTW, with silent English WebM clips under `package/Guide/clips/`). `Hooks.AfterCreateMenu` registers the **Ham Guide** entry through `Guide.Door` right after `HamOptions.Door`, and `Automation.Run` forwards `guide|<step>` to `HamGuideWindow.Automate`. Record and re-encode the four clips with `scripts/qa/scenarios/smart-storage-clips.txt` and `scripts/qa/Clip.ps1`.

## Checks

Build Elin Kit and this mod, run API compatibility check, and run the UI scenario:

```powershell
pwsh scripts/Build.ps1 -Mod HamSmartStorage
pwsh scripts/ApiCheck.ps1 -Mod HamSmartStorage
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-storage.txt -ExtraMod HamSmartStorage -Keep
```
