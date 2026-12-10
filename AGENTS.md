# Elin mods contributor instructions

This repository holds HolyHamster's mods for Elin, one folder per mod. These instructions apply to contributors and agents working on any of them. Each mod adds its own rules in `mods/<Mod>/AGENTS.md`. Read that file before you change the mod.

| Mod | Folder | What it is | Mod instructions |
|---|---|---|---|
| Elin Kit | `mods/HamElinKit/` | Multilingual in-game editor. Players edit items, characters and terrain, and experiment on copies of their saves. Its package folder is `ElinDevTools`. | `mods/HamElinKit/AGENTS.md` |
| Ham Smart Crafting | `mods/HamSmartCrafting/` | The Smart Craft ability: one crafting window for every station on the map, with stamina warnings. | `mods/HamSmartCrafting/AGENTS.md` |
| Ham Smart Training | `mods/HamSmartTraining/` | The Smart Training ability: one training window for every trainer the character has a contract with. | `mods/HamSmartTraining/AGENTS.md` |
| Ham Smart Storage | `mods/HamSmartStorage/` | Prototype, not published: the Smart Storage ability, one modern unified grid window with native drag-and-drop over reachable containers in your base or tent, plus read-only snapshots of visited bases and tents. | `mods/HamSmartStorage/AGENTS.md` |
| Ham Ability Window+ | `mods/HamAbilityWindow/` | A window (K) to look up, use and assign the character's abilities, which names the mod behind each mod ability. | `mods/HamAbilityWindow/AGENTS.md` |
| Ham Rain Guard | `mods/HamRainGuard/` | Personal fix, not published: keeps rain splash particles below Unity's limit so the game does not crash when it rains. | `mods/HamRainGuard/AGENTS.md` |
| Ham Auto Explore & Work | `mods/HamAutoExploreWork/` | Automation in one mod: exploring, repeating an act on the same kind of target, area work that protects what the player built, and farming help, with a status line, stop rules and its pages in the shared settings window. | `mods/HamAutoExploreWork/AGENTS.md` |
| Ham Guide | `mods/HamGuide/` | Prototype, not published: guide pages written in Markdown, shown in a window that looks like GitHub, with alerts, code, tables, pictures and game icons. | `mods/HamGuide/AGENTS.md` |

| Document | Contents |
|---|---|
| `scripts/docs/game-update.md` | Start here after a game update. |
| `scripts/docs/architecture.md` | Elin Kit source layout, commands, catalogs, pages, input ownership and save protection |
| `scripts/docs/ui-guidelines.md` | Elin Kit UI conventions and widgets |
| `scripts/docs/qa.md` | Isolated player, step syntax and test limitations |
| `scripts/docs/release.md` | Installation, distribution, versioning and release notes |
| `scripts/docs/workshop-listing.md` | Workshop page of a mod: the thumbnail layout, description style per language, gallery pictures |
| `mods/<Mod>/CHANGELOG.md` | Player-facing changes per version; the newest section becomes the Steam Workshop change note |

## Layout

```text
mods/<Mod>/          One folder per mod, shipped as its own Workshop item
  AGENTS.md          Rules that apply to this mod only (CLAUDE.md imports it)
  mod.json           Name, <major>.<minor> version, assembly, package folder, Workshop item ID
  src/               C# mod source, embedded translations and assets
  package/           Package metadata, preview.jpg, player guide and license
  steamworks/        Workshop page material, not shipped: desc/<language>.md, images/, preview/ (thumbnail sources)
  CHANGELOG.md       Player-facing changes for this mod
  touchpoints.json   Harmony targets and reflected names for this mod
shared/              Source folders compiled into the mods that list them in mod.json
  HamCore/           What every mod needs: translation lookup, guarded Harmony patches, the log and the READY line
  HamMenu/           The Ham submenu of the game's Esc menu and the hotkey dialog
  HamOptions/        The settings window every mod shares: a tree of the mods on the left, the options of a page in the middle
  HamAbility/        An ability of the mod's own that the character always knows, kept out of save files as a hot bar slot
  HamMarkdown/       Markdown pages that look like GitHub, in a window that shows the guide of every installed mod, opened from Ham in the Esc menu
scripts/             Shared build, installation, packaging, QA and developer docs
dist/                Generated Workshop content, one folder per mod (ignored by Git)
work/                Local scratch files (ignored by Git)
```

