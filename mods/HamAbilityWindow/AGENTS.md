# Ham Ability Window+ instructions

These rules apply to `mods/HamAbilityWindow/` and add to the repository instructions in the root `AGENTS.md`. The mod opens a window in the middle of the screen (K by default) where the player looks up, uses and assigns the character's spells and abilities, and it names the mod behind an ability that the game does not ship.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries (`ToggleKey`, `View`, `Tab`), the `Guard` and `Hook` helpers, the entry in the Esc menu, the page in the shared settings window and the snapshot of the game's element rows |
| `src/AbilityWindow.cs` | The window as a game layer (`ELayer`): open and close, keys, right-click, selection, tabs, sort, search, use, favorites, hot bar |
| `src/AbilityView.cs` | Layout and drawing: caption, search, tabs, cards, list rows, detail panel, and the pointer handler |
| `src/AbilityDrag.cs` | Dragging an ability out of the window onto the game's slots |
| `src/Abilities.cs` | The list of known abilities, read the way the game's ability widget reads it, and the tab rules |
| `src/Origins.cs` | Which mod an element row comes from, with the mod's initials and color |
| `src/Belt.cs` | The hot bar at the bottom of the screen and the game's inventory slots: which slot takes an ability, and putting one there |
| `src/Ui.cs` | uGUI builders, the palette, and the parts borrowed from the game's prefabs |
| `src/Tr.cs` | The mod's name for the translation lookup (`HamText` in `shared/HamCore`); catalogs in `src/i18n/` |
| `src/Guide.cs` | The player guide: the book of `package/Guide` and the **Ham Guide** entry in the Esc menu. The words of the guide window are in `shared/HamMarkdown/HamGuideWords.cs` |
| `shared/HamMarkdown/` | The guide window, shared with the other Ham mods that have a guide |
| `src/Automation.cs` | Test entry for the QA harness |

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- The mod is its own Workshop item, titled Ham Ability Window+, and opens with **K**. The user chose the title; the mod's name in the tree of the settings window is the title without Ham. The title changed from Ham Improve Ability Window, and the folder and the namespace follow it as `HamAbilityWindow`: the user asked for the folder to be named after the title on 2026-12-07, and `formerNames` in `mod.json` records the earlier name so the release tags made under it still count. What players have on disk does not change: the package id, the package folder, the assembly and the data folder under the game's user data stay `HamImproveAbilityWindow` and the GUID stays `ham.elin.improveabilitywindow`, so the players' config file keeps its name. It leaves the game's ability widget alone.
- The window looks like the game's windows: the crafting window's parchment, caption and close button, the game font, and the game's own description note in the detail panel. Do not add IMGUI screens.
- The window must read at a glance. The user found the first version pretty but hard to take in. What followed, and should stay:
  - Large cards (60 px icons) with the name and the cost on every card, on a dark panel that sets them off from the paper.
  - Color with a fixed meaning: MP blue, SP amber, red when the character lacks it or a spell runs low, gold for the selection and for hot bar keys.
  - One strong selection: a gold frame, a lighter card and a bold name.
  - Tabs above the list, each with its count; the selected tab joins the panel.
  - Section bands with a colored bar: spells, abilities, then one section per mod.
  - Level, cost and remaining casts as three large figures in the detail panel.
  - **Use** is the only dark, filled button.
- The icon size of the cards is the player's choice: a slider beside the search box, 36 to 96 px, kept in the `IconSize` config entry. The card and its text follow the icon (`SizeCards`). The user asked for the slider. The entry is written when the window closes (`OnKill`), not on every step of the slider, because BepInEx saves the config file on every change.
- The list must stay quick with every ability of the game (about 410). It is laid out as numbers and only the strips in view are built (`Line`, `ShowLines`); a full redraw took 0.4 to 0.6 s before that and takes about 50 ms now. Do not go back to one object per ability. The `time` test step measures a redraw.
- An ability that does not come from the game shows its source: a colored tag with the mod's initials on the card, a section per mod, the mod's title in the detail panel and in the Source column, and a **Mod** tab. The user asked for this to tell mod abilities apart.
- Abilities are placed the game's way: the player drags a card or row out of the window and releases it on one of the game's own slots (the bottom bar, an inventory slot, a hot bar the player added). The user asked for this and said the window needs no hot bar of its own, so the small row of slots that the detail panel once had is gone. Do not add slots to the window.
- During a drag the window fades to about a fifth and lets the pointer through, so the slots under it can be seen and hit. The cues are the game's: its drag icon at the pointer, its marks on the slots that take an ability, its "register" text over a slot, and its invalid cursor over one that does not.
- Number keys put the selected ability on the hot bar slot of that number, as the game does when the player clicks an ability and then a slot. A slot that holds a tool is left alone. They stay as a keyboard shortcut beside the drag.
- Favorites are the game's (`player.favAbility`), so they match the game's ★ tab.

## Game integration

