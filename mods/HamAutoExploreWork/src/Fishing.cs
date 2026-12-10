namespace HamAutoExploreWork {
    // Fishing the player started. The game casts again by itself, so this job only watches while
    // the character fishes: the player sees and stops the fishing as without the mod. The job
    // steps in when stamina reaches the player's line, when the character is hungry, when a
    // hostile comes for the party and, at home, when the catch is too heavy to carry. After
    // eating, a fight or putting things away it goes back to the same water.
    internal sealed class FishJob : LaborJob {
        enum Phase { Fish, Eat, Fetch }

        readonly Point water;
        readonly Thing rod;
        readonly string act;
        readonly bool guardStamina;             // the stamina line applies: GuardGameActs is on and the fishing started above the line
        Phase phase;
        Thing left;                             // a catch that was too heavy to pick up and lies on the floor
        bool fetched;

        internal FishJob(AI_Fish fishing) {
            var pc = EClass.pc;
            water = fishing.pos.Copy();
            rod = pc.Tool;
            act = fishing.GetText();
            Current = fishing;
            guardStamina = Plugin.Instance.GuardGameActs.Value && !Safety.LowStamina();
        }

        // Fishing itself is the player's act. The job is seen and stopped only while it does something else.
        internal override bool Quiet { get { return phase == Phase.Fish && !InFight && !Unloading; } }
        internal string Step { get { return phase.ToString(); } }   // for the QA entry

        internal override string Status() {
            string line = Aside() ?? act + " · " + AutoText.T(phase == Phase.Eat ? "식사" : phase == Phase.Fetch ? "줍기" : "이동");
            return line + "\n" + AutoText.T("지도 클릭, 이동, Esc로 멈춘다");
        }

        internal override string Moment() { return base.Moment() ?? (phase == Phase.Eat ? "eat" : null); }
        internal override int MomentPart { get { return InFight || Unloading ? 0 : 1; } }

        internal override string Summary(string reason) { return AutoText.T("{0} 끝 · {1}", act, reason); }

        protected override void Resume() { phase = Phase.Fish; }

        internal override void Tick() {
            var pc = EClass.pc;
            var ai = pc.ai;
            if (ai is GoalEndTurn && ai.IsRunning) return;
            if (Interrupted()) return;
            bool running = Current != null && ReferenceEquals(ai, Current) && ai.IsRunning;
            switch (phase) {
                case Phase.Eat:
                    if (running) return;
                    Carry.Rehold(rod);
                    break;
                case Phase.Fetch:
                    if (running) return;
                    break;
                default:
                    if (running) { Watch(); return; }
                    if (Current != null) {
                        // The player started something else: the fishing is over, and that act is the player's.
                        if (!pc.HasNoGoal && ai.IsRunning) { Auto.Drop(); return; }
                        // The fishing ended. Only a catch too heavy to carry, at home, is a reason to go on.
                        left = TooHeavyCatch();
                        if (left == null || !Unload(rod)) Auto.Drop();
                        return;
                    }
                    break;
            }
            Current = null;
            phase = Phase.Fish;
            if (!Fetch()) Cast();
        }

        // While the character fishes: the stamina line and hunger.
        void Watch() {
            var pc = EClass.pc;
            if (guardStamina && Tired()) return;
            int hunger = pc.hunger.GetPhase();
            if (hunger < StatsHunger.Hungry) return;
            var food = Plugin.Instance.FishingEat.Value ? Carry.Food() : null;
            if (food == null) {
                if (hunger >= StatsHunger.Starving) Auto.Stop("배가 고프다");
                return;
            }
            phase = Phase.Eat;
            Current = new AI_Eat { target = food };
            pc.SetAIImmediate(Current);
        }

        // The game leaves a catch on the floor and ends the fishing when picking it up would make
        // the character overweight. That catch, when the game's "pick up the catch" setting is on.
        static Thing TooHeavyCatch() {
            if (!EClass.game.config.preference.pickFish) return null;
            var things = EClass.pc.pos.cell.Things;
            if (things == null) return null;
            for (int i = things.Count - 1; i >= 0; i--) {
                var t = things[i];
                if (t.placeState == PlaceState.roaming && !t.ignoreAutoPick && !t.isNPCProperty && Carry.WouldOverload(t)) return t;
            }
            return null;
        }

        // After the dump: the catch that was left on the floor. True when the character is on its way to it.
        bool Fetch() {
            var fish = left;
            if (fish == null) return false;
            var pc = EClass.pc;
            if (fish.isDestroyed || fish.parent != EClass._zone) { left = null; return false; }
            if (Carry.WouldOverload(fish)) { left = null; Auto.Stop("짐이 너무 무겁다"); return true; }
            if (pc.pos.Distance(fish.pos) <= 1) { left = null; pc.Pick(fish); return false; }
            if (fetched) { left = null; return false; }
            fetched = true;
            phase = Phase.Fetch;
            Current = new AI_Goto(fish.pos, 1);
            pc.SetAIImmediate(Current);
            return true;
        }

        void Cast() {
            var pc = EClass.pc;
            if (Auto.Active != this) return;
            if (!ReferenceEquals(pc.Tool, rod)) { Auto.Stop("도구가 바뀌었다"); return; }
            if (guardStamina && Tired()) return;
            if (!water.cell.IsTopWaterAndNoSnow && !EClass._zone.IsUnderwater) { Auto.Drop(); return; }
            fetched = false;
            Current = new AI_Fish { pos = water.Copy() };
            pc.SetAIImmediate(Current);
        }
    }

    // Watches an act the game repeats by itself, such as watering, cleaning or playing music, and
    // ends it when stamina reaches the player's line. Below zero the game takes health for every
    // stamina cost, and that damage does not end the act. Nothing else about the act changes.
    internal sealed class WatchJob : Job {
        readonly string act;

        internal WatchJob(AIAct watched) {
            act = watched.GetText();
            Current = watched;
        }

        // The acts this applies to. Fishing has its own job, and comes here when that is switched off.
        internal static bool Covers(AIAct ai) {
            return ai is TaskWater || ai is TaskClean || ai is AI_PlayMusic || ai is AI_Fish;
        }

        internal override bool Quiet { get { return true; } }
        internal override string Status() { return act; }
        internal override string Summary(string reason) { return AutoText.T("{0} 끝 · {1}", act, reason); }

        internal override void Tick() {
            var ai = EClass.pc.ai;
            if (!ReferenceEquals(ai, Current) || !ai.IsRunning) { Auto.Drop(); return; }
            if (Safety.LowStamina()) Auto.Stop("스태미나가 부족하다");
        }
    }
}
