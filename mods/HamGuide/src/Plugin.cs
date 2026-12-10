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
    // are shared/HamMarkdown; this mod gives them its book.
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
        // the next click.
        static HamGuideBook MakeBook(string dllDir) {
            string env = Environment.GetEnvironmentVariable("HAM_GUIDE_DOCS");
            string folder = !string.IsNullOrEmpty(env) && Directory.Exists(env) ? env : Path.Combine(dllDir ?? "", "Guide");
            HamLog.Note("Guide pages from " + folder);
            return new HamGuideBook {
                Id = "HamGuide",
                Title = () => HamGuideLanguage.T("Ham 가이드"),
                Folder = folder,
                // The words of the window, which every mod with a guide shares.
                Label = HamGuideWords.Label,
            };
        }

        // Harmony postfix on UIContextMenuManager.Create: the one entry under Ham in the Esc menu
        // that opens the guides of every mod, which the first mod with a guide adds.
        static void SystemMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result) return;
            HamLog.Guard("system menu", () => HamGuideWindow.Door(__result, Book, () => HamText.T("Ham 가이드")));
        }
    }
}
