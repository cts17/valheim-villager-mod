using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Keeps villagers off Ashlands lava. The game's own lava test is looked up by reflection (a method named
    /// IsLava that takes a position, on ZoneSystem), so this keeps building if the game renames it; if none is found,
    /// nothing counts as lava and villagers behave as before. Results are kept per 1 m square for 10 seconds,
    /// and only Ashlands ground is tested at all.
    /// </summary>
    internal static class Lava
    {
        private static bool s_looked;
        private static MethodInfo s_isLava;
        private static ParameterInfo[] s_params;
        private static readonly Dictionary<Vector2Int, KeyValuePair<float, bool>> s_cache = new Dictionary<Vector2Int, KeyValuePair<float, bool>>();
        private static readonly Vector3[] s_dirs =
        {
            new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1),
            new Vector3(0.7f, 0, 0.7f), new Vector3(-0.7f, 0, 0.7f), new Vector3(0.7f, 0, -0.7f), new Vector3(-0.7f, 0, -0.7f)
        };

        internal static void ResetWorld() => s_cache.Clear();

        private static void Look()
        {
            s_looked = true;
            try
            {
                foreach (MethodInfo m in typeof(ZoneSystem).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != "IsLava" || m.ReturnType != typeof(bool)) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 0) continue;
                    Type first = ps[0].ParameterType;
                    if (first != typeof(Vector3) && first != typeof(Vector3).MakeByRefType()) continue;
                    bool rest = true;
                    for (int i = 1; i < ps.Length; i++) if (!ps[i].HasDefaultValue && !ps[i].ParameterType.IsValueType) rest = false;
                    if (!rest) continue;
                    s_isLava = m;
                    s_params = ps;
                    break;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lava check not found: " + e.Message); }
            if (s_isLava == null) Plugin.Log.LogInfo("No lava test found in this game version; villagers won't avoid lava.");
        }

        /// <summary>True when this spot is lava, and not a bridge or floor above it.</summary>
        public static bool At(Vector3 pos) => Ground(pos) && !FloorOver(pos);

        /// <summary>
        /// A piece to stand on at about this height (1.5 m either way), over 1 m above the lava: a bridge, a platform. Being
        /// high above it isn't enough: a step off the bridge, or off a ledge, is lava. Asked only where the ground is lava.
        /// </summary>
        private static bool FloorOver(Vector3 pos)
        {
            if (!ZoneSystem.instance.GetGroundHeight(pos, out float ground)) return false;
            return Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                   && hit.point.y > ground + 1f;
        }

        /// <summary>The ground here is lava, whatever stands over it (kept per square, so by x and z only).</summary>
        private static bool Ground(Vector3 pos)
        {
            if (!VillagerConfig.AvoidLava.Value || ZoneSystem.instance == null || WorldGenerator.instance == null) return false;
            if (!s_looked) Look();
            if (s_isLava == null) return false;

            var cell = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.z));
            if (s_cache.TryGetValue(cell, out var hit) && Time.time - hit.Key < 10f) return hit.Value;

            bool lava = false;
            if (WorldGenerator.instance.GetBiome(pos) == Heightmap.Biome.AshLands)
            {
                try
                {
                    var args = new object[s_params.Length];
                    args[0] = pos;
                    for (int i = 1; i < s_params.Length; i++)
                        args[i] = s_params[i].HasDefaultValue ? s_params[i].DefaultValue : Activator.CreateInstance(s_params[i].ParameterType);
                    lava = (bool)s_isLava.Invoke(s_isLava.IsStatic ? null : ZoneSystem.instance, args);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Lava check failed, turning it off: " + e.Message);
                    s_isLava = null;
                }
            }
            if (s_cache.Count > 4096) s_cache.Clear();
            s_cache[cell] = new KeyValuePair<float, bool>(Time.time, lava);
            return lava;
        }

        /// <summary>
        /// A goal on lava moves to the nearest firm ground within 8 m, closest to where the villager comes from.
        /// </summary>
        public static Vector3 SafeGoal(Vector3 goal, Vector3 from)
        {
            if (!At(goal)) return goal;
            Vector3 best = goal;
            float bestD = float.MaxValue;
            for (float r = 2f; r <= 8f; r += 2f)
            {
                foreach (Vector3 d in s_dirs)
                {
                    Vector3 p = goal + d * r;
                    if (At(p)) continue;
                    float dist = (p - from).sqrMagnitude;
                    if (dist < bestD) { bestD = dist; best = p; }
                }
                if (bestD < float.MaxValue) break;
            }
            return best;
        }

        /// <summary>Turns a walking direction away from lava 1.5 m ahead, toward whichever side is firm.</summary>
        public static Vector3 Deflect(Vector3 pos, Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return dir;
            Vector3 d = dir.normalized;
            if (!At(pos + d * 1.5f) || At(pos)) return dir; // standing in it: the safety layer walks us out
            Vector3 left = Quaternion.Euler(0f, -55f, 0f) * d;
            if (!At(pos + left * 1.5f)) return left;
            Vector3 right = Quaternion.Euler(0f, 55f, 0f) * d;
            if (!At(pos + right * 1.5f)) return right;
            return Vector3.zero; // lava all round ahead: stop rather than walk in
        }
    }
}
