using System.Collections.Generic;
using UnityEngine;

namespace HamAutoExploreWork {
    // Rules every job shares: how the player stops a job, what counts as a threat, and when the
    // party is in trouble.
    internal static class Safety {
        internal static bool ForceStop;   // set by the QA entry in place of the keyboard and the pointer
        internal static bool Scripted;    // set by the QA entry: the real keyboard and pointer of the machine do not stop a job
        internal static int EscFrame = -10;   // the frame in which Esc stopped a job or an area selection
        static int scanFrame, partyFrame;
        static Chara aggro, visible;
        static readonly HashSet<int> weakAllies = new HashSet<int>(), fallenAllies = new HashSet<int>();
        static readonly PathProgress probe = new PathProgress();

        // A map click, a movement key, Esc or the extra stop key.
        internal static bool StopRequested() {
            if (ForceStop) { ForceStop = false; return true; }
            if (Scripted || EInput.isInputFieldActive) return false;
            var stopKey = Plugin.Instance.StopKey.Value;
            string by = null;
            if (Input.GetKeyDown(KeyCode.Escape)) { by = "Esc"; SwallowEsc(); }
            else if (stopKey != KeyCode.None && Input.GetKeyDown(stopKey)) by = "stop key";
            else if (EInput.axis != Vector2.zero) by = "movement " + EInput.axis;
            else if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && !EClass.ui.isPointerOverUI) by = "click";
            if (by == null) return false;
            Plugin.Note("Stop requested by " + by);
            return true;
        }

        // Esc that stops a job must not also open the game's system menu. The game may read the
        // key before or after the mod in a frame: its reading is cleared for the first case, and
        // a menu it has already opened, or opens later in this frame, is closed for the second.
        internal static void SwallowEsc() {
            EscFrame = Time.frameCount;
            EInput.Consume();
            Settings.CloseFresh();
        }

        // Whether a hostile at this distance counts for a job: in range, and not too weak to bother
        // with unless it is after the party or stands next to the character.
        internal static bool Counts(Chara c, int gap) {
            var plugin = Plugin.Instance;
            if (gap > plugin.EnemyRange.Value) return false;
            int weak = plugin.IgnoreWeakPercent.Value;
            if (weak <= 0 || gap <= 1 || After(c)) return true;
            return c.LV * 100 >= EClass.pc.LV * weak;
        }

        static bool After(Chara c) { return c.enemy != null && c.enemy.IsPCFactionOrMinion; }

        // The nearest hostile creature in sight, or null. With aggroOnly, only one that is after the
        // party: a hostile that has not noticed anyone is no reason to interrupt work.
        internal static Chara Hostile(bool aggroOnly) {
            // Looking for hostiles every frame is wasted work. A few times a second is enough.
            if (Time.frameCount - scanFrame >= 15) {
                scanFrame = Time.frameCount;
                aggro = visible = null;
                var pc = EClass.pc;
                int aggroGap = int.MaxValue, visibleGap = int.MaxValue;
                var charas = EClass._map.charas;
                for (int i = 0; i < charas.Count; i++) {
                    var c = charas[i];
                    if (c == null || c.isDead || !c.IsHostile() || c.IsPCFactionOrMinion) continue;
                    int gap = pc.pos.Distance(c.pos);
                    if (!Counts(c, gap) || !pc.CanSeeLos(c)) continue;
                    if (gap < visibleGap) { visible = c; visibleGap = gap; }
                    if (After(c) && gap < aggroGap) { aggro = c; aggroGap = gap; }
                }
            }
            var found = aggroOnly ? aggro : visible;
            return found != null && !found.isDead && found.ExistsOnMap ? found : null;
        }

        // Too hurt to start or go on with a fight: the game's own line for a critical wound, or the
        // player's stop line for exploring.
        internal static bool TooHurt() {
            return EClass.pc.IsCriticallyWounded() || LowHealth();
        }

        // The Mana Body feat (featManaMeat): a hit that health cannot take lands on mana, so the
        // character lives on until both are gone.
        internal static bool ManaBody() { return EClass.pc.Evalue(1421) > 0; }

