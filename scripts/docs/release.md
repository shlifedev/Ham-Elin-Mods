# Installation, distribution and versions

Every mod in `mods/<Mod>/` is built, packaged and published on its own. The scripts take `-Mod <Name>` and default to `HamElinKit`. `mods/<Mod>/mod.json` holds what differs between mods:

| Key | Meaning | Elin Kit |
|---|---|---|
| `name` | Display name in change notes and logs | `Elin Kit` |
| `version` | `<major>.<minor>` series; releases add the patch number | `2.1` |
| `assembly` | DLL file name | `ElinDevTools` |
| `namespace` | C# namespace of the mod's sources and of the generated `BuildInfo` class. Always the folder name | `HamElinKit` |
| `resourcePrefix` | Prefix of embedded translation and flag resources, which `HamText` reads the catalogs by. Always the folder name | `HamElinKit` |
| `packageFolder` | Folder name under the game's `Package/` and in `dist/` | `ElinDevTools` |
| `packageFiles` | Files from `mods/<Mod>/package/` shipped to the Workshop | `package.xml`, `preview.jpg`, `USAGE.md`, `flag-icons-LICENSE.txt` |
| `packageFolders` | Optional. Folders of `mods/<Mod>/package/` shipped whole, with everything under them | `Guide` |
| `workshopItemId` | Numeric Steam Workshop item ID; public, not a secret | `3850632655` |
| `shared` | Folders under `shared/` compiled into this mod; see "Shared code" in the root `AGENTS.md` | `HamMenu`, `HamCore` |
| `formerNames` | Optional. The names the folder had at earlier releases; see [Rename a mod's folder](#rename-a-mods-folder) | none |

## Install locally

```powershell
pwsh scripts/Build.ps1 -Install
pwsh scripts/Build.ps1 -Mod <Name> -Install
```

The installer copies `scripts/out/<assembly>.dll`, the package files and the `packageFolders` to `<game>\Package\<packageFolder>`; an installed package folder is replaced, so a file removed from the repository goes from the game too. For Elin Kit that is `scripts/out/ElinDevTools.dll` and `<game>\Package\ElinDevTools`. If the game has mapped the DLL, the installer moves that copy to `%LOCALAPPDATA%\ElinDevTools\backup\<assembly>-loaded-<timestamp>.dll` before installing the replacement. Restart the game to pick up the new build.

`reserved-keys.txt` lists keys reserved on the machine. The installer preserves an existing file. Check `<game>\BepInEx\LogOutput.log` for the plugin load and readiness lines. An example from the reference build:

```text
[Info   :   BepInEx] Loading [Elin Kit 2.0.0]
[Info   :  Elin Kit] READY  pages=38  commands=148  catalogs=48  built-for=EA 23.362 Patch 1
```

Launch via Steam (`steam://rungameid/2135150`). On the development installation, `-dev` used the function keys for debugging, so the shortcut reported in the log was `BackQuote`.

## Package a release

From the repository root, run `pwsh scripts/Pack.ps1 [-Mod <Name>]`. It builds the current source and checks game API compatibility before producing both outputs.

| Purpose | Path |
|---|---|
| Workshop content folder | `dist/<packageFolder>/` |
| Manual-install ZIP | `scripts/out/<packageFolder>-<mod version>-for-<game version>.zip` |
| Change note preview | `scripts/out/<Mod>/changenote.txt` |

The payload contains `<assembly>.dll`, the `packageFiles` of `mod.json` and the `packageFolders` with everything under them. Translations and flag images are embedded in the DLL. When adding a shipped file, put it in `mods/<Mod>/package/` and add it to `packageFiles`; a folder of files that belong together, such as the guide pages in `Guide`, goes in `packageFolders`. `scripts/PublishWorkshop.ps1` refuses a payload with anything else in it, an empty file or a link. The game reads some folder names of a package itself (`Actor`, `Lang`, `LangMod`, `Map`, `Map Piece`, `Portrait`, `Sound`, `TalkText`, `Texture`, `Texture Replace`), so do not give a shipped folder one of those names. To repackage a verified binary, pass `-Dll <path>`. Manual installation uses the extracted `<packageFolder>` folder under the game's `Package/` directory.

## Steam Workshop

Work on `dev` and merge a pull request into `main`. Pull requests and pushes to `dev` run the **CI** workflow (`.github/workflows/ci.yml` → `scripts/CiCheck.ps1`) on Linux without needing Elin or Steam credentials: it validates `mod.json`, package files and folders, XML/JSON syntax, translations, `CHANGELOG.md` release notes, Guide pages and Workshop listing sync, and previews which mods would be published on merge.

Each push to `main` triggers **Publish to Steam Workshop**:

1. **Plan (`ubuntu-latest`, no Steam secret).** For each mod, the workflow finds its newest release tag `<Mod>/v<version>` and selects mods whose files under `mods/<Mod>/`, `scripts/Build.ps1` or `shared/` folders changed since that tag. What is not shipped is excluded: `mods/<Mod>/steamworks/`, `AGENTS.md`, `CLAUDE.md`, `touchpoints.json` and `CHANGELOG.md` (`Get-ModInputs` in `scripts/Common.ps1`). Mods without a `workshopItemId` are listed as skipped. When no publishable mod changed, or when `main` already moved to a newer commit, the run stops without starting a Windows runner or installing the game.
2. **Install & Pack (`windows-latest`, `steam-workshop` environment).** It downloads the Windows version of Elin from Steam (app `2135150`) once via `.github/actions/setup-steamcmd` (serialized with **Check Elin updates** through the shared `steam-account-login` concurrency group) and runs `Pack.ps1` for every planned mod before uploading any, so a shared-code breakage never leaves a half-published release. The manual-install ZIPs are also saved as a workflow artifact.
3. **Publish.** For each planned mod it updates `workshopItemId` with `dist/<packageFolder>/`, creates the tag `<Mod>/v<version>` on the published commit (with retries), and creates a GitHub Release on that tag with the manual-install ZIP. A failure in one mod does not stop the others; the run fails at the end and names them.

The change note lists the CHANGELOG entries added since the previous release, followed by the short commit SHA; see [Release notes](#release-notes). The workflow preserves the existing Workshop title, tags, description and visibility. A mod that ships `preview.jpg` gets it as the item's thumbnail with every release, so change the thumbnail by rendering `mods/<Mod>/package/preview.jpg` again with `scripts/WorkshopPreview.ps1`; the file must stay under 1 MB. Titles, descriptions in each language and gallery pictures are kept in `mods/<Mod>/steamworks/` and go on the item page by hand; see [Workshop listing](workshop-listing.md). Local builds and pushes to `dev` do not publish.

To publish without a change, for example after a game update, use **Actions → Publish to Steam Workshop → Run workflow → main** and set **mods** to `all` or to a list such as `HamElinKit`. The default, `changed`, retries whatever has not been published yet. A run whose commit is no longer the tip of `main` skips publishing, because the newer run behind it publishes the same changes.

### Add a mod

1. Create `mods/<Name>/` with `mod.json`, `src/`, `package/` and `CHANGELOG.md` headed `## <major>.<minor>`, matching `version` in `mod.json`. Give it its own BepInPlugin GUID, Harmony ID, `assembly`, package `<id>`, local data folder and translation key prefix. Use `BuildInfo.ModVersion` as the BepInPlugin version and the `name` of `mod.json` as the BepInPlugin name, so the lines of `HamLog` stand under the same name in the log. List in `shared` the units the mod needs, as the table under "Shared code" in the root `AGENTS.md` says, and use their classes: `HamCore` always, `HamMenu` for an entry in the Esc menu or a hotkey, `HamOptions` with `HamMenu` for settings, `HamAbility` for an ability the character always knows, and `HamMarkdown` with `HamMenu` for a guide. Add `touchpoints.json` for its Harmony targets, an `AGENTS.md` with the rules of that mod, a `CLAUDE.md` that imports it, and a row in the mod table of the root `AGENTS.md`. `mods/HamSmartCrafting/` is a small example.
2. Create the Workshop item once with Elin's **Publish** menu, as in the setup below, and record its numeric ID as `workshopItemId`. Until then the workflow skips the mod with a warning.
3. Once the Workshop item exists, add a row to the mod table in `README.md` with its Workshop link and player guide.
4. Give the mod its `steamworks/` folder with the thumbnail sources, the descriptions and the gallery pictures, as [Workshop listing](workshop-listing.md#a-new-mod) says.

### Rename a mod's folder

A folder is named after the mod's title on the Workshop. The namespace and the resource prefix are the folder name, so they change with it. What players have on disk does not: `assembly`, `packageFolder`, the `<id>` in `package.xml`, the BepInPlugin GUID, the Harmony ID and the data folder stay as they were released. `mods/HamSmartCrafting/` builds `HamSmartAbilities.dll` for that reason, `mods/HamAbilityWindow/` builds `HamImproveAbilityWindow.dll` and `mods/HamAutoExploreWork/` builds `HamAuto.dll`.

1. Check that nothing a player keeps holds the namespace: a type name written to a save or a config file would no longer be found. The three mods renamed on 2026-12-07 held none: an ability is registered by its alias, and a data folder is named with a quoted string.
2. Run `git mv mods/<Old> mods/<New>`. Windows refuses to rename a folder while a window of the file explorer shows a folder inside it; close the window, or move the entries of the folder one by one. Set `namespace` and `resourcePrefix` in `mod.json` to the new name. Add the old name to `formerNames` there. Release tags are `<folder>/v<version>`, and with that entry the tags made under the old name still count: the patch numbers go on, the next release is compared with the last one, and its change note leaves out what was already published. Without it the mod would start again at patch 0 with its whole CHANGELOG as the note. Never give a new mod a name that stands in another mod's `formerNames`.
3. Change the namespace in the sources, the type names in QA steps (`call|<New>.Automation|Run|...` in `scripts/qa/scenarios/` and in `steamworks/shots.txt`), the mod names given to scripts (`-Mod`, `-ExtraMod`) and the paths in the documentation. Quoted strings with the old name in the sources are names on players' disks and stay.
4. Build every mod with `pwsh scripts/CompatCheck.ps1` and run the mod's scenario.

The merge publishes the renamed mod as its next patch, because every file under its folder is new to Git at that path, and any other mod whose own files had to change, such as an `AGENTS.md` that names the folder in a command. The rows of the [Workshop stats](#workshop-stats) carry the folder name in `mod`, so they change name there; `item_id` stays.

### One-time setup

1. Use a Steam account that owns Elin and the Workshop items. If an item already exists, copy its numeric ID from its Steam Community URL (`?id=…`) into `workshopItemId`. For a new item, use Elin’s **Publish** menu once so the game records the package ID as a Workshop tag. Place the clean, verified package under the game's `Package/` directory, review its contents, title, author, description and visibility, and accept the Steam Workshop agreement. You can use a private or unlisted item to test the first update.
2. Install Valve's Windows SteamCMD in a separate directory outside the repository. From that directory, run `.\steamcmd.exe +login YOUR_STEAM_LOGIN`. Enter the password and Steam Guard code at the Steam prompt, type `info`, then `quit`. Verify that `.\steamcmd.exe +login YOUR_STEAM_LOGIN +quit` succeeds without prompting again. Use the resulting SteamCMD `config/config.vdf` for the secret below.
3. In GitHub **Settings → Environments → steam-workshop**, configure the following values. The environment allows deployment from the `main` branch. Workshop item IDs live in each `mod.json`, not in GitHub settings.

| Type | Name | Value |
|---|---|---|
| Environment variable | `STEAM_USERNAME` | Account login name used by SteamCMD |
| Environment secret | `STEAM_CONFIG_VDF_BASE64` | Base64 of the authenticated SteamCMD `config/config.vdf` |

The workflow declares `contents: write` so that its `GITHUB_TOKEN` can create release tags. A tag ruleset that blocks tag creation by GitHub Actions breaks the release numbering.

The **Check Elin updates** workflow uses the same environment to install each new game build and download the published mods. It logs in only when Steam reports a new build. See [Automatic update check](game-update.md#automatic-update-check).

From the SteamCMD directory, the GitHub CLI can set the secret directly without printing it or creating a second copy on disk:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path 'config/config.vdf').Path)) |
    gh secret set STEAM_CONFIG_VDF_BASE64 --repo shlifedev/HamElinMods --env steam-workshop
```

The config contains a login token. Keep it out of Git, build artifacts and support messages. If Steam expires or revokes the session, repeat the login and replace the secret. A run that starts before setup is complete reports which settings to configure.

`PublishWorkshop.ps1` treats an upload as successful when SteamCMD exits with 0, prints no `ERROR!` line and confirms the upload. The confirmation is a `Success.` line, usually `Committing update...Success.`, or, because a redirected SteamCMD on Windows can drop its last lines, Steam's `logs/workshop_log.txt` recording `Uploaded new content` and `Upload finished for workshop item` for this upload without `Reverting to previous content`. When it fails, it reports the SteamCMD stages it saw. If a run uploads a mod and then fails before tagging it, create the tag `<Mod>/v<version>` on that commit by hand, or the next run publishes the same version again.

Valve documents `workshop_build_item` for **testing**. Confirm the end-to-end update on the intended item and verify the installed mod from a subscription before relying on this unattended publishing route. [Workshop upload behavior](https://partner.steamgames.com/doc/features/workshop/implementation#SteamCmd) · [SteamCMD authentication for CI](https://partner.steamgames.com/doc/sdk/uploading#using_steampipe_in_a_ci_environment)

### Workshop stats

An item page shows only the current numbers, so the **Record Workshop stats** workflow (`.github/workflows/workshop-stats.yml`) keeps the history. From **Actions → Record Workshop stats → Run workflow** (or an external scheduler) and via an hourly fallback schedule (which skips when a record was already written within the last 50 minutes), it runs `scripts/WorkshopStats.ps1` for every mod with a `workshopItemId` and appends one row per mod to `workshop-stats.csv` on the `workshop-stats-data` branch. The first run creates an orphan branch so data commits stay out of `main` and `dev`. The run summary shows the latest numbers and the change over the last 24 hours (computed from the trailing window of the CSV so runtime stays constant as the file grows). GitHub runs schedules only from `main`, starts them late and, when it is busy, skips them for hours; run the workflow by hand when you need a fresh row.

The [Workshop dashboard](https://shlifedev.github.io/HamElinMods/) reads the CSV directly from GitHub Raw on `workshop-stats-data`. A new record needs no Pages deployment. The **Deploy Workshop dashboard** workflow (`.github/workflows/workshop-dashboard.yml`) publishes only `scripts/stats/` when files there change on `main` or when run manually from `main`.

The table groups rows by `item_id` and uses the newest `mod` name. Each mod starts at its first sample in the selected range. Select a row to highlight the mod in the charts, see its daily, hourly or individual records and compare it with a second mod. The previous period appears when the first readings in both periods and the latest reading are within an hour of their respective boundaries. The table shows the observed times. The **All** range has no previous period.

- **Conversion** divides lifetime subscribers by unique visitors. The table shows changes in percentage points. **New / visitors** divides the increase in lifetime subscribers by the increase in visitors over the same period. Those increases can involve different people. A zero or missing visitor increase leaves the ratio blank.
- **Inactive** counts lifetime subscribers minus current subscribers. Its change includes returning subscribers, so it can fall. Steam's snapshots cannot identify every unsubscribe event.
- The collector also saves public GitHub release tags and publication times in `releases.json` on the data branch. The dashboard matches tags to current and historical mod names. Dashed lines mark GitHub publication, which follows the Workshop upload. If the release lookup fails, the collector keeps the previous index and still records the statistics.

To switch from branch publishing, allow `main` under **Settings → Environments → github-pages → Deployment branches and tags** and select **GitHub Actions** under **Settings → Pages → Build and deployment → Source**. Keep the data branch and the external scheduler in place. If the workflow already reached `main` before the switch, run **Deploy Workshop dashboard** once on `main`. Check that the next record appears on reload without another Pages deployment.

To preview locally, serve a copy of `scripts/stats/index.html` with `workshop-stats.csv` and optionally `releases.json` over HTTP on localhost. Get the files with `git show origin/workshop-stats-data:workshop-stats.csv` and `git show origin/workshop-stats-data:releases.json`. The browser cannot load them from a `file://` address.

| Column | Item page | Steam field |
|---|---|---|
| `visitors` | Unique visitors | `views` |
| `subscribers`, `subscribers_lifetime` | Current subscribers, total unique | `subscriptions`, `lifetime_subscriptions` |
| `favorites`, `favorites_lifetime` | Current favorites, total unique | `favorited`, `lifetime_favorited` |
| `followers`, `followers_lifetime` | Followers | `followers`, `lifetime_followers` |
| `votes_up`, `votes_down`, `score` | Ratings | `vote_data` |
| `comments` | Comments | `num_comments_public` |

The first three come from `ISteamRemoteStorage/GetPublishedFileDetails`, which needs no key. The rest come from `IPublishedFileService/GetDetails`, which needs a Steam Web API key from <https://steamcommunity.com/dev/apikey> in the repository secret `STEAM_WEB_API_KEY`. Without it, or when that call fails, those columns stay empty and the other numbers are still recorded. The **Check Workshop listings** workflow reads the titles and descriptions with the same key; see [The check on GitHub](workshop-listing.md#the-check-on-github). Set the secret without printing it:

```powershell
gh secret set STEAM_WEB_API_KEY --repo shlifedev/HamElinMods
```

To record into a local file, run `pwsh scripts/WorkshopStats.ps1 -Out work/workshop-stats/workshop-stats.csv`.

## Release notes

`mods/<Mod>/CHANGELOG.md` records player-facing changes, newest first, in one section per `<major>.<minor>` series. Write it in English, like the Workshop listing. Add entries to the top section with the change, on `dev` or before the pull request into `main`.

```markdown
## 2.1

### Cheats
- **Medals**: collect the hidden medals of the current map.
```

- The top section heading must be `## <major>.<minor>` and equal `version` in `mod.json`. `Pack.ps1` and the publish workflow stop otherwise.
- A release's change note lists the entries of the top section that were not in the CHANGELOG at the previous release tag, under their `### ` subheadings. An edited entry counts as new. The first release of a mod lists the whole section.
- A release without new entries gets the note `Maintenance update.`. `Pack.ps1` warns about it, and so does `CiCheck.ps1` on a pull request as soon as shipped files of a mod differ from its last release while its top section has no new line. That is right for a change players cannot see, such as a refactoring; for anything else, add the line. Never write a placeholder such as "Bug fixed.": say what was fixed.
- Use each `### ` subheading once in the top section. Move a line to merge two sections, word for word: an entry that was reworded is announced again.
- The release plan and the change notes need git and the release tags. Without a repository, or with a tag that is not there (a shallow clone), `Get-ReleasePlan` and `Get-ReleaseNotes` stop instead of treating every mod as never released.
- `Get-ReleaseNotes` in `scripts/Common.ps1` converts `- ` bullets with indented continuation lines, `### ` subheadings, `**bold**` and `` `code` `` to Steam BBCode. Double quotes become single quotes and backslashes become slashes because SteamCMD reads the note from a quoted VDF value. The note must stay under 7,500 characters.
- Steam keeps each change note; the item owner can edit or delete one on the Change Notes tab.

## Versioning

A mod version is `<major>.<minor>.<patch>`.

- `<major>.<minor>` changes only when a developer edits `version` in `mods/<Mod>/mod.json` and starts a matching `## <major>.<minor>` CHANGELOG section.
- `<patch>` is assigned by the release: one more than the newest `<Mod>/v<major>.<minor>.*` tag, or `0` for a new series. Nobody edits it.
- `Build.ps1` writes the version into the generated `BuildInfo.ModVersion`, which the BepInPlugin attribute uses. Local builds get the version the next release would get, based on the tags fetched locally.

| Change | Who changes it | Example |
|---|---|---|
| Any published change | The workflow | 2.1.4 → 2.1.5 |
| New feature or screen | Developer: `"version": "2.2"` | 2.1.5 → 2.2.0 |
| Replacement of the UI or command model | Developer: `"version": "3.0"` | 2.2.3 → 3.0.0 |

Elin reads `<version>` in `mods/<Mod>/package/package.xml` as the target game version, not the mod version. Use `0.23.362` for EA 23.362 Patch 1. The isolated player skipped a package marked `0.1.0` as intended for an older game. Update this field when the supported game version changes.

`Build.ps1` generates `scripts/out/<Mod>/BuildInfo.g.cs` with the mod name, resource prefix, mod version, game version string, `Elin.dll` MVID and build time. The file holds them twice: as `HamShared.HamBuild`, which the sources under `shared/` read, and as `BuildInfo` in the mod's own namespace. Elin Kit's Settings & mods page displays the game version and diagnostics. The other mods log `READY  version=…  built-for=…  failed-hooks=…` through `HamMod.Ready`, and a second line `GAME BUILD …` when the running game is not the build they were compiled against.

## Before release

These are the steps for Elin Kit. Another mod follows "Before finishing" in the root `AGENTS.md` and the checks in its own `AGENTS.md`.

1. Run `pwsh scripts/Build.ps1` and check for warnings.
2. Run `pwsh scripts/ApiCheck.ps1` and resolve any problems.
3. Require `PASS` from `pwsh scripts/qa/Verify.ps1`.
4. Run `pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/update-smoke.txt -Keep`. Check the self-test and open the captures.
5. Check `mods/HamElinKit/package/USAGE.md` against player-visible behavior and add the changes to the top section of `mods/HamElinKit/CHANGELOG.md`. Record what you tested in `scripts/docs/VERIFICATION.md`.
6. Install and complete the live checks in step 7 of the [game update guide](game-update.md).

## Rollback or removal

The historical 1.0.0 form-based DLL was backed up at `%LOCALAPPDATA%\ElinDevTools\backup\ElinDevTools-1.0.0.dll`. Installer backups in the same directory use `ElinDevTools-loaded-*.dll` or `ElinDevTools-2.0.0-loaded-*.dll`. Removing `<game>\Package\ElinDevTools` uninstalls the mod. Experiment save slots and `ElinDevTools/sandboxes` remain in the user data directory.

After renaming a mod's `packageFolder`, remove the folder installed under the former name with `pwsh scripts/Install.ps1 -RemovePackage <FormerFolder>`. It refuses a folder that a current mod uses or whose `package.xml` names another author. Two copies of one mod must not load together.
