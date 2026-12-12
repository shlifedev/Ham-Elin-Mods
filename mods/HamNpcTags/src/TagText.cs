using HamShared;

namespace HamNpcTags {
    // Translation lookup for this mod. Korean strings in source are the keys, and src/i18n/
    // holds the other eleven languages; scripts/CheckLanguages.ps1 enforces complete catalogs.
    internal static class TagText {
        internal static string T(string korean) { return HamText.T(korean); }
        internal static string T(string korean, params object[] args) { return HamText.T(korean, args); }
    }
}
