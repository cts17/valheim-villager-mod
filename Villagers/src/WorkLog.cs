using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// What a villager has done since you hired them, for the villager panel.
    ///
    /// Counts are kept in memory on the PC that runs the villager and written to the villager every 10 s, as one
    /// string ("key=count;..."). Keys: "s:Prefab" stored in a chest, "c:Prefab" made, "e:Prefab" eaten, and "#kill",
    /// "#fixed" (buildings repaired), "#coins" (coins earned trading), "#worksec" (seconds
    /// at work). The log comes back with them after they die. At most 60 keys: the smallest go first.
    /// </summary>
    internal static class WorkLog
    {
        internal const string K = "vlg_worklog";
        internal const string Rpc = "VLG_Log";
        private const int MaxKeys = 60;

        private static readonly Dictionary<ZDOID, Dictionary<string, long>> s_pending = new Dictionary<ZDOID, Dictionary<string, long>>();

        /// <summary>On the PC that runs the villager.</summary>
        public static void Add(Villager v, string key, long n)
        {
            if (v == null || !v.IsRunHere || n <= 0 || string.IsNullOrEmpty(key)) return;
            ZDOID id = v.Zdo.m_uid;
            if (!s_pending.TryGetValue(id, out var d)) s_pending[id] = d = new Dictionary<string, long>();
            d.TryGetValue(key, out long c);
            d[key] = c + n;
            Reactions.Worked(v, key);
        }

        public static void Stored(Villager v, string prefab, int n) => Add(v, "s:" + prefab, n);

        /// <summary>From any PC (a kill seen on another player's PC): sent to whoever runs the villager.</summary>
        public static void AddRemote(Villager v, string key, int n)
        {
            if (v == null || !v.IsValid) return;
            if (v.IsRunHere) Add(v, key, n);
            else v.SendLog(key, n);
        }

        /// <summary>Writes what's waiting. Every 10 s from the villager's slow tick.</summary>
        public static void Flush(Villager v)
        {
            if (v == null || !v.IsRunHere) return;
            ZDOID id = v.Zdo.m_uid;
            if (!s_pending.TryGetValue(id, out var d) || d.Count == 0) return;
            Dictionary<string, long> all = Parse(v.Zdo.GetString(K, ""));
            foreach (var kv in d) { all.TryGetValue(kv.Key, out long c); all[kv.Key] = c + kv.Value; }
            d.Clear();
            v.Zdo.Set(K, Write(all));
        }

        /// <summary>Saved counts plus what this PC hasn't written yet.</summary>
        /// <summary>One count from the log.</summary>
        public static long Count(Villager v, string key) => Read(v).TryGetValue(key, out long n) ? n : 0L;

        public static Dictionary<string, long> Read(Villager v)
        {
            if (v == null || !v.IsValid) return new Dictionary<string, long>();
            Dictionary<string, long> all = Parse(v.Zdo.GetString(K, ""));
            if (s_pending.TryGetValue(v.Zdo.m_uid, out var d))
                foreach (var kv in d) { all.TryGetValue(kv.Key, out long c); all[kv.Key] = c + kv.Value; }
            return all;
        }

        public static void ResetWorld() => s_pending.Clear();

        internal static Dictionary<string, long> Parse(string s)
        {
            var d = new Dictionary<string, long>();
            if (string.IsNullOrEmpty(s)) return d;
            foreach (string part in s.Split(';'))
            {
                int eq = part.LastIndexOf('=');
                if (eq <= 0) continue;
                if (long.TryParse(part.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long n))
                    d[part.Substring(0, eq)] = n;
            }
            return d;
        }

        private static string Write(Dictionary<string, long> d)
        {
            IEnumerable<KeyValuePair<string, long>> keep = d;
            if (d.Count > MaxKeys)
                keep = d.OrderByDescending(kv => kv.Key.StartsWith("#")).ThenByDescending(kv => kv.Value).Take(MaxKeys);
            var sb = new StringBuilder();
            foreach (var kv in keep)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(kv.Key.Replace(";", "").Replace("|", "")).Append('=').Append(kv.Value.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>The items under one prefix ("s:", "c:" or "e:"), biggest first.</summary>
        public static List<KeyValuePair<string, long>> Items(Dictionary<string, long> log, string prefix, int max)
        {
            return log.Where(kv => kv.Key.StartsWith(prefix))
                .Select(kv => new KeyValuePair<string, long>(kv.Key.Substring(prefix.Length), kv.Value))
                .OrderByDescending(kv => kv.Value).Take(max).ToList();
        }

        public static long Count(Dictionary<string, long> log, string key) => log.TryGetValue(key, out long n) ? n : 0L;

        /// <summary>Kills by a villager, counted on the PC that runs the creature that died.</summary>
        [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        private static class Character_OnDeath_Patch
        {
            private static void Prefix(Character __instance)
            {
                try
                {
                    if (__instance == null) return;
                    if (__instance.IsBoss()) Reactions.BossFell(__instance);
                    if (__instance.m_lastHit == null || Raider.Is(__instance)) return; // the battle test counts for nothing
                    Character attacker = __instance.m_lastHit.GetAttacker();
                    Villager v = attacker ? attacker.GetComponent<Villager>() : null;
                    if (v == null || v == __instance.GetComponent<Villager>()) return;
                    AddRemote(v, "#kill", 1);
                    Reactions.Killed(v, __instance);
                }
                catch (Exception e) { VLog.Once("worklog-kill", "couldn't count a villager's kill: " + e.Message); }
            }
        }
    }
}
