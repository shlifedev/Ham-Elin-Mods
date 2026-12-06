# Architecture

The mod is a single BepInEx plugin, the partial class `HamElinKit.Lab`. The namespace is the folder name, as in every mod; the assembly and the package folder are still `ElinDevTools`, the mod's first name, because players have them installed. Files group responsibilities but share state on one instance. Unity IMGUI draws the editor in `OnGUI`.

## Registration

`mods/HamElinKit/src/Lab.cs` defines three registration functions. `Awake` calls the `Register*` methods to populate them.

```csharp
Page(group, id, title, description, render = null);
Cmd(page, id, label, detail, writes, run, params Arg[] args);
Catalog(id, () => IEnumerable<Choice>);
```

A page appears in the Tools panel (`ToolNav.cs`): a category rail on the left and the pages of the selected category on the right, each with two lines of its description. `toolCats` lists the pages of each category in display order; a page it does not name falls back to its group through `groupCats`, so every top-level page is in exactly one category and the QA verb `navcheck` verifies that. The **All** category and any search show the group tree (`DrawTreeList` in `Editor.cs`), and **Favorites** lists `prefs.Stars` in saved order. `SubPage(parent, id, title, description, icon, render)` nests a page one level under another top-level page in the same group; the lists draw an expand arrow in the gutter and store closed nodes in `ClosedGroups` as `page:<id>`. Page and command rows show a star at the right edge when starred or hovered, and a right click opens `OpenTreeMenu` to toggle a favorite, open the page in a window or reorder `prefs.Stars`.

A page with a purpose-built view draws it in the Inspector (`DrawInspectorView` in `Editor.cs`), and the Inspector tab shows the page title (`PanelTitle` in `Docking.cs`); `pageForms` switches a page to its command forms for the session. Every page that is not a bottom-dock tab can also float in a tool window on request (`Windows.cs`): a closable panel with the ID `win:<page id>`, listed in `prefs.OpenWindows` and drawn by `DrawWindowBody`. A window closes with Esc while it is `focusFloat` (`CancelOne` in `Input.cs`). `Preferences.WindowLayout` drops the window positions saved by earlier builds. `Window(pageId, width, height, draw)` gives a page its purpose-built view; the width and height are the size of its window. Each purpose-built view lives in its own `Win*.cs` file and registers through a `partial void Register*Window()` hook called from `RegisterToolWindows`, so a file can be added or removed on its own. A view reads game state directly for display and changes it only through `Do("command.id", …)`.

Set `Section.FoldForms` on a page that draws its own controls so its command forms start folded under one **Command forms** section. The cheats use both: `editor.cheats` renders every category, and each `editor.cheats.*` child page renders one category and owns the commands of that category. A command implements a single action. Its `run` delegate accepts a string array and returns a result string. Invalid inputs raise exceptions with Korean source messages. Set `writes` for operations that modify save data so they pass through the original-save guard.

An `Arg` supplies a label, default, hint and source. A catalog ID as the source produces a picker. Otherwise `Resolve` in `UiFields.cs` infers the widget from the default and hint. Specify `.Int(min, max)`, `.Float(min, max)` or `.Bool()` if inference chooses incorrectly. A catalog returns `Choice(id, label, detail)` entries. Add a case to `BuildThumb` in `UiIcons.cs` to associate images with a new catalog.

`RunCommand` in `Scenarios.cs` handles form submission (`Submit`), Inspector, browser and map actions (`Do`), and scenario replay. This keeps the write gate, console log and scenario recorder on the same execution path.

## Source files

| File in `mods/HamElinKit/src/` | Responsibility |
|---|---|
| `Lab.cs` | Plugin entry point, registration API, logging, game build check and `Update` |
| `Editor.cs` | `OnGUI`, toolbar, map overlay, status bar, the tree list of the Tools panel, Inspector and command forms |
| `ToolNav.cs` | Tools panel: category table, rail, described page list and the category check |
| `Windows.cs`, `Win*.cs` | Page windows and registration hooks; one purpose-built page view per `Win*.cs` file |
| `Docking.cs` | Horizontal or vertical split of the two left panels, bottom dock, floating windows, edge/tab/menu docking and pointer routing |
| `Ui.cs` | Theme, textures, styles, drawing primitives, tooltips, splitters, searches and virtual lists |
| `UiFields.cs` | Numeric, slider, toggle, segment, dropdown and picker rows, collapsible sections and argument-to-widget resolution |
| `UiPopup.cs` | Search pickers, context menus and modal confirmations |
| `UiIcons.cs` | Game sprites, material tinting and icon glyphs |
| `Browser.cs` | Asset types, categories, search, grids, lists and drag operations |
| `Inspector.cs`, `Hierarchy.cs` | Asset, character, item and tile inspection, and the current region's character and item tree |
| `SceneTools.cs` | Map selection, placement, painting and erasing, context menus, `Do` and quick `lab.*` commands |
| `Quick.cs`, `Input.cs` | Weather, time and travel panels, input ownership, shortcut and Harmony input hooks |
| `KitText.cs`, `i18n/` | Select embedded translations for the game language. Translate at display time to preserve Korean source strings used by saved scenarios. The build checks keys and format arguments. |
| `Catalog.cs` | Console, game data tab, settings and mods page, self-test |
| `Scenarios.cs` | Preferences in `workspace.json`, `RunCommand`, scenario recording, replay and comparison |
| `Sandbox.cs`, `SandboxGuard.cs` | Write gate, cloning, checkpoint and restore operations, Harmony isolation hooks |
| `SandboxSnapshot.cs`, `SandboxFiles.cs` | Capture the in-memory world on disk and copy files safely |
| `Content*.cs` | Items, characters, combat, spells and crafting commands and catalogs |
| `World*.cs`, `TerrainArea.cs`, `TerrainHeight.cs` | Maps, terrain, the terrain height brush, travel, weather, daily life, settlements and story |
| `Cheats.cs`, `Cheat*.cs` | Cheat categories (`AddCheatCategory`), rule switches, player and party cheats, damage meter and hidden medals. `CheatMedals.cs` reads and edits the saved maps of other zones as JSON and reads unvisited zones from their templates. |
| `Render*.cs` | Scene previews, A/B captures, frame times, effects and sounds. `RenderIndex.cs` holds static resource paths. |
| `Activities.cs`, `Automation.cs` | Minigames and the QA harness's single-line `Automate` interface, respectively |

