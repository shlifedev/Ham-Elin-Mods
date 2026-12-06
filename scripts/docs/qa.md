# Testing Elin Kit

Run QA on Windows with PowerShell 7, the .NET SDK and Steam running. The harness copies the player executable and a save slot, links game data with junctions, and redirects save paths to the temporary player. It reads the original save and installed mod DLL without writing to either. The user's game can stay open.

## Which check to run

| Command | Coverage | When |
|---|---|---|
| `scripts/ApiCheck.ps1` | Game references and named integration points in the installed game (2,398 references and 35 named targets in the original baseline) | Every build and after a game update |
| `scripts/qa/Verify.ps1` | Original-save write blocking, unsaved progress in a clone, spawning, placement, save/reload, character damage, render capture, flooring, terrain height, travel, hidden medals in the active map and in a saved map left behind by travel, checkpoint restore and scenarios | Command or sandbox changes and game updates |
| `scripts/qa/Verify.ps1 -Suite interface` | Open every page, enumerate every catalog, learn a spell and craft a workbench | Page or catalog registration changes |
| `scripts/qa/UiShots.ps1 -Script <file>` | Screenshots, synthetic clicks and diagnostics | UI changes and game updates |

By default the harness copies the most recently written ordinary slot. Use `-SourceSlot <folder>` to select a fixture. The checks assume a character in town with bag space. Travel and crafting outcomes can vary with other saves.

