using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// How long each creature's attack takes from the moment a villager sees it start to the moment it lands,
    /// learned from the swings villagers watch (by creature and attack animation), and kept in
    /// BepInEx/VillagersSwingTimes.txt so it isn't learned again every game. A villager that knows a swing raises a
    /// parrying shield just before it lands; the less skilled, the further off its timing.
    ///
    /// Each attack also keeps the biggest hit it has thrown at a villager (before blocks and armor, as a no-star
    /// creature's), so a villager knows what the Elder's stomp can do before it takes one, and works out what it would do
    /// through its own armor (RetreatRules).
    /// </summary>
    internal static class SwingTimes
    {
        private class Entry { public float Seconds; public int Count; public float Biggest; public int Hits; }

        private static readonly Dictionary<string, Entry> s_all = new Dictionary<string, Entry>();
        // per creature (prefab): the biggest hit any of its known attacks lands, as a no-star creature's
        private static readonly Dictionary<string, float> s_biggestBy = new Dictionary<string, float>();
        private static bool s_biggestStale = true;
        private static bool s_loaded, s_dirty;
        private static float s_saveAt;

        /// <summary>How many times a swing has to be seen before it counts as known.</summary>
        public const int KnownAfter = 3;

        private const string FormatMark = "(format 2)";

        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersSwingTimes.txt");

        /// <summary>The key of the attack a creature is making now, or null.</summary>
        public static string KeyOf(Character c)
        {
            if (!(c is Humanoid h)) return null;
            Attack a;
            try { a = h.m_currentAttack; } catch { return null; }
            if (a == null) return null;
            return PrefabOf(c) + "/" + (a.m_attackAnimation ?? "");
        }

        public static void Learn(string key, float seconds)
        {
            if (string.IsNullOrEmpty(key) || seconds < 0.05f || seconds > 3f) return;
            Load();
            if (!s_all.TryGetValue(key, out Entry e)) { e = new Entry { Seconds = seconds }; s_all[key] = e; }
            else if (e.Count == 0) e.Seconds = seconds; // known so far only from its hits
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

        /// <summary>A creature's attack hit a villager for this much, before blocks, resistances and armor.</summary>
        public static void LearnHit(Character attacker, float damage)
        {
            string key = KeyOf(attacker);
            if (key == null || damage <= 0f) return;
            Load();
            float baseHit = RetreatRules.BaseHit(damage, attacker.GetLevel());
            if (!s_all.TryGetValue(key, out Entry e)) { e = new Entry(); s_all[key] = e; }
            e.Hits++;
            if (baseHit > e.Biggest) { e.Biggest = baseHit; s_biggestStale = true; }
            else if (e.Hits == RetreatRules.HitsToKnow) s_biggestStale = true;
            s_dirty = true;
        }

        /// <summary>The biggest hit this creature has thrown at a villager with any attack seen often enough (before armor,
        /// scaled to its stars), or 0.</summary>
        public static float BiggestHit(Character c)
        {
            if (c == null) return 0f;
            Load();
            if (s_biggestStale) RebuildBiggest();
            return s_biggestBy.TryGetValue(PrefabOf(c), out float b)
                ? b * RetreatRules.LevelFactor(c.GetLevel()) : 0f;
        }

        private static void RebuildBiggest()
        {
            s_biggestStale = false;
            s_biggestBy.Clear();
            foreach (KeyValuePair<string, Entry> kv in s_all)
            {
                if (kv.Value.Hits < RetreatRules.HitsToKnow || kv.Value.Biggest <= 0f) continue;
                int slash = kv.Key.IndexOf('/');
                string prefab = slash < 0 ? kv.Key : kv.Key.Substring(0, slash);
                if (!s_biggestBy.TryGetValue(prefab, out float had) || kv.Value.Biggest > had) s_biggestBy[prefab] = kv.Value.Biggest;
            }
        }

        // each creature's prefab name, worked out once (Utils.GetPrefabName makes a new string each call, and decisions
        // ask for every enemy close by)
        private static readonly Dictionary<Character, string> s_prefabOf = new Dictionary<Character, string>();

        private static string PrefabOf(Character c)
        {
            if (s_prefabOf.TryGetValue(c, out string name)) return name;
            if (s_prefabOf.Count > 256) s_prefabOf.Clear(); // creatures come and go: start over now and then
            name = Utils.GetPrefabName(c.gameObject);
            s_prefabOf[c] = name;
            return name;
        }

        /// <summary>
        /// The part of a hit that can hurt a character: blunt, slash, pierce, fire, frost, lightning, poison and spirit.
        /// Not chop or pickaxe (a boss stomp carries thousands of those to flatten trees and rocks, but they never reach
        /// anyone), and not the game's damage to non-players.
        /// </summary>
        public static float CharacterDamage(HitData hit)
        {
            HitData.DamageTypes d = hit.m_damage;
            return d.m_blunt + d.m_slash + d.m_pierce + d.m_fire + d.m_frost + d.m_lightning + d.m_poison + d.m_spirit;
        }

        public static int Count { get { Load(); return s_all.Count; } }

        private static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                string[] all = File.ReadAllLines(FilePath);
                // biggest hits count only from a file that measured them without chop and pickaxe damage (format 2); the
                // first files to carry them counted a boss stomp's tree-flattening damage as a hit on a villager
                bool hitsGood = all.Length > 0 && all[0].Contains(FormatMark);
                foreach (string line in all)
                {
                    string[] f = line.Split('\t');
                    if (f.Length < 3) continue;
                    if (!float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) continue;
                    if (!int.TryParse(f[2], out int n)) continue;
                    Entry e = new Entry { Seconds = s, Count = n };
                    // biggest hit and hits, when there (files from before have three columns)
                    if (hitsGood && f.Length >= 5 && float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float big)
                        && int.TryParse(f[4], out int hits)) { e.Biggest = big; e.Hits = hits; }
                    s_all[f[0]] = e;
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
                var lines = new List<string> { "# Villagers: learned attacks " + FormatMark + " (creature/attack, seconds from seen to landed, times seen, biggest hit on a villager before armor as a no-star creature's, hits)" };
                foreach (KeyValuePair<string, Entry> kv in s_all)
                    lines.Add(kv.Key + "\t" + kv.Value.Seconds.ToString("0.000", CultureInfo.InvariantCulture) + "\t" + kv.Value.Count
                              + "\t" + kv.Value.Biggest.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + kv.Value.Hits);
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception e) { VLog.Once("swingtimes-save", "Villagers: couldn't write VillagersSwingTimes.txt: " + e.Message); }
        }
    }
}