## Drawing and selection

`Editor.cs` processes `OnGUI` in this order:

1. `PopupGuard` handles clicks outside an open popup.
2. `ComputeLayout` calculates the toolbar, status bar, dock and game viewport (`viewRect`) rectangles.
3. `DrawSplitters` processes dock boundaries before controls can consume their input.
4. Draw fixed docks, the top and status bars, the bottom overlay and then floating windows. The pressed window retains pointer ownership until button release.
5. `HandleScene` routes clicks in the viewport to map tools.
6. Draw popups, the drag preview and tooltips.

The Inspector renders one selection, `Sel`, representing none, a page, an asset, an entity or a tile. Its default position is the second column beside Tools. The workspace stores column widths and split direction. Older active-tab keys `Upper` and `Lower` correspond to the first and second columns. Wide sections (terrain height, scenarios, data, image comparisons and frame times) default to the bottom dock through `Section.Wide`. `RegisterPanels` places the terrain height tab right after Assets; the QA verb `tab|bottom|N` counts tabs in that order. `Go` and `Select` use `ShowPanel` to activate the tab wherever the player has docked it.

Selecting an entity or tile updates `TargetPoint` and `TargetCard`. `SceneTick` follows a selected moving character each frame.

## Input ownership

Esc calls `HotItemContext.Show("system", …)` from `AM_BaseGameMode`. When `UIContextMenuManager.Create` returns the system menu, the mod adds Elin Kit to its `Ham` submenu. Every Ham mod puts its entry there through `shared/HamMenu`, which finds the submenu by its label and makes it when no other mod has. The same hook calls `HamOptions.Door` for the entry of the settings window the Ham mods share, where the kit has a page with a button that opens it and a row for its shortcut (`RegisterOptions` in `Input.cs`, with `shared/HamOptions`). After `ContentConfigInput.OnInstantiate` builds the default binding list, the mod adds its row under Menu. That row, the row in the settings window and the mod's own settings use the same `Dialog.Keymap` dialog (`PickBinding`) and BepInEx preferences, so a key that is taken is refused in all three.

`TickInput` in `Input.cs` decides ownership each frame.

| Situation | State | Input received by Elin |
|---|---|---|
| Pointer over a dock or popup, text editing, or dragging | `capFull` | Input consumed with `EInput.Consume`; UI and action updates are intercepted. |
| Pointer over the game view with Select, Place, Paint or Erase | `capMouse` | Keyboard, middle button and wheel. The tool receives left and right clicks. |
| Pointer over a game window such as the bag | `gameUi` | All input |
| Play tool active | Both capture flags off | All input |

`GameUiUnder` uses a uGUI raycast to test whether the topmost target is on UI layer 5. The editor enables Korean IME composition only when an editor text field has focus.

## Save protection

- `CanWrite` requires a verified clone or explicit permission to modify the original in the current session.
- `RequestWrite` opens `OpenWriteGate` when permission is missing. It discards the pending action because changing worlds invalidates captured entities and coordinates.
- `CreateSandbox` captures the in-memory world with `SandboxSnapshot.Capture`, validates it, publishes it as an `elinlab_<guid>` slot and opens it. The initial state and current checkpoint live separately under `ElinDevTools/sandboxes/<id>`.
- While a clone is active, `SandboxGuard` redirects save and temporary paths to it. It blocks deletion of the clone's slot, a backup of that slot by anything but the clone itself, cloud preparation, preference writes, Steam achievements and online posts. The other saves stay with the game's load menu, which remains usable: deleting one there, restoring its backup and the backup the game makes of a save from an older version work as without a clone. Blocking those left a restored backup merged over newer files.
- If any isolation hook fails to install, the guard removes the group, sets `InstallError` and refuses cloning.

## Persistent data

Under `%USERPROFILE%\AppData\LocalLow\Lafrontier\Elin\ElinDevTools`:

- `workspace.json` contains dock sizes, scale, foldouts, favorites, recent assets and saved scenarios (the `Preferences` class).
- `run-*.json` stores scenario reports. `captures/` and `performance/` hold A/B images and frame CSVs.
- `sandboxes/` contains clone registrations and checkpoints.

Shortcut preferences live in `<game>\BepInEx\config\local.elin.devtools.cfg`.

## Adding a feature

Register a `Cmd` in the relevant `Content*.cs` or `World*.cs` file and add a `Catalog` when users need choices. Registration creates a page form and makes the command available to search, favorites and scenarios. Give frequent actions a direct entry point through `ButtonRow` and `Do` in the Inspector, `OpenSceneMenu`, a `Quick.cs` panel, or the browser's `assetKinds` and `LoadKind`. Record new named game references in `mods/HamElinKit/touchpoints.json`. Extend `Automation.cs` if QA needs another verb.
