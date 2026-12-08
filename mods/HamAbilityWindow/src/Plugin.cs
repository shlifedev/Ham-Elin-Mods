using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamAbilityWindow {
    // Entry point. Opens the ability window with a key (K by default) and records which element rows
    // the game had before any mod added its own, so the window can name the mod behind an ability.
    // The mod adds a game window (AbilityWindow) and reads game state. Its one Harmony patch of the
    // game puts an entry that opens the window in the game's Esc menu, under Ham, beside the entries
    // of the settings window and of the guide; the guide window (shared/HamMarkdown) adds a font hook
    // of its own. The key is changed in the settings window the Ham mods share.
    // BepInEx plugin class of Ham Ability Window+.
    [BepInPlugin(Id, "Ham Ability Window+", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.improveabilitywindow";
        // The mod's name in the tree of the settings window every Ham mod shares, and its id there.
        internal const string OwnMenu = "Ability Window+", OptionsId = "ham.abilitywindow";
        internal static Plugin Instance;
        // "Type.method" of every patch that failed. The helpers below are the mod's names for the
        // shared ones in shared/HamCore.
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal ConfigEntry<KeyboardShortcut> ToggleKey;
        internal ConfigEntry<string> View, Tab;
        internal ConfigEntry<int> IconSize;
        Harmony harmony;

        void Awake() {
            Instance = this;
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.K), "Opens and closes the ability window. A key alone or with Shift, Ctrl and Alt, written as \"K + LeftShift\". The settings window of the Ham mods changes it: Esc menu, Ham.");
            View = Config.Bind("General", "View", "grid", "How the window lists abilities: grid (icons) or list (rows).");
            Tab = Config.Bind("General", "Tab", "all", "The category the window opens with: all, attack, defense, util, ability, favAbility or mod.");
            IconSize = Config.Bind("General", "IconSize", 60, new ConfigDescription("Icon size of the cards in the Icons view. The slider in the window changes it.",
                new AcceptableValueRange<int>(AbilityWindow.IconMin, AbilityWindow.IconMax)));
            // Plugins load before the game imports the sheets of other mods, so the element table holds
            // only the game's own rows here. The importing event is a second chance for a late load.
            Guard("vanilla snapshot", Origins.Snapshot);
            Subscribe("elin.source.importing", Origins.Snapshot);
            Subscribe("elin.source.imported", Origins.Forget);
            harmony = new Harmony(Id);
            Hook(typeof(UIContextMenuManager), "Create", postfix: nameof(SystemMenu));
            Guard("settings page", RegisterOptions);
            // The guide window: its font hook, and the pages beside the DLL.
            Guard("guide", () => {
                HamMarkdown.Patch(harmony);
                Guide.Init();
            });
            HamMod.Ready("key=" + ToggleKey.Value);
        }

        void Subscribe(string eventId, Action handler) {
            Action guarded = () => Guard(eventId, handler);
            Guard("subscribe " + eventId, () => BaseModManager.SubscribeEvent(eventId, guarded));
        }

        // Patches one game method with a static method of this class. A failed patch is recorded and
        // the mod keeps running. Names used here are listed in touchpoints.json.
        void Hook(Type type, string method, string prefix = null, string postfix = null) {
            HamHooks.Patch(harmony, type, method, typeof(Plugin), prefix, postfix);
        }

        // The mod's page in the settings window every Ham mod shares (shared/HamOptions): a button
        // that opens the ability window, and its key.
        void RegisterOptions() {
            Func<string> open = () => Tr.T("어빌리티 창 열기");
            HamOptions.Mod(OptionsId, () => OwnMenu).Page("general", () => OwnMenu)
                .Button(open, () => {
                    // The window opens on the next frame: it refuses to open while another window is still up.
                    HamOptions.Close();
                    EClass.core.actionsNextFrame.Add(() => Guard("open from settings", AbilityWindow.Toggle));
                })
                .Header(() => Tr.T("단축키"))
                .Key(open, () => HamKeys.Name(ToggleKey.Value),
                    () => HamKeyDialog.Show(Tr.T("'{0}'에 쓸 키를 누른다", open()) + "\n" + Tr.T("Shift, Ctrl, Alt와 함께 눌러도 된다") + "\n" + Tr.T("Enter는 쓸 수 없다"),
                        Tr.T("키 지우기"), false, picked => ToggleKey.Value = picked),
                    () => ToggleKey.Value = (KeyboardShortcut)ToggleKey.DefaultValue);
        }

        // Harmony postfix on UIContextMenuManager.Create: the menu the game opens with Esc gets,
        // under Ham, the entry of the settings window, the entry of the guide and one that opens
        // the ability window.
        static void SystemMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result || !Instance) return;
            Guard("system menu", () => {
                HamOptions.Door(__result);
                Guide.Door(__result);
                var ham = HamMenu.In(__result);
                // The window opens on the next frame: it refuses to open while a menu is still up.
                ham.AddButton(Tr.T("어빌리티 창 열기"), () => {
                    HamMenu.CloseAll(ham);
                    EClass.core.actionsNextFrame.Add(() => Guard("open from menu", AbilityWindow.Toggle));
                });
            });
        }

        void Update() {
            try {
                HamKeyDialog.Tick();
                AbilityWindow.Tick();
            } catch (Exception e) { Warn("toggle failed: " + e); }
        }

        internal static void Guard(string what, Action action) { HamLog.Guard(what, action); }
        internal static void Warn(string text) { HamLog.Warn(text); }
        internal static void Note(string text) { HamLog.Note(text); }
    }
}
