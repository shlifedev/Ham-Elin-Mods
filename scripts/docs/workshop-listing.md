# Workshop listing: thumbnail, descriptions and pictures

Every published mod keeps the material of its Steam Workshop page in `mods/<Mod>/steamworks/`, so the pages look like one family and the next change starts from what is there. The folder is not shipped and is not part of the publish workflow: a change in it alone publishes nothing.

```text
mods/<Mod>/steamworks/
  desc/<language>.md     Title and description per language: english, koreana, japanese, schinese, tchinese
  images/                Pictures to upload to the item's gallery: gallery-1.jpg, gallery-2.jpg, ...
  preview/               Sources of the thumbnail
    preview.json         Title, subtitle, crop of the capture, chips
    capture.png          The game capture the thumbnail shows
    emblem.svg           The small emblem that tells this mod from the others
    figure.png           Optional: a character of the game for the medallion, cut from a capture
  shots.txt              Optional: the QA scenario that took the captures
```

## What reaches Steam, and how

| Part | Source | How it gets to Steam |
|---|---|---|
| Thumbnail | `mods/<Mod>/package/preview.jpg`, rendered from `steamworks/preview/` | The publish workflow uploads it with every release of the mod |
| Mod files and change note | `package/`, the DLL and `CHANGELOG.md` | The publish workflow; see [release.md](release.md) |
| Title and description, each language | `steamworks/desc/<language>.md` | By hand on the item page |
| Gallery pictures | `steamworks/images/` | By hand on the item page |

The workflow never changes the title, the description or the gallery. To change those, edit the files here first and then the item page, so the repository stays the record of what is on Steam.

On the item page, **Edit title & description** has a language selector. English is the default text; choose Korean, Japanese, Simplified Chinese or Traditional Chinese there and paste that language's title and description. A language without a text of its own shows the English one.

Do not use Elin's **Publish** menu on an item that already exists unless you mean to: it sends the title and description of `package.xml` and replaces the English text on Steam.

## Commands

```powershell
pwsh scripts/WorkshopPreview.ps1 [-Mod <Name>]         # Render package/preview.jpg from steamworks/preview/
pwsh scripts/WorkshopPreview.ps1 -Mod <Name> -Draft     # Render to scripts/out/preview/ only, to look at it first
pwsh scripts/WorkshopListing.ps1 [-Mod <Name>]         # Descriptions as Steam BBCode in scripts/out/listing/<Mod>/, with sizes
pwsh scripts/WorkshopListing.ps1 -Mod <Name> -Clip koreana   # The same, and copy one language to the clipboard
pwsh scripts/WorkshopListing.ps1 -UpdatePackage        # Write the English description into package/package.xml
```

`WorkshopPreview.ps1` needs Chrome or Edge, which it runs headless. Without `-Mod`, both scripts take every mod that has the folder.

## Thumbnail

One layout for every mod. The user chose it after rejecting generated icon art as the main picture: the thumbnail shows the real game.

- 1024 x 1024 JPEG, under 1 MB (SteamCMD refuses more).
- A real capture of the mod at work fills the whole picture. Take it in English, with the mod's most recognizable screen.
- The title in two lines on top: the name (`title`, 136 px) and what it is (`subtitle`, 72 px), in Georgia bold, gold `#F3DDA8`. Keep the first line to about twelve characters so it fits.
- A round emblem of 112 px under the title, between two thin rules. It is the one part that differs in kind between mods, so that the pages can be told apart at thumbnail size.
- A mod about a character of the game can show that character there. `figure` names a square picture cut from a capture, such as the portrait in a conversation; it fills a medallion of 192 px in the place of the emblem, and the emblem becomes a badge of 64 px on the medallion's edge. The user asked for this for Smart Training: the trainer's face says what the mod is about before the title is read. The medallion takes room from the capture, so show the window smaller (a wider `crop`) and start it under the medallion.
- Three or four feature chips at the bottom: one or two words each, the features a player looks for.
- A thin gold frame, 16 px from the edge, and dark gradients behind the title and the chips.

The layout itself is the HTML in `scripts/WorkshopPreview.ps1`. Change it there, for every mod at once, and render them all again.

`preview.json`:

```json
{
  "title": "Ham Auto",
  "subtitle": "Explore & Work",
  "capture": "capture.png",
  "crop": {"x": 690, "y": 365, "width": 717},
  "veil": false,
  "chips": ["Explore", "Repeat", "Area work", "Farming help"]
}
```

| Key | Meaning |
|---|---|
| `crop` | The square part of the capture to show, in capture pixels: its left edge, its top edge and its width. It is scaled to 1024. `y` may be negative, which pushes the capture down so that its top lies under the title. |
| `veil` | `true` darkens the band behind the title. Use it when the capture has text or panels in that part. |
| `figure` | Optional. A square picture in `steamworks/preview/` for the medallion; its middle is shown as a circle. Leave it out for the plain emblem. |
| `chips` | The labels at the bottom. Check in the render that they fit on one line. |

`emblem.svg` is drawn in a 100 x 100 box with the centre at 50,50, flat shapes only, in the palette of the layout: gold `#F3DDA8`, amber `#E8B84A`, ring `#CEB070`, dark `#1B1814`. It is shown at 76 px, so use strokes of 6 or more and no fine detail. The emblems so far: two arrows round a compass needle (Ham Auto), an ability card with a spark (Ability Window+), a hammer over an anvil (Smart Crafting), an open book under an arrow that points up (Smart Training), a map tile with a cursor (Elin Kit).

