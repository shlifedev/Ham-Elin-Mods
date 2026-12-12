# Using Elin Kit

Open **Esc → Ham → Elin Kit** while playing. **Ham** is a submenu that Ham mods share. The title and settings screens also have an **Elin Kit** button in the upper-right corner.

**Change the shortcut.** Press **Esc**, open **Ham** and choose its first entry: the settings window of the Ham mods opens. Choose **Elin Kit** on the left, click the button beside **Open Elin Kit** under **Shortcut** and press a key. Delete clears it and Esc cancels. A key that the game or another mod already uses is refused, and the button under the window gives the choice back to the kit, which takes **F9** or the next free key. The page also has a button that opens the kit. The same setting is in the game's **Settings → Input** under **Menu → Elin Kit**, which also works from the title screen, and **Data & diagnostics → Settings & mods → Change shortcut** opens it from inside the editor.

**Change the editor language.** Click the flag and language name immediately left of **×**. Each language appears under its native name. Your choice persists between sessions. Select **Follow game language** in the first row to restore automatic selection. Names supplied by Elin, such as items and regions, follow the game's language.

The editor supports English, Japanese, Simplified and Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian, Turkish and Vietnamese. Other custom language packs use English for the editor. The reference game version is EA 23.362 Patch 1.

## Guide

Press **Esc**, open **Ham** and choose **Ham Guide**. Two short pages, each with a clip, show how to open the kit, spawn, edit and paint, and how your save stays safe. The guide shows the game's language: English, Korean, Japanese, Simplified or Traditional Chinese, and English for the other languages. The menu at the top right of the window picks another language for the guides of every Ham mod. When another Ham mod you have brings a guide too, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

## Find and arrange panels

| Location | Controls |
|---|---|
| Top bar | Save protection status, dock visibility, UI scale and language |
| Bottom edge of the map | Play, select, place, paint, erase and terrain height tools, current brush, select player and focus camera |
| First left column | **Tools** with its categories and search, **Hierarchy** for characters, objects and inventory, **Cheats** for rule switches, player and party actions, combat, damage measurement, map and time tools, the test map, hidden medals and debug logs |
| Second left column | **Inspector** for the selected asset, character, item or tile. You can use the map with both columns open. |
| Bottom dock | **Assets**, **Terrain height**, **Console**, scenarios, game data, image comparison and frame times |

In the Tools panel, **Home → Cheats** holds one entry per cheat category. Click **Cheats** to see every category in the Inspector, or a category to see only that one. The arrow left of Cheats folds the categories away. The command forms of a category stay folded under **Command forms** at the bottom of its page; use them for values the buttons do not offer or to add scenario steps.

Tabs have tinted backgrounds and a blue line above the active tab. They wrap when the dock gets narrow. In Japanese, the left-hand *Cheats* tab is labeled チート.

Drag a tab title onto the map to make a floating window. To put the Inspector beside Tools, drag its title to the right edge of the Tools column and release over the highlighted second column. Dropping it on a tab strip adds it to that stack. Right-click a tab or use **▾** in the title bar to choose a dock directly.

Drag the divider between columns to change their relative widths. Drag the edge against the map to resize the entire dock. The tab context menu can stack the columns vertically or restore the side-by-side layout. Resize a floating window by its bottom-right corner. The layout persists across sessions. To restore the default, select **Data & diagnostics → Settings & mods → Reset dock layout**.

## Cheats and the flat test map

