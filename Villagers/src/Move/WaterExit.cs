using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.100.1: getting out of the water. Up to 0.100.0 a swimming worker headed for the settlement stone on the walking
    /// map, which often led along the water or into a bank or dock too high to climb, and nobody can jump while swimming.
    /// Now they look for the nearest dry ground low enough to climb onto (a beach, a low bank, a dock's edge), swim
    /// straight to it, and climb out once they're at its edge, as a player would with a jump. Ground no one can climb onto
    /// is skipped for a while; after 45 s in the water they climb out at the best spot found whatever it is.
    /// </summary>
    internal class WaterExit
    {
        private readonly Villager V;
        private Vector3 m_spot;
        private bool m_has;
        private float m_since = -1f, m_lookAt, m_progressAt, m_bestDist;
        private readonly List<Vector3> m_bad = new List<Vector3>();
        private readonly List<float> m_badUntil = new List<float>();

        private static readonly float[] s_rings = { 2.5f, 4f, 6f, 9f, 13f, 18f, 25f, 35f };
        private const int Dirs = 24;
        private const float Climb = 1.6f; // as high above the water as a swimmer can climb onto

        public WaterExit(Villager v) { V = v; }

        public void Reset()
        {
            m_since = -1f;
            m_has = false;
        }

        /// <summary>One tick while swimming. toward: where they're headed (ties go that way).</summary>
        public void Tick(float dt, Vector3 toward)
        {
            Vector3 me = V.transform.position;
            if (m_since < 0f) { m_since = Time.time; m_lookAt = 0f; }
            if (!m_has || Time.time >= m_lookAt)
            {
                m_lookAt = Time.time + 4f;
                if (FindExit(me, toward, out Vector3 s))
                {
                    if (!m_has || Geo.FlatLen(s - m_spot) > 2f) { m_progressAt = Time.time; m_bestDist = float.MaxValue; }
                    m_spot = s;
                    m_has = true;
                }
            }
            if (!m_has)
            {
                V.SetStatus("swimming: no shore in sight");
                V.m_mover.MoveTo(toward, 4f, dt);
                return;
            }

            float dist = Geo.FlatLen(m_spot - me);
            if (dist < m_bestDist - 0.5f) { m_bestDist = dist; m_progressAt = Time.time; }

            // At the edge (or the swim there is taking far too long): climb out.
            bool atEdge = dist < 2.2f;
            if ((atEdge && Time.time - m_progressAt > 1.5f) || (atEdge && m_spot.y - WaterLevel > 0.7f) || Time.time - m_since > 45f)
            {
                if (VLog.On) VLog.Job(V, "mover", $"climbed out of the water ({dist:0.0} m from the edge, {Time.time - m_since:0} s in the water)");
                V.StopMoving();
                V.TeleportTo(m_spot + Vector3.up * 0.15f);
                Reset();
                return;
            }
            // Swimming but getting no closer: that bank can't be reached; try another.
            if (Time.time - m_progressAt > 8f)
            {
                MarkBad(m_spot);
                m_has = false;
                m_lookAt = 0f;
                return;
            }

            V.SetStatus("swimming to the shore");
            Vector3 dir = m_spot - me;
            dir.y = 0f;
            V.m_mover.Stop();
            V.m_ai.MoveTowards(dir.normalized, false);
        }

        private static float WaterLevel => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;

        private void MarkBad(Vector3 p)
        {
            m_bad.Add(p);
            m_badUntil.Add(Time.time + 30f);
        }

        private bool IsBad(Vector3 p)
        {
            for (int i = m_bad.Count - 1; i >= 0; i--)
            {
                if (Time.time > m_badUntil[i]) { m_bad.RemoveAt(i); m_badUntil.RemoveAt(i); continue; }
                if (Geo.FlatLen(m_bad[i] - p) < 3f) return true;
            }
            return false;
        }

        /// <summary>The nearest dry, climbable ground around: the first ring out that has any, the one most toward 'toward'.</summary>
        private bool FindExit(Vector3 me, Vector3 toward, out Vector3 spot)
        {
            spot = Vector3.zero;
            float water = WaterLevel;
            Vector3 aim = toward - me;
            aim.y = 0f;
            bool hasAim = aim.sqrMagnitude > 1f;
            if (hasAim) aim.Normalize();
            bool found = false;
            float best = float.MaxValue;
            Vector3 high = Vector3.zero;
            bool hasHigh = false;
            float highBest = float.MaxValue;
            foreach (float r in s_rings)
            {
                for (int i = 0; i < Dirs; i++)
                {
                    float a = i * Mathf.PI * 2f / Dirs;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = me + d * r;
                    if (!Physics.Raycast(new Vector3(p.x, water + 40f, p.z), Vector3.down, out RaycastHit h, 80f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    float above = h.point.y - water;
                    if (above < 0.3f || h.normal.y < 0.6f) continue; // under water, or a wall
                    Vector3 at = h.point;
                    if (IsBad(at) || FireZones.Inside(at, out _) || Lava.At(at)) continue;
                    // Facing the goal counts for up to 3 m of extra swimming.
                    float score = r - (hasAim ? Vector3.Dot(d, aim) * 3f : 0f);
                    if (above <= Climb)
                    {
                        if (score < best) { best = score; spot = at; found = true; }
                    }
                    else if (above < 5f && score < highBest) { highBest = score; high = at; hasHigh = true; }
                }
                if (found) return true;
            }
            // Only high banks or decks around: the nearest of those (they climb out once there).
            if (hasHigh) { spot = high; return true; }
            return false;
        }
    }
}
