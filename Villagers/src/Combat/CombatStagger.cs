using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The stagger meter. Every hit fills an enemy's meter (heavy blows more); full, it reels, and a reeling enemy takes
    /// double damage. The meter is only kept on the game that runs the enemy, so this reads it there and nowhere else.
    /// - Nearly full: a melee villager uses its heavy blow, when that staggers harder than the quick one, to tip it over.
    /// - Reeling: the whole party's picks lean to it (archers and mages too), not just melee standing next to it.
    /// </summary>
    internal partial class CombatDriver
    {
        private const float NearlyStaggered = 0.65f;

        /// <summary>How full its stagger meter is (0 to 1), or -1 when that isn't known here (another game runs it, or it can't reel).</summary>
        internal static float StaggerShare(Character c)
        {
            if (c == null || !RunHere(c)) return -1f;
            try
            {
                if (c.GetStaggerTreshold() <= 0f) return -1f;
                return c.GetStaggerPercentage();
            }
            catch { return -1f; }
        }

        /// <summary>The weapon's heavy blow fills the meter faster than its quick swing.</summary>
        private static bool HeavyStaggers(ItemDrop.ItemData w)
        {
            Attack first = w?.m_shared?.m_attack, second = w?.m_shared?.m_secondaryAttack;
            if (first == null || second == null || string.IsNullOrEmpty(second.m_attackAnimation)) return false;
            float a = first.m_damageMultiplier * Mathf.Max(0.01f, first.m_staggerMultiplier);
            float b = second.m_damageMultiplier * Mathf.Max(0.01f, second.m_staggerMultiplier);
            return b > a * 1.2f;
        }

        /// <summary>Its target is nearly reeling and the heavy blow would tip it over.</summary>
        private bool TipOver(ItemDrop.ItemData w)
        {
            if (Target == null || Target.IsStaggering() || !HeavyStaggers(w)) return false;
            if (StaggerShare(Target) < NearlyStaggered) return false;
            FightLog.GuardStep(V, "heavy blow: its stagger meter is nearly full");
            return true;
        }

        /// <summary>For the party's picks: a reeling enemy counts as nearer (half as far), one nearly reeling a little nearer for melee.</summary>
        private float StaggerWeight(Character c, bool ranged)
        {
            if (c == null) return 1f;
            if (c.IsStaggering()) return 0.5f;
            return !ranged && StaggerShare(c) >= NearlyStaggered ? 0.8f : 1f;
        }
    }
}
