using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HamShared;
using HarmonyLib;

namespace HamSmartTraining {
    // Entry point. Registers the "Smart Training" ability, the contract choice in a trainer's
    // conversation and the mod's page in the settings window.
    // Every hook is optional: a failed patch is recorded and the rest of the mod keeps working.
    // BepInEx plugin class of Ham Smart Training.
    [BepInPlugin(Id, "Ham Smart Training", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.smarttraining";
        internal static Plugin Instance;
        // "Type.method" of every patch that failed. The helpers below are the mod's names for the
        // shared ones in shared/HamCore.
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal static string DataDir => Path.Combine(CorePath.RootData, "HamSmartTraining");
        internal BepInEx.Configuration.ConfigEntry<bool> RequireContract;
        Harmony harmony;
        Game grantedGame;

        void Awake() {
            Instance = this;
            RequireContract = Config.Bind("General", "RequireTrainerContract", true, "Smart Training teaches a kind of skill only after the character has met a trainer of that kind and paid for a contract. Off: every trainer teaches at once.");
            harmony = new Harmony(Id);
            // A save file never holds the mod's ability as a hot bar slot; see HamAbilitySlots.
            HamAbilitySlots.Use(TrainAbility.OwnAliasKey, TrainAbility.Alias);
            Subscribe("elin.source.imported", TrainAbility.Register);
            Subscribe("elin.source.lang_set", TrainAbility.ApplyNames);
            Subscribe("elin.game.pre_save", HamAbilitySlots.Hide);
            Subscribe("elin.game.post_save", () => HamAbilitySlots.Restore(false));
            Guard("ability", TrainAbility.Register);
            Hooks.Install(this);
            Guard("settings page", () => Hooks.RegisterOptions(this));
            // The guide window: its font hook, and the pages beside the DLL.
            Guard("guide", () => {
                HamMarkdown.Patch(harmony);
                Guide.Init();
            });
            HamMod.Ready();
        }

        void Subscribe(string eventId, Action handler) {
            Action guarded = () => Guard(eventId, handler);
            Guard("subscribe " + eventId, () => BaseModManager.SubscribeEvent(eventId, guarded));
        }

        internal static void Guard(string what, Action action) { HamLog.Guard(what, action); }
        internal static void Warn(string text) { HamLog.Warn(text); }
        internal static void Note(string text) { HamLog.Note(text); }

        // Patches one game method with static methods of Hooks. Names used here are listed in
        // touchpoints.json.
        internal void Hook(Type type, string method, string prefix = null, string postfix = null, Type[] args = null, bool getter = false) {
            HamHooks.Patch(harmony, type, method, typeof(Hooks), prefix, postfix, args: args, getter: getter);
        }

        void Update() {
            // The ability is always known. Grant it once per loaded game, whichever way the game started.
            if (!EClass.core || !EClass.core.IsGameStarted || EClass.game == null || EClass.game.isLoading) return;
            if (!ReferenceEquals(grantedGame, EClass.game) && EClass.pc != null) {
                grantedGame = EClass.game;
                Guard("grant", TrainAbility.Grant);
                Guard("hot bar", () => HamAbilitySlots.Restore(true));
            } else if (HamAbilitySlots.Hidden) {
                // The game does not say that a save is done when the save failed.
                Guard("hot bar", () => HamAbilitySlots.Restore(false));
            }
        }
    }

    // Harmony entry points. Each one only forwards; a failure inside never breaks the game's own method.
    internal static class Hooks {
        internal static void Install(Plugin plugin) {
            plugin.Hook(typeof(UIContextMenuManager), "Create", postfix: nameof(AfterCreateMenu));
            plugin.Hook(typeof(DramaCustomSequence), "Build", postfix: nameof(AfterBuildTalks));
        }

        // The mod's name in the tree of the settings window every Ham mod shares (shared/HamOptions), and its id there.
        internal const string OwnMenu = "Smart Training", OptionsId = "ham.smarttraining";

        // The mod's page in the settings window.
        internal static void RegisterOptions(Plugin plugin) {
            HamOptions.Mod(OptionsId, () => OwnMenu).Page("general", () => OwnMenu)
                .Toggle(() => TrainText.T("트레이너와 계약해야 사용한다"), plugin.RequireContract);
        }

        // The menu the game opens with Esc gets the entries that open the settings window and the guide, under Ham.
        static void AfterCreateMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
            Plugin.Guard("system menu", () => HamOptions.Door(__result));
            Plugin.Guard("guide entry", () => Guide.Door(__result));
        }

        // A trainer's conversation gets the choice that makes the contract.
        static void AfterBuildTalks(DramaCustomSequence __instance, Chara c) {
            Plugin.Guard("trainer talk", () => TrainPact.Extend(__instance, c));
        }
    }
}