Results live in `%LOCALAPPDATA%\ElinDevTools\qa-*` or `ui-*`. By default the harness keeps logs and PNGs and removes the large player and save copies. Pass `-Keep` to retain them.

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
| `call\|Namespace.Type\|Method\|argument…` | Call `public static string Method(string)` of another loaded mod and log its answer. See [Test another mod](#test-another-mod). |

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
| `state` | Report tool, selection, brush, popup, dock width and last status message. |

The verbs call the same handlers as the UI. For example, `act` calls `SceneAct` and `use` calls `QuickUse`.

| Scenario | Coverage |
|---|---|
| `update-smoke.txt` | Self-test and six representative screenshots after a game update |
| `screens.txt` | 25 screenshots from title to the major panels |
| `tools.txt` | Map tools, multiple asset types and 125% scale |
| `quick-panels.txt` | Weather and travel buttons, NPC Inspector |
| `input.txt` | Drag three dock boundaries and open the asset context menu |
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

## Test another mod

The harness always drives Elin Kit. `UiShots.ps1 -ExtraMod <Name>` also copies another mod from `mods/` into the isolated player: its built DLL from `scripts/out/` and its `package/package.xml`. Build both mods first. Pass several names to load several mods.

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartAbilities
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/smart-crafting.txt -ExtraMod HamSmartAbilities -Keep
```

A scenario reaches the other mod through `call`. The mod exposes one public test entry, `public static string Run(string step)`, which runs the same handlers as the player's clicks. The text after `=>` in `ui.log` is its answer, and an answer that starts with `ERROR` fails the run.

Ham Smart Crafting steps, each written as `call|HamSmartAbilities.Automation|Run|<step>`:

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
| `vanilla`, `vanilla-station\|thingId` | Open the game's Quick Craft window, or its window for an installed station, to check the stamina warning there. |
| `dump\|name\|depth` | Write the UI hierarchy of the open windows to `<name>.txt` in the mod's data folder, for layout work after a game update. |

| Scenario | Coverage |
|---|---|
| `smart-crafting.txt` | Opening through the ability, the sidebar, favorites added and removed, one station, the order toggle, the stamina warning and safe quantity, a craft at a station three tiles away, the confirmation for a lethal batch, a walled-in station, the ingredient jump and back, search, the processing window with its stop at zero stamina, and English labels |

The scenario needs a save with an owned base, because abilities do not work on the world map. Crafting and processing advance in this scenario without `capture|1`.

Ham Ability Window+ is tested with Ham Smart Crafting beside it, which supplies a mod ability for the source tag. Pass both names through `pwsh -Command`, so that the comma reaches the script as a list:

```powershell
pwsh scripts/Build.ps1 -Mod HamSmartAbilities
pwsh scripts/Build.ps1 -Mod HamImproveAbilityWindow
pwsh -NoProfile -Command "& ./scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ability-window.txt -ExtraMod HamImproveAbilityWindow,HamSmartAbilities -Keep"
```

Its steps, each written as `call|HamImproveAbilityWindow.Automation|Run|<step>`. The first group works with the window closed; the second needs it open.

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
| `select\|alias`, `select-first` | Select an ability. |
| `press\|KeyCode` | Press a key of the window, such as `Alpha8`, `Return`, `F`, `PageDown` or `DownArrow`. |
| `slot\|key`, `fav`, `use\|alias` | Put the selection on a hot bar key, toggle its favorite star, or use an ability. |
| `right\|alias`, `right\|` | Right-click that ability's card, or the paper. |
| `drag\|alias`, `drop\|key`, `drop\|bar`, `drop\|` | Pick an ability up as a drag from its card does, then release it on the slot of that number key, on the first free slot of a hot bar the player can fill, or on nothing. |
| `back` | Do what Esc does. |
| `dump\|name\|depth` | Write the window's UI hierarchy to `HamImproveAbilityWindow/<name>.txt` in the run folder. |

| Scenario | Coverage |
|---|---|
| `ability-window.txt` | Borrowed parts, the source of a mod ability and of game abilities, opening with the toggle, arrow and tab keys, the Mod tab, the list view and its sort, hot bar keys including a slot that holds a tool, dragging an ability onto a slot of the bottom bar, onto a tool, onto nothing and onto a hot bar of the player's own, closing the window during a drag, favorites, search by mod title, Esc, using an ability with Enter and with a right-click, refusing to open over another window, and English labels |

The scenario needs a save with an owned base, an axe on hot bar slot 1 and a hot bar of the player's own (`WidgetHotbarEx5`) with a free slot. Two rules for scenarios of this kind:

- Posted key messages (`key|vk`) reach the isolated player only while its window has focus, which it does not have. Drive keys through the mod's own handlers (`toggle`, `press`, `back`) and check the physical keys in a live game.
- `close-layer` closes the game's UI root when no window is open, and every later frame then throws in `UI.OnUpdate`. Confirm a window is open first, for example with `expect-layer`.

Ham Auto steps, each written as `call|HamAuto.Automation|Run|<step>`:

| Step | Effect |
|---|---|
| `center`, `fit` | Move the character to the middle of the map, or give it full health, mana and stamina and no hunger. A zone is entered at its edge, where a test site would fall outside the playable area, and the newest save can hold a tired character. Start every scenario with both. |
| `scripted`, `tidy` | Keep the real keyboard and pointer of the machine from stopping a job or moving an area corner; make exploring leave alone every item that lies on the map of the save, loose or in a container. Use `scripted` in every unattended scenario and never in the setup of a hand test. |
| `hold\|thingId\|count`, `hold\|none` | Put a tool or an item in the character's hand, adding it to the bag first if needed, or empty the hand. |
| `site\|dx\|dz` | Set the origin of the following steps, relative to the character. |
| `walls\|dx\|dz\|width\|depth\|material\|built` | Build a block of walls next to the character and make it the current site. `built` 1 marks the walls as placed by the player. |
| `mine\|dx\|dz\|armed` | Start mining a wall of the site as a click does, with the hold key down (1) or up (0). Fails when the game refuses the act, for example without a path. |
| `count-walls\|dx\|dz\|width\|depth`, `expect-walls\|dx\|dz\|width\|depth\|count` | Count the walls left in a rectangle of the site, or fail unless the count matches. A failure lists why each remaining wall is not a target. |
| `plants\|dx\|dz\|width`, `harvest\|dx\|armed`, `expect-plants\|width\|count` | Put a row of weeds next to the character, start harvesting one, or fail unless that many are left. |
| `trees\|dx\|dz\|width`, `expect-objs\|width\|count` | Put a row of young trees of two species in turn next to the character, or fail unless that many map objects of any kind are left in the row. |
| `soil\|dx\|dz\|width\|depth\|field`, `expect-fields\|dx\|dz\|width\|depth\|count` | Clear a rectangle and lay soil on it (or plowed ground with `field`) and make it the site, or fail unless that many tiles of a rectangle are plowed. |
| `expect-things\|dx\|dz\|width\|depth\|thingId\|count` | Fail unless that many things with this id are in a rectangle of the site. |
| `area\|dx0\|dz0\|dx1\|dz1`, `expect-area\|targets\|protected`, `area-confirm`, `area-cancel` | Mark the two corners of an area in the site as the area key and a click do, check its counts, and start or cancel it as the second click or Esc does. |
| `drop\|dx\|dz\|thingId\|count`, `chest\|dx\|dz\|thingId\|lock`, `hostile\|dx\|dz\|charaId\|aggro` | Put a loose item, a container with one item or a hostile creature with 1 HP next to the character. With `aggro` the creature is after the character from the start; without it the allies of the save may kill it before it notices anyone. |
| `expect-fights\|minimum` | Fail unless repeat and area jobs have started that many fights since the game started. |
| `have\|thingId`, `expect-have\|thingId\|minimum`, `expect-living\|charaId\|count` | Log how many the character carries, or fail unless it carries that many or that many of the creature are alive. |
| `fog\|radius\|outer`, `unseen`, `away\|0·1`, `hurt\|percent` | Forget the map in a ring around the character and let exploring treat the map as one with fog; log the open tiles not seen; let exploring treat the player's land as away from home, where containers count; set health to a share of its maximum. |
| `explore`, `explore-mode`, `pickup`, `stairs\|up` | Press the explore key, the mode key, the pickup key or a stairs key. |
| `keys`, `expect-keys\|text`, `growth\|dx\|dz`, `hooks` | Log the key guide or fail unless it contains the text, log the growth text of a tile, or fail when a Harmony hook did not apply. |
| `system-menu` | Open the game's Esc menu and unfold Ham > Auto Explore & Work in it. Fails when the entry is missing. |
| `menu-pop\|label`, `menu-click\|text` | After `system-menu`: unfold the submenu with this label, such as another Ham mod's, or press the entry whose label starts with the text, in any submenu. |
| `expect-ui\|text` | Fail unless the line about the interface contains the text: `menu=open` or `closed`, `top=<type of the top window>` and `key-dialog=open` or `closed` for Ham Auto's own key dialog. |
| `held\|LeftShift,LeftControl`, `held\|off`, `tap\|LeftShift` | Take modifier keys as held, or press and release a key in Ham Auto's key dialog. A test window gets letter keys from the `key` step and does not get the state of Shift, Ctrl and Alt. |
| `stop`, `disarm` | Request a stop as a click or Esc does, or release the simulated hold key. |
| `config\|name\|value` | Change a setting for the run by its key in the config file, such as `Explore.Fight`. The short names `range`, `stamina`, `protect` and `danger` also work. |
| `state`, `expect\|text` | Log the job state (`running repeat`, `running area`, `running explore` or `idle last=<reason>`), or fail unless it contains the text. |
| `status`, `expect-status\|text` | Log the cue beside the pointer or the line on the progress gauge, whichever is on screen, or fail unless it contains the text. |
| `aim\|dx`, `aim\|off` | Point at a tile of the site with the repeat armed, as the pointer and the hold key do, so the cue and the marked targets show. `off` ends it. |
| `ui-dump` | Log where the game draws its act hints at the pointer and its progress gauge, with fonts and sizes. The cues of the mod are laid out from these, so compare after a game update. |
| `summary`, `expect-summary\|text` | Log the line the last job left when it stopped, or fail unless it contains the text. The screen shows that line for a few seconds only. |

Run the scenarios with `-ExtraMod HamAuto -OnlyRepoMods`.

| Scenario | Coverage |
|---|---|
| `ham-auto.txt` | One wall mined without the hold key, a site mined to the end with it, walls built by the player left standing, a stop request, the stop at low stamina and a row of plants harvested within a short range |
| `ham-auto-area.txt` | The hooks and the key guide, a mining area with a protected row, the same area with protection off, an area without targets, plowing a rectangle, sowing until the seeds run out, harvesting an area by hand, the growth text and the settings menu |
| `ham-auto-explore.txt` | Pickup off and on, a container, exploring a ring of fog, a fight, the stop for an enemy with fighting off, resting at low health, the stop at very low health, the stairs key without stairs and the mode key |
| `ham-auto-keys.txt` | The settings in the Esc menu, the key dialog with its two buttons, a combination with Shift, Cancel keeping the key, a held key taking a modifier, and a plain key |
| `ham-menu.txt` | The Ham submenu with every mod in it: run with `-ExtraMod HamAuto,HamSmartAbilities,HamImproveAbilityWindow -OnlyRepoMods`. The switches of Ham Smart Crafting, the ability window opened from the menu and its key changed in the key dialog, and Elin Kit opened from the menu. In some runs the test window gets none of the key messages of the `key` step, and every step after a key dialog fails; run it again |

## Run only the mods of this repository

The isolated player loads every Workshop mod the installed game subscribes to, because Workshop packages come from the Steam folder. `UiShots.ps1 -OnlyRepoMods` switches them off: the player copy gets its own `loadorder.txt` that disables every Workshop package, and local packages other than the game's built-in ones are not linked. Elin Kit and the `-ExtraMod` mods still load. `-KeepMod <packageId>` keeps Workshop packages on, by default the Korean language mod. The installed game's `loadorder.txt` is not changed. Use this for a mod that other installed mods would interfere with, such as Ham Auto beside the Workshop automation mods.

A save that used the disabled mods shows the game's missing-mod warning on load. The harness dismisses it.

## Play a build by hand

`scripts/qa/Play.ps1` opens the isolated player in a normal window and leaves it open, so a build can be tried by hand while the installed game keeps running with its own mods and save.

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamAuto
pwsh scripts/qa/Play.ps1
```

It loads Elin Kit and every mod under `mods/` that has a built DLL in `scripts/out/`, and prints the list. In a worktree, a mod this checkout has not built is taken from the main checkout, so the window also holds the mods other branches are working on; the developer wants all of their mods on in a hand test. `-AlsoFrom <checkout>` names other checkouts to take from, and `-OnlyExtra -ExtraMod <Name>` loads only Elin Kit and the named mods. A mod without a built DLL is skipped with a warning. `-KeepLocal` lists installed local packages that stay on, by default `HamRainGuard`: two hand tests on a save in heavy rain ended in Unity's rain splash crash (`ParticleSystem.Emit` from `GameUpdater.Update100ms`) before that package was kept.

It runs on a copy of the save, with only the mods of this repository unless `-AllMods` is given, and in a window even when the game is set to full screen. `-Setup <file>` runs a step file after the save loads, for example `zone|` to enter the base. The `stay` step then ends the script and keeps the window open. Close the window to end the session; the script detaches the links and removes the copies. Saving in that window writes to the copy only.

## Limits and screenshot review

- Synthetic mouse messages reach IMGUI but do not move `Input.mousePosition`. Verify physical hover, tile hit testing, map drop targets, clicks through to game windows, and the transition between docks and the viewport in a live game. `act` supplies a tile directly.
- Korean IME composition in search fields, other PCs and mod sets, and systems missing the icon font require separate checks.
- Unity skips rendering and `OnGUI` in a hidden window. `UiShots.ps1` places its window off-screen without focus. `Verify.ps1` runs hidden and its captures can be black.
- The isolated player loads other installed mods unless `-OnlyRepoMods` is given. Check the source of red error banners, including unrelated patch failures and rejected user-folder copies. Inspect glyphs, thumbnails, clipping, overlap, selection and hover colors, and popup placement.
- Compare the status bar with the text after `=>` in `ui.log`. The script returns a nonzero exit code on `ERROR` or `FAILED`. Report manual checks separately from automated results.

## Cleanup and known behavior

An active QA folder contains junctions and hard links into the game installation. The harness detaches junctions on exit. After an interrupted run, use `Clear-QaRun <folder>` from `scripts/qa/QaCommon.ps1`. It warns and skips cleanup when links remain. Removing a hard link leaves the game file intact.

- The interface suite actually crafts a workbench. On first craft, the tutorial fairy can interrupt. The harness closes that dialog and retries. `Tutorial dialogue ended by the test` and `retry 1` are expected when the run ends in `PASS`.
- If the save lists an unavailable mod (such as the old package ID `local.elin.devtools`), Modding Kit shows a missing-mod confirmation after loading. It blocks cloning. Both harnesses dismiss that dialog as the player would by continuing and log `Missing-mod warning dismissed`. Other dialogs remain open.
- `cheats.txt` increases fame, which can trigger a first-time tutorial. An open dialogue can postpone travel. The scenario uses `end-drama` before reload. `DRAMA ended by the test` is expected.
- A run depends on the state of the installed game, because the player starts from a copy of its newest save and of its `BepInEx/config`. `Verify.ps1` fails with `지역에 진입한 뒤 사용할 수 있습니다` when the newest save stands on the world map. `ability-window.txt` reports two errors at `expect|tab=attack` and `expect|tab=all` when the installed game last showed another tab (`Tab` in `ham.elin.improveabilitywindow.cfg`), and `ham-auto-keys.txt` expects the default keys of Ham Auto Explore & Work.
- Runs made while someone plays the installed game on the same PC are not reliable. On 2026-12-06 one build passed and failed the same scenario in turn, at different steps: the `key|vk` steps of `ham-menu.txt` and `languages.txt` were not taken, and a job in `ham-auto.txt` lost its act (`Failed at …: TaskMine`, `다른 행동을 시작했다`). A build of the commit before showed the key failures as well. Before you read such a failure as a regression, run the scenario again, and run it from a build of the previous commit: `git archive` that commit into a scratch folder, build there with `-Version`, and start `UiShots.ps1` from that folder.
- An unfocused test window does not advance turns on its own. The interface suite uses `capture|1` to exercise the `AllowActionInput` path that advances a pending AI turn while the editor owns input.
- To test the version warning, run `pwsh scripts/Build.ps1 -OutputPath scripts/out/mismatch/ElinDevTools.dll -TestMvid 00000000-0000-0000-0000-000000000001` and pass the resulting DLL to `UiShots.ps1 -Dll`. Keep the mismatch build out of the game installation.
