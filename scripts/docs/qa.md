# Testing Elin Kit

Run QA on Windows with PowerShell 7, the .NET SDK and Steam running. The harness copies the player executable and a save slot, links game data with junctions, and redirects save paths to the temporary player. It reads the original save and installed mod DLL without writing to either. The user's game can stay open. The code that keeps a run off the real saves (the check for the run folder's `qa.marker`, the redirect of the save paths, the skipped Steam achievement calls, the dismissal of the missing-mod dialog and the screen capture) is in `scripts/qa/QaGuard.cs`, which `Add-QaFixture` compiles into both test plugins, `Fixture.cs` and `UiFixture.cs`: change it there, never in one plugin.

## Which check to run

| Command | Coverage | When |
|---|---|---|
| `scripts/ApiCheck.ps1` | Game references and named integration points in the installed game (2,398 references and 35 named targets in the original baseline) | Every build and after a game update |
| `scripts/qa/Verify.ps1` | Original-save write blocking, unsaved progress in a clone, spawning, placement, save/reload, character damage, render capture, flooring, terrain height, travel, hidden medals in the active map and in a saved map left behind by travel, checkpoint restore and scenarios | Command or sandbox changes and game updates |
| `scripts/qa/Verify.ps1 -Suite interface` | Open every page, enumerate every catalog, learn a spell and craft a workbench | Page or catalog registration changes |
| `scripts/qa/UiShots.ps1 -Script <file>` | Screenshots, synthetic clicks and diagnostics | UI changes and game updates |

By default the harness copies the most recently written ordinary slot. Use `-SourceSlot <folder>` to select a fixture. The checks assume a character in town with bag space. Travel and crafting outcomes can vary with other saves.

Results live in `%LOCALAPPDATA%\ElinDevTools\qa-*` or `ui-*`. By default the harness keeps logs and PNGs and removes the large player and save copies. Pass `-Keep` to retain them.

`UiShots.ps1 -Speed 2` (1 to 3) sets the game's own speed after the save is loaded, so jobs, walks and waits of a scenario pass in less time. The user asked for QA runs at double speed. Windows and menus do not depend on it.

## UI scenario syntax

Files under `scripts/qa/scenarios/` contain one step per line. A pipe separates fields and `#` introduces a comment. Files can mix harness steps from `scripts/qa/UiFixture.cs` and mod verbs from `mods/HamElinKit/src/Automation.cs`.

| Harness step | Effect |
|---|---|
| `load` | Load the save copy and wait for the world. |
| `wait\|frames` | Wait the specified frame count. Allow 20–60 frames for images. |
| `stay` | End the script and leave the player open for hand testing. Used by `scripts/qa/Play.ps1`. |
| `shot\|name` | Capture `name.png`. |
| `mouse\|click\|x\|y`, `rclick`, `dbl`, `move`, `drag\|x1\|y1\|x2\|y2` | Send mouse messages using player-window coordinates. |
| `key\|virtualKeyCode` | Send key-down and key-up messages. |
| `mousepos` | Log the pointer position reported by the engine. |

| Additional harness step | Effect |
|---|---|
| `assert-rule\|field\|0·1` | Check the expected value of a CoreDebug boolean switch. |
| `assert-status\|text` | Look for a substring in the editor's last Korean source status message. |
| `assert-pc\|karma·fame·feat·sleepiness·hungerphase·corruption\|value` | Check the exact player value. |
| `remember-turns`, `assert-turns\|minimum` | Record elapsed player turns and check how many have passed. |
| `assert-meter\|minimum` | Require at least this much cumulative damage. |
| `plant-medal` | Put one hidden medal on the player tile so the medal buttons have something to collect. |
| `end-drama\|maxFrames` | Dismiss the tutorial dialog if it appears before the frame limit. |
| `assert-living\|id\|count`, `assert-origin`, `assert-flat`, `assert-wall\|dx\|dz\|direction` | Check living counts, return coordinates (wait up to 600 frames), the flat map or wall alignment. |