- **Cheats → Kill all except me…** displays the region and character count before asking for confirmation. It applies the game's death handling to every living character except the player, including allies and residents. Buildings and items stay in place. **Kill enemies only** uses hostility toward the player.
- **Go to flat test map** opens a fresh 41 × 41 dirt map from an ordinary region. **Return to start point** restores the region and tile you entered from. To preserve a building for later experiments, save a sandbox checkpoint while on the test map.
- The same tab can fully heal the player, add 10,000 orens, explore nearby, advance one hour, clear the weather and display a map summary. Save protection applies to buttons that change the save.
- **Rule switches** expose in-game developer options for invulnerability, weight limits, eating when full, instant crafting, all recipes, automatic identification, building restrictions, returning from anywhere, instant return, encounters, recruitment and marriage, unlimited interest and full map reveal. The building, exploration and relationship presets enable related switches together. Clicking a fully active preset turns off just its switches. Hover a switch to see what it changes.
- While switches are active, a yellow badge shows their count in the toolbar. Hover for the list or click to open Cheats. Switches are session-only. Loading a different save or returning from a clone to the original turns off switches enabled by Elin Kit, including invulnerability. They go off the moment the current world closes, before the next save is read.
- **Player** can improve hunger, sleepiness, stamina, bladder, hygiene and sanity, and cleanse ether disease and ether mutations. Drag labels or use −/+ to adjust karma, fame and feat points. Negative karma makes the player a criminal. Fame is capped at 5,000 without an adventurer's license. The first increase can trigger a tutorial.
- **Companions** can fully heal all traveling companions or revive fallen companions without the usual wait or cost. The header shows the number down.
- **Damage measurement** can summon an immobile hostile dummy near the selected tile or start measuring a selected character. During measurement the target survives and its HP refills every frame. The meter shows total damage, turns, average per turn, peak and last damage. Ending measurement records the result in the console. Multiple hits per frame count together, and damage above remaining HP is capped at that HP.
- **Map and time** can make the player wait in place for 10 or 100 turns. Enemies in view or attacks can interrupt the wait. The flat test map buttons are in the same category, and **Combat** holds damage measurement.
- **Medals.** Zones hide medals that you normally find by waiting on their tile. **Collect medals here** puts every hidden medal of the current map in your bag; the button shows how many are left. **Collect medals in all zones…** saves the game, takes the hidden medals out of the current map and the saved maps of every visited zone, puts them in your bag and saves again. Zones you have never visited have no map yet, so their medals appear on the next visit. **Find zones with medals** lists the zones that still hide medals with their counts; unvisited zones are dimmed and **Go** travels to a zone. User maps have no hidden medals.
- Enable combat AI or dice logging to show the game's debug output in the console. Ordinary game messages appear alongside it while enabled. Turn logging off when finished.
- Choose a wall or fence in **Assets → Walls** and drag across the map. **Wall alignment → Auto** connects straight segments and corners and reconnects neighbors when you erase. Select a direction in the Inspector to set an individual tile's orientation.

## Create and edit on the map

- **Items.** Double-click an item thumbnail in **Assets → Items** to add it to the bag. A single click equips the placement tool. Click a tile or drag the asset onto the map to place it. Set quantity, material, blessing and enhancement under **Spawn options** in the Inspector.
- **Characters.** Double-click a character in Assets to summon it beside the player, or select it and click a tile to summon it there.
- **Terrain.** Select a floor, wall or object and drag to paint. Erase removes the object first, then the wall if the tile has no object.
- **Terrain height.** The height tool, the last tool at the bottom of the map, follows the rules of the build mode terrain tool. Hold the left mouse button on the map to flatten, raise or lower the ground in a round brush every 0.1 seconds. Drag while holding to move the brush. Hold Shift to change one step at a time; with Flatten, Shift levels the brush to the center tile immediately. Picking the tool, or clicking its chip next to the tools, opens the **Terrain height** tab next to Assets in the bottom dock, where you choose the mode and a brush radius from 1 to 12. The tab can also apply a single step to the selected tile. The world map has no editable terrain.
- **Editing.** Use Select to inspect a character, item or tile. Click the same tile again to cycle through overlapping targets. Click or drag HP and MP bars. Drag a numeric label left or right (hold Shift for ×10), or use −/+. Choose race, job, material and status from illustrated lists.
- **Quick actions.** Right-click the map or a Hierarchy entry to teleport, walk, kill, recruit, delete or move an item into the bag.
- **Spells, conditions, effects and sounds.** Double-click an asset to use it on the current target, apply it or play it.
- **Weather, time and travel.** The corresponding Tools pages have weather buttons, time controls and a destination list at the top.

Right-click a slider to restore its default. Esc closes the popup first, then returns the active tool to Select. In a text field, Enter, Esc or a click outside the field ends typing and gives the keyboard back to the game.

## Play with the editor open

Keyboard movement and camera controls remain available over the map. Elin handles clicks on its own windows, including the bag, shortcut bar and dialogs. The active editor tool handles clicks on the map. Select **Play** (the gamepad icon at the bottom of the map) to send map clicks to the game as well.

## Protect your save

You can inspect an original save and preview display changes. On your first attempt to change save data, choose whether to create a copy or allow direct writes to the original for this session. After choosing, repeat the action.

In a copy, use **Save sandbox** to save or restore a checkpoint or return to the initial clone. To return to the original, load its slot through the game's load menu. The toolbar lock shows whether the original is read-only, writes to the original are allowed, or a sandbox copy is active.

The game's load list shows a copy with a mark in front of its name, **[Test]** in English, and the mark stays after every save. While a copy is open, the game cannot delete the copy's own slot. Other saves in the load menu behave as in the plain game: you can delete them, restore their backups and load them.

