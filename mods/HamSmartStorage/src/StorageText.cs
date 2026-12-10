using HamShared;

namespace HamSmartStorage {
    // Translation lookup wrapper; Korean is the source language and src/i18n holds the catalogs.
    internal static class StorageText {
        internal static string In(string code, string korean) { return HamText.In(code, korean); }
        internal static string T(string korean) { return HamText.T(korean); }
        internal static string T(string korean, params object[] args) { return HamText.T(korean, args); }
    }
}