To make or change a thumbnail:

1. Capture the game at 2560 x 1440 in English: `pwsh scripts/qa/UiShots.ps1 -Script <scenario> -ExtraMod <Name> -OnlyRepoMods -Width 2560 -Height 1440 -Keep`. Keep the scenario as `steamworks/shots.txt` when it is specific to the pictures. The test window takes the place of the desktop's pointer for its own, so a row under it is lit or shows its tooltip in the capture: put `mouse|move|2300|420` and `wait|40` before each `shot`, which rests the pointer over the empty right of the screen and lets the light of the row it left fade out. A save keeps the names of the language it was made in, such as the name of a character in a conversation; give those an English name with a test step where the picture shows one (`train-name` in Ham Smart Training). `widget-off|QuestTracker` closes the quest tracker, whose text stands right of a window in the middle of the screen and shows in a wide `crop`.
2. Put the capture in `steamworks/preview/capture.png`, write `preview.json`, and draw `emblem.svg`.
3. Run `pwsh scripts/WorkshopPreview.ps1 -Mod <Name> -Draft` and open `scripts/out/preview/<Name>.jpg`. Check that the title fits, that nothing important hides under the title or the chips, and that the picture still reads when it is small. Adjust `crop` and `veil` and render again.
4. Run it without `-Draft` to write `package/preview.jpg`. `preview.jpg` must be in `packageFiles` of `mod.json`, or neither the game nor the workflow sees it.
5. The thumbnail on Steam changes with the next release of the mod, which the changed `preview.jpg` triggers after the merge into `main`.

## Descriptions

One file per language, named after the language's Steam code:

| File | Language | Title suffix on Steam |
|---|---|---|
| `english.md` | English, the default | none |
| `koreana.md` | Korean | `(한글지원)` |
| `japanese.md` | Japanese | `(JP Support)` |
| `schinese.md` | Simplified Chinese | none |
| `tchinese.md` | Traditional Chinese | none |

The listings are translated into these languages only. The mods themselves cover twelve. Traditional Chinese came with Ham Smart Training, for which the user asked for it; the four older mods have the first four files, and `WorkshopListing.ps1` converts whichever files a mod has. Write all five for a new mod.

A file is Markdown that `WorkshopListing.ps1` converts to Steam BBCode:

```markdown
# Ham Ability Window+ (JP Support)

One or two sentences that say what the mod is.

## Features

### A group

- One feature
- Another feature

---

**Key**: K by default. ... \
**Languages**: ...
```

The first line is the item's title in that language. `## ` and `### ` become `[h2]` and `[h3]`, `- ` lines a `[list]`, `---` a rule, `**bold**` `[b]`, and `[text](https://...)` a link. End a footer line with a backslash to keep its line break in Markdown; Steam keeps every line break anyway. Steam takes 8,000 characters per description.

The English description is also the `<description>` of `package/package.xml`, which the game shows in its mod list. `WorkshopListing.ps1` warns when the two differ and `-UpdatePackage` copies it over.

### Style

The user set this style for the listings. It applies to every language.

- **Friendly and simple.** Write to the player, in short sentences. Korean uses 해요체 (`~해요`, `~할 수 있어요`), not the terse `~한다` of in-game text and not `~합니다`. Japanese uses です・ます. Chinese and English use plain, warm sentences with "you".
- **Open with what the mod is**, in words a player of any RPG knows: "Adds a large ability window like the one you know from other RPGs", not a list of internals.
- **Features as lists.** A mod with many features has a `## Features` section with a `### ` group per area and a few bullets in each. A small mod has one list under one heading.
- **No key tables.** Name the default key or the way to open the mod, and where to change it: the settings window of the Ham mods, which the first entry of Ham in the Esc menu opens, under the mod's name. Do not list every operation.
- **A short footer** after a rule, one bold label per line: how to open it or the default keys, settings, compatibility, languages, the tested game version, and for a mod that stores nothing in saves, that it can be removed at any time.
- **Other mods.** When a mod does the work of other Workshop mods, name them and say that they may not be compatible because the behavior overlaps. Do not tell the player to turn them off.
- **Game terms** follow the game's own localization and the mod's catalogs in `src/i18n/`: the names of abilities, windows and buttons must be the ones the player sees in that language.
- Keep the languages in step: the same sections, bullets and facts in each.

The Korean text is the one the user reads and corrects; the Japanese and Chinese texts have not been reviewed by a native speaker. The game has no Traditional Chinese of its own, so `tchinese.md` follows the mod's `ZHTW` catalog and the Simplified text.

## Gallery pictures

1920 x 1080 JPEG, each under 2 MB (Steam refuses more), named `gallery-1.jpg`, `gallery-2.jpg` and so on in the order they should appear. Each picture has a headline, one or more real captures and a line of explanation, in English, on the dark background of the thumbnail (`#1B1814`) with gold text. Compose them from fresh captures under `work/` and keep only the finished pictures in `steamworks/images/`. `WorkshopListing.ps1` lists their sizes.

## A new mod

1. Create the Workshop item as [release.md](release.md#add-a-mod) says and record its ID.
2. Add `steamworks/` with the thumbnail sources and render `package/preview.jpg`.
3. Write `desc/english.md`, run `WorkshopListing.ps1 -UpdatePackage`, then write the other four languages.
4. After the first release, paste each language's title and description on the item page and upload the gallery pictures.
