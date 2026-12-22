using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Enemy arrows, spit, rocks and spells in flight. Each one an enemy fires is noted as it's set up (not
    /// searched for), and a villager asks for the soonest one heading at it: its path (with its drop) passing within its
    /// own width of the villager's middle in the next 0.8 s. The villager then raises its shield toward it, or rolls aside.
    ///
    /// Only the game that fires a projectile sets it up. That game writes who fired it, how fast it goes and whether it can
    /// be blocked or dodged on the projectile, which goes out with it, so the other games note it when it appears there.
    /// They only see it move, so its speed is worked out from that.
    /// </summary>
    [HarmonyPatch]
    internal static class ProjectileWatch
    {
        private static readonly List<Projectile> s_live = new List<Projectile>();
        private static int s_cleanFrame = -1;

        /// <summary>One fired on another game.</summary>
        private class Track
        {
            public Character Shooter;
            public bool Blockable, Dodgeable;
            public Vector3 Vel, LastPos;
            public float LastAt, Fired;  // Fired: the speed it left with
            public float Since;
        }

        private static readonly Dictionary<Projectile, Track> s_seen = new Dictionary<Projectile, Track>();

        // on the projectile
        private static readonly int K_ByUser = "vlg_shot_u".GetStableHashCode(), K_ById = "vlg_shot_i".GetStableHashCode();
        private static readonly int K_Vel = "vlg_shot_v".GetStableHashCode();
        private static readonly int K_How = "vlg_shot_how".GetStableHashCode(); // 1 blockable, 2 dodgeable

        public static void Patch(Harmony h)
        {
            System.Reflection.MethodInfo m = AccessTools.Method(typeof(Projectile), "Awake");
            if (m == null) { Plugin.Log.LogWarning("Projectile.Awake not found; villagers don't see arrows fired by enemies another game runs"); return; }
            h.Patch(m, postfix: new HarmonyMethod(typeof(ProjectileWatch), nameof(AwakePostfix)));
        }

        /// <summary>Appeared here, fired on another game.</summary>
        private static void AwakePostfix(Projectile __instance)
        {
            try
            {
                ZNetView nv = __instance != null ? __instance.GetComponent<ZNetView>() : null;
                if (nv == null || !nv.IsValid() || nv.IsOwner()) return;
                ZDO z = nv.GetZDO();
                var by = new ZDOID(z.GetLong(K_ByUser, 0L), (uint)z.GetLong(K_ById, 0L));
                Vector3 vel = z.GetVec3(K_Vel, Vector3.zero);
                if (by.IsNone() || vel == Vector3.zero) return; // not an enemy's, or it can't be told
                Character shooter = Net.Find<Character>(by);
                if (shooter == null) return;
                int how = z.GetInt(K_How, 0);
                if (s_live.Count > 200) s_live.RemoveRange(0, 100);
                s_live.Add(__instance);
                s_seen[__instance] = new Track
                {
                    Shooter = shooter, Blockable = (how & 1) != 0, Dodgeable = (how & 2) != 0,
                    Vel = vel, Fired = vel.magnitude, LastPos = __instance.transform.position, LastAt = Time.time, Since = Time.time
                };
            }
            catch { }
        }

        /// <summary>Who fired it, and what can be done about it.</summary>
        public static Character ShooterOf(Projectile p, out bool blockable, out bool dodgeable)
        {
            if (s_seen.TryGetValue(p, out Track t)) { blockable = t.Blockable; dodgeable = t.Dodgeable; return t.Shooter ? t.Shooter : null; }
            blockable = p.m_blockable;
            dodgeable = p.m_dodgeable;
            return p.m_owner;
        }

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
                // for the other games, sent together with the projectile
                ZNetView nv = __instance.m_nview;
                ZNetView by = owner.m_nview;
                if (nv == null || !nv.IsValid() || !nv.IsOwner() || by == null || !by.IsValid()) return;
                ZDO z = nv.GetZDO();
                z.Set(K_ByUser, by.GetZDO().m_uid.UserID);
                z.Set(K_ById, (long)by.GetZDO().m_uid.ID);
                z.Set(K_Vel, __instance.m_vel);
                z.Set(K_How, (__instance.m_blockable ? 1 : 0) | (__instance.m_dodgeable ? 2 : 0));
            }
            catch { }
        }

        internal static void ResetWorld() { s_live.Clear(); s_seen.Clear(); }

        private static void Clean()
        {
            if (Time.frameCount == s_cleanFrame) return;
            s_cleanFrame = Time.frameCount;
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                Projectile p = s_live[i];
                if (p == null || p.m_didHit || (s_seen.TryGetValue(p, out Track t) && !Fly(p, t))) s_live.RemoveAt(i);
            }
            if (s_seen.Count > s_live.Count + 20)
            {
                var live = new HashSet<Projectile>(s_live);
                foreach (Projectile p in new List<Projectile>(s_seen.Keys)) if (!live.Contains(p)) s_seen.Remove(p);
            }
        }

        /// <summary>Its speed from how it moved since the last look. False once it has stopped, or been stuck in something, or is old.</summary>
        private static bool Fly(Projectile p, Track t)
        {
            float now = Time.time, dt = now - t.LastAt;
            if (now - t.Since > 15f) return false;
            if (dt < 0.05f) return true;
            Vector3 pos = p.transform.position;
            Vector3 vel = (pos - t.LastPos) / dt;
            t.LastPos = pos;
            t.LastAt = now;
            // it can take a moment to start moving here
            if (vel.magnitude < t.Fired * 0.35f) return now - t.Since < 0.3f;
            t.Vel = vel;
            return true;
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
                Vector3 vel = s_seen.TryGetValue(p, out Track seen) ? seen.Vel : p.m_vel;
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
