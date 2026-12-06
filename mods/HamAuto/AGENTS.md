# Ham Auto Explore & Work instructions

These rules apply to `mods/HamAuto/` and add to the repository instructions in the root `AGENTS.md`. The mod is the user's one place for automation: exploring, repeating actions, area work and farming help. It replaces a set of separate Workshop mods (AutoExplore, AutoAct, Auto Continue Mining, AutoSow and farming helpers) that each picked the next job on their own and collided.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, the guarded `Hook` helper and the per-frame update |
| `src/Auto.cs` | The scheduler: the `Job` base class, the one running job, start, stop and the checks all jobs share |
| `src/Safety.cs` | How the player stops a job, hostile detection and the overweight rule |
| `src/Work.cs` | `WorkJob`: works through targets one after another, for a repeat and for an area |
| `src/Repeat.cs` | Watches the act the player starts and turns it into a `WorkJob` when the repeat is armed. `Preview` lists what a repeat would take from the act under the pointer |
| `src/Targets.cs` | What "the same kind of target" means, and the flood search for the next target |
| `src/Area.cs` | Marking an area with the pointer, the preview, and the target rules for each held tool or item |
| `src/Explore.cs` | `ExploreJob`: the flood search for the next thing of interest, and each step of exploring |
| `src/Farming.cs` | Growth text, examining a crop and fruit regrowth |
| `src/Keys.cs` | Hotkeys, read and chosen through `shared/HamMenu/HamKeys.cs` |
| `src/Settings.cs` | The settings menu, a submenu of the game's Esc menu |
| `shared/HamMenu/` | The `Ham` submenu of the Esc menu, shared with Elin Kit |
| `shared/HamCore/` | Translation lookup, guarded patches, the log and the READY line, shared with every mod. `Plugin.Hook`, `Plugin.Hooked`, `Plugin.Guard`, `Plugin.Warn` and `Plugin.Note` forward to it |
| `src/Indicator.cs` | The cue beside the pointer and the line on the game's progress gauge |
| `src/AutoText.cs` | The mod's name for the translation lookup (`HamText`); catalogs in `src/i18n/` |
| `src/Automation.cs` | Test entry for the QA harness |

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- One scheduler. `Auto` runs at most one job, and only that job gives the character its next act. A new feature is a kind of job, or a target rule for an existing job, and never its own loop that calls `SetAI`. Starting a job ends the one before it.
- The work is the game's own act (`TaskMine`, `TaskHarvest`, `TaskPlow`, `TaskDig`, `TaskBuild`, `AI_Goto`, `GoalAutoCombat`, `AI_OpenLock`, `AI_Meditate`, `AI_Eat`). The mod chooses the target and the game does the walking, the skill checks and the loot.
- The player always sees the state, in the places and the lettering the game uses for its own hints. While the player aims, a cue stands under the game's act hint beside the pointer, and the tiles a repeat or an area would take are marked. While a job runs and just after it stops, one line stands on the game's progress gauge under the character, and the reason also goes to the message log. A feature that acts without a visible cue is not finished.
- No panel of our own on the map. The user rejected a status line at the top of the screen as too far from where the eyes are, and then a dark box above the character as out of place. Before adding a cue, look at how the game shows the same kind of information and put ours there.
- The player sees what a repeat will take before the click (`Preview`). The user read missing targets as poor recognition, and a count with marked tiles answers that before the job runs.
- A repeat reaches 30 tiles from the first target and takes targets on tiles the character has not seen (`Repeat` / `Range`, `UnseenTargets`). The user asked for both.
- A target that failed is tried once more before a job ends. One failure can be a creature in the way.
- Every job can be stopped at once with a map click, a movement key or Esc.
- Things the player made are protected: walls and floors the player built (`Cell.isModified`) and plants the player sowed (`Map.TryGetPlant`) that are not ripe. An area shows them as protected and skips them. A repeat that starts on a natural target skips them. The user lost buildings to another mod's range selection.
- A job never continues with a target that would be a crime.
- A repeat follows the family of a plant, not its species: any tree after a tree (`Targets.Family`, from the game's `GrowSystem` classes). The user tried a repeat on mixed trees, saw it end after one tree, and read that as broken. `Repeat` / `SimilarTargets` off gives the strict rule.
- Repeat and area work fight a hostile that is after the party and then return to the work (`Safety` / `FightBack`). The user's first hand test stopped on every wild putty near the base, which made the repeat look as if it did nothing. Stopping is left for damage without an enemy in sight, for an enemy the character cannot hurt and for low health.
- An area starts only on the second click. The user disliked automatic plowing shapes that grew from a misclick.
- Exploring picks up what the game's own pickup filter allows, and never an item the player dropped (`Card.ignoreAutoPick`). Risky steps are off by default: gathering, vein mining and going down the stairs.
- One settings menu, in the game's Esc menu under Ham > Auto Explore & Work, and nowhere else. Every option the player needs is there, with the config file behind it. The mod has no key for the menu: the user had the F9 key removed, so do not add one. `Ham` is the submenu every Ham mod shares, and Elin Kit stands in it too. A mod finds it by its label and makes it when it is missing (`shared/HamMenu`, compiled into each mod), because the mods share no DLL.
- Every hotkey that starts something can be a combination: a key alone or with Shift, Ctrl and Alt, each with its own entry under Keys (`KeyboardShortcut`). The user asked for combinations such as Shift+L to be assignable, so the mode key and the pickup key are entries of their own and no longer fixed variants of the explore key. A hotkey answers only while exactly its modifiers are held. The keys that are held, for repeating and for marking an area, and the extra stop key stay single keys.
- The key dialog has a button to cancel and one to clear the key, and an entry that opens it closes the whole Esc menu first. The user asked for both: the game's own key dialog has no button, and a button of a nested menu closes only two levels.
- Other mods' source is reference only. Write our own code. Using the same algorithm is fine, such as the early-exit flood search that AutoExplore also uses.
- Multiplayer is out of scope. The user does not play it.

## Status

Every phase of the first plan is in 0.1: repeat, explore, area work with protection, farming help and the settings menu. Not built, and worth asking the user about before building:

- Repeating acts other than mining and harvesting from the hold key. Plowing, digging, sowing and placing go through an area instead.
- An item ignore list that the player edits in game. `Explore` / `Ignore` in the config file takes ids.
- The seed bonus cheat of another mod. The user does not use it.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start. A feature that needs a hook checks `Plugin.Hooked` and stays off without it. The four hooks are listed in `touchpoints.json`: `AM_Adv.SetPressedAction` (a click that marks an area must not move the character), `ObjInfo.InspectName` (growth text), `TraitFertilizer.OnSimulateHour` (fruit regrowth) and `UIContextMenuManager.Create` (the settings in the Esc menu, which the game creates under the name `ContextSystem`).
- Patching a method runs the static initializer of its type. `ObjInfo` creates a `VirtualDate` there, which fails before a world is loaded and then breaks the game's own pointer handling for the whole session. Hooks on such types go in `Plugin.HookLate`, which runs on the first frame of a started game. Check the static fields of a type before you add a hook on it to `Awake`.
- `Repeat` has no patch: it polls `EClass.pc.ai` every frame.
- A task made for a check needs its `owner` set when the game's check reads it: `TaskBuild.GetHitResult` does for a held item.
- The jobs rely on these game rules. Compare them after a game update: `AIAct.status` is `Success` or `Fail` after an act ends; `TaskPoint.Run` walks to the target and retargets to the pointer when `AM_Adv.actCount` is above zero while the right button is down; `Chara.SetAIImmediate` starts an act the way a click does; `Player.EndTurn` leaves the character in `GoalEndTurn` for a turn; `Cell.isSeen` is set by the character's field of view, and every tile of a zone without fog (`Zone.UseFog`) starts seen; `TraitNewZone` takes the stairs when an `AI_Goto` ends on them; the tile guides (`ScreenGuide.passGuideFloor`, `passGuideBlock`) are cleared every frame and take the `HitResult` value as their tile number.
- The cues rely on the game's interface. Run the `ui-dump` step of the test entry after a game update and compare: the act hints at the pointer are children of `HUD.transRight`, placed with `rightTextPos` and scaled by zoom and `Core.uiScale` in `AM_Adv.OnUpdateCursor`; the progress gauge is `UI.autoTurn`, which is switched off between acts, with its hint text in `gauge.textNow`; `AM_Adv.planLeft` and `planRight` hold the mining or harvesting task itself as the act of their one entry. The interface font has no middle dot, so `Indicator` and the log line replace it.
- Area work with a held item fills in `ActionMode.Build` the way `HotItemHeld.TrySetAct` does before each `TaskBuild`.
- The mod stores nothing in saves. Fruit regrowth changes the stage of a plant with the game's own `GrowSystem.SetStage`.
- The folder, package id and assembly are `HamAuto`, and the BepInPlugin GUID is `ham.elin.auto`. The display title is Ham Auto Explore & Work, which the user chose because it says what the mod does; the entry in the Esc menu is the title without Ham. Only the title changed from the working title Ham Auto: the folder, the package id, the assembly and the GUID stay, so the players' config file `ham.elin.auto.cfg` keeps its name. The package id and the GUID are fixed once the Workshop item exists.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `~했다`). The status line is narrow, so keep it short in every language. Take the names of acts and targets from the game (`AIAct.Name`, `Cell.GetBlockName`), not from our catalogs. Add strings with `scripts/AddTranslations.ps1 -Mod HamAuto -File <entries.json>`.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run the scenarios with only the mods of this repository, so the Workshop automation mods do not take part:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamAuto
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto.txt -ExtraMod HamAuto -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-area.txt -ExtraMod HamAuto -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-explore.txt -ExtraMod HamAuto -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-keys.txt -ExtraMod HamAuto -OnlyRepoMods -Keep
```

The scenarios run on a copy of the newest save, whatever state its character is in. Start each with the `fit` and `scripted` steps, and build every site with the test entry. The window of the isolated player takes real input, so without `scripted` a key or click of the person at the machine stops a job mid-run. An explore scenario also starts with `tidy`, or the job picks up everything the save has lying around and stops overweight. `scripts/docs/qa.md` lists the steps.

To try a build by hand without touching the installed game, run `pwsh scripts/qa/Play.ps1`, which loads every built mod of the repository. Check in a live window what the harness cannot do: every key, the hold key together with a real click, marking an area with the pointer, stopping with a click, a movement key and Esc, the settings menu and its key dialog, a real dungeon with fog, locked containers, traps, shrines and stairs, targets on tiles the character has not seen (an open map marks every drawn tile as seen, so no scenario covers `UnseenTargets`), and the cue at the pointer beside the game's own act hints, which the harness shows only at a tile it points at with the `aim` step.
