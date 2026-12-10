using HamShared;

namespace HamSmartCrafting {
    // The player guide: the pages in Guide beside the DLL (package/Guide), shown in the guide window
    // of shared/HamMarkdown. The window opens from "Ham guide" under Ham in the Esc menu, an entry the
    // first Ham mod with a guide adds, and its menu at the top left lists the guides of the other
    // installed Ham mods. The words of the window are in HamGuideWords.
    internal static class Guide {
        internal static HamGuideBook Book;

        // The id is the package id, which mod:HamSmartAbilities/<page> links and the other mods' windows name.
        internal static void Init() { Book = HamGuideWords.Book(typeof(Plugin).Assembly, "HamSmartAbilities", "Ham Smart Crafting"); }

        // In the postfix on UIContextMenuManager.Create, after the entry of the settings window.
        internal static void Door(UIContextMenu systemMenu) {
            if (Book != null) HamGuideWindow.Door(systemMenu, Book, () => SmartText.T("Ham 가이드"));
        }
    }
}
