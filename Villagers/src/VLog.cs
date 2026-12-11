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
        public static void Job(Villager v, string topic, string message, float every = 0f)
        {
            if (!On || v == null) return;
            string key = v.GetInstanceID() + "|" + topic;
            if (every > 0f && s_last.TryGetValue(key, out float last) && Time.time - last < every) return;
            s_last[key] = Time.time;
            Plugin.Log.LogInfo($"[{v.VName}, {Villager.JobName(v.Job)}] {message}");
        }
    }
}
