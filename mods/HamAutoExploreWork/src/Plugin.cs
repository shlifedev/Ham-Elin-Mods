using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HamShared;
using HarmonyLib;
using UnityEngine;

namespace HamAutoExploreWork {
    // Entry point. Auto is the one scheduler: it runs at most one job (WorkJob, ExploreJob, AnimalJob,
    // FishJob, WaterJob, WatchJob) and only that job gives the character its next act. Keys reads the hotkeys,
    // Repeat turns an act the player starts into a job, Area lets the player mark tiles, Indicator and
    // Speech tell the player what the mod is doing and Settings is the one place to change it.
    // BepInEx plugin class of Ham Auto Explore & Work.
    [BepInPlugin(Id, "Ham Auto Explore & Work", BuildInfo.ModVersion)]
    public sealed class Plugin : BaseUnityPlugin {
        internal const string Id = "ham.elin.auto";
        internal static Plugin Instance;
        // "Type.method" of every patch that failed. The helpers below are the mod's names for the
        // shared ones in shared/HamCore.
        internal static List<string> HookFailures { get { return HamHooks.Failures; } }
        internal ConfigEntry<RepeatTrigger> Trigger;
        internal ConfigEntry<KeyCode> HoldKey, StopKey, AreaKey;
        internal ConfigEntry<KeyboardShortcut> ExploreKey, ExploreModeKey, PickUpKey, StairsDownKey, StairsUpKey;
        internal ConfigEntry<int> Range, SeedReapLimit, StopStaminaPercent, AreaMaxSide, ExploreRestHpPercent, ExploreRestManaPercent, ExploreStopHpPercent, ExploreStopManaPercent;
        internal ConfigEntry<bool> StopOnDanger, StopWhenOverweight, ProtectOwned, ShowStatus, SimilarTargets, SameFarmField, FightBack, UnseenTargets;
        internal ConfigEntry<bool> ExplorePickUp, ExploreAtHome, ExploreFight, ExploreChests, ExploreTraps, ExploreShrines, ExploreGather, ExploreMine, ExploreEat, ExploreDescend;
        internal ConfigEntry<bool> GrowthInfo, ExamineCrop, RegrowFruitTrees, WaterRefill;
        internal ConfigEntry<string> ExploreIgnore;
        internal ConfigEntry<bool> DumpWhenOverweight, GuardGameActs, StopForAllies, IgnoreDamageOverTime, NextStack;
        internal ConfigEntry<int> EnemyRange, IgnoreWeakPercent;
        internal ConfigEntry<bool> StopAtStrongEnemy, StopAtRareItem, StopAtChoiceShrine, StopAtHardLock, SkipOverload, IgnoreMenu;
        internal ConfigEntry<bool> FishingContinue, FishingEat, AnimalShear, AnimalBrush;
        Harmony harmony;
        int faults;
        bool lateHooks;

        // The mod switched itself off after repeated failures. Its patches stay in the game, so every
        // patch that changes what the game does or shows checks this. The entries in the Esc menu
        // stay, so the settings and the guide can still be opened.
        internal bool Off { get { return faults >= 5; } }