## Tools, scenarios and the console

The **Tools** panel has a category rail on its left: All, Favorites, Home, Items, Characters, Map, World, Base, Display and Data. Pick a category to list its pages with a short description of each; hover a row for the full text. **All** shows every page by group, as earlier versions did. Typing in the search field finds pages and actions by name in every category.

Click a page to open it in the Inspector. Run an action from its header using the arguments selected in its dropdowns, sliders and toggles. The checklist button adds a scenario step.

**Page views**: pages such as Home & residents, Quests, Shops, Factions & faith, Bags & equipment, Feats & conditions and Spells have a view of their own. Click the page and the Inspector shows that view, with the page name on its tab. **Command forms** in the strip above it shows the page's action forms instead, and **Page view** brings the view back. Clicking a character or item inside a view selects it in the Inspector; the back arrow on the Inspector tab returns to the page.

To keep a page open while you use the Inspector for something else, click the window button in that strip, hover a page in the Tools panel and click the button at the right edge of its row, or right-click the row and choose **Open in a window**. A window can be moved by its tab, resized from its lower right corner and docked from the arrow menu in its title bar. Close it with its ×, or click it and press Esc.

Some pages have a **dedicated window** that shows the whole state at once and acts on it directly. Clicking the page in the Tools panel opens it; the page's action forms stay in the Inspector for exact values and scenario steps.

| Window | Page | What it does |
|---|---|---|
| Base management | Base → Home & residents | Base level, experience and resources with steppers, residents, policies and research; travel to a base from anywhere |
| Quest journal | World → Quests & requests | Running quests with details, the request board with accept buttons, and the game's quest list |
| Shops and economy | Base → Economy & shops | Merchants of the zone, their stock, restock and invest, and the zone's development |
| Factions and guilds | World → Factions & guilds | Relation and guild contribution of every faction |
| Faith | World → Faith & gods | Your god, prayer and piety, and conversion to another god after a confirmation |
| Bags and equipment | Items → Inventory & equipment | Items of the player, a character or a tile; containers, equipment slots, move, equip and drop |
| Feats and conditions | Characters → Traits & status effects | Feats, attributes, skills and conditions of the selected character or the player |
| Spells and abilities | Characters → Spells & combat skills | Refill, cast, cooldowns and abilities of the selected character or the player |

Clicking a character or item in these windows selects it in the Inspector.

**Favorites** are the first category of the **Tools** panel. Hover a page or action and click the star at the right edge of its row, or right-click the row and choose **Add to favorites**. Click a filled star to remove it. Right-click a favorite to move it up or down. The star in a page header or action form does the same.

In the bottom scenario tab, turn on recording to capture actions from the browser, Inspector and map tools. Each step can check for expected text in its result. Runs produce `run-*.json` reports. Drop JSON presets under `ElinDevTools/scenarios/` (files under `scenarios/repo/` show as read-only) to list and launch reusable environments in one click, with optional `Relative` (`Dx`/`Dz`) offsets, scope checks (`field`, `base`, `local`), `EN`/`KR` titles and descriptions, fast setup execution without writing `run-*.json`, and write-gated `scenario.*` placement and supply commands (`scenario.field.clear` runs only inside the flat test map). The **Console** shows action history and game warnings and exceptions. Select a row to expand the full message and stack trace.

## Files, updates and builds

- The installed mod lives in `Package/ElinDevTools` under the game installation.
- On Windows, the game data directory is `%USERPROFILE%/AppData/LocalLow/Lafrontier/Elin`. Under its `ElinDevTools/` folder, `workspace.json` stores layouts, favorites and scenarios, `run-*.json` stores reports, and `captures/` stores comparison images.
- Shortcut preferences are in `BepInEx/config/local.elin.devtools.cfg`. If a chosen key later conflicts with another binding, open the editor from Esc and assign a new one.
- After a game update, check the startup build warning. Use **Data & diagnostics → Settings & mods → Run diagnostics** to identify mismatches. The developer procedure is in `scripts/docs/game-update.md`.
- With PowerShell 7 and the .NET SDK, run `pwsh scripts/Build.ps1 -Install` from the repository root to build and install. Restart a running game to load the replacement DLL. [Source and developer documentation](https://github.com/shlifedev/Ham-Elin-Mods)
- Icons use the Windows Segoe MDL2 Assets font. Buttons fall back to text when the font is unavailable.
- The development installation kept the previous 1.0.0 DLL in `%LOCALAPPDATA%\ElinDevTools\backup`.
