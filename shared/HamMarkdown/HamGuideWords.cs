using System.IO;
using System.Reflection;

namespace HamShared {
    // What every mod with a guide said in a file of its own: where its pages are and the words of
    // the guide window. The one place under shared/ with Korean literals: a mod that lists
    // HamMarkdown shows these words, so its catalogs have them anyway.
    internal static class HamGuideWords {
        // The book of a mod: the pages in Guide beside its DLL (package/Guide).
        // id: the package id, which mod:<id>/<page> links and the other mods' windows name.
        internal static HamGuideBook Book(Assembly mod, string id, string title) {
            return new HamGuideBook {
                Id = id,
                Title = () => title,
                Folder = Path.Combine(Path.GetDirectoryName(mod.Location) ?? "", "Guide"),
                Label = Label,
            };
        }

        // The words of the window in the language the guide shows, which the player can pick apart
        // from the game's: the titles of callouts, the tip of a link to the guide of a mod that is not
        // installed, the entry of the language menu that follows the game, the badge of a guide the
        // player has not seen and the name of the home that lists every guide.
        internal static string Label(string key) {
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