- The mod has one Harmony patch of the game and no reflection: a postfix on `UIContextMenuManager.Create` puts **Open the ability window** under Ham in the game's Esc menu and calls `HamOptions.Door` for the entry of the settings window and `Guide.Door` for the entry of the guide (`Plugin.SystemMenu`, with `shared/HamMenu`). The guide window adds its own hooks of TextMeshPro and Unity (`HamMarkdown.Patch`), listed in `touchpoints.json` too. The key is changed on the mod's page of that window (`Plugin.RegisterOptions`, with `shared/HamOptions`), which also has a button that opens the ability window; the user asked for the options of every Ham mod to stand there. Do not put a submenu of the mod back in the Esc menu. Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the mod start, and list the target in `touchpoints.json`. `Plugin.Hook`, `Plugin.Guard`, `Plugin.Warn` and `Plugin.Note` forward to `shared/HamCore`.
- The toggle key is read with `HamKeys.Down`, not BepInEx's `IsDown`: it answers while exactly its modifiers are held and does not mind other keys, such as a movement key. The window's own keys (`AbilityWindow.Keys`) go through `HamKeys.Down` too, so they answer only when pressed alone, and what `HamKeys.Down` does to stay quiet while the player types in another mod's text field covers them as well. Read every new key the same way, not with `Input.GetKeyDown`.
- Wrap callbacks from the game and from UI events in `Plugin.Guard`: the layer overrides `OnUpdateInput`, `OnRightClick` and `OnBack` included. `OnBack` guards only the window's part (`BackUsed`) and then calls the base, so a failure still lets Esc close the window. The detail panel runs the ability's own description code (`Element.WriteNote`), which may be a mod's: `AbilityView.WriteNote` catches a throw, puts `SkinManager.tempSkin` back and shows the plain description, and `Redraw` draws the list before the detail panel.
- The window is a runtime `ELayer` added with `EClass.ui.AddLayer(layer)`. As a layer it pauses the game, keeps keys and clicks from the map, and closes with Esc. The game reports a right-click on mouse down and closes the top window when the player's `rightClickClose` option is on, so `AbilityWindow.OnRightClick` handles the right-click itself: on an ability it uses the ability, elsewhere it calls the base.
- The window does not open while the game's ability list has an ability picked up (`LayerAbility.hotElement`), as the game opens none of its own windows by key then (`UI.BlockInput`). `ActionMode.UpdateInput` handles that field on every left click, also with a window open, and would drop the ability with a beep.
- The search box is a plain Unity `InputField`. After Enter or Esc it stops taking keys but stays the selected object of the event system, and while an input field is selected `EInput.Update` sets `isInputFieldActive` and reads no keys: the window's keys, the toggle key and Esc would be dead until a click. `AbilityWindow.SearchEnded` (the field's `onEndEdit`) clears the selection, as the game's `UiInputField` does, and restores the text that Unity puts back on Esc. The Enter or Esc that ended the typing does nothing more in that frame (`SearchJustEnded`); the order of `EventSystem.Update` and the game's `Core.Update` within a frame is not known, and the frame stamp works in both.
- The game turns the page of the hot bar on Ctrl even while a window is open (`ActionMode.UpdateInput`, before its `BlockActions` check). `AbilityWindow.Update` watches `Belt.Page` and redraws, so the gold key numbers stay those of the page in view.
- An ability is used the way `ButtonAbility` does it: `ButtonAbility.TryUse(act)` when it can target the character, otherwise `player.SetCurrentHotItem(new HotItemAct(row))`. The window closes first and the use runs on the next frame (`core.actionsNextFrame`).
- `Origins` records the element ids at plugin start, before the game imports the sheets of other mods, and again at the `elin.source.importing` event. A row with a later id belongs to the mod whose sheet holds it (`EMod.sourceRows`) or whose DLL holds its act class. `Origins.Find` asks for the act class before it looks at the recorded ids, and that order must stay: a mod that starts before this one and adds its ability in code, as Ham Smart Crafting does in `Awake`, is already in the table when the ids are recorded, and only its class tells it from the game's. So a game ability that a mod runs with a class of its own shows that mod. If the load order of plugins and sheets changes in a game update, check this first: every ability would show Elin, or every one a mod.
- `Belt` writes hot bar slots as the game does: a thing `ability` with `TraitAbility`, `c_idAbility` set, at `invY = 1` and `invX = slot + 10 * page`. It adds nothing of its own to the save.
- A drag (`AbilityDrag.cs`) reuses what the game does for its ability widget:
  - `LayerAbility.hotElement` is set to a hidden `ButtonAbility` under the window, which makes `LayerInventory.TryShowGuide` mark the slots that take an ability. `ActionMode.UpdateInput` reads the same field even while a window is open: a right-click clears it, and the drag sees that and ends. `StopDrag` clears it with `LayerAbility.ClearHotElement`; `OnKill` calls `StopDrag`, so nothing stays picked up.
  - A slot of the bar or an inventory is a `ButtonGrid`. `Belt.Accepts` and `Belt.Put` follow the rule and the steps of the click handler in `ActionMode.UpdateInput`. Like the game, a drop does not remove the ability from another slot.
  - A hot bar the player added (`WidgetHotbar.CanRegisterItem`) goes through `LayerRegisterHotbar`, created with `closeOthers = false` so it does not close the window, and `ButtonHotItem.RegisterHotbar`. The layer is only added when such a bar exists.
  - The window finds the slot under the pointer with its own raycast and ends the drag when the left button is up, in `Update`, so the drag does not depend on the card it started from: the list destroys cards that scroll out of view.
  - The fade sits on a `CanvasGroup` on the window, not on the layer root, because the game adds and drives a `CanvasGroup` on layer roots.