        void Awake() {
            Instance = this;
            Trigger = Config.Bind("Repeat", "Trigger", RepeatTrigger.Hold, "When mining or harvesting continues on its own. Hold: only while the repeat key is down when you start. Always: every time. Toggle: tap the repeat key to switch repeat on or off. Off: never.");
            HoldKey = Config.Bind("Repeat", "HoldKey", KeyCode.LeftShift, "Hold this key while you start mining or harvesting to repeat it, or tap it to switch repeat on and off when Trigger is Toggle.");
            StopKey = Config.Bind("Repeat", "StopKey", KeyCode.None, "Extra key that stops the running job. A map click, a movement key and Esc always stop it.");
            SimilarTargets = Config.Bind("Repeat", "SimilarTargets", true, "A repeat that starts on a plant continues with every plant of the same family: any tree after a tree, any flower after a flower. Off: only the same species.");
            SameFarmField = Config.Bind("Repeat", "SameFarmField", true, "A repeat that starts on a crop in a plowed field, or a water crop in water, continues only within the orthogonally connected field or water.");
            SeedReapLimit = Config.Bind("Repeat", "SeedReapLimit", 0, new ConfigDescription("Stop repeating seed reaping with a sickle or scythe once at least this many new seeds have been collected. 0 turns the limit off.", new AcceptableValueRange<int>(0, 100)));
            Range = Config.Bind("Repeat", "Range", 30, new ConfigDescription("How many tiles from the first target the job may reach.", new AcceptableValueRange<int>(1, 100)));
            UnseenTargets = Config.Bind("Repeat", "UnseenTargets", true, "Repeating and area work also take targets on tiles the character has not seen yet. Off: only what the character has seen.");

            AreaKey = Config.Bind("Area", "AreaKey", KeyCode.LeftAlt, "Hold this key and left-click a tile to start marking an area. Move the pointer and left-click again to work on every target in it with the held tool or item.");
            AreaMaxSide = Config.Bind("Area", "MaxSide", 30, new ConfigDescription("The longest side of a marked area, in tiles.", new AcceptableValueRange<int>(2, 60)));
            NextStack = Config.Bind("Area", "NextStack", true, "When the seeds, tiles or fertilizer in hand run out during area work, take the next stack of the same kind from the bag and go on. Stacks marked as important stay in the bag.");

            // These are a key alone or with Shift, Ctrl and Alt, written as "L + LeftShift". A key
            // answers only while exactly its modifiers are held.
            ExploreKey = Config.Bind("Explore", "Key", new KeyboardShortcut(KeyCode.L), "Starts and stops exploring.");
            ExploreModeKey = Config.Bind("Explore", "ModeKey", new KeyboardShortcut(KeyCode.L, KeyCode.LeftShift), "Switches what exploring also does: nothing, gathering, vein mining, or both.");
            PickUpKey = Config.Bind("Explore", "PickUpKey", new KeyboardShortcut(KeyCode.L, KeyCode.LeftControl), "Switches item pickup while exploring on or off.");
            StairsDownKey = Config.Bind("Explore", "StairsDownKey", new KeyboardShortcut(KeyCode.Comma), "Walk to the stairs down that the character has seen.");
            StairsUpKey = Config.Bind("Explore", "StairsUpKey", new KeyboardShortcut(KeyCode.Period), "Walk to the stairs up that the character has seen.");
            ExplorePickUp = Config.Bind("Explore", "PickUp", true, "Pick up items on the way. The game's own pickup filter applies, and items you dropped yourself are left alone.");
            ExploreAtHome = Config.Bind("Explore", "PickUpAtHome", true, "Also pick up loose items on your own land.");
            ExploreFight = Config.Bind("Explore", "Fight", true, "Fight hostile creatures in sight with the game's auto combat. Off: stop exploring when one comes into view.");
            ExploreChests = Config.Bind("Explore", "OpenContainers", true, "Open containers on the floor, pick locks within the character's skill, and take what the pickup rules allow.");
            ExploreTraps = Config.Bind("Explore", "DisarmTraps", true, "Try to disarm traps the character has spotted.");
            ExploreShrines = Config.Bind("Explore", "UseShrines", true, "Use shrines, except those that ask for a choice or call a fight.");
            ExploreGather = Config.Bind("Explore", "Gather", false, "Harvest plants, trees and rocks on the way with the tool in hand.");
            ExploreMine = Config.Bind("Explore", "MineVeins", false, "Mine ore, gem and crystal veins on the way with the tool in hand.");
            ExploreEat = Config.Bind("Explore", "Eat", true, "Eat prepared food from the bag when hungry. Food marked as important is never eaten.");
            ExploreDescend = Config.Bind("Explore", "Descend", false, "When a floor is explored, take the stairs down and continue there.");
            ExploreRestHpPercent = Config.Bind("Explore", "RestHpPercent", 50, new ConfigDescription("Rest when no enemy is near and health is below this share of its maximum. 0 turns it off.", new AcceptableValueRange<int>(0, 100)));
            ExploreRestManaPercent = Config.Bind("Explore", "RestManaPercent", 0, new ConfigDescription("Rest when no enemy is near and mana is below this share of its maximum. 0 turns it off.", new AcceptableValueRange<int>(0, 100)));
            ExploreStopHpPercent = Config.Bind("Explore", "StopHpPercent", 25, new ConfigDescription("Stop exploring when health falls below this share of its maximum. 0 turns it off. With the Mana Body feat, which takes a hit on mana once health is gone, health and mana count together, as in the game's own rule for a critical wound.", new AcceptableValueRange<int>(0, 90)));
            ExploreStopManaPercent = Config.Bind("Explore", "StopManaPercent", 0, new ConfigDescription("Stop exploring when mana falls below this share of its maximum. 0 turns it off.", new AcceptableValueRange<int>(0, 90)));
            ExploreIgnore = Config.Bind("Explore", "Ignore", "", "Item ids, item category ids and plant aliases that exploring never picks up or gathers, separated by commas.");
            IgnoreMenu = Config.Bind("Explore", "IgnoreMenu", true, "The menu of an item in the bag (right-click) has an entry that puts that kind of item on the Ignore list, or takes it off.");
            SkipOverload = Config.Bind("Explore", "SkipOverload", true, "Exploring leaves an item on the floor when picking it up would make the character overweight.");
            StopAtStrongEnemy = Config.Bind("Explore", "StopAtStrongEnemy", true, "Stop exploring once when a boss, a unique creature or a hostile far above the character's level comes into view. Starting again goes on and fights it.");
            StopAtRareItem = Config.Bind("Explore", "StopAtRareItem", true, "Stop exploring once at a legendary or better item that exploring does not pick up itself.");
            StopAtChoiceShrine = Config.Bind("Explore", "StopAtChoiceShrine", true, "Stop exploring once at a shrine that asks for a choice or calls a fight, which exploring never uses itself.");
            StopAtHardLock = Config.Bind("Explore", "StopAtHardLock", false, "Stop exploring once at a container whose lock is beyond the character's skill.");

            StopStaminaPercent = Config.Bind("Safety", "StopStaminaPercent", 10, new ConfigDescription("Stop before the next target when stamina is below this share of its maximum. 0 turns the check off.", new AcceptableValueRange<int>(0, 90)));
            FightBack = Config.Bind("Safety", "FightBack", true, "When a hostile creature that is after the party comes into view during repeating or area work, fight it with the game's auto combat and then go on with the work. The work stops instead when health is below Explore / StopHpPercent.");
            StopOnDanger = Config.Bind("Safety", "StopOnDanger", true, "Stop repeating or area work when the character is hurt or a hostile creature that is after the party comes into view. With FightBack on this applies only to damage without an enemy in sight and to an enemy the character cannot reach.");
            StopWhenOverweight = Config.Bind("Safety", "StopWhenOverweight", true, "Stop before the next target when the character is overweight.");
            ProtectOwned = Config.Bind("Safety", "ProtectOwned", true, "Leave alone what you made: walls and floors you built and plants you sowed that are not ripe. A repeat that starts on one of those works on them.");
            DumpWhenOverweight = Config.Bind("Safety", "DumpWhenOverweight", true, "On your own land or in your tent, an overweight character first puts things away with the game's own dump command, which follows the rules of each container, and then goes on with the job.");
            GuardGameActs = Config.Bind("Safety", "GuardGameActs", true, "The stamina rule also ends the acts the game repeats by itself: fishing, watering, cleaning and playing music.");
            StopForAllies = Config.Bind("Safety", "StopForAllies", true, "Stop the job when a member of the party becomes critically wounded or falls.");
            IgnoreDamageOverTime = Config.Bind("Safety", "IgnoreDamageOverTime", true, "Damage from poison, bleeding or burning with no enemy in sight does not stop repeating or area work.");
            EnemyRange = Config.Bind("Safety", "EnemyRange", 8, new ConfigDescription("How many tiles away a hostile creature in sight counts for a job.", new AcceptableValueRange<int>(2, 12)));
            IgnoreWeakPercent = Config.Bind("Safety", "IgnoreWeakPercent", 0, new ConfigDescription("A hostile creature whose level is below this share of the character's level is left alone until it is after the party or stands next to the character. 0 turns it off.", new AcceptableValueRange<int>(0, 100)));

            GrowthInfo = Config.Bind("Farming", "GrowthInfo", true, "Show the growth stage of a plant and the days to its harvest when the pointer is on it.");
            ExamineCrop = Config.Bind("Farming", "ExamineCrop", true, "The game's examine key on a sown plant shows the seed it grew from.");
            RegrowFruitTrees = Config.Bind("Farming", "FertilizerRegrowsFruit", true, "Fertilizer on a fruit tree that was picked on a field lets it bear fruit again. This changes a rule of the game.");
            WaterRefill = Config.Bind("Farming", "AutoRefillWater", true, "When the watering can runs dry while watering crops, walk to the nearest reachable water source, refill it, and continue watering.");

            FishingContinue = Config.Bind("Fishing", "Continue", true, "Fishing the player started goes back to the same water after the character ate, put the catch away or fought. It stops by the stamina rule while Safety / GuardGameActs is on.");
            FishingEat = Config.Bind("Fishing", "Eat", true, "Eat prepared food from the bag when hungry while fishing. Food marked as important is never eaten.");

            AnimalShear = Config.Bind("Animals", "Shear", true, "Shearing started with the hold key down goes on with every animal in range that can be sheared.");
            AnimalBrush = Config.Bind("Animals", "Brush", true, "Brushing one of your own animals with the hold key down goes on with every animal of yours in range that wants it.");

            ShowStatus = Config.Bind("General", "ShowStatus", true, "Show what the mod is doing: a cue beside the pointer while a repeat or an area is being aimed, with the targets marked on the map, and the character's speech bubble when a key switches something, when a job starts, fights or meets something on the way, and when it stops.");
            // The first builds had a key for the settings menu. Its line would stay in the config
            // file as an unknown entry, and Elin Kit keeps its own key off every key it finds in
            // other mods' config files. Binding the entry and removing it drops the line.
            try {
                var oldKey = new ConfigDefinition("General", "SettingsKey");
                Config.Bind(oldKey, KeyCode.None);
                Config.Remove(oldKey);
                Config.Save();
            } catch (System.Exception e) {
                Logger.LogWarning("Old settings key not removed: " + e.Message);
            }
            harmony = new Harmony(Id);
            Hook(typeof(AM_Adv), "SetPressedAction", typeof(Area), prefix: "BlockClick");
            Hook(typeof(Chara), "SetAI", typeof(Repeat), prefix: "BeforeSetAI");
            Hook(typeof(TraitFertilizer), "OnSimulateHour", typeof(Farming), prefix: "Regrow");
            Hook(typeof(UIContextMenuManager), "Create", typeof(Settings), postfix: "SystemMenu");
            Guard("settings pages", Settings.Register);
            // The guide window: its font hook, and the pages beside the DLL.
            Guard("guide", () => {
                HamMarkdown.Patch(harmony);
                Guide.Init();
            });
            HamMod.Ready();
        }

