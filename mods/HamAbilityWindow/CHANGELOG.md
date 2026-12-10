# Changelog

Player-facing changes to Ham Ability Window+, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 1.0

### Workshop
- Updated the Workshop thumbnail with an arcane blue double frame, radial highlight, and a wizard-hat hamster peering behind the ability window.

### Guide
- Shortened and tightened the in-game guide text in English, Korean, Japanese, Simplified Chinese, and Traditional Chinese into a plainer, more direct tone, and adjusted the preview clip display width (included since 1.0.10; re-published to replace the generic change note, with no code changes).
- A short guide in the game shows how to open the window, look up and use an ability and put it on the hot bar, with a clip of it at work. Press **Esc**, open **Ham** and choose **Ham Guide**. It follows the game's language in English, Korean, Japanese and Chinese, and the menu at its top right picks another. With the guides of other Ham mods, it shows them all as cards.

### Settings
- The key is changed in the settings window of the Ham mods, which looks like the game's settings. Press **Esc**, open **Ham** and choose its first entry, then **Ability Window+** on the left. **Open the ability window** stands in **Ham** itself now, and the submenu **Ham > Ability Window+** is gone.
- The game's Esc menu has **Ham > Ability Window+**: open the window from there, or change its key. The key can be a combination such as **Shift+K**.

### Fixes
- After **Enter** or **Esc** in the search box, the keys of the window work again at once: the arrow keys, **Enter**, **1** to **9**, **F**, **K** and **Esc**. Before, they did nothing until you clicked somewhere.
- **Esc** in the search box keeps what you typed. Press **Esc** again to close the window.
- **Up** and **Down** in the Icons view no longer skip the short row at the end of a group.
- The keys of the window answer only when pressed alone, so **Alt+Enter** no longer uses the selected ability.
- The gold key numbers on the cards follow the hot bar when you turn its page.
- The window no longer opens while you hold an ability picked up from the game's ability list. A click in the window used to drop it with a beep.
- An ability whose description cannot be written no longer leaves the list empty.

### Ability window
- Press **K** to open a window in the middle of the screen with every spell and ability your character knows. Press **K** or **Esc** to close it.
- Each ability is a card with a large icon, its name and its cost. The cost turns red when you lack the MP or SP, and a spell shows how many casts are left.
- A slider sets the icon size, from small cards that fit many abilities to large ones.
- The window stays quick with hundreds of abilities.
- The selected ability shows its level, cost and remaining casts in large figures, with the game's own description below.
- Use an ability with **Enter**, a double-click, a right-click or the **Use** button.
- Tabs for the game's categories and your favorites, each with the number of abilities in it.
- A list view with level, cost, remaining casts and source in columns you can sort.
- Search by name.

### Hot bar and favorites
- Drag an ability out of the window onto a slot of the game, as you do from the game's own ability list: the hot bar at the bottom, your inventory, or a hot bar you added. The window fades while you drag and the game marks the slots that take it.
- Press **1** to **9** to put the selected ability on that hot bar slot, and the same key again to take it off. Cards show the key of abilities that are on the bar.
- Press **F** to mark a favorite. Favorites are shared with the game's ability list.

### Abilities from mods
- An ability added by a mod carries a colored tag with the mod's initials, and the window names the mod.
- Mod abilities are grouped by mod, have their own **Mod** tab, and can be found by typing the mod's title.
