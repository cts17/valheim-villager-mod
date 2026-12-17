using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: enemy arrows, spit, rocks and spells in flight. Each one an enemy fires is noted as it's set up (not
    /// searched for), and a villager asks for the soonest one heading at it: its path (with its drop) passing within its
    /// own width of the villager's middle in the next 0.8 s. The villager then raises its shield toward it, or rolls aside.
    /// </summary>
    [HarmonyPatch]
    internal static class ProjectileWatch
    {
        private static readonly List<Projectile> s_live = new List<Projectile>();
        private static int s_cleanFrame = -1;

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.Setup))]
        [HarmonyPostfix]
        private static void SetupPostfix(Projectile __instance, Character owner)
        {
            try
            {
                if (__instance == null || owner == null || owner is Player || owner.IsTamed()) return;
                if (owner.GetComponent<Villager>() != null) return;
                if (s_live.Count > 200) s_live.RemoveRange(0, 100);
                s_live.Add(__instance);
            }
            catch { }
        }

        internal static void ResetWorld() => s_live.Clear();

        private static void Clean()
        {
            if (Time.frameCount == s_cleanFrame) return;
            s_cleanFrame = Time.frameCount;
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                Projectile p = s_live[i];
                if (p == null || p.m_didHit) s_live.RemoveAt(i);
            }
        }

        /// <summary>The soonest enemy projectile whose path passes through this character in the next 'within' seconds.</summary>
        public static Projectile Incoming(Character me, float within, out float eta)
        {
            eta = 0f;
            if (s_live.Count == 0 || me == null) return null;
            Clean();
            Vector3 c = me.GetCenterPoint();
            float r = me.GetRadius() + 0.4f;
            Projectile best = null;
            float bestT = within;
            foreach (Projectile p in s_live)
            {
                Vector3 pos = p.transform.position;
                Vector3 vel = p.m_vel;
                float v2 = vel.sqrMagnitude;
                if (v2 < 1f || (pos - c).sqrMagnitude > 50f * 50f) continue;
                float t = Vector3.Dot(c - pos, vel) / v2;
                if (t < 0f || t > bestT) continue;
                Vector3 at = pos + vel * t + Vector3.down * (0.5f * p.m_gravity * t * t);
                float reach = r + Mathf.Max(0f, p.m_rayRadius) + Mathf.Max(0f, p.m_aoe) * 0.5f;
                if ((at - c).sqrMagnitude > reach * reach) continue;
                best = p;
                bestT = t;
            }
            eta = bestT;
            return best;
        }
    }
}
