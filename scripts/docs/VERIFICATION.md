# Verification history

## Shared HamCore and the HamElinKit namespace (2026-12-06)

The translation lookup, the guarded patch helper, the log helpers and the READY line of four mods moved to `shared/HamCore`, and Elin Kit's namespace and resource prefix became `HamElinKit`. Nothing a player sees changed. Checked on EA 23.362 Patch 1 with the installed game running on the same PC, which made some runs unreliable; see "Cleanup and known behavior" in [qa.md](qa.md).

- All five mods built without warnings. `CompatCheck.ps1` passed: 3,139 compiled references and 53 named targets for Elin Kit, 859 and 4 for Ham Auto Explore & Work, 876 and 1 for Ham Ability Window+, 956 and 5 for Ham Smart Crafting, 147 and 1 for Ham Rain Guard.
- Every mod logged `READY … failed-hooks=0` under its own name in the isolated player, with all five loaded together.
- Passed without step errors on the final build: `update-smoke.txt` (self test without problems, 9 input hooks), `languages.txt` (English, Japanese, Chinese and Korean, and the other packs), `language-menu.txt` (12 flags, read as `HamElinKit.Flag.*`), `smart-crafting.txt` (5 hooks, one of them a property getter, and English labels through `HamText`), `ham-auto-area.txt`, `ham-auto-explore.txt` and `ham-menu.txt`.
- A build made with `-TestMvid`: Elin Kit showed its warning and the self test reported the mismatch, and Ham Rain Guard logged the new `GAME BUILD` line.
- `ham-auto.txt` passed four runs in a row after two runs that each lost one act at a different step (`Failed at …: TaskHarvest`, then `Failed at …: TaskMine`). A build of the commit before passed five of five. The changed code is not on the path of a job, so this is read as the unreliable runs above, and it is worth one more run with the game closed.
- The `key|vk` steps were taken in some runs and not in others, on both builds. `ham-menu.txt`, run in turn three times each: the build of the commit before failed once, the final build twice, with the same eight errors after the first key. `languages.txt` failed once at a key step and passed on the next run.
- `ham-auto-keys.txt` passed once early in the session. Its last run reported four errors: key steps again, and the installed game's explore key had become Z in the meantime, which the copied config brought along.
- Not passed, and the same on the build of the commit before: `Verify.ps1` stopped at `지역에 진입한 뒤 사용할 수 있습니다`, because the only save stood on the world map, and `ability-window.txt` reported two errors, because the installed game had last shown the Ability tab. Run both again from a save inside a zone and with `Tab = all`. Up to that point `Verify.ps1` cloned the save and ran its commands through the renamed `HamElinKit.Lab`.

## Workshop package folder (2026-12-05)

On EA 23.362 Patch 1, Elin skipped package version `0.1.0`. After changing the target version to `0.23.362`, the isolated player loaded Elin Kit 2.0.0.

Ran `scripts/Pack.ps1 -Dll scripts/out/ElinDevTools.dll` with an existing DLL. API compatibility passed and all five files matched the ZIP by hash. The DLL from `dist/ElinDevTools/` passed integration testing with a retained QA save copy. An open game dialog prevented cloning in the default test slot. The source build at the time stopped on missing English translations. These results apply to the existing DLL.

## Japanese dock tabs (2026-12-05)

The isolated player displayed ツール, 階層 and チート on one line in the default left dock at 125%. Clicking each title switched tabs. Narrowing the dock moved チート to the second row. Clicking that tab opened Cheats at 100% and 125%. The Inspector could dock in the second row and move back to the adjacent column. Captures showed the tab background colors and the active tab's blue line.

## Toolbar language selector (2026-12-05)

Selected all 12 languages with the flag button on EA 23.362 Patch 1. A manual selection survived game-language changes and configuration reload. Selecting **Follow game language** restored automatic switching. All 98 isolated menu steps completed without errors. At 100% and 125%, captures showed the flag, language name and selected list entry beside the close button. DLL SHA-256 `C942295560050BCA4ED662950BEEBF115978B961F3EE15C4EC6AA15ED139D6EA`.

## Languages, Esc menu and shortcut (2026-12-04)

- DLL SHA-256 `B01F23E0E134346DF62BF086E92DF558C9169089EEE2A10D4A29C3D4539BD2A9`, EA 23.362 Patch 1. Verified 2,533 game references, 37 named targets, save cloning and checkpoint restoration.
- The first entry of the Esc menu opened Elin Kit. In the game's input settings, F14 could be assigned, Delete cleared the binding, Esc canceled changes, and the assigned F14 opened the editor.
- Captured eight screenshots in 71 language and input steps. Switched the game itself among Korean, English, Japanese and Simplified Chinese. Checked translation resource loading for the other eight packs. Checked strings and format arguments for all 12 languages. Native-speaker review was still outstanding.

