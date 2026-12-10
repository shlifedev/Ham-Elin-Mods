using System.Collections.Generic;
using UnityEngine;

namespace HamAutoExploreWork {
    // Help for farming that is not a job: what a plant is doing, what it grew from, and fruit trees
    // on a field that bear again after fertilizer.
    internal static class Farming {
        // Harmony postfix on ObjInfo.InspectName: the name the game shows for the plant under the pointer.
        static void GrowthText(ObjInfo __instance, ref string __result) {
            try {
                if (!Plugin.Instance || Plugin.Instance.Off || !Plugin.Instance.GrowthInfo.Value || __instance == null || __instance.pos == null || __result == null) return;
                string extra = Growth(__instance.pos.cell);
                if (extra != null) __result += " [" + extra + "]";
            } catch (System.Exception e) { Plugin.Warn("Growth text failed: " + e.Message); }
        }

        // "Growth 2/4 · about 6 days to harvest · watered", or null for a tile without a growing plant.
        internal static string Growth(Cell cell) {
            if (cell == null || !cell.HasObj) return null;
            // Reading Cell.growth points the game's shared grow system at this cell.
            var growth = cell.growth;
            if (growth == null || growth.stages == null || growth.IsWithered()) return null;
            int stage = cell.objVal / 30, progress = cell.objVal % 30;
            int goal = growth.HarvestStage > 0 ? growth.HarvestStage : growth.StageLength - 1;
            if (goal <= 0) return null;
            var parts = new List<string> { AutoText.T("성장 {0}/{1}", Mathf.Min(stage, goal) + 1, goal + 1) };
            if (stage < goal && growth.HarvestStage > 0) {
                // The game adds one step a day, two on watered ground, and a stage takes 30.
                int step = Mathf.Max(1, growth.Step * (cell.isWatered ? 2 : 1));
                int days = (30 - progress + step - 1) / step + (goal - stage - 1) * ((30 + step - 1) / step);
                parts.Add(AutoText.T("수확까지 약 {0}일", days));
            }
            if (cell.isWatered) parts.Add(AutoText.T("물 줌"));
            return string.Join(" · ", parts.ToArray());
        }

        // The examine key on a sown plant: show the seed it grew from, with its level and traits.
        internal static void Examine() {
            var hit = EClass.scene.mouseTarget;
            if (hit == null || !hit.isValid || hit.card != null || hit.pos == null) return;
            var plant = EClass._map.TryGetPlant(hit.pos.cell);
            if (plant == null || plant.seed == null) return;
            EClass.ui.AddLayer<LayerInfo>().Set(plant.seed, true);
        }

        // A picked fruit tree on the player's land that fertilizer would let bear fruit again.
        // Nothing regrows without the patch on the fertilizer or in a mod that switched itself
        // off, so area work must not count on it then.
        internal static bool WouldRegrow(Cell cell) {
            if (!Plugin.Instance || Plugin.Instance.Off || !Plugin.Hooked("TraitFertilizer.OnSimulateHour")) return false;
            if (!Plugin.Instance.RegrowFruitTrees.Value || EClass._zone == null || !EClass._zone.IsPCFaction) return false;
            if (cell == null || !cell.HasObj || !cell.isHarvested) return false;
            var growth = cell.growth as GrowSystemTree;
            return growth != null && growth.stage.idx == growth.HarvestStage;
        }

        // Harmony prefix on TraitFertilizer.OnSimulateHour. A fruit tree on a field stays at its
        // fruit stage for good once it is picked. Fertilizer sets it one stage back, so it grows
        // into fruit again.
        static void Regrow(TraitFertilizer __instance) {
            try {
                if (__instance == null || __instance.Defertilize) return;
                var owner = __instance.owner;
                if (owner == null || !owner.IsInstalled) return;
                var cell = owner.Cell;
                if (!WouldRegrow(cell)) return;
                var growth = (GrowSystemTree)cell.growth;
                growth.SetStage(growth.HarvestStage - 1);
                cell.isHarvested = false;
                EClass._map.RefreshSingleTile(cell.x, cell.z);
            } catch (System.Exception e) { Plugin.Warn("Fruit regrowth failed: " + e.Message); }
        }
    }
}
