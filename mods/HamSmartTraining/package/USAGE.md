# Using Ham Smart Training

The mod adds the **Smart Training** ability. Your character always knows it. Find it in the ability list next to **Quick Craft**, with a book on a green stone as its icon, and use it like any other ability, or drag it to the hot bar. Like Quick Craft, it works on local maps and not on the world map.

The mod supports English, Japanese, Simplified and Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian, Turkish and Vietnamese, and follows the game language. Other language packs see English. The reference game version is EA 23.362 Patch 1.

## The window

Smart Training opens the game's training list with one extra panel on the left. You learn and train skills there for platinum coins, at the same prices as at the trainer, without travelling to the trainer each time.

| Part | What it does |
|---|---|
| Sidebar | Every kind of trainer: Combat, Weapon, General, Craft, Labor, Mind and Stealth, and the trainers of the four guilds. Trainers you have a contract with come first. The others show the town where they live, or **This map** when one is on the map you are on. |
| Note | Under the name of the selected trainer: what you have to do before this trainer teaches you. |
| Skill list | The skills of the selected trainer with their price. Click a skill to learn it or to train it. Without a contract the skills are listed faded, so you can see what the trainer offers. |
| Purse | Your platinum coins and orens, left of the sidebar. |

## The contract

A trainer teaches you through this window only after you have made a contract. You do that once for each kind of trainer.

1. Go to the town the window names. Every kind of trainer lives in a fixed town: for example the Weapon Trainer in Mysilia and the Combat Trainer in Port Kapul.
2. On that map, select the trainer in the window and press **Go to the trainer**. Your character walks there. If walls or water block the way, the log says so.
3. Talk to the trainer and choose **I want to learn from you anywhere.**
4. Pay **20 platinum coins** or **10,000 orens**.

From then on that kind of trainer teaches you from any map, in every town and at home. The contract belongs to the save. Any trainer of the same kind makes the same contract, also one who lives in your own base.

Guild trainers teach guild members only, as in the game. Join the guild first, then make the contract with the trainer in the guild hall.

## Guide

Press **Esc**, open **Ham** and choose **Ham Guide**. Two short pages show how to use the window and how to make a contract, each with a short clip. The guide shows the game's language: English, Korean, Japanese, Simplified or Traditional Chinese, and English for the other languages. The menu at the top right of the window picks another language for the guides of every Ham mod. When another Ham mod you have brings a guide too, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

## Settings

Press **Esc**, open **Ham** and choose its first entry. The settings window of the Ham mods opens, which looks like the guide of the Ham mods. **Smart Training** on the left has one switch. A change applies at once, and the button at the bottom of the window puts the page back to its defaults. **Ham** is a submenu that Ham mods share. The same switch is in `BepInEx/config/ham.elin.smarttraining.cfg`.

| Setting | Effect |
|---|---|
| `RequireTrainerContract` | **Require a contract with the trainer**. On by default. Switch it off and every trainer teaches at once, without a visit and without the fee. Guild trainers still teach members only. |

## Removing the mod

You can remove the mod at any time. Saves made with it still load, and the ability disappears from the list. A hot bar slot that held Smart Training becomes a **Quick Craft** slot, and turns back when you install the mod again. Skills you learned or trained stay. Your contracts stay in the save and count again when you install the mod again.
