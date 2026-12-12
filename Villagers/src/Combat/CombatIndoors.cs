using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.38.0: breaking off a fight and fighting indoors. Ideas from Offline Companions Reborn by Maddhattr (MIT), written
    /// fresh for this mod.
    ///
    /// - Break off: the wheel's "Break off", or calling followers back with G, makes them leave the fight and come back to
    ///   you for `BreakOffSeconds`. Only an enemy that is hitting them right now, up close, is still fought.
    /// - Indoors (inside a dungeon, or under a roof): only enemies that are already after someone (you, a villager, another
    ///   player) are picked, so a sleeping draugr in the next room stays asleep. What you told them to attack, and whatever
    ///   hits them, still count.
    /// - In a dungeon, a following villager only goes after enemies within `DefendRange` of you, so it doesn't run off down a
    ///   corridor into the next room.
    /// </summary>
    internal partial class CombatDriver
    {
        private float m_roofCheckedAt = -10f;
        private bool m_underRoof;

        /// <summary>The one enemy a break-off still fights: hitting them in the last 3 s and within 3 m.</summary>
        private Character BreakOffKeeps()
        {
            if (m_lastAttacker == null || !m_lastAttacker || m_lastAttacker.IsDead()) return null;
            if (Time.time - m_lastHitAt > 3f || Dist(m_lastAttacker) > 3f) return null;
            return m_lastAttacker;
        }

        private static bool InDungeon(Character c)
        {
            if (c == null) return false;
            try { return c.InInterior(); } catch { return false; }
        }

        /// <summary>A roof over them (checked at most every 2 s).</summary>
        private bool UnderRoof()
        {
            if (Time.time - m_roofCheckedAt < 2f) return m_underRoof;
            m_roofCheckedAt = Time.time;
            try
            {
                Cover.GetCoverForPoint(V.m_humanoid.GetCenterPoint(), out float _, out bool roof);
                m_underRoof = roof;
            }
            catch { m_underRoof = false; }
            return m_underRoof;
        }

        /// <summary>Indoors: drops enemies that aren't after anyone, and in a dungeon those too far from the owner.</summary>
        private void FilterIndoors(List<Threats.Entry> near, Character owner, Villager.Mode mode)
        {
            if (!VillagerConfig.IndoorFights.Value || near.Count == 0) return;
            bool dungeon = InDungeon(V.m_humanoid) || InDungeon(owner);
            if (!dungeon && !UnderRoof()) return;
            float defend = Mathf.Max(3f, VillagerConfig.DefendRange.Value);
            bool leash = dungeon && owner != null && mode == Villager.Mode.Follow;
            for (int i = near.Count - 1; i >= 0; i--)
            {
                Threats.Entry e = near[i];
                if (e.C == m_lastAttacker && Time.time - m_lastHitAt < 5f) continue; // it's hitting them
                if (e.Target == null) { near.RemoveAt(i); continue; }              // not after anyone: leave it be
                if (leash && Vector3.Distance(e.C.transform.position, owner.transform.position) > defend
                    && e.Target != V.m_humanoid) near.RemoveAt(i);
            }
        }
    }
}
