using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Learns how long each creature's swing takes, from every swing seen near a villager, not only the ones that land on
    /// one. The idea is from Quad's Companion (MIT), written fresh for this mod.
    ///
    /// When a creature this game runs starts a melee attack within 25 m of a villager this game runs, the start is noted;
    /// when that attack reaches its hit moment (the game's attack trigger), the time between is learned (SwingTimes). A
    /// villager watching that swing then times a parry from it. Before, a swing was only learned when it landed on the
    /// villager watching it, and only after three such hits. Swings of creatures another game runs aren't seen here (their
    /// attacks run on that game), so those are still learned from hits, as before (CombatDriver.NoteLanded).
    /// </summary>
    internal static class SwingWatch
    {
        private struct Started { public string Key; public float At; }

        private static readonly Dictionary<Attack, Started> s_started = new Dictionary<Attack, Started>();
        private static bool s_on;

        /// <summary>The patches are in: hits needn't teach swing times any more.</summary>
        internal static bool On => s_on;

        public static void Patch(Harmony h)
        {
            MethodInfo start = AccessTools.Method(typeof(Humanoid), nameof(Humanoid.StartAttack));
            MethodInfo trigger = AccessTools.Method(typeof(Attack), "OnAttackTrigger");
            if (start == null || trigger == null)
            {
                Plugin.Log.LogWarning("Humanoid.StartAttack or Attack.OnAttackTrigger not found; swing times are learned from hits only");
                return;
            }
            h.Patch(start, postfix: new HarmonyMethod(typeof(SwingWatch), nameof(StartPostfix)));
            h.Patch(trigger, prefix: new HarmonyMethod(typeof(SwingWatch), nameof(TriggerPrefix)));
            s_on = true;
        }

        private static void StartPostfix(Humanoid __instance, bool __result)
        {
            if (!__result || __instance == null || __instance is Player) return;
            try
            {
                if (__instance.GetComponent<Villager>() != null) return;
                Attack a = __instance.m_currentAttack;
                if (a == null || a.m_attackType == Attack.AttackType.Projectile || a.m_attackType == Attack.AttackType.TriggerProjectile
                    || a.m_attackProjectile != null) return; // only swings are timed
                if (!VillagerNear(__instance.transform.position)) return;
                if (s_started.Count > 64) Prune();
                s_started[a] = new Started { Key = SwingTimes.KeyOf(__instance), At = Time.time };
            }
            catch { }
        }

        private static void TriggerPrefix(Attack __instance)
        {
            if (__instance == null || s_started.Count == 0) return;
            if (!s_started.TryGetValue(__instance, out Started s)) return;
            s_started.Remove(__instance); // the first hit moment of a swing only
            SwingTimes.Learn(s.Key, Time.time - s.At);
        }

        /// <summary>When this swing started, if this game saw it start (its hit moment is timed from there).</summary>
        internal static bool StartedAt(Attack a, out float at)
        {
            at = 0f;
            if (a == null || !s_started.TryGetValue(a, out Started s)) return false;
            at = s.At;
            return true;
        }

        private static bool VillagerNear(Vector3 p)
        {
            foreach (Villager v in Villager.Instances)
                if (v != null && v.IsRunHere && v.CurrentMode != Villager.Mode.Wild && (v.transform.position - p).sqrMagnitude < 25f * 25f) return true;
            return false;
        }

        private static readonly List<Attack> s_old = new List<Attack>();

        private static void Prune()
        {
            s_old.Clear();
            foreach (KeyValuePair<Attack, Started> kv in s_started)
                if (kv.Key == null || Time.time - kv.Value.At > 5f) s_old.Add(kv.Key);
            foreach (Attack a in s_old) s_started.Remove(a);
        }

        internal static void ResetWorld() => s_started.Clear();
    }
}
