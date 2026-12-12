# Ham Auto Explore & Work

Ham Auto Explore & Work does the repetitive work for you: it explores a map, repeats an action on the same kind of target, works through an area you mark, and helps with farming. It uses the game's own actions, so skill checks, loot and experience are the same as when you do each step yourself.

The mod always shows what it is about to do and what it is doing, in the places where the game shows its own hints. While you aim, a cue stands beside the pointer and the targets are marked on the map. Everything else, the character says in its speech bubble, with colors that pick out what matters: the setting you just switched with a key, the job it starts and how to stop it, a fight, a chest or a rest on the way, and how much was done and why the job stopped. **Click the map, press a movement key or press Esc to stop any job.**

## Keys

| Key | What it does |
|---|---|
| **L** | Start or stop exploring |
| **Shift+L** | Switch what exploring also does: nothing, gather, mine veins, or both |
| **Ctrl+L** | Switch item pickup on or off |
| **,** (comma) | Walk to the stairs down |
| **.** (period) | Walk to the stairs up |
| **Left Shift** + mine or harvest | Repeat on the same kind of target |
| **Left Alt** + left-click | Mark an area |
| **Esc**, then **Ham** and its first entry | Open the settings window |
| **Esc**, then **Ham** and **Ham Guide** | Open the guide |

Every key above can be changed on the **Keys** page of the settings window. Click the button beside a key and press the new key. The keys that start something take a combination too: hold Shift, Ctrl or Alt and press a key, such as **Shift+L**. The dialog has a button that clears the key and one that cancels; Esc cancels as well. A key answers only while exactly its modifiers are held, so **L** does nothing while Shift is down. The keys do nothing while you type or while a window is open.

## Explore

Press **L**. The character walks to the nearest place it has not seen and continues until the map is explored. On the way it does the following, each of which has a switch in the settings window:

- **Picks up items.** The game's own pickup filter applies, and items you dropped yourself are left alone. On your own land this collects what lies loose, which is a quick way to tidy up. An item that would make the character overweight stays on the floor.
- **Fights** hostile creatures in sight with the game's auto combat, then goes on. With fighting off, exploring stops when an enemy comes into view. When the game's own tactics end a fight, for example at half health, exploring stops too.
- **Opens containers** on the floor, picks locks that are within the character's skill, and takes what the pickup rules allow. Containers that belong to someone, and containers you put down yourself, are left alone.
- **Disarms traps** the character has spotted. A failed attempt can set the trap off, as when you do it yourself.
- **Uses shrines**, except the ones that ask you to choose something or that call a fight.
- **Rests** when no enemy is near and health is below 50%.
- **Eats** prepared food from the bag when hungry. Food you marked as important is never eaten.
- **Gathers plants and mines veins** with the tool in hand. Both are off at first. Switch them with **Shift+L**. A character whose stamina is below the limit goes on exploring and leaves this work.
- **Goes down the stairs** when the floor is explored. This is off at first.

Exploring stops when nothing is left, when health falls below 25%, when mana falls below its limit (off at first), when the character is overweight or starving, when an ally is critically wounded or falls, or when you stop it. A character with **Mana Body** lives on its mana once health is gone, so for it the health limit counts health and mana together. On your own land and in your tent an overweight character first puts things away with the game's dump command, which follows the rules of your containers, and then goes on.

### Things it stops for

Some things are yours to decide. Away from home, exploring walks up to them, stops once and says what it found. Press **L** again to go on; it does not stop for the same thing twice. Each has a switch under **Stop once when found** in the settings window:

- **A strong enemy**: a boss, a unique or legendary creature, or one far above your level. Starting again fights it.
- **A rare item** (legendary or better) that exploring does not pick up, because pickup is off, your filter keeps it out or it is too heavy.
- **A shrine that asks for a choice** or calls a fight, which exploring never uses itself.
- **A lock the character cannot open.** This one is off at first.

### Items it never picks up

Right-click an item in your bag and choose **Do not pick up while exploring**. Exploring then leaves every item of that kind on the floor. The same entry takes it off the list again, and **Never picked up** in the settings window shows the list. The entry in the item menu can be switched off.

Maps above ground are already known to the character, so there is nothing to uncover there. Exploring still picks up items and does the rest.

