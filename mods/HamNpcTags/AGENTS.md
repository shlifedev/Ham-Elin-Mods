# Ham NPC Tags instructions

These rules apply to `mods/HamNpcTags/` and add to the repository instructions in the root `AGENTS.md`. The mod draws small role tags inside a dark translucent box beneath NPCs in towns, bases and civilized zones.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, BepInEx config entries (`Display`, `Targets`, `Appearance`, `Hotkey`), guarded `Hook` helper, Harmony hooks (`UIContextMenuManager.Create`, `Scene.OnLateUpdate`), hotkey handling and shared settings page (`HamOptions`) |
| `src/TagClassifier.cs` | Zone scope filtering, NPC category classification (`Trainer`, `Merchant`, `Official`, `Unique`, `Guard`, `Party`, `Citizen`) and localized label formatting |
| `src/TagOverlay.cs` | Pooled uGUI screen-space overlay mounted at the bottom of `EClass.ui.canvas` (`sortingOrder = -10`), procedural rounded dark box sprite, font tracking and per-frame foot anchoring |
| `src/TagText.cs` | Translation lookup wrapper (`HamText` in `shared/HamCore`); catalogs in `src/i18n/` |
| `src/Automation.cs` | QA test entry for `scripts/qa/UiShots.ps1` |

## Design decisions

The user approved these. Keep them unless the user asks for a change.

- Name is **Ham NPC Tags** (`mods/HamNpcTags/`, assembly/package `HamNpcTags`, GUID `ham.elin.npctags`, settings tree name `NPC Tags`).
- Default scope is towns, bases/tents and civilized zones (`Zone.IsTown || Zone.IsPCFactionOrTent || Zone is Zone_Civilized`), configurable in settings to towns/civilized only or everywhere (never on the world map).
- Default targets are service/role NPCs (merchants, trainers, mayors, secretaries, elders, informers, bankers, healers, appraisers, bartenders, innkeepers, chefs, slavers, animal tamers, guild personnel, casino clerks, maids, copy-shop NPCs) plus named unique NPCs. Guards, party members and regular citizens/residents are opt-in toggles in settings. Hostile characters are never tagged.
- Default label format shows the NPC's localized role (`Aka`), trainer skill specialty (`Combat Trainer`, etc., toggleable), and for named unique NPCs (`!trait.UseRandomName`) pairs name and role as `Name (Role)`. Never use the middle dot `·` (U+00B7) in displayed text: Elin's UI font lacks that glyph.
- Tags render as small crisp text inside a dark translucent rounded box directly below each NPC's feet, mounted at the bottom of `EClass.ui.canvas` (`SetAsFirstSibling`) with a nested `Canvas` (`overrideSorting = true`, `sortingOrder = -10`) and no `GraphicRaycaster`. That places tags strictly behind Elin's speech balloons (`Dynamic`, order `-2`), mini-games (`-1`), all built-in widgets, floating bags, HUD and windows (`0`), tooltips (`100`) and menus (`1000`), while keeping them independent of `rectDynamic`'s hourly cleanup and Hide Balloons toggle.

## Game integration

- Patch through `Plugin.Hook`, which routes to `HamHooks.Patch` so a failed patch is recorded in `Plugin.HookFailures` and never prevents startup. Wrap callbacks in `Plugin.Guard`.
- `Scene.OnLateUpdate` postfix drives `TagOverlay.Refresh` right after `DrawPass` and `RefreshSync` finish, so `chara.renderer.isSynced` and `chara.renderer.position` match the exact rendered frame with zero lag. `Plugin.LateUpdate` acts as a same-frame fallback if that hook ever fails.
- Settings live in the shared Ham settings window (`shared/HamOptions`), opened via `HamOptions.Door` in `UIContextMenuManager.Create`. Do not add a separate settings submenu or IMGUI screen.
- Nothing is written to save files.
- No in-game Guide (`HamMarkdown` / `package/Guide`): the user asked to leave it out for this mod.

## Checks

Build Elin Kit and Ham NPC Tags, verify API compatibility, and run the QA visual scenario:

```powershell
pwsh scripts/Build.ps1
pwsh scripts/Build.ps1 -Mod HamNpcTags
pwsh scripts/ApiCheck.ps1 -Mod HamNpcTags
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/npc-tags.txt -ExtraMod HamNpcTags -OnlyRepoMods -Keep
```

Open the captured town screenshots and verify tag alignment beneath NPC feet, box padding/opacity, readability in both English and Korean, depth layering behind windows, and the `NPC Tags` page in the shared settings window.
