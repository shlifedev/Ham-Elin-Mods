# Ham Guide instructions

These rules apply to `mods/HamGuide/` and add to the repository instructions in the root `AGENTS.md`. The mod shows guide pages written in Markdown in a window of its own. Its purpose is to explain content of Elin that players rarely find out about, such as genes, brain cells and runes.

The mod is a prototype. It has no Workshop item and no `workshopItemId`. Do not publish it unless the developer asks. The pages under `package/Guide/` are test pages for the renderer, not the guide itself.

## The look

The developer asked for pages that look like Markdown on the web, not like the game: "진짜 엘린같은 느낌은 필요없어요, 진짜 마크다운을 웹으로 보는거랑 비슷한 느낌". A first version drew the pages with the parts of the game's help window, and the developer rejected it as ugly. So the window does not borrow the game's parchment, fonts or frames. It follows GitHub's light theme: a white page, Segoe UI and Malgun Gothic, headings with a rule, gray code cards, thin table borders, GitHub's alerts. Keep it that way, and compare a change with how GitHub shows the same Markdown.

## Source map

The renderer and the window are the shared unit `shared/HamMarkdown`, which this mod lists in `mod.json`, so a later mod can show a guide the same way. This mod holds only its entry and its book.

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, the **Ham Guide** entry under Ham in the Esc menu (`HamGuideWindow.Door`), the book (`HamGuideBook`: package id, title, Guide folder) and the words of the window in the language the guide shows |
| `src/Automation.cs` | Test entry for the QA harness; forwards every step to `HamGuideWindow.Automate` with this mod's book |
| `shared/HamMarkdown/HamMarkdown.cs` | The unit's entry and how a mod uses it |
| `shared/HamMarkdown/HamGuideWindow.cs` | The window: a game layer with the sidebar of pages, the menu of the guides of installed mods, the breadcrumb, the language menu, the close button and the scrolling page; the entry in the Esc menu (`Door`); the home with a card per guide and the badge of a guide not seen; the test steps (`hooks`, `fonts`, `open`, `close`, `state`, `expect`, `books`, `book`, `home`, `menu`, `seen`, `doors`, `lang`, `lang-menu`, `scroll`, `clips`, `fold`, `copy`, `link`, `hover`, `dump`) |
| `shared/HamMarkdown/HamGuidePages.cs` | `HamGuideBook`; `HamGuideLanguage`, the language the guide shows and the file that keeps the player's pick; `HamGuideSeen`, the guides the player has seen; where the pages of a book are in that language: `topics.txt`, page titles and ids |
| `shared/HamMarkdown/HamMdParser.cs` | Block parser: headings, paragraphs, lists, quotes, callouts, fenced code, pipe tables, rules, images |
| `shared/HamMarkdown/HamMdInline.cs` | Inline marks, entities and links to TextMeshPro rich text |
| `shared/HamMarkdown/HamWebView.cs` | Draws the blocks of a page; link clicks, the copy button, folding |
| `shared/HamMarkdown/HamHover.cs` | Tips under the pointer: GitHub's dark tooltip for a title or an address, and a card with the game's name, kind and description for a game icon |
| `shared/HamMarkdown/HamInlineIcons.cs` | Game icons inside a line of text, as small TextMeshPro sprite assets |
| `shared/HamMarkdown/HamMdHighlight.cs` | Syntax colors for code blocks |
| `shared/HamMarkdown/HamWeb.cs` | GitHub's colors and sizes, the rounded and shadow sprites, uGUI builders |
| `shared/HamMarkdown/HamWebFonts.cs` | TextMeshPro font assets from system fonts, and the hook that loads them |
| `shared/HamMarkdown/HamPictures.cs` | Pictures: files beside a page, `icon:<card id>`, `res:<path>` |
| `shared/HamMarkdown/HamClips.cs` | Clips: a short silent video beside a page, written like a picture, that plays in a loop |

A change under `shared/HamMarkdown` rebuilds and republishes every mod that lists it. The words of the window are in `HamGuideWords`, the one file under `shared/` with Korean text: every mod that lists the unit has them in its catalogs. The window asks for them through `HamGuideBook.Title` and `HamGuideBook.Label` each time it draws, and `HamGuideLanguage.T` reads the catalogs in the language the guide shows, so they follow the language menu as the pages do.

## How pages are found

