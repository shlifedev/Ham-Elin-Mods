# Ham Auto Explore & Work instructions

These rules apply to `mods/HamAutoExploreWork/` and add to the repository instructions in the root `AGENTS.md`. The mod is the user's one place for automation: exploring, repeating actions, area work and farming help. It replaces a set of separate Workshop mods (AutoExplore, AutoAct, Auto Continue Mining, AutoSow and farming helpers) that each picked the next job on their own and collided.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries, the guarded `Hook` helper and the per-frame update |
| `src/Auto.cs` | The scheduler: the `Job` base class, the one running job, start, stop, the silent end of a quiet job (`Drop`) and the checks all jobs share |
| `src/Safety.cs` | `Safety`: how the player stops a job, which hostiles count, the game's own reasons to end a fight, an ally in trouble and the path probe. `Carry`: the weight rules, the dump at home, food and the next stack |
| `src/Work.cs` | `LaborJob`: what the jobs that do work share, which is the fight and the return to work, the dump of a heavy bag and the stamina line. `WorkJob`: works through targets one after another, for a repeat and for an area |
| `src/Animals.cs` | `AnimalJob`: goes round the animals after the player sheared or brushed one with the repeat armed |
| `src/Fishing.cs` | `FishJob`: watches fishing the player started and steps in to eat, fight and put the catch away. `WatchJob`: the stamina line for the acts the game repeats by itself |
| `src/Ignore.cs` | The list of what exploring never picks up, and the entry in the menu of an item in the bag that edits it |
| `src/Repeat.cs` | Watches the act the player starts and turns it into a job: a `WorkJob` or an `AnimalJob` when the repeat is armed, a `FishJob` or a `WatchJob` whatever the key does. `Preview` lists what a repeat would take from the act under the pointer |
| `src/Targets.cs` | What "the same kind of target" means, and the flood search for the next target |
| `src/Area.cs` | Marking an area with the pointer, the preview, and the target rules for each held tool or item |
| `src/Explore.cs` | `ExploreJob`: the flood search for the next thing of interest, and each step of exploring |
| `src/Farming.cs` | Growth text, examining a crop and fruit regrowth |
| `src/Keys.cs` | Hotkeys, read and chosen through `shared/HamMenu/HamKeys.cs` |
| `src/Settings.cs` | The mod's pages in the settings window the Ham mods share, the entry in the Esc menu that opens it, and the key guide |
| `shared/HamMenu/` | The `Ham` submenu of the Esc menu, shared with Elin Kit |
| `shared/HamOptions/` | The settings window, shared with the other Ham mods that have settings |
| `shared/HamCore/` | Translation lookup, guarded patches, the log and the READY line, shared with every mod. `Plugin.Hook`, `Plugin.Hooked`, `Plugin.Guard`, `Plugin.Warn` and `Plugin.Note` forward to it |
| `src/Indicator.cs` | The cue beside the pointer, and the notices of the keys |
| `src/Speech.cs` | What the character says in its speech bubble: notices, a job starting, its moments and how it ended |
| `src/AutoText.cs` | The mod's name for the translation lookup (`HamText`); catalogs in `src/i18n/` |
| `src/Automation.cs` | Test entry for the QA harness |

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- One scheduler. `Auto` runs at most one job, and only that job gives the character its next act. A new feature is a kind of job, or a target rule for an existing job, and never its own loop that calls `SetAI`. Starting a job ends the one before it.
- The work is the game's own act (`TaskMine`, `TaskHarvest`, `TaskPlow`, `TaskDig`, `TaskBuild`, `AI_Goto`, `GoalAutoCombat`, `AI_OpenLock`, `AI_Meditate`, `AI_Eat`, `TaskDump`, `AI_Fish`, `AI_Shear`, `AI_TendAnimal`). The mod chooses the target and the game does the walking, the skill checks and the loot.
- An act the game repeats by itself stays the player's act. Fishing, watering, cleaning and playing music get a quiet job (`Job.Quiet`) that only watches: no bubble when it starts, no stop input of its own, and it ends without a word when the act ends (`Auto.Drop`). It speaks when it steps in, to eat, fight, put the catch away or stop at the stamina line. A player who starts such an act below the stamina line has decided to, and gets no job.
- A new behavior that changes what a job does has a switch, and the user asked for that: the stops for notable things, the ignore entry in the item menu, the weight rules, the next stack, fishing and the animal round. A switch is a row of the settings window (`Settings.Register`): a page there is one subject (General, Explore, Repeat and area, Safety and protection, Farming, Fishing and animals, Keys) and a framed group on a page is one section of the config file, so name a new entry for the section it will stand under and add its row to that group.
- Exploring stops once in front of what the player will want to decide: a strong enemy, a rare item it leaves on the floor, a shrine that asks for a choice and, when switched on, a lock beyond the character's skill. It walks up to the thing, says what it found and remembers it for the session (`ExploreJob.noted`), so the next start goes on.
- A heavy bag at home is put away with the game's dump command, which follows the rules the player gave each container. The dump does not happen when a container rule would take the tool or the stack the job works with (`Carry.CanDump`). The tent counts as home (`Zone.IsPCFactionOrTent`).
- The round of the animals brushes only the player's own animals. Brushing a wild creature tames it and can turn it hostile, and that stays one click of the player at a time.
- The game's own rules for auto combat end a job. When `GoalAutoCombat` gives up on a living enemy at half health or for an ally in danger, the job stops with that reason (`Safety.FightAborted`) instead of starting the fight again, which would also reset the game's measure of half health.
- The player always sees the state, in the places and the lettering the game uses for its own hints. While the player aims, a cue stands under the game's act hint beside the pointer, and the tiles a repeat or an area would take are marked. Everything else the mod tells the player, the character says in the game's own speech bubble (`Speech`): the notice of a key, a job that starts with how to stop it, a moment worth noting while it runs (a fight, a chest, a trap, a shrine, the stairs, a rest, a meal) and how it ended. The reason a job ended also goes to the message log. A feature that acts without a visible cue is not finished.
- The bubbles use rich text colors so they read at a glance: the headline in blue, numbers in orange, a good ending in green, a fight or a stop for danger in red, the hint how to stop in grey. The colors differ for the game's light balloon and for text without a balloon (`balloonBG`). A new bubble replaces the mod's earlier bubble of its kind, so a key pressed a few times leaves one notice. Routine steps (walking, picking up, gathering) and counters say nothing. The user asked for the bubble in place of the line on the progress gauge, which was hard to see.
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
- One place for the settings: the mod's pages in the settings window every Ham mod shares (`shared/HamOptions`), and nowhere else. Every option the player needs is there, with the config file behind it. The user asked for a real settings page in place of the submenus of the Esc menu, which had grown to forty entries in four levels: a window like the game's own settings, with the mods as a tree on the left. The window opens from the first entry of **Ham** in the game's Esc menu. The mod has no key for it: the user had the F9 key removed, so do not add one. `Ham` is the submenu every Ham mod shares, and Elin Kit stands in it too. A mod finds the submenu and the entry by their names and makes them when they are missing (`shared/HamMenu`, `HamOptions.Door`), because the mods share no DLL.
- A change in the window applies at once, as in the game's settings. A slider writes when the mouse button comes up, because BepInEx saves the config file on every change. A row that depends on another is dimmed while that one is off (`When`), and every page has the game's button under the window that puts the page back to its defaults after a question. The list of what exploring never picks up is not a setting and is left alone by that button.
- Every hotkey that starts something can be a combination: a key alone or with Shift, Ctrl and Alt, each with its own entry under Keys (`KeyboardShortcut`). The user asked for combinations such as Shift+L to be assignable, so the mode key and the pickup key are entries of their own and no longer fixed variants of the explore key. A hotkey answers only while exactly its modifiers are held. The keys that are held, for repeating and for marking an area, and the extra stop key stay single keys.
- The key dialog has a button to cancel and one to clear the key. The user asked for both: the game's own key dialog has no button. It opens over the settings window from a row of the Keys page, and the row shows the key that was chosen.
- Other mods' source is reference only. Write our own code. Using the same algorithm is fine, such as the early-exit flood search that AutoExplore also uses.
- Multiplayer is out of scope. The user does not play it.

