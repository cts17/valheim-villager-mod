using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Villagers
{
    /// <summary>
    /// The settlement-wide work the plugin does every frame, in one list instead of a row of calls in
    /// Plugin.Update. Each task is run in its own try/catch (one that throws doesn't stop the ones after it), and the
    /// ones marked deferrable (strangers moving in, the saga, emotes, chatter,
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
        }

        private const int MaxLate = 10;
        private static readonly List<ClockTask> s_tasks = new List<ClockTask>();
        private static int s_nextDeferrable;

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
                    continue;
                }
                RunOne(t);
            }
        }

        private static void RunOne(ClockTask t)
        {
            t.Late = 0;
            try { t.Run(); }
            catch (Exception e)
            {
                VLog.Once("clock-" + t.Name, $"Villagers: {t.Name} failed this frame: {e.Message}");
            }
        }
    }
}
