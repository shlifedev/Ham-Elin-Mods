# Ham Smart Crafting instructions

These rules apply to `mods/HamSmartAbilities/` and add to the repository instructions in the root `AGENTS.md`. The mod adds the **Smart Craft** ability, which opens one crafting window for every station on the current map, and adds stamina warnings to every crafting window.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, the guarded `Hook` helper and the once-per-game ability grant |
| `src/SmartAbility.cs` | The `ActSmartCraft` ability and its element row, cloned from Quick Craft (6012) as element 961201 |
| `src/Stations.cs` | Scan of the map: hand crafting, installed and carried stations, reachability, stations known only from recipes |
| `src/SmartCraft.cs` | The recipe window: one list over all stations, order toggle, station per recipe |
| `src/SmartCraftParts.cs` | Product panel additions, ingredient jump, processing windows, Harmony entry points and test steps |
| `src/TreePanel.cs` | The sidebar tree of stations and categories |
| `src/Stamina.cs` | Forecast of stamina and HP over a batch |
| `src/Ui.cs` | Small uGUI builders that borrow the game's font and sprites |
| `src/SmartText.cs` | The mod's name for the translation lookup (`HamText` in `shared/HamCore`); catalogs in `src/i18n/` |
| `src/Automation.cs` | Test entry for the QA harness |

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
- The mod's switches stand in the game's Esc menu under Ham > Smart Crafting (`Hooks.AfterCreateMenu`, with `shared/HamMenu`). A new setting the player should reach goes there, as the root `AGENTS.md` says.
- The stamina forecast mirrors `StatsStamina.Mod` and `AI_UseCrafter`. Compare both after a game update.
- The element id 961201 and the alias `ActSmartCraft` are stored in saves. Never change them.
- The display title is Ham Smart Crafting. The folder, package id and assembly are `HamSmartAbilities` and the BepInPlugin GUID is `ham.elin.smartabilities`, because the user plans more abilities and may retitle the mod Ham Smart Abilities. The title (`name` in `mod.json`, `<title>` in `package.xml`, the BepInPlugin name and the preview image) can change at any time. The package id and the GUID are fixed once the Workshop item exists: Elin finds the item by the package id, and the GUID names the players' config file.
- Sibling and prefab names read from the crafting window, such as `icon (1)` and `HamInfo`, are not covered by `touchpoints.json`. Check them with the `dump` step after a game update.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `정말로 ~할 거야?`), and take terms from the game's own tables: 제작설비 / Crafter, 가공설비 / Processor, 소재 / ingredient, 스태미나 / Stamina. Sidebar labels and buttons are narrow, so keep them short in every language.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run a scenario that calls `HamSmartAbilities.Automation.Run`:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartAbilities
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-crafting.txt -ExtraMod HamSmartAbilities -Keep
```

`scripts/docs/qa.md` lists the steps. After changing the window, open the screenshots and check the sidebar, the list and the product panel. Check in a live game what the harness cannot do: physical clicks on sidebar rows, ingredient slots and the hammer badge, the mouse wheel over the sidebar, Korean text entry in the search box, and using the ability from the hot bar.
