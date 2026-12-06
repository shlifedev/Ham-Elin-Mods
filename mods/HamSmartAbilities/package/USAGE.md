# Using Ham Smart Crafting

The mod adds two abilities. Your character always knows them. Find them in the ability list next to **Quick Craft** and use them like any other ability, or drag them to the hot bar. Like Quick Craft, they work on local maps and not on the world map.

| Ability | Icon | What it opens |
|---|---|---|
| **Smart Craft** | The Quick Craft hammer on a red stone | One crafting window for every station on the map. Most of this guide is about it. |
| **Smart Training** | A book on a green stone | One training window for every trainer you have a contract with. See [Smart Training](#smart-training). |

The mod supports English, Japanese, Simplified and Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian, Turkish and Vietnamese, and follows the game language. Other language packs see English. The reference game version is EA 23.362 Patch 1.

## The window

Smart Craft opens the game's crafting window with one extra panel on the left.

| Part | What it does |
|---|---|
| Sidebar | **All**, every crafting station, every processing station and every category of the current map, each with a small picture: the station itself, or a product of the category. Click a row to show its recipes. Click the star left of a row to keep it under **Favorites** at the top. |
| Recipe list | The recipes of the selected row. Each recipe names the station that makes it. |
| Product panel | The game's own panel: ingredients, quantity and the **Craft** button, plus the station line and the stamina warning. |

Type in the search box to filter recipes by product or ingredient name.

**Craftable first**, above the list, moves the recipes you can make right now to the top. The others stay visible under **Cannot craft**. Clear the box to list everything in the game's order.

## Favorites

Every station and category row has a faint star on its left. Click it to add the row to **Favorites**, a group at the top of the sidebar, and click it again to remove it. A favorite row works like the original: a crafting station or category shows its recipes, and a processing station opens its window.

Favorites are shared by all your saves. On a map that has neither the station nor a recipe for it, a starred station is not listed, and it returns on the maps that do.

## Stations

You craft from where you stand. The mod uses a station when your character could walk to it, however far away it is. The sidebar shows the walking distance in tiles. When the map has several stations that make a recipe, the nearest one you can reach is used. A station that has run out of fuel gives way to a farther one that still has some.

| Sidebar status | Meaning |
|---|---|
| a number of tiles | The station is on this map and you can walk to it. |
| **Inventory** | You carry the station and it works from the bag. |
| **No path** (red) | The station is on this map, but something blocks the way, such as walls or water. Its recipes are listed and cannot be crafted. |
| **None** (red) | You know recipes for this station, but the map has none. |

Ingredients come from the same places as in the game's crafting window, including containers when **Use Stocked Ingredients** is on.

A failed dish can set its station on fire, as it does in the game. When that happens at a station away from your character, the log names the station in red, because you may not see the fire. A station that was destroyed since you opened the window refuses to craft.

## Processing stations

Sawmills, looms, stonecutters and similar stations do not have recipe lists. Click one under **Processors** to open the game's processing window for it. The sidebar stays beside that window, so you can move from one station to the next, or back to the recipes, without walking. Stations that only work when they are installed, such as the incubator in your own base, are listed there too.

## Missing ingredients

When an ingredient is missing and something on this map can make it, its slot shows a hammer. Click the hammer, or the empty slot, to jump to that recipe. If a processing station makes it, that station opens. **Back** at the top of the product panel returns to the recipe you came from.

## Stamina warnings

Crafting costs stamina once per item. When stamina is below zero, each further item costs HP, and a long batch can kill the character. The mod shows this before you start, in this window and in every other crafting window of the game.

- The product panel shows your current stamina.
- An orange line tells you from which item the batch starts to cost HP and how much damage to expect.
- A red line tells you at which item the character could die.
- **Safe** sets the largest quantity that keeps stamina at zero or above.
- Starting a batch that could kill the character asks for confirmation.
- At processing stations the game repeats until the ingredients run out. The mod does not start a round that could bring stamina below zero, the first one included, and says so in the log. The things stay in the slots of the window.

The forecast uses the worst case for feats that randomize stamina use, so the real cost can be lower.

## Smart Training

Smart Training opens the game's training list with one extra panel on the left. You learn and train skills there for platinum coins, at the same prices as at the trainer, without travelling to the trainer each time.

| Part | What it does |
|---|---|
| Sidebar | Every kind of trainer: Combat, Weapon, General, Craft, Labor, Mind and Stealth, and the trainers of the four guilds. Trainers you have a contract with come first. The others show the town where they live, or **This map** when one is on the map you are on. |
| Note | Under the name of the selected trainer: what you have to do before this trainer teaches you. |
| Skill list | The skills of the selected trainer with their price. Click a skill to learn it or to train it. Without a contract the skills are listed faded, so you can see what the trainer offers. |

### The contract

A trainer teaches you through this window only after you have made a contract. You do that once for each kind of trainer.

1. Go to the town the window names. Every kind of trainer lives in a fixed town: for example the Weapon Trainer in Mysilia and the Combat Trainer in Port Kapul.
2. On that map, select the trainer in the window and press **Go to the trainer**. Your character walks there. If walls or water block the way, the log says so.
3. Talk to the trainer and choose **I want to learn from you anywhere.**
4. Pay **20 platinum coins** or **10,000 orens**.

From then on that kind of trainer teaches you from any map, in every town and at home. The contract belongs to the save. Any trainer of the same kind makes the same contract, also one who lives in your own base.

Guild trainers teach guild members only, as in the game. Join the guild first, then make the contract with the trainer in the guild hall.

## Settings

Press **Esc**, open **Ham** and choose its first entry. The settings window of the Ham mods opens, which looks like the game's own settings. **Smart Crafting** on the left has two pages: **Smart Craft** with its three switches, all on by default, and **Smart Training** with the contract switch. A change applies at once, and the button under the window puts a page back to its defaults. **Ham** is a submenu that Ham mods share. The same switches and the list of favorites are in `BepInEx/config/ham.elin.smartabilities.cfg`.

| Setting | Effect |
|---|---|
| `CraftableFirst` | The state of the **Craftable first** box. |
| `ConfirmLethalCraft` | Ask before a batch that could kill the character. |
| `StopProcessingBeforeExhaustion` | Do not start or repeat processing that could bring stamina below zero. |
| `Favorites` | The starred sidebar rows. The stars in the window edit it. |
| `RequireTrainerContract` | **Require a contract with the trainer** on the **Smart Training** page. On by default. Switch it off and every trainer teaches at once, without a visit and without the fee. Guild trainers still teach members only. |

## Removing the mod

You can remove the mod at any time. Saves made with it still load, and the abilities disappear from the list. A hot bar slot that held Smart Craft or Smart Training becomes a **Quick Craft** slot, and turns back when you install the mod again. Skills you learned or trained stay. Your contracts stay in the save and count again when you install the mod again.

One case needs a step from you. A save that was last written with version 1.0.2 or older still holds the old kind of slot: without the mod it shows **???**, and pressing it makes your character hurt itself. Before you remove the mod, load that save with the current version and save it once, or take the abilities off the hot bar.
