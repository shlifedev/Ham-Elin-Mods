using UnityEngine;

namespace HamAutoExploreWork {
    // One unit of automated work: repeating an act, working through an area, exploring, or keeping
    // an eye on an act the game repeats by itself.
    internal abstract class Job {
        internal int ZoneUid, StartFrame, Done;
        internal Game World;                                // the loaded game this job belongs to
        internal AIAct Current;                             // the act this job gave the character, while it runs
        internal abstract string Status();                  // the status line while the job runs
        internal abstract string Summary(string reason);    // one line after the job stopped
        internal abstract void Tick();                      // every frame, after the checks all jobs share

        // A key that changes when something worth a speech bubble happens while the job runs, such
        // as a fight or a chest, and null during routine steps. A new key makes the character say
        // the status line, with its part MomentPart painted, in the warning color when Danger is set.
        internal virtual string Moment() { return null; }
        internal virtual int MomentPart { get { return 0; } }
        internal virtual bool Danger { get { return false; } }

        // True while the job only watches an act the player started, such as fishing. The player
        // sees and stops that act as without the mod: the job says nothing when it starts, takes
        // no stop input and leaves the game's own rules for the walk alone. It speaks when it
        // steps in.
        internal virtual bool Quiet { get { return false; } }
    }

    // The one scheduler of the mod. At most one job runs, and only the running job gives the
    // character its next act. Starting a job ends the one before it.
    internal static class Auto {
        internal static Job Active;
        internal static string LastStop, LastSummary;
        internal static float LastStopTime = -100f;
        static Game lastWorld;

        // A job the player can see is running. A job that only watches does not hide the cues at the pointer.
        internal static bool Busy { get { return Active != null && !Active.Quiet; } }

        internal static bool Ready() {
            return EClass.core && EClass.core.IsGameStarted && EClass.game != null && !EClass.game.isLoading
                && EClass.pc != null && EClass._zone != null && EClass._map != null && !EClass._zone.IsRegion;
        }

        internal static void Tick() {
            if (!ReferenceEquals(EClass.game, lastWorld)) {
                lastWorld = EClass.game;
                Repeat.ResetToggle();
            }
            var job = Active;
            // A job belongs to the game it started in. Loading a save, also the same one again,
            // ends it without a word: the character of the loaded game never asked for it.
            if (job != null && !ReferenceEquals(EClass.game, job.World)) { Abort(); job = null; }
            if (!Ready()) {
                // An explore job that took the stairs itself waits for the next floor to load.
                var travelling = job as ExploreJob;
                bool keep = travelling != null && travelling.ChangingZone && EClass.core && EClass.core.IsGameStarted && EClass.pc != null
                    && !EClass.pc.isDead && (EClass._zone == null || !EClass._zone.IsRegion);
                if (!keep) Active = null;
                Repeat.Forget();
                Area.Cancel();
                return;
            }
            Plugin.Instance.HookLate();
            Keys.Tick();
            Area.Tick();
            job = Active;
            if (job == null) { Repeat.Watch(); return; }
            if (EClass._zone.uid != job.ZoneUid) {
                var explore = job as ExploreJob;
                if (explore == null || !explore.ChangingZone) { End(job, "지역을 벗어났다"); return; }
                explore.EnterZone();
            }
            if (EClass.pc.isDead) { End(job, "쓰러졌다"); return; }
            if (!job.Quiet) {
                if (Time.frameCount > job.StartFrame + 1 && Safety.StopRequested()) { Stop("직접 멈췄다"); return; }
                string who;
                string trouble = Safety.AllyTrouble(out who);
                if (trouble != null) { Stop(trouble, who); return; }
                Late();
            }
            job.Tick();
        }

        // What happened is no rule of the mod. A job that only watched goes without a word.
        internal static void End(Job job, string reason) {
            if (job.Quiet) Drop(); else Stop(reason);
        }

        // The game cancels the player's walk when a hostile comes on screen, if its "halt on enemy
        // spotted" option is on. A job has its own rules for hostiles, and a cancelled walk would
        // count as a target that failed, so the flag is dropped while a job runs. Called again late
        // in the frame, because the game raises the flag while it draws.
        internal static void Late() {
            if (Busy && EClass.player != null) EClass.player.enemySpotted = false;
        }

        internal static void Start(Job job) {
            if (Active != null) End(Active, "다른 작업을 시작했다");
            job.ZoneUid = EClass._zone.uid;
            job.World = EClass.game;
            job.StartFrame = Time.frameCount;
            Active = job;
            LastStop = null;
            Safety.ForceStop = false;
            Safety.NoteParty();
            Plugin.Note("Started: " + job.GetType().Name + "  " + job.Status().Replace("\n", " / "));
        }

        internal static void Stop(string reason, string detail = null) {
            var job = Active;
            if (job == null) return;
            Active = null;
            var pc = EClass.pc;
            // Leave an act that is still walking or working. Acts the game does not let the player cancel finish on their own.
            if (pc != null && pc.ai != null && ReferenceEquals(pc.ai, job.Current) && pc.ai.IsRunning && pc.ai.CanManualCancel()) pc.ai.Cancel();
            Repeat.Forget(pc != null ? pc.ai : null);
            LastStop = reason;
            LastSummary = job.Summary(AutoText.T(reason) + (detail != null ? " (" + detail + ")" : ""));
            LastStopTime = Time.unscaledTime;
            // The character says how the job ended, and the bubble is gone in a few seconds. The game's log keeps why.
            Plugin.Guard("Speech", () => Speech.Stopped(reason, LastSummary));
            if (reason != "직접 멈췄다" && reason != "다른 작업을 시작했다" && Plugin.Instance.ShowStatus.Value && Ready()) {
                string line = LastSummary.Replace(" · ", ", ");   // the log font has no middle dot
                Plugin.Guard("Log line", () => { Msg.SetColor(new Color(.62f, .78f, .92f)); Msg.SayRaw(line); });
            }
            Plugin.Note("Stopped: " + job.GetType().Name + "  " + reason + (detail != null ? " (" + detail + ")" : "") + "  done=" + job.Done);
        }

        // The act a job watched has ended by itself, or the player ended it. The job goes without
        // a word and leaves whatever the character does now alone.
        internal static void Drop() {
            var job = Active;
            if (job == null) return;
            Active = null;
            // An act the player started in its place is new to the repeat, and may get a job of its own.
            Repeat.Forget(job.Current);
            Plugin.Note("Ended: " + job.GetType().Name + "  done=" + job.Done);
        }

        // Drops the job without touching the game. Used when the mod itself failed.
        internal static void Abort() { Active = null; Repeat.Forget(); Area.Cancel(); }
    }
}
