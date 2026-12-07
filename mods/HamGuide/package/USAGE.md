# Ham Guide

Ham Guide shows guide pages written in Markdown in a window that reads like a web page. Open it from **Ham > Ham Guide** in the game's Esc menu, an entry the first Ham mod with a guide adds. Pick a page in the sidebar; Esc, a right-click or the close button closes the window.

## Writing pages

Pages are Markdown files in the `Guide` folder beside `HamGuide.dll`: `<page>.md` in English and `<page>-<code>.md` in another language, with the game's language codes, such as `overview-KR.md`. A page the shown language does not have is the English one. The guide shows the game's language, and the menu at the top right of the window picks another.

`Guide/topics.txt` sets the sidebar:

```text
$Group title
page-id,Page title
```

A page can use what GitHub shows:

- Headings `#` to `######`, paragraphs, `**bold**`, `*italic*`, `~~struck~~`, `` `code` ``, `==highlight==`, and the HTML tags `<b>`, `<i>`, `<u>`, `<s>`, `<sub>`, `<sup>`, `<mark>`, `<kbd>` and `<br>`.
- Lists with `-`, `*`, `+` or numbers, nested by indentation, and tasks `- [ ]` and `- [x]`.
- Quotes with `>`, GitHub's alerts (`> [!NOTE]`, `[!TIP]`, `[!IMPORTANT]`, `[!WARNING]`, `[!CAUTION]`) and the callouts of Obsidian (`> [!info] Title`). A `+` or `-` after the kind makes a callout fold; click its title to open or close it.
- Code blocks with ```` ``` ```` or `~~~`. A language after the fence, such as `csharp`, `json`, `python` or `diff`, colors the code. The copy button in the corner copies it.
- Tables with `|` and alignment, and rules with `---`.
- Pictures: `![text](images/file.png)` for a PNG or JPG beside the page, `![text](icon:gene)` for the sprite of an item or a character, and `![text|200](...)` for a width of 200. A game icon inside a sentence or a table stands in the line; other pictures inside a sentence are shown under the paragraph.
- Links: `[text](https://...)` and bare addresses open the browser, `[text](#page-id)` opens another page of the guide, `[text](#heading)` scrolls to a heading of the page, and `[text](mod:<package id>/<page-id>)` opens a page of another mod's guide. A link to a mod that is not installed is gray and says so when the pointer is over it.
- Information under the pointer: a game icon shows the item's or character's name, kind and description from the game. `[text](icon:gene)` gives a word the same information. A title in quotes after an address, as in `![text](file.png "title")` or `[text](https://... "title")`, shows when the pointer is over it; a web link without one shows its address.

## Guides of other mods

Every installed mod that has a `Guide` folder with `topics.txt` in its package folder has a guide in the same window. With more than one, the window opens on a home with a card per guide: the mod's picture (`preview.jpg` in its package folder), the first paragraph of its first page and its pages. A menu at the top of the sidebar switches between the home and the guides. A guide you have not seen yet is marked **New**.

The window uses Segoe UI, Malgun Gothic and Consolas from Windows. Emoji are drawn in one color.
