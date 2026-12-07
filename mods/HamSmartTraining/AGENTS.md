# Ham Smart Training instructions

These rules apply to `mods/HamSmartTraining/` and add to the repository instructions in the root `AGENTS.md`. The mod adds the **Smart Training** ability, which opens one training window for every kind of trainer. A trainer teaches from any map once the character has made a contract with that trainer in person.

The user asked for Smart Training as a mod and Workshop item of its own. It began inside Ham Smart Crafting and was split out before it was released. Do not fold it into another mod.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, the config entry, the guarded `Hook` helper, the once-per-game ability grant, the Harmony entry points (`Hooks`) and the mod's page in the settings window |
| `src/TrainAbility.cs` | The `ActSmartTrain` ability, element 961202, cloned from Quick Craft (6012), and its icon put together from the game's art (`TrainIcon`) |
| `src/Trainers.cs` | The kinds of trainer, their towns, their skills, the contract flags and the price of a lesson |
| `src/SmartTrain.cs` | The training window: the game's training list, the note above it, the sidebar of trainers and the test steps |
| `src/TrainPact.cs` | The contract choice and its payment step in a trainer's conversation |
| `src/Ui.cs` | Small uGUI builders that borrow the game's font and parchment |
| `src/TrainText.cs` | The mod's name for the translation lookup (`HamText` in `shared/HamCore`); catalogs in `src/i18n/` |
| `src/Automation.cs` | Test entry for the QA harness |

The row of the ability, the pixels of the game's icons, the grant and the care for hot bar slots in save files come from `shared/HamAbility`, which Ham Smart Crafting uses too.

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- The window is the game's own training list (`LayerList` with `ButtonElementTrain` rows) with a sidebar hung on its left, as in Smart Craft. The caption names the selected trainer, and a note under it says what the player has to do. The purse of platinum coins and orens hangs on the left of the sidebar. Do not add IMGUI screens, and keep the look of the game's windows: its parchment, font and buttons, with few extra elements.
- The sidebar always lists every kind of trainer, also the ones the character never met, with the town where the kind lives. The user said showing unmet trainers is fine. The unit of the sidebar is the kind of trainer (seven skill groups and four guilds), not a single character: town trainers are created again when a town is rebuilt.
- A kind teaches only after a contract: the character talks to a trainer of that kind once and pays 20 platinum coins or 10,000 orens. The user asked for this as a balancing element, paid through conversation. Until then the skills are listed faded, and a click on one only refuses.
- Without a contract the note names the town to go to. On a map that has the trainer, the window gets a button that walks the character to the trainer (`AI_Goto`). It never moves the trainer, unlike the game's guide.
- **Require a contract with the trainer** on the mod's page of the settings window switches the rule off (`RequireTrainerContract`). The user asked for the switch. Guild trainers stay closed to non-members either way, as in the game.
- Lessons cost platinum coins exactly as at the trainer. Nothing else is cheaper or stronger than the game.
- The ability follows Quick Craft: no cost, local maps only. Its icon is put together at startup from the game's art: the blank ability stone `icon_ability_111` in green with the book of the Learning attribute `ele_LER_m` on it. The user asked for a proper icon made from Elin's own icons. Sidebar rows show a thing of the game per kind, drawn by the game as in the Smart Craft sidebar.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start. Wrap callbacks from the game in `Plugin.Guard`. Both forward to `shared/HamCore`, as `Plugin.Warn` and `Plugin.Note` do.
- The mod's switch stands in the settings window the Ham mods share, on the one page of **Smart Training** (`Hooks.RegisterOptions`, with `shared/HamOptions`). `Hooks.AfterCreateMenu` only calls `HamOptions.Door`, which adds the entry of that window to Ham in the game's Esc menu. A new setting the player should reach goes on that page, as the root `AGENTS.md` says; `ham-options.txt` checks the page with every Ham mod loaded.
- The element id 961202 and the alias `ActSmartTrain` are stored in saves. Never change them.
- A save must stay usable without the mod. The game drops an element id it does not know, but an ability on the hot bar is a thing that stores the alias (`c_idAbility`), and the game turns an unknown alias into self-harm (`TraitAbility.CreateAct`, `ACT.Create`). So `HamAbilitySlots` (`shared/HamAbility`) swaps the alias for Quick Craft's while the game writes a save (events `elin.game.pre_save` and `elin.game.post_save`) and keeps the own alias in `Card.mapStr` under key 961203 (`TrainAbility.OwnAliasKey`), which is stored in saves and must never change. It puts the alias back after the save, once for every loaded game, and in the next frame when a save failed. A new ability of this mod has to be passed to `HamAbilitySlots.Use` in `Plugin.Awake`.
- A contract is the dialog flag `ham_train_<kind id>` in `Player.dialogFlags`. The kind ids in `Trainers.All` are stored in saves. Never change them.
- `Trainers.Cost` mirrors `CalcPlat.Learn` and `CalcPlat.Train`, which read the guild from the current map and cannot be asked from another map. `Trainers.Skills` mirrors the filter of the game's training list in `DramaCustomSequence.Build` (step `_train`). Compare both after a game update.
- `Trainers.All` names the towns whose prebuilt maps have each kind of trainer. The `train-maps` test step reads the map files again and fails when a town changed; `smart-training.txt` runs it.
- `TrainPact.Extend` finds the game's training choice by its step `_train` and adds its own step `_hamTrainPact`. Every branch of that step jumps back to the first step of the conversation, because a temporary talk without a jump runs on into the next event.
- The folder, package id and assembly are `HamSmartTraining`, the BepInPlugin GUID is `ham.elin.smarttraining` and the data folder is `HamSmartTraining`. These names are fixed, because the Workshop item exists (3852205931, created by hand on 2026-12-07): Elin finds the item by the package id, and the GUID names the players' config file. The title can change at any time.
- Sibling and prefab names read from the game's windows are not covered by `touchpoints.json`: `Content View`, `UI/Element/Button/ButtonElementTrain` and `UI/Util/UICurrency` for the training window, and the sprites `icon_ability_111` and `ele_LER_m` of the ability icon. Check them with the `dump` and `sheet` steps after a game update.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `정말로 ~할 거야?`), and take terms from the game's own tables: 트레이너 / Trainer, 플래티넘 코인 / platinum coin, 오렌 / oren. The Korean names of the trainer kinds all end in 트레이너, and sentences such as `{0}에 가서 {1}를 찾자.` rely on that for their particles. Sidebar labels and buttons are narrow, so keep them short in every language.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run the scenario, which calls `HamSmartTraining.Automation.Run`:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartTraining
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-training.txt -ExtraMod HamSmartTraining -Keep
```

`scripts/docs/qa.md` lists the steps. The steps `slots-put`, `slots-check` and `slots` (`HamAbilitySlots.Automate`) put the ability on the hot bar, check what a save would hold and put back, and list the slots. After changing the window, open the screenshots and check the sidebar, the note and the list. Check in a live game what the harness cannot do: clicks on trainer rows and skill rows, the tooltip of a skill row, the walk to a trainer, the contract conversation played with the mouse and the number keys, and using the ability from the hot bar.

`steamworks/shots.txt` is the scenario that took the captures of the Workshop pictures; run it at 2560x1440 as `scripts/docs/workshop-listing.md` says.
