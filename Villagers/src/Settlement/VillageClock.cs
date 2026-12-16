using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.104.0: the settlement-wide work the plugin does every frame, in one list instead of a row of calls in
    /// Plugin.Update. Each task is run in its own try/catch (one that throws no longer stops the ones after it), its time
    /// is added up for villager_perf, and the ones marked deferrable (strangers moving in, the saga, emotes, chatter,
    /// omens, walking through tames) wait for the next frame when this frame's tasks have already used their share.
    /// A deferrable task is never kept waiting more than MaxLate frames in a row. Each task still keeps its own timers:
    /// the clock only decides in which frame it is asked.
    /// </summary>
    internal static class VillageClock
    {
        internal sealed class ClockTask
        {
            public string Name;
            public Action Run;
            public bool Deferrable;
            public int Late;      // frames in a row it waited
            public long Ticks;    // time spent while measuring
            public int Deferred;  // frames it waited while measuring
        }

        private const int MaxLate = 10;
        private static readonly List<ClockTask> s_tasks = new List<ClockTask>();
        private static int s_nextDeferrable;
        public static int Errors;

        /// <summary>This frame's share for the clock's tasks, by performance mode (the map's own budget counts in it).</summary>
        private static double BudgetMs => Perf.MapMs + (Perf.High ? 2.0 : Perf.Low ? 0.5 : 1.0);

        public static void Add(string name, Action run, bool deferrable = false) =>
            s_tasks.Add(new ClockTask { Name = name, Run = run, Deferrable = deferrable });

        /// <summary>Called every frame from the plugin. Fixed tasks first, in the order added; then the deferrable ones,
        /// starting where the last frame stopped, while time is left.</summary>
        public static void Tick()
        {
            long start = Stopwatch.GetTimestamp();
            long budget = (long)(BudgetMs * Stopwatch.Frequency / 1000.0);
            int n = s_tasks.Count;
            for (int i = 0; i < n; i++)
                if (!s_tasks[i].Deferrable) RunOne(s_tasks[i]);
            int first = s_nextDeferrable;
            bool stopped = false;
            for (int k = 0; k < n; k++)
            {
                int i = (first + k) % n;
                ClockTask t = s_tasks[i];
                if (!t.Deferrable) continue;
                if (stopped || (Stopwatch.GetTimestamp() - start > budget && t.Late < MaxLate))
                {
                    if (!stopped) s_nextDeferrable = i; // start here next frame
                    stopped = true;
                    if (t.Late >= MaxLate) { RunOne(t); continue; }
                    t.Late++;
                    if (PerfMeter.On) t.Deferred++;
                    continue;
                }
                RunOne(t);
            }
        }

        private static void RunOne(ClockTask t)
        {
            t.Late = 0;
            long t0 = PerfMeter.On ? Stopwatch.GetTimestamp() : 0L;
            try { t.Run(); }
            catch (Exception e)
            {
                Errors++;
                VLog.Once("clock-" + t.Name, $"Villagers: {t.Name} failed this frame: {e.Message}");
            }
            if (t0 != 0L) t.Ticks += Stopwatch.GetTimestamp() - t0;
        }

        /// <summary>For villager_perf: the tasks that took time or waited, longest first.</summary>
        public static string Report(int frames)
        {
            if (s_tasks.Count == 0 || frames <= 0) return "";
            var lines = new List<string>();
            var order = new List<ClockTask>(s_tasks);
            order.Sort((a, b) => b.Ticks.CompareTo(a.Ticks));
            foreach (ClockTask t in order)
            {
                if (t.Ticks == 0L && t.Deferred == 0) continue;
                double ms = t.Ticks * 1000.0 / Stopwatch.Frequency;
                lines.Add($"{t.Name} {ms / frames:0.000} ms/frame" + (t.Deferred > 0 ? $" (waited {t.Deferred} frames)" : ""));
            }
            return lines.Count == 0 ? "" : "Frame tasks: " + string.Join(", ", lines);
        }

        /// <summary>Measuring starts again (villager_perf).</summary>
        public static void ResetCounts()
        {
            foreach (ClockTask t in s_tasks) { t.Ticks = 0L; t.Deferred = 0; }
        }
    }
}