## Status

Every phase of the first plan is in 0.1: repeat, explore, area work with protection, farming help and the settings. The second round added the dump at home, the next stack, the stamina line for the game's own repeating acts, fishing, the animal round, the stops for notable things, the calmer stop rules and the ignore list. The third moved the settings from the Esc menu to the settings window the Ham mods share. Not built, and worth asking the user about before building:

- Repeating acts other than mining, harvesting, shearing and brushing from the hold key. Plowing, digging, sowing and placing go through an area instead.
- Walking around traps the character has spotted. The game's pathfinder walks over them, so this needs a patch of the pathfinder that applies to the player only.
- The seed bonus cheat of another mod. The user does not use it.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start. A feature that needs a hook checks `Plugin.Hooked` and stays off without it. The five hooks are listed in `touchpoints.json`: `AM_Adv.SetPressedAction` (a click that marks an area must not move the character), `ObjInfo.InspectName` (growth text), `TraitFertilizer.OnSimulateHour` (fruit regrowth), `UIContextMenuManager.Create` (the entry of the settings window in the Esc menu, which the game creates under the name `ContextSystem`) and `InvOwner.ListInteractions(ButtonGrid, bool)` (the ignore entry in the menu of an item; the type has a second overload, so the patch names the argument types).
- Patching a method runs the static initializer of its type. `ObjInfo` creates a `VirtualDate` there, which fails before a world is loaded and then breaks the game's own pointer handling for the whole session. Hooks on such types go in `Plugin.HookLate`, which runs on the first frame of a started game. Check the static fields of a type before you add a hook on it to `Awake`.
- `Repeat` has no patch: it polls `EClass.pc.ai` every frame.
- A task made for a check needs its `owner` set when the game's check reads it: `TaskBuild.GetHitResult` does for a held item.
- The jobs rely on these game rules. Compare them after a game update: `AIAct.status` is `Success` or `Fail` after an act ends; `TaskPoint.Run` walks to the target and retargets to the pointer when `AM_Adv.actCount` is above zero while the right button is down; `Chara.SetAIImmediate` starts an act the way a click does; `Player.EndTurn` leaves the character in `GoalEndTurn` for a turn; `Cell.isSeen` is set by the character's field of view, and every tile of a zone without fog (`Zone.UseFog`) starts seen; `TraitNewZone` takes the stairs when an `AI_Goto` ends on them; the tile guides (`ScreenGuide.passGuideFloor`, `passGuideBlock`) are cleared every frame and take the `HitResult` value as their tile number.
- The second round relies on these as well: `GoalAutoCombat` ends by the player's tactics (`Game.config.autoCombat`: half health measured from `Player.autoCombatStartHP`, an ally dying or dead) and by `Chara.IsCriticallyWounded`; `TaskDump.IsValidContainer` and `ListThingsToPut` are public and leave out what is on the hot bar, but not a tool or a stack held from the bag; `AI_Fish` with a `pos` restarts itself for the player and cancels when the catch would make the character overweight, leaving it on the character's tile (`preference.pickFish`); `AI_PassTime` and `AI_Meditate` can put a character that `CanSleep()` to sleep; `AI_Goto` cancels the player's walk while `Player.enemySpotted` is set, which the game raises while it draws, so `Auto.Late` clears it late in the frame while a job runs; `PathProgress.RequestPathImmediate` answers at once whether a path exists; Esc opens the system menu through `EInput.action`, which `EInput.Consume` clears, and `Settings.SystemMenu` closes a menu the game opened in the same frame as a stop by Esc.
- The cues rely on the game's interface. Run the `ui-dump` step of the test entry after a game update and compare: the act hints at the pointer are children of `HUD.transRight`, placed with `rightTextPos` and scaled by zoom and `Core.uiScale` in `AM_Adv.OnUpdateCursor`; `AM_Adv.planLeft` and `planRight` hold the mining or harvesting task itself as the act of their one entry. The interface font has no middle dot, so `Indicator`, `Speech` and the log line replace it.
- The speech bubble is `CardRenderer.Say` on `Card.HostRenderer`, which adds a `TCText` whose `PopManager` holds one `PopItemText` per bubble, newest first when `insert` is set. `TCText.Say` reads a first character `(`, `*`, `@`, `^` or `|` as another kind of bubble, so a line of the mod starts with a rich text tag. `CoreConfig.ui.balloonBG` picks the light balloon or bare text. `Speech` turns rich text on for a bubble whose text has it off. Check the bubbles with `scripts/qa/scenarios/ham-auto-speech.txt` after a game update.
- Area work with a held item fills in `ActionMode.Build` the way `HotItemHeld.TrySetAct` does before each `TaskBuild`.
- The mod stores nothing in saves. Fruit regrowth changes the stage of a plant with the game's own `GrowSystem.SetStage`.
- The display title is Ham Auto Explore & Work, which the user chose because it says what the mod does; the entry in the Esc menu is the title without Ham. The folder and the namespace follow the title as `HamAutoExploreWork`: the user asked on 2026-12-07 for folders that can be told apart by the title, and `formerNames` in `mod.json` records the earlier name `HamAuto` so the release tags made under it still count. What players have on disk stays from the working title Ham Auto: the package id, the package folder and the assembly are `HamAuto` and the BepInPlugin GUID is `ham.elin.auto`, so the players' config file `ham.elin.auto.cfg` keeps its name. The package id and the GUID are fixed once the Workshop item exists.

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `~했다`). A status line becomes a speech bubble over the character, so keep it short in every language, and keep the parts of a status line joined by " · ": `Speech` paints the first part as the headline and the last part of a summary as the reason. Take the names of acts and targets from the game (`AIAct.Name`, `Cell.GetBlockName`), not from our catalogs. Add strings with `scripts/AddTranslations.ps1 -Mod HamAutoExploreWork -File <entries.json>`.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Build both mods first, then run the scenarios with only the mods of this repository, so the Workshop automation mods do not take part:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamAutoExploreWork
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-area.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-explore.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-keys.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-speech.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-auto-labor.txt -ExtraMod HamAutoExploreWork -OnlyRepoMods -Keep
pwsh -NoProfile -Command "& ./scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-options.txt -ExtraMod HamAutoExploreWork,HamSmartCrafting,HamSmartTraining,HamAbilityWindow -OnlyRepoMods -Keep -Speed 2"
```

`ham-options.txt` covers the settings window with the three mods that have pages in it, so build those first. `-Speed 2` runs a scenario at the game's double speed; the user asked for quick checks, so use it for a scenario that does not time a job.

The scenarios run on a copy of the newest save, whatever state its character is in. Start each with the `fit` and `scripted` steps, and build every site with the test entry. The window of the isolated player takes real input, so without `scripted` a key or click of the person at the machine stops a job mid-run. An explore scenario also starts with `tidy`, or the job picks up everything the save has lying around and stops overweight. `scripts/docs/qa.md` lists the steps.

To try a build by hand without touching the installed game, run `pwsh scripts/qa/Play.ps1`, which loads every built mod of the repository. Check in a live window what the harness cannot do: every key, the hold key together with a real click, marking an area with the pointer, stopping with a click, a movement key and Esc, the settings window (clicks on its rows and on the tree, dragging a slider, the mouse wheel, hover) and its key dialog, a real dungeon with fog, locked containers, traps, shrines and stairs, targets on tiles the character has not seen (an open map marks every drawn tile as seen, so no scenario covers `UnseenTargets`), and the cue at the pointer beside the game's own act hints, which the harness shows only at a tile it points at with the `aim` step.