All mods live in this repository. Add a new mod as `mods/<Name>/` with the same layout; see "Add a mod" in `scripts/docs/release.md`. Give each mod its own BepInPlugin GUID, Harmony ID, assembly name, package ID and local data folder. The C# namespace of a mod and the prefix of its embedded resources are its folder name, such as `HamAutoExploreWork` and `HamElinKit`, and shared code is in `HamShared`; `mod.json` states both and the scripts refuse another value. Names that players have on disk do not follow from that rule and never change once a mod is released: the assembly, the package folder and ID, the BepInPlugin GUID, which names the config file, and the data folder. Elin Kit keeps `ElinDevTools` and `local.elin.devtools` there, Ham Smart Crafting `HamSmartAbilities`, Ham Ability Window+ `HamImproveAbilityWindow` and Ham Auto Explore & Work `HamAuto`. The folder itself is named after the mod's title on the Workshop, which the user asked for: when a title changes for good, rename the folder as "Rename a mod's folder" in `scripts/docs/release.md` says, and leave the names on players' disks alone. Share code between mods by compiling the same source files into each DLL through `shared/` and the `shared` list in `mod.json`, never by shipping a common DLL. The build, install, API check and packaging scripts take `-Mod <Name>` and default to `HamElinKit`. The QA harness under `scripts/qa/` drives Elin Kit and can load another mod beside it with `-ExtraMod <Name>`.