- The game font has no glyph for the middle dot (U+00B7) or the tilde. Use ` / `, spaces and `1-9` in texts. `★`, `☆`, `×`, `▲` and `▼` render.
- Game calls that set an icon (`Act.SetImage`, `Card.SetImage`) also resize and re-pivot the image. Place the image after the call.

Names read from the game's prefabs are not covered by `touchpoints.json`. Each has a plain fallback in `Ui`, and the `prefabs` test step fails when one is missing. Check them with the `prefabs` and `dump` steps after a game update.

| Part | Read from |
|---|---|
| Parchment, close button, caption sprite and icon, open and close sounds | `LayerCraft` prefab: `windowList.imageBG`, `buttonClose`, `bgCaption`, `iconCaption`, `option` |
| Paper button sprite | The `buttonBig` sprite inside the `LayerCraft` prefab |
| Description note | `LayerInfo` prefab: `info.note`. The window hides its `HeaderAbility(Clone)` child and the `Space(Clone)` after it, because the detail panel has its own header. |
| Tab names | The game's `cat_<category>` texts |

## Text

Korean is the source language. Write in-game text in the plain style of the game's Korean localization (`~한다`, `~했다`), and take terms from the game's own tables: 주문 / Spell, 능력 / Ability, 스톡 as 남은 횟수 / Stock. The bar of numbered slots is 단축바 / Hotbar. Labels sit in narrow places, so keep them short in every language; `Ui.Fit` shrinks or cuts a name that is still too long.

The catalogs are written from one table. Keep the table and the generator under `work/ability-window-i18n/` when you have them, or edit the eleven files under `src/i18n/` together.

## Guide

`package/Guide/` holds the player guide. The mod carries the guide window (`shared/HamMarkdown`), and `src/Guide.cs` adds the **Ham Guide** entry under Ham in the Esc menu after the settings entry, unless another Ham mod with a guide added it first (root `AGENTS.md`). The guide ships with the mod through `packageFolders` in `mod.json`, so a change to a page or a clip publishes a new version. The guide is in the five listing languages (the rule of the root `AGENTS.md`): `start.md` is the English page, which every other language falls back to, and `start-KR.md` (the plain `~다.` style the root `AGENTS.md` sets), `start-JP.md`, `start-CN.md` and `start-ZHTW.md` the same page in Korean, Japanese, Simplified and Traditional Chinese, with `topics.txt` and `topics-<code>.txt` as their sidebars. Words for the window, its buttons and the hot bar follow `src/i18n/` (단축바, ホットバー, 快捷栏, 快捷列). The user asked for a short guide of the simple features only, because the window explains itself: one page that says what the mod is, how to open it and where to change the key, and that it looks up, uses and places abilities and names the mod behind a mod ability. Leave out tables of keys and settings, the colors and marks of the cards, edge cases and a FAQ; `package/USAGE.md` has those. `Guide/clips/window.webm` is a short silent clip of the window at work, recorded in the isolated player with the game in English by `scripts/qa/scenarios/ability-window-clips.txt` and encoded with `scripts/qa/Clip.ps1` (`scripts/docs/qa.md`, Record a clip); record it again when the window changes how it looks. When player-visible behavior changes, change the page in all five languages together with `package/USAGE.md`. Check the page with the `guide|book|HamImproveAbilityWindow|start` step of this mod's test entry and `scripts/qa/scenarios/ability-window-guide.txt`.

## Checks

The QA harness drives Elin Kit and loads this mod beside it. Ham Smart Crafting is loaded too, because it supplies a mod ability for the source tag. Build the three mods first, then run the scenario:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamSmartCrafting
pwsh scripts/Build.ps1 -Mod HamAbilityWindow
pwsh -NoProfile -Command "& ./scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ability-window.txt -ExtraMod HamAbilityWindow,HamSmartCrafting -Keep"
```

`scripts/docs/qa.md` lists the steps. The entry in the Esc menu and the mod's page in the settings window are checked by `ham-menu.txt` and `ham-options.txt`, which load every Ham mod; run them after a change to `Plugin.SystemMenu` or `Plugin.RegisterOptions`. After changing the window, open the screenshots and check the cards, the list, the detail panel and the English labels. Check in a live game what the harness cannot do: the physical K, number, Enter and Esc keys, clicks, double-clicks and right-clicks on cards, the mouse wheel and the scroll bar, hover, dragging a card and a list row onto the bottom bar, an inventory slot and a hot bar of the player's own, giving a drag up with a right-click and with Esc, Korean text entry in the search box, and using an ability that needs a target on the map.
