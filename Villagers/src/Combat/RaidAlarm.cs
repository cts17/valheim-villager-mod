using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 6: the raid alarm. A settlement's alarm sounds when one of the game's raids (a random event) is on near it,
    /// or (0.77.0: only with CrowdAlarm on) when RaidEnemyCount or more enemies are inside its area (plus 10 m). It stays on for 30 s after the last sign
    /// of trouble. While it sounds, workers run for their house or the tavern and fight only when cornered, and guards
    /// head for the patrol point nearest the trouble. Each game works this out for itself from what it can see.
    /// </summary>
    internal static class RaidAlarm
    {
        private class State
        {
            public float CheckedAt = -10f;
            public float Until = -10f;
            public Vector3 Trouble;
            public bool Announced;
        }

        private static readonly Dictionary<long, State> s_states = new Dictionary<long, State>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_states.Clear();
        }


        private static long Key(Vector3 c) => ((long)Mathf.RoundToInt(c.x / 4f) << 32) ^ (uint)Mathf.RoundToInt(c.z / 4f);

        public static bool On(Vector3 center, float radius) => On(center, radius, out _);

        public static bool On(Vector3 center, float radius, out Vector3 trouble)
        {
            trouble = center;
            if (!VillagerConfig.RaidAlarm.Value) return false;
            // Phase 8: sounded by hand from the settlement panel.
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && b.ManualAlarm && Vector3.Distance(b.transform.position, center) <= radius) { trouble = b.transform.position; return true; }
            long key = Key(center);
            if (!s_states.TryGetValue(key, out State s)) s_states[key] = s = new State();
            if (Time.time - s.CheckedAt >= 1f)
            {
                s.CheckedAt = Time.time;
                if (Check(center, radius, out Vector3 where))
                {
                    s.Until = Time.time + 30f;
                    s.Trouble = where;
                    if (!s.Announced)
                    {
                        s.Announced = true;
                        Announce(center, radius);
                    }
                }
                else if (Time.time > s.Until) s.Announced = false;
            }
            trouble = s.Trouble;
            return Time.time <= s.Until;
        }

        private static bool Check(Vector3 center, float radius, out Vector3 where)
        {
            where = center;
            // One of the game's raids nearby?
            try
            {
                if (RandEventSystem.instance != null)
                {
                    object ev = Traverse.Create(RandEventSystem.instance).Field("m_randomEvent").GetValue();
                    if (ev != null)
                    {
                        Vector3 pos = Traverse.Create(ev).Field("m_pos").GetValue<Vector3>();
                        if (Vector3.Distance(pos, center) < radius + 50f) { where = pos; return true; }
                    }
                }
            }
            catch { }

            // Or a crowd of enemies inside the settlement (0.77.0: only with CrowdAlarm on; otherwise the guards handle it).
            if (!VillagerConfig.CrowdAlarm.Value) return false;
            List<Threats.Entry> near = Threats.Near(center, radius + 10f);
            if (near.Count < Mathf.Max(1, VillagerConfig.RaidEnemyCount.Value)) return false;
            Vector3 sum = Vector3.zero;
            foreach (Threats.Entry e in near) sum += e.C.transform.position;
            where = sum / near.Count;
            return true;
        }

        private static void Announce(Vector3 center, float radius)
        {
            Plugin.Log.LogInfo($"Villagers: raid alarm at the settlement near {center}");
            Player local = Player.m_localPlayer;
            if (local != null && Vector3.Distance(local.transform.position, center) < radius + 80f)
                local.Message(MessageHud.MessageType.Center, "Raid alarm! The villagers are taking cover");
        }

        /// <summary>For villager_debug.</summary>
        public static string Describe(Vector3 center, float radius) => On(center, radius, out Vector3 t) ? $"ON (trouble near {t:F0})" : "off";
    }
}