- Pages are `Guide/<id>.md` beside the DLL, in English, and `Guide/<id>-<code>.md` is the same page in the language of a game language code, such as `overview-KR.md`. `Guide/topics.txt` orders them in the sidebar: `$Title` starts a group, `id,Title` is a page; `topics-<code>.txt` is the sidebar in that language. A page or a sidebar the shown language does not have is the English one. Pictures and clips sit in `images/` and `clips/`, and every language links to the same files. Write the English pages first: a guide without `topics.txt` is not found by the window of another mod.
- The guide shows the game's language, or the language the player picked in the menu at the top right of the window (a globe, the name of the language and a chevron). The menu lists **Game language** and the languages the guide has pages in, by their own names from the game's language list (`MOD.langs`). The pick is kept in `BepInEx/config/ham.guide.language.txt`, a language code or `game`, which every copy reads when its window opens, so the guides of every mod show in the language picked last. The CJK face of the shown language comes first among the font fallbacks (`HamWebFonts.Prefer`), so Han characters take the shapes of that language.
- A link to `#id`, `id.md` or `./id.md` opens that page. A link to `#heading` that is no page scrolls to the heading with that GitHub id on the current page. A link with `://` opens the browser.
- The environment variable `HAM_GUIDE_DOCS` points at another `Guide` folder, so a writer can edit the pages of the repository and see them on the next click. The QA harness and `scripts/qa/Play.ps1` copy `package/Guide` of a mod under test beside its DLL; the scenario still sets the variable so it reads the pages in place.
- The window lists the guides of the other installed mods: every active package with `Guide/topics.txt`, by its package title, after this mod's own. A link `mod:<package id>/<page>` opens a page of one of them; a link to a mod that is not there is gray, is not underlined and shows the `not-installed` word as its tip. The copy of the mod whose entry was clicked draws every guide, so the pages of another mod must read well in an older or newer copy of the renderer.
- A mod ships its `Guide` folder by listing it in `packageFolders` of `mod.json`; `scripts/Pack.ps1`, `scripts/Install.ps1`, `scripts/PublishWorkshop.ps1` and the QA players copy it with everything under it. Every mod with a guide lists it. A mod with only the folder and without this unit would show its guide in the window of another mod, but has no way of its own to open it; Ham Auto Explore & Work carries the unit for that reason.
- One entry opens the guides: **Ham Guide** under Ham in the Esc menu, after the settings entry. Every mod with a guide calls `HamGuideWindow.Door` in its postfix on `UIContextMenuManager.Create`; the first one adds the entry, found again by its object name `HamGuideDoor`, and its copy opens the window on its own guide. The words of the entry come from that mod's catalogs (`Ham 가이드`), in the words the Workshop descriptions use.
- With more than one guide the window opens on the home (`GoHome`): a card per guide, two to a row as GitHub lists repositories, with the mod's Workshop thumbnail (`HamGuideBook.Preview`, `preview.jpg` beside the `Guide` folder, or the initials of the guide on gray), its name, the first paragraph of its first page and the titles of its pages as links. The user asked for the home, because the one entry in the Esc menu does not say which guide it opens, and for the picture on the cards. With one guide the window opens on that guide. The first crumb and the first row of the menu of guides lead back to the home. A guide the player has not seen carries GitHub's blue **New** label (the `new` word of `HamGuideBook.Label`) on its card and in the menu; showing the home or the menu counts every guide in it as seen, and so does a page of a guide; the ids are in `BepInEx/config/ham.guide.seen.txt`, which every copy reads when its window opens. The menu first pulsed for a player who had not opened it; the home replaced the pulse.

## Rendering rules

