using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Only fight what they can see or reach, and move safely in a fight. Ideas from Offline Companions Reborn by
    /// Maddhattr (MIT), written fresh for this mod.
    ///
    /// - Sight: an enemy is only picked when the villager has seen it in the last few seconds (nothing solid between its eyes
    ///   and the enemy) or it's right next to them. Hearing one behind a wall doesn't start a fight. What you told them to
    ///   attack, and whatever just hit them, still counts.
    /// - Reach: in melee, an enemy out in deep water, or one they've been chasing for 6 seconds without getting closer (a
    ///   floor above, the far side of a gap), is shot from where they stand if they carry a bow, otherwise let go for 15
    ///   seconds unless it comes at them.
    /// - Doors: a fight doesn't open doors, unless you told them to attack that enemy, or it's in a dungeon.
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
                // its middle, then its head, then its feet: one of them in sight is enough (half behind a wall or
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

        private readonly Dictionary<Character, float> m_ownerSeenAt = new Dictionary<Character, float>();
        private readonly Dictionary<Character, float> m_ownerCheckedAt = new Dictionary<Character, float>();

        /// <summary>
        /// You can see it (from your eyes, checked at most every 0.4 s per enemy). An enemy after you or one of your
        /// villagers that you can see counts as seen by your villagers too: they know what's going for you, even when a
        /// bush or a rise hides it from where they stand.
        /// </summary>
        private bool OwnerSees(Character c, Character owner)
        {
            if (owner == null) return false;
            float now = Time.time;
            if (!m_ownerCheckedAt.TryGetValue(c, out float at) || now - at > 0.4f)
            {
                m_ownerCheckedAt[c] = now;
                Vector3 eye = owner.GetEyePoint();
                if (!Physics.Linecast(eye, c.GetCenterPoint(), Mover.SolidMask, QueryTriggerInteraction.Ignore)
                    || !Physics.Linecast(eye, c.GetTopPoint() - Vector3.up * 0.2f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) m_ownerSeenAt[c] = now;
            }
            return m_ownerSeenAt.TryGetValue(c, out float seen) && now - seen < 4f;
        }

        /// <summary>
        /// After you or one of your villagers, within 40 m of this villager, and you can see it. In a dungeon, one after
        /// you or a friend within 25 m counts whoever sees it: round the corner of a crypt is still the same fight, and the
        /// dungeon's walked ground (DungeonWays) takes them there.
        /// </summary>
        private bool SharedSight(Threats.Entry e, Character owner)
        {
            if (e.Target == null || owner == null || Dist(e.C) > 40f) return false;
            if (e.Target != owner && !IsAlly(e.Target)) return false;
            if (DungeonWays.Inside(V.transform.position) && Dist(e.C) <= 25f) return true;
            return OwnerSees(e.C, owner);
        }

        /// <summary>May this villager pick this enemy (what you ordered and what just hit it are checked before this).</summary>
        private bool Engageable(Character c)
        {
            if (c == null) return false;
            if (Skipped(c)) return false;
            if (!SightOn) return true;
            return Dist(c) <= 3f || SeenRecently(c);
        }

        /// <summary>Drops the enemies it can't see or get at from this decision's list.</summary>
        private void FilterReachable(List<Threats.Entry> near, Character owner)
        {
            if (m_seenAt.Count > 64) { m_seenAt.Clear(); m_checkedAt.Clear(); }
            if (m_ownerSeenAt.Count > 64) { m_ownerSeenAt.Clear(); m_ownerCheckedAt.Clear(); }
            if (m_skipUntil.Count > 32) m_skipUntil.Clear();
            bool sightOnly = SightOn && V.CurrentMode != Villager.Mode.Work; // workers and guards keep to their own eyes
            for (int i = near.Count - 1; i >= 0; i--)
            {
                Character c = near[i].C;
                if (c == m_lastAttacker && Time.time - m_lastHitAt < 5f) continue; // it's hitting them: it's there
                if (Engageable(c)) continue;
                if (sightOnly && !Skipped(c) && SharedSight(near[i], owner)) continue; // you can see it going for you or a friend
                if (near[i].Target != null) m_unseenBusy = true; // test builds: one on someone, hidden from this villager
                near.RemoveAt(i);
            }
        }
        private bool m_unseenBusy;

        private static bool OutInDeepWater(Character c)
        {
            try { return c.IsSwimming(); } catch { return false; }
        }

        /// <summary>
        /// Melee can't get at it: out in deep water. Also when the villager is swimming too (nobody can swing a
        /// weapon while swimming, so following it out only ends in "swimming to the shore").
        /// </summary>
        private bool MeleeCantReach(Character c) => SightOn && OutInDeepWater(c);

        /// <summary>It can't get at this enemy in melee: shoot it from here with a bow, or let it go for a while.</summary>
        private void CantReach(Character c)
        {
            if (c == null) return;
            bool ordered = c == Orders.AttackTarget(V);
            if (V.PackReady && CombatRole.BestRanged(V.Pack.GetAllItems()) != null)
            {
                bool first = m_shootFrom != c;
                m_shootFrom = c;
                if (first) EquipForFight(Dist(c));
                if (V.m_humanoid.InAttack() || CombatRole.IsRanged(V.m_humanoid.GetCurrentWeapon())) return;
                // the weapon you picked for them stays in hand, bow in the pack or not: they can't shoot it either
            }
            if (ThrowInstead(c)) return; // a spear, with another weapon to fight on with
            if (ordered) return; // you said attack: keep trying
            FightLog.GuardStep(V, "let one go for a while: got no closer");
            m_skipUntil[c] = Time.time + (Bold ? 2f : 15f); // in a dungeon it's soon back at it, by another way
            if (c == Target) { Target = null; m_hitFlag = true; }
        }

        /// <summary>Each melee frame while closing in: no closer in 6 s means it can't get there.</summary>
        private void ChaseProgress(float d)
        {
            if (!SightOn) return;
            if (Target != m_chaseTarget) { m_chaseTarget = Target; m_chaseBest = d; m_chaseBestAt = Time.time; return; }
            if (d < m_chaseBest - 0.75f) { m_chaseBest = d; m_chaseBestAt = Time.time; return; }
            if (Time.time - m_chaseBestAt > (m_forYou ? 12f : 6f)) // longer after what you're fighting
            {
                m_chaseBestAt = Time.time;
                m_chaseBest = d;
                CantReach(Target);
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
