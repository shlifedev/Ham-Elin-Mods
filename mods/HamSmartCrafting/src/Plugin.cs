using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamSmartCrafting {
    // Entry point. Registers the "Smart Craft" ability and the hooks that extend the game's windows.
    // Every hook is optional: a failed patch is recorded and the rest of the mod keeps working.
    // BepInEx plugin class of Ham Smart Crafting.
    [BepInPlugin(Id, "Ham Smart Crafting", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.smartabilities";
        internal static Plugin Instance;
        // "Type.method" of every patch that failed. The helpers below are the mod's names for the
        // shared ones in shared/HamCore.
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal static string DataDir => Path.Combine(CorePath.RootData, "HamSmartAbilities");
        internal BepInEx.Configuration.ConfigEntry<bool> CraftableFirst, ConfirmLethal, StopBeforeExhaustion;
        internal BepInEx.Configuration.ConfigEntry<string> Favorites;
        Harmony harmony;
        Game grantedGame;

        void Awake() {
            Instance = this;
            CraftableFirst = Config.Bind("General", "CraftableFirst", true, "List recipes that can be made right now first and group the rest at the bottom.");
            ConfirmLethal = Config.Bind("General", "ConfirmLethalCraft", true, "Ask before starting a batch that could kill the character through exhaustion.");
            StopBeforeExhaustion = Config.Bind("General", "StopProcessingBeforeExhaustion", true, "Do not start or repeat processing (sawmill, spinner, ...) that could bring stamina below zero.");
            Favorites = Config.Bind("General", "Favorites", "", "Starred sidebar rows, separated by commas, such as st:workbench,pr:sawmill,cat:meal.");
            harmony = new Harmony(Id);
            // A save file never holds the mod's ability as a hot bar slot; see HamAbilitySlots.
            HamAbilitySlots.Use(SmartAbility.OwnAliasKey, SmartAbility.Alias);
            Subscribe("elin.source.imported", SmartAbility.Register);
            Subscribe("elin.source.lang_set", SmartAbility.ApplyNames);
            Subscribe("elin.game.pre_save", HamAbilitySlots.Hide);
            Subscribe("elin.game.post_save", () => HamAbilitySlots.Restore(false));
            Guard("ability", SmartAbility.Register);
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
                Guard("grant", SmartAbility.Grant);
                Guard("hot bar", () => HamAbilitySlots.Restore(true));
            } else if (HamAbilitySlots.Hidden) {
                // The game does not say that a save is done when the save failed.
                Guard("hot bar", () => HamAbilitySlots.Restore(false));
            }
            SmartCraft.Tick();
        }
    }
}
