using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HamShared;
using UnityEngine;

namespace HamAutoExploreWork {
    internal enum RepeatTrigger { Hold, Always, Toggle, Off }

    // What a repeat would take if the player started the act under the pointer now. The player
    // sees it before the click, so a target the repeat does not know is no surprise afterwards.
    internal static class Preview {
        const int Frames = 30;
        internal static Point Forced;               // set by the QA entry in place of the pointer
        static readonly List<int> tiles = new List<int>();   // x, z of every target
        static readonly Point at = new Point();
        static int frame = -1000;
        static bool known;

        internal static int Count { get { return tiles.Count / 2; } }

        internal static void Clear() { known = false; tiles.Clear(); }

        // True when the act under the pointer is one the mod repeats and has targets.
        internal static bool Update() {
            var act = Planned();
            if (act == null) { Clear(); return false; }
            var pos = act.pos;
            if (known && pos.Equals(at) && Time.frameCount - frame < Frames) return tiles.Count > 0;
            Clear();
            known = true;
            at.Set(pos);
            frame = Time.frameCount;
            var key = Targets.Describe(act);
            if (key == null) return false;
            var map = EClass._map;
            var bounds = map.bounds;
            int range = Plugin.Instance.Range.Value, size = map.Size;
            int minX = Mathf.Max(0, Mathf.Max(bounds.x, pos.x - range));
            int maxX = Mathf.Min(size - 1, Mathf.Min(bounds.maxX, pos.x + range));
            int minZ = Mathf.Max(0, Mathf.Max(bounds.z, pos.z - range));
            int maxZ = Mathf.Min(size - 1, Mathf.Min(bounds.maxZ, pos.z + range));
            for (int x = minX; x <= maxX; x++) for (int z = minZ; z <= maxZ; z++) {
                if (Targets.Candidate(key, map, x, z) != null) { tiles.Add(x); tiles.Add(z); }
            }
            return tiles.Count > 0;
        }

        internal static void Draw() {
            for (int i = 0; i < tiles.Count; i += 2) Area.Mark(tiles[i], tiles[i + 1], Area.Target);
        }

        // The mining or harvesting act a click on the pointed tile would start.
        static TaskPoint Planned() {
            var pc = EClass.pc;
            if (Forced != null) {
                if (Forced.cell.HasBlock) return new TaskMine { pos = Forced.Copy() };
                return TaskHarvest.TryGetAct(pc, Forced.Copy());
            }
            if (EClass.scene.actionMode != ActionMode.Adv || EClass.ui.isPointerOverUI) return null;
            return One(ActionMode.Adv.planRight) ?? One(ActionMode.Adv.planLeft);
        }

        static TaskPoint One(ActPlan plan) {
            if (plan == null || plan.list.Count != 1) return null;
            var act = plan.list[0].act;
            return act is TaskMine || act is TaskHarvest ? (TaskPoint)act : null;
        }
    }

    // Watches the act the player starts. When the repeat is armed and the act is one the mod knows,
    // a job continues it on the same kind of target. No game method is patched for this.
    internal static class Repeat {
        internal static bool ForceArmed;   // set by the QA entry in place of the keyboard
        internal static bool Toggled { get; private set; }
        static AIAct seen, pendingAct;
        static TargetKey pendingKey;
        static int pendingSeed;
        static string pendingActName;
        static Thing pendingTool;
        static KeyCode pendingKeyCode;
        static KeyCode[] keyboard;

        internal static void Forget(AIAct current = null) {
            seen = current;
            pendingAct = null;
            pendingKey = null;
            pendingTool = null;
            pendingKeyCode = KeyCode.None;
        }

        // Harmony prefix on Chara.SetAI: SetAIImmediate runs the first tick synchronously, which
        // can pick a ripe crop (clearing CanHarvest) or finish a fast sickle/harvest act in place
        // before Update polls pc.ai. Snapshot the pre-tick target key and seed baseline here.
        static void BeforeSetAI(Chara __instance, AIAct g) {
            try {
                if (!Plugin.Instance || Plugin.Instance.Off || __instance == null || !__instance.IsPC) return;
                if (g == null || Auto.Active != null || !Auto.Ready() || !Armed()) return;
                var key = Targets.Describe(g);
                if (key == null) return;
                pendingAct = g;
                pendingKey = key;
                pendingSeed = key.ReapSeed ? Targets.CountSeeds(key) : 0;
                pendingActName = g.Name;
                pendingTool = __instance.Tool;
            } catch {
                pendingAct = null;
                pendingKey = null;
                pendingTool = null;
            }
        }

        internal static void ResetToggle() {
            Toggled = false;
            pendingKeyCode = KeyCode.None;
            Preview.Clear();
        }

        internal static void Toggle() {
            Toggled = !Toggled;
            Preview.Clear();
            Indicator.Flash(AutoText.T(Toggled ? "반복: 켬" : "반복: 끔"), Toggled ? Speech.Tone.Good : Speech.Tone.Dim);
        }

