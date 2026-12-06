# Ham Smart Crafting instructions

These rules apply to `mods/HamSmartAbilities/` and add to the repository instructions in the root `AGENTS.md`. The mod adds two abilities. **Smart Craft** opens one crafting window for every station on the current map, and the mod adds stamina warnings to every crafting window. **Smart Training** opens one training window for every kind of trainer, who teaches from any map once the character has made a contract with that trainer in person.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, the guarded `Hook` helper and the once-per-game ability grant |
| `src/SmartAbility.cs` | The `ActSmartCraft` ability and its element row, cloned from Quick Craft (6012) as element 961201, and `AbilitySlots`, which keeps the abilities' hot bar slots out of save files |
| `src/Stations.cs` | Scan of the map: hand crafting, installed and carried stations, reachability, stations known only from recipes |
| `src/SmartCraft.cs` | The recipe window: one list over all stations, order toggle, station per recipe |
| `src/SmartCraftParts.cs` | Product panel additions, ingredient jump, processing windows, Harmony entry points and test steps |
| `src/TreePanel.cs` | The sidebar tree of stations and categories |
| `src/Stamina.cs` | Forecast of stamina and HP over a batch |
| `src/TrainAbility.cs` | The `ActSmartTrain` ability, element 961202, and its icon put together from the game's art (`TrainIcon`) |
| `src/Trainers.cs` | The kinds of trainer, their towns, their skills, the contract flags and the price of a lesson |
| `src/SmartTrain.cs` | The training window: the game's training list, the note above it, the sidebar of trainers and the test steps |
| `src/TrainPact.cs` | The contract choice and its payment step in a trainer's conversation |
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

### Smart Training

