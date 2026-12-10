using System.Collections.Generic;

namespace HamAutoExploreWork {
    internal enum JobKind { Mine, Harvest }

    // The task for one tile of a job, or null when the tile is no target.
    internal delegate TaskPoint Picker(Map map, int x, int z);

    // What "the same kind of target" means for one job, taken from the act the player started.
    internal sealed class TargetKey {
        internal JobKind Kind;
        internal int Block, BlockMat;        // mining: the wall and its material
        internal int Obj;                    // harvesting a map object: a plant, a tree, a rock
        internal System.Type Family;         // the family of that plant, so that any tree counts when the first one was a tree
        internal bool Ripe, Mature;          // growth state of that object
        internal string ThingId;             // harvesting a thing that lies on the map
        internal bool Owned;                 // a wall the player built, or a plant the player sowed
        internal bool Crime;                 // the first act was already a crime in this zone
        internal string Name;                // localized name of the target for the status line
    }

    // Reads targets from the map and finds the next one for the running job.
    internal static class Targets {
        static int[] walked, looked;
        static int stamp;
        static readonly Queue<int> queue = new Queue<int>();

        // The key of an act the player started, or null when the mod does not repeat that act.
        internal static TargetKey Describe(AIAct act) {
            if (act == null) return null;
            if (act.GetType() == typeof(TaskMine)) {
                var mine = (TaskMine)act;
                var cell = mine.pos.cell;
                if (mine.mode != TaskMine.Mode.Default || !cell.HasBlock) return null;
                return new TargetKey {
                    Kind = JobKind.Mine, Block = cell._block, BlockMat = cell._blockMat, Owned = cell.isModified,
                    Crime = EClass._zone.IsCrime(EClass.pc, act), Name = cell.GetBlockName()
                };
            }
            if (act.GetType() == typeof(TaskHarvest)) {
                var harvest = (TaskHarvest)act;
                var cell = harvest.pos.cell;
                bool crime = EClass._zone.IsCrime(EClass.pc, act);
                if (harvest.mode == BaseTaskHarvest.HarvestType.Obj && cell.HasObj) {
                    return new TargetKey {
                        Kind = JobKind.Harvest, Obj = cell.obj, Family = Family(cell), Ripe = cell.CanHarvest(), Mature = IsMature(cell),
                        Owned = EClass._map.TryGetPlant(cell) != null, Crime = crime, Name = cell.GetObjName()
                    };
                }
                if (harvest.mode == BaseTaskHarvest.HarvestType.Thing && harvest.target != null) {
                    return new TargetKey { Kind = JobKind.Harvest, ThingId = harvest.target.id, Crime = crime, Name = harvest.target.Name };
                }
            }
            return null;
        }

        internal static bool Same(TargetKey a, TargetKey b) {
            return a.Kind == b.Kind && a.Block == b.Block && a.BlockMat == b.BlockMat && SameObj(a, b.Obj, b.Family)
                && a.Ripe == b.Ripe && a.Mature == b.Mature && a.ThingId == b.ThingId;
        }

        static bool IsMature(Cell cell) {
            var growth = cell.growth;
            return growth != null && growth.IsMature;
        }

        // The family of a plant by the game's growth rule: every tree is one family, every flower
        // another, and so on for weeds, herbs and the kinds of crops. Null for what does not grow.
        static System.Type Family(Cell cell) {
            var growth = cell.growth;
            if (growth == null) return null;
            if (growth is GrowSystemTree) return typeof(GrowSystemTree);
            if (growth is GrowSystemFlower) return typeof(GrowSystemFlower);
            return growth.GetType();
        }

        // With similar targets on, an oak continues with any tree. Otherwise only with oaks.
        static bool SameObj(TargetKey key, int obj, System.Type family) {
            if (key.Family != null && Plugin.Instance.SimilarTargets.Value) return family == key.Family;
            return obj == key.Obj;
        }

        // A repeat that picks ripe plants takes only ripe ones, so it never cuts what is still growing.
        // A repeat that fells or cuts also takes a plant that bears fruit: the game picks the fruit
        // first and the plant stays a target. Young and grown plants are never mixed.
        static bool SameState(TargetKey key, Cell cell) {
            if (key.Ripe && !cell.CanHarvest()) return false;
            return IsMature(cell) == key.Mature;
        }

        // For the log, when a repeat on plants ends with nothing left: how many plants of the family
        // stand in its range and why the job did not take them. Those not counted under a reason
        // were out of reach, too hard for the tool or someone's property.
        internal static string Explain(WorkJob job) {
            var key = job.Key;
            if (key == null || key.Kind != JobKind.Harvest || key.ThingId != null) return null;
            var map = EClass._map;
            var plugin = Plugin.Instance;
            int size = map.Size, family = 0, state = 0, owned = 0, unseen = 0, failed = 0;
            for (int x = System.Math.Max(0, job.X0); x <= job.X1 && x < size; x++) for (int z = System.Math.Max(0, job.Z0); z <= job.Z1 && z < size; z++) {
                if (!map.bounds.Contains(x, z)) continue;
                var cell = map.cells[x, z];
                if (!cell.HasObj || !SameObj(key, cell.obj, key.Family != null ? Family(cell) : null)) continue;
                family++;
                if (job.Skip.Contains(x + z * size)) failed++;
                else if (!SameState(key, cell)) state++;
                else if (plugin.ProtectOwned.Value && (map.TryGetPlant(cell) != null) != key.Owned) owned++;
                else if (!cell.isSeen && !plugin.UnseenTargets.Value) unseen++;
            }
            return "Left in range " + plugin.Range.Value + ": same family " + family + ", other growth state " + state + ", protected " + owned + ", unseen " + unseen + ", failed " + failed;
        }

