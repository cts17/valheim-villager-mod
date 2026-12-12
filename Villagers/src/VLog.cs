using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Detailed log for working villagers, off unless DetailedLog is on in the config.
    /// Lines look like: [Villagers] [Astrid, Gatherer] going to pick RaspberryBush 6.2 m away
    /// </summary>
    internal static class VLog
    {
        private static readonly Dictionary<string, float> s_last = new Dictionary<string, float>();

        public static bool On => VillagerConfig.DebugLog != null && VillagerConfig.DebugLog.Value;

        /// <summary>
        /// Logs a line for a villager. 'topic' groups lines so a repeating one (same topic, same villager)
        /// is written at most once every 'every' seconds; 0 writes every time.
        /// </summary>
        private static readonly HashSet<string> s_once = new HashSet<string>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_last.Clear();
            s_once.Clear();
        }


        /// <summary>A warning written once per game session, whether or not DetailedLog is on.</summary>
        public static void Once(string key, string message)
        {
            if (s_once.Add(key)) Plugin.Log.LogWarning(message);
        }

        /// <summary>0.15.0: a general line, written only when DetailedLog is on.</summary>
        public static void Info(string message)
        {
            if (On) Plugin.Log.LogInfo(message);
        }

        public static void Job(Villager v, string topic, string message, float every = 0f)
        {
            if (!On || v == null) return;
            string key = v.GetInstanceID() + "|" + topic;
            if (every > 0f && s_last.TryGetValue(key, out float last) && Time.time - last < every) return;
            s_last[key] = Time.time;
            Plugin.Log.LogInfo($"[{v.VName}, {Villager.JobName(v.ActiveJob)}] {message}");
        }
    }
}
