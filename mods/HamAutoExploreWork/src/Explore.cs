using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamAutoExploreWork {
    // Exploring: walk to the nearest place the character has not seen, and on the way pick up
    // items, open containers, disarm traps, use shrines, fight, rest and eat, each as its switch
    // allows. Every step is an act of the game (AI_Goto, GoalAutoCombat, AI_OpenLock ...), so it
    // costs the same time and gives the same results as doing it by hand.
    internal sealed class ExploreJob : Job {
        enum Step { None, Walk, Item, Chest, Trap, Shrine, Notice, Gather, Stairs, Fight, Meditate, Eat, Unload }

        struct Find {
            internal Step Step;
            internal int X, Z;
            internal Thing Thing;
            internal TaskPoint Task;
            internal string Why;                             // Notice: the reason exploring stops beside the thing
        }

        const int MaxTries = 4;
        static int[] walked, looked;
        static int stamp;
        static readonly Queue<int> queue = new Queue<int>();
        static readonly string[] VeinCategories = { "ore", "gem", "crystal" };
        // What exploring has stopped for once: creatures and things by their id in the game. A
        // second start goes on past them. Forgotten with the game they belong to.
        static readonly HashSet<int> noted = new HashSet<int>();
        static Game notedWorld;

        internal static bool ForceFog, ForceAway;            // set by the QA entry: treat the map as one with fog, or as one away from home
        internal int Picked, Opened, Floors;
        internal bool ChangingZone;                          // the job itself is taking the stairs
        Step step;
        int target = -1, hpSeen, foeHp, fightHp, fightVital, fightAllies, restHp, restMana, restFails, scanFrame, idleFrame, scanLockSkill;
        Chara foe;
        Thing lockTarget, walkItem;
        Thing inHand;                                        // what the character held before a meal
        int walkItemNum;
        bool dumped, light;                                  // the dump was tried at this weight; items that would overload stay on the floor
        readonly HashSet<int> skip = new HashSet<int>();     // tiles this job gave up on
        readonly HashSet<int> outOfReach = new HashSet<int>(); // hostiles a fight could not hurt
        readonly Dictionary<int, int> tries = new Dictionary<int, int>();
        HashSet<string> excluded;                            // ids from the Ignore setting
        string excludedText;

        internal override string Status() {
            string what;
            switch (step) {
                case Step.Item: what = "줍기"; break;
                case Step.Chest: what = "상자"; break;
                case Step.Trap: what = "함정"; break;
                case Step.Shrine: what = "제단"; break;
                case Step.Gather: what = "채집"; break;
                case Step.Stairs: what = "계단"; break;
                case Step.Fight: what = "전투"; break;
                case Step.Meditate: what = "휴식"; break;
                case Step.Eat: what = "식사"; break;
                case Step.Unload: what = "짐 정리"; break;
                default: what = "이동"; break;
            }
            return AutoText.T("탐험 · {0} · 주운 것 {1}개", AutoText.T(what), Picked)
                + "\n" + AutoText.T("지도 클릭, 이동, Esc로 멈춘다");
        }

        // The steps worth a speech bubble. Walking, picking up and gathering happen all the time and stay quiet.
        internal override string Moment() {
            switch (step) {
                case Step.Fight: return "fight " + (foe != null ? foe.uid : 0);
                case Step.Chest: case Step.Trap: case Step.Shrine: case Step.Stairs: case Step.Meditate: case Step.Eat: case Step.Unload:
                    return step + " " + target;
                default: return null;
            }
        }
        internal override int MomentPart { get { return 1; } }
        internal override bool Danger { get { return step == Step.Fight; } }

        internal override string Summary(string reason) {
            return AutoText.T("탐험 끝 · 주운 것 {0}개 · {1}", Picked, reason);
        }

        // The job moved to another floor by the stairs it took itself.
        internal void EnterZone() {
            ChangingZone = false;
            ZoneUid = EClass._zone.uid;
            Floors++;
            Current = null;
            step = Step.None;
            target = -1;
            skip.Clear();
            outOfReach.Clear();
            tries.Clear();
            hpSeen = Safety.Vital();
        }

        internal override void Tick() {
            var pc = EClass.pc;
            var plugin = Plugin.Instance;
            var ai = pc.ai;
            // Asleep, paralyzed or in a menu: nothing to decide until the character can act again.
            if (pc.IsDisabled || EClass.ui.layers.Count > 0) return;
            if (ai is GoalEndTurn && ai.IsRunning) return;
            NoteDamage(pc);
            if (Safety.LowHealth()) { Auto.Stop("체력이 낮다"); return; }
            if (Safety.LowMana()) { Auto.Stop("마나가 낮다"); return; }

            bool busy = Current != null && ReferenceEquals(ai, Current) && ai.IsRunning;
            if (!busy && Current != null) {
                if (!pc.HasNoGoal && ai.IsRunning) { Auto.Stop("다른 행동을 시작했다"); return; }
                // An act that ended is settled before the next look around, so that a fight the
                // game stopped by the player's own rules is not started again.
                Finished();
                Current = null;
                if (Auto.Active != this) return;
            }
            if (!(busy && step == Step.Fight) && Time.frameCount - scanFrame >= 10) {
                scanFrame = Time.frameCount;
                Chara strong;
                var hostile = Hostile(out strong);
                if (strong != null) {
                    noted.Add(strong.uid);
                    Auto.Stop("강한 적을 발견했다", strong.Name);
                    return;
                }
                if (hostile != null) {
                    if (!plugin.ExploreFight.Value || pc.IsCriticallyWounded()) { Auto.Stop("적이 나타났다", hostile.Name); return; }
                    Fight(hostile);
                    return;
                }
            }
            // Walking toward a place that has come into view in the meantime: choose again.
            if (busy && (step != Step.Walk || target < 0 || !Seen(target))) return;
            Decide();
        }

        // A hit means something reached the character after all, so every hostile counts again.
        // With Mana Body a hit can land on mana alone.
        void NoteDamage(Chara pc) {
            int vital = Safety.Vital();
            if (hpSeen != 0 && vital < hpSeen) outOfReach.Clear();
            hpSeen = vital;
        }

        static bool Seen(int index) {
            int size = EClass._map.Size;
            return EClass._map.cells[index % size, index / size].isSeen;
        }

        // The act this job started has ended.
        void Finished() {
            var pc = EClass.pc;
            switch (step) {
                case Step.Fight: {
                    bool alive = foe != null && !foe.isDead && foe.ExistsOnMap;
                    string ended = alive ? Safety.FightAborted(fightVital, fightAllies) : null;
                    // A hostile the fight could not hurt, for example behind bars, is left alone until it hurts the character.
                    if (alive && foe.hp >= foeHp && pc.hp >= fightHp) outOfReach.Add(foe.uid);
                    foe = null;
                    if (ended != null) {
                        step = Step.None;
                        Current = null;
                        Auto.Stop(ended);
                        return;
                    }
                    break;
                }
                case Step.Unload:
                    if (Carry.Heavy() && Plugin.Instance.StopWhenOverweight.Value) {
                        step = Step.None;
                        Current = null;
                        Auto.Stop("짐이 너무 무겁다");
                        return;
                    }
                    break;
                case Step.Meditate:
                    if (pc.hp <= restHp && pc.mana.value <= restMana) restFails++; else restFails = 0;
                    break;
                case Step.Eat:
                    Carry.Rehold(inHand);
                    inHand = null;
                    break;
                case Step.Chest:
                    if (lockTarget != null && lockTarget.c_lockLv > 0) skip.Add(Index(lockTarget.pos));
                    lockTarget = null;
                    break;
                case Step.Gather:
                    if (Current.status == AIAct.Status.Success) Done++; else if (target >= 0) skip.Add(target);
                    break;
                case Step.Item:
                    // Stepping on the tile lets the game pick the item up before this job asks for it.
                    if (walkItem != null && (walkItem.isDestroyed || walkItem.GetRootCard() == pc)) { Picked += walkItemNum; Done++; }
                    break;
            }
            walkItem = null;
            step = Step.None;
        }

        void Decide() {
            var pc = EClass.pc;
            var plugin = Plugin.Instance;
            if (!Carry.Heavy()) dumped = false;
            else if (!dumped && Carry.CanDump(null)) {
                // At home the character first puts things away with the game's dump command, once.
                dumped = true;
                Start(Step.Unload, -1, new TaskDump());
                return;
            } else if (plugin.StopWhenOverweight.Value) { Auto.Stop("짐이 너무 무겁다"); return; }
            if (RestIfLow() || EatIfHungry()) return;
            // Gathering and mining cost stamina, and below zero they cost health. A tired character only explores.
            bool tired = Safety.LowStamina();
            Find found;
            if (!Scan(out found, !tired)) {
                if (plugin.ExploreDescend.Value && GoDown()) return;
                // The game marks tiles as seen a moment after the character moves. Look once more before giving up.
                if (idleFrame == 0) idleFrame = Time.frameCount;
                if (Time.frameCount - idleFrame < 30) return;
                // Say so when only the work that the character is too tired for is left.
                Auto.Stop(tired && Scan(out found, true) ? "스태미나가 부족하다" : "더 탐험할 곳이 없다");
                return;
            }
            idleFrame = 0;
            int index = found.X + found.Z * EClass._map.Size;
            var at = new Point(found.X, found.Z);
            int gap = pc.pos.Distance(at);
            switch (found.Step) {
                case Step.Walk:
                    if (gap <= 1) { skip.Add(index); return; }
                    Go(Step.Walk, at, 1, index);
                    return;
                case Step.Item:
                    if (gap > 1) {
                        walkItem = found.Thing;
                        walkItemNum = found.Thing.Num;
                        // A walk that ends on stairs takes them, so an item on stairs is taken from beside them.
                        Go(Step.Item, at, at.cell.blocked || LeadsAway(at) ? 1 : 0, index);
                        return;
                    }
                    if (!Take(found.Thing)) skip.Add(index);
                    EClass.player.EndTurn(false);
                    return;
                case Step.Chest: {
                    if (gap > 1) { Go(Step.Chest, at, 1, index); return; }
                    var chest = found.Thing;
                    if (chest.c_lockLv > 0) {
                        lockTarget = chest;
                        Start(Step.Chest, index, new AI_OpenLock { target = chest });
                        return;
                    }
                    int before = Picked;
                    foreach (var item in chest.things.ToList()) if (Wanted(item)) Take(item);
                    if (Picked > before) Opened++;
                    skip.Add(index);
                    EClass.player.EndTurn(false);
                    return;
                }
                case Step.Trap: {
                    if (gap > 1) { Go(Step.Trap, at, 1, index); return; }
                    var device = (TraitTrap)found.Thing.trait;
                    Bump(index);
                    // The same roll as the game's own disarm act: a failed attempt can set the trap off.
                    if (!device.TryDisarmTrap(pc) && pc.Evalue(1656) < 3 && EClass.rnd(2) == 0) device.ActivateTrap(pc);
                    EClass.player.EndTurn(false);
                    return;
                }
                case Step.Shrine: {
                    if (gap > 1) { Go(Step.Shrine, at, 1, index); return; }
                    skip.Add(index);
                    found.Thing.trait.OnUse(pc);
                    EClass.player.EndTurn(false);
                    return;
                }
                case Step.Notice:
                    // Something the player will want to see. Exploring walks up to it and stops, once.
                    if (gap > 1) { Go(Step.Notice, at, 1, index); return; }
                    noted.Add(found.Thing.uid);
                    Auto.Stop(found.Why, found.Thing.Name);
                    return;
                case Step.Gather:
                    Bump(index);
                    AM_Adv.actCount = 0;
                    Start(Step.Gather, index, found.Task);
                    return;
            }
        }

        void Start(Step next, int index, AIAct act) {
            // Only the walk to the stairs may end in another zone. Anything that comes between
            // ends that plan, and a zone change after it is not the job's own.
            if (next != Step.Stairs) ChangingZone = false;
            step = next;
            target = index;
            Current = act;
            EClass.pc.SetAIImmediate(act);
        }

        // Stairs or another way out of the map stand on this tile.
        static bool LeadsAway(Point at) {
            var things = at.cell.Things;
            if (things == null) return false;
            for (int i = 0; i < things.Count; i++) if (things[i].trait is TraitNewZone) return true;
            return false;
        }

        static bool Noted(int uid) {
            if (!ReferenceEquals(notedWorld, EClass.game)) { noted.Clear(); notedWorld = EClass.game; }
            return noted.Contains(uid);
        }

        // For the QA entry: what the save already holds is not what a scenario looks for.
        internal static void MarkNoted(int uid) { Noted(uid); noted.Add(uid); }

        void Go(Step next, Point at, int dist, int index) {
            if (Bump(index)) return;
            Start(next, index, new AI_Goto(at, dist));
        }

        // Counts an attempt on a tile. True when the tile has had its chances and is given up.
        bool Bump(int index) {
            int count;
            tries.TryGetValue(index, out count);
            tries[index] = ++count;
            if (count <= MaxTries) return false;
            skip.Add(index);
            return true;
        }

        static int Index(Point p) { return p.x + p.z * EClass._map.Size; }
        // What the job does now and where, for the QA entry.
        internal string Doing { get { int size = EClass._map.Size; return step + (target >= 0 ? "@" + target % size + "/" + target / size : ""); } }

        // ---- threats ----

        // The nearest hostile in sight that counts. strong: one of those in sight that exploring
        // stops for once instead of fighting it, when the player asked for that.
        Chara Hostile(out Chara strong) {
            var pc = EClass.pc;
            Chara best = null;
            strong = null;
            int bestGap = int.MaxValue;
            bool wary = Plugin.Instance.StopAtStrongEnemy.Value;
            var charas = EClass._map.charas;
            for (int i = 0; i < charas.Count; i++) {
                var c = charas[i];
                if (c == null || c.isDead || !c.IsHostile() || c.IsPCFactionOrMinion || outOfReach.Contains(c.uid)) continue;
                int gap = pc.pos.Distance(c.pos);
                if (!Safety.Counts(c, gap) || !pc.CanSeeLos(c)) continue;
                if (wary && strong == null && Strong(c, pc) && !Noted(c.uid)) strong = c;
                if (gap >= bestGap) continue;
                best = c;
                bestGap = gap;
            }
            return best;
        }

        // A boss, a unique or legendary creature, or one far above the character's level.
        static bool Strong(Chara c, Chara pc) {
            return c.c_bossType != BossType.none || c.IsPowerful || c.LV >= pc.LV * 3 / 2 + 5;
        }

        void Fight(Chara hostile) {
            var pc = EClass.pc;
            if (Current != null && step != Step.Fight) Finished();
            if (Auto.Active != this) return;
            foe = hostile;
            foeHp = hostile.hp;
            fightHp = pc.hp;
            fightVital = Safety.Vital();
            fightAllies = Safety.Allies();
            Start(Step.Fight, -1, new GoalAutoCombat(hostile));
        }

        // ---- needs ----

        bool RestIfLow() {
            var plugin = Plugin.Instance;
            var pc = EClass.pc;
            int hp = plugin.ExploreRestHpPercent.Value, mana = plugin.ExploreRestManaPercent.Value;
            if (restFails >= 2) return false;
            bool low = (hp > 0 && pc.hp * 100 < pc.MaxHP * hp) || (mana > 0 && pc.mana.max > 0 && pc.mana.value * 100 < pc.mana.max * mana);
            // The game lets a sleepy or worn out character fall asleep while it meditates. Exploring
            // does not put the character to sleep on its own: it goes on, and the health line stops it.
            if (!low || pc.CanSleep()) return false;
            restHp = pc.hp;
            restMana = pc.mana.value;
            Start(Step.Meditate, -1, new AI_Meditate());
            return true;
        }

        bool EatIfHungry() {
            var pc = EClass.pc;
            int phase = pc.hunger.GetPhase();
            if (phase < StatsHunger.Hungry) return false;
            var food = Plugin.Instance.ExploreEat.Value ? Carry.Food() : null;
            if (food == null) {
                if (phase < StatsHunger.Starving) return false;
                Auto.Stop("배가 고프다");
                return true;
            }
            inHand = Carry.InHand();
            Start(Step.Eat, -1, new AI_Eat { target = food });
            return true;
        }

        // ---- stairs ----

        // Takes the stairs down: walks there first, and the game enters them when the walk ends on them.
        bool GoDown() {
            var stairs = WayDown();
            if (stairs == null) return false;
            int index = Index(stairs.pos);
            if (Index(EClass.pc.pos) != index) {
                if (Bump(index)) return false;
                ChangingZone = true;
                Start(Step.Stairs, index, new AI_Goto(stairs.pos, 0));
                return true;
            }
            // Already standing on them, without the game's automatic entry, which the player can switch off.
            ChangingZone = true;
            if (((TraitNewZone)stairs.trait).MoveZone()) return true;
            ChangingZone = false;
            skip.Add(index);
            return false;
        }

        // The stairs down this job may take. None at home, none it gave up on, and none while the
        // boss of the floor lives, because the game asks the player before it lets the party leave.
        Thing WayDown() {
            var zone = EClass._zone;
            if (zone.IsPCFactionOrTent) return null;
            if (zone.IsNefia && zone.Boss != null) return null;
            var stairs = Stairs(true);
            return stairs == null || skip.Contains(Index(stairs.pos)) ? null : stairs;
        }

        internal static Thing Stairs(bool down) {
            var things = EClass._map.things;
            Thing best = null;
            int bestGap = int.MaxValue;
            for (int i = 0; i < things.Count; i++) {
                var t = things[i];
                var stairs = t.trait as TraitStairs;
                if (stairs == null || !t.IsInstalled || !t.pos.cell.isSeen || (down ? !stairs.IsDownstairs : !stairs.IsUpstairs)) continue;
                int gap = EClass.pc.pos.Distance(t.pos);
                if (gap < bestGap) { best = t; bestGap = gap; }
            }
            return best;
        }

        // ---- what is worth going to ----

        // What one scan looks for, read from the settings and the zone once.
        struct Interest {
            internal bool Unseen, Items, Containers, Traps, Shrines, Plants, Veins, OwnLand, Protect;
            internal bool RareItems, ChoiceShrines, HardLocks;   // what exploring stops beside, once
            internal bool OnTiles { get { return Items || Containers || Traps || Shrines || RareItems || ChoiceShrines || HardLocks; } }
        }

        // work: gathering and mining count. A tired character leaves them.
        static Interest Wishes(bool work) {
            var plugin = Plugin.Instance;
            var zone = EClass._zone;
            // The tent is home as well: its chests, traps and plants are the player's own.
            bool home = zone.IsPCFactionOrTent && !ForceAway;
            return new Interest {
                Unseen = zone.UseFog || ForceFog,
                Items = plugin.ExplorePickUp.Value && (!home || plugin.ExploreAtHome.Value),
                Containers = plugin.ExploreChests.Value && !home,
                Traps = plugin.ExploreTraps.Value && !home,
                Shrines = plugin.ExploreShrines.Value && !home,
                Plants = plugin.ExploreGather.Value && work,
                Veins = plugin.ExploreMine.Value && work,
                OwnLand = home,
                Protect = plugin.ProtectOwned.Value,
                RareItems = plugin.StopAtRareItem.Value && !home,
                ChoiceShrines = plugin.StopAtChoiceShrine.Value && !home,
                HardLocks = plugin.StopAtHardLock.Value && !home
            };
        }

        // A flood over open ground from the character. The nearest thing of interest wins, and at
        // the same distance the more urgent kind. Only the game's pathfinder decides the real path.
        bool Scan(out Find found, bool work) {
            found = default(Find);
            var map = EClass._map;
            var pc = EClass.pc;
            int size = map.Size;
            if (walked == null || walked.Length != size * size) { walked = new int[size * size]; looked = new int[size * size]; stamp = 0; }
            stamp++;
            queue.Clear();
            var want = Wishes(work);
            // Where the character can put things away, a heavy find is carried there. Elsewhere it stays on the floor.
            light = Plugin.Instance.SkipOverload.Value && !(want.OwnLand && Plugin.Instance.DumpWhenOverweight.Value);
            ReadExcluded();
            scanLockSkill = -1;
            bool any = false;
            int bestDepth = 0;
            walked[pc.pos.x + pc.pos.z * size] = stamp;
            queue.Enqueue(pc.pos.x); queue.Enqueue(pc.pos.z); queue.Enqueue(0);
            while (queue.Count > 0) {
                int x = queue.Dequeue(), z = queue.Dequeue(), depth = queue.Dequeue();
                if (any && depth > bestDepth) break;
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                    int tx = x + dx, tz = z + dz;
                    if (tx < 0 || tz < 0 || tx >= size || tz >= size || !map.bounds.Contains(tx, tz)) continue;
                    int index = tx + tz * size;
                    var cell = map.cells[tx, tz];
                    if (looked[index] != stamp) {
                        looked[index] = stamp;
                        if (!skip.Contains(index)) {
                            Find here;
                            if (Look(map, cell, tx, tz, ref want, out here) && (!any || here.Step < found.Step)) {
                                found = here; any = true; bestDepth = depth;
                            }
                        }
                    }
                    if (!any && (dx != 0 || dz != 0) && walked[index] != stamp && !cell.blocked) {
                        walked[index] = stamp;
                        queue.Enqueue(tx); queue.Enqueue(tz); queue.Enqueue(depth + 1);
                    }
                }
            }
            return any;
        }

        // What one tile offers: a place not seen yet, the most urgent thing lying on it, or work to gather.
        bool Look(Map map, Cell cell, int x, int z, ref Interest want, out Find found) {
            found = new Find { X = x, Z = z };
            if (!cell.isSeen) {
                if (!want.Unseen || cell.blocked) return false;
                found.Step = Step.Walk;
                return true;
            }
            if (want.OnTiles && OnTile(cell, ref want, ref found)) return true;
            TaskPoint work = null;
            if (want.Plants && cell.HasObj && !cell.HasBlock) work = WildPlant(map, cell, x, z, ref want);
            if (work == null && want.Veins && cell.HasBlock) work = Vein(cell, x, z, want.Protect);
            if (work == null) return false;
            found.Step = Step.Gather;
            found.Task = work;
            return true;
        }

        // The most urgent thing on a seen tile, in the order of Step.
        bool OnTile(Cell cell, ref Interest want, ref Find found) {
            var things = cell.Things;
            if (things == null) return false;
            Thing chosen = null;
            Step urgency = Step.None;
            string reason = null;
            for (int i = 0; i < things.Count; i++) {
                var t = things[i];
                if (t == null || t.isDestroyed || t.isHidden) continue;
                string why;
                Step kind = Kind(t, ref want, out why);
                if (kind == Step.None || (chosen != null && kind >= urgency)) continue;
                chosen = t;
                urgency = kind;
                reason = why;
            }
            if (chosen == null) return false;
            found.Step = urgency;
            found.Thing = chosen;
            found.Why = reason;
            return true;
        }

        // The step a thing calls for, or none. A trap or a shrine that cannot be handled is nothing
        // else either. why: for a thing exploring only stops beside, the reason it gives.
        Step Kind(Thing t, ref Interest want, out string why) {
            why = null;
            var snare = t.trait as TraitTrap;
            if (want.Traps && snare != null && t.IsInstalled) return snare.CanDisarmTrap ? Step.Trap : Step.None;
            if ((want.Containers || want.HardLocks) && t.trait is TraitContainer && Openable(t)) {
                if (t.c_lockLv > 0 && CachedLockSkill() <= t.c_lockLv) {
                    if (want.HardLocks && !Noted(t.uid)) { why = "열 수 없는 자물쇠를 발견했다"; return Step.Notice; }
                } else if (want.Containers && WorthOpening(t)) return Step.Chest;
            }
            var shrine = t.trait as TraitShrine;
            if ((want.Shrines || want.ChoiceShrines) && shrine != null && t.IsInstalled) {
                if (!shrine.CanUse(EClass.pc)) return Step.None;
                if (Safe(shrine)) return want.Shrines ? Step.Shrine : Step.None;
                if (want.ChoiceShrines && !Noted(t.uid)) { why = "선택이 필요한 제단을 발견했다"; return Step.Notice; }
                return Step.None;
            }
            if (t.placeState != PlaceState.roaming) return Step.None;
            if (want.Items && Wanted(t)) return Step.Item;
            // A find the player would not want to walk past, which exploring leaves on the floor:
            // pickup is off, the game's filter keeps it out, or it is too heavy.
            if (want.RareItems && t.rarity >= Rarity.Legendary && t.IsIdentified && !t.isNPCProperty && !t.ignoreAutoPick && !Excluded(t) && !Noted(t.uid)) {
                why = "희귀한 아이템을 발견했다";
                return Step.Notice;
            }
            return Step.None;
        }

        // A shrine that asks for a choice, or that calls a fight, is left to the player.
        static bool Safe(TraitShrine shrine) {
            string id = shrine.Shrine.id;
            return id != "material" && id != "armor" && id != "strife";
        }

        // A plant to gather. On the player's land only wild ones count: nothing sown, nothing on a field.
        TaskPoint WildPlant(Map map, Cell cell, int x, int z, ref Interest want) {
            if (want.OwnLand && want.Protect && Tended(map, cell)) return null;
            if (excluded.Count > 0 && cell.sourceObj != null && excluded.Contains(cell.sourceObj.alias)) return null;
            var harvest = TaskHarvest.TryGetAct(EClass.pc, new Point(x, z));
            if (harvest == null || harvest.mode != BaseTaskHarvest.HarvestType.Obj) return null;
            harvest.SetTarget(EClass.pc);
            return Doable(harvest) ? harvest : null;
        }

        static bool Tended(Map map, Cell cell) {
            return map.TryGetPlant(cell) != null || cell.IsFarmField || cell.isModified;
        }

        // A vein of ore, gems or crystal in a wall the player did not build.
        static TaskPoint Vein(Cell cell, int x, int z, bool protect) {
            if (System.Array.IndexOf(VeinCategories, cell.matBlock.category) < 0 || (protect && cell.isModified)) return null;
            var point = new Point(x, z);
            if (!TaskMine.CanMine(point, EClass.pc.Tool)) return null;
            var dig = new TaskMine { pos = point };
            dig.SetTarget(EClass.pc);
            return Doable(dig) ? dig : null;
        }

        static bool Doable(BaseTaskHarvest work) {
            return !work.IsTooHard && !EClass._zone.IsCrime(EClass.pc, work);
        }

        // A container this job may open: lying or standing on the floor, nobody's property, not the
        // shell of a creature, and either locked within the character's skill or holding something wanted.
        bool WorthOpening(Thing box) {
            if (box.c_lockLv > 0) return CachedLockSkill() > box.c_lockLv;
            foreach (var item in box.things) if (Wanted(item)) return true;
            return false;
        }

        // A container exploring may touch at all. One the player put down is the player's own:
        // the game marks what the player drops, and what goes into a container loses that mark,
        // so the mark of the container itself decides.
        static bool Openable(Thing box) {
            if (box.placeState != PlaceState.roaming && !box.IsInstalled) return false;
            if (box.isNPCProperty || box.isLostProperty || box.ignoreAutoPick || !box.c_idRefCard.IsEmpty()) return false;
            return !(box.trait is TraitChestMerchant) && box.trait.CanOpenContainer;
        }

        int CachedLockSkill() {
            return scanLockSkill >= 0 ? scanLockSkill : (scanLockSkill = LockSkill(EClass.pc));
        }

        // The game's own rule for an attempt on a lock: the lockpicking skill, better with a lockpick.
        static int LockSkill(Chara c) {
            int skill = c.Evalue(280);
            return c.things.Find<TraitLockpick>() != null ? skill + 10 : skill / 2 + 2;
        }

        // An item the character would pick up: free to take, not on the mod's ignore list, let
        // through by the game's own pickup filter, and with room for it in the bag.
        bool Wanted(Thing t) {
            if (t == null || t.isDestroyed || t.isHidden || t.isMasked) return false;
            if (t.isNPCProperty || t.ignoreAutoPick || Excluded(t)) return false;
            if (light && Carry.WouldOverload(t)) return false;
            return PickupFilterAllows(t) && EClass.pc.things.GetDest(t).IsValid;
        }

        bool Excluded(Thing t) {
            if (excluded.Count == 0) return false;
            var category = t.category;
            return excluded.Contains(t.id) || excluded.Contains(category.id) || excluded.Contains(category.GetRoot().id);
        }

        // The filter of the game's automatic pickup, as Chara applies it to the items on the tile
        // the character steps on. Compare with the game after an update.
        static bool PickupFilterAllows(Thing t) {
            if (!EClass.core.config.game.advancedMenu) return true;
            var rule = EClass.player.dataPick;
            if (rule.noRotten && t.IsDecayed) return false;
            if (rule.onlyRottable && t.trait.Decay == 0) return false;
            if (rule.userFilter) {
                switch (rule.IsFilterPass(t.GetName(NameStyle.Full, 1))) {
                    case Window.SaveData.FilterResult.PassWithoutFurtherTest: return true;
                    case Window.SaveData.FilterResult.Block: return false;
                }
            }
            if (!rule.advDistribution) {
                var group = t.category.GetRoot().id.ToEnum<ContainerFlag>();
                if (group == ContainerFlag.none) group = ContainerFlag.other;
                return (rule.flag & group) != group;
            }
            foreach (int uid in rule.cats) if (uid == t.category.uid) return true;
            return false;
        }

        bool Take(Thing t) {
            var pc = EClass.pc;
            if (t == null || t.isDestroyed) return false;
            var root = t.GetRootCard();
            if (root.ExistsOnMap && root.pos.Distance(pc.pos) > 1) return false;
            int num = t.Num;
            var got = pc.Pick(t);
            // A full bag leaves the item where it was.
            if (got != null && got.parent == EClass._zone) return false;
            Picked += num;
            Done++;
            return true;
        }

        void ReadExcluded() {
            string text = Plugin.Instance.ExploreIgnore.Value ?? "";
            if (excluded != null && text == excludedText) return;
            excludedText = text;
            excluded = new HashSet<string>(text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0));
        }
    }

    // Starting and stopping the explore job, and the walk to the stairs on request.
    internal static class Explore {
        internal static void Toggle() {
            if (Auto.Active is ExploreJob) { Auto.Stop("직접 멈췄다"); return; }
            Auto.Start(new ExploreJob());
        }

        // Explore only, gather, mine veins, or both. The same order as the key the player may know from other mods.
        internal static void CycleMode() {
            var plugin = Plugin.Instance;
            bool gather = plugin.ExploreGather.Value, mine = plugin.ExploreMine.Value;
            if (!gather && !mine) gather = true;
            else if (gather && !mine) { gather = false; mine = true; }
            else if (!gather) gather = true;
            else gather = mine = false;
            plugin.ExploreGather.Value = gather;
            plugin.ExploreMine.Value = mine;
            Indicator.Flash(AutoText.T(gather && mine ? "탐험하며 채집하고 광맥을 캔다" : gather ? "탐험하며 채집한다" : mine ? "탐험하며 광맥을 캔다" : "탐험만 한다"));
        }

        internal static void TogglePickUp() {
            var entry = Plugin.Instance.ExplorePickUp;
            entry.Value = !entry.Value;
            Indicator.Flash(AutoText.T(entry.Value ? "아이템 줍기: 켬" : "아이템 줍기: 끔"), entry.Value ? Speech.Tone.Good : Speech.Tone.Warn);
        }

        // The player asked to walk to the stairs. The game enters them on arrival, as after a click on the stairs.
        internal static void WalkToStairs(bool down) {
            var stairs = ExploreJob.Stairs(down);
            if (stairs == null) { Indicator.Flash(AutoText.T(down ? "내려가는 계단을 아직 보지 못했다" : "올라가는 계단을 아직 보지 못했다"), Speech.Tone.Warn); return; }
            if (Auto.Active != null) Auto.End(Auto.Active, "직접 멈췄다");
            Indicator.Flash(AutoText.T(down ? "내려가는 계단으로 간다" : "올라가는 계단으로 간다"), Speech.Tone.Head);
            EClass.pc.SetAIImmediate(new AI_Goto(stairs.pos, 0));
        }
    }
}
