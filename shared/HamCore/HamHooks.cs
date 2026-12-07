using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace HamShared {
    // Harmony patches that cannot stop a mod from starting. A game update may rename a method, so
    // a patch that fails is recorded and the rest of the mod keeps working. The names patched
    // through here are listed in the mod's touchpoints.json.
    internal static class HamHooks {
        // "Type.member" of every patch that failed in this mod, as passed to Patch.
        internal static readonly List<string> Failures = new List<string>();

        // False when the patch of "Type.member" failed. A feature that needs the patch stays off.
        internal static bool Hooked(string name) { return !Failures.Contains(name); }

        // Patches one member of a game type with static methods of `patches`, named by prefix,
        // postfix and finalizer. getter: the member is a property. Returns what went wrong, or
        // null; a MissingMethodException when the game has no such member.
        internal static Exception TryPatch(Harmony harmony, Type type, string member, Type patches,
            string prefix = null, string postfix = null, string finalizer = null, Type[] args = null, bool getter = false) {
            try {
                MethodBase target = getter ? AccessTools.PropertyGetter(type, member) : AccessTools.Method(type, member, args);
                if (target == null) return new MissingMethodException(type.Name + "." + member);
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(patches, prefix),
                    postfix == null ? null : new HarmonyMethod(patches, postfix),
                    finalizer: finalizer == null ? null : new HarmonyMethod(patches, finalizer));
                return null;
            } catch (Exception e) {
                return e;
            }
        }

        // The same, with a failure recorded in Failures and written to the log. True when patched.
        internal static bool Patch(Harmony harmony, Type type, string member, Type patches,
            string prefix = null, string postfix = null, string finalizer = null, Type[] args = null, bool getter = false) {
            var error = TryPatch(harmony, type, member, patches, prefix, postfix, finalizer, args, getter);
            if (error == null) return true;
            string name = type.Name + "." + member;
            Failures.Add(name);
            HamLog.Warn("Hook failed: " + name + "  " + error.Message);
            return false;
        }
    }
}
