using System;

namespace HamShared {
    // What a mod knows about itself and the game it runs in. The facts of the build are in
    // HamBuild, which scripts/Build.ps1 generates for every mod.
    // Every mod compiles this folder in, so a change here, even to a comment, publishes all of them.
    internal static class HamMod {
        // The MVID of the running Elin.dll, or "" when it cannot be read. It changes with every
        // build of the game, so it tells whether the mod was compiled against this game.
        internal static string RunningGameMvid {
            get {
                try { return typeof(EClass).Assembly.ManifestModule.ModuleVersionId.ToString(); }
                catch (Exception) { return ""; }
            }
        }

        internal static bool BuiltForRunningGame {
            get { return string.Equals(RunningGameMvid, HamBuild.GameMvid, StringComparison.OrdinalIgnoreCase); }
        }

        // The line a mod logs at the end of Awake, with the number of patches that failed.
        // details: more "name=value" fields for the line. On a game build other than the one the
        // mod was compiled against a second line says so. That is common after a game update and
        // no fault by itself, but it is the first thing to know when a player reports a problem.
        internal static void Ready(string details = null) {
            HamLog.Note("READY  version=" + HamBuild.ModVersion + "  built-for=" + HamBuild.GameVersionText
                + (string.IsNullOrEmpty(details) ? "" : "  " + details) + "  failed-hooks=" + HamHooks.Failures.Count);
            if (BuiltForRunningGame) return;
            HamLog.Note("GAME BUILD  the running game is not the build this mod was compiled against"
                + "  built=" + HamBuild.GameMvid + "  running=" + RunningGameMvid);
        }
    }
}
