using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Ground that hurts. An enemy's lasting damage area (a shaman's or blob's poison cloud, a Surtling's or a
    /// boss's fire, a slam's lingering patch), a burning area, or lava. A villager in a fight steps out of one, and doesn't
    /// walk into one to reach its enemy; but melee fighters and tanks fight on through
    /// poison in a boss fight, or when they resist it (CombatDriver.ThroughPoison). Areas made by you, a tame or a villager are left alone.
    /// </summary>
    internal static class DangerZones
    {
        private static readonly Vector3[] s_dirs = new Vector3[8];

        static DangerZones()
        {
            for (int i = 0; i < 8; i++) s_dirs[i] = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
        }

        /// <summary>
        /// What hurts at p (with a margin), or null. center/radius: the area's middle and size (lava: p itself).
        /// poisonToo off: poison is left out, for one who fights on through it.
        /// </summary>
        public static string At(Vector3 p, float margin, out Vector3 center, out float radius, bool poisonToo = true)
        {
            center = p;
            radius = 0f;
            try
            {
                List<IMonoUpdater> aoes = Aoe.Instances;
                if (aoes != null)
                    for (int i = 0; i < aoes.Count; i++)
                    {
                        if (!(aoes[i] is Aoe a) || a == null || !a.isActiveAndEnabled) continue;
                        if (a.m_ttl > 0f && a.m_ttl < 0.8f && a.m_hitInterval <= 0f) continue; // a blow's instant area: nothing to step out of
                        Character o = a.m_owner;
                        if (o != null && (o is Player || o.IsTamed() || o.GetComponent<Villager>() != null)) continue;
                        if (o == null && !a.m_hitFriendly && !a.m_hitEnemy) continue;
                        float r = Mathf.Max(0.5f, a.m_radius);
                        Vector3 c = a.transform.position;
                        Vector3 flat = p - c; flat.y = 0f;
                        if (flat.sqrMagnitude > (r + margin) * (r + margin) || Mathf.Abs(p.y - c.y) > r + 2f) continue;
                        string what = Label(a);
                        if (!poisonToo && what == "poison") continue;
                        center = c;
                        radius = r;
                        return what;
                    }
                if (EffectArea.IsPointInsideArea(p, EffectArea.Type.Burning, margin) is EffectArea b && b != null)
                {
                    center = b.transform.position;
                    radius = 1.5f;
                    return "fire";
                }
                if (ZoneSystem.instance != null && ZoneSystem.instance.IsLava(p, false)) return "lava";
            }
            catch { }
            return null;
        }

        /// <summary>
        /// What kind of area: from its damage, or (an area that takes its damage from the attack that made it, like a
        /// shaman's cloud) from its name.
        /// </summary>
        private static string Label(Aoe a)
        {
            if (a.m_damage.m_poison > 0f) return "poison";
            if (a.m_damage.m_fire > 0f) return "fire";
            if (a.m_damage.m_frost > 0f) return "frost";
            if (a.m_damage.m_lightning > 0f) return "lightning";
            string n = a.name.ToLowerInvariant();
            if (n.Contains("poison") || n.Contains("bile") || n.Contains("blob") || n.Contains("spray")) return "poison";
            if (n.Contains("fire") || n.Contains("flame") || n.Contains("lava") || n.Contains("burn")) return "fire";
            if (n.Contains("frost") || n.Contains("ice")) return "frost";
            if (n.Contains("lightning") || n.Contains("spark")) return "lightning";
            return "a damage area";
        }

        /// <summary>A nearby spot clear of every danger, 2.5-5 m away, safe to stand on; zero when none.</summary>
        public static Vector3 WayOut(Vector3 me, Vector3 center, bool poisonToo = true)
        {
            Vector3 away = me - center; away.y = 0f;
            Vector3 first = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            foreach (float len in new[] { 3f, 5f })
                for (int k = -1; k < 8; k++)
                {
                    Vector3 d = k < 0 ? first : s_dirs[k];
                    Vector3 to = me + d * len;
                    if (!Mover.Clear(me, to)) continue;
                    if (!Physics.Raycast(to + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (At(hit.point, 0.5f, out _, out _, poisonToo) != null) continue;
                    return hit.point;
                }
            return Vector3.zero;
        }
    }
}