Every mod puts its settings in one place: the settings window the Ham mods share (`shared/HamOptions`), which has the look of the guide window (GitHub's light theme) and has the mods as a tree on the left and the options of the selected page in the middle. The user asked for this window, and for the settings of every mod to move there from the submenus of the Esc menu. It first looked like the game's own settings window; on 2026-12-10 the user asked for the guide's look, so the two windows of the Ham mods are one family. The window opens from the first entry of **Ham** in the game's Esc menu. A mod describes its pages once at start with `HamOptions.Mod(id, title).Page(id, title)` and the row methods of `HamOptionsPage` (`Header`, `Toggle`, `Slider`, `Choice`, `Key`, `Button`, `Note`, `List`, `Hint`, `When`), and calls `HamOptions.Door` in its postfix on `UIContextMenuManager.Create`; the first mod to reach the menu adds the entry. A mod with many options splits them into pages by subject, and a framed group on a page is one section of its config file. Do not give the settings a key of their own, and do not add a settings submenu to the Esc menu again.

An entry that does something, such as opening Elin Kit or the ability window, stands in the **Ham** submenu itself. Use `shared/HamMenu`: `HamMenu.In` finds or makes the submenu, and `HamMenu.CloseAll` closes the whole menu before an entry opens a dialog or a window. A hotkey that the player can change is a `KeyboardShortcut` config entry, read with `HamKeys.Down` and changed from a `Key` row with `HamKeyDialog`, which takes a key alone or with Shift, Ctrl and Alt and has a button to clear the key and one to cancel. The shared classes are compiled into each DLL, so each mod has its own copy of their static state. `scripts/qa/scenarios/ham-menu.txt` checks the submenu with every mod loaded, and `ham-options.txt` the window. A menu of the game keeps children of its own in front of its entries, such as its background, and children are drawn and hit in their order: never move an entry with `SetAsFirstSibling`, which puts it under the background where no pointer reaches it. `HamOptions.Door` places its entry before the first other entry instead.

## Shared code

The mods share source, not a DLL. A mod that depends on another Workshop item breaks for every player who has only one of the two, and Elin loads each package with its own plugin loader, so a BepInEx dependency between packages does not resolve. A framework mod that the others require was considered and put off for that reason. Each folder under `shared/` is one unit that a mod takes whole by listing it in `mod.json`:

| Folder | For | Classes |
|---|---|---|
| `HamCore` | Every mod | `HamText` (translation lookup), `HamHooks` (guarded Harmony patches), `HamLog` (the mod's log and `Guard`), `HamMod` (the READY line and the game build check) |
| `HamMenu` | A mod with an entry in the Esc menu or a hotkey | `HamMenu`, `HamKeys`, `HamKeyDialog` |
| `HamOptions` | A mod with settings. It needs `HamMenu` and `HamCore` | `HamOptions` (the contract and the entry in the Esc menu), `HamOptionsMod` and `HamOptionsPage` (how a mod describes its pages), `HamOptionsWindow` (the window), `HamOptionsUi` (its builders, colors, fonts and sprites) |
| `HamAbility` | A mod that adds an ability the character always knows, as Smart Craft and Smart Training are. It needs `HamCore` | `HamAbility` (the element row copied from Quick Craft, the pixels of the game's icons, the grant), `HamAbilitySlots` (swaps the mod's alias on hot bar slots for Quick Craft's while the game writes a save, so the save works without the mod) |
| `HamMarkdown` | A mod that shows a guide written in Markdown. It needs `HamCore` and `HamMenu` | `HamMarkdown` (the entry and the font hook), `HamGuideWindow` and `HamGuideBook` (the window, its entry in the Esc menu and the pages of a mod), `HamGuideLanguage` (the language the guide shows), `HamGuideSeen` (the guides the player has seen), `HamMdParser` and `HamMdInline` (Markdown to blocks and rich text), `HamWebView` (draws a page), `HamWebFonts`, `HamInlineIcons`, `HamHover`, `HamPictures`, `HamClip`, `HamWeb` |

A new mod lists `HamCore` and uses it instead of writing these again: `HamText.T` for text, one call to `HamHooks.Patch` in its guarded hook helper, `HamLog.Guard` around callbacks from the game, and `HamMod.Ready()` at the end of `Awake`. The older mods keep their own names for these (`Tr.T`, `AutoText.T`, `SmartText.T`, `Plugin.Hook`, `Plugin.Guard`, `Plugin.HookFailures`) as one-line forwards, so their sources read as before. Elin Kit has its own text engine and its own Korean list of failed patches for the self test, and uses `HamText.Read`, `HamText.Code`, `HamHooks.TryPatch` and `HamMod.BuiltForRunningGame` underneath.

Rules for code under `shared/`:

- Move code there when a second mod needs the same thing and a third mod would take it unchanged. A feature, a window or a rule of one mod stays in that mod. The two `Ui.cs` files look alike and are not shared on purpose: each follows the window of its mod.
- Use the namespace `HamShared`, `internal` types and names that start with `Ham`.
- A shared source cannot name a mod's namespace or plugin class. It reads the mod's name, version, resource prefix and game build from `HamShared.HamBuild`, which `scripts/Build.ps1` generates for every mod next to `BuildInfo`.
- No Korean string literals. The language check would ask every mod for a translation of them. The mod passes its text in, as it does for `HamKeyDialog.Show`.
- Each DLL has its own copy of the static state, so shared code never assumes it is the only copy. `HamMenu` finds the submenu by its label for that reason, and `HamHooks.Failures` holds the failed patches of one mod.
- The copies of `HamOptions` cannot hand each other their own types, so they meet in one table in the AppDomain (`"ham.options"`) made of runtime types only: dictionaries, lists, strings, numbers and delegates. That table is a contract between released mods: a player can have a new version of one mod beside an old version of another. Never rename or remove a key or change the type behind it. A new feature is a new key or a new `kind` of row, a window ignores a key it does not know and leaves out a row of a kind it does not know, and the copy with the highest `HamOptions.Version` draws the window for every mod, so raise `Version` whenever the window learns something. The header of `shared/HamOptions/HamOptions.cs` lists the keys.
- The settings window draws the guide's look itself and does not use `HamMarkdown`, because a mod can list `HamOptions` without the guide. `HamOptionsUi` repeats the colors and measures of `HamWeb`: the white window with rounded corners and a shadow, the gray sidebar with its rows, the top bar, thin borders, the scroll bar, and GitHub's check box, radio button, slider and button. Change the two together. Its text is uGUI `Text` in fonts Unity makes from the installed system fonts (Segoe UI, then the CJK face of the game's language first, as in the guide), so it needs no Harmony patch and shares nothing with other copies; every object it names for Unity starts with `HamOptions.<resource prefix>.`. Unity offers no Segoe UI Semibold that way, so Latin headings are bold where the guide's are semibold. Without those fonts the window draws with the game's font, and without the Segoe icon font with plain characters. Its images and texts use the `TextMeshPro/Sprite` shader, so the game's UI shader does not tint them. The window lies on a pixel-perfect canvas of its own and makes its lines one screen pixel thick at the player's UI scale (`HamOptionsUi.Grid`, `Hair`, `Snap`): use these for a new line or row height. The key dialog and the question before a reset stay the game's own dialogs.
- The settings window takes one thing from the game's settings window (`LayerConfig`): the sounds a window opens and closes with (`HamOptionsUi.OptionSource`). The name is not covered by `touchpoints.json`, and the window opens silently without it. The `options|parts` test step lists the sounds, the fonts and the shader that were found; check it after a game update. `HamOptionsUi.Load`, `Font` (the game's font), `Node`, `Fit` and `OptionSource` are also called by Ham Smart Storage's own window, so keep them.
- A change under a shared folder, or to `scripts/Build.ps1`, publishes a new version of every mod that lists the folder with the next merge to `main`. Keep shared code small and stable, and add a folder of its own for something only some mods need, so the others are not rebuilt for it.
- The copies of `HamMarkdown` share nothing at run time. Every name a copy gives TextMeshPro, such as a font asset, a material or a sprite asset, starts with `HamMd.<resource prefix>.`, and no copy subscribes to a callback that TextMeshPro has once for the whole game, such as `TMP_Text.OnFontAssetRequest`. The copies share files instead: a mod ships its pages in `<package>/Guide` with `topics.txt`, and the guide window of any mod lists the guides of the others and opens `mod:<package id>/<page>` links. The folder name, the file names, `topics.txt` and the Markdown the pages use are a contract between released mods: never drop syntax, and make new syntax fall back to readable text in an older copy. A clip (`![alt](clips/x.webm)`) shows as a missing picture with its alt text in a copy without clips, so give every clip an alt text that says what it shows.
- A guide is written per language in one folder. The user asked for a rule of file names and a language the player picks in the window: `<page>.md` is the English page and `<page>-<code>.md` the same page in another language, with the game's language codes (`KR`, `JP`, `CN`, `ZHTW`, `DE`, `ES`, `FR`, `PTBR`, `RU`, `TR`, `VN`), such as `repeat-KR.md`; `topics.txt` and `topics-<code>.txt` are the sidebar the same way. Every guide has the English pages and `topics.txt`, because a page or a sidebar missing in the shown language falls back to English, and the window finds a guide by its `topics.txt`. Pictures and clips sit in `images/` and `clips/` beside the pages, shared by every language. The guide shows the game's language until the player picks another in the language menu at the top right of the window; the pick is one line in `BepInEx/config/ham.guide.language.txt` (a code or `game`) that every copy reads when its window opens, so it is part of the contract too. A guide that players read is written in the five languages of the Workshop listings, which the user set: English, Korean (`-KR`, 해요체), Japanese (`-JP`), Simplified Chinese (`-CN`) and Traditional Chinese (`-ZHTW`); the other game languages show the English pages. Change the five together, and name items, settings and keys with the words of the game's localization and of the mod's catalogs in that language.
- A mod with a guide carries `HamMarkdown` and calls `HamGuideWindow.Door` in its postfix on `UIContextMenuManager.Create`, after `HamOptions.Door`. The user asked for one entry for every guide, as the settings window has: the first mod to reach the menu adds **Ham Guide** after the entry of the settings window, and its copy opens the window. The entry is found by its object name `HamGuideDoor`. With more than one guide installed the window opens on a home that lists every guide as a card, and with one guide on that guide: the user asked for the home, because the one entry does not say which guide it opens, and for a picture on each card, which is the mod's Workshop thumbnail, `preview.jpg` beside its `Guide` folder. The menu at the top left of the window switches between the home and the guides. A guide the player has not seen carries a **New** badge on its card and in that menu, which the user asked for so that a player notices the other guides; it replaced a pulse of the menu. The guides seen are one package id per line in `BepInEx/config/ham.guide.seen.txt`, which every copy reads when its window opens. The object name, the file and `preview.jpg` are part of the contract between released mods.
- The settings window and the guide window are separate units with layout helpers of their own. `HamOptionsUi` has the extension methods `At` and `Stretch` (left, bottom, right, top), so `HamWeb` names its own `Place` and `Fill` (left, top, right, bottom): a mod that lists both units must compile. Give a new extension method under `shared/` a name no other unit uses.
- Clips of a guide are recorded with the game in English, the language every guide falls back to, also for the pages in other languages. The user asked for this. `scripts/docs/qa.md` (Record a clip) says how.
- After a change there, run `pwsh scripts/CompatCheck.ps1`, which builds every mod, and the `ham-menu.txt` and `ham-options.txt` scenarios.

Keep rules that apply to one mod in that mod's `AGENTS.md` and rules that apply to every mod in this file. When you add a mod, add its row to the table above and give it an `AGENTS.md` and a `CLAUDE.md` that imports it.

Keep drafts, candidate images and one-off conversions in a task-specific directory under `work/`, such as `work/workshop-logos/`. Promote selected files to `mods/<Mod>/src/assets/`, `mods/<Mod>/package/` or `mods/<Mod>/steamworks/`. Build and QA scripts must work in a clean checkout without `work/`.

## Workshop listing

The Workshop pages of the mods are one family, and the user wants them to stay that way. Read `scripts/docs/workshop-listing.md` before you touch a thumbnail, a description or a gallery picture.

- Everything for a mod's page lives in `mods/<Mod>/steamworks/`: `desc/<language>.md` with the title and description, `desc/<language>.bbcode.txt` and `desc/titles.txt` with the same as text to paste on Steam, `images/` with the pictures to upload, and `preview/` with the sources of the thumbnail. The user asked for the BBCode beside the descriptions: after a change to a `.md`, run `pwsh scripts/WorkshopListing.ps1`, which writes those files, and never edit them by hand. When you write or change listing text or pictures, save them there, not only under `work/`.
- A listing has five languages, and the user set that list: English, Korean, Japanese, Simplified Chinese and Traditional Chinese (`english`, `koreana`, `japanese`, `schinese`, `tchinese`). Every mod has all five files and no other, also a new one. Do not add a sixth language to a listing, although the mods themselves cover twelve.
- Thumbnails come from one layout. Never edit `package/preview.jpg` by hand or draw a new layout for one mod: change `steamworks/preview/` and run `pwsh scripts/WorkshopPreview.ps1 -Mod <Name>`. The picture is a real game capture; the user rejected generated art as the main picture.
- Descriptions are friendly and simple, in every language: what the mod is in one or two sentences, features as lists, the default key and where to change it, no key tables. Korean uses 해요체. Change all five languages together.
- The footer of every description has a **Settings** line that names the way to the mod's page in the settings window, in the same words for every mod. `scripts/WorkshopListing.ps1` holds those words per language and warns about a description that differs, a missing language and a title without its mark. When the way to the settings changes, change it there and in every description, and run the script until it is quiet.
- Every description on Steam ends with the author's note and the Ko-fi link, which the user asked for. It is one file per language in `scripts/listing/note/`, shared by every mod, and `WorkshopListing.ps1` writes it at the end of each `desc/<language>.md`, under a comment line that marks it, and of each `.bbcode.txt`. Edit the note only in `scripts/listing/note/`, keep it out of `package.xml`, and do not change its wording without the user.
- The publish workflow uploads the mod and its thumbnail. It does not touch the title, the description or the gallery, and it ignores `steamworks/`: those go on the item page by hand, so say in your report which texts or pictures the user still has to paste or upload.
- The user asked for a check that tells them when Steam and `main` differ. The **Check Workshop listings** workflow (`.github/workflows/workshop-listing.yml`) compares the two every four hours, and when started by hand, with the Steam Web API key and keeps one issue per mod that differs, with the texts to paste per language; it closes the issue when they are equal. `scripts/docs/workshop-listing.md` describes it under "The check on GitHub".

The game's `DevTools.Source` directory contains a historical copy. Edit the sources in this repository.

## Commands

Run from the repository root with PowerShell 7 and the .NET SDK.

```powershell
pwsh scripts/Build.ps1              # Compile to scripts/out/ElinDevTools.dll
pwsh scripts/ApiCheck.ps1           # Check the built DLL against the installed game
pwsh scripts/CompatCheck.ps1        # Build every mod and check it against the installed game; CI runs it after each game update
pwsh scripts/qa/Verify.ps1          # Elin Kit command and save isolation tests; expect PASS
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/update-smoke.txt -Keep
pwsh scripts/qa/UiShots.ps1 -Script <file> -ExtraMod <Name>   # Load another built mod in the isolated player
pwsh scripts/qa/UiShots.ps1 -Script <file> -ExtraMod <Name> -OnlyRepoMods   # The same with every Workshop mod switched off
pwsh scripts/qa/UiShots.ps1 -Script <file> -ExtraMod <Name> -Speed 2        # The same at the game's double speed, for a quick check
pwsh scripts/qa/Play.ps1            # Open the isolated player in a window with every built mod of the repository, to try a build by hand
pwsh scripts/Build.ps1 -Install     # Build and install in the game's Package/ElinDevTools
pwsh scripts/Pack.ps1               # Build dist/ElinDevTools/ and a ZIP in scripts/out/
pwsh scripts/Build.ps1 -Mod <Name>  # Any script above except QA, for another mod in mods/
pwsh scripts/WorkshopPreview.ps1 -Mod <Name>   # Render the Workshop thumbnail package/preview.jpg from steamworks/preview/
pwsh scripts/WorkshopListing.ps1 -Mod <Name>   # Workshop descriptions as Steam BBCode beside each steamworks/desc/<language>.md, with checks
pwsh scripts/WorkshopListing.ps1 -Compare      # Say which titles and descriptions on Steam differ from the repository, per mod and language; exact with STEAM_WEB_API_KEY set
pwsh scripts/WorkshopStats.ps1 -Out <file.csv>  # Append every published mod's Workshop numbers; CI does it hourly, when GitHub starts the schedule, on the workshop-stats-data branch, which Pages shows as a dashboard
```

The scripts look for Elin in the Steam libraries. Override the location with `-GameRoot`, the `ELIN_ROOT` environment variable, or an `elin.local.json` file at the repository root containing `{"gameRoot":"..."}`.

## Repository language

Use English for the README, contributor instructions, developer documentation, verification records, packaged guides, code comments, developer tooling and Git history. Use English ASCII names for files and directories, including shipped files. Use English for identifiers, command IDs, scenario and script names, configuration keys, branches and commit messages. When renaming a path or identifier, search for its callers and documentation and update them together.

The mods are multilingual. Korean is the source language for in-game text and messages, and every Korean string literal in a mod's C# source needs an entry in each catalog under `src/i18n/`; the build checks this. Translate into every language the catalogs cover, and follow the wording of the game's own localization. Existing translation keys and saved scenario values are part of the compatibility contract. Preserve exact localized strings where a translation, fixture or assertion depends on them.

## Save safety

- Test only on save copies in the isolated player under `scripts/qa/`. Never run a test against a player's original save in place.
- QA folders under `%LOCALAPPDATA%\ElinDevTools\qa-*` and `ui-*` can contain junctions into the game installation. Interrupted runs may leave these attached. Use `Clear-QaRun` from `scripts/qa/QaCommon.ps1` before recursive cleanup.
- A mod that adds data to a save, such as an element or a flag, must leave the save loadable after the mod is removed.

## Game integration

- Update the mod's `touchpoints.json` whenever you add or change a Harmony target or reflected name.
- A mod must start even if a hook fails. Route every patch through the mod's guarded helper, named in its `AGENTS.md`, so failures are recorded. The helpers patch through `HamHooks` in `shared/HamCore`; the one exception is Elin Kit's `SandboxGuard.Hook`, which installs its hooks all or none. Avoid bare `harmony.Patch(AccessTools.Method(...))` calls.
- Decompiled game code in `%LOCALAPPDATA%\ElinDevTools\analysis-*` is for local reference. Keep it out of the repository.
- Only `scripts/Install.ps1` writes to the game installation. Let it handle a DLL locked by a running game.

## Before finishing

1. Run `pwsh scripts/Build.ps1 -Mod <Name>` and check for warnings.
2. Run `pwsh scripts/ApiCheck.ps1 -Mod <Name>` and resolve compatibility errors.
3. Run the checks the mod's `AGENTS.md` asks for.
4. After UI changes, capture the affected screen with `scripts/qa/UiShots.ps1` and open the image. Layout needs visual inspection.
5. Update the mod's `package/USAGE.md` when player-visible behavior changes, and add a line to the top section of its `CHANGELOG.md`. Never edit a patch number: each Workshop release assigns the next one and tags it `<Mod>/v<version>`. Change `version` (`<major>.<minor>`) in the mod's `mod.json` only when the developer asks, and start a matching `## <major>.<minor>` CHANGELOG section with it.
6. Report what you ran and what still needs testing. The isolated player cannot reproduce a physical pointer or Korean IME composition. Verify hover, map click targeting, drag and drop, and Korean text entry in a live game.

The user prefers to try working builds early. Once compilation and integration checks pass, install the build, identify outstanding checks and continue verification.
