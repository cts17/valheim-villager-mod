using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: weapons and arrows that suit the enemy. How hard an item hits this creature compared with a creature that
    /// takes everything normally, from the creature's own damage modifiers (a Skeleton weak to blunt, a Troll weak to
    /// pierce, a Draugr weak to fire, an Abomination resisting most): 1 = no better or worse, 2 = twice the damage.
    /// </summary>
    internal static class Matchups
    {
        /// <summary>The enemy the next weapon or ammo pick is for (set by the fight code around its pick), or null.</summary>
        internal static Character Against;

        public static float Mult(HitData.DamageModifier m)
        {
            switch (m)
            {
                case HitData.DamageModifier.VeryWeak: return 2f;
                case HitData.DamageModifier.Weak: return 1.5f;
                case HitData.DamageModifier.SlightlyWeak: return 1.25f;
                case HitData.DamageModifier.SlightlyResistant: return 0.75f;
                case HitData.DamageModifier.Resistant: return 0.5f;
                case HitData.DamageModifier.VeryResistant: return 0.25f;
                case HitData.DamageModifier.Immune:
                case HitData.DamageModifier.Ignore: return 0f;
                default: return 1f;
            }
        }

        /// <summary>The item's damage against c, over its damage against a plain target (1 when either is unknown).</summary>
        public static float Factor(ItemDrop.ItemData it, Character c)
        {
            if (it?.m_shared == null || c == null) return 1f;
            try
            {
                HitData.DamageTypes d = it.GetDamage();
                HitData.DamageModifiers m = c.m_damageModifiers;
                float plain = 0f, vs = 0f;
                void Add(float v, HitData.DamageType t) { if (v <= 0f) return; plain += v; vs += v * Mult(m.GetModifier(t)); }
                Add(d.m_blunt, HitData.DamageType.Blunt);
                Add(d.m_slash, HitData.DamageType.Slash);
                Add(d.m_pierce, HitData.DamageType.Pierce);
                Add(d.m_fire, HitData.DamageType.Fire);
                Add(d.m_frost, HitData.DamageType.Frost);
                Add(d.m_lightning, HitData.DamageType.Lightning);
                Add(d.m_poison, HitData.DamageType.Poison);
                Add(d.m_spirit, HitData.DamageType.Spirit);
                return plain > 0f ? vs / plain : 1f;
            }
            catch { return 1f; }
        }

        /// <summary>For the fight report: "blunt" etc., the item's main damage kind.</summary>
        public static string MainKind(ItemDrop.ItemData it)
        {
            HitData.DamageTypes d = it.GetDamage();
            float best = 0f; string k = "";
            void Try(float v, string n) { if (v > best) { best = v; k = n; } }
            Try(d.m_blunt, "blunt"); Try(d.m_slash, "slash"); Try(d.m_pierce, "pierce"); Try(d.m_fire, "fire");
            Try(d.m_frost, "frost"); Try(d.m_lightning, "lightning"); Try(d.m_poison, "poison"); Try(d.m_spirit, "spirit");
            return k;
        }
    }
}
