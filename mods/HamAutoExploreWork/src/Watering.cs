using System.Collections.Generic;

namespace HamAutoExploreWork {
    // Watering the player started. The game already moves from one dry crop to the next, so this
    // job stays quiet while TaskWater runs. When the watering can runs dry with reachable dry crops
    // left, it walks to the nearest reachable water source, refills through ActDrawWater, and
    // restarts TaskWater near the tile it left off on.
    internal sealed class WaterJob : LaborJob {
        enum Phase { Water, Refill }

        readonly Thing can;
        readonly TraitToolWaterCan trait;
        readonly string act;
        readonly bool guardStamina;             // the stamina line applies: GuardGameActs is on and watering started above the line
        readonly Point lastPos;
        readonly HashSet<int> skipSources = new HashSet<int>();
        Phase phase;
        Point source;
        bool refilled, resumed;
        int refills, lastCharges, lastDry;

        internal WaterJob(TaskWater watering, Thing waterCan, TraitToolWaterCan waterTrait) {
            can = waterCan;
            trait = waterTrait;
            act = watering.GetText();
            lastPos = watering.dest.Copy();
            Current = watering;
            guardStamina = Plugin.Instance.GuardGameActs.Value && !Safety.LowStamina();
        }

        // Watering itself stays the player's act. The job speaks and owns input while stepping in.
        internal override bool Quiet { get { return phase == Phase.Water && !InFight && !Unloading; } }
        internal string Step { get { return phase.ToString(); } }       // for the QA entry
        internal int Refills { get { return refills; } }                // for the QA entry

        internal override string Status() {
            string line = Aside() ?? act + " · " + AutoText.T(phase == Phase.Refill ? "물 채우는 중" : "이동");
            return line + "\n" + AutoText.T("지도 클릭, 이동, Esc로 멈춘다");
        }

        internal override string Moment() { return base.Moment() ?? (phase == Phase.Refill ? "refill" : null); }
        internal override int MomentPart { get { return InFight || Unloading ? 0 : 1; } }

        internal override string Summary(string reason) { return AutoText.T("{0} 끝 · {1}", act, reason); }

        protected override void Resume() {
            phase = Phase.Water;
            source = null;
            refilled = false;
            resumed = false;
        }

        internal override void Tick() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (ai is GoalEndTurn && ai.IsRunning) return;
            if (Interrupted()) return;
            bool running = Current != null && ReferenceEquals(ai, Current) && ai.IsRunning;
            if (phase == Phase.Refill) {
                if (running) { if (guardStamina && Tired()) return; return; }
                Current = null;
                if (!HasCan()) { Auto.Stop("도구가 바뀌었다"); return; }
                if (!refilled) {
                    if (!pc.HasNoGoal && ai.IsRunning) { Auto.Stop("다른 행동을 시작했다"); return; }
                    if (!TryFill()) {
                        if (source != null) skipSources.Add(source.x + source.z * EClass._map.Size);
                        source = null;
                        StartRefill();
                        return;
                    }
                    skipSources.Clear();
                    source = null;
                    refilled = true;
                    refills++;
                    Plugin.Note("Refilled water can (" + refills + "), charges=" + can.c_charges + "/" + trait.MaxCharge);
                    EClass.player.EndTurn(false);
                    return;
                }
                refilled = false;
                phase = Phase.Water;
                ContinueWater();
                return;
            }
            if (running) {
                var active = Current as TaskWater;
                if (active != null && active.dest != null) lastPos.Set(active.dest);
                if (guardStamina && Tired()) return;
                return;
            }
            if (Current != null) {
                Current = null;
                if (!pc.HasNoGoal && ai.IsRunning) { Auto.Drop(); return; }
                if (!HasCan()) { FinishOrDrop("도구가 바뀌었다"); return; }
                int dry;
                var next = NextDry(out dry);
                if (can.c_charges > 0) {
                    // Still holding water: either every reachable crop is watered, or the player cancelled the task.
                    if (next == null && refills > 0) Auto.Stop("남은 대상이 없다");
                    else Auto.Drop();
                    return;
                }
                if (!Plugin.Instance.WaterRefill.Value || Safety.StopRequested()) { Auto.Drop(); return; }
                if (next == null) { FinishDone(); return; }
                if (guardStamina && Tired()) return;
                StartRefill();
                return;
            }
            ContinueWater();
        }

