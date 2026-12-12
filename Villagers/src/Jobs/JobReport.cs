using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.41.0: what each working villager is doing, what is stopping it, and what went wrong lately.
    /// Kept on the game that runs the villager (the job runs there), and read by:
    ///   - the villager panel's Job view and the villager_jobs console command, which ask that game for it (VLG_JobAsk / VLG_JobInfo);
    ///   - the BepInEx log, when JobLog (or DetailedLog) is on: one line each time the reason changes, a job gives up, or the
    ///     stuck watcher fires.
    /// The stuck watcher: a villager that is trying to walk somewhere, has moved less than 1 m and done no work for
    /// StuckWatchSeconds, is logged once (with where it is, where it's going and what its job is on) until it moves again.
    /// Idea from Offline Companions Reborn (Maddhattr, MIT): jobs that say the exact reason they stopped, a stuck watcher in
    /// the log. Our own code.
    /// </summary>
    internal static class JobReport
    {
        private class Rec
        {
            public string Name = "";
            public string Blocker = "";
            public float BlockerSince;
            public readonly List<KeyValuePair<float, string>> Problems = new List<KeyValuePair<float, string>>();
            public int GiveUps, Stucks;
            public Vector3 Anchor;
            public float AnchorAt;
            public bool StuckLogged;
            public string Target = "";
            public float TargetDist = -1f;
            public float SinceProgress;
        }

        private const int MaxProblems = 8;
        private static readonly Dictionary<int, Rec> s_recs = new Dictionary<int, Rec>();

        public static bool LogOn => VLog.On || (VillagerConfig.JobLog != null && VillagerConfig.JobLog.Value);

        internal static void ResetWorld() => s_recs.Clear();

        private static Rec Of(Villager v)
        {
            int id = v.GetInstanceID();
            if (!s_recs.TryGetValue(id, out Rec r))
            {
                r = new Rec { Anchor = v.transform.position, AnchorAt = Time.time };
                s_recs[id] = r;
            }
            r.Name = v.VName;
            return r;
        }

        private static void Log(Villager v, string what)
        {
            if (LogOn) Plugin.Log.LogInfo($"[Villagers job] [{v.VName}, {Villager.JobName(v.ActiveJob)}] {what}");
        }

        /// <summary>The job can't go on, and this is the reason (with numbers where it has them).</summary>
        public static void Blocked(Villager v, string why)
        {
            if (v == null || string.IsNullOrEmpty(why)) return;
            Rec r = Of(v);
            if (r.Blocker == why) return;
            r.Blocker = why;
            r.BlockerSince = Time.time;
            Log(v, "waiting: " + why);
        }

        /// <summary>The job is working again.</summary>
        public static void Working(Villager v)
        {
            if (v == null) return;
            Rec r = Of(v);
            if (r.Blocker.Length == 0) return;
            Log(v, $"working again after {Time.time - r.BlockerSince:0} s of: {r.Blocker}");
            r.Blocker = "";
        }

        /// <summary>Something went wrong: kept in the last few problems, and logged.</summary>
        public static void Problem(Villager v, string what, bool giveUp = false)
        {
            if (v == null || string.IsNullOrEmpty(what)) return;
            Rec r = Of(v);
            if (giveUp) r.GiveUps++;
            r.Problems.Add(new KeyValuePair<float, string>(Time.time, what));
            if (r.Problems.Count > MaxProblems) r.Problems.RemoveAt(0);
            Log(v, "problem: " + what);
        }

        /// <summary>Called every frame the job runs: what it is on, and the stuck watcher.</summary>
        public static void Watch(Villager v, string target, Vector3? targetPos, float sinceProgress, bool idling)
        {
            if (v == null) return;
            Rec r = Of(v);
            Vector3 me = v.transform.position;
            r.Target = target ?? "";
            r.TargetDist = targetPos.HasValue ? Vector3.Distance(me, targetPos.Value) : -1f;
            r.SinceProgress = sinceProgress;

            float limit = VillagerConfig.StuckWatchSeconds != null ? VillagerConfig.StuckWatchSeconds.Value : 12f;
            bool walking = v.m_mover.Walking;
            if (limit <= 0f || idling || !walking || v.InCombat || Vector3.Distance(me, r.Anchor) > 1f || sinceProgress < limit)
            {
                if (Vector3.Distance(me, r.Anchor) > 1f || idling || !walking) r.StuckLogged = false;
                r.Anchor = me;
                r.AnchorAt = Time.time;
                return;
            }
            if (r.StuckLogged || Time.time - r.AnchorAt < limit) return;
            r.StuckLogged = true;
            r.Stucks++;
            Problem(v, $"stuck: hasn't moved 1 m or done any work for {Time.time - r.AnchorAt:0} s while '{v.Status}' at {Pos(me)}"
                + (r.Target.Length > 0 ? $", going to {r.Target}{(r.TargetDist >= 0f ? $" {r.TargetDist:0.0} m away" : "")}" : "")
                + $" (mover: {v.m_mover.State}, stuck checks so far {v.m_mover.StuckEvents})");
            if (targetPos.HasValue) RouteMemory.Stuck(me);
        }

        private static string Pos(Vector3 p) => $"({p.x:0}, {p.y:0}, {p.z:0})";

        /// <summary>One short line for the console list.</summary>
        public static string Line(Villager v)
        {
            Rec r = Of(v);
            var sb = new StringBuilder();
            sb.Append($"{v.VName}: {Villager.JobName(v.ActiveJob)}, '{v.Status}'");
            if (r.Blocker.Length > 0) sb.Append($", waiting {Time.time - r.BlockerSince:0} s: {r.Blocker}");
            if (r.Target.Length > 0) sb.Append($", on {r.Target}{(r.TargetDist >= 0f ? $" {r.TargetDist:0.0} m away" : "")}");
            sb.Append($", last work {r.SinceProgress:0} s ago, gave up {r.GiveUps} times, stuck {r.Stucks} times");
            if (r.Problems.Count > 0) sb.Append($". Last problem {Time.time - r.Problems[r.Problems.Count - 1].Key:0} s ago: {r.Problems[r.Problems.Count - 1].Value}");
            return sb.ToString();
        }

        /// <summary>The panel's Job view, as lines.</summary>
        public static string Describe(Villager v)
        {
            Rec r = Of(v);
            var sb = new StringBuilder();
            sb.Append($"Job now: {Villager.JobName(v.ActiveJob)}");
            sb.Append($"\nDoing: {(v.Status.Length > 0 ? v.Status : "nothing")}");
            if (r.Blocker.Length > 0) sb.Append($"\nWaiting {Time.time - r.BlockerSince:0} s because: {r.Blocker}");
            if (r.Target.Length > 0) sb.Append($"\nOn: {r.Target}{(r.TargetDist >= 0f ? $", {r.TargetDist:0.0} m away" : "")}");
            sb.Append($"\nLast work done: {r.SinceProgress:0} s ago");
            sb.Append($"\nGave up: {r.GiveUps} times · stuck: {r.Stucks} times");
            if (v.m_scheduler != null) sb.Append($"\nJobs: {v.m_scheduler.Describe()}");
            // 0.42.0: borrowed tools, and what another player's ward keeps them from
            string loans = v.IsValid ? v.Zdo.GetString(VillagerJob.K_Loans, "") : "";
            if (loans.Length > 0)
                sb.Append($"\nBorrowed from the chests: {string.Join(", ", loans.Split(';').Select(x => x.Split('@')[0]))}");
            Settlement s = Settlement.For(v.Center, v.Radius);
            if (s.Warded.Count > 0) sb.Append($"\nLeft alone: {s.Warded.Count} chests, stations or doors behind another player's ward");
            if (r.Problems.Count > 0)
            {
                sb.Append("\n\nLately:");
                for (int i = r.Problems.Count - 1; i >= 0; i--)
                    sb.Append($"\n{Ago(Time.time - r.Problems[i].Key)}: {r.Problems[i].Value}");
            }
            return sb.ToString();
        }

        private static string Ago(float s) => s < 90f ? $"{s:0} s ago" : $"{s / 60f:0} min ago";

        // ---------- asking the game that runs the villager ----------

        internal const string AskRpc = "VLG_JobAsk", InfoRpc = "VLG_JobInfo";

        /// <summary>Last answers by villager ZDO id, for the panel and the console.</summary>
        private static readonly Dictionary<ZDOID, KeyValuePair<float, string>> s_answers = new Dictionary<ZDOID, KeyValuePair<float, string>>();
        private static readonly Dictionary<ZDOID, float> s_consoleAsked = new Dictionary<ZDOID, float>();

        /// <summary>Asks the game that runs this villager for its job report. The answer arrives as VLG_JobInfo.</summary>
        public static void Ask(Villager v, bool forConsole = false)
        {
            if (v == null || !v.IsValid) return;
            if (forConsole) s_consoleAsked[v.Zdo.m_uid] = Time.time;
            if (v.m_nview.IsOwner()) { Answer(v, Describe(v), Line(v)); return; }
            v.m_nview.InvokeRPC(AskRpc);
        }

        /// <summary>On the villager's own game: send the report back to whoever asked.</summary>
        internal static void RPC_Ask(Villager v, long sender)
        {
            if (v == null || !v.m_nview.IsOwner()) return;
            v.m_nview.InvokeRPC(sender, InfoRpc, Describe(v), Line(v));
        }

        internal static void RPC_Info(Villager v, long sender, string text, string line) => Answer(v, text, line);

        private static void Answer(Villager v, string text, string line)
        {
            ZDOID id = v.Zdo.m_uid;
            s_answers[id] = new KeyValuePair<float, string>(Time.time, text);
            if (s_consoleAsked.TryGetValue(id, out float asked) && Time.time - asked < 5f)
            {
                s_consoleAsked.Remove(id);
                string runner = v.m_nview.IsOwner() ? "" : $" (run by {v.RunnerLabel})";
                if (global::Console.instance) global::Console.instance.Print(line + runner);
                Plugin.Log.LogInfo("[villager_jobs] " + line + runner);
            }
        }

        /// <summary>The last answer for the panel, or null when none came in the last 5 seconds.</summary>
        public static string LastAnswer(Villager v)
        {
            if (v == null || !v.IsValid) return null;
            return s_answers.TryGetValue(v.Zdo.m_uid, out var a) && Time.time - a.Key < 5f ? a.Value : null;
        }
    }

    /// <summary>0.41.0: every loaded villager's job, step, reason and last problem, asked from the game that runs each one.</summary>
    internal class JobsCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "villager_jobs";
        public override string Help => "Lists every working villager loaded near you: job, what they're doing, why they're waiting, last problem. villager_jobs all includes followers and waiting villagers.";

        public override void Run(string[] args)
        {
            bool all = args.Length > 0 && args[0] == "all";
            var list = Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild
                && (all || v.CurrentMode == Villager.Mode.Work)).ToList();
            if (list.Count == 0) { global::Console.instance.Print("No working villagers loaded nearby."); return; }
            global::Console.instance.Print($"Asking about {list.Count} villagers (answers from other games take a moment):");
            foreach (Villager v in list) JobReport.Ask(v, true);
        }
    }
}
