using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.112.0: what kind of weapon an item is, read from the item's own data (skill type, one or two hands, its attacks),
    /// so weapons from other mods (Valheim Armoury and the like) sort themselves the same way as the game's.
    ///  - The skill type decides the kind: knives, clubs (maces, clubs, sledges), axes, swords, spears, polearms
    ///    (atgeirs), bows, crossbows, magic. Two hands turns a sword, axe or club into a greatsword, battleaxe or sledge.
    ///  - A skill type the game doesn't have (a mod's own skill) is read from the attacks instead: a thrown or shot
    ///    attack with ammo is ranged, one that costs eitr is magic, anything else is melee of type Other.
    ///  - Reach is the primary attack's own range, kept to sensible bounds per kind (long weapons up to 3.5 m).
    ///  - The secondary attack's use is read from the attack itself: thrown and used up = a throw (spears), an area
    ///    attack = for crowds (atgeir spin), knives lunge, maces and swords open with it, the rest punish a stagger.
    /// All of it is read without allocating, so it's fine every frame.
    /// </summary>
    internal static class WeaponKind
    {
        public enum Kind { None, Unarmed, Knife, Club, Axe, Sword, Spear, Polearm, Greatsword, Battleaxe, Sledge, Bow, Crossbow, Magic, Other }

        public enum Second { None, Opener, Punish, Crowd, Lunge, Throw }

        public static Kind Of(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared == null) return Kind.None;
            ItemDrop.ItemData.SharedData s = w.m_shared;
            bool two = s.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon || s.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft;
            switch (s.m_skillType)
            {
                case Skills.SkillType.Knives: return Kind.Knife;
                case Skills.SkillType.Clubs: return two ? Kind.Sledge : Kind.Club;
                case Skills.SkillType.Axes: return two ? Kind.Battleaxe : Kind.Axe;
                case Skills.SkillType.Swords: return two ? Kind.Greatsword : Kind.Sword;
                case Skills.SkillType.Spears: return Kind.Spear;
                case Skills.SkillType.Polearms: return Kind.Polearm;
                case Skills.SkillType.Bows: return Kind.Bow;
                case Skills.SkillType.Crossbows: return Kind.Crossbow;
                case Skills.SkillType.ElementalMagic:
                case Skills.SkillType.BloodMagic: return Kind.Magic;
                case Skills.SkillType.Unarmed: return Kind.Unarmed;
            }
            // A mod's own skill, or none: go by the attack.
            Attack a = s.m_attack;
            if (a != null && a.m_attackEitr > 0f) return Kind.Magic;
            if (a != null && a.m_attackType == Attack.AttackType.Projectile && !string.IsNullOrEmpty(s.m_ammoType)) return Kind.Bow;
            if (s.m_itemType == ItemDrop.ItemData.ItemType.Bow) return Kind.Bow;
            return Kind.Other;
        }

        public static bool Melee(Kind k) => k != Kind.None && k != Kind.Bow && k != Kind.Crossbow && k != Kind.Magic;

        public static bool Long(Kind k) => k == Kind.Spear || k == Kind.Polearm;

        public static bool TwoHanded(ItemDrop.ItemData w) => w != null &&
            (w.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
             || w.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
             || w.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow);

        /// <summary>A mod's ranged weapon with its own skill (bows and crossbows are found by skill).</summary>
        public static bool ModRanged(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared == null || Known(w.m_shared.m_skillType)) return false;
            return Of(w) == Kind.Bow;
        }

        /// <summary>A mod's magic weapon with its own skill (fights as elemental magic).</summary>
        public static bool ModMagic(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared == null || Known(w.m_shared.m_skillType)) return false;
            return Of(w) == Kind.Magic;
        }

        private static bool Known(Skills.SkillType t)
        {
            switch (t)
            {
                case Skills.SkillType.Knives: case Skills.SkillType.Clubs: case Skills.SkillType.Axes: case Skills.SkillType.Swords:
                case Skills.SkillType.Spears: case Skills.SkillType.Polearms: case Skills.SkillType.Bows: case Skills.SkillType.Crossbows:
                case Skills.SkillType.ElementalMagic: case Skills.SkillType.BloodMagic: case Skills.SkillType.Unarmed:
                case Skills.SkillType.Pickaxes:
                    return true;
            }
            return false;
        }

        // ---------- reach and swing ----------

        /// <summary>When an item says nothing of its range.</summary>
        private static float DefaultReach(Kind k)
        {
            switch (k)
            {
                case Kind.Unarmed: return 1.4f;
                case Kind.Knife: return 1.7f;
                case Kind.Sword: return 2.2f;
                case Kind.Spear: return 2.8f;
                case Kind.Polearm: return 3.0f;
                case Kind.Greatsword: case Kind.Battleaxe: case Kind.Sledge: return 2.6f;
                default: return 2.0f;
            }
        }

        private static float MaxReach(Kind k)
        {
            switch (k)
            {
                case Kind.Spear: case Kind.Polearm: return 3.5f;
                case Kind.Greatsword: case Kind.Battleaxe: case Kind.Sledge: return 3.0f;
                default: return 2.5f;
            }
        }

        /// <summary>How far this weapon's normal swing reaches (centre of the villager to the edge of its target).</summary>
        public static float Reach(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared == null) return 1.5f;
            float range = w.m_shared.m_attack != null ? w.m_shared.m_attack.m_attackRange : 0f;
            if (!VillagerConfig.WeaponAwareCombat.Value) return Mathf.Clamp(range > 0f ? range : 1.5f, 1.2f, 2.5f); // as before 0.112.0
            Kind k = Of(w);
            if (range <= 0f) range = DefaultReach(k);
            return Mathf.Clamp(range, 1.2f, MaxReach(k));
        }

        /// <summary>How far off straight ahead the target may be when it swings: wide for sweeps, narrow for stabs.</summary>
        public static float SwingAngle(Kind k)
        {
            if (!VillagerConfig.WeaponAwareCombat.Value) return 25f;
            switch (k)
            {
                case Kind.Knife: case Kind.Unarmed: return 20f;
                case Kind.Spear: return 15f;
                case Kind.Polearm: return 40f;
                case Kind.Greatsword: return 35f;
                case Kind.Battleaxe: return 45f;
                case Kind.Sledge: return 60f;
                default: return 25f;
            }
        }

        /// <summary>
        /// A rough weight for how much a weapon of this kind deals over a fight, next to its damage per hit: quick knives
        /// a bit more, slow two-handers a bit less. Used to pick between weapons of different kinds.
        /// </summary>
        public static float PaceFactor(Kind k)
        {
            switch (k)
            {
                case Kind.Knife: return 1.25f;
                case Kind.Sword: return 1.05f;
                case Kind.Polearm: return 0.95f;   // hits several at once, slowly
                case Kind.Greatsword: return 0.95f;
                case Kind.Battleaxe: return 0.9f;
                case Kind.Sledge: return 0.85f;
                default: return 1f;
            }
        }

        // ---------- the secondary attack ----------

        /// <summary>What this weapon's secondary attack is good for, read from the attack.</summary>
        public static Second SecondaryUse(ItemDrop.ItemData w)
        {
            if (!VillagerConfig.WeaponAwareCombat.Value || w == null || w.m_shared == null || !w.HaveSecondaryAttack()) return Second.None;
            Attack a = w.m_shared.m_secondaryAttack;
            Kind k = Of(w);
            if (!Melee(k)) return Second.None;
            if (a.m_attackType == Attack.AttackType.Projectile) return a.m_consumeItem ? Second.Throw : Second.None;
            if (k == Kind.Knife) return Second.Lunge;
            if (a.m_attackType == Attack.AttackType.Area || k == Kind.Polearm) return Second.Crowd;
            if (k == Kind.Club || k == Kind.Sword) return Second.Opener;
            return Second.Punish;
        }

        /// <summary>Stamina for the secondary, as a share of the primary's (at least the same, at most three times).</summary>
        public static float SecondaryCostFactor(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared.m_attack == null || w.m_shared.m_secondaryAttack == null) return 1f;
            float p = w.m_shared.m_attack.m_attackStamina;
            return p > 0f ? Mathf.Clamp(w.m_shared.m_secondaryAttack.m_attackStamina / p, 1f, 3f) : 1.5f;
        }

        public static string Name(Kind k)
        {
            switch (k)
            {
                case Kind.Unarmed: return "fists";
                case Kind.Knife: return "knife";
                case Kind.Club: return "mace";
                case Kind.Axe: return "axe";
                case Kind.Sword: return "sword";
                case Kind.Spear: return "spear";
                case Kind.Polearm: return "atgeir";
                case Kind.Greatsword: return "greatsword";
                case Kind.Battleaxe: return "battleaxe";
                case Kind.Sledge: return "sledge";
                case Kind.Bow: return "bow";
                case Kind.Crossbow: return "crossbow";
                case Kind.Magic: return "staff";
                default: return "weapon";
            }
        }
    }
}
