using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Paths. What a villager is standing on (paved or worked ground, a wood or stone floor), whether that counts as
    /// a path for the settlement map, and the speed RustyMods' UsefulPaths gives a player there, so villagers match it.
    /// UsefulPaths only gives players its boost; its settings are read through BepInEx's own config (server-synced values
    /// included). Our own code.
    /// </summary>
    internal static class PathGround
    {
        internal enum Ground { None, Paved, Dirt, Cultivated, Wood, Stone, Metal, Grausten, Timberwood }

        /// <summary>Goes up whenever any terrain is generated again (painted, dug, levelled): the maps read their paths again.</summary>
        public static int PaintVersion;

        [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.Regenerate))]
        private static class Heightmap_Regenerate
        {
            private static void Postfix(Heightmap __instance)
            {
                PaintVersion++;
                s_changed.Add(__instance);
                s_changedAt.Add(PaintVersion);
                if (s_changed.Count > 64) { s_changed.RemoveAt(0); s_changedAt.RemoveAt(0); }
            }
        }

        // which ground was generated again, and when, so a settlement only re-reads its paths when its own changed.
        private static readonly List<Heightmap> s_changed = new List<Heightmap>();
        private static readonly List<int> s_changedAt = new List<int>();

        /// <summary>The ground touching this circle that was generated again since 'since'. False when that isn't known (long ago).</summary>
        public static bool ChangedIn(Vector3 center, float radius, int since, List<Heightmap> into)
        {
            if (s_changedAt.Count == 0 || s_changedAt[0] > since + 1) return false; // older than we remember
            for (int i = s_changed.Count - 1; i >= 0 && s_changedAt[i] > since; i--)
            {
                Heightmap hm = s_changed[i];
                if (hm != null && hm.IsPointInside(center, radius) && !into.Contains(hm)) into.Add(hm);
            }
            return true;
        }

        /// <summary>What the surface a ray hit is: a piece by its material, the ground by its paint.</summary>
        public static Ground Of(Collider col, Vector3 point)
        {
            if (col == null) return Ground.None;
            try
            {
                Heightmap hm = col.GetComponent<Heightmap>();
                if (hm != null)
                {
                    Color c = hm.GetPaintMask(point);
                    if (c.b > 0.5f && c.r < 0.5f) return Ground.Paved;      // paved: blue only (deep snow is white)
                    if (c.g > 0.5f && c.r < 0.5f) return Ground.Cultivated;
                    if (c.r > 0.5f && c.g < 0.5f && c.b < 0.5f) return Ground.Dirt;
                    return Ground.None;
                }
                WearNTear w = col.GetComponentInParent<WearNTear>();
                if (w == null) return Ground.None;
                switch (w.m_materialType)
                {
                    case WearNTear.MaterialType.Wood: return Ground.Wood;
                    case WearNTear.MaterialType.HardWood: return Ground.Wood;
                    case WearNTear.MaterialType.Timberwood: return Ground.Timberwood;
                    case WearNTear.MaterialType.Stone: return Ground.Stone;
                    case WearNTear.MaterialType.Marble: return Ground.Stone;
                    case WearNTear.MaterialType.Ancient: return Ground.Stone;
                    case WearNTear.MaterialType.Iron: return Ground.Metal;
                    case WearNTear.MaterialType.Ashstone: return Ground.Grausten;
                    default: return Ground.None;
                }
            }
            catch { return Ground.None; }
        }

        /// <summary>For the map: paved ground always; a floor piece only outdoors (boardwalks, stone paths, not house floors).</summary>
        public static bool IsPath(Collider col, Vector3 point)
        {
            Ground g = Of(col, point);
            if (g == Ground.Paved) return true;
            if (g == Ground.None || g == Ground.Dirt || g == Ground.Cultivated) return false;
            return !Physics.Raycast(point + Vector3.up * 0.3f, Vector3.up, 30f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
        }

        // ---------- matching UsefulPaths' speeds ----------

        private const string UsefulPathsGuid = "RustyMods.UsefulPaths";
        private static float s_readAt = -100f;
        private static bool s_on;
        private static readonly Dictionary<Ground, float> s_speed = new Dictionary<Ground, float>();

        /// <summary>The speed factor UsefulPaths gives a player on this ground (1 when it's not installed, off, or PathSpeed is off).</summary>
        public static float SpeedOn(Ground g)
        {
            if (g == Ground.None || !VillagerConfig.PathSpeed.Value) return 1f;
            if (Time.time >= s_readAt) Read();
            return s_on && s_speed.TryGetValue(g, out float f) ? f : 1f;
        }

        private static void Read()
        {
            s_readAt = Time.time + 30f;
            s_on = false;
            s_speed.Clear();
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(UsefulPathsGuid, out var info) || info.Instance == null) return;
                ConfigFile cfg = info.Instance.Config;
                bool enabled = true;
                foreach (ConfigDefinition def in cfg.Keys)
                {
                    if (def.Key == "Enabled" && cfg[def] is ConfigEntryBase en && en.BoxedValue != null)
                        enabled = !string.Equals(en.BoxedValue.ToString(), "Off", StringComparison.OrdinalIgnoreCase)
                                  && !string.Equals(en.BoxedValue.ToString(), "False", StringComparison.OrdinalIgnoreCase);
                    if (def.Key != "Speed Modifier") continue;
                    if (!(cfg[def] is ConfigEntryBase e) || !(e.BoxedValue is float f)) continue;
                    foreach (Ground g in (Ground[])Enum.GetValues(typeof(Ground)))
                        if (string.Equals(def.Section, g.ToString(), StringComparison.OrdinalIgnoreCase)) s_speed[g] = Mathf.Clamp(f, 0.1f, 3f);
                }
                s_on = enabled && s_speed.Count > 0;
            }
            catch (Exception e) { VLog.Once("usefulpaths", "Villagers: couldn't read UsefulPaths' settings: " + e.Message); }
        }

        private static readonly RaycastHit[] s_hit = new RaycastHit[8];

        /// <summary>What's under a villager's feet (the highest surface within a metre and a half below the hips).</summary>
        public static Ground Under(Vector3 feet)
        {
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.5f, Vector3.down, s_hit, 2f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < n; i++)
                if (best < 0 || s_hit[i].distance < s_hit[best].distance) best = i;
            return best < 0 ? Ground.None : Of(s_hit[best].collider, s_hit[best].point);
        }

        internal static void ResetWorld() { s_readAt = -100f; s_changed.Clear(); s_changedAt.Clear(); }
    }
}
