# Ham Smart Crafting instructions

These rules apply to `mods/HamSmartCrafting/` and add to the repository instructions in the root `AGENTS.md`. The mod adds the **Smart Craft** ability, which opens one crafting window for every station on the current map, and it adds stamina warnings to every crafting window.

Smart Training began here and is a mod of its own now, `mods/HamSmartTraining/`: the user asked for a separate mod and Workshop item. A feature the user names as a mod, "Ham X", gets its own folder, not a second ability here.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, the guarded `Hook` helper and the once-per-game ability grant |
| `src/SmartAbility.cs` | The `ActSmartCraft` ability and its element row, cloned from Quick Craft (6012) as element 961201, and its red icon |
| `src/Stations.cs` | Scan of the map: hand crafting, installed and carried stations, reachability, stations known only from recipes |
| `src/SmartCraft.cs` | The recipe window: one list over all stations, order toggle, station per recipe |
| `src/SmartCraftParts.cs` | Product panel additions, ingredient jump, processing windows, Harmony entry points and test steps |
| `src/TreePanel.cs` | The sidebar tree of stations and categories |
| `src/Stamina.cs` | Forecast of stamina and HP over a batch |
| `src/Ui.cs` | Small uGUI builders that borrow the game's font and sprites |
| `src/SmartText.cs` | The mod's name for the translation lookup (`HamText` in `shared/HamCore`); catalogs in `src/i18n/` |
| `src/Automation.cs` | Test entry for the QA harness |
| `src/Guide.cs` | The player guide: the book of `package/Guide` and the **Ham Guide** entry in the Esc menu. The words of the guide window are in `shared/HamMarkdown/HamGuideWords.cs` |
| `shared/HamMarkdown/` | The guide window, shared with the other Ham mods that have a guide |

The row of the ability, the pixels of the game's icons, the grant and the care for hot bar slots in save files come from `shared/HamAbility`, which Ham Smart Training uses too.

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- The window is the game's own `LayerCraft` with additions, built with uGUI. Do not add IMGUI screens, and keep the look of the game's windows: its parchment, font and buttons, with few extra elements.
- The sidebar lists favorites, then stations, then categories. Its groups do not fold: the user asked for the fold arrows to be removed. A station that cannot be used stays listed in red with its reason: not on the map, or no walking path.
- Every station and category row has a picture drawn by the game (`RenderRow.SetImage` with `matUIObj`): the station itself, or the lowest-level product of the category. The user asked for icons to tell the rows apart.
- Every station and category row has a star. Starred rows repeat under Favorites at the top. The stars are stored in the `Favorites` config entry as sidebar keys (`st:<id>`, `pr:<id>`, `cat:<id>`) and apply to every save.
- A station is used from a distance only when the character could walk to it. Ingredients come from wherever the game's crafting window takes them.
- Processing stations such as sawmills and looms have no recipe rows. Clicking one opens the game's processing window (`LayerDragGrid`) with the sidebar beside it.
- "Craftable first" keeps uncraftable recipes visible, grouped at the bottom.
- The ability follows Quick Craft: no cost, local maps only. Its icon is the Quick Craft icon with the stone recolored red at startup (`SmartAbility.RedIcon`), because the user could not tell the two abilities apart. The hammer head and the hand keep their colors.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start. Wrap callbacks from the game in `Plugin.Guard`. Both forward to `shared/HamCore`, as `Plugin.Warn` and `Plugin.Note` do.
- The mod's switches stand in the settings window the Ham mods share, on the one page of **Smart Crafting** (`Hooks.RegisterOptions`, with `shared/HamOptions`). `Hooks.AfterCreateMenu` only calls `HamOptions.Door`, which adds the entry of that window to Ham in the game's Esc menu, and `Guide.Door` for the guide (see Guide). A new setting the player should reach goes on that page, as the root `AGENTS.md` says; `ham-options.txt` checks the page with every Ham mod loaded.
- The stamina forecast mirrors `StatsStamina.Mod` and `AI_UseCrafter`. Compare both after a game update. The check before the first round of a processing window (`SmartCraft.AllowStart`) works out the cost as `AI_UseCrafter` does, from what lies in the slots (`TraitCrafter.GetSource`).
- A check that throws lets the game go on (`Hooks.BeforeCraft`, `AfterRepeatAI`, `BeforeStartCraft`): the mod must never be what stops a station from working. In `SmartCraft.BeforeCraft` the station check therefore comes first and reads only the mod's own state, so a forecast that fails cannot let a craft through at a station that is not ready.
- The window crafts at `LayerCraft.factory`, and by hand without one. `SmartCraft.picked` is the station that was set with the picked recipe, and `BeforeCraft` checks that one, never a station worked out again from the sidebar. When the `LayerCraft.OnClickCraft` patch failed, `SmartCraft.Scan` leaves out every station that is not ready, because nothing would refuse a craft there.
- An installed station is listed by `Stations.UsableInstalled`: the incubator only at home, as `TraitCrafter.TrySetAct` has it for a click on the station, and no station of someone else on a player-made map. `TraitCrafter.CanUse` is the rule for a station in the backpack and is asked only for carried stations; it hides the stations that only work installed. Fuel is read from `c_charges` and `FuelCost`, never through `Trait.IsFuelEnough`, which refuels a station set to refuel itself.
- The element id 961201 and the alias `ActSmartCraft` are stored in saves. Never change them. Ham Smart Training has 961202 and `ActSmartTrain`, so a new ability here takes another id.
- A save must stay usable without the mod. The game drops an element id it does not know, but an ability on the hot bar is a thing that stores the alias (`c_idAbility`), and the game turns an unknown alias into self-harm (`TraitAbility.CreateAct`, `ACT.Create`). So `HamAbilitySlots` (`shared/HamAbility`) swaps the alias for Quick Craft's while the game writes a save (events `elin.game.pre_save` and `elin.game.post_save`) and keeps the own alias in `Card.mapStr` under key 961200 (`SmartAbility.OwnAliasKey`), which is stored in saves and must never change. Ham Smart Training keeps its alias under 961203. It puts the alias back after the save, once for every loaded game, and in the next frame when a save failed. Saves written by 1.0.2 or older still hold the raw alias until they are saved again. `HamAbility.Define(SmartAbility.Def)` in `Plugin.Awake` sets all of this up and `HamAbility.Tick` in `Update` runs it; the shared unit looks after one ability per mod, so a second ability here needs it extended first.
- The display title is Ham Smart Crafting, and the folder and the namespace follow it: `HamSmartCrafting`. The user asked for the folder to be named after the title on 2026-12-07; it was `HamSmartAbilities` before, which `formerNames` in `mod.json` records so the release tags made under that name still count. The package id, the package folder, the assembly and the data folder under the game's user data stay `HamSmartAbilities`, and the BepInPlugin GUID stays `ham.elin.smartabilities`: names from before the release, which players have on disk. The title (`name` in `mod.json`, `<title>` in `package.xml`, the BepInPlugin name and the preview image) can change at any time. The package id and the GUID are fixed, because the Workshop item exists: Elin finds the item by the package id, and the GUID names the players' config file.
- Sibling and prefab names read from the game's windows are not covered by `touchpoints.json`: `icon (1)` and `HamInfo` in the crafting window. Check them with the `dump` step after a game update.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `정말로 ~할 거야?`), and take terms from the game's own tables: 제작설비 / Crafter, 가공설비 / Processor, 소재 / ingredient, 스태미나 / Stamina. Sidebar labels and buttons are narrow, so keep them short in every language.