- Text is TextMeshPro, not the game's `UIText`: it draws strikethrough, underline, a background behind inline code (`<mark>` with padding), the code font and links that can be clicked (`<link>`). Every name the unit gives TextMeshPro starts with `HamMd.<resource prefix>.`: font assets, their materials, the sprite assets of icons in text. The `<font>` tags (`HamWebFonts.MonoTag`, `IconTag`) find the fonts of this copy through `MaterialReferenceManager`. Never use `TMP_Text.OnFontAssetRequest`: it is one delegate for the whole game, only its last subscriber's answer counts, and another copy of the unit would answer for this one.
- TextMeshPro 3.0 in the game makes a font asset only from a `Font` with its data inside. `HamWebFonts` gives each system font file a placeholder `Font`, and the prefix on `FontEngine.LoadFontFace(Font, int)` loads the file instead. The prefix binds its arguments by position (`__0`, `__1`) because the method has many overloads. Without the font files, the game's own TextMeshPro fonts stand in. The `fonts` test step lists the files found.
- Callout icons, check boxes, the copy button and the close button are glyphs of Segoe Fluent Icons or Segoe MDL2 Assets. Each has a plain fallback character for a system without them; `fonts` reports missing icons.
- The game's UI shader multiplies images by the player's UI brightness and contrast (`_UIBrightness`, `_UIContrast`), and TextMeshPro's shader does not. Make every `Image` with `HamWeb.Paint`, which gives it TextMeshPro's sprite shader, or a light gray box turns white.
- Korean wraps at spaces only while the window is open: `TMP_Settings.useModernHangulLineBreakingRules` is set on open and restored on close.
- Margins are in em of `HamWeb.Base` and collapse as on the web; see `HamWebView.Blocks`. A container of the page is a layout group whose children size their own height. Give a box that must keep its preferred width `flexWidth: 0`, as tables do, or the layout stretches it.
- Measure text with `GetPreferredValues(text)` without a size; the overload with a width returns that width.
- `icon:<card id>` trims the empty part of the game's sprite cell (`HamPictures.Tight`), so a character stands at the top of its line. The same readback keeps a readable copy of the pixels, which an icon inside text needs.
- A game icon inside a sentence or a table cell stands in the line, as an image does on the web. Each icon is a small `TMP_SpriteAsset` made at run time, registered with `MaterialReferenceManager` under a name its `<sprite>` tag finds. Set the asset's version (`m_Version`, in `touchpoints.json`) before anything looks it up: an asset without one counts as an old asset, and TextMeshPro rebuilds it from its empty legacy list. Other pictures inside a paragraph still show under it.
- A tip shows 0.2 seconds after the pointer stops on its target, under and right of the pointer, and never takes a click or the wheel (`CanvasGroup.blocksRaycasts` off). A game icon, as a picture, inside text or as the address of a link (`[text](icon:gene)`), shows a card with the game's own name, category or level, race and job, and description, from the card's source row. A title in quotes after an address shows in a dark tooltip, or under the card of an icon. A web link without a title shows its address.

- A picture whose file ends in `.webm` or `.mp4` is a clip (`HamClip`): the game's `VideoPlayer` with no sound, looping, drawing into a texture (`VideoRenderMode.APIOnly`) that a `RawImage` shows. The box has a 16:9 placeholder until the first frame and then takes the clip's size, scaled like a picture and never wider than the page. Use WebM with VP8, which Unity decodes on every platform; an MP4 needs the system's decoder. Keep a clip short and small, as `scripts/qa/Clip.ps1` makes it, because every clip on a page plays while the page is open. The `clips` test step lists the clips of the page with their size, frame and state.

## Game integration

- Patch through `HamHooks.Patch` in `shared/HamCore`; `HamMarkdown.Patch` adds the font hook. A failed patch is in `Plugin.HookFailures`; without the font hook the window uses the game's fonts, and without the menu hook it opens only from the test entry.
- The window is a game layer like the shared settings window (`EClass.ui.AddLayer`), so the game pauses and Esc or a right-click closes it.
- After a game update, run the scenario: `fonts` shows whether the TextMeshPro shaders are still there, and the screenshots show the layout.

## Checks

```powershell
pwsh scripts/Build.ps1 -Mod HamGuide
pwsh scripts/ApiCheck.ps1 -Mod HamGuide
$env:HAM_GUIDE_DOCS = (Resolve-Path mods/HamGuide/package/Guide).Path
pwsh scripts/qa/UiShots.ps1 -Script scripts/qa/scenarios/ham-guide.txt -ExtraMod HamGuide -Speed 2
```

The test pages are in English and Korean (`-KR`). The scenario needs Elin Kit built in `scripts/out/`. It switches the game to Korean, opens every test page, folds two callouts, copies a code block, follows an anchor link, shows three tips with the `hover` step and takes screenshots of each screen. The `hover` step places a tip as the pointer would; the wait before a tip, hover underlines, the copy button that shows under the pointer, and real clicks on links, the sidebar and fold headers need a live game.
