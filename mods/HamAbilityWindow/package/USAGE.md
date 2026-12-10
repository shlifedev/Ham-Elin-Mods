# Using Ham Ability Window+

Press **K** on the map to open a window in the middle of the screen with every spell and ability your character knows. Look one up, use it, or drag it onto the hot bar from there. Press **K** or **Esc** to close it.

The window opens when no other window, dialog or build mode is in the way. The game's own ability list in the corner keeps working as before. While you hold an ability picked up from that list, the window waits: place the ability or drop it with a right-click first.

The mod supports English, Japanese, Simplified and Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian, Turkish and Vietnamese, and follows the game language. Other language packs see English. The reference game version is EA 23.362 Patch 1.

## The window

| Part | What it shows |
|---|---|
| Top line | The number of spells, abilities and mod abilities you know, and your current MP and SP. |
| Search box | Click it and type a name to filter. The title of a mod works too. **Enter** or **Esc** ends the typing and keeps the filter; the keys of the window then work on the list again. |
| **Icons** / **List** | Two ways to show the abilities. The window remembers your choice. |
| Size slider | In the Icons view, between the search box and the buttons. Drag it to make the icons smaller, for more cards on screen, or larger. The window remembers the size. |
| Tabs | The game's categories with the number of abilities in each, your favorites (★), and **Mod** when you know abilities from mods. The window remembers the tab. |
| Cards (Icons) | One card per ability: its icon, name and cost. Spells first, then abilities, then one group per mod. |
| Rows (List) | One row per ability with level, cost, remaining casts, source and hot bar key. Click a column title to sort by it; click again to reverse. |
| Detail panel | The selected ability: icon, name, kind and source, then level, cost and remaining casts in large figures, the game's own description and the **Use** button. |

What a card tells you at a glance:

| Mark | Meaning |
|---|---|
| Cost in blue or amber | MP or SP the ability costs. |
| Cost in red | You have less MP or SP than it costs right now. |
| Number at the bottom right of the icon | Casts left of a spell. It turns red and the icon darkens at zero. |
| Gold square with a number | The ability is on that slot of the hot bar page in view. Turn the page of the hot bar and the numbers follow. |
| ★ | The ability is a favorite. |
| Colored tag with two letters | The ability comes from a mod. The letters are the mod's initials. |

The window lists the same abilities, in the same order, as the game's ability list. If you hide used-up spells there, they are hidden here too.

## Using an ability

Select an ability with a click or the arrow keys, then press **Enter** or the **Use** button. A double-click or a right-click on the ability uses it directly.

The window closes and the ability works as it does from the game's ability list. One that acts on your character runs at once. One that needs a target is held ready: click the target on the map.

When your character is busy with another action, the window stays open and says the ability cannot be used now.

## Placing an ability

Drag a card or a row out of the window and release it on a slot of the game, as you place an ability from the game's own ability list:

- a slot of the hot bar at the bottom of the screen,
- a slot of your character's inventory,
- a slot of a hot bar you added yourself.

While you drag, the window fades so you can see what lies under it, the icon follows the pointer, and the game marks the slots that take an ability. Release on a marked slot to place it. An empty slot or one that holds another ability takes it; a slot with a tool or another item does not. Release anywhere else, right-click or press **Esc** to give the drag up.

You can also select an ability and press a number key, **1** to **9**, to put it on that slot of the hot bar at the bottom. Press the same key again to take it off.

The window has no slots of its own. Everything you place sits in the game's slots, and you move or remove it there as usual.

## Favorites

Press **F** or the ☆ button to mark the selected ability as a favorite. Favorites are the game's own: the ★ tab here and the ★ tab of the game's ability list show the same abilities.

## Abilities from mods

The window tells you which mod an ability comes from.

- On its card, a colored tag carries the mod's initials. Each mod gets its own color.
- In the Icons view, mod abilities sit below the game's, in one group per mod with the mod's name.
- The detail panel and the **Source** column of the List view name the mod. Abilities of the game itself show **Elin**.
- The **Mod** tab lists only abilities from mods, and the search box finds a mod by its title.

An ability counts as a mod's when the mod added it, or when the mod runs a game ability with code of its own. A game ability whose numbers or text a mod only changes still shows **Elin**.

## Keys

| Key | Action |
|---|---|
| **K** | Open or close the window. |
| **Esc** | Close the window. While you type in the search box, leave the box first; during a drag, give the drag up. |
| Arrow keys | Move the selection. **Up** and **Down** go to the row above or below. |
| **Enter** | Use the selected ability. |
| Drag | Carry an ability to a slot of the game: the hot bar, your inventory or a hot bar you added. |
| **1**–**9**, **0** | Put the selected ability on that hot bar slot, or take it off. |
| **F** | Add the selected ability to the favorites, or remove it. |
| **Page Up** / **Page Down** | Previous or next tab. |
| Right-click | On an ability: use it. During a drag: give it up. Elsewhere: leave the search box if you are typing in it; otherwise close the window, if **right-click closes windows** is on in the game's options. |

While you type in the search box, the keys go into the box. Press **Enter** or **Esc** to hand them back to the list.

**Enter**, the arrow keys, the number keys, **F**, **Page Up** and **Page Down** answer when you press them alone. With **Shift**, **Ctrl** or **Alt** held they do nothing, so **Alt+Enter** does not use an ability.

## Guide

Press **Esc**, open **Ham** and choose **Ham Guide**. A short page explains the window, with a clip of it at work. It shows the game's language: English, Korean, Japanese, Simplified or Traditional Chinese, and English for the other languages. The menu at the top right of the window picks another language for the guides of every Ham mod. When another Ham mod you have brings a guide too, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

## Settings

Press **Esc** and open **Ham**, a submenu that Ham mods share. **Open the ability window** opens the window without the key. The first entry of **Ham** opens the settings window of the Ham mods, which looks like the guide of the Ham mods: choose **Ability Window+** on the left, click the button beside **Open the ability window** under **Key** and press the new key, alone or with Shift, Ctrl or Alt held. The dialog has a button that clears the key and one that cancels. The button at the bottom of the window puts the key back to **K**.

The same key and the rest are in `BepInEx/config/ham.elin.improveabilitywindow.cfg`:

| Setting | Effect |
|---|---|
| `ToggleKey` | The key that opens and closes the window. `K` by default. A combination such as `K + LeftShift` works too. |
| `View` | `grid` (Icons) or `list`. The buttons in the window change it. |
| `Tab` | The tab the window opens with. The tabs in the window change it. |
| `IconSize` | The icon size of the cards, 36 to 96. The slider in the window changes it. |

If another mod already uses **K**, change the key in the settings window or the key of the other mod. The key answers only while exactly its modifiers are held, so **K** does nothing while Shift is down.

## Removing the mod

You can remove the mod at any time. It stores nothing in your saves. Hot bar slots and favorites you set through the window are the game's own and stay as they are.
