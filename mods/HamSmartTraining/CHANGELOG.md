# Changelog

Player-facing changes to Ham Smart Training, newest first, in one section per `<major>.<minor>` series. Add new entries to the top section. Each Steam Workshop release gets the next patch number, and the entries added since the previous release become its change note on the item's **Change Notes** tab. See [release notes](../../scripts/docs/release.md#release-notes) for the format.

## 1.0

### Performance
- Scans trainers on the current map once when opening or refreshing the window instead of repeating the scan for each trainer check and sidebar row, looks up home towns only when needed, and reuses platinum count and unlock state across rows drawn in the same frame (included since 1.0.6 with no behavior changes).

### Guide
- Shortened and tightened the in-game guide pages in English, Korean, Japanese, Simplified Chinese, and Traditional Chinese into a plainer, more direct tone, and adjusted preview clip display widths (included since 1.0.6).
- A short guide in the game shows how to use the window and how to make a contract, with a clip of each. Press **Esc**, open **Ham** and choose **Ham Guide**. It follows the game's language in English, Korean, Japanese and Chinese, and the menu at its top right picks another.
- When another Ham mod you have brings a guide, the window first shows every guide as a card with the mod's picture and its pages, and the menu at the top left switches between them. A guide you have not seen yet is marked **New**.

### Smart Training
- Updated the Workshop thumbnail with a yellow double frame, radial highlight, and a pixel-art chibi hoodie hamster peeking behind the training windows.
- New ability **Smart Training**, always known, next to Quick Craft. It opens a window that lists every kind of trainer on the left and the skills of the selected trainer in the middle.
- A trainer teaches you from any map once you have a contract. Talk to a trainer of that kind once, choose **I want to learn from you anywhere.** and pay 20 platinum coins or 10,000 orens.
- Until then the window shows the trainer's skills faded and tells you which town to visit. On a map that has the trainer, **Go to the trainer** walks your character there.
- Learning and training cost platinum coins, exactly as at the trainer. Guild trainers teach guild members only.
- Its icon is a book on a green stone.

### Settings
- **Require a contract with the trainer** is in the settings window of the Ham mods: press **Esc**, open **Ham** and choose its first entry, then **Smart Training** on the left. Switch it off and every trainer teaches at once.
