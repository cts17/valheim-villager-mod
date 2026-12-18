using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Where to stand. The route to a chest, station, tree or rock ends at its nearest point, which can be inside a
    /// wall, behind another rock or on a slope a villager can't stand on. When the walk stops getting closer, or swings
    /// don't land, the villager looks around the point for a spot within reach on about the same height, with room to
    /// stand and nothing between it and the point, and goes there. After three spots it leaves the thing for 2 minutes.
    /// Idea from Offline Companions Reborn (MIT, Maddhattr), which picks a stand point before swinging; our own code.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private static int s_swingMask;
        /// <summary>What can be between a villager and what it works on: everything solid but the ground.</summary>
        internal static int SwingMask
        {
            get
            {
                if (s_swingMask == 0) s_swingMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle");
                return s_swingMask;
            }
        }

        private static bool PartOf(Collider col, Component target)
        {
            if (col == null || target == null) return false;
            if (col.transform.IsChildOf(target.transform)) return true;
            ZNetView a = col.GetComponentInParent<ZNetView>();
            ZNetView b = target.GetComponentInParent<ZNetView>();
            return a != null && a == b;
        }

        private static readonly RaycastHit[] s_lineHits = new RaycastHit[32];

        /// <summary>True when nothing but the target is between chest height at 'foot' and the point.</summary>
        protected static bool ClearLine(Component target, Vector3 foot, Vector3 point)
        {
            Vector3 from = foot + Vector3.up * 1.1f;
            Vector3 d = point - from;
            float len = d.magnitude;
            if (len < 0.3f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, s_lineHits, len - 0.15f, SwingMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = n < s_lineHits.Length ? s_lineHits
                : Physics.RaycastAll(from, d / len, len - 0.15f, SwingMask, QueryTriggerInteraction.Ignore); // a full buffer may have missed some
            if (hits != s_lineHits) n = hits.Length;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (PartOf(h.collider, target)) continue;
                if (h.collider.GetComponentInParent<Character>() != null) continue;
                if (h.collider.GetComponentInParent<ItemDrop>() != null) continue;
                return false;
            }
            return true;
        }

        private readonly List<Vector3> m_triedSpots = new List<Vector3>();

        /// <summary>
        /// A place to stand within reach of the point: on ground about the point's height (not another floor, not on the
        /// target), with room for a villager and a clear line to the point. Nearest to the villager first. Null if none.
        /// </summary>
        protected Vector3? FindStandSpot(Component target, Vector3 point, float reach)
        {
            Vector3 me = V.transform.position;
            Vector3? best = null;
            float bestD = float.MaxValue;
            float[] radii = { Mathf.Max(0.9f, reach * 0.75f), Mathf.Max(0.7f, reach * 0.5f) };
            foreach (float r in radii)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Vector3 p = point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!Physics.Raycast(p + Vector3.up * 1.8f, Vector3.down, out RaycastHit g, 4f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (PartOf(g.collider, target)) continue;                 // on top of the rock or log itself
                    Vector3 foot = g.point;
                    if (Mathf.Abs(foot.y - point.y) > 1.6f && !(foot.y < point.y && point.y - foot.y < 2.2f)) continue; // another floor
                    if (Vector3.Angle(g.normal, Vector3.up) > 40f) continue;      // too steep to stand on
                    if (Physics.CheckCapsule(foot + Vector3.up * 0.55f, foot + Vector3.up * 1.6f, 0.3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (!ClearLine(target, foot, point)) continue;
                    bool tried = false;
                    foreach (Vector3 t in m_triedSpots) if ((t - foot).sqrMagnitude < 0.5f) { tried = true; break; }
                    if (tried) continue;
                    if (FireZones.Inside(foot, out _)) continue;
                    float dist = (foot - me).sqrMagnitude;
                    if (dist < bestD) { bestD = dist; best = foot; }
                }
                if (best.HasValue) break;
            }
            return best;
        }

        // ---------- the work target's spot ----------

        private int m_standFor;
        private Vector3? m_stand;
        private int m_standTries;
        private float m_approachSince;
        private int m_drySwings;
        private float m_healthAtSwing = -12345f;
        private Component m_swingOf;

        private void ResetSpot(Component target)
        {
            m_standFor = target ? target.GetInstanceID() : 0;
            m_stand = null;
            m_standTries = 0;
            m_triedSpots.Clear();
            m_approachSince = Time.time;
            m_drySwings = 0;
            m_swingOf = null;
        }

        /// <summary>Moves to another spot around the target; false (and the target is left for 2 minutes) after three.</summary>
        private bool NewSpot(Vector3 point, string why)
        {
            m_triedSpots.Add(V.transform.position);
            if (m_stand.HasValue) m_triedSpots.Add(m_stand.Value);
            m_standTries++;
            string name = Clean(m_target ? m_target.name : "it");
            Vector3? next = m_standTries <= VillagerConfig.StandSpotTries.Value ? FindStandSpot(m_target, point, V.Reach()) : null;
            if (!next.HasValue)
            {
                JobReport.Problem(V, $"{why} at {name}, and no other place to stand worked; left alone for 2 minutes", true);
                Ignore(m_target, 120f);
                Claims.Release(V);
                m_target = null;
                return false;
            }
            JobReport.Problem(V, $"{why} at {name}; moving to another spot ({m_standTries} of {VillagerConfig.StandSpotTries.Value})");
            m_stand = next;
            m_drySwings = 0;
            m_swingOf = null;
            m_approachSince = Time.time;
            return true;
        }

        /// <summary>True when this swing should be the weapon's second attack (the woodcutter's downward chop).</summary>
        protected virtual bool PowerSwing(Vector3 point) => false;
    }
}
