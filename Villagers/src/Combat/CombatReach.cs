using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.36.0: only fight what they can see or reach, and move safely in a fight. Ideas from Offline Companions Reborn by
    /// Maddhattr (MIT), written fresh for this mod.
    ///
    /// - Sight: an enemy is only picked when the villager has seen it in the last few seconds (nothing solid between its eyes
    ///   and the enemy) or it's right next to them. Hearing one behind a wall doesn't start a fight. What you told them to
    ///   attack, and whatever just hit them, still counts.
    /// - Reach: in melee, an enemy out in deep water, or one they've been chasing for 6 seconds without getting closer (a
    ///   floor above, the far side of a gap), is shot from where they stand if they carry a bow, otherwise let go for 15
    ///   seconds unless it comes at them.
    /// - Doors: a fight doesn't open doors any more, unless you told them to attack that enemy.
    /// - Safe moves: every step, roll and back-off in a fight checks for walls, drops, deep water and fire first; backing off
    ///   when hurt picks the safest way away.
    /// </summary>
    internal partial class CombatDriver
    {
        private readonly Dictionary<Character, float> m_seenAt = new Dictionary<Character, float>();
        private readonly Dictionary<Character, float> m_checkedAt = new Dictionary<Character, float>();
        private readonly Dictionary<Character, float> m_skipUntil = new Dictionary<Character, float>();
        private Character m_shootFrom;      // out of melee reach: shoot it from here
        private Character m_chaseTarget;
        private float m_chaseBest;
        private float m_chaseBestAt;
        private bool m_fightSteer;          // Steer this frame is part of a fight (no new doors)

        private static bool SightOn => VillagerConfig.FightOnlyWhatTheySee.Value;

        /// <summary>Nothing solid between the eyes and the middle of it (checked at most every 0.4 s per enemy).</summary>
        private bool SeenRecently(Character c)
        {
            float now = Time.time;
            if (!m_checkedAt.TryGetValue(c, out float at) || now - at > 0.4f)
            {
                m_checkedAt[c] = now;
                Vector3 eye = V.m_humanoid.GetEyePoint();
                // 0.124.4: its middle, then its head, then its feet: one of them in sight is enough (half behind a wall or
                // a rise in the ground no longer hides it); the extra lines are only tried when the first is blocked
                Vector3 mid = c.GetCenterPoint();
                Vector3 feet = c.transform.position + Vector3.up * 0.3f;
                Vector3 head = c.GetTopPoint() - Vector3.up * 0.2f;
                if (!Physics.Linecast(eye, mid, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                    || !Physics.Linecast(eye, head, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                    || !Physics.Linecast(eye, feet, Mover.SolidMask, QueryTriggerInteraction.Ignore)) m_seenAt[c] = now;
            }
            return m_seenAt.TryGetValue(c, out float seen) && now - seen < 4f;
        }

        private bool Skipped(Character c) => m_skipUntil.TryGetValue(c, out float until) && Time.time < until;

        /// <summary>May this villager pick this enemy (what you ordered and what just hit it are checked before this).</summary>
        private bool Engageable(Character c)
        {
            if (c == null) return false;
            if (Skipped(c)) return false;
            if (!SightOn) return true;
            return Dist(c) <= 3f || SeenRecently(c);
        }

        /// <summary>Drops the enemies it can't see or get at from this decision's list.</summary>
        private void FilterReachable(List<Threats.Entry> near)
        {
            if (m_seenAt.Count > 64) { m_seenAt.Clear(); m_checkedAt.Clear(); }
            if (m_skipUntil.Count > 32) m_skipUntil.Clear();
            for (int i = near.Count - 1; i >= 0; i--)
            {
                Character c = near[i].C;
                if (c == m_lastAttacker && Time.time - m_lastHitAt < 5f) continue; // it's hitting them: it's there
                if (!Engageable(c)) near.RemoveAt(i);
            }
        }

        private static bool OutInDeepWater(Character c)
        {
            try { return c.IsSwimming(); } catch { return false; }
        }

        /// <summary>
        /// Melee can't get at it: out in deep water. 0.124.4: also when the villager is swimming too (nobody can swing a
        /// weapon while swimming, so following it out only ends in "swimming to the shore").
        /// </summary>
        private bool MeleeCantReach(Character c) => SightOn && OutInDeepWater(c);

        /// <summary>It can't get at this enemy in melee: shoot it from here with a bow, or let it go for a while.</summary>
        private void CantReach(Character c, string why)
        {
            if (c == null) return;
            bool ordered = c == Orders.AttackTarget(V);
            if (V.PackReady && CombatRole.BestRanged(V.Pack.GetAllItems()) != null)
            {
                if (m_shootFrom != c)
                {
                    m_shootFrom = c;
                    if (VLog.On) VLog.Job(V, "combat", $"can't get at {Name(c)} ({why}): shooting it from here");
                    EquipForFight(Dist(c));
                }
                return;
            }
            if (ThrowInstead(c)) return; // 0.112.0: a spear, with another weapon to fight on with
            if (ordered) return; // you said attack: keep trying
            m_skipUntil[c] = Time.time + 15f;
            if (VLog.On) VLog.Job(V, "combat", $"can't get at {Name(c)} ({why}): leaving it for now");
            if (c == Target) { Target = null; m_hitFlag = true; }
        }

        /// <summary>Each melee frame while closing in: no closer in 6 s means it can't get there.</summary>
        private void ChaseProgress(float d)
        {
            if (!SightOn) return;
            if (Target != m_chaseTarget) { m_chaseTarget = Target; m_chaseBest = d; m_chaseBestAt = Time.time; return; }
            if (d < m_chaseBest - 0.75f) { m_chaseBest = d; m_chaseBestAt = Time.time; return; }
            if (Time.time - m_chaseBestAt > (m_forYou ? 12f : 6f)) // 0.124.4: longer after what you're fighting
            {
                m_chaseBestAt = Time.time;
                m_chaseBest = d;
                CantReach(Target, "no way there");
            }
        }

        /// <summary>Ground under the end of a step, not deep water and not fire.</summary>
        private static bool SafeGround(Vector3 to)
        {
            if (!Physics.Raycast(to + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
                return false; // a drop
            if (VillagerConfig.FightOnlyWhatTheySee.Value)
            {
                float sea = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
                if (hit.point.y < sea - 1f) return false; // deep water
                if (FireZones.Inside(hit.point, out _)) return false;
            }
            return true;
        }

        /// <summary>The safest of eight ways that still leads away from this point, or zero.</summary>
        private Vector3 SafeAway(Vector3 from, float len)
        {
            Vector3 me = V.transform.position;
            Vector3 away = Flat(me - from);
            Vector3 best = Vector3.zero;
            float bestDot = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * away;
                float dot = Vector3.Dot(dir, away);
                if (dot <= 0.05f || dot <= bestDot) continue;
                if (!SafeStep(me, dir, len)) continue;
                best = dir;
                bestDot = dot;
            }
            return best;
        }
    }
}
