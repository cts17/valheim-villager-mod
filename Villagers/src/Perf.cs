using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// PerformanceMode. One setting for how much of this PC's time villagers may use, read by each system:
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

        /// <summary>Seconds between a villager's decisions with a player nearby. Followers decide more often than the rest.</summary>
        public static float ThinkNear(Villager v)
        {
            bool follow = v.CurrentMode == Villager.Mode.Follow;
            switch (Now)
            {
                // followers quicker (Balanced 0.3 s), so they notice an enemy sooner
                case Mode.High: return follow ? 0.2f : 0.5f;
                case Mode.Low: return follow ? 0.4f : 1f;
                default: return follow ? 0.3f : 0.7f; // workers 0.7 s
            }
        }

        /// <summary>Seconds between decisions with no player within 60 m. Balanced 1 s.</summary>
        public static float ThinkFar => High ? 0.5f : Low ? 2f : 1f;

        /// <summary>
        /// How often the everyday layers (work, needs, routine, idle) run: the job's own logic. Between runs the
        /// villager keeps walking to where the last run sent them. Working at something (swinging at a tree or rock) runs
        /// at the near rate wherever they are, so nothing gets done slower.
        /// </summary>
        public static float WorkNear => High ? 0.25f : Low ? 0.75f : 0.5f;   // Balanced at 0.5 s, like Vikings for Hire's workers
        public static float WorkFar => High ? 1f : Low ? 2.5f : 2f;
        /// <summary>The rate while working at something (swinging, chasing): wherever the villager is.</summary>
        public static float WorkHurry => High ? 0.2f : Low ? 0.4f : 0.3f;
        /// <summary>A worker who found nothing to do runs again only after this long (or when there's new work).</summary>
        public static float IdleRetry => (High ? 3f : Low ? 5f : 4f) * Random.Range(0.85f, 1.15f);
        /// <summary>How often a walking villager is steered between job runs (the game keeps them walking meanwhile).</summary>
        public const float SteerEvery = 0.1f;

        /// <summary>High: a villager far from players still fights with its own combat while an enemy is this close.</summary>
        public const float FarFightRange = 30f;

        /// <summary>Seconds until a villager's next combat decision (a random time in this range).</summary>
        public static float CombatDecideMin => High ? 0.25f : Low ? 1f : 0.5f;
        public static float CombatDecideMax => High ? 0.6f : Low ? 2f : 1.5f;
        /// <summary>How often a villager already fighting decides again (whom, which stance, retreat).</summary>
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
        public static float ThreatRefresh => High ? 0.2f : Low ? 1f : 0.3f; // Balanced 0.3 s, so enemies are seen sooner

        /// <summary>Seconds before a path is planned again anyway.</summary>
        public static float Repath => Low ? 3f : 2f;
        /// <summary>The soonest a path is planned again when its goal moved over a metre, or the villager drifted 6 m off it.</summary>
        public static float RepathMoving => High ? 0.5f : Low ? 2f : 1f;

        /// <summary>Milliseconds of each frame for path searches, and for building settlement maps.</summary>
        public static double PathMs => Mathf.Max(0.1f, VillagerConfig.PathMsPerFrame.Value) * (High ? 2.0 : Low ? 0.5 : 1.0);
        public static double MapMs => Mathf.Max(0.1f, VillagerConfig.MapMsPerFrame.Value) * (High ? 2.0 : Low ? 0.5 : 1.0);

        /// <summary>How long one area scan is shared by every villager looking at the same spot.</summary>
        public static float ScanShareSeconds => High ? 1f : Low ? 4f : 2f;

        /// <summary>
        /// A wait after a search found nothing (or between looks), scaled: High waits less, Low more.
        /// With 20% either way at random, so villagers that started together don't all search on the same frame.
        /// </summary>
        public static float Wait(float seconds) => (High ? seconds * 0.6f : Low ? seconds * 1.5f : seconds) * Random.Range(0.8f, 1.2f);

        /// <summary>High: after finishing a task, look for the next one at once instead of at the next timed look.</summary>
        public static bool NextTaskAtOnce => High;
    }
}
