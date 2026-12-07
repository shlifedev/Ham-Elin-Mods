using HarmonyLib;

namespace HamShared {
    // Markdown pages that read like GitHub, in a window of the game: the unit a mod lists to show
    // a guide. It needs HamCore and HamMenu.
    //
    //   HamMarkdown.Patch(harmony);                  // in Awake: the hook that loads system fonts
    //   var book = new HamGuideBook { Id = "<package id>", Title = () => ..., Folder = <dll dir>/Guide,
    //                                 Label = key => ... };   // words via HamGuideLanguage.T
    //   HamGuideWindow.Door(systemMenu, book, () => ...);  // in the postfix on UIContextMenuManager.Create:
    //                                                // the one Ham Guide entry, which the first mod adds
    //   HamGuideWindow.Show(book, null);             // to open the window from elsewhere
    //   HamGuideWindow.Automate(book, step);         // from the mod's test entry
    //
    // Each mod carries its own copy, and the copies share nothing at run time: every name this
    // copy gives TextMeshPro starts with HamWebFonts.Prefix, which holds the mod's resource prefix.
    // What the copies share are files. A mod ships its pages in <package>/Guide, <page>.md in
    // English and <page>-<code>.md per language (HamGuidePages), and the window of any mod shows the
    // guides of the others in the language picked in its menu (HamGuideLanguage, which keeps the pick
    // in BepInEx/config/ham.guide.language.txt). So the folder name, the file names, topics.txt,
    // the language file, the file of guides seen (HamGuideSeen), preview.jpg beside the Guide folder
    // (the picture of a guide's card on the home), the object name of the entry in the Esc menu and
    // the Markdown the pages use are a contract between released mods: never
    // drop syntax, and make new syntax fall back to readable text in an older copy. A clip
    // (![alt](clips/x.webm), HamClips.cs) shows as a missing picture with its alt text in a copy
    // without clips, so give every clip an alt text that says what it shows.
    //
    // The Harmony target and the reflected names belong in the touchpoints.json of every mod that
    // lists the unit: FontEngine.LoadFontFace(Font, int), ShaderUtilities.k_ShaderRef_MobileSDF and
    // TMP_SpriteAsset.m_Version.
    internal static class HamMarkdown {
        internal static void Patch(Harmony harmony) {
            HamWebFonts.Patch(harmony);
        }
    }
}