        // Watches the repeat key while Trigger is Toggle. Plain keys flip on press; modifier keys
        // such as LeftShift flip only on a tap of their own so chords like Shift+L keep working.
        internal static void TickKey() {
            var plugin = Plugin.Instance;
            if (plugin.Trigger.Value != RepeatTrigger.Toggle) {
                if (Toggled) ResetToggle();
                else pendingKeyCode = KeyCode.None;
                return;
            }
            var key = plugin.HoldKey.Value;
            if (key == KeyCode.None || HamKeyDialog.Busy || EInput.isInputFieldActive || EClass.ui.IsActive || Area.Selecting || HamKeys.Typing()) {
                pendingKeyCode = KeyCode.None;
                return;
            }
            if (!HamKeys.IsModifier(key)) {
                pendingKeyCode = KeyCode.None;
                if (HamKeys.Down(new KeyboardShortcut(key))) Toggle();
                return;
            }
            bool down = Input.GetKeyDown(key);
            bool up = Input.GetKeyUp(key);
            bool other = (down || pendingKeyCode == key) && OtherInputDown(key);
            FeedModifier(key, down, up, other);
        }

        // State machine for a modifier used as the toggle key. Also driven by the QA entry.
        internal static void FeedModifier(KeyCode key, bool down, bool up, bool otherDown) {
            if (down) pendingKeyCode = otherDown ? KeyCode.None : key;
            if (pendingKeyCode != key) return;
            if (otherDown) { pendingKeyCode = KeyCode.None; return; }
            if (up) { pendingKeyCode = KeyCode.None; Toggle(); }
        }

        static bool OtherInputDown(KeyCode allowed) {
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) return true;
            if (!Input.anyKeyDown) return false;
            if (keyboard == null) {
                var list = new List<KeyCode>();
                foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
                    if (k > KeyCode.None && k < KeyCode.Mouse0 && !list.Contains(k)) list.Add(k);
                keyboard = list.ToArray();
            }
            for (int i = 0; i < keyboard.Length; i++) {
                var k = keyboard[i];
                if (k != allowed && Input.GetKeyDown(k)) return true;
            }
            return false;
        }

        internal static bool Armed() {
            if (ForceArmed) return true;
            var plugin = Plugin.Instance;
            switch (plugin.Trigger.Value) {
                case RepeatTrigger.Always: return true;
                case RepeatTrigger.Toggle: return Toggled;
                case RepeatTrigger.Hold: return plugin.HoldKey.Value != KeyCode.None && Input.GetKey(plugin.HoldKey.Value);
            }
            return false;
        }

        internal static void Watch() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (!ReferenceEquals(ai, pendingAct) && pendingAct != null && pendingKey != null && pendingAct.status == AIAct.Status.Success && pc.HasNoGoal) {
                ai = pendingAct;
            }
            if (ReferenceEquals(ai, seen)) return;
            seen = ai;
            TargetKey snap = null;
            int snapSeed = 0;
            string snapName = null;
            Thing snapTool = null;
            if (ai != null && ReferenceEquals(ai, pendingAct)) {
                snap = pendingKey;
                snapSeed = pendingSeed;
                snapName = pendingActName;
                snapTool = pendingTool;
            }
            pendingAct = null;
            pendingKey = null;
            pendingTool = null;
            if (ai == null || (!ai.IsRunning && (snap == null || ai.status != AIAct.Status.Success))) return;
            if (Guard(ai)) return;
            if (snap == null && !Armed()) return;
            if (snap == null) {
                var animals = AnimalJob.From(ai);
                if (animals != null) { Auto.Start(animals); return; }
            }
            var key = snap ?? Targets.Describe(ai);
            if (key == null) return;
            var first = (TaskPoint)ai;
            int range = Plugin.Instance.Range.Value;
            Auto.Start(new WorkJob {
                Key = key, Pick = (map, x, z) => Targets.Candidate(key, map, x, z), Act = snapName ?? first.Name, Name = key.Name,
                X0 = first.pos.x - range, Z0 = first.pos.z - range, X1 = first.pos.x + range, Z1 = first.pos.z + range,
                Target = first.pos.Copy(), Current = first, Tool = snap != null ? snapTool : pc.Tool,
                SeedLast = snap != null ? snapSeed : (key.ReapSeed ? Targets.CountSeeds(key) : 0)
            });
        }

        // An act the game repeats by itself gets a job that watches it, whatever the repeat key
        // does: fishing its own, the others one that only knows the stamina line. The stamina
        // line applies to all of them only while GuardGameActs is on, in FishJob too. A player
        // who starts such an act below the line has decided to, and is left alone.
        static bool Guard(AIAct ai) {
            var plugin = Plugin.Instance;
            var fishing = ai as AI_Fish;
            if (fishing != null && fishing.pos != null && plugin.FishingContinue.Value) { Auto.Start(new FishJob(fishing)); return true; }
            var watering = ai as TaskWater;
            if (watering != null && watering.dest != null && !watering.dest.cell.HasFire && plugin.WaterRefill.Value) {
                var can = watering.waterCan;
                var canThing = can != null ? can.owner as Thing : null;
                if (canThing != null) { Auto.Start(new WaterJob(watering, canThing, can)); return true; }
            }
            if (!WatchJob.Covers(ai)) return false;
            if (plugin.GuardGameActs.Value && plugin.StopStaminaPercent.Value > 0 && !Safety.LowStamina()) Auto.Start(new WatchJob(ai));
            return true;
        }
    }
}