        // Health below the player's stop line for exploring (StopHpPercent). With Mana Body the line
        // measures health and mana together, as the game's own rule for a critical wound does.
        internal static bool LowHealth() {
            var pc = EClass.pc;
            int stop = Plugin.Instance.ExploreStopHpPercent.Value;
            if (stop <= 0) return false;
            long left = pc.hp, max = pc.MaxHP;
            if (ManaBody()) { left += pc.mana.value; max += pc.mana.max; }
            return left * 100 < max * stop;
        }

        // Mana below the player's stop line for exploring (StopManaPercent).
        internal static bool LowMana() {
            var pc = EClass.pc;
            int stop = Plugin.Instance.ExploreStopManaPercent.Value;
            return stop > 0 && pc.mana.max > 0 && (long)pc.mana.value * 100 < (long)pc.mana.max * stop;
        }

        // Stamina is below the player's line (StopStaminaPercent). Below zero the game takes health
        // for every stamina cost, and that damage does not end an act.
        internal static bool LowStamina() {
            var pc = EClass.pc;
            int percent = Plugin.Instance.StopStaminaPercent.Value;
            return percent > 0 && pc.stamina.value * 100 < pc.stamina.max * percent;
        }

        // Poisoned, bleeding or burning: damage that needs no enemy.
        internal static bool Suffering() {
            var pc = EClass.pc;
            return pc.HasCondition<ConPoison>() || pc.HasCondition<ConBleed>() || pc.HasCondition<ConBurning>();
        }

        // What is left of the character's life: health, and with Mana Body mana as well. The game's
        // auto combat measures its "half health" rule with it, and a drop in it is a hit.
        internal static int Vital() {
            var pc = EClass.pc;
            return ManaBody() ? pc.hp + pc.mana.value : pc.hp;
        }

        // Why the game's own rules ended a fight whose enemy still lives, or null when none of them
        // holds. The player set those rules in the game's tactics, so the job stops instead of
        // starting the fight again, which would also reset the game's measure of half health.
        internal static string FightAborted(int startVital, int startAllies) {
            var pc = EClass.pc;
            var rule = EClass.game.config.autoCombat;
            if (pc.IsCriticallyWounded() || (rule.abortOnHalfHP && Vital() < startVital / 2)) return "체력이 낮다";
            if (rule.abortOnAllyDying && pc.party.IsCriticallyWounded()) return "동료가 위험하다";
            if (rule.abortOnAllyDead && Allies() < startAllies) return "동료가 쓰러졌다";
            return null;
        }

        // Members of the party beside the character that are alive.
        internal static int Allies() {
            int alive = 0;
            foreach (var member in EClass.pc.party.members) if (!member.IsPC && !member.isDead) alive++;
            return alive;
        }

        // A job starts: remember who is already in trouble, so that only a change stops the job.
        internal static void NoteParty() {
            weakAllies.Clear();
            fallenAllies.Clear();
            partyFrame = Time.frameCount;
            foreach (var member in EClass.pc.party.members) {
                if (member.IsPC) continue;
                if (member.isDead) fallenAllies.Add(member.uid);
                else if (member.IsCriticallyWounded()) weakAllies.Add(member.uid);
            }
        }

        // The reason to stop when a member of the party became critically wounded or fell since
        // the job started, or null.
        internal static string AllyTrouble(out string who) {
            who = null;
            if (!Plugin.Instance.StopForAllies.Value || Time.frameCount - partyFrame < 15) return null;
            partyFrame = Time.frameCount;
            foreach (var member in EClass.pc.party.members) {
                if (member.IsPC) continue;
                if (member.isDead) {
                    weakAllies.Remove(member.uid);
                    if (fallenAllies.Add(member.uid)) { who = member.Name; return "동료가 쓰러졌다"; }
                    continue;
                }
                fallenAllies.Remove(member.uid);
                if (!member.IsCriticallyWounded()) { weakAllies.Remove(member.uid); continue; }
                if (weakAllies.Add(member.uid)) { who = member.Name; return "동료가 위험하다"; }
            }
            return null;
        }

