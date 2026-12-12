using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// One gate for every path search the village makes (phase 2).
    ///
    /// - Only a few new searches run per frame across all villagers run by this game (config PathSearchesPerFrame).
    /// - The same trip from about the same spot reuses an answer from the last few seconds.
    /// - A villager over the limit is told to wait a frame, never given a false "no path".
    ///
    /// Our own code, written from the idea in Fire's Companions (Fires Unified Core, MIT, (c) 2025 fire-VA).
    /// Its source wasn't reachable when this was written, so nothing is copied from it.
    /// </summary>
    internal static class PathBudget
    {
        public enum Result { Found, NoPath, Wait }

        private struct Entry
        {
            public float Time;
            public bool Ok;
            public List<Vector3> Path;
        }

        private static readonly Dictionary<string, Entry> s_cache = new Dictionary<string, Entry>();
        private static int s_frame = -1;
        private static int s_used;
        private static float s_nextSweep;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_cache.Clear();
            s_nextSweep = 0f;
        }


        /// <summary>Searches made and cache hits since start, for villager_debug.</summary>
        public static int Searches, Hits, Waits;

        private const float CacheSeconds = 3f;

        public static Result Get(Vector3 from, Vector3 to, Pathfinding.AgentType agent, List<Vector3> into)
        {
            into.Clear();
            string key = Key(from, to, agent);
            float now = Time.time;

            if (s_cache.TryGetValue(key, out Entry e) && now - e.Time < CacheSeconds)
            {
                Hits++;
                if (!e.Ok) return Result.NoPath;
                into.AddRange(e.Path);
                return Result.Found;
            }

            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_used = 0; }
            if (s_used >= Perf.PathsPerFrame) // 0.63.0
            {
                Waits++;
                return Result.Wait;
            }
            s_used++;
            Searches++;

            var path = new List<Vector3>();
            long t0 = PerfMeter.Begin();
            bool ok = Pathfinding.instance != null && Pathfinding.instance.GetPath(from, to, path, agent, false, true, false);
            PerfMeter.End(PerfMeter.Slot.Paths, t0);
            ok = ok && path.Count > 0;
            s_cache[key] = new Entry { Time = now, Ok = ok, Path = path };
            Sweep(now);

            if (!ok) return Result.NoPath;
            into.AddRange(path);
            return Result.Found;
        }

        /// <summary>Forget answers near a spot, for example when a villager got stuck on a route.</summary>
        public static void Forget(Vector3 from, Vector3 to, Pathfinding.AgentType agent)
        {
            s_cache.Remove(Key(from, to, agent));
        }

        private static string Key(Vector3 from, Vector3 to, Pathfinding.AgentType agent)
        {
            // Start rounded to 2 m, goal to 1 m: "the same trip from about the same spot".
            return $"{(int)agent}:{Mathf.RoundToInt(from.x / 2f)},{Mathf.RoundToInt(from.y / 2f)},{Mathf.RoundToInt(from.z / 2f)}:" +
                   $"{Mathf.RoundToInt(to.x)},{Mathf.RoundToInt(to.y)},{Mathf.RoundToInt(to.z)}";
        }

        private static void Sweep(float now)
        {
            if (now < s_nextSweep) return;
            s_nextSweep = now + 10f;
            var old = new List<string>();
            foreach (var kv in s_cache) if (now - kv.Value.Time > CacheSeconds) old.Add(kv.Key);
            foreach (string k in old) s_cache.Remove(k);
        }
    }
}