**,** and **.** walk to stairs the character has already seen. The game takes the stairs on arrival, as after a click on them.

## Repeat mining and harvesting

1. Hold a tool, such as a pickaxe or an axe.
2. Hold **Left Shift** and point at a wall or a plant. Beside the pointer the cue **Repeat · N targets** appears, and every target the repeat would take is marked on the map. If something you expected is not marked, the repeat does not take it.
3. Start mining or harvesting as usual.

When the action ends, the character walks to the nearest target of the same kind and continues. "The same kind" means the same wall made of the same material, or a plant of the same family: any grown tree after a grown tree, any flower after a flower. Young and grown plants are not mixed, and withered and living plants are never mixed. A repeat that picks ripe crops takes only ripe ones. A repeat that fells trees also takes a tree that bears fruit: the fruit is picked first. Switch **Include similar targets** off in the settings window to stay with one species, so that an oak continues only with oaks.

Under **Repeat** in the settings window you can choose **While the key is held**, **Always**, **Toggle with the key** (tap the repeat key to switch repeat on or off; modifier keys such as **Left Shift** toggle only on a tap by themselves so combinations like **Shift+L** stay unaffected), or **Off**.

A repeat harvest that starts on a plowed field, or on a water crop in water, stays inside the orthogonally connected field or water by default (**Stay within the connected field or water**). When reaping seeds with a sickle or scythe, **Seed goal when reaping with a sickle** stops the repeat once at least that many new seeds have been gathered (0 turns the limit off).

The job reaches 30 tiles from the first target. **Repeat range** in the settings window changes this, up to 100. Targets in places the character has not seen yet count too; switch **Include targets in places not seen yet** off to leave those. The switch applies to a marked area as well, whatever you hold.

A target that fails, for example because a creature stands in the way, is set aside and tried once more before the job ends.

## Mark an area

1. Hold the tool or the item to use.
2. Hold **Left Alt** and left-click the first corner.
3. Move the pointer. The targets in the rectangle are highlighted, and the cue beside the pointer counts them. What you built or sowed is shown in red and counted as protected.
4. Left-click to start. Right-click or Esc cancels.

What happens depends on what you hold:

| In hand | Work |
|---|---|
| Hoe | Plows every soil tile of the area |
| Shovel | Digs up the floor of every tile |
| Seeds | Sows one seed on every plowed tile that is free. An area without a plowed tile is sown on soil and on water instead, for trees and water crops |
| Fertilizer | Puts one on every tile where something grows that has no fertilizer yet |
| Floor, block or another item you place | Places one on every tile where the game allows it |
| Any other tool, or nothing | Mines the walls the tool can mine and harvests the plants and rocks |

Nothing happens before the second click, so you can see the shape first.

When the seeds, tiles or fertilizer in hand run out, the character takes the next stack of the same kind from the bag and goes on: the same item of the same material, and for seeds the same plant, the best seeds first. A stack you marked as important stays in the bag. **Take the next stack when the one in hand runs out** in the settings window switches this off.

Watering needs no area: the game's own watering can already waters every field of the map from one click.

## Fishing

Fish as usual. The game casts again by itself, and the mod looks after the character meanwhile:

- **Hungry**: the character eats prepared food from the bag and casts again at the same water. Food you marked as important is never eaten.
- **Catch too heavy**: on your own land or in your tent, the character puts things away with the game's dump command, picks the catch up and casts again.
- **Attacked**: the character fights and then goes back to the water.
- **Tired**: fishing ends when stamina falls below the limit, before it starts to cost health.

While the character only fishes the mod says nothing, and you stop fishing as you always do. Two switches under **Fishing and animals** turn the return to the water and the eating off.

The stamina limit also ends **watering, cleaning and playing music**, which the game repeats by itself. If you start one of these, or fishing, below the limit, the mod leaves it to you. **The stamina rule also ends fishing, watering, cleaning and music** under **Safety and protection** switches the limit off for all four.

## Shearing and brushing

Hold **Left Shift** while you shear an animal, and the character goes round every animal in range that can be sheared: your own animals if the first one was yours, wild ones if it was wild. Brushing works the same way among your own animals and goes on until none of them wants more. Brushing a wild creature tames it, so that stays one click at a time.

