using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.67.0: the game updates every creature in one loop with no error handling, so an error while updating one
    /// villager stopped every creature after it in that loop for the frame (and the game's working list isn't cleared,
    /// so it grows). Errors from a villager's update are logged once per kind and stop there; other creatures' errors
    /// are left to the game as before.
    /// </summary>
    internal static class UpdateGuard
    {
        private static readonly HashSet<string> s_logged = new HashSet<string>();
        public static int Caught;

        internal static void Report(string where, Exception e)
        {
            Caught++;
            string key = where + ":" + e.GetType().Name + ":" + e.Message;
            if (s_logged.Count < 100 && s_logged.Add(key))
                Plugin.Log.LogError($"Villagers: error in a villager's {where} update (caught, logged once): {e}");
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.CustomFixedUpdate))]
        private static class BodyGuard
        {
            private static Exception Finalizer(Humanoid __instance, Exception __exception)
            {
                if (__exception == null || __instance == null || !__instance.TryGetComponent(out Villager _)) return __exception;
                Report("body", __exception);
                return null;
            }
        }

        [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
        private static class AIGuard
        {
            private static Exception Finalizer(MonsterAI __instance, Exception __exception)
            {
                if (__exception == null || __instance == null || !__instance.TryGetComponent(out Villager _)) return __exception;
                Report("AI", __exception);
                return null;
            }
        }
    }

    /// <summary>0.67.0: health set straight to 0 (another mod, an effect) knocks a villager out instead of killing it.</summary>
    [HarmonyPatch(typeof(Character), "CheckDeath")]
    internal static class DeathNet
    {
        public static int Caught;

        private static bool Prefix(Character __instance, HitData ___m_lastHit)
        {
            try
            {
                if (__instance.IsDead() || __instance.GetHealth() > 0f || !__instance.TryGetComponent(out Villager v)) return true;
                if (!KnockOut.CatchDeath(v, ___m_lastHit)) return true;
                Caught++;
                VLog.Once("death-net", $"{v.VName}'s health was set to 0 without a hit (probably another mod): knocked out instead");
                return false;
            }
            catch (Exception e) { VLog.Once("death-net-err", "Death check failed: " + e.Message); return true; }
        }
    }

    /// <summary>0.67.0: a villager's swing (pickaxe, sledge, anything) never digs or raises the ground.</summary>
    [HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
    internal static class NoDigging
    {
        private static void Prefix(Attack __instance, out bool __state)
        {
            __state = TerrainOp.m_forceDisableTerrainOps;
            if (VillagerConfig.NoDigging.Value && __instance.m_character != null && __instance.m_character.TryGetComponent(out Villager _))
                TerrainOp.m_forceDisableTerrainOps = true;
        }

        private static Exception Finalizer(bool __state, Exception __exception)
        {
            TerrainOp.m_forceDisableTerrainOps = __state;
            return __exception;
        }
    }

    /// <summary>
    /// 0.67.0: villagers and tamed animals walk through each other (herders in pens, villagers past livestock).
    /// 0.99.0: villagers through each other and through players too (PassThroughPeople), so nobody shoves anyone in a
    /// doorway. Checked every 3 s for whoever came into the world since; each pair is set once (the physics engine keeps it).
    /// </summary>
    internal static class TamePass
    {
        private static float s_at;
        private static readonly HashSet<long> s_done = new HashSet<long>();
        private static readonly List<Character> s_others = new List<Character>();

        internal static void ResetWorld() { s_done.Clear(); s_others.Clear(); s_at = 0f; }

        internal static void Tick()
        {
            bool tames = VillagerConfig.PassThroughTames.Value, people = VillagerConfig.PassThroughPeople.Value;
            if (Time.time < s_at || !(tames || people) || Villager.Instances.Count == 0) return;
            s_at = Time.time + 3f;
            if (s_done.Count > 50000) s_done.Clear();
            s_others.Clear();
            List<Nearby.Entry> all = Nearby.All; // 0.104.2
            for (int i = 0; i < all.Count; i++)
            {
                Character c = all[i].C;
                if (c == null) continue;
                bool villager = all[i].Villager;
                if (people && (villager || all[i].Player)) s_others.Add(c);
                else if (tames && !villager && !all[i].Player && c.IsTamed()) s_others.Add(c);
            }
            if (s_others.Count == 0) return;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || v.m_humanoid == null || v.m_humanoid.m_collider == null) continue;
                Collider mine = v.m_humanoid.m_collider;
                Vector3 at = v.transform.position;
                foreach (Character t in s_others)
                {
                    if (t == null || t == v.m_humanoid || (t.transform.position - at).sqrMagnitude > 80f * 80f) continue;
                    int a = mine.GetInstanceID(), b = t.GetInstanceID();
                    long key = a < b ? ((long)a << 32) ^ (uint)b : ((long)b << 32) ^ (uint)a; // one per pair, either way round
                    if (!s_done.Add(key)) continue;
                    foreach (Collider c in t.GetComponentsInChildren<Collider>())
                        if (c != null && !c.isTrigger && c != mine) Physics.IgnoreCollision(mine, c, true);
                }
            }
        }
    }
}