        bool HasCan() {
            var held = EClass.pc.held;
            return can != null && !can.isDestroyed && ReferenceEquals(held, can) && ReferenceEquals(can.trait, trait);
        }

        void FinishDone() {
            if (refills > 0) Auto.Stop("남은 대상이 없다");
            else Auto.Drop();
        }

        void FinishOrDrop(string reason) {
            if (refills > 0 || phase == Phase.Refill) Auto.Stop(reason);
            else Auto.Drop();
        }

        void StartRefill() {
            var pc = EClass.pc;
            int size = EClass._map.Size;
            while (true) {
                var found = FindSource();
                if (found == null) { Auto.Stop("물을 채울 곳이 없다"); return; }
                source = found;
                phase = Phase.Refill;
                refilled = false;
                if (pc.pos.Distance(found) <= 1) return;
                var walk = new AI_Goto(found.Copy(), 1, true);
                Current = walk;
                pc.SetAIImmediate(walk);
                if (walk.IsRunning) return;
                Current = null;
                skipSources.Add(found.x + found.z * size);
                source = null;
            }
        }

        bool TryFill() {
            var pc = EClass.pc;
            if (source == null || pc.pos.Distance(source) > 1 || !ActDrawWater.HasWaterSource(source)) return false;
            int before = can.c_charges;
            var draw = new ActDrawWater { waterCan = trait };
            return draw.Perform(pc, null, source.Copy()) && can.c_charges > before;
        }

        void ContinueWater() {
            var pc = EClass.pc;
            if (!HasCan()) { FinishOrDrop("도구가 바뀌었다"); return; }
            if (guardStamina && Tired()) return;
            if (can.c_charges <= 0) {
                int left;
                if (!Plugin.Instance.WaterRefill.Value) { Auto.Drop(); return; }
                if (NextDry(out left) == null) { FinishDone(); return; }
                StartRefill();
                return;
            }
            int dry;
            var next = NextDry(out dry);
            if (next == null) { FinishDone(); return; }
            if (resumed && can.c_charges == lastCharges && dry == lastDry) {
                FinishOrDrop("갈 수 없는 대상만 남았다");
                return;
            }
            lastCharges = can.c_charges;
            lastDry = dry;
            resumed = true;
            lastPos.Set(next);
            var task = new TaskWater { dest = next.Copy() };
            Current = task;
            pc.SetAIImmediate(task);
            if (!task.IsRunning) {
                Current = null;
                FinishOrDrop("갈 수 없는 대상만 남았다");
            }
        }

        // Ignore burning tiles so farm irrigation never keeps refilling over a distant fire.
        static bool NeedsWater(Point p) {
            return !p.cell.HasFire && TaskWater.ShouldWater(p);
        }

        Point NextDry(out int count) {
            var candidates = new List<Point>();
            EClass._map.bounds.ForeachPoint(p => {
                if (NeedsWater(p)) candidates.Add(p.Copy());
            });
            count = candidates.Count;
            if (count == 0) return null;
            candidates.Sort((a, b) => lastPos.Distance(a).CompareTo(lastPos.Distance(b)));
            for (int i = 0; i < candidates.Count; i++) {
                // Match TaskWater.Run, which walks to each crop with ignoreConnection set to false.
                if (Safety.Reachable(candidates[i], 1, false)) return candidates[i];
            }
            return null;
        }

        Point FindSource() {
            var map = EClass._map;
            var pc = EClass.pc;
            int size = map.Size;
            var candidates = new List<Point>();
            map.bounds.ForeachPoint(p => {
                if (!skipSources.Contains(p.x + p.z * size) && ActDrawWater.HasWaterSource(p)) candidates.Add(p.Copy());
            });
            if (candidates.Count == 0) return null;
            candidates.Sort((a, b) => pc.pos.Distance(a).CompareTo(pc.pos.Distance(b)));
            for (int i = 0; i < candidates.Count; i++) {
                if (Safety.Reachable(candidates[i], 1, true)) return candidates[i];
                skipSources.Add(candidates[i].x + candidates[i].z * size);
            }
            return null;
        }
    }
}
