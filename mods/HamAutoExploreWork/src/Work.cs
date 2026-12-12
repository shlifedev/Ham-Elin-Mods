using System.Collections.Generic;
using UnityEngine;

namespace HamAutoExploreWork {
    // What the jobs that do the player's work share (WorkJob, AnimalJob, FishJob): damage and
    // hostiles, the fight and the way back to work, a bag that got too heavy, and stamina.
    internal abstract class LaborJob : Job {
        internal static int Fights;             // fights started by these jobs since the game started, for the QA entry
        internal int Hp;
        readonly HashSet<int> outOfReach = new HashSet<int>();   // hostiles a fight could not hurt
        protected Chara Foe;
        protected bool InFight, Unloading;
        int foeHp, fightVital, fightAllies;
        bool dumped;                            // the dump was tried since the bag got too heavy

        protected LaborJob() { Hp = Safety.Vital(); }

        // A fight and putting things away are the moments of these jobs worth a speech bubble.
        internal override string Moment() { return InFight && Foe != null ? "fight " + Foe.uid : Unloading ? "unload" : null; }
        internal override bool Danger { get { return InFight; } }

        // The headline while the job fights or puts things away, or null during its own work.
        protected string Aside() {
            if (InFight && Foe != null) return AutoText.T("전투 중 · {0}", Foe.Name);
            return Unloading ? AutoText.T("짐 정리 중") : null;
        }

        // The start of every tick. True when the frame is taken: a fight or the dump is running,
        // the job turned to a fight, or it stopped.
        protected bool Interrupted() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (InFight) {
                if (ReferenceEquals(ai, Current) && ai.IsRunning) {
                    if (Safety.TooHurt()) Auto.Stop("체력이 낮다");
                    return true;
                }
                bool alive = Foe != null && !Foe.isDead && Foe.ExistsOnMap;
                string ended = alive ? Safety.FightAborted(fightVital, fightAllies) : null;
                // A hostile the fight could not hurt, for example behind bars, is not fought again.
                if (alive && Foe.hp >= foeHp) outOfReach.Add(Foe.uid);
                InFight = false;
                Foe = null;
                Current = null;
                Hp = Safety.Vital();
                if (ended != null) { Auto.Stop(ended); return true; }
                Resume();
            } else if (Unloading) {
                if (ReferenceEquals(ai, Current) && ai.IsRunning) return true;
                Unloading = false;
                Current = null;
                if (Carry.Heavy() && Plugin.Instance.StopWhenOverweight.Value) { Auto.Stop("짐이 너무 무겁다"); return true; }
                Resume();
            }
            return Threat();
        }

        // A fight or the dump is over and the job's own work goes on.
        protected virtual void Resume() { }

        // Damage, or a hostile that is after the party. True when the job stopped or turned to fight.
        // A hostile that has not noticed the party is no reason to interrupt work.
        bool Threat() {
            var plugin = Plugin.Instance;
            var pc = EClass.pc;
            // With Mana Body a hit can land on mana alone.
            int vital = Safety.Vital();
            bool hurt = vital < Hp;
            Hp = vital;
            // Poison, bleeding and burning hurt without an enemy, and say nothing about who is near.
            if (hurt && plugin.IgnoreDamageOverTime.Value && Safety.Suffering()) hurt = false;
            // After a hit any hostile in sight counts: the one that hit may not have the party as its target yet.
            var hostile = Safety.Hostile(!hurt);
            if (hostile != null && plugin.FightBack.Value && !outOfReach.Contains(hostile.uid)) {
                if (Safety.TooHurt()) { Auto.Stop("체력이 낮다"); return true; }
                // What the job was doing stays to be done, and the job returns to it after the fight.
                Foe = hostile;
                foeHp = hostile.hp;
                fightVital = Safety.Vital();
                fightAllies = Safety.Allies();
                InFight = true;
                Unloading = false;
                Fights++;
                Plugin.Note("Fight: " + hostile.Name);
                Current = new GoalAutoCombat(hostile);
                pc.SetAIImmediate(Current);
                return true;
            }
            if (!plugin.StopOnDanger.Value) return false;
            if (hurt) { Auto.Stop("피해를 입었다"); return true; }
            if (hostile != null) { Auto.Stop("적이 나타났다", hostile.Name); return true; }
            return false;
        }

