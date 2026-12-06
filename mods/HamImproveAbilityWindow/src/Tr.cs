using HamShared;

namespace HamImproveAbilityWindow {
    // The mod's text in the language of the game. Korean is the source language, and the catalogs
    // in src/i18n hold the translations; shared/HamCore/HamText.cs reads them.
    internal static class Tr {
        internal static string T(string korean) { return HamText.T(korean); }
        internal static string T(string korean, params object[] args) { return HamText.T(korean, args); }
    }
}
