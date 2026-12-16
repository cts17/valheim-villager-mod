using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// One gate for every path search the village makes (phase 2).
    ///
    /// - New searches by all villagers run by this game share a time per frame (0.65.0: PathMsPerFrame; at least one runs).
    /// - 0.65.0: a trip that failed twice, 5 s or more apart, is remembered as impossible for 60 s, or until something is
    ///   built or taken down (BuildWatch). Once isn't enough: the game builds its walking map only where it's asked for,
    ///   so a first search in a new place can fail just because the map there isn't built yet.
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
            public float FirstFail;   // 0.65.0: when this trip first failed (failed again later: remembered for long)
            public bool Long;
            public int Build;         // BuildWatch.Version when it last failed
        }
        private const float FailSeconds = 60f, FailAgainAfter = 5f;
        public static int Remembered; // impossible trips answered from memory, for villager_debug
        private static long s_spent;  // stopwatch ticks spent on searches this frame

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

            bool had = s_cache.TryGetValue(key, out Entry e);
            if (had && now - e.Time < CacheSeconds)
            {
                Hits++;
                if (!e.Ok) return Result.NoPath;
                into.AddRange(e.Path);
                return Result.Found;
            }
            if (had && !e.Ok && e.Long && e.Build == BuildWatch.Version && now - e.Time < FailSeconds)
            {
                Hits++;
                Remembered++;
                return Result.NoPath;
            }

            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_used = 0; s_spent = 0; }
            if (s_used > 0 && s_spent * 1000.0 / System.Diagnostics.Stopwatch.Frequency >= Perf.PathMs) // 0.65.0: by time
            {
                Waits++;
                return Result.Wait;
            }
            s_used++;
            Searches++;

            var path = new List<Vector3>();
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            bool ok = Pathfinding.instance != null && Pathfinding.instance.GetPath(from, to, path, agent, false, true, false);
            long took = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            s_spent += took;
            if (PerfMeter.On) PerfMeter.End(PerfMeter.Slot.Paths, t0);
            ok = ok && path.Count > 0;
            var fresh = new Entry { Time = now, Ok = ok, Path = path, Build = BuildWatch.Version };
            if (!ok)
            {
                bool before = had && !e.Ok && e.FirstFail > 0f && e.Build == BuildWatch.Version;
                fresh.FirstFail = before ? e.FirstFail : now;
                fresh.Long = before && now - e.FirstFail >= FailAgainAfter;
            }
            s_cache[key] = fresh;
            Sweep(now);

            if (!ok) return Result.NoPath;
            into.AddRange(path);
            return Result.Found;
        }

        private static readonly List<string> s_old = new List<string>(); // 0.102.1: reused

        /// <summary>0.67.0: something was built or taken down: found ways may run through it now. Failures stay (BuildWatch).</summary>
        public static void ForgetAll()
        {
            s_old.Clear();
            foreach (var kv in s_cache) if (kv.Value.Ok) s_old.Add(kv.Key);
            foreach (string k in s_old) s_cache.Remove(k);
            s_old.Clear();
        }

        /// <summary>
        /// 0.102.1: something was built or taken down at pos: forget found ways that pass within r of it (on the ground
        /// plan), not every way in the world. Failures stay (BuildWatch).
        /// </summary>
        public static void ForgetNear(Vector3 pos, float r)
        {
            s_old.Clear();
            float r2 = r * r;
            foreach (var kv in s_cache)
            {
                if (!kv.Value.Ok || kv.Value.Path == null) continue;
                List<Vector3> path = kv.Value.Path;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 a = path[i], b = i + 1 < path.Count ? path[i + 1] : a;
                    if (FlatSqrDistance(pos, a, b) < r2) { s_old.Add(kv.Key); break; }
                }
            }
            foreach (string k in s_old) s_cache.Remove(k);
            s_old.Clear();
        }

        /// <summary>Squared distance on the ground plan from p to the segment a-b.</summary>
        private static float FlatSqrDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-4f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
            float dx = p.x - (a.x + abx * t), dz = p.z - (a.z + abz * t);
            return dx * dx + dz * dz;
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
            s_old.Clear(); // 0.102.1: reused list
            foreach (var kv in s_cache)
                if (now - kv.Value.Time > (kv.Value.Ok ? CacheSeconds : FailSeconds)) s_old.Add(kv.Key); // 0.65.0: failures kept longer
            foreach (string k in s_old) s_cache.Remove(k);
            s_old.Clear();
        }
    }
}
