using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Who hurt whom in the last 10 s (enemies hitting you or a villager), for the party's target picks.
    /// </summary>
    internal static class DamageMemory
    {
        private class Hurt { public float At; public float Total; }
        private static readonly Dictionary<Character, Hurt> s_by = new Dictionary<Character, Hurt>();
        private static float s_pruneAt;

        public static void Record(Character attacker, float dmg)
        {
            if (attacker == null || dmg <= 0f) return;
            if (!s_by.TryGetValue(attacker, out Hurt h)) { h = new Hurt(); s_by[attacker] = h; }
            if (Time.time - h.At > 10f) h.Total = 0f;
            h.At = Time.time;
            h.Total += dmg;
            if (Time.time > s_pruneAt) Prune();
        }

        /// <summary>Damage this enemy dealt to you or a villager in the last 10 s.</summary>
        public static float Recent(Character c) =>
            c != null && s_by.TryGetValue(c, out Hurt h) && Time.time - h.At <= 10f ? h.Total : 0f;

        private static void Prune()
        {
            s_pruneAt = Time.time + 15f;
            var gone = new List<Character>();
            foreach (KeyValuePair<Character, Hurt> kv in s_by)
                if (kv.Key == null || Time.time - kv.Value.At > 10f) gone.Add(kv.Key);
            foreach (Character c in gone) s_by.Remove(c);
        }

        public static void ResetWorld() => s_by.Clear();
    }

    internal partial class CombatDriver
    {
        // ---------- the party planner's weights ----------

        /// <summary>
        /// How much further away an enemy counts for this villager's pick (1 = as far as it is): melee leaves an enemy two
        /// others are already on for one nobody is; whatever hurt you or a villager in the last 10 s comes sooner; an
        /// archer goes for enemy archers and casters, and for anything running off hurt.
        /// </summary>
        private float PickWeight(Character c, out float add)
        {
            add = 0f;
            float mult = 1f;
            bool ranged = Role == CombatRole.Role.Archer || Role == CombatRole.Role.Mage;
            if (!ranged && Role != CombatRole.Role.Tank)
            {
                int on = 0;
                ZDOID enemy = IdOf(c);
                foreach (Villager o in Villager.Instances) // also a friend's villagers, run on their game (CombatCoop)
                    if (o != null && o != V && FightingIt(o, enemy, out CombatRole.Role r) && r != CombatRole.Role.Archer && r != CombatRole.Role.Mage) on++;
                if (on >= 2) add += 4f * (on - 1);
            }
            if (DamageMemory.Recent(c) > 0f) mult *= 0.8f;
            mult *= StaggerWeight(c, ranged); // reeling: double damage, so everyone leans to it
            // in a dungeon, melee goes for the enemy archers that shoot over their front line (a skeleton archer
            // behind the swords); one shooting at this villager without a shield, sooner still
            if (Role == CombatRole.Role.Melee && ShootsBack(c) && InDungeon(V.m_humanoid)) mult *= 0.5f;
            if (!ranged && c == m_lastAttacker && Time.time - m_lastHitAt < 6f && ShootsBack(c) && !HasShield()) mult *= 0.5f;
            if (Role == CombatRole.Role.Archer)
            {
                if (ShootsBack(c)) mult *= 0.6f;
                else if (RunningOff(c)) mult *= 0.7f;
            }
            return mult;
        }

        /// <summary>A shield in its hand.</summary>
        private bool HasShield()
        {
            ItemDrop.ItemData b = V.m_humanoid.GetCurrentBlocker();
            return b != null && b.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
        }

        /// <summary>An enemy with a bow, a thrown or spat attack, or a spell.</summary>
        private static bool ShootsBack(Character c)
        {
            if (!(c is Humanoid h)) return false;
            try
            {
                ItemDrop.ItemData w = h.GetCurrentWeapon();
                Attack a = w?.m_shared?.m_attack;
                return a != null && (a.m_attackType == Attack.AttackType.Projectile || a.m_attackProjectile != null || CombatRole.IsRanged(w));
            }
            catch { return false; }
        }

        /// <summary>Hurt (under 35 %) and moving away from this villager.</summary>
        private bool RunningOff(Character c)
        {
            if (c.GetMaxHealth() <= 0f || c.GetHealth() / c.GetMaxHealth() > 0.35f) return false;
            Vector3 v = c.GetVelocity(); v.y = 0f;
            return Vector3.Dot(v, Flat(c.transform.position - V.transform.position)) > 1.5f;
        }

        // ---------- jumping on a stagger ----------

        /// <summary>A melee villager: the nearest staggered enemy within 4 m, still a fighter, or null.</summary>
        private Character StaggeredNear(List<Threats.Entry> near)
        {
            if (Role == CombatRole.Role.Archer || Role == CombatRole.Role.Mage || Role == CombatRole.Role.Healer) return null;
            Character best = null;
            float bestD = 4f;
            foreach (Threats.Entry e in near)
            {
                if (e.C == null || e.C.IsDead() || Harmless(e.C) || !e.C.IsStaggering()) continue;
                float d = Dist(e.C);
                if (d < bestD) { bestD = d; best = e.C; }
            }
            return best;
        }

        // ---------- something in the way ----------
        private Vector3 m_ubPos, m_ubSpot;
        private float m_ubAt, m_ubUntil;
        private int m_ubStuck;

        /// <summary>
        /// Going for its enemy but not getting anywhere for a second (a rock, a cart, a crowd): a step of 2.5 m to the side
        /// that's clear, then on again. True while it's stepping round.
        /// </summary>
        private bool UnblockTick(float dt)
        {
            Vector3 me = V.transform.position;
            if (Time.time < m_ubUntil)
            {
                if (Vector3.Distance(me, m_ubSpot) > 0.6f) { Steer(m_ubSpot, 0.4f, dt); return true; }
                m_ubUntil = 0f;
                return false;
            }
            if (Time.time - m_ubAt < 0.5f) return false;
            float moved = Geo.FlatLen(me - m_ubPos);
            m_ubPos = me;
            bool fresh = Time.time - m_ubAt > 1.5f; // not checked lately: this is the first sample
            m_ubAt = Time.time;
            // stuck only when it means to go somewhere: its goal well away, not swinging, blocking, rolling or held
            bool wants = m_hasGoal && Geo.FlatLen(m_goal - me) > 2f;
            if (fresh || !wants || moved > 0.35f || V.m_humanoid.InAttack() || m_blocking || Time.time < m_dodgeUntil
                || V.m_humanoid.IsStaggering()) { m_ubStuck = 0; return false; }
            if (++m_ubStuck < 3) return false; // 1.5 s without getting anywhere
            m_ubStuck = 0;
            Vector3 to = Flat(Target.transform.position - me);
            foreach (float a in new[] { 60f, -60f, 100f, -100f })
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * to;
                Vector3 spot = me + dir * 2.5f;
                if (!Mover.Clear(me, spot) || !SafeGround(spot)) continue;
                m_ubSpot = spot;
                m_ubUntil = Time.time + 0.9f;
                Steer(spot, 0.4f, dt);
                return true;
            }
            return false;
        }

        // ---------- heading off ----------

        /// <summary>Where to run for an enemy on the move: where it will be when this villager gets there (up to 1.2 s on).</summary>
        private Vector3 HeadOff(Vector3 stand, float d, float reach)
        {
            if (!Tactics || d <= reach + 1f) return stand;
            Vector3 v = Target.GetVelocity(); v.y = 0f;
            if (v.sqrMagnitude < 1.5f * 1.5f) return stand;
            Vector3 ahead = stand + v * Mathf.Clamp(d / 6f, 0f, 1.2f);
            if (!SafeGround(ahead) || (Bold && !Mover.Clear(stand, ahead))) return stand; // not into a wall
            return ahead;
        }

        // ---------- scored standing spots ----------
        private Vector3 m_spot, m_spotTargetPos;
        private float m_spotAt;
        private Character m_spotFor;
        // the bow's own, kept apart: an archer that drew its sword reused a spot 12 m out and walked off
        private Vector3 m_bowSpot, m_bowSpotTargetPos;
        private float m_bowSpotAt;
        private Character m_bowSpotFor;
        private static readonly float[] s_ring = { 0f, 30f, 60f, 90f, 120f, 150f, 180f, 210f, 240f, 270f, 300f, 330f };

        /// <summary>
        /// Melee: of 12 spots round the enemy at striking distance, the best: safe ground and no danger zone (or not at all),
        /// then near where it wants to stand (its own angle, off a big swinger's front), close to where it is, not within
        /// a second enemy's reach, not on top of a friend, with room to roll either side. Only spots the enemy could step
        /// to in a straight line count: in a crypt corridor most of the ring is in or behind the walls. Kept 0.5 s.
        /// </summary>
        private Vector3 ScoredMeleeSpot(Vector3 t, Vector3 want, float r)
        {
            if (m_spotFor == Target && Time.time - m_spotAt < 0.5f && Geo.FlatLen(t - m_spotTargetPos) < 1.5f) return m_spot;
            m_spotFor = Target; m_spotAt = Time.time; m_spotTargetPos = t;
            Vector3 me = V.transform.position;
            float best = float.MinValue;
            Vector3 bestSpot = Vector3.zero;
            foreach (float a in s_ring)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 spot = t + dir * r;
                if (!SafeGround(spot) || DangerZones.At(spot, 0.3f, out _, out _) != null) continue;
                if (!Mover.Clear(t, spot)) continue; // in or behind a wall
                float score = 4f * Vector3.Dot(dir, want) - 0.3f * Geo.FlatLen(spot - me);
                foreach (Threats.Entry e in m_near)
                    if (e.C != null && e.C != Target && !e.C.IsDead() && !Harmless(e.C) && Geo.FlatLen(e.C.transform.position - spot) < 3.5f) score -= 4f;
                foreach (Villager o in Villager.Instances)
                    if (o != null && o != V && Geo.FlatLen(o.transform.position - spot) < 1.5f) score -= 3f;
                if (score <= best) continue;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (Mover.Clear(spot, spot + side * 2.5f)) score += 1f;
                if (Mover.Clear(spot, spot - side * 2.5f)) score += 1f;
                if (score > best) { best = score; bestSpot = spot; }
            }
            m_spot = bestSpot;
            return bestSpot;
        }

        /// <summary>
        /// An archer: of spots round the enemy at its shooting distance (within 90 degrees of where it stands), the best: a
        /// clear line from there, higher ground, close to where it is, out of other enemies' way. Kept 1 s. Zero: none.
        /// </summary>
        private Vector3 ScoredBowSpot(Vector3 t, float far)
        {
            if (m_bowSpotFor == Target && Time.time - m_bowSpotAt < 1f && Geo.FlatLen(t - m_bowSpotTargetPos) < 3f) return m_bowSpot;
            m_bowSpotFor = Target; m_bowSpotAt = Time.time; m_bowSpotTargetPos = t;
            Vector3 me = V.transform.position;
            Vector3 from = Flat(me - t);
            if (from.sqrMagnitude < 0.01f) from = Vector3.forward;
            float best = float.MinValue;
            Vector3 bestSpot = Vector3.zero;
            foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 90f, -90f })
            {
                Vector3 spot = t + (Quaternion.Euler(0f, a, 0f) * RangedSpread(from)) * far;
                if (!Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                spot = hit.point;
                if (!SafeGround(spot) || DangerZones.At(spot, 0.3f, out _, out _) != null) continue;
                float score = -0.3f * Geo.FlatLen(spot - me) + Mathf.Clamp(0.25f * (spot.y - t.y), -1f, 3f);
                foreach (Threats.Entry e in m_near)
                    if (e.C != null && e.C != Target && !e.C.IsDead() && !Harmless(e.C) && Geo.FlatLen(e.C.transform.position - spot) < 8f) score -= 4f;
                if (score + 6f <= best) continue;
                if (ClearBowLine(spot, Target)) score += 6f;
                if (score > best) { best = score; bestSpot = spot; }
            }
            m_bowSpot = bestSpot;
            return bestSpot;
        }
    }
}