## Stop

Click the map, press a movement key or press **Esc**. Repeating and area work also stop on their own when:

- nothing is left,
- stamina falls below 10% of its maximum,
- the character is hurt and no enemy is in sight, for example by a trap. Damage from poison, bleeding or burning does not count; a switch brings that back,
- health falls below 25% during a fight (with **Mana Body**, health and mana together), or the game's own tactics end the fight,
- an ally is critically wounded or falls,
- the character is overweight. On your own land and in your tent it first puts things away with the game's dump command and goes on,
- you switch to another tool, the item in hand runs out and the bag has no more of it, or you start another action,
- three targets in a row fail. A target no path leads to is set aside without counting, and the job says so when only such targets are left.

The character says the reason in its speech bubble, in green when the work is done and in red when it stopped for danger, and the game's message log keeps it.

When a hostile creature that is after you or your allies comes into view, the character fights it with the game's auto combat and then goes back to the work. A creature that has not noticed you is left alone. Switch **Fight attackers, then continue** off to stop the work instead; the reason then names the enemy.

Two limits under **Safety and protection** decide which enemies count at all: how many tiles away one is noticed (8), and a share of your level below which an enemy is left alone until it comes for you or stands next to you (off at first).

Esc that stops a job does not open the game's menu.

## What it leaves alone

- Walls and floors you built, and plants you sowed that are not ripe. An area shows them in red and skips them. A repeat that starts on a natural wall skips walls you built. Start a repeat on a built wall or a sown plant to work on those, or switch **Protect what I made** off.
- A job never continues with a target that would be a crime.

## Farming help

- **Auto-refill watering can.** When the watering can runs dry while watering crops and reachable dry crops remain, the character walks to the nearest reachable water source, refills the can and resumes watering near where it left off. Can be switched off on the **Farming** page in settings.
- **Growth information.** Point at a plant to see its growth stage, about how many days remain until harvest, and whether it is watered.
- **Examine a crop.** The game's examine key on a plant you sowed shows the seed it grew from.
- **Fruit trees bear again.** A fruit tree on a field stays bare once it is picked. With this mod, fertilizer sets it one stage back so it grows fruit again. This changes a rule of the game and can be switched off.

## Guide

Press **Esc**, open **Ham** and choose **Ham Guide**. The guide explains each feature on a page of its own, with a short clip of it at work. It shows the game's language: English, Korean, Japanese, Simplified or Traditional Chinese, and English for the other languages. The menu at the top right of the window picks another language for the guides of every Ham mod. When another Ham mod you have brings a guide too, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

## Settings

Press **Esc**, open **Ham** and choose its first entry, the settings of the Ham mods. A window opens that looks like the game's own settings. The Ham mods you have stand on the left, each with its pages, and **Auto Explore & Work** has seven:

| Page | What is on it |
|---|---|
| **General** | The cues and speech bubbles, and a **Key guide** that lists the current keys |
| **Explore** | What exploring does on the way, the pickup rules, when to rest and stop, what to stop for once, and the list of what is never picked up |
| **Repeat and area** | How a repeat starts, how far it reaches and how large an area may be |
| **Safety and protection** | Protection of what you built, the rules for enemies and damage, weight and stamina |
| **Farming** | Growth text, examining a crop and fruit trees |
| **Fishing and animals** | Fishing, shearing and brushing |
| **Keys** | Every key of the mod |

A change applies at once. A row that needs another switch is faded while that switch is off. The button under the window puts the page you are looking at back to its defaults, after a question. Esc, the cross in the corner or a right-click closes the window, as with the game's own windows. **Ham** is a submenu that Ham mods share, and the window is the same for all of them.

The same settings are in `BepInEx/config/ham.elin.auto.cfg`. One of them takes more there than in the window:

| Setting | Meaning |
|---|---|
| `Explore` / `Ignore` | The list of what exploring never picks up or gathers, separated by commas. The item menu adds item ids. By hand you can also add item category ids and plant aliases. |

## Other mods

Ham Auto Explore & Work does the work of AutoExplore, AutoAct, Auto Continue Mining and AutoSow. Turn those off while you use it, or two mods will pick the next target at the same time and share the same keys.
