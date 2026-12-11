# After a game update

Every mod calls game methods, patches members by name and relies on game data IDs and resource paths. Recheck all three when Elin updates. Start with [Every mod](#every-mod), which takes one command, then work through the [update procedure](#update-procedure) for Elin Kit and the [checks of the other mods](#the-other-mods).

## Every mod

```powershell
pwsh scripts/CompatCheck.ps1
```

It builds every mod under `mods/` against the installed game and runs the API check on each, which covers compiled references and named targets (categories A and B below). CI runs the same script for every new build of the game; see [Automatic update check](#automatic-update-check). A mod that fails here needs its call sites or its `touchpoints.json` repaired before anything else.

## The other mods

The static check cannot see a game rule that a mod mirrors or a prefab part that it finds by name. Each mod's `AGENTS.md` says under "Game integration" what it relies on. After `CompatCheck.ps1` passes, run these and compare what they log:

| Mod or unit | Check |
|---|---|
| `shared/HamOptions` | `ham-options.txt`; its `options\|parts` step lists the parts found in the game's settings window |
| `shared/HamMenu` | `ham-menu.txt`, with every mod loaded |
| `shared/HamMarkdown`, Ham Guide | `ham-guide.txt`; its `fonts` step shows whether the TextMeshPro shaders and fonts are still there |
| Ham Ability Window+ | `ability-window.txt`; its `prefabs` and `dump` steps name the prefab parts |
| Ham Smart Crafting | `smart-crafting.txt` with the `dump` step; compare `StatsStamina.Mod` and `AI_UseCrafter` with the stamina forecast |
| Ham Smart Training | `smart-training.txt`; its `train-maps`, `dump` and `sheet` steps; compare `CalcPlat.Learn`, `CalcPlat.Train` and the `_train` step of `DramaCustomSequence.Build` |
| Ham Auto Explore & Work | `ham-auto.txt`, `ham-auto-area.txt`, `ham-auto-explore.txt` and `ham-auto-speech.txt`; the `ui-dump` step; compare the game rules listed in its `AGENTS.md` |
| Ham Smart Storage | `smart-storage.txt` |
| Ham Rain Guard | Compare `GameUpdater.Update100ms` with the decompiled game |

The scenarios are in `scripts/qa/scenarios/`; each mod's `AGENTS.md` gives the full command under "Checks". The rest of this page is the procedure for Elin Kit.

## Reference build

| Component | Recorded baseline |
|---|---|
| Game | EA 23.362 Patch 1 (`0.23.362.1`), Stable, built 2026-11-24 |
| `Elin.dll` MVID | `90a8fd2e-1e26-4d8b-87bf-f2a0a7c9711d` |
| Unity | 2021.3.45f2 |
| Loader | BepInEx 6.0.0-pre.1 and Harmony 2.10.0 in the game's `BepInEx/core` |
| Plugin | 2.1.0 |
| Baseline verification | 2026-12-04, steps 4 and 5 passed |
| Tools | PowerShell 7.7, .NET SDK 11.0.100, ilspycmd 9.1.0 |

Read the game version from its `version.json`. A new build of `Elin.dll` has a different module version ID (MVID), even when its displayed version is unchanged. `CheckGameBuild` in `mods/HamElinKit/src/Lab.cs` compares the running MVID with the build-time value and warns on the home screen and in the console. Outside the game, the first line from `pwsh scripts/ApiCheck.ps1` reports the installed version and MVID. A mismatch calls for verification.

## Automatic update check

The **Check Elin updates** workflow (`.github/workflows/elin-update.yml`) runs every hour on GitHub, and also rechecks any branch with an open build issue when a fix is pushed to `main`. It reads Elin's Steam build IDs for the `public` and `nightly` branches with `scripts/GetSteamBuilds.ps1`, which logs in to SteamCMD anonymously. A build counts as checked when an issue titled `Elin <branch> build <id>` (labeled `game-update`) exists. For each new build (or open build issue on push), the workflow:

1. installs that build and the current Workshop copy of every mod with the `steam-workshop` login (serialized with **Publish to Steam Workshop** via the `steam-account-login` concurrency group; see the one-time setup in [release.md](release.md#one-time-setup)); a Workshop item that Steam does not hand over, such as a download that fails with `Busy`, is downloaded again up to three times in a session of its own before the report marks it **Not found**,
2. runs `scripts/CompatCheck.ps1`, which is step 1 of the update procedure below on the Workshop DLL players have now, and steps 3 and 4 on a fresh build of `main`,
3. posts the report on the build's issue. The issue is closed when every check passed and stays open otherwise.

A failing Workshop DLL means players are affected now. A failing source means the code needs repair before the next release. To check a build again, for example after replacing an expired Steam secret, run the workflow from the Actions tab and choose its branch. The new report is added to the existing issue as a comment.

The workflow covers categories A and B. Categories C to F need step 5 and the live checks in step 7 on a PC with the game, Steam and a save. GitHub disables scheduled workflows in a public repository after 60 days without activity; re-enable it on the Actions tab.

`pwsh scripts/CompatCheck.ps1` runs the same checks locally against the installed game. Add `-PublishedRoot <folder>` to also check published DLLs. The folder holds one subfolder per Workshop item ID, as SteamCMD's `steamapps/workshop/content/2135150` does.

## Compatibility risks

| Category | Reference-build scope | Typical symptom | Check |
|---|---|---|---|
| A. Compiled references | 2,398 game and engine members | Compilation failure, or `MissingMethodException` when an old binary exercises the path | API check and build |
| B. Named targets | 53 entries in `mods/HamElinKit/touchpoints.json` | Hook fails at runtime | API check and in-game diagnostics |
| C. Data assumptions | IDs, elements and tags | Wrong choices or rejected commands | Diagnostics and `scripts/qa/Verify.ps1` |
| D. Resources and shaders | Five paths, 14 properties/keywords and one static index | Missing images or sounds, inert previews | Diagnostics and screenshots |
| E. Save format | Save/load pipeline | Incomplete clone or failed restore | Isolated integration suite |
| F. Engine and loader | Unity, BepInEx, Harmony | Plugin fails to load or UI renders incorrectly | Game log and screenshots |

### A. Compiled references

Calls such as `ThingGen.Create`, `Chara.SetLv` and `EClass._map.SetFloor` fail to compile when signatures change. Defaults and return semantics can change with the same signature. Exercise those behaviors in step 5 and in a live game.

### B. Named targets

- The seven baseline input hooks in `mods/HamElinKit/src/Input.cs` target `ActionMode.UpdateInput`, `UI.UpdateInput`, `BaseTileSelector.OnUpdate`, `CoreDebug.UpdateAlways`, `WidgetCodex.Update`, `StandaloneInputModule.Process` and `EInput.Update`. A failed hook is logged and reported by diagnostics. Losing `EInput.Update` allows a dock click to reach the game.
- The 21 baseline save-isolation hooks in `mods/HamElinKit/src/SandboxGuard.cs` include `Game.Load/Kill/Save`, `GameIO.LoadGame/DeleteGame/MakeBackup`, Steam achievements and the online posting methods of `Net`. Those are taken at run time as every static `Send*` or `Upload*` method of `Net`, because nightly EA 23.365 dropped `SendChat`, `SendVote`, `SendBook` and `UploadFile`; a build without them has nothing to block there. If any other hook fails, remove the whole isolation group and set `InstallError`. Cloning is then unavailable. A write to the original still requires explicit session permission.
- Harmony binds patch arguments by name. The `params` entries check names such as `Game.Load(id, cloud)`, `GameIO.LoadGame(id, root, cloud)` and `GameIO.MakeBackup(index)`.
- Targets looked up by name alone use `unique: true`. If an overload appears, select the signature explicitly with `AccessTools.Method(type, name, new[]{typeof(...)})`.
- The game data tab reflects over `SourceManager` fields and looks for a `rows` field on each table.

### C. Data assumptions

| Assumption | Source | Symptom if changed |
|---|---|---|
| Main attributes use IDs 70–79, including luck and speed | `Inspector.cs`, `DrawCharaInspector` | Misgrouped attributes |
| Damage elements span `SKILL.eleFire` to `SKILL.eleCat` | `ContentCombat.cs`, `CtDamageType` | Missing or extraneous damage types |
| Digging requires element 230, fishing rods use 245 | `World.cs`, `WorldLife.cs` | Tool rejected despite being present |
| Dispositions 1/3/5/8 mean hostile/neutral/friendly/ally. Blessings range from −2 to 1. | `Content.cs`, `SceneTools.cs` | Buttons set the wrong value |
| Region IDs `somewhere`, `dungeon_water` and tags `random`, `debug` | `World.cs` | Travel rejected or wrong Nefia list |
| Ability and spell groups are `ABILITY` and `SPELL`. Feats use `category == "feat"`. | `Content.cs` | Missing or extra spells and feats |
| `torch`, `log`, `workbench` and the character `putty` exist | Example scenarios and `scripts/qa/` | Fixtures can fail independently of mod behavior |
| Material colors use six bits per channel, with 104025 as the untinted value | `UiIcons.cs`, `TintOf` | Incorrect item tint |
| Selection uses `passGuideFloor` tile 7. Hover uses `HitResult`. | `SceneTools.cs`, `SceneTick` | Wrong or missing tile highlight |
| Hidden medals are `Thing` id `medal` with `Card.isHidden` (bit 9 of `_bits1`). Other zones keep their map in `<save>/<zone uid>/map` after a save (`Zone._OnBeforeSave`), with things under `things`, the id in `B` and `_ints` in `A` (`A[0]` bits, `A[6]` count). Templates keep cards in the `export` zip entry under `serializedCards.cards` (`strs[0]` id, `ints[13]` bits). Template lookup mirrors `Zone.Activate`. | `CheatMedals.cs` | Medals not found or listed, or a saved map left unreadable |
| The height brush repeats `AM_Terrain.OnProcessTiles`: a `ForeachSphere` brush, one step per 0.1 s, Shift for single steps and `GameSetting.maxGenHeight` as the ceiling | `TerrainHeight.cs`, `ShapeHeight` | The height tool no longer matches build mode |

### D. Resources and shader properties

- Check `Media/Graphics/Icon/Element/icon_elements` for condition and element icons, `Scene/Profile` and `Scene/Profile/Light` for previews, and `Media/Effect/General/` and `Media/Sound/` for media.
- `mods/HamElinKit/src/RenderLab.cs` uses global properties `_SunColor`, `_FogColor`, `_SeaColor`, `_SkyColor`, `_SkyBGColor`, `_FowColor`, `_NightRate`, `_LightPower` and `_FogStrength`.
- Post-processing uses `_Brightness`, `_Saturation`, `_FogDensity` and keywords `VIGNETTE_ON`, `SHARPEN_ON`. Renames can be silently ignored. Diagnostics check the first two properties.
- `mods/HamElinKit/src/RenderIndex.cs` lists 634 sounds and effect paths extracted from the 0.23.362.1 assets. Unity cannot enumerate all Resources paths at runtime. Loaded sounds from `SoundManager.dictData` and mod sounds are merged separately. A stale path prevents playback of that entry. Diagnostics sample 21 paths. To regenerate the index, extract `media/sound/…` and `media/effect/general/…` from the ResourceManager container in `resources.assets` using UnityPy or AssetRipper. The repository has no index generator.

### E. Save format

`SandboxSnapshot.cs` and `Sandbox.cs` clone a world through the game's save functions. For each map, call `Map.Save`, then read back and validate the sizes of all 21 layer files in `Layers`, including `blocks`, `floors` and `objs`, with `IO.ReadLZ4`. Compare against the new `Map.Save` and update the array if layers change.

`GameIO.WriteGame` writes `game.txt`. `CheckSandboxSave` checks its top-level `player`, `cards`, `spatials` and `world` objects. Cloning updates the `GameIndex` fields `id`, `cloud`, `isBackup`, `madeBackup` and `factionName`, then loads through `Game.TryLoad` and `Game.Load`.

Validate immediately after cloning and after restoration. Before using cloning on a new game build, require the isolated suite to pass clone, save, reload, travel and checkpoint restoration.

### F. Engine and loader

Read `unityVersion` in `version.json`. Check IMGUI fonts and skins in screenshots after Unity changes. For BepInEx or Harmony changes, check `BepInEx/LogOutput.log` for `Loading [Elin Kit …]` and `READY`, and review plugin loading, `AccessTools` and patch behavior.

## Update procedure

Close the game. Run commands from the repository root using PowerShell 7.

### 1. Check the previous DLL against the new game

```powershell
pwsh scripts/ApiCheck.ps1 -Dll "<game>\Package\ElinDevTools\ElinDevTools.dll"
```

The report lists missing or changed members and their callers. With a clean report, compiled references and named lookups passed the static checks. You may skip the compile-error repair step.

### 2. Compare game code

Run `pwsh scripts/Decompile.ps1`. Keep the previous analysis directory and compare it with `%LOCALAPPDATA%\ElinDevTools\analysis-<new-version>`. Compare MVIDs in the two `assemblies.csv` files. For example, run `git diff --no-index <old>/Elin/GameIO.cs <new>/Elin/GameIO.cs`. Review new signatures and the game's own call sites. Also inspect `Map.Save`, `GameIO` and `Game.Load` for behavioral changes. Keep decompiled files outside the repository.

### 3. Rebuild and repair call sites

Run `pwsh scripts/Build.ps1`. Keep command IDs, argument order and result wording compatible with scenarios and tests. If Elin removed a capability, remove the corresponding command and record it in `mods/HamElinKit/package/USAGE.md` and `scripts/docs/VERIFICATION.md`. Update `mods/HamElinKit/touchpoints.json` when changing a Harmony target or a reflected name.

### 4. Recheck named targets

Run `pwsh scripts/ApiCheck.ps1`. Repeat step 3 until the check reports no problems.

### 5. Exercise the isolated player

```powershell
pwsh scripts/qa/Verify.ps1
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/update-smoke.txt -Keep
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/screens.txt -Keep
```

Require `PASS` from the command and save checks. If they fail, inspect the final step, `player.log` and `load-error.log` for save-format changes. Check the `do|lab.selftest` result in the smoke test's `ui.log`. Reported issues identify the affected hooks, data assumptions or resources. Open the six representative captures and the full set of 25 screens. Check icon fonts, item/character/floor images, Inspector alignment and Korean glyphs.

Run `pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/cheats.txt` for the Cheats tab. Check field-instance creation, reload and return to the entry coordinates in `Cheats.cs`, dirt floor ID 40, and both wall axes and corners in `World.cs`. The API check cannot detect these gameplay changes. The isolated player opens a save copy. See the [QA guide](qa.md) for limits.

Rule switches in `CheatRules.cs` look up 16 boolean fields on `CoreDebug` by name. The API check detects renamed fields. The UI marks only the affected row unavailable. If a field still exists but changes meaning, compare its `Detail` description with the decompiled game after an update to the debug features. The damage meter relies on `ConInvulnerable` preventing death while still allowing damage.

### 6. Record the supported versions

Update this guide's baseline and history, the reference version in `mods/HamElinKit/package/USAGE.md`, and the test results and outstanding checks in `scripts/docs/VERIFICATION.md`. Check the package target version in `mods/HamElinKit/package/package.xml`. The plugin version comes from `version` in `mod.json` and the release tags, through the generated `BuildInfo.ModVersion`.

### 7. Install and check live input

Run `pwsh scripts/Build.ps1 -Install` and restart the game. The isolated player cannot reproduce the physical pointer. Check the following in a live game:

1. The log contains `Loading [Elin Kit …]` and `READY  pages=…`. The home screen shows the expected game version without a mismatch warning.
2. **Settings & mods → Run diagnostics** reports success.
3. Hover highlights the intended tile and clicking selects its character or item in the Inspector.
4. Double-click adds an item to the bag. Dragging an asset to the map drops it on the intended tile.
5. Clicking or scrolling a dock keeps the character and camera still.
6. Clicks on game windows such as the bag reach the game.
7. The search field accepts Korean IME input.
8. In a clone, save a checkpoint, make a change and restore it.

### 8. Rebuild the distribution

Run `pwsh scripts/Pack.ps1` to generate `scripts/out/ElinDevTools-<package version>-for-<game version>.zip`. Tell recipients which game version was tested. Other builds display a warning.

## Troubleshooting

| Symptom | First check |
|---|---|
| Mod missing or shortcut inactive | Search `BepInEx/LogOutput.log` for Elin Kit and the effective shortcut. Missing `READY` suggests an `Awake` exception, often a compiled reference. |
| Blank UI or drawing stops | Look for `[Error : Elin Kit]`. `Editor.cs` logs an `OnGUI` exception once. |
| Character moves on a dock click | Input diagnostics, especially `EInput.Update` and `ActionMode.UpdateInput` |
| Game windows miss clicks or the game takes every map click | `GameUiUnder` in `mods/HamElinKit/src/Input.cs` assumes UI layer 5. |
| Every write is blocked on the original | This can be expected. If cloning is disabled, check `SandboxGuard.InstallError`. |
| A clone fails to load | Compare `Layers` with `Map.Save` and verify the top-level keys in `CheckSandboxSave`. |
| Blank or fallback thumbnails | Inspect `RowThumb`, `RenderRow.GetSprite` and the icon sheet path in `UiIcons.cs`. |
| Dark or malformed item colors | Review the packed-color assumptions in `TintOf`. |
| Preview sliders have no effect | Check shader property names. |
| Some sounds or effects are missing | Check the entry in `RenderIndex.cs`. Other entries remain usable. |
| A single command throws | Open its Console row, expand the stack and inspect the command in `Content*.cs` or `World*.cs`. |

## Nightly channel

A `Nightly` value in `version.json` means frequent build changes. Keep Stable as the reference. If supporting Nightly, follow the same procedure, identify the channel in the history and retain the Stable ZIP separately.

## History

| Date | Game | Plugin | Results |
|---|---|---|---|
| 2026-12-04 | EA 23.362 Patch 1 (0.23.362.1) | 2.0.0 | API check passed (2,398 compiled and 35 named references), verified and interface suites passed, diagnostics clean. Baseline when the tools and procedure were written. A real game update had yet to exercise the procedure. |
