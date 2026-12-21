using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Breaking off a fight and fighting indoors. Ideas from Offline Companions Reborn by Maddhattr (MIT), written
    /// fresh for this mod.
    ///
    /// - Break off: the wheel's "Break off", or calling followers back with G, makes them leave the fight and come back to
    ///   you for `BreakOffSeconds`. Only an enemy that is hitting them right now, up close, is still fought.
    /// - Indoors (inside a dungeon, or under a roof): only enemies that are already after someone (you, a villager, another
    ///   player) are picked, so a sleeping draugr in the next room stays asleep. What you told them to attack, and whatever
    ///   hits them, still count.
    /// - In a dungeon a following villager is bolder: whatever is after you or one of yours is fought however far it is from
    ///   you, and one that's awake but hasn't noticed anyone yet is attacked too, within `DefendRange` of you and in sight.
    ///   Sleeping ones are still left alone, and so is everything idle while you sneak. In there it goes straight in: no
    ///   waiting for openings, no working round behind, no stepping back after a combo unless it's tired.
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

        /// <summary>Fighting in a dungeon as a companion: straight in, no footwork.</summary>
        private bool Bold => Companion && VillagerConfig.IndoorFights.Value && DungeonWays.Inside(V.transform.position);

        /// <summary>Awake, not after anyone, and close enough to the owner (who isn't sneaking) to be attacked first.</summary>
        private static bool FairGame(Character c, Character owner, float range)
        {
            if (owner == null || Harmless(c) || owner.IsCrouching()) return false;
            BaseAI ai = c.GetBaseAI();
            if (ai == null || ai.IsSleeping()) return false;
            return Vector3.Distance(c.transform.position, owner.transform.position) <= range;
        }

        /// <summary>Indoors: drops enemies that aren't after anyone, except in a dungeon those a companion may attack first.</summary>
        private void FilterIndoors(List<Threats.Entry> near, Character owner, Villager.Mode mode)
        {
            if (!VillagerConfig.IndoorFights.Value || near.Count == 0) return;
            bool dungeon = InDungeon(V.m_humanoid) || InDungeon(owner);
            if (!dungeon && !UnderRoof()) return;
            float defend = VillagerConfig.DefendRange.Value;
            bool first = dungeon && mode == Villager.Mode.Follow; // a companion may start the fight
            for (int i = near.Count - 1; i >= 0; i--)
            {
                Threats.Entry e = near[i];
                if (e.C == m_lastAttacker && Time.time - m_lastHitAt < 5f) continue; // it's hitting them
                if (e.Target == null && !(first && FairGame(e.C, owner, defend))) near.RemoveAt(i); // not after anyone: leave it be
            }
        }
    }
}
