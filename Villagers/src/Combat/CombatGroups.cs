using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Groups and flanking. Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.
    ///
    /// - Getting clear: with GroupSize or more enemies on a villager from different sides, it moves (facing them) until
    ///   they're all on one side, for a couple of seconds at most, then fights where it stands for a while.
    /// - Flanking: when its target is busy with you or someone else, a melee villager works round to the target's back
    ///   (by the side it's already on), over safe ground, then attacks. It gives up after 4 seconds and attacks from where
    ///   it is. Tanks don't flank: they stand between the enemy and the one it would hurt.
    /// </summary>
    internal partial class CombatDriver
    {
        private float m_regroupSince = -1f;
        private float m_regroupBlockedUntil;
        private Vector3 m_regroupDir;
        private float m_regroupDirUntil;

        private float m_flankSince = -1f;
        private float m_flankBlockedUntil;

        /// <summary>Attackers on it from sides more than 100 degrees apart.</summary>
        private bool Surrounded(List<Character> on)
        {
            if (on.Count < 2) return false;
            Vector3 me = V.transform.position;
            for (int i = 0; i < on.Count; i++)
                for (int j = i + 1; j < on.Count; j++)
                    if (Vector3.Angle(Flat(on[i].transform.position - me), Flat(on[j].transform.position - me)) > 100f) return true;
            return false;
        }

        /// <summary>The safe way (of eight) that leaves it furthest from its attackers, a little toward you when you're close.</summary>
        private Vector3 ClearDir(List<Character> on)
        {
            Vector3 me = V.transform.position;
            Character owner = OwnerCharacter();
            bool ownerNear = owner != null && Vector3.Distance(owner.transform.position, me) < 15f;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!SafeStep(me, dir, 2f)) continue;
                Vector3 to = me + dir * 2f;
                float nearest = float.MaxValue;
                Vector3 sum = Vector3.zero;
                foreach (Character c in on)
                {
                    nearest = Mathf.Min(nearest, Vector3.Distance(to, c.transform.position));
                    sum += Flat(c.transform.position - to);
                }
                // attackers all on one side: their directions add up instead of cancelling out
                float oneSide = on.Count > 0 ? sum.magnitude / on.Count : 0f;
                float score = nearest + oneSide * 2f + Random.Range(0f, 0.15f);
                if (ownerNear) score += 0.3f * Vector3.Dot(dir, Flat(owner.transform.position - me));
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        /// <summary>Each melee frame (not mid-combo). True = it moved to get clear of a group this frame.</summary>
        private bool GroupTick()
        {
            if (!VillagerConfig.GroupClear.Value || Role == CombatRole.Role.Tank) { m_regroupSince = -1f; return false; }
            List<Character> on = AttackersNear();
            bool surrounded = on.Count >= Mathf.Max(2, VillagerConfig.GroupSize.Value) && Surrounded(on);
            if (!surrounded || Time.time < m_regroupBlockedUntil)
            {
                if (m_regroupSince >= 0f) m_regroupBlockedUntil = Time.time + 4f; // got them on one side: fight from here a while
                m_regroupSince = -1f;
                return false;
            }
            if (m_regroupSince < 0f)
            {
                m_regroupSince = Time.time;
            }
            if (Time.time - m_regroupSince > 2.5f)
            {
                m_regroupSince = -1f;
                m_regroupBlockedUntil = Time.time + 6f; // couldn't: fight where it stands for a while
                return false;
            }
            if (Time.time >= m_regroupDirUntil)
            {
                m_regroupDir = ClearDir(on);
                m_regroupDirUntil = Time.time + 0.3f;
            }
            if (m_regroupDir == Vector3.zero) return false;
            Character nearest = null;
            float nd = float.MaxValue;
            foreach (Character c in on) { float dd = Dist(c); if (dd < nd) { nd = dd; nearest = c; } }
            SetBlock(false);
            MoveFacing(m_regroupDir, !m_recovering, nearest);
            V.SetStatus($"getting clear of {on.Count} enemies");
            return true;
        }

        /// <summary>Each melee frame (not mid-combo). True = it's working round behind its target this frame.</summary>
        private bool FlankTick(float reach)
        {
            Character t = Target;
            if (!VillagerConfig.Flanking.Value || t == null || Role == CombatRole.Role.Tank || t.IsStaggering()
                || Time.time < m_flankBlockedUntil) { m_flankSince = -1f; return false; }
            BaseAI ai = t.GetBaseAI();
            Character busyWith = ai != null ? EnemyTargets.TargetOf(t) : null; // also when another game runs it
            if (busyWith == null || busyWith == V.m_humanoid) { m_flankSince = -1f; return false; }
            List<Character> on = AttackersNear();
            if (on.Count > 1 || (on.Count == 1 && on[0] != t)) { m_flankSince = -1f; return false; }

            Vector3 me = V.transform.position;
            // closing in comes first: it only works round once it's at striking distance, never as a detour on the way
            if (Vector3.Distance(me, t.transform.position) > reach + 1f) { m_flankSince = -1f; return false; }
            Vector3 from = Flat(me - t.transform.position);
            Vector3 fwd = Flat(t.transform.forward);
            float angle = Vector3.Angle(fwd, from); // 0 = in front of it, 180 = right behind
            if (angle >= 110f) { m_flankSince = -1f; return false; } // behind it: attack

            if (m_flankSince < 0f)
            {
                m_flankSince = Time.time;
            }
            if (Time.time - m_flankSince > 2f) // a short step round, not a walk
            {
                m_flankSince = -1f;
                m_flankBlockedUntil = Time.time + 6f;
                return false;
            }
            float r = Mathf.Max(1f, reach - 0.3f);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float side = Vector3.Dot(from, right) >= 0f ? 1f : -1f;
            Vector3 goal = angle < 70f ? t.transform.position + right * side * r : t.transform.position - fwd * r;
            goal.y = me.y;
            Vector3 way = goal - me; way.y = 0f;
            float len = way.magnitude;
            if (len > 0.3f && !SafeStep(me, way / len, len))
            {
                m_flankSince = -1f;
                m_flankBlockedUntil = Time.time + 6f; // no safe way round: attack from here
                return false;
            }
            Steer(goal, 0.4f, Time.deltaTime);
            V.SetStatus($"working round behind {Name(t)}");
            return true;
        }
    }
}