## Guide

`package/Guide/` holds the player guide. The mod carries the guide window (`shared/HamMarkdown`), and `src/Guide.cs` adds the **Ham Guide** entry under Ham in the Esc menu after the settings entry, unless another Ham mod with a guide added it first (root `AGENTS.md`); `Hooks.AfterCreateMenu` calls `Guide.Door` after `HamOptions.Door`. The guide's book id is the package id, `HamSmartAbilities`. It ships with the mod through `packageFolders` in `mod.json`, so a change to a page or a clip publishes a new version. The guide is in the five listing languages (the rule of the root `AGENTS.md`): `<page>.md` is the English page, which every other language falls back to, and `<page>-KR.md` (the plain `~다.` style the root `AGENTS.md` sets), `<page>-JP.md`, `<page>-CN.md` and `<page>-ZHTW.md` the same page in Korean, Japanese, Simplified and Traditional Chinese, with `topics.txt` and `topics-<code>.txt` as their sidebars. Names follow the game's localization and `src/i18n/` (Smart Craft is 똑똑한 제작, スマート製作, 智能制造, 智慧製造; Quick Craft is 간이 제작, 簡易製作, 简易制造, 簡易製造).

The user asked for a very short guide, because the mod is intuitive: two pages, `start` (Smart Craft: how to open it and what the window does) and `stamina` (the stamina warnings), each with one clip and a few lines. Leave out what a player sees for themselves or finds in the settings window, such as sidebar states, tables of settings, colors, a FAQ and edge cases. `Guide/clips/` holds the clips, recorded in the isolated player with the game in English and referenced as `clips/<name>.webm` from every language. `scripts/qa/scenarios/smart-crafting-clips.txt` records them and `scripts/qa/Clip.ps1` encodes them (`scripts/docs/qa.md`, Record a clip): `smart-craft.webm` is the whole window scaled to 960 wide, `stamina.webm` the lower part of the product panel at its own size. Record them again when what they show changes. When player-visible behavior changes, change the guide pages in all five languages together with `package/USAGE.md`. Check the pages with `scripts/qa/scenarios/smart-crafting-guide.txt` (the `guide|book|HamSmartAbilities|<page>` step of this mod's test entry), and the entry and the window with `scripts/qa/scenarios/ham-guide-entry.txt`.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run the scenario, which calls `HamSmartCrafting.Automation.Run`:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartCrafting
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-crafting.txt -ExtraMod HamSmartCrafting -Keep
```

`scripts/docs/qa.md` lists the steps. The steps `slots-put`, `slots-check` and `slots` (`HamAbilitySlots.Automate`) put the ability on the hot bar, check what a save would hold and put back, and list the slots; `expect-idle` fails while the character is crafting, for a craft or a processing round that must have been refused. After changing the window, open the screenshots and check the sidebar, the list and the product panel. Check in a live game what the harness cannot do: physical clicks on sidebar rows, ingredient slots and the hammer badge, the mouse wheel over the sidebar, Korean text entry in the search box, and using the ability from the hot bar.