        // Before the next piece of work: stamina below the player's line. True when the job stopped.
        protected bool Tired() {
            if (!Safety.LowStamina()) return false;
            Auto.Stop("스태미나가 부족하다");
            return true;
        }

        // Before the next piece of work: a bag that got too heavy. At home the character first
        // puts things away, once. True when the frame is taken.
        protected bool TooHeavy(Thing keep) {
            if (!Carry.Heavy()) { dumped = false; return false; }
            if (!dumped) {
                dumped = true;
                if (Unload(keep)) return true;
            }
            if (!Plugin.Instance.StopWhenOverweight.Value) return false;
            Auto.Stop("짐이 너무 무겁다");
            return true;
        }

        // Puts things away with the game's dump command, which follows the rules of each
        // container. True when the dump started.
        protected bool Unload(Thing keep) {
            if (!Carry.CanDump(keep)) return false;
            Unloading = true;
            Plugin.Note("Dump");
            Current = new TaskDump();
            EClass.pc.SetAIImmediate(Current);
            return true;
        }
    }

    // A job that works through targets one after another: the repeat of an act the player started,
    // or every target of an area the player marked. The work itself is the game's own task
    // (TaskMine, TaskHarvest, TaskPlow ...), so walking, skill checks, experience and loot stay
    // exactly as in a manual click.
    internal sealed class WorkJob : LaborJob {
        const int SearchFrames = 40, ProbesPerFrame = 4;
        internal TargetKey Key;                 // repeat: the kind of target the first act defined. Null for an area.
        internal Picker Pick;                   // the task for a tile, or null when the tile is no target
        internal System.Action<TaskPoint> Before;   // called with the chosen task just before it starts
        internal string Act, Name;              // localized names for the status line
        internal int X0, Z0, X1, Z1;            // the tiles this job may work on
        internal Point Target;
        internal Thing Tool;
        internal bool Placing;                  // an area job that places the item in hand
        internal int Misses, SearchFrame, SeedLast, SeedsGained;
        internal readonly HashSet<int> Skip = new HashSet<int>();
        int blocked;                            // targets set aside because no path leads to them
        bool retried, knocked;

        internal bool IsArea { get { return Key == null; } }

        internal override string Status() {
            string line = Aside()
                ?? (IsArea ? AutoText.T("{0} 영역 작업 · {1}회", Act, Done) : AutoText.T("{0} 반복 · {1} · {2}회", Act, Name, Done));
            return line + "\n" + AutoText.T("지도 클릭, 이동, Esc로 멈춘다");
        }

        internal override string Summary(string reason) {
            return IsArea ? AutoText.T("{0} 영역 작업 끝 · {1}회 · {2}", Act, Done, reason) : AutoText.T("{0} 반복 끝 · {1}회 · {2}", Act, Done, reason);
        }

        protected override void Resume() {
            SearchFrame = 0;
            if (Key != null && Key.ReapSeed) SeedLast = Targets.CountSeeds(Key);
        }

        internal override void Tick() {
            var pc = EClass.pc;
            var ai = pc.ai;
            // Stunned or paralyzed, the game ends the character's turns by itself. That is no act
            // of the player, and the act it cut short did not fail at its target.
            if (ai is GoalEndTurn && ai.IsRunning) { knocked = Current != null; return; }
            if (Interrupted()) return;
            if (Current != null && ReferenceEquals(ai, Current)) {
                if (ai.IsRunning) return;
            } else if (Current != null && !pc.HasNoGoal && ai.IsRunning) {
                // The player, or the game, started another act while the job was running.
                var key = Key != null ? Targets.Describe(ai) : null;
                if (key == null || !Targets.Same(key, Key) || !Targets.InPlot(Key, ((TaskPoint)ai).pos)) { Auto.Stop("다른 행동을 시작했다"); return; }
                Current = ai;
                Target = ((TaskPoint)ai).pos.Copy();
                SearchFrame = 0;
                return;
            }
            if (Current != null) {
                Finish();
                Current = null;
                if (Auto.Active != this) return;
            }
            Next();
        }

        // The current act has ended. A failed act is not repeated at once: its target is set aside,
        // and the job comes back to it once when nothing else is left.
        void Finish() {
            if (Current.status == AIAct.Status.Success) {
                Done++;
                Misses = 0;
                knocked = false;
                if (Key != null && Key.ReapSeed) {
                    int now = Targets.CountSeeds(Key);
                    if (now > SeedLast) SeedsGained += now - SeedLast;
                    SeedLast = now;
                }
                return;
            }
            if (knocked) { knocked = false; return; }
            Misses++;
            var hard = Current as BaseTaskHarvest;
            Plugin.Note("Failed at " + Target + ": " + Current.GetType().Name + " " + Current.status + " from " + EClass.pc.pos
                + (hard != null ? " needs " + hard.reqLv + " tool " + hard.toolLv : ""));
            Skip.Add(Target.x + Target.z * EClass._map.Size);
            if (Misses >= 3) Auto.Stop("계속 실패했다");
        }

        void Next() {
            var pc = EClass.pc;
            var plugin = Plugin.Instance;
            int seedLimit = Key != null && Key.ReapSeed ? plugin.SeedReapLimit.Value : 0;
            if (seedLimit > 0 && SeedsGained >= seedLimit) {
                Auto.Stop("목표 씨앗을 다 모았다", AutoText.T("{0}개", SeedsGained));
                return;
            }
            if (!ReferenceEquals(pc.Tool, Tool)) {
                // The last seed or tile of a stack is placed on the map itself, so it is neither destroyed nor in the bag.
                bool used = Tool != null && (Tool.isDestroyed || Tool.Num <= 0 || Tool.GetRootCard() != pc);
                if (!used || !Refill()) { Auto.Stop(used ? "손에 든 것을 다 썼다" : "도구가 바뀌었다"); return; }
            }
            if (Tired() || TooHeavy(Tool)) return;
            TaskPoint task = null;
            for (int probes = 0; probes < ProbesPerFrame; probes++) {
                task = Targets.FindNext(this);
                if (task == null || Safety.Reachable(task)) break;
                // No way leads there now. That is no failure of the work: the target is set aside
                // without counting, and looked at again with the failed ones.
                Skip.Add(task.pos.x + task.pos.z * EClass._map.Size);
                blocked++;
                task = null;
                if (probes == ProbesPerFrame - 1) return;
            }
            if (task == null) {
                // The game marks a tile as seen when it draws it. A wall uncovered by the last act
                // becomes a target a few frames later, so look again before giving up.
                if (SearchFrame == 0) SearchFrame = Time.frameCount;
                if (Time.frameCount - SearchFrame < SearchFrames) return;
                // A target can fail for a passing reason, such as a creature standing in the way.
                // Before the job ends, every target that failed gets one more try.
                if (Skip.Count > 0 && !retried) {
                    retried = true;
                    Plugin.Note("Retrying " + Skip.Count + " failed targets");
                    Skip.Clear();
                    blocked = 0;
                    Misses = 0;
                    SearchFrame = 0;
                    return;
                }
                if (blocked > 0) { Auto.Stop("갈 수 없는 대상만 남았다"); return; }
                if (IsArea) { Auto.Stop("남은 대상이 없다"); return; }
                // A repeat names its reach, so the player can tell a far target from one the job does not take.
                string left = Targets.Explain(this);
                if (left != null) Plugin.Note(left);
                Auto.Stop("남은 대상이 없다", AutoText.T("범위 {0}칸", plugin.Range.Value));
                return;
            }
            SearchFrame = 0;
            knocked = false;
            Current = task;
            Target = task.pos.Copy();
            if (Act == null) Act = task.Name;
            if (Key != null) Name = Targets.NameAt(Key, task.pos);
            // The game retargets a task to the pointer while the right button repeats an act. This one keeps its own target.
            AM_Adv.actCount = 0;
            if (Key != null && Key.ReapSeed) SeedLast = Targets.CountSeeds(Key);
            if (Before != null) Before(task);
            pc.SetAIImmediate(task);
        }

        // The stack in hand ran out. An area job that places things takes the next stack like it
        // from the bag, when the player allows that.
        bool Refill() {
            if (!Placing || !Plugin.Instance.NextStack.Value) return false;
            var next = Carry.NextStack(Tool);
            if (next == null) return false;
            EClass.player.SetCurrentHotItem(next.trait.GetHotItem());
            var pc = EClass.pc;
            if (!ReferenceEquals(pc.held, next) || HotItemHeld.recipe == null) return false;
            Tool = pc.Tool;
            Plugin.Note("Next stack: " + next.id + " x" + next.Num);
            return true;
        }
    }
}
