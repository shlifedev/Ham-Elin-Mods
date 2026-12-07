using HamShared;

namespace HamSmartAbilities {
    // The mod's text. Korean is the source language, and the catalogs in src/i18n hold the
    // translations; shared/HamCore/HamText.cs reads them.
    internal static class SmartText {
        // The text in the language of a catalog code, such as JP.
        internal static string In(string code, string korean) { return HamText.In(code, korean); }

        // The text in the language of the game.
        internal static string T(string korean) { return HamText.T(korean); }
        internal static string T(string korean, params object[] args) { return HamText.T(korean, args); }
    }
}
