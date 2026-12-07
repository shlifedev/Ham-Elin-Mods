using System;
using BepInEx.Logging;

namespace HamShared {
    // The log of this mod in BepInEx/LogOutput.log, under the mod's name. The shared sources write
    // here because they cannot name the mod's plugin class, and it works before the plugin's Awake.
    internal static class HamLog {
        static ManualLogSource source;

        static ManualLogSource Source { get { return source ?? (source = Logger.CreateLogSource(HamBuild.ModName)); } }

        internal static void Note(string text) { Source.LogInfo(text); }
        internal static void Warn(string text) { Source.LogWarning(text); }

        // Runs a callback from the game. A throw is logged with the name of what failed, and the
        // game goes on.
        internal static void Guard(string what, Action action) {
            try { action(); }
            catch (Exception e) { Warn(what + " failed: " + e); }
        }
    }
}
