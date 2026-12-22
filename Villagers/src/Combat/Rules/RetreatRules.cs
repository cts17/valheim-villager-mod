// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>Why a villager is backing off from its fight.</summary>
    internal enum RetreatWhy : byte
    {
        None,
        Hurt,        // below its usual share of health (25 %; Confident 12 %, Nervous 40 %, Berserker 10 %)
        OneMoreHit,  // above that, but one more hit as big as its worst lately (or as an enemy here is known to land)
                     // would put it down
    }

    /// <summary>A villager's retreat: on or off, why, and when it may next back off.</summary>
    internal struct RetreatState
    {
        public RetreatWhy Why;
        public float Until;   // it goes back in at this time
        public float NextAt;  // it may back off again from this time (one retreat a minute)
        public bool On => Why != RetreatWhy.None;
    }

    /// <summary>What the retreat rules saw this decision, for the fight log.</summary>
    internal enum RetreatChange : byte
    {
        Same,
        Started,
        Ended,
        WantedTooSoon, // it would back off, but it backed off less than RetreatCooldown ago
    }

    /// <summary>
    /// When a hurt villager backs off. Besides its usual health line, it reads its own last hits: if one more as big as
    /// the worst it took lately would knock it out, it backs off now, before that hit comes. A troll's log or the
    /// Elder's stomp can take a villager from well above 25 % to down in one blow.
    /// </summary>
    internal static class RetreatRules
    {
        /// <summary>One more hit this much bigger than the worst lately would still leave it standing: it fights on.</summary>
        public const float HitMargin = 1.15f;
        /// <summary>The hits it reads: those taken in the last this many seconds.</summary>
        public const float HitMemory = 12f;
        /// <summary>A retreat for being hurt ends early once it's this far above its line.</summary>
        public const float HealedMargin = 0.15f;

        /// <summary>Hits an attack must land before its biggest counts as known.</summary>
        public const int HitsToKnow = 2;
        /// <summary>Known big hits count from enemies this close (its pick, or one after it).</summary>
        public const float ThreatReach = 10f;

        /// <summary>The game's damage factor for a creature's stars (Attack.GetLevelDamageFactor): 1, 1.5, 2...</summary>
        public static float LevelFactor(int level) => 1f + (level > 1 ? level - 1 : 0) * 0.5f;

        /// <summary>A hit as a no-star creature's would be.</summary>
        public static float BaseHit(float damage, int level) => damage / LevelFactor(level);

        /// <summary>The game's armor (HitData.DamageTypes.ApplyArmor), on a hit's total.</summary>
        public static float ArmorCut(float dmg, float armor)
        {
            if (dmg <= 0f) return 0f;
            if (armor <= 0f) return dmg;
            float d = Math.Max(0f, Math.Min(1f, dmg / (armor * 4f))) * dmg;
            if (armor < dmg / 2f) d = dmg - armor;
            return d;
        }

        /// <summary>
        /// The biggest hit an enemy close by (its pick, or one after it, within ThreatReach) is known to land, through
        /// this villager's armor. KnownHit is before armor, for the enemy's own stars.
        /// </summary>
        public static float KnownThreat(TargetSituation s, int pick, float armor)
        {
            float worst = 0f;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || e.Dead || e.KnownHit <= 0f || e.Dist > ThreatReach) continue;
                if (i != pick && !e.AfterMe) continue;
                float d = ArmorCut(e.KnownHit, armor);
                if (d > worst) worst = d;
            }
            return worst;
        }

        /// <summary>One more hit like the worst lately would put it down.</summary>
        public static bool OneHitFromDown(float hp, float worstHit) => worstHit > 0f && hp <= worstHit * HitMargin;

        /// <summary>
        /// Starts or ends a retreat. hp and maxHp its health; low its health line (a share); worstHit the biggest hit it
        /// took in the last HitMemory seconds (0: none); seconds and cooldown the options (seconds 0: never backs off).
        /// </summary>
        public static RetreatChange Update(ref RetreatState st, float now, float hp, float maxHp, float low, float worstHit,
            float seconds, float cooldown)
        {
            float share = maxHp > 0f ? hp / maxHp : 1f;
            bool oneHit = OneHitFromDown(hp, worstHit);
            if (st.On && (now >= st.Until || (share > low + HealedMargin && !oneHit)))
            {
                st.Why = RetreatWhy.None;
                return RetreatChange.Ended; // back in: the next decision may back off again
            }
            if (st.On || seconds <= 0f) return RetreatChange.Same;
            bool hurt = share < low;
            if (!hurt && !oneHit) return RetreatChange.Same;
            if (now < st.NextAt) return RetreatChange.WantedTooSoon;
            st.Why = hurt ? RetreatWhy.Hurt : RetreatWhy.OneMoreHit;
            st.Until = now + seconds;
            st.NextAt = now + (cooldown > 0f ? cooldown : 0f);
            return RetreatChange.Started;
        }

        /// <summary>
        /// It backs off while a retreat is on. A tank holds its ground when merely hurt, except against a heavy hitter
        /// (a troll, a boss); one hit from going down, it backs off from anything.
        /// </summary>
        public static bool BacksOff(RetreatState st, bool tank, bool heavyTarget) =>
            st.On && (!tank || heavyTarget || st.Why == RetreatWhy.OneMoreHit);
    }
}