## Side-by-side docking (2026-12-04)

DLL SHA-256 `015BF61B2F10C8950CF8977A47049C9AE5D2E3285F2DC9E87C342BCBD8A19044`. Verified 2,461 game references and 35 named targets on EA 23.362 Patch 1.

The isolated player reported adjoining, equally tall Cheats and Inspector rectangles with the map immediately beside them. Dragging the divider 44 pixels changed the column widths from 224/340 to 268/296. They persisted after settings reload. Synthetic input switched horizontal and vertical layouts through the tab context menu and docked the Inspector against the right edge of Tools. All 68 docking and 23 input steps passed. The preview shows Cheats and the wall Inspector side by side at 125%.

## Docking and bottom map tools (2026-12-04)

DLL SHA-256 `81D1E683C46A978A0362F179EAC81AC63A06544F2DF9AF47A1ED5072C5BBF7CF`. Verified 2,461 game references and 35 named targets on EA 23.362 Patch 1.

Synthetic mouse input detached the lower-left Inspector and redocked it at the bottom and lower left. Its floating position survived workspace reload. Detached Assets, docked it at the upper left and inspected the thumbnail grid at 125% with the lower-left Inspector visible. The bottom eraser button switched tools. Checked all three splitters and the asset context menu. Physical map tile picking remained outside the test.

## Cheats tab and automatic wall alignment (2026-12-04)

- DLL SHA-256 `94E90FA43D367BE43933326216892C11D5FF688F80021B23A85A448171B7185A`, EA 23.362 Patch 1. The isolated player registered 38 pages, 148 actions and 48 catalogs.
- `scripts/qa/scenarios/cheats.txt` checked elevation, floor, wall and terrain object on all 41 × 41 tiles. Spawned hostile and friendly putits separately. The friendly one survived the enemies-only action and the player survived the all-others action.
- Checked plank walls along both axes, corners and branches, filling gaps in fast drags and updating neighbors after erasing a tile. Reloaded a test-map save and verified wall alignment and return coordinates.
- Captured Cheats and wall screens at 2560 × 1440 and 125%. Brush tests supplied map coordinates directly. Real pointer-to-tile selection remained a separate check.

## Editor UI redesign (2026-12-03)

The 2.0 UI placed the 1.0 commands behind editor docks, the asset browser, Inspector and map tools. It registered 37 pages, 142 actions and 47 searchable catalogs. The isolated player opened a save copy and rendered in an off-screen window.

| Area | Observation |
|---|---|
| Rendering | Captured the title, asset grids and lists for items, characters, floors, objects, spells, conditions and sounds, asset/player/NPC/item/tile Inspectors, Hierarchy, tools, Console, game data, scenarios, list and grid pickers, map context menu and write gate at 1600 × 900 and 1680 × 1050. Text and icons were sharp at 100% and 125%. |
| Icons | Segoe MDL2 Assets loaded. Sprites appeared for 2,642 items, 606 characters and 149 floors. |
| Clicks | Window messages changed asset type, selected assets, equipped the placement tool, double-clicked into the bag, opened asset and map menus, dismissed them outside, focused search and dragged all three dock dividers (250→340, 340→400 and 250→318). |
| Map tools | Used the click handler to place a campfire at (55, 76), summon a putit, paint two floors and cycle overlapping targets on the same tile. |
| Inspector | Changed the putit's HP from 14 to 5 and applied poison. The meter and status list updated. |
| Save protection | The 1.0 integration suite passed on 2.0, covering cloning, unsaved money, spawning and placement, save/reload, travel, checkpoint restore and scenario execution. |
| Live player session | The user's game log showed cloning, recruitment, killing and deletion without exceptions. The session used the build preceding the subsequent fixes. |

The harness could not set `Input.mousePosition`. Physical hover, tile selection, map drops, clicks through to game windows and input ownership transitions still needed live checks. Later fixes for double-click detection, game-window clicks, splitter dragging, context menus on right-button release and integer overflow had not been tried in a live session. Korean IME composition, scaling at 150% or higher and the fallback for a missing icon font had not been tested. Material tinting assumed the game UI's doubled color value and had not been compared side by side with the bag.

Reproduce with `pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/screens.txt`. See the [QA guide](qa.md) for syntax and limits.

### Separate repository and game-build detection (2026-12-04)

The build embedded the reference `Elin.dll` MVID and displayed a warning for a different running build. The seven input hooks logged individual failures while allowing startup. Settings & mods diagnostics inspected named references, 47 catalogs, thumbnails, data IDs and resource paths.