| Fixture step | Effect |
|---|---|
| `zone\|zoneId`, `zones` | Move the player into a local map of the save copy and wait for it. Without an id, the first owned base. `zones` logs the zone ids of the save. |
| `place\|thingId\|dx\|dz` | Install a thing on a tile relative to the player. |
| `enclose\|dx\|dz` | Put solid blocks on the eight tiles around a tile, so nothing can walk to it. |
| `give\|thingId\|count` | Add items to the player's bag. |
| `set-pc\|stamina·hp\|value` | Set the player's stamina or HP. |
| `language\|code` | Switch the game language, such as `EN`, `JP` or `CN`. |
| `close-layer` | Close the top game window or dialog. |
| `widget-off\|id` | Close a widget of the game's screen, such as `QuestTracker`, whose text would stand beside a window in a capture. It fails when the widget is not shown. |
| `call\|Namespace.Type\|Method\|argument…` | Call `public static string Method(string)` of another loaded mod and log its answer. See [Test another mod](#test-another-mod). |
| `until\|Namespace.Type\|Method\|argument…\|text\|maxFrames` | Make the same call every 10 frames until its answer contains the text. It fails after `maxFrames`. Use it to wait for a job to end, such as `until\|HamAutoExploreWork.Automation\|Run\|state\|idle\|6000`. |
| `record\|name\|fps\|x\|y\|w\|h`, `record-stop` | Capture a part of the screen, in pixels from its top left, at `fps` frames a second until `record-stop`, as raw frames in `name.rgb` and their size in `name.txt`. See [Record a clip](#record-a-clip). |

| Mod verb | Effect |
|---|---|
| `open`, `close`, `home` | Open or close the editor, or show the home page. |
| `go\|pageId` | Open a tool page. |
| `tab\|left\|n`, `tab\|bottom\|n`, `dock\|left\|bottom\|right`, `scale\|factor`, `icon\|size`, `widths\|first\|inspector` | Select tabs, set dock visibility (0/1), scale the UI, size icons, or set the first column and Inspector widths in unscaled pixels. |
| `kind\|type`, `facet\|category`, `query\|text` | Filter the asset browser. |
| `asset\|type\|id`, `use` | Select an asset as the brush or run its double-click action. |
| `pc`, `card\|chara\|id`, `card\|thing\|id`, `bagitem\|id`, `tile\|dx\|dz` | Select the player, a map entity, a bag item or a player-relative tile. |
| `tool\|name`, `act\|dx\|dz`, `menu\|dx\|dz` | Switch tool, act on a tile or open its context menu. |
| `picker\|catalogId\|current`, `assetmenu`, `gate`, `dismiss` | Open the picker, asset menu or save gate, or dismiss the popup. |
| `unlock` | Permit original-slot writes for this session in the isolated copy. |
| `capture\|0·1` | Simulate the pointer over a dock to capture input during a test. |
| `do\|commandId\|args…` | Run a registered command. |
| `fold\|key\|0·1`, `filter\|text` | Set section fold state or search the Tools panel. |
| `nav\|category`, `navcheck` | Select a Tools panel category (`all`, `fav`, `start`, `items`, `people`, `map`, `world`, `home`, `view`, `data`), or fail unless every page belongs to exactly one category. |
| `window\|pageId\|0·1`, `windows` | Open or close the tool window of a page and report whether it is purpose-built or generic, or list the open windows with their dock. |
| `float\|panelId`, `escape` | Detach a panel into a floating window, or press Esc once and report whether the editor handled it. |
| `forms\|pageId\|0·1` | Show the command forms of a page with a purpose-built view (1) or the view again (0). |
| `star\|id`, `stars`, `treemenu\|id` | Toggle a page or command favorite, list favorites in saved order, or open the Tools panel row menu of an entry. |
| `state`, `assert-state\|text` | Report tool, selection, brush, popup, dock width, the IMGUI keyboard focus (`kb=`) and last status message, or fail unless that line contains the text, such as `popup=-` or `kb=0 hot=`. |

The verbs call the same handlers as the UI. For example, `act` calls `SceneAct` and `use` calls `QuickUse`.

| Scenario | Coverage |
|---|---|
| `update-smoke.txt` | Self-test and six representative screenshots after a game update |
| `screens.txt` | 25 screenshots from title to the major panels |
| `tools.txt` | Map tools, multiple asset types and 125% scale |
| `quick-panels.txt` | Weather and travel buttons, NPC Inspector |
| `input.txt` | Drag three dock boundaries, open the asset context menu, and the keyboard handed back after a picker is cancelled and after the editor closes |
| `languages.txt` | Open from the system menu, switch four game languages, load additional translations, bind/clear/cancel a shortcut and open with the new key |
| `terrain-height.txt` | Terrain height tool, bottom-dock tab and palette chip, raising and flattening near the player, English labels |
| `favorites.txt` | The empty favorites list, favorites added and removed, the row menu with move up and down, and English labels |
| `tool-tabs.txt` | Purpose-built page views in the Inspector with the page title on its tab, the command forms toggle, a page window closed with Esc and English labels |
| `workshop-shots.txt` | Steam Workshop captures: each page view in a wide Inspector with its Tools category, in English and Korean. Crop the Tools and Inspector columns (x 0-864 at 100%). |
| `tool-windows.txt` | The category check, Tools panel categories, two generic tool windows opened and one closed, favorites, the row menu, the All tree, search and English labels |
| `window-home.txt` | Base window away from home, travel to the base, resource and experience steppers, residents, a policy enacted and one refused, English and a narrow window |
| `window-quest.txt` | Quest journal filters and details, a board refresh and an accepted request, the quest list, English and a narrow window |
| `window-trade.txt` | Merchants and stock in Palmia, grid view, restock, development, a zone without shops, English and 125% scale |
| `window-faction.txt` | Faction table and relation changes from the window, prayer, conversion and its confirmation, English and a narrow window |
| `window-inventory.txt` | Player, character and tile views, opening a container, search, dropping part of a stack, the item menu, English and a narrow window |
| `window-traits.txt` | Feats, attributes, skills and conditions with steppers, the duration slider, removal and apply, an NPC, English, a narrow window and 125% scale |
| `window-spells.txt` | Cooldown reset, refill, casts at a tile and the caster, granting and revoking an ability, the item menu, an NPC caster, English and a narrow window |

Most window scenarios click fixed positions of the 1600×900 player with the window at its default place. Pass `-SourceSlot` with a save copy whose party is in a town, such as Palmia, because several scenarios need merchants, a request board or travel from a town.
| `cheat-tree.txt` | Nested cheat pages in the tool tree, a category page with folded command forms, collecting a planted hidden medal, the medal zone list, the terrain height tab and English labels |
| `docking.txt` | Column bounds, divider dragging, width persistence, split orientation, docking into an empty second column, 100% and 125% scale and bottom map tools |
| `cheats.txt` | Cheats dock, every tile on the flat map, wall placement/fast drag/erase alignment, hostile versus friendly characters, individual and grouped rule switches and reset, combat logging, karma, fame, feat points, survival stats, ether disease, companion healing/recruitment/death/revival, waiting turns, dummy damage, English and Japanese captures, automatic switch reset after reload, save/reload and return to the entry tile |

`mouse` coordinates depend on window size. The `gesture` steps calculate coordinates from the current dock or map-tool position before sending mouse messages.

## Record a clip

A guide page can show a short silent clip (see `mods/HamGuide/AGENTS.md`). The harness records one from a scenario: `record|name|fps|x|y|w|h` starts capturing a part of the screen at the end of each frame, and `record-stop` ends it. The capture is raw and large (about 1.5 MB a frame for 960×540), so keep the clip short and the frame rate low; 15 frames a second is enough for the game's moves. Record with the game in English (`language|EN`), the language every guide falls back to; the user asked for clips in English. Run a recording scenario without `-Speed`, so the clip plays at the game's pace, and with `-Keep`, so the frames stay in the QA directory. The run stops after 420 seconds, which limits one scenario to a few clips.

`scripts/qa/Clip.ps1` turns a recording into a WebM video with VP8 and no sound, which Unity's video player decodes on every platform:

```powershell
pwsh scripts/qa/Clip.ps1 -Run <QA directory> -Name repeat -Out mods/HamAutoExploreWork/package/Guide/clips/repeat.webm
```

`-Width` scales it down, `-Start` and `-Duration` cut it in seconds, `-Speed` plays it faster, and `-Bitrate` (700k) caps its size: a clip of ten seconds at 960×540 comes to about 600 KB. The script needs ffmpeg on PATH or installed with `winget install Gyan.FFmpeg`. `ham-auto-clips-work.txt`, `ham-auto-clips-fishing.txt` and `ham-auto-clips-farming.txt` record the clips of Ham Auto's guide, and `smart-crafting-clips.txt`, `smart-training-clips.txt`, `smart-storage-clips.txt`, `ability-window-clips.txt` and `elin-kit-clips.txt` those of the other mods.

## Test another mod

The harness always drives Elin Kit. `UiShots.ps1 -ExtraMod <Name>` also copies another mod from `mods/` into the isolated player: its built DLL from `scripts/out/`, its `package/package.xml`, its `package/preview.jpg` (the picture of its card on the home of the guide window) and the folders it lists in `packageFolders`, such as `package/Guide`. Build both mods first. Pass several names to load several mods.

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartCrafting
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-crafting.txt -ExtraMod HamSmartCrafting -Keep
```

A scenario reaches the other mod through `call`. The mod exposes one public test entry, `public static string Run(string step)`, which runs the same handlers as the player's clicks. The text after `=>` in `ui.log` is its answer, and an answer that starts with `ERROR` fails the run.

Ham Smart Crafting steps, each written as `call|HamSmartCrafting.Automation|Run|<step>`:

| Step | Effect |
|---|---|
| `hooks`, `ability` | Report failed Harmony hooks, or the ability's name and description in the current language. |
| `icon` | Save the Quick Craft icon and the ability's red icon side by side as `HamSmartAbilities/ability-icon.png` in the run folder. Fails when the ability still uses the Quick Craft icon. |
| `use-ability`, `open` | Open the window through the ability, as the player does, or directly. `use-ability` fails on the world map, where abilities do not work. |
| `tree` | Log the player position, the categories and every station with its state, distance, recipe count and position. |
| `node\|all`, `node\|cat:<categoryId>`, `node\|st:<stationId>`, `node\|pr:<stationId>` | Click a sidebar row. `pr:` opens the processing window of that station. |
| `select\|recipeId`, `count\|n`, `safe`, `craft` | Select a recipe, set the quantity, press the safe quantity button or press Craft. |
| `order`, `search\|text` | Toggle "Craftable first" or type in the search box. |
| `favorites\|key,key…`, `star\|key`, `expect-favorites\|key,key…` | Set the favorites (empty clears them; the isolated player starts with the live game's list), toggle the star of a sidebar row such as `pr:sawmill`, or fail unless the favorites are exactly this list in this order. |
| `jumps`, `jump\|ingredientIndex`, `back` | List the jump target of each ingredient, follow one, or go back. |
| `process\|thingId` | Put the first matching stack of the bag into the open processing window. |
| `state`, `craftables`, `have\|thingId` | Log the window state, the recipes that can be crafted now, or an item count with stamina and the running action. |
| `expect\|text`, `expect-have\|thingId\|minimum`, `expect-stamina\|minimum` | Fail unless the window state contains the text, the bag holds at least that many, or stamina is at least that value. |
| `expect-idle` | Fail when the character is crafting or processing: after a craft or a processing round that the mod must have refused. |
| `slots`, `slots-put` | Log the mod's abilities on the hot bar with the alias each is stored under, or put Smart Craft on a free hot bar slot, as a drop from the ability list does. The steps come from `HamAbilitySlots` in `shared/HamAbility`, so Ham Smart Training has them too, for its own ability. |
| `slots-check`, `slots-check\|loaded` | Do what the mod does around a save: store its hot bar abilities under the game's Quick Craft, then take them back as after a save, or as after a load. Fails when an alias of the mod would reach the save, or when a slot does not come back. |
| `vanilla`, `vanilla-station\|thingId` | Open the game's Quick Craft window, or its window for an installed station, to check the stamina warning there. |
| `dump\|name\|depth` | Write the UI hierarchy of the open windows to `<name>.txt` in the mod's data folder, for layout work after a game update. |
| `sheet\|resourcePath\|name`, `cards\|regex` | Draw every sprite of a sprite sheet into `<name>.png` with a list of names in `<name>.txt`, or list the card ids that match. For choosing icon art. The pattern cannot contain `\|`. |

Ham Smart Training steps, each written as `call|HamSmartTraining.Automation|Run|<step>`. The mod also has `hooks`, `slots`, `slots-put`, `slots-check`, `dump`, `sheet` and `cards`, as above:

| Step | Effect |
|---|---|
| `train-ability`, `train-icon\|hue…` | Report the ability's name and description, or save the Quick Craft and Smart Training icons side by side as `HamSmartTraining/train-icon.png`, with one more stone per hue given (0 to 1). Fails when the ability uses the Quick Craft icon. |
| `train-maps` | Read the game's map files of the towns in `Trainers.All` and fail when a town no longer has its trainer. |
| `train-use`, `train-open` | Open the window through the ability, as the player does, or directly. |
| `train-kinds`, `train-state`, `train-expect\|text` | Log every kind of trainer with its state, skill count, town and the trainer on this map; log the window state; or fail unless the window state contains the text, such as `state=Far` or `button=go`. |
| `train-kind\|kindId` | Click a sidebar row: `combat`, `weapon`, `general`, `craft`, `labor`, `mind`, `stealth`, `guild_fighter`, `guild_mage`, `guild_thief` or `guild_merchant`. |
| `train-click\|skillId\|paid·free` | Click a skill row, by element id or alias. With the third argument, fail unless platinum coins were paid, or were not. |
| `train-contract\|kindId\|on·off`, `train-require\|on·off`, `train-give\|currency\|amount` | Set a contract without the conversation, set the contract rule of the settings page, or add `plat` or `money`. |
| `train-go` | Press the button that walks to the trainer of the selected kind. |
| `train-talk`, `train-talk-state`, `train-talk-end` | Start the game's conversation with that trainer, log its text and choices, or end it. |
| `train-name\|name` | Name the trainer of the selected kind on this map. A save keeps the names of the language it was made in; the captures of the Workshop pictures, taken in English, use this step. |
| `train-say\|pact·plat·money·cancel·train`, `train-talk-expect\|yes·no\|pact` | Press a choice of the conversation: the contract, one of the two payments, the refusal or the game's training choice. Or fail unless the contract choice is, or is not, among the choices. |

| Scenario | Coverage |
|---|---|
| `smart-crafting.txt` | Run with `-ExtraMod HamSmartCrafting`. The hot bar ability around a save, opening through the ability, the sidebar, favorites added and removed, one station, the order toggle, the stamina warning and safe quantity, a craft at a station three tiles away, a search without a result and the next opening, the confirmation for a lethal batch, a walled-in station and a craft refused for its stale recipe, the ingredient jump and back, search, the processing window with its stop at zero stamina and no first round at zero, and English labels |
| `smart-training.txt` | Run with `-ExtraMod HamSmartTraining`. The ability and its icon, the towns of the trainer table, the hot bar ability around a save, a trainer without a contract with its town and faded skills, a guild trainer for members only, the contract rule switched off and a paid lesson, the trainer on the map with the walk button, the contract conversation refused for want of orens and paid in platinum coins, a lesson from the contracted trainer, the choice gone from the conversation, and English labels |

The scenarios need a save with an owned base, because abilities do not work on the world map. Crafting and processing advance in `smart-crafting.txt` without `capture|1`. `smart-training.txt` also enters Mysilia for its weapon trainer.

Ham Ability Window+ is tested with Ham Smart Crafting beside it, which supplies a mod ability for the source tag. Pass both names through `pwsh -Command`, so that the comma reaches the script as a list:

```powershell
pwsh scripts/Build.ps1 -Mod HamSmartCrafting
pwsh scripts/Build.ps1 -Mod HamAbilityWindow
pwsh -NoProfile -Command "& ./scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ability-window.txt -ExtraMod HamAbilityWindow,HamSmartCrafting -Keep"
```

Its steps, each written as `call|HamAbilityWindow.Automation|Run|<step>`. The first group works with the window closed; the second needs it open.

| Step | Effect |
|---|---|
| `prefabs` | Report the parts borrowed from the game's prefabs. Fails when one is missing. |
| `open`, `close`, `toggle` | Open or close the window directly, or do what the toggle key does. `open` fails when the window may not open now. |
| `expect-open`, `expect-closed` | Fail unless the window is open, or closed. |
| `origins`, `expect-origin\|alias\|title` | List the abilities that come from mods, or fail unless that element row comes from the titled source (`Elin` for the game). |
| `grant\|n` | Teach the character up to n spells and n abilities it lacks, so the shots show a full window. `grant\|999` teaches every one of the game, about 410. |
| `icon\|size`, `time` | Set the icon size as the slider does (36 to 96), or measure a full redraw of the list in milliseconds. |
| `belt`, `expect-slot\|alias\|key`, `expect-belt\|key\|alias` | Log what each hot bar slot holds, fail unless the ability is on that key (`none` for not on the bar), or fail unless that key's slot holds the ability, a thing id or nothing (`-`). |
| `bars`, `bar-on\|id`, `expect-bar\|alias` | List the game's widgets and mark the hot bars the player can fill, show a widget the save has off, or fail unless one of those hot bars holds the ability. |
| `picked` | Fail if anything of a drag is left: an ability at the pointer, the game's register layer or the drag icon. |
| `layers`, `expect-layer\|TypeName` | Log the open game windows, the held hot item and whether the character is idle, or fail unless a window of that type is open. |
| `state`, `expect\|text` | Log the tab, view, counts, selection and status line, or fail unless that text contains the given text. |
| `tab\|id`, `next-tab`, `view\|grid`, `view\|list`, `sort\|key`, `search\|text` | Change the tab (`all`, `attack`, `defense`, `util`, `ability`, `favAbility`, `mod`), the view, the sort column (`name`, `lv`, `cost`, `stock`, `source`) or the search text. |
| `search-focus`, `search-key\|Return·Escape` | Give the search box the keyboard as a click does, then end the typing with that key. The box takes the keys at the end of the frame, so put `wait\|5` between the two. `search-key` fails when the box keeps the keyboard, which would leave the window's keys dead. The state shows `search=on·off` and `query=[text]`. |
| `walk` | Press Down from the first ability until the selection stops. Fails unless it stopped once on every row. |
| `select\|alias`, `select-first` | Select an ability. |
| `press\|KeyCode` | Press a key of the window, such as `Alpha8`, `Return`, `F`, `PageDown` or `DownArrow`. |
| `slot\|key`, `fav`, `use\|alias` | Put the selection on a hot bar key, toggle its favorite star, or use an ability. |
| `right\|alias`, `right\|` | Right-click that ability's card, or the paper. |
| `drag\|alias`, `drop\|key`, `drop\|bar`, `drop\|` | Pick an ability up as a drag from its card does, then release it on the slot of that number key, on the first free slot of a hot bar the player can fill, or on nothing. |
| `back` | Do what Esc does. |
| `dump\|name\|depth` | Write the window's UI hierarchy to `HamImproveAbilityWindow/<name>.txt` in the run folder. |

| Scenario | Coverage |
|---|---|
| `ability-window.txt` | Borrowed parts, the source of a mod ability and of game abilities, opening with the toggle, arrow and tab keys, the Mod tab, the list view and its sort, hot bar keys including a slot that holds a tool, dragging an ability onto a slot of the bottom bar, onto a tool, onto nothing and onto a hot bar of the player's own, closing the window during a drag, favorites, search by mod title, the search box giving the keys back after Enter and Esc, the Down key through every row, Esc, using an ability with Enter and with a right-click, refusing to open over another window, and English labels |

The scenario needs a save with an owned base, an axe on hot bar slot 1 and a hot bar of the player's own (`WidgetHotbarEx5`) with a free slot. Two rules for scenarios of this kind:

- Posted key messages (`key|vk`) reach the isolated player only while its window has focus, which it does not have. Drive keys through the mod's own handlers (`toggle`, `press`, `back`) and check the physical keys in a live game.
- `close-layer` closes the game's UI root when no window is open, and every later frame then throws in `UI.OnUpdate`. Confirm a window is open first, for example with `expect-layer`.

Ham Auto steps, each written as `call|HamAutoExploreWork.Automation|Run|<step>`:

| Step | Effect |
|---|---|
| `center`, `fit` | Move the character to the middle of the map, or give it full health, mana and stamina, no hunger and no sleepiness. A zone is entered at its edge, where a test site would fall outside the playable area, and the newest save can hold a tired or sleepy character, which exploring does not send to rest. Start every scenario with both. |
| `scripted`, `tidy` | Keep the real keyboard and pointer of the machine from stopping a job or moving an area corner; make exploring leave alone every item that lies on the map of the save, loose or in a container, and every locked container of the save. Use `scripted` in every unattended scenario and never in the setup of a hand test. |
| `hold\|thingId\|count`, `hold\|none` | Put a tool or an item in the character's hand, adding it to the bag first if needed, or empty the hand. `hold\|trait:Fertilizer` takes the first item of the game with that trait, for tools whose id is game data. |
| `stack\|count` | Put one more stack of what the character holds into the bag, apart from the one in hand, for the next-stack rule. |
| `burden\|thingId`, `dump-chest\|dx\|dz`, `expect-unloaded` | Fill the bag with an item until the character is overweight; install a container whose rule takes that item with the game's dump command, and mark the tool in hand as important so no container of the save's base takes it; fail unless the burden left the bag. |
| `water\|dx\|dz\|width\|depth`, `fish\|dx\|dz` | Lay a pool and make it the site, or start fishing at a tile of the site with a rod and bait from the game data, as a click on water does. |
| `food\|count`, `hungry`, `expect-fed`, `stamina\|percent` | Add prepared food the character can eat, make the character hungry, fail while it still is, or set stamina to a share of its maximum. |
| `animals\|dx\|dz\|count\|charaId\|own`, `shear\|index`, `brush\|index`, `expect-sheared\|count` | Put creatures with grown fur two tiles apart (`own` 1 makes them residents of the base), start shearing or brushing one of them with the repeat armed, or fail unless that many have no fur now. |
| `ally\|dx\|dz\|charaId`, `ally-hurt`, `ally-leave` | Add a creature to the party, wound it critically, or remove it again. |
| `bag\|0·1`, `item-menu\|thingId\|text`, `expect-ignored\|thingId\|0·1` | Open or close the bag; list the entries of the menu of an item the bag shows, or press the one that starts with the text; fail unless exploring ignores, or does not ignore, that kind of item. |
| `site\|dx\|dz` | Set the origin of the following steps, relative to the character. |
| `walls\|dx\|dz\|width\|depth\|material\|built` | Build a block of walls next to the character and make it the current site. `built` 1 marks the walls as placed by the player. |
| `mine\|dx\|dz\|armed` | Start mining a wall of the site as a click does, with the hold key down (1) or up (0). Fails when the game refuses the act, for example without a path. |
| `count-walls\|dx\|dz\|width\|depth`, `expect-walls\|dx\|dz\|width\|depth\|count` | Count the walls left in a rectangle of the site, or fail unless the count matches. A failure lists why each remaining wall is not a target. |
| `plants\|dx\|dz\|width`, `harvest\|dx\|armed`, `expect-plants\|width\|count` | Put a row of weeds next to the character, start harvesting one, or fail unless that many are left. |
| `trees\|dx\|dz\|width`, `expect-objs\|width\|count` | Put a row of young trees of two species in turn next to the character, or fail unless that many map objects of any kind are left in the row. |
| `soil\|dx\|dz\|width\|depth\|field`, `expect-fields\|dx\|dz\|width\|depth\|count` | Clear a rectangle and lay soil on it (or plowed ground with `field`) and make it the site, or fail unless that many tiles of a rectangle are plowed. |
| `expect-things\|dx\|dz\|width\|depth\|thingId\|count` | Fail unless that many things with this id are in a rectangle of the site. |
| `area\|dx0\|dz0\|dx1\|dz1`, `expect-area\|targets\|protected`, `area-confirm`, `area-cancel` | Mark the two corners of an area in the site as the area key and a click do, check its counts, and start or cancel it as the second click or Esc does. |
| `drop\|dx\|dz\|thingId\|count\|rare`, `chest\|dx\|dz\|thingId\|lock`, `hostile\|dx\|dz\|charaId\|kind`, `clear-hostiles` | Put a loose item (a legendary one with `rare`), a container with one item or a hostile creature with 1 HP next to the character, or remove the creatures again. Kind `aggro`: the creature is after the character from the start; without it the allies of the save may kill it before it notices anyone. `strong`: its level is far above the character's, so never let a job fight it. `weak`: its level is 1. |
| `expect-fights\|minimum` | Fail unless repeat and area jobs have started that many fights since the game started. |
| `have\|thingId`, `expect-have\|thingId\|minimum`, `expect-have-max\|thingId\|maximum`, `expect-living\|charaId\|count` | Log how many the character carries, or fail unless it carries at least or at most that many, or that many of the creature are alive. |
| `fog\|radius\|outer`, `fog\|off`, `unseen`, `away\|0·1`, `hurt\|percent`, `drain\|percent`, `manabody\|0·1` | Forget the map in a ring around the character and let exploring treat the map as one with fog, or show the whole map again; log the open tiles not seen; let exploring treat the player's land as away from home, where containers and the stops for notable things count; set health or mana to a share of its maximum; take the Mana Body feat away or give it, which changes how the health lines count. `fit` logs the feat, because the newest save can hold a character with it. |
| `options-scroll\|position` | Scroll the page of the open settings window, 1 at the top and 0 at the bottom, to capture rows below the first screen. |
| `explore`, `explore-mode`, `pickup`, `stairs\|up` | Press the explore key, the mode key, the pickup key or a stairs key. |
| `keys`, `expect-keys\|text`, `growth\|dx\|dz`, `hooks` | Log the key guide or fail unless it contains the text, log the growth text of a tile, or fail when a Harmony hook did not apply. |
| `system-menu` | Open the game's Esc menu, unfold Ham in it and log its entries and the children of the submenu in their order. Fails unless exactly one entry is the entry of the settings window, whichever mods are loaded. |
| `menu-pop\|label`, `menu-click\|text` | After `system-menu`: unfold the submenu with this label, or press the entry whose label starts with the text, in any submenu. `menu-click\|Ham 설정` opens the settings window as the player does. The click fails when a pointer over the middle of the entry would hit something else, such as the background of the menu. |
| `options\|<step>` | Drive the settings window the Ham mods share (`HamOptions.Automate` in `shared/HamOptions`); the table below lists the steps. Every mod that lists `HamOptions` can forward to it. |
| `expect-config\|Section.Key\|value` | Fail unless the config entry holds the value as the config file writes it: `false`, `45`, `Always`, `L + LeftShift`. |
| `expect-ui\|text` | Fail unless the line about the interface contains the text: `menu=open` or `closed`, `top=<type of the top window>` and `key-dialog=open` or `closed` for Ham Auto's own key dialog. |
| `held\|LeftShift,LeftControl`, `held\|off`, `tap\|LeftShift` | Take modifier keys as held, or press and release a key in Ham Auto's key dialog. A test window gets letter keys from the `key` step and does not get the state of Shift, Ctrl and Alt. |
| `stop`, `disarm` | Request a stop as a click or Esc does, or release the simulated hold key. |
| `config\|name\|value` | Change a setting for the run by its key in the config file, such as `Explore.Fight`. The short names `range`, `stamina`, `protect` and `danger` also work. |
| `state`, `expect\|text` | Log the job state (`running repeat`, `running area`, `running explore`, `running fishing step=<Fish·Eat·Fetch> quiet=<True·False>`, `running animals`, `running watch` or `idle last=<reason>`), or fail unless it contains the text. |
| `status`, `expect-status\|text` | Log what the mod tells the player now (the cue beside the pointer, a key's notice, the running job's status line or the last summary), or fail unless it contains the text. |
| `said`, `expect-said\|text`, `expect-said\|text\|recent` | Log the last line the character said in its speech bubble, with the count and the lines before, or fail unless the last line (or one of the last six, with `recent`) contains the text. |
| `balloon\|0`, `balloon\|1` | Switch the game's speech balloon setting in the copied config, which picks the bubble colors. |
| `farm-arena`, `farm-station\|name`, `goto-arena\|dx\|dz`, `arena-site\|dx\|dz` | Clear a flat map (entered with Elin Kit's `cheat.field.enter`), set fine weather, stock tools, and lay out all seven watering, toggle-repeat, farm-plot, water-paddy, sickle seed-reaping and withered-crop stations, or one isolated station (`water-pond`, `water-well`, `water-last-drop`, `water-dry`, `water-walled`, `toggle-walls`, `plots-land`, `plots-water`, `reap-seeds`, `withered-mix`). |
| `water-start\|dx\|dz\|charges`, `expect-can-charges\|op\|n`, `expect-watered\|dx\|dz\|w\|d\|count`, `expect-objs-rect\|dx\|dz\|w\|d\|count`, `expect-ripe-rect`, `expect-withered-rect`, `expect-aim\|text`, `harvest-at\|dx\|dz\|armed` | Start `TaskWater` with a plain watering can (area enchant cleared), verify remaining charges, watered/object/ripe/withered counts in a rectangle, check the pointer cue label directly, or start harvesting at `site+(dx,dz)` (`keep` leaves `ForceArmed` untouched). |
| `repeat-toggle`, `toggle-mod\|KeyCode\|tap·chord`, `expect-toggled\|0·1`, `clear-crop-seeds`, `seeds-mark`, `expect-seeds-gained\|min\|max` | Flip or feed the lone-modifier toggle state machine for `Repeat.Trigger = Toggle`, assert its flag, and measure newly reaped seeds of the arena's land crop. |
| `aim\|dx`, `aim\|off` | Point at a tile of the site with the repeat armed (`aim\|dx\|dz` for 2D offsets; `aim-keep` keeps `Repeat.ForceArmed` untouched), so the cue and the marked targets show. `off` ends it. |
| `ui-dump` | Log where the game draws its act hints at the pointer and its progress gauge, with fonts and sizes. The cues of the mod are laid out from these, so compare after a game update. |
| `summary`, `expect-summary\|text` | Log the line the last job left when it stopped, or fail unless it contains the text. The character says that line in its speech bubble. |

Steps of the settings window, written as `call|HamAutoExploreWork.Automation|Run|options|<step>`:

| Step | Effect |
|---|---|
| `open`, `open\|modId/pageId`, `close` | Open the window on the page it showed last or on a page such as `ham.auto/explore`, or close it. Opening fails while another window or a menu is up. |
| `state`, `expect\|text` | Log the window's state, or fail unless that line contains the text: `open=True page=ham.auto/explore title=[…] rows=<count> reset=True tree=ham.auto[general,explore,…] ham.smart(folded)[general,]`. |
| `rows`, `expect-row\|label\|value` | Log the rows of the page with their values, or fail unless the row shows the value: `on` or `off`, a number, the chosen option, the key. |
| `select\|modId/pageId`, `fold\|modId` | Choose a page in the tree, or fold and unfold a mod. |
| `press\|label` | Click a row: a check row switches, and a key or button row runs its button. |
| `slide\|label\|value` | Set a slider as a drag that ends there does, or take the option of a choice by its number, from 0. |
| `reset-ask`, `reset` | Press the button under the window, which asks first, or put the page back to its defaults without the question. |
| `hit` | Fail with the buttons, check rows and sliders in view that a pointer over their middle would not get to, because something lies over them. `press` and `slide` call what a click would call and cannot tell; run `hit` on every page a scenario looks at, a few frames after it is drawn. |
| `parts` | Log which parts the window found in the prefab of the game's settings window (`LayerConfig`): `config=True frame=True paper=True close=True caption=True check=True slider=True button=True bottom=True group=True`. `config` is the prefab itself, `frame` its window, `paper`, `close` and `caption` the parchment, the close button and the caption of that window, `check`, `slider` and `button` a row of each kind, `bottom` the button under the window and `group` the frame of a group. A part that reads `False` is drawn by its plain fallback in `HamOptionsUi`. Check this after a game update. |

A label is the row's text in the game's language or its beginning. When two rows of a page share a label, put the kind before it: `press|key:어빌리티 창 열기` or `press|button:어빌리티 창 열기` (`toggle`, `slider`, `choice`, `key`, `button`, `note`).

Run the scenarios with `-ExtraMod HamAutoExploreWork -OnlyRepoMods`. `-Speed 2` runs the game at its double speed and shortens a run; leave it out for a scenario that fails only then.

| Scenario | Coverage |
|---|---|
| `ham-auto.txt` | One wall mined without the hold key, a site mined to the end with it, walls built by the player left standing, a stop request, the stop at low stamina and a row of plants harvested within a short range |
| `ham-auto-area.txt` | The hooks and the key guide, a mining area with a protected row, the same area with protection off, an area without targets, plowing a rectangle, sowing until the seeds run out, the next stack of seeds, fertilizer only where something grows without it, seeds on soil and on water in an area without a field, the dump of a heavy bag before a mining area, harvesting an area by hand, the growth text and the settings menu |
| `ham-auto-explore.txt` | Pickup off and on, a container, exploring a ring of fog, a fight, the stop for an enemy with fighting off, resting at low health, the stop at very low health, the one stop for a strong enemy, a weak enemy left alone, the stop for a wounded ally, the one stop at a legendary item and at a lock beyond the character's skill, the ignore entry of the item menu, the dump of a heavy bag at home, the stairs key without stairs and the mode key |
| `ham-auto-farm-arena.txt` | Setup file for `Play.ps1 -Setup` that delegates to the `HamAutoExploreWork/farm-repeat` JSON preset (equivalent to `Play.ps1 -Scenario HamAutoExploreWork/farm-repeat`). |
| `ham-auto-farm-repeat.txt` | Dedicated 41×41 flat arena verification: watering can refill from pond and usable well (skipping an empty closer well), quiet drop on the last crop, warning without water source, walled-in dry crop skip, fallback to `WatchJob` when disabled, `Toggle` mode lone-modifier tap vs chord and preview cue, 4-connected plowed field and water paddy isolation (including no diagonal bleed), sickle seed-reaping goal cap and unlimited mode, withered vs living crop separation, and hit checks on the updated Repeat and Farming settings pages. |
| `ham-auto-labor.txt` | Fishing watched without a word, eating when hungry and casting again, the stop at the stamina line with the fishing job and with the plain watch, fishing that ends by itself, shearing round three animals and brushing round the player's own |
| `ham-auto-keys.txt` | The **Keys** page of the settings window, the key dialog with its two buttons, a combination with Shift, Cancel keeping the key, a held key taking a modifier, and a plain key |
| `ham-auto-speech.txt` | The speech bubbles with their colors: the mode key, the pickup key, the mode key pressed three times leaving one bubble, an explore job starting and ending, a repeat starting and its fight, the stop at low stamina, the stairs key without stairs, and the colors without the balloon |
| `ham-auto-clips-work.txt`, `ham-auto-clips-fishing.txt`, `ham-auto-clips-farming.txt` | Not checks: they record the clips of the guide pages (a repeat, an area, exploring, fishing, shearing, plowing and sowing). See [Record a clip](#record-a-clip). |
| `smart-crafting-clips.txt`, `smart-training-clips.txt`, `smart-storage-clips.txt`, `ability-window-clips.txt`, `elin-kit-clips.txt` | Not checks: they record the clips of the guides of Ham Smart Crafting, Ham Smart Training, Ham Smart Storage, Ham Ability Window+ and Elin Kit, each with `-ExtraMod` of its mod. The isolated player runs at about 100 frames a second, so their `wait` steps are sized for that |
| `smart-crafting-guide.txt`, `smart-training-guide.txt`, `ability-window-guide.txt` | The guide pages of those mods in Korean and English, each with `-ExtraMod` of its mod: every page from its own file with no missing picture and its clip playing, and one **Ham Guide** entry in the Esc menu |
| `ham-options.txt` | The settings window with every mod in it: run with `-ExtraMod HamAutoExploreWork,HamSmartCrafting,HamSmartTraining,HamAbilityWindow -OnlyRepoMods`. The entry in the Esc menu, the tree, switches, sliders, the reset question, a choice, the keys and the key dialog, the pages of the other mods, a folded mod, a button that opens another window, the window opening again on the page it showed last, and Elin Kit's page with its shortcut chosen in the game's key dialog and the button that opens the kit. The `hit` step runs on every page |
| `ham-guide-entry.txt` | The guide entry under Ham with every mod in it: run with `-ExtraMod HamGuide,HamAutoExploreWork,HamSmartCrafting,HamSmartTraining,HamAbilityWindow -OnlyRepoMods`. One **Ham Guide** entry after the settings entry, the window from Ham Auto's copy on the home with a card per guide (six: every published mod and the Ham Guide prototype), the pictures of the five published mods and the **New** badges, a page opened from the home with the home first in the breadcrumb, the menu of guides with its home row, the home in Japanese, and the window opened on a page |
| `ham-menu.txt` | The Ham submenu with every mod in it: run with `-ExtraMod HamAutoExploreWork,HamSmartCrafting,HamSmartTraining,HamAbilityWindow -OnlyRepoMods`. One entry for the settings window however many mods ask for it, the key of the ability window changed on its page, the ability window opened from the menu, and Elin Kit opened from the menu. Run it without `-Speed 2`: at double speed the key dialog of the ability window got none of the key messages of the `key` step in two runs of two, and every step after a key dialog failed |

Ham Smart Storage steps, each written as `call|HamSmartStorage.Automation|Run|<step>`. The mod also has `hooks`, `slots`, `slots-put`, `slots-check` and `guide|<step>`:

| Step | Effect |
|---|---|
| `ability`, `icon` | Check that the Smart Storage ability is registered and known, or that it uses its custom blue chest icon. |
| `open`, `use`, `close`, `state` | Open the window directly or through the ability, close it, or log live state, scope, counts, size, active filters and drag state. |
| `select\|key`, `select-box\|idx`, `select-snap\|idx`, `star\|idx`, `clear-favorites` | Pick a sidebar node (`all`, `box:<uid>`, `cat:<id>`), pick a container or snapshot by index, toggle a container's favorite star, or clear favorites. |
| `search\|text`, `popover\|status·effect·sort·close`, `status\|kind`, `toggle-cat\|idx`, `toggle-effect\|idx`, `sort\|kind\|asc·desc`, `clear-filters` | Filter and sort the grid or open/close toolbar popovers. |
| `group\|on·off`, `expand\|idx`, `expand-first`, `slot-size\|0·1·2`, `resize\|w\|h`, `rename\|text` | Toggle visual grouping, expand a grouped bundle strip, change slot size, resize the window, or rename the selected container. |
| `drag-start\|idx`, `drag-cancel`, `shift-withdraw\|idx`, `withdraw\|idx\|amt`, `deposit\|idx\|amt`, `dump`, `dump-mode\|0·1`, `access\|direct·walk` | Test native drag, Shift/direct withdraw and deposit, bulk dump, dump rule mode, or access mode. |
| `box-config\|idx[\|keep[\|submenu[\|x\|y]]]`, `box-config-close` | Open Elin's native container configuration menu (optionally kept open on a submenu at screen position `x,y`) or close it. |
| `shift-preview\|idx·off`, `drag-pan\|dy`, `check-dist-shift`, `open-settings`, `close-settings` | Test Shift destination highlighting without scrolling, confirm drag never pans the grid, verify strict Shift distribution checks, or open/close the mod's Ham settings page. |
| `seed-sample`, `zone-name\|text`, `tooltips\|on·off`, `snapshot-save`, `clear-snaps` | Seed sample containers and items in an isolated base copy, set the current zone's display name (for English clip captures on a Korean save), mute stray hover tooltips during unattended clip captures, capture a snapshot, or clear saved snapshots. |

## Run only the mods of this repository

The isolated player loads every Workshop mod the installed game subscribes to, because Workshop packages come from the Steam folder. `UiShots.ps1 -OnlyRepoMods` switches them off: the player copy gets its own `loadorder.txt` that disables every Workshop package, and local packages other than the game's built-in ones are not linked. Elin Kit and the `-ExtraMod` mods still load. `-KeepMod <packageId>` keeps Workshop packages on, by default the Korean language mod. The installed game's `loadorder.txt` is not changed. Use this for a mod that other installed mods would interfere with, such as Ham Auto beside the Workshop automation mods.

A save that used the disabled mods shows the game's missing-mod warning on load. The harness dismisses it.

## Play a build by hand

`scripts/qa/Play.ps1` opens the isolated player in a normal window and leaves it open, so a build can be tried by hand while the installed game keeps running with its own mods and save.

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamAutoExploreWork
pwsh scripts/qa/Play.ps1
```

It loads Elin Kit and every mod under `mods/` that has a built DLL in `scripts/out/`, and prints the list. In a worktree, a mod this checkout has not built is taken from the main checkout, so the window also holds the mods other branches are working on; the developer wants all of their mods on in a hand test. `-AlsoFrom <checkout>` names other checkouts to take from, and `-OnlyExtra -ExtraMod <Name>` loads only Elin Kit and the named mods. A mod without a built DLL is skipped with a warning. `-KeepLocal` lists installed local packages that stay on, by default `HamRainGuard`: two hand tests on a save in heavy rain ended in Unity's rain splash crash (`ParticleSystem.Emit` from `GameUpdater.Update100ms`) before that package was kept.

It runs on a copy of the save, with only the mods of this repository unless `-AllMods` is given, and in a window even when the game is set to full screen. `-Setup <file>` runs a step file after the save loads, for example `zone|` to enter the base. `-Scenario <id>` runs a non-shipped JSON preset from `mods/<Mod>/scenarios/*.json` (by full ID such as `HamAutoExploreWork/farm-repeat` or unique file name such as `farm-repeat`), moving into a base or local map first when required by its `Scope` and unlocking writes on the copy. `New-QaPlayer` mirrors `mods/<Mod>/scenarios/*.json` into `<run>/ElinDevTools/scenarios/repo/` automatically; run `pwsh scripts/SyncScenarios.ps1` to mirror the same read-only folder into the live game's `%USERPROFILE%\AppData\LocalLow\Lafrontier\Elin\ElinDevTools\scenarios\repo\` without touching user scenarios outside `repo/`. The `stay` step then ends the script and keeps the window open. Close the window to end the session; the script detaches the links and removes the copies. Saving in that window writes to the copy only.

The window is as large as the main screen allows at 16:9 (2240×1260 on a 2560×1440 screen), which the user asked for; `-Width` and `-Height` set another size. Every isolated player is silent, also the off-screen one of `UiShots.ps1` and `Verify.ps1`: the harness sets the four volumes to zero in the copy of `config.txt`, because the user asked for test runs without sound. `Play.ps1 -Sound` keeps the volumes of the installed game.

## Limits and screenshot review

- Synthetic mouse messages reach IMGUI but do not move `Input.mousePosition`. Verify physical hover, tile hit testing, map drop targets, clicks through to game windows, and the transition between docks and the viewport in a live game. `act` supplies a tile directly.
- A step that calls the handler of a button passes even when no pointer can get to the button. The entry of the settings window once lay under the background of its menu: it showed, every step passed, and it did not answer the mouse. For uGUI, ask the event system what a pointer would hit (`EventSystem.RaycastAll`), as the `menu-click` and `options|hit` steps of Ham Auto do, and add such a check when a step stands for a click.
- Korean IME composition in search fields, other PCs and mod sets, and systems missing the icon font require separate checks.
- Unity skips rendering and `OnGUI` in a hidden window. `UiShots.ps1` places its window off-screen without focus. `Verify.ps1` runs hidden and its captures can be black.
- The isolated player loads other installed mods unless `-OnlyRepoMods` is given. Check the source of red error banners, including unrelated patch failures and rejected user-folder copies. Inspect glyphs, thumbnails, clipping, overlap, selection and hover colors, and popup placement.
- Compare the status bar with the text after `=>` in `ui.log`. The script returns a nonzero exit code on `ERROR` or `FAILED`. Report manual checks separately from automated results.

## Cleanup and known behavior

An active QA folder contains junctions and hard links into the game installation. The harness detaches junctions on exit. After an interrupted run, use `Clear-QaRun <folder>` from `scripts/qa/QaCommon.ps1`. It warns and skips cleanup when links remain. Removing a hard link leaves the game file intact.

- The interface suite actually crafts a workbench. On first craft, the tutorial fairy can interrupt. The harness closes that dialog and retries. `Tutorial dialogue ended by the test` and `retry 1` are expected when the run ends in `PASS`.
- If the save lists an unavailable mod (such as the old package ID `local.elin.devtools`), Modding Kit shows a missing-mod confirmation after loading. It blocks cloning. Both harnesses dismiss that dialog as the player would by continuing and log `Missing-mod warning dismissed`. Other dialogs remain open.
- `cheats.txt` increases fame, which can trigger a first-time tutorial. An open dialogue can postpone travel. The scenario uses `end-drama` before reload. `DRAMA ended by the test` is expected.
- A run depends on the state of the installed game, because the player starts from a copy of its newest save and of its `BepInEx/config`. `Verify.ps1` fails with `지역에 진입한 뒤 사용할 수 있습니다` when the newest save stands on the world map. Make a copy that stands in the owned base first: run `UiShots.ps1 -Keep` with a scenario of `load`, `zone|`, `wait|300`, `save-fixture`, `wait|120`, and pass the kept `Save/fixture` folder to `Verify.ps1 -SourceSlot`. `cheats.txt` enters the owned base by itself, and revives a companion of the save that its "kill everyone else" step took. `ability-window.txt` reports two errors at `expect|tab=attack` and `expect|tab=all` when the installed game last showed another tab (`Tab` in `ham.elin.improveabilitywindow.cfg`), and `ham-auto-keys.txt` expects the default keys of Ham Auto Explore & Work.
- Runs made while someone plays the installed game on the same PC are not reliable. On 2026-12-06 one build passed and failed the same scenario in turn, at different steps: the `key|vk` steps of `ham-menu.txt` and `languages.txt` were not taken, and a job in `ham-auto.txt` lost its act (`Failed at …: TaskMine`, `다른 행동을 시작했다`). A build of the commit before showed the key failures as well. Before you read such a failure as a regression, run the scenario again, and run it from a build of the previous commit: `git archive` that commit into a scratch folder, build there with `-Version`, and start `UiShots.ps1` from that folder.
- An unfocused test window does not advance turns on its own. The interface suite uses `capture|1` to exercise the `AllowActionInput` path that advances a pending AI turn while the editor owns input.
- To test the version warning, run `pwsh scripts/Build.ps1 -OutputPath scripts/out/mismatch/ElinDevTools.dll -TestMvid 00000000-0000-0000-0000-000000000001` and pass the resulting DLL to `UiShots.ps1 -Dll`. Keep the mismatch build out of the game installation.
