using HamShared;

namespace HamGuide {
    // Test entry for the QA harness: call|HamGuide.Automation|Run|<step>. The steps are those of
    // the shared window (HamGuideWindow.Automate), run with this mod's book.
    public static class Automation {
        public static string Run(string step) {
            return HamGuideWindow.Automate(Plugin.Book, step);
        }
    }
}