        // The name of the target a repeat is working on now, which changes within a family.
        internal static string NameAt(TargetKey key, Point pos) {
            return key.Family != null && pos.cell.HasObj ? pos.cell.GetObjName() : key.Name;
        }

        // The nearest matching target by walking distance, as a ready task, or null.
        // This flood only ranks candidates. The task walks with the game's own pathfinder, and a
        // target it cannot reach comes back as a failed task and is skipped from then on.
        internal static TaskPoint FindNext(WorkJob job) {
            var map = EClass._map;
            int size = map.Size;
            if (walked == null || walked.Length != size * size) { walked = new int[size * size]; looked = new int[size * size]; stamp = 0; }
            stamp++;
            queue.Clear();
            var from = EClass.pc.pos;
            var near = job.Target ?? from;
            // The flood may leave the job's tiles by a few steps to walk around an obstacle, and it
            // must reach them from where the character stands.
            int wx0 = System.Math.Min(job.X0, from.x) - 8, wz0 = System.Math.Min(job.Z0, from.z) - 8;
            int wx1 = System.Math.Max(job.X1, from.x) + 8, wz1 = System.Math.Max(job.Z1, from.z) + 8;
            walked[from.x + from.z * size] = stamp;
            queue.Enqueue(from.x); queue.Enqueue(from.z); queue.Enqueue(0);
            TaskPoint best = null;
            int bestDepth = 0, bestGap = 0;
            while (queue.Count > 0) {
                int x = queue.Dequeue(), z = queue.Dequeue(), depth = queue.Dequeue();
                if (best != null && depth > bestDepth) break;
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                    int tx = x + dx, tz = z + dz;
                    if (tx < 0 || tz < 0 || tx >= size || tz >= size || !map.bounds.Contains(tx, tz)) continue;
                    int index = tx + tz * size;
                    // Targets next to this tile, or on it: the game works on them from one tile away.
                    if (looked[index] != stamp) {
                        looked[index] = stamp;
                        if (tx >= job.X0 && tx <= job.X1 && tz >= job.Z0 && tz <= job.Z1 && !job.Skip.Contains(index)) {
                            var task = job.Pick(map, tx, tz);
                            if (task != null) {
                                int gap = near.Distance(tx, tz);
                                if (best == null || gap < bestGap) { best = task; bestDepth = depth; bestGap = gap; }
                            }
                        }
                    }
                    if ((dx != 0 || dz != 0) && walked[index] != stamp && tx >= wx0 && tx <= wx1 && tz >= wz0 && tz <= wz1 && !map.cells[tx, tz].blocked) {
                        walked[index] = stamp;
                        queue.Enqueue(tx); queue.Enqueue(tz); queue.Enqueue(depth + 1);
                    }
                }
            }
            return best;
        }

        // A wall the player has seen, or one that stands next to open ground the player has seen.
        // The game marks a tile as seen when it draws it, so a wall uncovered a moment ago is not marked yet.
        internal static bool Known(Map map, int x, int z) {
            if (map.cells[x, z].isSeen || Plugin.Instance.UnseenTargets.Value) return true;
            int size = map.Size;
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                int nx = x + dx, nz = z + dz;
                if (nx < 0 || nz < 0 || nx >= size || nz >= size) continue;
                var near = map.cells[nx, nz];
                if (near.isSeen && !near.blocked) return true;
            }
            return false;
        }

        internal static TaskPoint Candidate(TargetKey key, Map map, int x, int z) {
            var cell = map.cells[x, z];
            var pc = EClass.pc;
            bool protect = Plugin.Instance.ProtectOwned.Value;
            TaskPoint task;
            if (key.Kind == JobKind.Mine) {
                if (cell._block != key.Block || cell._blockMat != key.BlockMat || !Known(map, x, z)) return null;
                if (protect && cell.isModified != key.Owned) return null;
                var point = new Point(x, z);
                if (!TaskMine.CanMine(point, pc.Tool)) return null;
                task = new TaskMine { pos = point };
            } else if (!cell.isSeen && !Plugin.Instance.UnseenTargets.Value) {
                return null;
            } else if (key.ThingId == null) {
                if (!cell.HasObj) return null;
                System.Type family = key.Family != null && Plugin.Instance.SimilarTargets.Value ? Family(cell) : null;
                if (!SameObj(key, cell.obj, family)) return null;
                if (!SameState(key, cell)) return null;
                if (protect && (map.TryGetPlant(cell) != null) != key.Owned) return null;
                var harvest = TaskHarvest.TryGetAct(pc, new Point(x, z));
                if (harvest == null || harvest.mode != BaseTaskHarvest.HarvestType.Obj) return null;
                task = harvest;
            } else {
                var things = cell.Things;
                if (things == null || things.Count == 0) return null;
                bool hasMatch = false;
                for (int i = 0; i < things.Count; i++) {
                    if (things[i] != null && things[i].id == key.ThingId) { hasMatch = true; break; }
                }
                if (!hasMatch) return null;
                var harvest = TaskHarvest.TryGetAct(pc, new Point(x, z));
                if (harvest == null || harvest.mode != BaseTaskHarvest.HarvestType.Thing || harvest.target == null || harvest.target.id != key.ThingId) return null;
                task = harvest;
            }
            // Never turn a lawful job into a crime because a neighbor belongs to someone.
            if (!key.Crime && EClass._zone.IsCrime(pc, task)) return null;
            return task;
        }
    }
}
