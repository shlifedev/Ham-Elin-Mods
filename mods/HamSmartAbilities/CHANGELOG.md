# Changelog

Player-facing changes to Ham Smart Crafting, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 1.0

### Settings
- The switches moved into the settings window of the Ham mods, which looks like the game's settings. Press **Esc**, open **Ham** and choose its first entry, then **Smart Crafting** on the left. The submenus **Ham > Smart Crafting** and **Ham > Smart Training** are gone.

### Fixes
- After the mod is removed, a hot bar slot that held Smart Craft or Smart Training becomes a Quick Craft slot. Before, that slot showed **???** and made the character hurt itself when pressed. A save gets the fix the next time you save it with this version, so load and save once before you remove the mod.
- **Craft** checks the station the window really uses. After a search that found nothing and a click on another station, a recipe could be crafted at a station with no path to it.
- A search or a sidebar row kept from the last time no longer opens an empty window, in which **Craft** did nothing.
- Among the stations that make a recipe, one that has run out of fuel gives way to one that still has some.
- Stations that only work when installed, such as the incubator in your own base, are listed under **Processors**.
- Processing does not start its first round either when that round could bring stamina below zero. Before, only the repetition stopped, so one round could still cost HP.
- When a failed dish sets a station on fire away from your character, the log names the station. A station that was destroyed refuses to craft and says so, instead of doing nothing.
- Typing in the search box does less work on maps with many recipes.

### Smart Training
- New ability **Smart Training**, always known, next to Quick Craft. It opens a window that lists every kind of trainer on the left and the skills of the selected trainer in the middle.
- A trainer teaches you from any map once you have a contract. Talk to a trainer of that kind once, choose **I want to learn from you anywhere.** and pay 20 platinum coins or 10,000 orens.
- Until then the window shows the trainer's skills faded and tells you which town to visit. On a map that has the trainer, **Go to the trainer** walks your character there.
- Learning and training cost platinum coins, exactly as at the trainer. Guild trainers teach guild members only.
- Its icon is a book on a green stone.
- **Ham > Smart Training > Require a contract with the trainer** in the Esc menu switches the contract off, so every trainer teaches at once.

### Settings
- The switches of the mod are in the game's Esc menu under **Ham > Smart Crafting**: craftable first, the question before a batch that could kill the character, and stopping processing before stamina runs out.

### Smart Craft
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
