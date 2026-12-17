using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.63.0: PerformanceMode. One setting for how much of this PC's time villagers may use, read by each system:
    ///   Balanced: what earlier versions did (the default);
    ///   High: quicker decisions, fights and paths, and no waiting between tasks, for strong PCs;
    ///   Low: about half as often as Balanced, for weak PCs and busy servers.
    /// Each PC uses its own setting for the villagers it runs.
    /// </summary>
    internal static class Perf
    {
        public enum Mode { Low, Balanced, High }

        public static Mode Now => VillagerConfig.PerformanceMode != null ? VillagerConfig.PerformanceMode.Value : Mode.Balanced;
        public static bool High => Now == Mode.High;
        public static bool Low => Now == Mode.Low;

        /// <summary>Seconds between a villager's decisions with a player nearby. 0.65.0: followers decide more often than the rest.</summary>
        public static float ThinkNear(Villager v)
        {
            bool follow = v.CurrentMode == Villager.Mode.Follow;
            switch (Now)
            {
                // 0.117.0: followers quicker again (Balanced 0.3 s, was 0.5), so they notice an enemy sooner
                case Mode.High: return follow ? 0.2f : 0.5f;
                case Mode.Low: return follow ? 0.4f : 1f;
                default: return follow ? 0.3f : 0.7f; // 0.65.0: workers 0.7 s (was 0.5)
            }
        }

        /// <summary>Seconds between decisions with no player within 60 m. 0.65.0: Balanced 1 s (was 2).</summary>
        public static float ThinkFar => High ? 0.5f : Low ? 2f : 1f;

        /// <summary>
        /// 0.90.0: how often the everyday layers (work, needs, routine, idle) run: the job's own logic. Between runs the
        /// villager keeps walking to where the last run sent them. Working at something (swinging at a tree or rock) runs
        /// at the near rate wherever they are, so nothing gets done slower.
        /// </summary>
        public static float WorkNear => High ? 0.25f : Low ? 0.75f : 0.5f;   // 0.91.0: Balanced at 0.5 s, like Vikings for Hire's workers
        public static float WorkFar => High ? 1f : Low ? 2.5f : 2f;
        /// <summary>0.91.0: the rate while working at something (swinging, chasing): wherever the villager is.</summary>
        public static float WorkHurry => High ? 0.2f : Low ? 0.4f : 0.3f;
        /// <summary>0.91.0: a worker who found nothing to do runs again only after this long (or when there's new work).</summary>
        public static float IdleRetry => (High ? 3f : Low ? 5f : 4f) * Random.Range(0.85f, 1.15f);
        /// <summary>0.91.0: how often a walking villager is steered between job runs (the game keeps them walking meanwhile).</summary>
        public const float SteerEvery = 0.1f;

        /// <summary>High: a villager far from players still fights with its own combat while an enemy is this close.</summary>
        public const float FarFightRange = 30f;

        /// <summary>Seconds until a villager's next combat decision (a random time in this range).</summary>
        public static float CombatDecideMin => High ? 0.25f : Low ? 1f : 0.5f;
        public static float CombatDecideMax => High ? 0.6f : Low ? 2f : 1.5f;
        /// <summary>0.115.0: how often a villager already fighting decides again (whom, which stance, retreat).</summary>
        public static float CombatEngagedMin => High ? 0.2f : Low ? 0.6f : 0.3f;
        public static float CombatEngagedMax => High ? 0.4f : Low ? 1.2f : 0.6f;

        public static int CombatPerFrame
        {
            get
            {
                int set = Mathf.Max(1, VillagerConfig.CombatDecisionsPerFrame.Value);
                return High ? Mathf.Max(set, 5) : Low ? Mathf.Max(1, set / 2) : set;
            }
        }

        /// <summary>Seconds between rebuilds of the shared list of enemies near villagers.</summary>
        public static float ThreatRefresh => High ? 0.2f : Low ? 1f : 0.3f; // 0.117.0: Balanced 0.3 s (was 0.5), so enemies are seen sooner

        /// <summary>Seconds before a path is planned again anyway.</summary>
        public static float Repath => Low ? 3f : 2f;
        /// <summary>0.65.0: the soonest a path is planned again when its goal moved over a metre, or the villager drifted 6 m off it.</summary>
        public static float RepathMoving => High ? 0.5f : Low ? 2f : 1f;

        /// <summary>0.65.0: milliseconds of each frame for path searches, and for building settlement maps.</summary>
        public static double PathMs => Mathf.Max(0.1f, VillagerConfig.PathMsPerFrame.Value) * (High ? 2.0 : Low ? 0.5 : 1.0);
        public static double MapMs => Mathf.Max(0.1f, VillagerConfig.MapMsPerFrame.Value) * (High ? 2.0 : Low ? 0.5 : 1.0);

        /// <summary>0.65.0: how long one area scan is shared by every villager looking at the same spot.</summary>
        public static float ScanShareSeconds => High ? 1f : Low ? 4f : 2f;

        /// <summary>
        /// A wait after a search found nothing (or between looks), scaled: High waits less, Low more.
        /// 0.65.0: with 20% either way at random, so villagers that started together don't all search on the same frame.
        /// </summary>
        public static float Wait(float seconds) => (High ? seconds * 0.6f : Low ? seconds * 1.5f : seconds) * Random.Range(0.8f, 1.2f);

        /// <summary>High: after finishing a task, look for the next one at once instead of at the next timed look.</summary>
        public static bool NextTaskAtOnce => High;
    }

    /// <summary>
    /// 0.63.0: villager_perf. Times the villager systems on this PC for a while, then writes a table to the log and console:
    /// time per frame on average and in the worst frame, and how often each ran. Costs nothing while it isn't measuring.
    /// </summary>
    internal static class PerfMeter
    {
        public enum Slot { Villagers, SlowTick, Houses, Requests, Equip, EquipRedress, EquipFile, EquipExtras, Brain, Decisions, Combat, Threats, Paths, MapRoutes, Scans, Jobs, Crafting, Steer, Map, MapBuild, NavLinks, KeepLoaded, Expeditions, Outline, PathPaint, Reactions, Hits, SettlementRefresh, LinkSearch, Count }

        private static readonly string[] s_names =
        {
            "Villager updates (pack, needs, slow tick)", "  Slow tick (food, requests, houses; once a second)",
            "    Houses (every 10 s)", "    Own requests (every 20 s)", "    Gear check (all of it, includes the rows below)",
            "      Dressing again (pack gear changed, or the 10 s check)", "      Filing worn gear in its cells", "      Ring, belt and trinket effects", // 0.118.0
            "Brain (decisions + every-frame work, includes the rows below)",
            "  Decisions", "  Combat decisions", "  Enemy list", "  Path searches (game)", "  Settlement-map routes", "  Work searches",
            "  Job runs (work, needs, routine, idle)", "    Crafting plans (what to make)", "  Steering between job runs",
            "Every frame, settlement-wide (includes the rows below)", "  Settlement-map building", "  Stairs and ladders",
            "  Keep-loaded areas", "  Expeditions",
            "Building outlines (counted in the rows above too)", "Paved ground re-read",
            "Watching swings (block, parry, dodge; in Brain too)", "Hits on villagers (rolls, armor, meads)",
            "Settlement piece lists read again (in the rows above too)", "Links looked for again (seat, bed, pack; in the rows above too)" // 0.102.0
        };

        private const int N = (int)Slot.Count;
        private static readonly long[] s_total = new long[N], s_frame = new long[N], s_worst = new long[N];
        private static readonly int[] s_calls = new int[N];
        private static bool s_on;
        private static int s_mapsAtStart, s_patchesAtStart;
        private static int s_searchesAtStart; private static double s_workerMsAtStart; // 0.100.8
        private static float s_until, s_started;
        private static int s_frameNo = -1, s_frames;
        private static long s_frameStart, s_worstFrame, s_allFrames;

        public static bool On => s_on;

        // 0.120.1: why villagers were dressed again: asked to, pack gear changed, something worn left the pack, the 10 s check.
        private static readonly int[] s_redress = new int[4];
        public static void Redressed(int why) { if (s_on && why >= 0 && why < 4) s_redress[why]++; }

        // 0.98.2: each villager's own time (updates and brain), to find one that costs far more than the rest.
        private static readonly Dictionary<Villager, long> s_byVillager = new Dictionary<Villager, long>();
        // 0.100.4: the longest single job run, and whose it was (what a stutter comes from).
        private static long s_worstRun;
        private static string s_worstRunWho = "";

        // 0.124.4: the slowest named step inside the current job run, so the longest run says what it was spent on.
        private static long s_stepWorst;
        private static string s_stepName = "";
        public static void RunStart() { s_stepWorst = 0L; s_stepName = ""; }
        /// <summary>A named step inside a job run, from t0 (Begin()) to now.</summary>
        public static void Step(string name, long t0)
        {
            if (!s_on || t0 == 0L || !InJobRun) return;
            long d = Stopwatch.GetTimestamp() - t0;
            if (d > s_stepWorst) { s_stepWorst = d; s_stepName = name; }
        }

        /// <summary>A whole job run just measured: kept when it's the longest yet.</summary>
        public static void JobRun(Villager v, long t0, int gcBefore, string layer)
        {
            if (!s_on || t0 == 0L || v == null) return;
            long d = Stopwatch.GetTimestamp() - t0;
            if (d <= s_worstRun) return;
            s_worstRun = d;
            // 0.100.5: what it was doing then (not at the end of the measuring), and whether the game's memory clean-up
            // ran inside it: that pause lands in whatever code happens to be running, ours or not.
            bool gc = System.GC.CollectionCount(0) != gcBefore;
            s_worstRunWho = $"{v.FullName} ({Villager.JobName(v.Job)}, {layer}, \"{v.Status}\")"
                            + (s_stepWorst > 0L ? $"; its slowest step: {s_stepName}, {Ms(s_stepWorst):0.0} ms" : "; no named step in it")
                            + (gc ? "; a memory clean-up (the whole game's) ran during it, so most of that is the clean-up's pause" : "");
        }

        // 0.102.0: the longest single settlement refresh, and what it read (the trader's 84 ms run in 0.100.4 is thought to be one).
        private static long s_worstRefresh;
        private static string s_worstRefreshWhat = "";

        /// <summary>0.102.0: true while a villager's job run is running (set by the brain).</summary>
        public static bool InJobRun;

        /// <summary>0.102.0: a whole settlement refresh just measured: kept when it's the longest yet.</summary>
        public static void RefreshRun(long t0, Vector3 center, int pieces, int measured)
        {
            if (!s_on || t0 == 0L) return;
            long d = Stopwatch.GetTimestamp() - t0;
            if (d <= s_worstRefresh) return;
            s_worstRefresh = d;
            s_worstRefreshWhat = $"settlement at {center.x:0} {center.z:0}, {pieces} pieces, {measured} measured for size" +
                                 (InJobRun ? ", paid by a villager's job run" : "");
        }

        /// <summary>The memory clean-up count, for JobRun (0 when not measuring).</summary>
        public static int GcNow() => s_on ? System.GC.CollectionCount(0) : 0;
        private static int s_gcAtStart;

        /// <summary>End, and the time counts toward this villager too.</summary>
        public static void End(Slot slot, long t0, Villager v)
        {
            if (!s_on || t0 == 0L) return;
            long before = s_total[(int)slot];
            End(slot, t0);
            if (v == null) return;
            s_byVillager.TryGetValue(v, out long had);
            s_byVillager[v] = had + (s_total[(int)slot] - before);
        }

        public static long Begin() => s_on ? Stopwatch.GetTimestamp() : 0L;

        public static void End(Slot slot, long t0)
        {
            if (!s_on || t0 == 0L) return;
            Roll();
            long d = Stopwatch.GetTimestamp() - t0;
            int i = (int)slot;
            s_total[i] += d;
            s_frame[i] += d;
            s_calls[i]++;
        }

        public static void Start(float seconds)
        {
            for (int i = 0; i < N; i++) { s_total[i] = 0; s_frame[i] = 0; s_worst[i] = 0; s_calls[i] = 0; }
            s_frames = 0;
            s_worstFrame = 0;
            s_worstRun = 0;
            s_worstRunWho = "";
            s_worstRefresh = 0; s_worstRefreshWhat = ""; // 0.102.0
            VillageClock.ResetCounts(); // 0.104.0
            s_allFrames = 0;
            s_frameNo = Time.frameCount;
            s_frameStart = Stopwatch.GetTimestamp();
            s_started = Time.realtimeSinceStartup;
            s_until = s_started + Mathf.Clamp(seconds, 5f, 600f);
            s_on = true;
            s_byVillager.Clear();
            s_gcAtStart = System.GC.CollectionCount(0);
            System.Array.Clear(s_redress, 0, s_redress.Length); // 0.120.1
            s_mapsAtStart = SettlementMap.AllBuilds;
            s_searchesAtStart = SettlementMap.SearchesAnswered; s_workerMsAtStart = SettlementMap.WorkerMs; // 0.100.8
            s_patchesAtStart = SettlementMap.AllPatches;
        }

        /// <summary>Called every frame from the plugin.</summary>
        public static void Tick()
        {
            if (!s_on) return;
            Roll();
            if (Time.realtimeSinceStartup >= s_until) Report();
        }

        private static void Roll()
        {
            if (Time.frameCount == s_frameNo) return;
            long now = Stopwatch.GetTimestamp();
            long whole = now - s_frameStart;
            s_allFrames += whole;
            if (whole > s_worstFrame) s_worstFrame = whole;
            s_frameStart = now;
            for (int i = 0; i < N; i++)
            {
                if (s_frame[i] > s_worst[i]) s_worst[i] = s_frame[i];
                s_frame[i] = 0;
            }
            s_frames++;
            s_frameNo = Time.frameCount;
        }

        private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        private static void Report()
        {
            s_on = false;
            float secs = Mathf.Max(0.01f, Time.realtimeSinceStartup - s_started);
            int frames = Mathf.Max(1, s_frames);
            int run = 0, follow = 0, fighting = 0, far = 0;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsRunHere) continue;
                run++;
                if (v.CurrentMode == Villager.Mode.Follow) follow++;
                if (v.m_combat != null && v.m_combat.Engaged) fighting++;
                if (v.m_brain != null && v.m_brain.Far) far++;
            }
            var sb = new StringBuilder();
            sb.AppendLine($"Villagers load, {secs:0} s, PerformanceMode {Perf.Now}: {frames} frames, {frames / secs:0} fps on average, " +
                          $"frame time {Ms(s_allFrames) / frames:0.00} ms on average, {Ms(s_worstFrame):0.0} ms at worst");
            sb.AppendLine($"Villagers run by this PC at the end: {run} ({follow} following, {fighting} fighting, {far} far from players)");
            sb.AppendLine($"Settlement maps built whole while measuring: {SettlementMap.AllBuilds - s_mapsAtStart} (the last took {SettlementMap.LastAnySeconds:0.0} s); mended where something was built: {SettlementMap.AllPatches - s_patchesAtStart}");
            sb.AppendLine($"Settlement-map searches on their own thread (not in the frame times above): {SettlementMap.SearchesAnswered - s_searchesAtStart}, {SettlementMap.WorkerMs - s_workerMsAtStart:0} ms in all");
            sb.AppendLine(string.Format("{0,-62} {1,10} {2,10} {3,10}", "System", "ms/frame", "worst ms", "runs/s"));
            for (int i = 0; i < N; i++)
                sb.AppendLine(string.Format("{0,-62} {1,10:0.000} {2,10:0.00} {3,10:0}", s_names[i], Ms(s_total[i]) / frames, Ms(s_worst[i]), s_calls[i] / secs));
            // 0.98.2: memory clean-ups (each one a short pause for the whole game, from every mod's throwaway objects)
            int gc = System.GC.CollectionCount(0) - s_gcAtStart;
            sb.AppendLine($"Memory clean-ups (the whole game, every mod): {gc}, one every {(gc > 0 ? secs / gc : secs):0.0} s");
            int redress = s_redress[0] + s_redress[1] + s_redress[2] + s_redress[3]; // 0.120.1
            sb.AppendLine($"Dressed again: {redress} times ({redress / secs:0.0}/s): asked to {s_redress[0]}, pack gear changed {s_redress[1]}, " +
                          $"something worn left the pack {s_redress[2]}, the 10 s check {s_redress[3]}; packs read again since the game started: {PackReload.Rereads}");
            if (SettlementMap.WorstStepMs > 0.0) sb.AppendLine($"Longest settlement-map step since the game started: {SettlementMap.WorstStepMs:0.0} ms ({SettlementMap.WorstStepWhat})"); // 0.124.4 test
            Villager worst = null; long worstT = 0, sum = 0;
            foreach (KeyValuePair<Villager, long> kv in s_byVillager)
            {
                sum += kv.Value;
                if (kv.Key != null && kv.Value > worstT) { worst = kv.Key; worstT = kv.Value; }
            }
            if (worst != null && s_byVillager.Count > 1)
                sb.AppendLine($"Costliest villager: {worst.FullName} ({Villager.JobName(worst.Job)}, {worst.CurrentMode}, \"{worst.Status}\"): " +
                              $"{Ms(worstT) / frames:0.000} ms/frame, {100.0 * worstT / System.Math.Max(1L, sum):0}% of all villagers' time; the average is {Ms(sum) / frames / s_byVillager.Count:0.000}");
            if (s_worstRun > 0L) sb.AppendLine($"Longest single job run: {Ms(s_worstRun):0.0} ms, {s_worstRunWho}"); // 0.100.4
            if (s_worstRefresh > 0L) sb.AppendLine($"Longest settlement refresh: {Ms(s_worstRefresh):0.0} ms, {s_worstRefreshWhat}"); // 0.102.0
            string clock = VillageClock.Report(System.Math.Max(1, s_frames)); // 0.104.0
            if (clock.Length > 0) sb.AppendLine(clock);
            s_byVillager.Clear();
            string text = sb.ToString().TrimEnd();
            Plugin.Log.LogInfo(text);
            ReportFile.Append(text); // 0.124.4 test: kept across game starts
            if (Console.instance != null) foreach (string line in text.Split('\n')) Console.instance.Print(line.TrimEnd());
            if (Player.m_localPlayer != null) Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, "Villagers: load measured, the table is in the log (F5 console too)");
        }
    }

    internal class PerfCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "villager_perf";
        public override string Help => "Measures how much time villagers take on this PC for N seconds (default 30), then writes a table to the log and console.";

        public override void Run(string[] args)
        {
            float secs = 30f;
            if (args.Length > 0 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s)) secs = s;
            secs = Mathf.Clamp(secs, 5f, 600f);
            PerfMeter.Start(secs);
            Console.instance?.Print($"Measuring villager load for {secs:0} s (PerformanceMode {Perf.Now}). Play as usual; the table goes to the log and here.");
        }
    }
}
