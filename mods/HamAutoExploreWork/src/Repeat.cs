using System.Collections.Generic;
using UnityEngine;

namespace HamAutoExploreWork {
    internal enum RepeatTrigger { Hold, Always, Off }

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
        static AIAct seen;

        internal static void Forget(AIAct current = null) { seen = current; }

        internal static bool Armed() {
            if (ForceArmed) return true;
            var plugin = Plugin.Instance;
            switch (plugin.Trigger.Value) {
                case RepeatTrigger.Always: return true;
                case RepeatTrigger.Hold: return plugin.HoldKey.Value != KeyCode.None && Input.GetKey(plugin.HoldKey.Value);
            }
            return false;
        }

        internal static void Watch() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (ReferenceEquals(ai, seen)) return;
            seen = ai;
            if (ai == null || !ai.IsRunning) return;
            if (Guard(ai) || !Armed()) return;
            var animals = AnimalJob.From(ai);
            if (animals != null) { Auto.Start(animals); return; }
            var key = Targets.Describe(ai);
            if (key == null) return;
            var first = (TaskPoint)ai;
            int range = Plugin.Instance.Range.Value;
            Auto.Start(new WorkJob {
                Key = key, Pick = (map, x, z) => Targets.Candidate(key, map, x, z), Act = first.Name, Name = key.Name,
                X0 = first.pos.x - range, Z0 = first.pos.z - range, X1 = first.pos.x + range, Z1 = first.pos.z + range,
                Target = first.pos.Copy(), Current = first, Tool = pc.Tool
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
            if (!WatchJob.Covers(ai)) return false;
            if (plugin.GuardGameActs.Value && plugin.StopStaminaPercent.Value > 0 && !Safety.LowStamina()) Auto.Start(new WatchJob(ai));
            return true;
        }
    }
}