        // Hooks on types whose static fields need a loaded world. Patching a method runs the static
        // initializer of its type, and ObjInfo's fails for good when no world exists yet. A failed
        // initializer breaks the game's own pointer handling, so this waits for a started game.
        internal void HookLate() {
            if (lateHooks) return;
            lateHooks = true;
            Hook(typeof(ObjInfo), "get_InspectName", typeof(Farming), postfix: "GrowthText");
            Hook(typeof(InvOwner), "ListInteractions", typeof(Ignore), postfix: "ItemMenu", args: new[] { typeof(ButtonGrid), typeof(bool) });
            Note("LATE HOOKS  failed-hooks=" + HookFailures.Count);
        }

        internal static void Guard(string what, Action action) { HamLog.Guard(what, action); }
        internal static void Warn(string text) { HamLog.Warn(text); }
        internal static void Note(string text) { HamLog.Note(text); }
        internal static bool Hooked(string name) { return HamHooks.Hooked(name); }

        // Patches one game method with static methods of `patches`. A failed patch is recorded and the
        // mod keeps running. Names used here are listed in touchpoints.json.
        internal void Hook(Type type, string method, Type patches, string prefix = null, string postfix = null, Type[] args = null) {
            HamHooks.Patch(harmony, type, method, patches, prefix, postfix, args: args);
        }

        void Update() {
            if (faults >= 5) return;
            try {
                HamKeyDialog.Tick();
                Auto.Tick();
                Indicator.Tick();
            } catch (Exception e) {
                // A broken frame must not leave the character working unattended.
                faults++;
                Auto.Abort();
                Logger.LogWarning("Update failed (" + faults + "/5): " + e);
                if (faults >= 5) Logger.LogWarning("Ham Auto Explore & Work is switched off until the game restarts.");
            }
        }

        void LateUpdate() {
            if (faults >= 5) return;
            try {
                Auto.Late();
                Indicator.Place();
            } catch (Exception e) {
                // The same as in Update: a mod that failed leaves no job and no area selection behind.
                faults++;
                Auto.Abort();
                Logger.LogWarning("Status line failed (" + faults + "/5): " + e);
                if (faults >= 5) Logger.LogWarning("Ham Auto Explore & Work is switched off until the game restarts.");
            }
        }
    }
}
