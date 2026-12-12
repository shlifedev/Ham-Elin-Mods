# Changelog

Player-facing changes to Elin Kit, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 2.1

### Scenarios
- Load external JSON scenario presets from `ElinDevTools/scenarios/` (with `scenarios/repo/` marked read-only), grouped by mod with scope checks (`[Flat]`, `[Base]`, `[Local]`), localized `EN`/`KR` labels with English fallback, one-click run and folder reload buttons, relative `(Dx, Dz)` step offsets, travel waiting for the flat test map, batched execution with no `run-*.json` output for setup presets, and generic write-gated `scenario.*` layout and supply commands.

### Workshop
- Updated the Workshop thumbnail with an emerald double frame, radial highlight, and a pixel-art dev wombat mascot perched on the editor preview card.

### Fixes
- The kit's text was checked again in every language other than Korean and corrected: wrong words, labels that said something else than the button does, and brackets and spaces lost inside sentences.
- The four mode buttons of the picture comparison follow the game's language. They stayed Korean before.
- Test copies of saves work again on the game's nightly branch (EA 23.365), where a change to the game's online functions had turned them off.
- **Invest in a shop once** keeps working on the game's nightly build (EA 23.364), which changed the method the command used to give the investment experience.
- The rule switches **All recipes**, **Reveal map** and **Auto identify** stayed on while the next save was loading from Esc → Load, so that save learned every recipe or had its map revealed. They now turn off the moment the world closes.
- A save copy lost its mark in the game's load list after its first save and looked the same as the original. The mark is written again on every save, and it follows the game's language, as the name of the flat test map does.
- With a save copy open, restoring a backup of another save from the game's load menu mixed the backup into the newer files, and loading a save from an older game version skipped its automatic backup. Both work as in the plain game. Only the copy's own slot stays protected.
- Enter or a click outside a text field ends typing, and closing the editor or a list hands the keyboard back. The editor could keep the keyboard after a field was gone, which blocked the keys of other mods.
- Delete reported success for companions and base residents, which the game does not remove. It now says so.
- The policy switch follows the game's rules: policies that exclude each other, tax-free land in three bases at most, and faction-wide policies that change in every base at once.
- Completing an escort request lets the escorted character go, as the game does.
- Changing the player's race keeps the light and tool belt slots in their place and refreshes the equipment bar.
- Guild contribution no longer promises an automatic promotion. You are promoted by talking to the guild master.
- **+** on a negative attribute or skill steps up instead of showing an error.
- Casting for the player without enough MP is refused with the amounts. It could open the game's warning, report a refusal and still cast.
- Dropping an item at your feet from Bags and equipment keeps the bag you were looking at.
- An item the game never lets you put down, such as a punish ball, cannot be moved out of its carrier's bags.
- Adding base experience while the policy that stops growth is active says why nothing changes.
- Character pictures in tables were rebuilt on every draw, which cost memory with mods that add their own character sprites.
- A tool window that fails every time it is drawn is closed after a few tries. It used to blank the editor and come back after a restart.
- Selecting a character with a negative attribute in the Inspector changed it to 0 in the save.
- Many action names and result lines showed garbled text in languages other than Korean, such as "Strength and strength." for changing a faction relation.
- Remove from favorites and the favorites hint showed wrong text in every language other than Korean.
- Quick value buttons in number rows are hidden rather than cut off in narrow docks.

### Guide
- A short guide in the game shows how to open the kit, spawn, edit and paint, and how your save stays safe, each with a clip. Press **Esc**, open **Ham** and choose **Ham Guide**. It follows the game's language in English, Korean, Japanese and Chinese, and the menu at its top right picks another. With other Ham mods that bring a guide, the window first shows every guide as a card.

### Settings
- The shortcut can be changed in the settings window of the Ham mods: press **Esc**, open **Ham** and choose its first entry, then **Elin Kit** on the left. The page also has a button that opens the kit. The setting in **Settings → Input** is still there.

### Esc menu
- Elin Kit moved into **Ham**, a submenu of the Esc menu that Ham mods share: **Esc → Ham → Elin Kit**.

### Cheats
- Cheats are grouped by category under **Workspace → Cheats** in the Tools tree. Click Cheats to see every category, or one category to see only that one.
- **Medals**: collect the hidden medals of the current map, or of every zone you have visited. A list shows the zones that still hide medals, with a button to travel there.
- **Rule switches**: the game's developer options for invulnerability, weight limits, instant crafting, all recipes, building restrictions, returning from anywhere, encounters, recruitment and marriage, map reveal and more, with presets for building, exploring and relationships. A toolbar badge shows how many are on. They turn off when you load another save.
- **Player**: refill survival needs, cure ether disease and mutations, and set karma, fame and feat points.
- **Companions**: heal every companion or revive fallen ones without the wait or cost.
- **Combat**: a damage meter with a summonable training dummy, showing total, per-turn average, peak and last damage.
- **Map and time**: wait in place for 10 or 100 turns.
- **Debug logs**: show the game's combat AI and dice logs in the console.

### Map editing
- **Terrain height** tool with build mode rules: hold on the map to flatten, raise or lower the ground in a round brush. Its mode and brush radius are in the new **Terrain height** tab next to Assets.

### Tools panel
- The Tools panel is organized by what you want to do: pick Home, Items, Characters, Map, World, Base, Display or Data on the left to list its pages with a short description of each. **All** keeps the former tree, and search still finds any page or action.
- **Page views**: Home & residents, Quests, Shops, Factions & faith, Bags & equipment, Feats & conditions and Spells show a view of their own in the Inspector, which takes the page name as its title. The command forms are one click away.
- **Windows**: open any page in its own window from its row, the right-click menu or the page view, and keep several open while you work. Press Esc to close a window you clicked.
- Favorites moved from the top of the tree to their own category, the first on the left. Cheats are now under **Home → Cheats**.

### Dedicated windows
- **Base management**: base level, ranking and experience, money, food and knowledge with steppers, a sortable resident table, policies with Admin Points, and research. Away from home it offers to travel to each of your bases.
- **Quest journal**: running quests by type with search and details, the zone's request board with accept buttons, and the game's quest list.
- **Shops and economy**: the zone's merchants with their stock as a table or grid, restock and invest buttons, and the zone's development.
- **Factions and guilds**: every faction with its relation bar and guild rank and contribution, adjustable on the selected row.
- **Faith**: your god, piety and prayer state, and a card for each god with a Convert button that asks first.
- **Bags and equipment**: the player's, a character's or a tile's items as a grid, containers you can open, an equipment strip, and move, equip and drop actions.
- **Feats and conditions**: a character's feats, attributes, skills and conditions with search, steppers and a duration slider.
- **Spells and abilities**: a spellbook with refill, cast, cooldown and grant or revoke controls for the player or the selected character.

### Tools tree
- **Favorites** are always at the top of the Tools tree. Hover a page or action and click the star at the end of its row, or right-click the row, to add or remove it. Right-click a favorite to move it up or down.

## 2.0

- Visual editor that opens inside Elin, replacing the form-based 1.0: asset browser, map tools, Inspector, Hierarchy, save sandbox, scenarios, game data tables and console.
