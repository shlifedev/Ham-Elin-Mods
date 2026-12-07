using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HamShared;
using HarmonyLib;

namespace HamGuide {
    // Entry point. Shows guide pages written in Markdown in a window that reads like a web page.
    // The window opens from Ham in the game's Esc menu. A failed hook is recorded and the game runs
    // on; without the font hook the window uses the game's own fonts. The window and the renderer
    // are shared/HamMarkdown; this mod gives them its book and its words.
    [BepInPlugin(Id, "Ham Guide", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.guide";
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal static HamGuideBook Book;
        Harmony harmony;

        void Awake() {
            harmony = new Harmony(Id);
            Book = MakeBook(Path.GetDirectoryName(typeof(Plugin).Assembly.Location));
            HamMarkdown.Patch(harmony);
            HamHooks.Patch(harmony, typeof(UIContextMenuManager), "Create", typeof(Plugin), postfix: nameof(SystemMenu));
            HamMod.Ready();
        }

        // The pages are Guide beside the DLL. The environment variable HAM_GUIDE_DOCS points at
        // another Guide folder, so a writer can edit the pages of the repository and see them on
        // the next click, and the QA harness, which copies only the DLL, finds them.
        static HamGuideBook MakeBook(string dllDir) {
            string env = Environment.GetEnvironmentVariable("HAM_GUIDE_DOCS");
            string folder = !string.IsNullOrEmpty(env) && Directory.Exists(env) ? env : Path.Combine(dllDir ?? "", "Guide");
            HamLog.Note("Guide pages from " + folder);
            return new HamGuideBook {
                Id = "HamGuide",
                Title = () => HamGuideLanguage.T("Ham 가이드"),
                Folder = folder,
                Label = Word,
            };
        }

        // The words of the window in the language the guide shows, which the player can pick apart
        // from the game's: the titles of GitHub's alerts and Obsidian's callouts, the tip of a link
        // to the guide of a mod that is not installed, and the entry of the language menu that
        // follows the game.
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

        // Harmony postfix on UIContextMenuManager.Create: the one entry under Ham in the Esc menu
        // that opens the guides of every mod, which the first mod with a guide adds.
        static void SystemMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result) return;
            HamLog.Guard("system menu", () => HamGuideWindow.Door(__result, Book, () => HamText.T("Ham 가이드")));
        }
    }
}
