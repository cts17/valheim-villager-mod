using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: how long each creature's attack takes from the moment a villager sees it start to the moment it lands,
    /// learned from the swings villagers watch (by creature and attack animation), and kept in
    /// BepInEx/VillagersSwingTimes.txt so it isn't learned again every game. A villager that knows a swing raises a
    /// parrying shield just before it lands; the less skilled, the further off its timing.
    /// </summary>
    internal static class SwingTimes
    {
        private class Entry { public float Seconds; public int Count; }

        private static readonly Dictionary<string, Entry> s_all = new Dictionary<string, Entry>();
        private static bool s_loaded, s_dirty;
        private static float s_saveAt;

        /// <summary>How many times a swing has to be seen before it counts as known.</summary>
        public const int KnownAfter = 3;

        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersSwingTimes.txt");

        /// <summary>The key of the attack a creature is making now, or null.</summary>
        public static string KeyOf(Character c)
        {
            if (!(c is Humanoid h)) return null;
            Attack a;
            try { a = h.m_currentAttack; } catch { return null; }
            if (a == null) return null;
            return Utils.GetPrefabName(c.gameObject) + "/" + (a.m_attackAnimation ?? "");
        }

        public static void Learn(string key, float seconds)
        {
            if (string.IsNullOrEmpty(key) || seconds < 0.05f || seconds > 3f) return;
            Load();
            if (!s_all.TryGetValue(key, out Entry e)) { e = new Entry { Seconds = seconds }; s_all[key] = e; }
            else e.Seconds = Mathf.Lerp(e.Seconds, seconds, e.Count < 5 ? 0.5f : 0.2f);
            e.Count++;
            s_dirty = true;
            if (Time.time >= s_saveAt) Save();
        }

        /// <summary>The learned time for this attack, when it has been seen often enough.</summary>
        public static bool Known(string key, out float seconds)
        {
            seconds = 0f;
            if (string.IsNullOrEmpty(key)) return false;
            Load();
            if (!s_all.TryGetValue(key, out Entry e) || e.Count < KnownAfter) return false;
            seconds = e.Seconds;
            return true;
        }

        public static int Count { get { Load(); return s_all.Count; } }

        private static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    string[] f = line.Split('\t');
                    if (f.Length < 3) continue;
                    if (!float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) continue;
                    if (!int.TryParse(f[2], out int n)) continue;
                    s_all[f[0]] = new Entry { Seconds = s, Count = n };
                }
            }
            catch (Exception e) { VLog.Once("swingtimes-load", "Villagers: couldn't read VillagersSwingTimes.txt: " + e.Message); }
        }

        /// <summary>Written at most once a minute, and when a fight ends.</summary>
        public static void Save()
        {
            if (!s_dirty) return;
            s_dirty = false;
            s_saveAt = Time.time + 60f;
            try
            {
                var lines = new List<string> { "# Villagers: learned attack timings (creature/attack, seconds from seen to landed, times seen)" };
                foreach (KeyValuePair<string, Entry> kv in s_all)
                    lines.Add(kv.Key + "\t" + kv.Value.Seconds.ToString("0.000", CultureInfo.InvariantCulture) + "\t" + kv.Value.Count);
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception e) { VLog.Once("swingtimes-save", "Villagers: couldn't write VillagersSwingTimes.txt: " + e.Message); }
        }
    }
}
