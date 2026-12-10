# Changelog

Player-facing changes to Ham Smart Crafting, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 1.0

### Guide
- Shortened and tightened the in-game guide pages in English, Korean, Japanese, Simplified Chinese, and Traditional Chinese into a plainer, more direct tone, and adjusted preview clip display widths (included since 1.0.11; re-published to replace the generic change note, with no code changes).
- A guide in the game shows how to use Smart Craft and the stamina warnings, each with a short clip. Press **Esc**, open **Ham** and choose **Ham Guide**. It follows the game's language in English, Korean, Japanese and Chinese, and the menu at its top right picks another. When another Ham mod you have brings a guide, the window lists every guide and the menu at its top left switches between them.

### Settings
- The switches moved into the settings window of the Ham mods, which looks like the game's settings. Press **Esc**, open **Ham** and choose its first entry, then **Smart Crafting** on the left. The submenu **Ham > Smart Crafting** is gone.
- The switches of the mod are in the game's Esc menu under **Ham > Smart Crafting**: craftable first, the question before a batch that could kill the character, and stopping processing before stamina runs out.

### Fixes
- After the mod is removed, a hot bar slot that held Smart Craft becomes a Quick Craft slot. Before, that slot showed **???** and made the character hurt itself when pressed. A save gets the fix the next time you save it with this version, so load and save once before you remove the mod.
- **Craft** checks the station the window really uses. After a search that found nothing and a click on another station, a recipe could be crafted at a station with no path to it.
- A search or a sidebar row kept from the last time no longer opens an empty window, in which **Craft** did nothing.
- Among the stations that make a recipe, one that has run out of fuel gives way to one that still has some.
- Stations that only work when installed, such as the incubator in your own base, are listed under **Processors**.
- Processing does not start its first round either when that round could bring stamina below zero. Before, only the repetition stopped, so one round could still cost HP.
- When a failed dish sets a station on fire away from your character, the log names the station. A station that was destroyed refuses to craft and says so, instead of doing nothing.
- Typing in the search box does less work on maps with many recipes.

### Smart Craft
- Updated the Workshop thumbnail with a red double frame, radial highlight, and a pixel-art pink hamster-beaver crafter mascot above the crafting windows.
- New ability **Smart Craft**, always known, next to Quick Craft. It opens one window with the recipes of every crafting station on the current map, plus the ones you can make by hand.
- Its icon is the Quick Craft hammer on a red stone, so you can tell the two apart in the list and on the hot bar.
- You craft at a station from where you stand, as long as you could walk to it. Stations you carry and that work from the bag count too.
- A sidebar lists every station and category with its picture. Stations that are not on the map, or that you cannot walk to, stay listed in red, so you can see what is missing.
- Star a station or category to keep it under **Favorites** at the top of the sidebar.
- Sawmills, looms and other processing stations open the game's own processing window from the same sidebar, so you can switch between them without walking.
- **Craftable first** moves the recipes you can make right now to the top and groups the rest under **Cannot craft**.
- Search recipes by product or ingredient name.
- Click a missing ingredient to jump to its recipe, then go back with one click.

### Stamina warnings
- Every crafting window shows your stamina and warns when the chosen quantity would drain it and cost HP, or could kill the character from overwork.
- **Safe** sets the largest quantity that keeps stamina at zero or above.
- A batch that could kill the character asks for confirmation first.
- Repeated processing at a sawmill, loom and similar stations stops before stamina goes below zero.
