using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamSmartAbilities {
    // Entry point. Registers the "Smart Craft" and "Smart Training" abilities and the hooks that extend the game's windows.
    // Every hook is optional: a failed patch is recorded and the rest of the mod keeps working.
    [BepInPlugin(Id, "Ham Smart Crafting", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.smartabilities";
        internal static Plugin Instance;
        // "Type.method" of every patch that failed. The helpers below are the mod's names for the
        // shared ones in shared/HamCore.
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal static string DataDir => Path.Combine(CorePath.RootData, "HamSmartAbilities");
        internal BepInEx.Configuration.ConfigEntry<bool> CraftableFirst, ConfirmLethal, StopBeforeExhaustion, RequireContract;
        internal BepInEx.Configuration.ConfigEntry<string> Favorites;
        Harmony harmony;
        Game grantedGame;

        void Awake() {
            Instance = this;
            CraftableFirst = Config.Bind("General", "CraftableFirst", true, "List recipes that can be made right now first and group the rest at the bottom.");
            ConfirmLethal = Config.Bind("General", "ConfirmLethalCraft", true, "Ask before starting a batch that could kill the character through exhaustion.");
            StopBeforeExhaustion = Config.Bind("General", "StopProcessingBeforeExhaustion", true, "Do not start or repeat processing (sawmill, spinner, ...) that could bring stamina below zero.");
            Favorites = Config.Bind("General", "Favorites", "", "Starred sidebar rows, separated by commas, such as st:workbench,pr:sawmill,cat:meal.");
            RequireContract = Config.Bind("Training", "RequireTrainerContract", true, "Smart Training teaches a kind of skill only after the character has met a trainer of that kind and paid for a contract. Off: every trainer teaches at once.");
            harmony = new Harmony(Id);
            Subscribe("elin.source.imported", SmartAbility.Register);
            Subscribe("elin.source.lang_set", SmartAbility.ApplyNames);
            Subscribe("elin.source.imported", TrainAbility.Register);
            Subscribe("elin.source.lang_set", TrainAbility.ApplyNames);
            // A save file never holds the mod's abilities as hot bar slots; see AbilitySlots.
            Subscribe("elin.game.pre_save", AbilitySlots.Hide);
            Subscribe("elin.game.post_save", () => AbilitySlots.Restore(false));
            Guard("ability", SmartAbility.Register);
            Guard("training ability", TrainAbility.Register);
            Hooks.Install(this);
            Guard("settings pages", () => Hooks.RegisterOptions(this));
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
            // The abilities are always known. Grant them once per loaded game, whichever way the game started.
            if (!EClass.core || !EClass.core.IsGameStarted || EClass.game == null || EClass.game.isLoading) return;
            if (!ReferenceEquals(grantedGame, EClass.game) && EClass.pc != null) {
                grantedGame = EClass.game;
                Guard("grant", SmartAbility.Grant);
                Guard("grant training", TrainAbility.Grant);
                Guard("hot bar", () => AbilitySlots.Restore(true));
            } else if (AbilitySlots.Hidden) {
                // The game does not say that a save is done when the save failed.
                Guard("hot bar", () => AbilitySlots.Restore(false));
            }
            SmartCraft.Tick();
        }
    }
}