        // Whether the game's pathfinder finds a way to where this task is done. The floods that
        // rank targets step diagonally past corners and know nothing of heights, so they can offer
        // a target the character cannot walk to.
        internal static bool Reachable(TaskPoint task) {
            var pc = EClass.pc;
            if (pc.pos.Distance(task.pos) <= task.destDist) return true;
            return Reachable(task.pos, task.destDist, task.destIgnoreConnection);
        }

        internal static bool Reachable(Point at, int dist, bool ignoreConnection) {
            var pc = EClass.pc;
            if (pc.pos.Distance(at) <= dist) return true;
            probe.walker = pc;
            probe.moveType = PathManager.MoveType.Default;
            probe.RequestPathImmediate(pc.pos, at, dist, ignoreConnection);
            return probe.HasPath;
        }
    }

    // What the character carries: when it is too much, where it can go, and what replaces a used-up stack.
    internal static class Carry {
        static TaskDump dumpRules;

        // Overweight by the game's own measure, the point where the mod's weight rules apply.
        internal static bool Heavy() { return EClass.pc.burden.GetPhase() >= StatsBurden.OverWeight; }

        // Picking this up would make the character overweight.
        internal static bool WouldOverload(Thing t) {
            var pc = EClass.pc;
            int limit = Mathf.Max(1, pc.WeightLimit);
            return StatsBurden.GetPhase((pc.ChildrenWeight + t.ChildrenAndSelfWeight) * 100 / limit) >= StatsBurden.OverWeight;
        }

        // The game's dump command would put something away here: this is the player's land or tent,
        // and a container on the map has a rule that takes something from the bag. The dump keeps
        // what is on the hot bar, but not a tool or a stack taken in hand from the bag. A dump
        // that would put the thing the job works with away does not happen.
        internal static bool CanDump(Thing keep) {
            if (!Plugin.Instance.DumpWhenOverweight.Value || !EClass._zone.IsPCFactionOrTent) return false;
            if (dumpRules == null) dumpRules = new TaskDump();
            var things = EClass._map.things;
            bool any = false;
            for (int i = 0; i < things.Count; i++) {
                if (!dumpRules.IsValidContainer(things[i])) continue;
                if (keep != null && dumpRules.ListThingsToPut(things[i]).Contains(keep)) return false;
                any = true;
            }
            return any;
        }

        // Prepared food from the bag that is not marked as important, as the game chooses for its own auto eating.
        internal static Thing Food() {
            var pc = EClass.pc;
            return pc.things.Find(t => pc.CanEat(t, true) && !t.c_isImportant);
        }

        // What the character has in hand, to take back after a meal.
        internal static Thing InHand() { return EClass.pc.held as Thing; }

        // Eating takes the food in hand. Afterwards the game gives back what the selected hot bar
        // slot holds, a frame later, and nothing that was taken in hand from the bag. This takes
        // back what the character held before the meal, wherever it is kept.
        internal static void Rehold(Thing tool) {
            var pc = EClass.pc;
            if (tool == null || tool.isDestroyed || tool.Num <= 0 || tool.GetRootCard() != pc) return;
            if (ReferenceEquals(pc.held, tool) && ReferenceEquals(pc.Tool, tool)) return;
            EClass.player.SetCurrentHotItem(new HotItemHeld(tool));
        }

        // Another stack like the one that ran out: the same item of the same material and, for
        // seeds, of the same plant. The best seeds go first. A stack marked as important stays.
        internal static Thing NextStack(Thing used) {
            if (used == null) return null;
            Thing best = null;
            EClass.pc.things.Foreach(t => {
                if (ReferenceEquals(t, used) || t.isDestroyed || t.Num <= 0 || t.c_isImportant || t.isEquipped) return;
                if (t.id != used.id || t.refVal != used.refVal || t.idMaterial != used.idMaterial) return;
                if (best == null || t.encLV > best.encLV) best = t;
            }, true);
            return best;
        }
    }
}
