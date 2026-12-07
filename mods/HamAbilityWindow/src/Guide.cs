using System.IO;
using HamShared;

namespace HamAbilityWindow {
    // The player guide: the pages in Guide beside the DLL (package/Guide), shown in the guide window
    // of shared/HamMarkdown. The window opens from "Ham guide" under Ham in the Esc menu, an entry the
    // first Ham mod with a guide adds, and its menu at the top left lists the guides of the other
    // installed Ham mods.
    internal static class Guide {
        internal static HamGuideBook Book;

        internal static void Init() {
            string dll = typeof(Plugin).Assembly.Location;
            Book = new HamGuideBook {
                // The package id, which mod:HamImproveAbilityWindow/<page> links and the other mods' windows name.
                Id = "HamImproveAbilityWindow",
                Title = () => "Ham Ability Window+",
                Folder = Path.Combine(Path.GetDirectoryName(dll) ?? "", "Guide"),
                Label = Word,
            };
        }

        // In the postfix on UIContextMenuManager.Create, after the entry of the settings window.
        internal static void Door(UIContextMenu systemMenu) {
            if (Book != null) HamGuideWindow.Door(systemMenu, Book, () => Tr.T("Ham 가이드"));
        }

        // The words of the window in the language the guide shows, which the player can pick apart
        // from the game's: the titles of callouts, the tip of a link to the guide of a mod that is not
        // installed, the entry of the language menu that follows the game, the badge of a guide the
        // player has not seen and the name of the home that lists every guide.
        static string Word(string key) {
            switch (key) {
                case "not-installed": return HamGuideLanguage.T("이 모드는 설치되어 있지 않아요");
                case "game-language": return HamGuideLanguage.T("게임 언어");
                case "new": return HamGuideLanguage.T("새로 추가");
                case "home": return HamGuideLanguage.T("Ham 가이드");
                case "note": return HamGuideLanguage.T("참고");
                case "tip": return HamGuideLanguage.T("팁");
                case "important": return HamGuideLanguage.T("중요");
                case "warning": return HamGuideLanguage.T("경고");
                case "caution": return HamGuideLanguage.T("주의");
                case "info": return HamGuideLanguage.T("정보");
                case "todo": return HamGuideLanguage.T("할 일");
                case "abstract": return HamGuideLanguage.T("요약");
                case "success": return HamGuideLanguage.T("성공");
                case "question": return HamGuideLanguage.T("질문");
                case "failure": return HamGuideLanguage.T("실패");
                case "danger": return HamGuideLanguage.T("위험");
                case "bug": return HamGuideLanguage.T("버그");
                case "example": return HamGuideLanguage.T("예시");
                case "quote": return HamGuideLanguage.T("인용");
                default: return null;
            }
        }
    }
}
