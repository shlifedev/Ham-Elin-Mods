# Changelog

Player-facing changes to Ham Auto Explore & Work, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 0.1

### Workshop
- Updated the Workshop thumbnail with a pink double frame and a pixel-art thinking pink beaver mascot on the full-screen map view.

### Performance
- Reduced redundant work during auto-explore scans (stops queueing deeper tiles once a target at the nearest distance is found, checks lockpicking skill once per scan, and exits ignore and pickup filters earlier; included since 0.1.12 with no behavior changes).
- Clamped the repeat preview scan to the map bounds and skipped unnecessary plant-family and harvest checks on non-matching tiles (included since 0.1.12).

### Fixes
- Fixed repeat harvesting missing fast adjacent acts (such as sickle seed reaping) or picking up the wrong ripeness state and uprooting stems when the first tick finishes synchronously inside `SetAIImmediate`.
- With **The stamina rule also ends fishing, watering, cleaning and music** switched off, fishing no longer stops at the stamina line. Before, the switch left watering, cleaning and music alone but still ended fishing.
- With **Include targets in places not seen yet** switched off, work in a marked area skips tiles the character has not seen. Before, the switch only held for repeating.
- When the mod turns itself off after repeated errors, it also stops regrowing fruit and no longer adds its growth line to plants.

### Guide
- Shortened and tightened the in-game guide pages in English, Korean, Japanese, Simplified Chinese, and Traditional Chinese into a plainer, more direct tone, and adjusted preview clip display widths (included since 0.1.12).
- A guide in the game explains every feature with a short clip of it at work. Press **Esc**, open **Ham** and choose **Ham Guide**. It follows the game's language in English, Korean, Japanese and Chinese, and the menu at its top right picks another.
- When another Ham mod you have brings a guide, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

### Settings
- The settings have a window of their own that looks like the game's settings. Press **Esc**, open **Ham** and choose its first entry. The Ham mods you have stand on the left with their pages, and the switches, limits and keys of a page are in the middle.
- A row that needs another switch is faded while that switch is off, and a button under the window puts a page back to its defaults.
- Every key can be changed on the **Keys** page. The keys that start something take a combination such as **Shift+L**, and the key dialog has buttons to clear the key and to cancel.
- The settings submenu in the Esc menu is gone. Everything that was in it is in the window.

### Fishing and animals
- Fishing you start is looked after: the character eats when hungry, puts things away at home when the catch gets too heavy, fights an attacker, and casts again at the same water. Fishing ends at the stamina limit.
- The stamina limit also ends watering, cleaning and playing music.
- Hold **Left Shift** while you shear or brush an animal, and the character goes round every animal in range: all that can be sheared, or all of your own that want brushing.

### Explore
- Exploring can also stop when mana runs low. The limit is on the **Explore** page of the settings and is off at first.
- A character with **Mana Body** lives on its mana once health is gone, so the health limit for exploring counts health and mana together, as the game's own rules for a critical wound do. A hit that lands on mana alone now counts as damage too.
- Exploring stops once for things you will want to decide yourself: a boss or an enemy far above your level, a legendary item it does not pick up, and a shrine that asks for a choice. A lock the character cannot open can stop it too. Each has a switch. Press **L** again to go on.
- The menu of an item in your bag has **Do not pick up while exploring**. The settings window shows the list and takes entries off.
- An item that would make the character overweight stays on the floor.
- A tired character goes on exploring but no longer gathers or mines.
- Containers you put down yourself are left alone, an item on stairs is picked up without taking the stairs, and your tent counts as home.
- Exploring no longer meditates a sleepy character to sleep, and no longer starts a fight again that the game's own tactics ended.
- After a meal the character takes back what it held, also a tool it had taken in hand from the bag.
- Press **L** to explore: the character walks to the nearest place it has not seen until the map is explored.
- On the way it picks up items, fights, opens containers, disarms traps, uses shrines, rests when hurt and eats when hungry. Each has its own switch.
- **Shift+L** switches gathering and vein mining while exploring, and **Ctrl+L** switches item pickup.
- **,** and **.** walk to the stairs down and up.
- Exploring can take the stairs down when a floor is done. This is off at first.

### Repeat
- Added a **Toggle with the key** option under **Repeat**: tap the repeat key to switch repeat on or off with a speech bubble notice and **Repeat ready** beside the pointer. Modifier keys such as **Left Shift** flip only on a tap by themselves, so combinations like **Shift+L** still work.
- Repeating a harvest that starts on a plowed field, or on a water crop in water, now stays inside the orthogonally connected field or water by default (**Stay within the connected field or water**).
- Added **Seed goal when reaping with a sickle** (0 turns it off): stops repeating once at least that many new seeds have been collected.
- Withered and living plants are no longer mixed during repeat harvesting.
- Hold **Left Shift** while you start mining or harvesting, and the character continues with the nearest target of the same kind: the same wall and material, or a plant of the same family, so any tree after a tree. A switch limits this to one species.
- While you hold the key and point at a target, a cue beside the pointer counts the targets the repeat would take, and they are marked on the map.
- The repeat reaches 30 tiles from the first target, up to 100 in the settings, and includes targets in places the character has not seen yet. A switch leaves those out.
- A target that fails is tried once more before the job ends.

### Areas
- When the seeds, tiles or fertilizer in hand run out, the character takes the next stack of the same kind from the bag and goes on. Stacks marked as important stay.
- Seeds in an area without a plowed tile are sown on soil and on water, so trees and water crops can be sown by area.
- Fertilizer goes only on tiles where something grows that has none yet.
- A floor or a block is no longer placed over a plowed field you are protecting.
- Hold **Left Alt** and left-click to mark an area, then left-click again to work on everything in it with the tool or item in hand: mine, harvest, plow, dig, sow or place.
- The targets are highlighted before anything starts, and what you built or sowed is shown as protected.

### Farming
- When the watering can runs dry while watering crops with reachable dry crops still left, the character walks to the nearest reachable water source, refills it and continues watering (**Refill empty watering can and continue**).
- A plant under the pointer shows its growth stage, the days until harvest and whether it is watered.
- The examine key on a plant you sowed shows the seed it grew from.
- Fertilizer lets a picked fruit tree on a field bear fruit again. This can be switched off.

### Control and safety
- On your own land and in your tent, an overweight character puts things away with the game's dump command and then goes on with the job.
- A job stops when an ally becomes critically wounded or falls.
- Damage from poison, bleeding or burning no longer stops repeating and area work. A switch brings that back.
- Two new limits: how far away an enemy counts, and a level below which an enemy is left alone until it comes for you.
- A target no path leads to is set aside without counting as a failure, and the job says so when only such targets are left.
- Esc that stops a job no longer opens the game's menu.
- A hotkey no longer answers while you type in a text field of another mod, and Enter can no longer be chosen as a key.
- Fixed: a job went on in a save loaded while it ran, a stunned or paralyzed character lost its targets as failed, and the game's "halt when an enemy is spotted" option cancelled the walk to a target.
- The character says what the mod is doing in its speech bubble, in color: the setting you switch with a key, the job it starts, fights and other moments on the way, and how much is done and why it stopped. This replaces the line on the progress gauge. The game's message log keeps the reason.
- Click the map, press a movement key or press Esc to stop any job.
- Jobs stop on their own when stamina or health runs low or when the character is overweight.
- When an enemy that is after you comes into view during repeating or area work, the character fights it and then goes back to the work. A switch makes the work stop instead.
- Walls and floors you built and plants you sowed are left alone, and a job never continues into a crime.
