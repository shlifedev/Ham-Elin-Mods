using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HamAutoExploreWork {
    // What the mod has to tell the player is said by the character, in the game's own speech
    // bubble over its head: a switch the player flipped with a key, a job that starts, a moment
    // worth noting while it runs (a fight, a chest, a rest), and how it ended. The bubble is the
    // game's (CardRenderer.Say), and rich text colors pick out the headline, the numbers and the
    // reason. Nothing goes to the message log from here: the reason a job ended goes there from
    // Auto.Stop, as before.
    internal static class Speech {
        internal enum Tone { Head, Good, Warn, Value, Dim }
        enum Kind { Notice, Start, Moment, Stop }

        const float Longer = 1.6f;          // a bubble with more to read stays longer than plain talk
        static readonly Regex Number = new Regex(@"\d+");
        static readonly PopItem[] shown = new PopItem[4];   // the mod's bubble of each kind still up
        static readonly Queue<string> history = new Queue<string>();
        static Job spoken;
        static string moment;

        // The last line the character said, without the colors, and when. For the QA entry.
        internal static string Last { get; private set; }
        internal static float LastTime { get; private set; }
        internal static int Said { get; private set; }
        internal static string History { get { return string.Join(" | ", history.ToArray()); } }

        // Every frame: the start of a job and each new moment of the running job.
        internal static void Tick() {
            var job = Auto.Active;
            if (!ReferenceEquals(job, spoken)) {
                spoken = job;
                moment = job != null ? job.Moment() : null;
                // A job that only watches an act of the player says nothing until it steps in.
                if (job != null && !job.Quiet) Status(job, true);
                return;
            }
            if (job == null) return;
            string now = job.Moment();
            if (now == moment) return;
            moment = now;
            if (now != null) Status(job, false);
        }

        // A short notice. "Label: value" paints the value, anything else is painted whole.
        internal static void Notice(string text, Tone tone) {
            int colon = text.LastIndexOf(": ");
            string line = colon > 0
                ? text.Substring(0, colon + 2) + Bold(Paint(text.Substring(colon + 2), tone))
                : Bold(Paint(text, tone));
            Say(Kind.Notice, text, line, 0f);
        }

        // The job has stopped: its summary, with the reason in the color of how it ended.
        internal static void Stopped(string reason, string summary) {
            if (reason == "다른 작업을 시작했다") return;    // the new job's own bubble follows at once
            var tone = Ending(reason);
            Say(Kind.Stop, summary, Line(summary, tone, -1, tone, true), Longer);
        }

        // The status line of the job. When the job starts, how to stop it goes on a second line.
        static void Status(Job job, bool start) {
            string status = job.Status();
            int cut = status.IndexOf('\n');
            string head = cut < 0 ? status : status.Substring(0, cut);
            if (start) {
                string line = Line(head, Tone.Head, -1, Tone.Head, false);
                if (cut >= 0) line += "\n" + Paint(status.Substring(cut + 1), Tone.Dim);
                Say(Kind.Start, status, line, Longer);
            } else {
                var tone = job.Danger ? Tone.Warn : Tone.Head;
                Say(Kind.Moment, head, Line(head, Tone.Head, job.MomentPart, tone, false), 0f);
            }
        }

        // A status line is parts joined by " · ": the first is the headline, the others details.
        // The bubble font has no middle dot, so the headline stands alone and the details follow
        // with commas. Numbers stand out, and so does the part a moment is about, or the reason
        // at the end of a summary.
        static string Line(string text, Tone head, int focus, Tone focusTone, bool reasonLast) {
            var parts = text.Split(new[] { " · " }, System.StringSplitOptions.None);
            var line = new StringBuilder();
            for (int i = 0; i < parts.Length; i++) {
                string part = parts[i];
                bool painted = i == focus || (reasonLast && i == parts.Length - 1 && i > 0);
                if (i == 0) part = Bold(Paint(part, focus == 0 ? focusTone : head));
                else if (painted) part = Paint(part, focusTone);
                else part = Number.Replace(part, m => Paint(m.Value, Tone.Value));
                if (i == 1) line.Append("  ");
                else if (i > 1) line.Append(", ");
                line.Append(part);
            }
            return line.ToString();
        }

        static Tone Ending(string reason) {
            switch (reason) {
                case "남은 대상이 없다":
                case "더 탐험할 곳이 없다":
                case "손에 든 것을 다 썼다":
                case "목표 씨앗을 다 모았다":
                    return Tone.Good;
                case "직접 멈췄다":
                case "다른 행동을 시작했다":
                case "도구가 바뀌었다":
                case "지역을 벗어났다":
                case "희귀한 아이템을 발견했다":
                case "선택이 필요한 제단을 발견했다":
                case "열 수 없는 자물쇠를 발견했다":
                    return Tone.Head;
                default:
                    return Tone.Warn;
            }
        }

        static string Bold(string text) { return "<b>" + text + "</b>"; }

        static string Paint(string text, Tone tone) {
            return "<color=" + Hex(tone) + ">" + text + "</color>";
        }

        // The game draws the bubble as a light balloon, or with the balloon switched off in its
        // settings, as outlined text on the map. Each needs its own colors to read well.
        static string Hex(Tone tone) {
            bool balloon = EClass.core == null || EClass.core.config == null || EClass.core.config.ui.balloonBG;
            switch (tone) {
                case Tone.Good: return balloon ? "#1f7a35" : "#8fe39a";
                case Tone.Warn: return balloon ? "#c0262d" : "#ff8f85";
                case Tone.Value: return balloon ? "#b35a00" : "#ffd36b";
                case Tone.Dim: return balloon ? "#857f78" : "#cfcac2";
                default: return balloon ? "#1d5aa8" : "#8ccaff";
            }
        }

        // Which of the mod's bubbles still up a new one takes the place of. A key pressed a few
        // times in a row leaves one notice, a moment replaces the moment before it, and a job that
        // starts or stops clears what the job before it said. What the character says by itself stays.
        static bool Replaces(Kind next, Kind old) {
            switch (next) {
                case Kind.Notice: return old == Kind.Notice;
                case Kind.Moment: return old == Kind.Moment;
                default: return old != Kind.Notice;
            }
        }

        static void Say(Kind kind, string plain, string rich, float duration) {
            if (!Plugin.Instance.ShowStatus.Value || !Auto.Ready()) return;
            var pc = EClass.pc;
            if (!pc.isSynced) return;
            Last = plain;
            LastTime = Time.unscaledTime;
            Said++;
            history.Enqueue(plain.Replace("\n", " / "));
            while (history.Count > 6) history.Dequeue();
            var renderer = pc.HostRenderer;
            var text = renderer.GetTC<TCText>();
            for (int i = 0; i < shown.Length; i++) {
                var old = shown[i];
                if (!old || !Replaces(kind, (Kind)i)) continue;
                if (text != null && text.pop != null && text.pop.items.Contains(old)) text.pop.Kill(old, true);
                shown[i] = null;
            }
            // The text must not start with a character the game reads as a kind of bubble: ( * @ ^ |.
            renderer.Say(rich, default(Color), duration);
            text = renderer.GetTC<TCText>();
            if (text == null || text.pop == null || text.pop.items.Count == 0) return;
            var items = text.pop.items;
            var item = text.pop.insert ? items[0] : items[items.Count - 1];
            shown[(int)kind] = item;
            var pop = item as PopItemText;
            if (pop != null && pop.text && !pop.text.supportRichText) {
                // A bubble without rich text would show the tags. Turn it on and set the text again.
                pop.text.supportRichText = true;
                pop.text.SetText(rich);
            }
        }
    }
}
