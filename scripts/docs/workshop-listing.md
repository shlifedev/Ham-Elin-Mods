# Workshop listing: thumbnail, descriptions and pictures

Every published mod keeps the material of its Steam Workshop page in `mods/<Mod>/steamworks/`, so the pages look like one family and the next change starts from what is there. The folder is not shipped and is not part of the publish workflow: a change in it alone publishes nothing.

```text
mods/<Mod>/steamworks/
  desc/<language>.md     Title and description in the five listing languages: english, koreana, japanese, schinese, tchinese
  desc/<language>.bbcode.txt   The same description as Steam BBCode, ready to paste; written by WorkshopListing.ps1
  desc/titles.txt        The five titles; written by WorkshopListing.ps1
  images/                Pictures to upload to the item's gallery: gallery-1.jpg, gallery-2.jpg, ...
  preview/               Sources of the thumbnail
    preview.json         Title, subtitle, crop of the capture, chips
    capture.png          The game capture the thumbnail shows
    emblem.svg           The small emblem that tells this mod from the others
    figure.png           Optional: a character of the game for the medallion, cut from a capture
  shots.txt              Optional: the QA scenario that took the captures

scripts/listing/note/<language>.md   The author's note under every description on Steam, shared by all mods
```

## What reaches Steam, and how

| Part | Source | How it gets to Steam |
|---|---|---|
| Thumbnail | `mods/<Mod>/package/preview.jpg`, rendered from `steamworks/preview/` | The publish workflow uploads it with every release of the mod |
| Mod files and change note | `package/`, the DLL and `CHANGELOG.md` | The publish workflow; see [release.md](release.md) |
| Title and description, each language | `steamworks/desc/<language>.md`, as BBCode in `<language>.bbcode.txt` beside it | By hand on the item page |
| Gallery pictures | `steamworks/images/` | By hand on the item page |

The workflow never changes the title, the description or the gallery. To change those, edit the files here first and then the item page, so the repository stays the record of what is on Steam.

On the item page, **Edit title & description** has a language selector. English is the default text; choose Korean, Japanese, Simplified Chinese or Traditional Chinese there and paste that language's title and description. A language without a text of its own shows the English one.

Do not use Elin's **Publish** menu on an item that already exists unless you mean to: it sends the title and description of `package.xml` and replaces the English text on Steam.

## Commands

```powershell
pwsh scripts/WorkshopPreview.ps1 [-Mod <Name>]         # Render package/preview.jpg from steamworks/preview/
pwsh scripts/WorkshopPreview.ps1 -Mod <Name> -Draft     # Render to scripts/out/preview/ only, to look at it first
pwsh scripts/WorkshopListing.ps1 [-Mod <Name>]         # Descriptions as Steam BBCode beside each .md, with sizes and checks
pwsh scripts/WorkshopListing.ps1 -Mod <Name> -Clip koreana   # The same, and copy one language to the clipboard
pwsh scripts/WorkshopListing.ps1 -UpdatePackage        # Write the English description into package/package.xml
pwsh scripts/WorkshopListing.ps1 -Compare              # Say which titles and descriptions on Steam differ from the repository
pwsh scripts/WorkshopListing.ps1 -Mod <Name> -Compare -Detail   # One mod, with the lines that differ
pwsh scripts/WorkshopListing.ps1 -Compare -Report <folder>      # The same as files: result.json and <Mod>.md per mod that differs
```

`WorkshopPreview.ps1` needs Chrome or Edge, which it runs headless. Without `-Mod`, both scripts take every mod that has the folder.

