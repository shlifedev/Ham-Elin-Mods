using System.Collections.Generic;

namespace HamAutoExploreWork {
    // A round of the animals. After the player sheared or brushed one with the repeat armed, the
    // job goes on with every creature in range that the same act applies to. Each step is the
    // game's own act (AI_Shear, AI_TendAnimal), so the time, the skill and the result are the game's.
    internal sealed class AnimalJob : LaborJob {
        readonly bool shear;                    // shearing, or brushing
        readonly bool own;                      // shearing: the first one belonged to the player
        readonly Point origin;
        readonly Thing tool;
        readonly string act;
        readonly HashSet<int> skip = new HashSet<int>();
        Chara target;
        string name;
        int misses;
        bool knocked;

        AnimalJob(AIAct first, Chara animal, bool shearing) {
            shear = shearing;
            own = animal.IsPCFaction;
            origin = animal.pos.Copy();
            tool = EClass.pc.Tool;
            // The name the game shows for the act. Shearing adds the length of the fur to its own text.
            act = shearing ? Lang.Get("AI_Shear") : first.GetText();
            target = animal;
            name = animal.Name;
            Current = first;
        }

        // The job for an act the player just started, or null when the mod does not continue it.
        // Brushing goes on only among the player's own animals: brushing a wild creature tames it,
        // and that stays the player's decision each time.
        internal static AnimalJob From(AIAct act) {
            var plugin = Plugin.Instance;
            var shearing = act as AI_Shear;
            if (shearing != null) {
                var animal = shearing.target != null ? shearing.target.Chara : null;
                return plugin.AnimalShear.Value && animal != null ? new AnimalJob(act, animal, true) : null;
            }
            var tending = act as AI_TendAnimal;
            if (tending == null || !plugin.AnimalBrush.Value || tending.target == null || !tending.target.IsPCFaction) return null;
            return new AnimalJob(act, tending.target, false);
        }

        internal override string Status() {
            string line = Aside() ?? AutoText.T("{0} 반복 · {1} · {2}회", act, name, Done);
            return line + "\n" + AutoText.T("지도 클릭, 이동, Esc로 멈춘다");
        }

        internal override string Summary(string reason) { return AutoText.T("{0} 반복 끝 · {1}회 · {2}", act, Done, reason); }

        internal override void Tick() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (ai is GoalEndTurn && ai.IsRunning) { knocked = Current != null; return; }
            if (Interrupted()) return;
            if (Current != null && ReferenceEquals(ai, Current)) {
                if (ai.IsRunning) return;
            } else if (Current != null && !pc.HasNoGoal && ai.IsRunning) {
                Auto.Stop("다른 행동을 시작했다");
                return;
            }
            if (Current != null) {
                Finish();
                Current = null;
                if (Auto.Active != this) return;
            }
            Next();
        }

        void Finish() {
            if (Current.status == AIAct.Status.Success) { Done++; misses = 0; knocked = false; return; }
            if (knocked) { knocked = false; return; }
            misses++;
            if (target != null) skip.Add(target.uid);
            if (misses >= 3) Auto.Stop("계속 실패했다");
        }

        void Next() {
            var pc = EClass.pc;
            if (!ReferenceEquals(pc.Tool, tool)) { Auto.Stop("도구가 바뀌었다"); return; }
            if (Tired() || TooHeavy(tool)) return;
            var next = Nearest();
            if (next == null) { Auto.Stop("남은 대상이 없다", AutoText.T("범위 {0}칸", Plugin.Instance.Range.Value)); return; }
            target = next;
            name = next.Name;
            knocked = false;
            if (shear) Current = new AI_Shear { target = next };
            else Current = new AI_TendAnimal { target = next };
            pc.SetAIImmediate(Current);
        }

        // The nearest creature the act applies to that the character can walk to.
        Chara Nearest() {
            var pc = EClass.pc;
            int range = Plugin.Instance.Range.Value;
            var charas = EClass._map.charas;
            for (;;) {
                Chara best = null;
                int bestGap = int.MaxValue;
                for (int i = 0; i < charas.Count; i++) {
                    var c = charas[i];
                    if (c == null || c.isDead || c.IsPC || !c.ExistsOnMap || skip.Contains(c.uid) || !Applies(c)) continue;
                    if (origin.Distance(c.pos) > range) continue;
                    int gap = pc.pos.Distance(c.pos);
                    if (gap < bestGap) { best = c; bestGap = gap; }
                }
                if (best == null || Safety.Reachable(best.pos, 1, true)) return best;
                skip.Add(best.uid);
            }
        }

        bool Applies(Chara c) {
            if (c.IsHostile()) return false;
            // The same rules as the game's own hints over a creature while the tool is in hand.
            if (shear) return c.CanBeSheared() && c.IsPCFaction == own;
            return c.IsPCFaction && c.interest > 0;
        }
    }
}