- The window is the game's own training list (`LayerList` with `ButtonElementTrain` rows) with a sidebar hung on its left, as in Smart Craft. The caption names the selected trainer, and a note under it says what the player has to do. The purse of platinum coins and orens hangs on the left of the sidebar.
- The sidebar always lists every kind of trainer, also the ones the character never met, with the town where the kind lives. The user said showing unmet trainers is fine. The unit of the sidebar is the kind of trainer (seven skill groups and four guilds), not a single character: town trainers are created again when a town is rebuilt.
- A kind teaches only after a contract: the character talks to a trainer of that kind once and pays 20 platinum coins or 10,000 orens. The user asked for this as a balancing element, paid through conversation. Until then the skills are listed faded, and a click on one only refuses.
- Without a contract the note names the town to go to. On a map that has the trainer, the window gets a button that walks the character to the trainer (`AI_Goto`). It never moves the trainer, unlike the game's guide.
- **Require a contract with the trainer** on the **Smart Training** page of the settings window switches the rule off (`RequireTrainerContract`). The user asked for the switch. Guild trainers stay closed to non-members either way, as in the game.
- Lessons cost platinum coins exactly as at the trainer. Nothing else is cheaper or stronger than the game.
- The ability icon is put together at startup from the game's art: the blank ability stone `icon_ability_111` in green with the book of the Learning attribute `ele_LER_m` on it. The user asked for a proper icon made from Elin's own icons. Sidebar rows show a thing of the game per kind, drawn by the game as in the Smart Craft sidebar.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start. Wrap callbacks from the game in `Plugin.Guard`. Both forward to `shared/HamCore`, as `Plugin.Warn` and `Plugin.Note` do.
- The mod's switches stand in the settings window the Ham mods share, under **Smart Crafting** with one page per ability (`Hooks.RegisterOptions`, with `shared/HamOptions`). `Hooks.AfterCreateMenu` only calls `HamOptions.Door`, which adds the entry of that window to Ham in the game's Esc menu. A new setting the player should reach goes on a page there, as the root `AGENTS.md` says; `ham-options.txt` checks the pages with every Ham mod loaded.
- The stamina forecast mirrors `StatsStamina.Mod` and `AI_UseCrafter`. Compare both after a game update. The check before the first round of a processing window (`SmartCraft.AllowStart`) works out the cost as `AI_UseCrafter` does, from what lies in the slots (`TraitCrafter.GetSource`).
- A check that throws lets the game go on (`Hooks.BeforeCraft`, `AfterRepeatAI`, `BeforeStartCraft`): the mod must never be what stops a station from working. In `SmartCraft.BeforeCraft` the station check therefore comes first and reads only the mod's own state, so a forecast that fails cannot let a craft through at a station that is not ready.
- The window crafts at `LayerCraft.factory`, and by hand without one. `SmartCraft.picked` is the station that was set with the picked recipe, and `BeforeCraft` checks that one, never a station worked out again from the sidebar. When the `LayerCraft.OnClickCraft` patch failed, `SmartCraft.Scan` leaves out every station that is not ready, because nothing would refuse a craft there.
- An installed station is listed by `Stations.UsableInstalled`: the incubator only at home, as `TraitCrafter.TrySetAct` has it for a click on the station, and no station of someone else on a player-made map. `TraitCrafter.CanUse` is the rule for a station in the backpack and is asked only for carried stations; it hides the stations that only work installed. Fuel is read from `c_charges` and `FuelCost`, never through `Trait.IsFuelEnough`, which refuels a station set to refuel itself.
- The element id 961201 and the alias `ActSmartCraft` are stored in saves. Never change them. The same holds for Smart Training: 961202 and `ActSmartTrain`.
- A save must stay usable without the mod. The game drops an element id it does not know, but an ability on the hot bar is a thing that stores the alias (`c_idAbility`), and the game turns an unknown alias into self-harm (`TraitAbility.CreateAct`, `ACT.Create`). So `AbilitySlots` swaps the alias for Quick Craft's while the game writes a save (events `elin.game.pre_save` and `elin.game.post_save`) and keeps the own alias in `Card.mapStr` under key 961200, which is stored in saves and must never change. It puts the alias back after the save, once for every loaded game, and in the next frame when a save failed. Saves written by 1.0.2 or older still hold the raw alias until they are saved again. A new ability of this mod has to be added to `AbilitySlots.Ours`.
- A contract is the dialog flag `ham_train_<kind id>` in `Player.dialogFlags`. The kind ids in `Trainers.All` are stored in saves. Never change them.
- `Trainers.Cost` mirrors `CalcPlat.Learn` and `CalcPlat.Train`, which read the guild from the current map and cannot be asked from another map. `Trainers.Skills` mirrors the filter of the game's training list in `DramaCustomSequence.Build` (step `_train`). Compare both after a game update.
- `Trainers.All` names the towns whose prebuilt maps have each kind of trainer. The `train-maps` test step reads the map files again and fails when a town changed; `smart-training.txt` runs it.
- `TrainPact.Extend` finds the game's training choice by its step `_train` and adds its own step `_hamTrainPact`. Every branch of that step jumps back to the first step of the conversation, because a temporary talk without a jump runs on into the next event.
- The display title is Ham Smart Crafting. The folder, package id and assembly are `HamSmartAbilities` and the BepInPlugin GUID is `ham.elin.smartabilities`, because the user plans more abilities and may retitle the mod Ham Smart Abilities. The title (`name` in `mod.json`, `<title>` in `package.xml`, the BepInPlugin name and the preview image) can change at any time. The package id and the GUID are fixed once the Workshop item exists: Elin finds the item by the package id, and the GUID names the players' config file.
- Sibling and prefab names read from the game's windows are not covered by `touchpoints.json`: `icon (1)` and `HamInfo` in the crafting window, `Content View`, `UI/Element/Button/ButtonElementTrain` and `UI/Util/UICurrency` for the training window, and the sprites `icon_ability_111` and `ele_LER_m` of the ability icon. Check them with the `dump` and `sheet` steps after a game update.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `정말로 ~할 거야?`), and take terms from the game's own tables: 제작설비 / Crafter, 가공설비 / Processor, 소재 / ingredient, 스태미나 / Stamina, 트레이너 / Trainer, 플래티넘 코인 / platinum coin, 오렌 / oren. The Korean names of the trainer kinds all end in 트레이너, and sentences such as `{0}에 가서 {1}를 찾자.` rely on that for their particles. Sidebar labels and buttons are narrow, so keep them short in every language.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run a scenario that calls `HamSmartAbilities.Automation.Run`:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartAbilities
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-crafting.txt -ExtraMod HamSmartAbilities -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-training.txt -ExtraMod HamSmartAbilities -Keep
```

`scripts/docs/qa.md` lists the steps. The steps `slots-put`, `slots-check` and `slots` (`AbilitySlots.Automate`) put both abilities on the hot bar, check what a save would hold and put back, and list the slots; `expect-idle` fails while the character is crafting, for a craft or a processing round that must have been refused. After changing the window, open the screenshots and check the sidebar, the list and the product panel. Check in a live game what the harness cannot do: physical clicks on sidebar rows, ingredient slots and the hammer badge, the mouse wheel over the sidebar, Korean text entry in the search box, and using the ability from the hot bar. For Smart Training: clicks on trainer rows and skill rows, the tooltip of a skill row, the walk to a trainer, and the contract conversation played with the mouse and the number keys.