`WorkshopListing.ps1` writes `<language>.bbcode.txt` beside each description and `titles.txt` with the five titles, in `steamworks/desc/`. The user asked for the BBCode to be kept where the descriptions are, so these files are in the repository: never edit them by hand, edit the `.md` and run the script, which marks every file it had to write again. Those are the texts to paste on Steam. It warns when a language is missing, when a file is not one of the five languages, when a title lacks its mark, when a description names the way to the settings in other words than the script has for that language, and when `package.xml` differs from the English description. A run without warnings means the listing follows the rules below. With `-Compare` it also reads what Steam has and says where it differs; see [Comparing with Steam](#comparing-with-steam).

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

| File | Language | Title on Steam | Way to the settings in the footer |
|---|---|---|---|
| `english.md` | English, the default | the title alone | `Esc menu → Ham → the first entry → <page>` |
| `koreana.md` | Korean | the title and `(한글지원)` | `Esc 메뉴의 Ham → 맨 위 'Ham 설정' → <page>` |
| `japanese.md` | Japanese | the title and `(JP Support)` | `Escメニューの Ham → いちばん上の項目 → <page>` |
| `schinese.md` | Simplified Chinese | the title and `(CN Support)` | `Esc 菜单的 Ham → 第一项 → <page>` |
| `tchinese.md` | Traditional Chinese | the title and `(CN Support)` | `Esc 選單的 Ham → 第一項 → <page>` |

A listing has these five languages and no other: the user set the list on 2026-12-07. Every mod has all five files, and a new mod gets all five. The mods themselves cover twelve languages; a player of another language reads the English page. Both Chinese pages carry `(CN Support)`, which is the mark the user puts on them on Steam.

`<page>` is the mod's name in the tree of the settings window, which is its title without Ham: `Auto Explore & Work`, `Smart Crafting`, `Smart Training`, `Ability Window+`, `Elin Kit`. The entry that opens the window is the first of **Ham** in the Esc menu, and the game names it in its own words (`_configOf`: `Ham 설정`, `Ham Config`, `Hamの設定`, `Ham设置`). The marks and the ways to the settings are also in the table at the top of `WorkshopListing.ps1`, which checks every description against them. When the way to the settings changes, change the table here, the one in the script and the **Settings** line of every description; the script names each file that still has the old words.

A mod with a guide (`package/Guide/topics.txt`) has a **Guide** line under the **Settings** line, which names the entry that opens the guide window in the same words for every mod, and one short section among the features. The script checks the words:

| File | Way to the guide in the footer |
|---|---|
| `english.md` | `Esc menu → Ham → Ham Guide` |
| `koreana.md` | `Esc 메뉴의 Ham → 'Ham 가이드'` |
| `japanese.md` | `Escメニューの Ham → Ham ガイド` |
| `schinese.md` | `Esc 菜单的 Ham → Ham 指南` |
| `tchinese.md` | `Esc 選單的 Ham → Ham 指南` |

The entry's name comes from the catalogs of the mod that adds it (`Ham 가이드`), so every mod with a guide translates it with these words.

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
- **No key tables.** Name the default key or the way to open the mod. Do not list every operation.
- **A short footer** after a rule, one bold label per line: how to open it or the default keys, settings, compatibility, languages, the tested game version, and for a mod that stores nothing in saves, that it can be removed at any time.
- **One Settings line, the same for every mod.** It is a line of its own in the footer: the way to the mod's page in the words of the table above, then one short sentence about what the player finds there, such as `**Settings**: Esc menu → Ham → the first entry → Smart Training. You can switch the contract off there`. Keep the way to the settings out of the other lines, so that it stands in one place per description.
- **Other mods.** When a mod does the work of other Workshop mods, name them and say that they may not be compatible because the behavior overlaps. Do not tell the player to turn them off.
- **Game terms** follow the game's own localization and the mod's catalogs in `src/i18n/`: the names of abilities, windows and buttons must be the ones the player sees in that language.
- Keep the languages in step: the same sections, bullets and facts in each.

The Korean text is the one the user reads and corrects; the Japanese and Chinese texts have not been reviewed by a native speaker. The game has no Traditional Chinese of its own, so `tchinese.md` follows the mod's `ZHTW` catalog and the Simplified text.

### The author's note

Every description on Steam ends with the same short note of the author and a link to support the mods on Ko-fi. The user asked for it on 2026-12-07 and set its wording: why the mods exist, that they will be maintained, and the link. It makes no promise about price; the user took a sentence that said the mods stay free out of the draft.

```text
scripts/listing/note/<language>.md    One file per listing language, the same for every mod
```

`WorkshopListing.ps1` writes the note at the end of each `desc/<language>.md`, under a comment line that marks it, and at the end of each `<language>.bbcode.txt`. The user asked for the note in both, so that a description file shows the whole text of the page. What stands under the mark belongs to the script: it is written again on every run, so never edit the note in a description file. The mod's own description is what stands above the mark, and only that goes into `package.xml`: the game's mod list does not show the note, and a change to it does not publish a new version of any mod.

To change the wording, edit the five files in `scripts/listing/note/`, run the script, which updates every `.md` and `.bbcode.txt`, and paste every description again: all of them changed. A note file starts with `---`, which becomes the rule above the note, and uses the Markdown of the descriptions. Keep the note to a label, two or three sentences and the link, under everything else: the page is about the mod.

## Gallery pictures

1920 x 1080 JPEG, each under 2 MB (Steam refuses more), named `gallery-1.jpg`, `gallery-2.jpg` and so on in the order they should appear. Each picture has a headline, one or more real captures and a line of explanation, in English, on the dark background of the thumbnail (`#1B1814`) with gold text. Compose them from fresh captures under `work/` and keep only the finished pictures in `steamworks/images/`. `WorkshopListing.ps1` lists their sizes.

## A new mod

1. Create the Workshop item as [release.md](release.md#add-a-mod) says and record its ID.
2. Add `steamworks/` with the thumbnail sources and render `package/preview.jpg`.
3. Write `desc/english.md`, run `WorkshopListing.ps1 -UpdatePackage`, then write the other four languages and run `WorkshopListing.ps1` until it has no warning.
4. After the first release, paste each language's title and description on the item page and upload the gallery pictures.

## Changing a listing

1. Change the five `.md` files under `steamworks/desc/` together, then run `pwsh scripts/WorkshopListing.ps1 -Mod <Name>`; add `-UpdatePackage` when the English text changed. Commit the `.bbcode.txt` files and `titles.txt` it wrote together with the `.md` files. A changed `package.xml` is part of the mod, so the mod gets a new version with the next merge into `main`; a change under `steamworks/` alone publishes nothing.
2. On the item page, open **Edit title & description**, choose each language and paste its title from `steamworks/desc/titles.txt` and its description from `<language>.bbcode.txt`, or use `-Clip <language>`. Paste the `.bbcode.txt`, never the `.md`: Steam shows Markdown as it is, with its `#` and `**`. Simplified Chinese (`schinese`) and Traditional Chinese (`tchinese`) are two entries of the selector; check that each holds its own text.
3. Run `pwsh scripts/WorkshopListing.ps1 -Compare` to see what is left. It ends with the list of mods and languages still to paste. After a merge into `main`, the [check on GitHub](#the-check-on-github) opens an issue per mod with the same list and the texts.

## Comparing with Steam

`WorkshopListing.ps1 -Compare` reads what Steam has and compares it with the repository, title and description, per mod and language. The user asked for a quick way to see where the two differ, because the texts are pasted by hand and drift. It sends nothing but the public item IDs and, when there is one, the key.

| Line | Meaning |
|---|---|
| `same` | The title and the description are the ones of the repository. |
| `DIFFERS` | The title, the description or both differ. `-Detail` lists the lines that are only on Steam and only here. |
| `NOT SET` | The language has no text of its own on Steam, which shows the English one there. |
| Steam also holds a text of its own in … | With a key: the item has a title or description in a language outside the five, left from an earlier listing. It is named and not compared. |
| Steam's automatic check of the item's text gave the result … | With a key: the item's `ban_text_check_result` is 50 or more. The pages that are shown have 5; the one item whose page Steam did not show on 2026-12-07 had 75, and 1 after its page came back. |
| The page is NOT SHOWN to the public | Without a key: Steam sends an error page for the item. It does that for a hidden item, and for a while after a title or description was changed, while it checks the new text. English is still compared; read the other languages later. |
| Steam refuses more pages for now (429) | Without a key: too many pages were asked for. The rest is listed under "Not read"; run the command again in a few minutes, for those mods only with `-Mod`. |

It reads Steam in one of two ways. Use the first whenever there is a key.

**With a Steam Web API key** in the `STEAM_WEB_API_KEY` environment variable (the key of [Workshop stats](release.md#workshop-stats)), every language comes from `IPublishedFileService/GetDetails` with `language=<number>`: one request per language for all mods. A full run is five requests for the comparison and one for each other language of Steam, to name a text left there: about thirty requests in ten seconds.

- The description comes back as the BBCode that was pasted, so the comparison is exact and the lines that differ are BBCode lines. It sees a text that was pasted as Markdown, a missing blank line and a title that differs only in case.
- An item whose page is not shown answers too.
- Steam returns the English text for a language that has none, and the `language` field of the answer names the language of the text it sent. That is how `NOT SET` and the texts in other languages are known. A number Steam does not know is answered as English.
- The numbers are in the `$languages` table of the script: 0 English, 4 Korean, 6 Simplified Chinese, 7 Traditional Chinese, 10 Japanese. A run on 2026-12-07 confirmed them.
- Never write the request URL to the output or a log: it holds the key. The script reports status codes only, and stops at once when Steam refuses the key (401 or 403).

**Without a key**, English comes from `ISteamRemoteStorage/GetPublishedFileDetails`, which needs none, and the other languages from the item's public page, `https://steamcommunity.com/sharedfiles/filedetails/?id=<id>&l=<language>`, one request per mod and language.

- Steam allows a few dozen pages in some minutes from a home connection and then answers 429 for every page for several minutes; a full run of five mods is twenty pages. From a GitHub runner it refused after about twenty pages on 2026-12-07. Do not add retries that ask again while it refuses.
- A page shows the text without its markup, so this comparison is by lines without their tags. It does not see a change that is only bold, a heading level or a link target. Steam writes the host of a link after it (`[ko-fi.com]`), which the script removes.

### The check on GitHub

The **Check Workshop listings** workflow (`.github/workflows/workshop-listing.yml`) runs `WorkshopListing.ps1 -Compare -Report` with the key every four hours, when a description or the author's note changes on `main`, and from **Actions → Check Workshop listings → Run workflow**. The user asked for a check that opens an issue with the texts per language when Steam and `main` differ, first once a day at dawn and then every four hours with a way to start it by hand.

- A mod that differs gets one issue labeled `workshop-listing`, **Workshop listing differs from the repository: \<name\> (\<item ID\>)**. Its body is `<Mod>.md` from the report, in the parts the user asked for: a table of the five languages that says which differ, without links to their sections, because the page of an issue scrolls back to the top after a link to an anchor in its text; for each language that differs the title on the Workshop and the title to paste, the lines of the description that differ at their place in the text, the description that is on the Workshop now and the one to paste, in blocks with a copy button; and at the end the Korean description as a page, to read what the listing says. The body is in Korean, which the user reads it in, with the languages named as Steam's language list names them in Korean; the title stays English, and the workflow finds the issue by it. Nothing is folded: the user found folded blocks tiresome to open and asked for a body that is easy to scan, so a red mark stands for what is on the Workshop, a green one for what to paste and a yellow one for the difference, with a rule between two languages. It names the commit that last changed the mod's texts, so the body stays the same until they change; the workflow checks out the whole history (with `filter: blob:none`) for that. GitHub takes 65,536 characters: a body over 60,000 leaves out what is on the Workshop now, and then the Korean text.
- The next runs find the open issue by the item ID in its title and rewrite its body when the differences changed. An edit sends no notification. When Steam shows what the repository has, the run closes the issue with a comment. A later difference opens a new one.
- A mod with a language that Steam did not answer for keeps its issue as it is.
- **Run workflow** with **dry_run** touches no issue and writes what it would open, with the bodies, to the run summary.
- The run fails when the secret `STEAM_WEB_API_KEY` is missing or refused. It warns when the `.bbcode.txt` files in the repository are behind their `.md`, and when Steam's text check marks an item.
- The check only reads. Writing the texts from CI was tried on 2026-12-07 and does not work: `IPublishedFileService/Update` takes a title, a description and a `language`, but Steam answers 401 for the Web API key, with the key in the body, in the query and with `input_json`, while the same key reads in the same run. SteamCMD sets the English text only, and `ISteamUGC::SetItemUpdateLanguage` needs a Steam client that is logged in. So the texts are still pasted by hand.
- The check was first planned to read the public pages in slices between 04:00 and 06:00, because Steam refuses many pages at once. With the key a run is about thirty requests whatever the number of mods (fifty items per request), so one run reads everything. GitHub runs schedules only from `main` and can start them late.
