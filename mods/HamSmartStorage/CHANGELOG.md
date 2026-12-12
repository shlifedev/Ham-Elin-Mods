# Changelog

## 0.1

### Fixes
- Reduced the hitch when opening Smart Storage on large bases by deferring snapshot saves off the main thread, computing item names, prices, weights, search blobs and effect lists lazily, and caching container pathfinding across reopens.
- Fixed Unity `InputField` throwing `ArgumentOutOfRangeException` (`startIndex cannot be larger than length of string`) when Korean, Japanese, or Chinese IME composes or commits over selected text (such as after clicking a non-empty search box), and fixed mid-string CJK caret drift.
- Pressing `Esc` after focusing the search box now cleanly releases its selection so a second `Esc` closes the window (and keeps the typed query instead of reverting it).
- Kept IME composition enabled while any Smart Storage input field has focus, including after `Alt+Tab` returns to the game, so Korean and other CJK text entry no longer stops working.
- Right-clicking a container in the list on the left opens its menu and no longer closes the window.
- Taking an item out while the main inventory is full now puts it in a bag with room, as picking it up does, instead of hiding it in the inventory.
- A magic fridge that is switched off no longer takes items, as in the game's own window.

### Features
- **Korean chosung search and clear-on-close option**: search (including the Effect filter search) now matches Korean Hangul initial consonants (chosung) and mixed queries in real time during IME composition, and **General** settings adds **Clear search when closing**.
- **Read-only containers**: the settings have a new **World balance** group with **Use containers read-only**. With it on, the window only shows where items are: clicking an item walks your character to its container, opens it and marks the item's slot with the game's guide frame (a magic chest turns to the right page). It replaces the access mode setting, and **Walk to container and open** carries over as switched on.
- **Walk from the container list**: hovering a container in the list on the left shows **Walk** next to the gear, which walks your character to that container.
- **Smart Storage ability**: view, search, filter, sort, drag and organize items across reachable containers on your current base or inside your tent from one compact, resizable grid window (`36 / 40 / 44 px` slots) with a wooden chest on a red ability stone icon, per-container drop sections in the `All` view, inline container renaming, a flush header capacity bar and a top-right shortcut to Ham settings.
- **Native container configuration**: hover gear icons on sidebar container rows and section headers open Elin's native container setup menu (distribution priority, simple and advanced category filters, rot rules, autodump and container utilities).
- **Vanilla-compatible interactions**: native drag-and-drop to and from your hot bar, floating bags, equipment window, ground, container sections or sidebar rows; Shift-hover target highlighting on both floating bags and Smart Storage, which frames the destination container and names it in a strip without moving the list while shading ineligible bag slots in soft red; automatic minimal scroll to an off-screen destination section in the `All` view after depositing an item; `Shift+click` / `Shift+drag` (and right-drag) quick sweeping without mid-sweep vacuuming (ignoring inventory items outside vanilla distribution rules when a container or category is selected on the left); `Ctrl+click` split slider; `Alt+click` drop; and right-click menus.
- **Custom grouped multi-select dropdowns**: horizontally grouped multi-select popovers for status (3 side-by-side groups) and effect (balanced compact columns for short groups with full-width multi-column sections for large groups, live search and `Any` / `All` toggle), sidebar categories with `Ctrl+click` multi-select, a matching sort popover (`Asc` / `Desc`) and one-click filter reset.
- **Optional visual grouping**: toggle collapsing same-kind items (same card, material, spell/effect and identified state) into one slot with an inline picker strip, without changing real container slots or stacking.
- **Smart deposit and bulk dump**: deposit straight into the chosen container or route automatically using stack match and vanilla container filters, plus one-click bulk dump following vanilla autodump rules.
- **Read-only cross-base and tent snapshots**: automatically records visited player bases and tents so you can look up where stored items live from any map without remote teleporting.
- **Settings**: toggle access mode (direct transfer or walk and open), grid slot size (`36 / 40 / 44 px`), visual grouping, dump rule, snapshot storage, optional hotkey and special container categories in the shared Ham settings window (accessible directly from the window's header gear button).
- **In-game guide**: added a five-language guide (English, Korean, Japanese, Simplified Chinese, Traditional Chinese) with recorded clips under **Esc → Ham → Ham Guide**.
- **Workshop thumbnail**: updated the thumbnail frame and accents to purple with the hamster peering from behind the storage window.