| Check | Observation |
|---|---|
| Compatibility | `scripts/ApiCheck.ps1` resolved all 2,398 compiled references and 35 named targets on EA 23.362 Patch 1. An intentionally invalid manifest triggered all four expected reports for a missing method, parameter, type and ambiguous overload. |
| Integration | `scripts/qa/Verify.ps1` passed clone, unsaved progress, save/reload, travel, restore and scenarios. The interface suite passed 37 pages, 47 catalogs, spell learning and workbench crafting. On this save the tutorial interrupted the first craft. The test closed the dialogue and retried. |
| Diagnostics | No issues. Checked seven input hooks, 47 catalogs with 10,833 entries, nine asset types, attribute and damage-element IDs, eight scene profiles, 21/21 sampled sound paths, tile highlighting and post-processing properties. |
| Build warning | A deliberate MVID mismatch built with `Build.ps1 -TestMvid` produced a startup warning, one console warning and a diagnostics mismatch in the isolated player captures. |

The update procedure had yet to encounter a real game update. Hook and API failure behavior was verified using the deliberate faults above.

## Version 1.0 (2026-12-02)

On Windows with EA 23.362 Patch 1 and the installed mod set, the package loader loaded Elin Lab 1.0.0. It registered 38 pages, 133 actions and 43 searchable catalogs. The separate Unity player used a copy of a local save.

| Area | Observation |
|---|---|
| Menus and Korean text | Opened 38 pages and enumerated 43 catalogs. A 1260 × 800 capture showed the Korean tree, item creation form and Run button. The test player selected F9. With Steam `-dev`, F9 conflicted with a debug binding. It was changed to backtick on 2026-12-03. |
| Runtime data | Read 2,642 items, 606 character definitions, 1,206 recipes, 322 spells, 143 visual effects and 635 sounds. Materials, inventory and settlement resources depend on the region and character. |
| Original save | Original writes were blocked. A change of 37 coins before saving carried into the clone. All 224 files in the original and input copy matched by SHA-256 after the test. |
| Spawn, place and save | Spawned three torches, moved one to the floor and found two in the bag and one on the tile, including after save and reload. |
| Crafting | Learned the workbench recipe in the installed crafting interface and ran the actual crafting AI. Logs went from 200 to 198 and workbenches from zero to one. |
| Characters, combat and spells | Summoned and damaged a putit and observed its HP change. Learned Teleport and observed the actual cast count increase. |
| Terrain, travel and restore | Changed floor ID 64 to 1, previewed and applied an area edit, traveled from Mysilia to Port Kapul, and restored the checkpoint with the initial bag count of zero. Fixed the path where a death dialog from the previous world blocked restoration. |
| Rendering | Changed time, lighting, fog and post-processing at the same camera position and saved 1260 × 800 A/B PNGs and settings. A grid sample of 1,802 pixels showed real color differences. |
| Scenarios | Checked expected counts and saved completion status, inputs and observations to JSON. |
| Editor closed | Collected 90 frames in Mysilia. Median frame time was 2.26 ms before loading the mod and 2.21 ms in the final integration run. These were short samples in the same area. |

The suite opened every page and verified resulting state for the representative actions above. Individual quest branches, every recipe and mod-item combination, and all physical keyboard and IME environments were outside the coverage.

## Reproduction and analysis

The local analysis directory is `%LOCALAPPDATA%/ElinDevTools/analysis-0.23.362.1`. The analysis decompiled 159 assemblies from the game's managed and built-in mod directories. `assemblies.csv` records hashes, type and method counts, and MVIDs. `Elin.dll` contained 3,921 types including nested types and 22,360 methods. Manual review focused on paths actually used by the mod. Decompiled C# lacks the original comments, discarded variable names and native engine source.

Run `pwsh scripts/qa/Verify.ps1` for integration or add `-Suite interface` for menus, catalogs, spells and crafting. The historical 1.0 entry point was `DevTools.Source\QA\Verify.ps1` in the game installation. The fixture plugin runs only in the temporary player and reports log and capture paths. Both suites were written around the development character and region.

The DLL used for the 1.0 table had SHA-256 `6F0225BB34B5938CD8CBC6D49C39987CFC349F4904392390E252F912229969C5`. The final shortcut rebuild was `E2A022F2AD2BADE76F41CE907775DB7987328A8D310915FA6959AC0C83CC6DE9`. With Steam `-dev`, logs confirmed 38 pages, 133 actions, 43 catalogs and `BackQuote`. The table's other checks were not rerun on that rebuild. Its backup was `%LOCALAPPDATA%\ElinDevTools\backup\ElinDevTools-1.0.0.dll`.
