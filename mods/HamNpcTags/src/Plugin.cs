using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamNpcTags {
    // Entry point for Ham NPC Tags. Renders small role tags inside dark translucent boxes
    // beneath town, base and civilized-zone NPCs, and registers its settings page in the
    // shared Ham settings window (Esc -> Ham -> Ham Config -> NPC Tags).
    [BepInPlugin(Id, "Ham NPC Tags", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.npctags";
        internal const string OwnMenu = "NPC Tags";
        internal const string OptionsId = "ham.npctags";
        internal static Plugin Instance;
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }

        // Display
        internal ConfigEntry<bool> Enabled;
        internal ConfigEntry<int> ZoneScope;
        internal ConfigEntry<int> LabelStyle;
        internal ConfigEntry<bool> ShowTrainerSpecialty;

        // Targets
        internal ConfigEntry<bool> ShowServices;
        internal ConfigEntry<bool> ShowUnique;
        internal ConfigEntry<bool> ShowGuards;
        internal ConfigEntry<bool> ShowParty;
        internal ConfigEntry<bool> ShowCitizens;

        // Appearance
        internal ConfigEntry<int> FontSize;
        internal ConfigEntry<int> BackgroundOpacity;
        internal ConfigEntry<int> OffsetY;
        internal ConfigEntry<bool> ColorByRole;

        // Hotkey
        internal ConfigEntry<KeyboardShortcut> ToggleKey;

        internal static int LastRenderFrame = -1;
        Harmony harmony;

        void Awake() {
            Instance = this;

            Enabled = Config.Bind("Display", "Enabled", true,
                "Show role tags beneath NPCs.");
            ZoneScope = Config.Bind("Display", "ZoneScope", (int)HamNpcTags.ZoneScope.TownsAndBases,
                new ConfigDescription("Where NPC tags appear. 0: Towns, bases & civilized zones. 1: Towns & civilized zones only. 2: Everywhere (excluding world map).",
                    new AcceptableValueRange<int>(0, 2)));
            LabelStyle = Config.Bind("Display", "LabelStyle", (int)HamNpcTags.LabelStyle.Smart,
                new ConfigDescription("Text format inside each tag. 0: Role (unique NPCs with name). 1: Role only. 2: Role and name.",
                    new AcceptableValueRange<int>(0, 2)));
            ShowTrainerSpecialty = Config.Bind("Display", "ShowTrainerSpecialty", true,
                "Show each trainer's skill specialty (e.g. Combat Trainer) instead of generic Trainer.");

            ShowServices = Config.Bind("Targets", "ShowServices", true,
                "Show tags for service and role NPCs (merchants, trainers, mayors, informers, healers, bankers, bartenders, innkeepers, guild staff, maids, etc.).");
            ShowUnique = Config.Bind("Targets", "ShowUnique", true,
                "Show tags for named unique NPCs.");
            ShowGuards = Config.Bind("Targets", "ShowGuards", false,
                "Show tags for town guards.");
            ShowParty = Config.Bind("Targets", "ShowParty", false,
                "Show tags for active party members.");
            ShowCitizens = Config.Bind("Targets", "ShowCitizens", false,
                "Show tags for regular citizens and residents.");

            FontSize = Config.Bind("Appearance", "FontSize", 12,
                new ConfigDescription("Font size of NPC tag labels.", new AcceptableValueRange<int>(9, 20)));
            BackgroundOpacity = Config.Bind("Appearance", "BackgroundOpacity", 70,
                new ConfigDescription("Opacity (%) of the dark background box behind each tag.", new AcceptableValueRange<int>(20, 95)));
            OffsetY = Config.Bind("Appearance", "OffsetY", 2,
                new ConfigDescription("Vertical offset in UI pixels below the NPC's feet. Higher moves lower.", new AcceptableValueRange<int>(-30, 40)));
            ColorByRole = Config.Bind("Appearance", "ColorByRole", true,
                "Gently tint label text by NPC role (trainer, merchant, town service, unique). Off: uniform white text.");

            ToggleKey = Config.Bind("Hotkey", "ToggleKey", new KeyboardShortcut(KeyCode.None),
                "Optional hotkey to toggle NPC tags on and off during play.");

            harmony = new Harmony(Id);
            Hooks.Install(this);
            Guard("settings page", () => Hooks.RegisterOptions(this));
            HamMod.Ready();
        }

        void Update() {
            Guard("update", () => {
                HamKeyDialog.Tick();
                if (HamKeyDialog.Busy || EClass.core == null || !EClass.core.IsGameStarted) return;
                if (EClass.ui != null && EClass.ui.IsActive) return;
                if (EInput.isInputFieldActive) return;
                if (HamKeys.Down(ToggleKey.Value)) {
                    Enabled.Value = !Enabled.Value;
                    TagOverlay.InvalidateCache();
                    SE.Tab();
                }
            });
        }

        void LateUpdate() {
            // Fallback in case the Scene.OnLateUpdate hook failed to attach.
            if (LastRenderFrame != Time.frameCount) {
                LastRenderFrame = Time.frameCount;
                Guard("overlay fallback", TagOverlay.Refresh);
            }
        }

        internal void Hook(Type type, string method, string prefix = null, string postfix = null, Type[] args = null) {
            HamHooks.Patch(harmony, type, method, typeof(Hooks), prefix, postfix, args: args);
        }

        internal static void Guard(string what, Action action) { HamLog.Guard(what, action); }
        internal static void Warn(string text) { HamLog.Warn(text); }
        internal static void Note(string text) { HamLog.Note(text); }
    }

    internal static class Hooks {
        static Func<string> L(string korean) { return () => TagText.T(korean); }

        internal static void Install(Plugin plugin) {
            plugin.Hook(typeof(UIContextMenuManager), "Create", postfix: nameof(AfterCreateMenu));
            plugin.Hook(typeof(Scene), "OnLateUpdate", postfix: nameof(AfterSceneLateUpdate));
        }

        internal static void RegisterOptions(Plugin plugin) {
            Func<string> toggleLabel = L("태그 켜기 / 끄기");
            HamOptions.Mod(Plugin.OptionsId, () => Plugin.OwnMenu)
                .Page("general", () => Plugin.OwnMenu)
                .Header(L("표시"))
                .Toggle(L("NPC 태그 표시"), plugin.Enabled)
                .Choice(
                    L("표시 장소"),
                    () => new[] { TagText.T("마을, 거점, 문명 구역"), TagText.T("마을과 문명 구역만"), TagText.T("어디서나") },
                    () => Mathf.Clamp(plugin.ZoneScope.Value, 0, 2),
                    i => { plugin.ZoneScope.Value = i; TagOverlay.InvalidateCache(); },
                    () => { plugin.ZoneScope.Value = (int)plugin.ZoneScope.DefaultValue; TagOverlay.InvalidateCache(); }
                ).When(() => plugin.Enabled.Value)
                .Choice(
                    L("표시 형식"),
                    () => new[] { TagText.T("역할 (고유 NPC는 이름 함께)"), TagText.T("역할만"), TagText.T("역할과 이름 모두") },
                    () => Mathf.Clamp(plugin.LabelStyle.Value, 0, 2),
                    i => { plugin.LabelStyle.Value = i; TagOverlay.InvalidateCache(); },
                    () => { plugin.LabelStyle.Value = (int)plugin.LabelStyle.DefaultValue; TagOverlay.InvalidateCache(); }
                ).When(() => plugin.Enabled.Value)
                .Toggle(L("트레이너 분야 표시"), plugin.ShowTrainerSpecialty)
                .Hint(L("트레이너 대신 전투 트레이너, 무기 트레이너처럼 가르치는 분야를 함께 표시한다"))
                .When(() => plugin.Enabled.Value)

                .Header(L("표시 대상"))
                .Toggle(L("역할 NPC (상인, 트레이너, 시장, 정보상 등)"), plugin.ShowServices).When(() => plugin.Enabled.Value)
                .Toggle(L("고유 NPC (네임드)"), plugin.ShowUnique).When(() => plugin.Enabled.Value)
                .Toggle(L("경비병"), plugin.ShowGuards).When(() => plugin.Enabled.Value)
                .Toggle(L("동료 (파티)"), plugin.ShowParty).When(() => plugin.Enabled.Value)
                .Toggle(L("일반 시민과 주민"), plugin.ShowCitizens).When(() => plugin.Enabled.Value)

                .Header(L("모양"))
                .Slider(L("글자 크기"), plugin.FontSize, 9, 20).When(() => plugin.Enabled.Value)
                .Slider(L("배경 투명도 (%)"), plugin.BackgroundOpacity, 20, 95).When(() => plugin.Enabled.Value)
                .Slider(L("세로 위치 (px)"), plugin.OffsetY, -30, 40).When(() => plugin.Enabled.Value)
                .Toggle(L("역할별 글자 색상"), plugin.ColorByRole).When(() => plugin.Enabled.Value)

                .Header(L("단축키"))
                .Key(
                    toggleLabel,
                    () => HamKeys.Name(plugin.ToggleKey.Value),
                    () => HamKeyDialog.Show(
                        TagText.T("'{0}'에 쓸 키를 누른다", toggleLabel()) + "\n"
                        + TagText.T("Shift, Ctrl, Alt와 함께 눌러도 된다") + "\n"
                        + TagText.T("Enter는 쓸 수 없다"),
                        TagText.T("키 지우기"),
                        false,
                        picked => plugin.ToggleKey.Value = picked
                    ),
                    () => plugin.ToggleKey.Value = (KeyboardShortcut)plugin.ToggleKey.DefaultValue
                );
        }

        static void AfterCreateMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
            Plugin.Guard("system menu", () => HamOptions.Door(__result));
        }

        static void AfterSceneLateUpdate() {
            Plugin.LastRenderFrame = Time.frameCount;
            Plugin.Guard("overlay update", TagOverlay.Refresh);
        }
    }
}
