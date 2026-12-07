using HamShared;

namespace HamAutoExploreWork {
    // The mod's text in the language of the game. Korean is the source language, and the catalogs
    // in src/i18n hold the translations; shared/HamCore/HamText.cs reads them.
    internal static class AutoText {
        internal static string T(string korean) { return HamText.T(korean); }
        internal static string T(string korean, params object[] args) { return HamText.T(korean, args); }
    }
}
