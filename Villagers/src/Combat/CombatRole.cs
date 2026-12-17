using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 6: a villager's fighting role. You pick it (in their panel or on the companion wheel), but the gear in their pack decides whether
    /// they can play it: a Tank needs a shield, an Archer a bow or crossbow and ammo, a Mage a staff and eitr from food,
    /// a Healer healing meads or a support staff. Without the gear they fight as Melee, and the hover says why.
    ///
    /// 0.112.0: a villager whose role was never set is on Auto: it plays the role its gear suits (see AutoPick), and the
    /// panels say "Auto (Archer)". The role key cycles through Auto too. Weapon picks weigh the kind of weapon and the
    /// role: a tank takes a one-handed weapon to go with its shield, a backup weapon for an archer, mage or healer is
    /// preferably one-handed, and quick weapons count for a little more than their damage per hit.
    /// </summary>
    internal static class CombatRole
    {
        public enum Role { Melee = 0, Tank = 1, Archer = 2, Mage = 3, Healer = 4 }
        public const int Count = 5;
        internal static readonly int K_Role = "vlg_crole".GetStableHashCode();   // "vlg_role" is the building sign's key

        /// <summary>0.112.0: the role key's value: -1 = never set or set back to Auto.</summary>
        public const int AutoValue = -1;

        public static int Raw(Villager v) => v.IsValid ? Mathf.Clamp(v.Zdo.GetInt(K_Role, AutoValue), AutoValue, Count - 1) : 0;

        /// <summary>On Auto: the role comes from what they carry.</summary>
        public static bool IsAuto(Villager v) => VillagerConfig.AutoRole.Value && Raw(v) < 0;

        /// <summary>The role they play by choice: yours, or on Auto the one their gear suits.</summary>
        public static Role Chosen(Villager v)
        {
            int raw = Raw(v);
            if (raw >= 0) return (Role)raw;
            return VillagerConfig.AutoRole.Value ? AutoPick(v) : Role.Melee;
        }

        /// <summary>"Archer", or "Auto (Archer)" on Auto.</summary>
        public static string Label(Villager v) => IsAuto(v) ? "Auto (" + Name(Chosen(v)) + ")" : Name(Chosen(v));

        /// <summary>
        /// 0.112.0: the role a villager's gear suits: a staff and eitr food = Mage, a support staff = Healer, a bow or
        /// crossbow with ammo = Archer, a tower shield (no parry bonus) = Tank, otherwise Melee. Healing meads alone don't
        /// make a healer (everyone carries some).
        /// </summary>
        public static Role AutoPick(Villager v)
        {
            if (v == null || !v.PackReady) return Role.Melee;
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            if (v.m_food != null && v.m_food.MaxEitr > 0f && BestStaff(items, Skills.SkillType.ElementalMagic) != null) return Role.Mage;
            if (BestStaff(items, Skills.SkillType.BloodMagic) != null) return Role.Healer;
            if (BestRanged(items) != null) return Role.Archer;
            ItemDrop.ItemData shield = BestShield(items);
            if (shield != null && shield.m_shared.m_timedBlockBonus <= 1.05f) return Role.Tank;
            return Role.Melee;
        }

        public static string Name(Role r)
        {
            switch (r)
            {
                case Role.Tank: return "Tank";
                case Role.Archer: return "Archer";
                case Role.Mage: return "Mage";
                case Role.Healer: return "Healer";
                default: return "Melee";
            }
        }

        /// <summary>The role they actually play with the gear they carry, and why it differs from the chosen one.</summary>
        public static Role Effective(Villager v, out string why)
        {
            why = "";
            Role r = Chosen(v);
            if (r == Role.Melee || !v.PackReady) return Role.Melee;
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            switch (r)
            {
                case Role.Tank:
                    if (BestShield(items) != null) return r;
                    why = "no shield"; break;
                case Role.Archer:
                    if (BestRanged(items) != null) return r;
                    why = "no bow or crossbow with ammo"; break;
                case Role.Mage:
                    if (BestStaff(items, Skills.SkillType.ElementalMagic) == null) { why = "no staff"; break; }
                    if (v.m_food.MaxEitr <= 0f) { why = "no eitr food"; break; }
                    return r;
                case Role.Healer:
                    if (HealingMeads(items).Any() || BestStaff(items, Skills.SkillType.BloodMagic) != null) return r;
                    why = "no healing meads or support staff"; break;
            }
            return Role.Melee;
        }

        public static Role Effective(Villager v) => Effective(v, out _);

        // ---------- gear ----------

        private static bool Usable(ItemDrop.ItemData it) => !it.m_shared.m_useDurability || it.m_durability > 0f;

        public static ItemDrop.ItemData BestShield(List<ItemDrop.ItemData> items) => GearUtil.BestShield(items); // 0.101.1: one score for every pick

        public static ItemDrop.ItemData AmmoFor(List<ItemDrop.ItemData> items, ItemDrop.ItemData weapon)
        {
            // 0.124.4: with an enemy in mind (Matchups.Against), the arrows that hurt it most; otherwise the first, as before
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (it.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo || it.m_shared.m_ammoType != weapon.m_shared.m_ammoType) continue;
                if (Matchups.Against == null) return it;
                float score = it.GetDamage().GetTotalDamage() * Matchups.Factor(it, Matchups.Against);
                if (best == null || score > bestScore) { best = it; bestScore = score; }
            }
            return best;
        }

        public static bool IsRanged(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_skillType == Skills.SkillType.Bows || it.m_shared.m_skillType == Skills.SkillType.Crossbows
             || WeaponKind.ModRanged(it)); // 0.112.0: a mod's bow with its own skill

        public static bool IsStaff(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_skillType == Skills.SkillType.ElementalMagic || it.m_shared.m_skillType == Skills.SkillType.BloodMagic
             || WeaponKind.ModMagic(it)); // 0.112.0: a mod's staff with its own skill

        /// <summary>The staff fits this kind of magic (a mod's own magic skill counts as elemental).</summary>
        private static bool StaffFor(ItemDrop.ItemData it, Skills.SkillType skill) =>
            it.m_shared.m_skillType == skill || (skill == Skills.SkillType.ElementalMagic && WeaponKind.ModMagic(it));

        public static ItemDrop.ItemData BestRanged(List<ItemDrop.ItemData> items)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (!IsRanged(it) || !Usable(it) || AmmoFor(items, it) == null) continue;
                float score = GearUtil.WeaponScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        public static ItemDrop.ItemData BestStaff(List<ItemDrop.ItemData> items, Skills.SkillType skill)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (!it.IsWeapon() || !StaffFor(it, skill) || !Usable(it)) continue;
                float score = GearUtil.WeaponScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        public static ItemDrop.ItemData BestMelee(List<ItemDrop.ItemData> items) => BestMeleeFor(items, Role.Melee, null);

        public static bool IsMeleeWeapon(ItemDrop.ItemData it) =>
            it != null && it.IsWeapon() && Usable(it) && !IsRanged(it) && !IsStaff(it)
            && it.m_shared.m_skillType != Skills.SkillType.Pickaxes && string.IsNullOrEmpty(it.m_shared.m_ammoType);

        /// <summary>
        /// 0.112.0: the melee weapon that suits this role. Damage per hit, weighed by how quick the kind is; a tank with
        /// a shield only takes one-handed weapons (maces a little ahead, for the stagger); the backup weapon of an archer,
        /// mage or healer is preferably one-handed. "skip" is left out (a spear that's just been thrown, say).
        /// </summary>
        public static ItemDrop.ItemData BestMeleeFor(List<ItemDrop.ItemData> items, Role role, ItemDrop.ItemData skip)
        {
            bool aware = VillagerConfig.WeaponAwareCombat.Value;
            bool shield = aware && role == Role.Tank && BestShield(items) != null;
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (it == skip || !IsMeleeWeapon(it)) continue;
                float score = GearUtil.WeaponScore(it);
                if (Matchups.Against != null) score *= Matchups.Factor(it, Matchups.Against); // 0.124.4: suits the enemy
                if (aware)
                {
                    WeaponKind.Kind k = WeaponKind.Of(it);
                    bool two = WeaponKind.TwoHanded(it);
                    if (shield && two) continue;
                    score *= WeaponKind.PaceFactor(k);
                    if (role == Role.Tank && k == WeaponKind.Kind.Club) score *= 1.1f;
                    if ((role == Role.Archer || role == Role.Mage || role == Role.Healer) && two) score *= 0.8f;
                }
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        /// <summary>0.112.0: another melee weapon besides this one (so a spear can be thrown).</summary>
        public static bool HasOtherMelee(List<ItemDrop.ItemData> items, ItemDrop.ItemData not)
        {
            foreach (ItemDrop.ItemData it in items)
                if (it != not && IsMeleeWeapon(it)) return true;
            return false;
        }

        public static IEnumerable<ItemDrop.ItemData> HealingMeads(List<ItemDrop.ItemData> items) => items
            .Where(it => it.m_shared.m_consumeStatusEffect is SE_Stats se && VillagerFood.Heals(se));

        /// <summary>0.123.0: the health a healing mead gives, all of it (what a healer pours into a friend).</summary>
        public static float MeadHealing(ItemDrop.ItemData mead) =>
            mead != null && mead.m_shared.m_consumeStatusEffect is SE_Stats se ? VillagerFood.HealthGiven(se) : 0f;

        /// <summary>0.124.0, Apothecary: meads that give stamina (or eitr).</summary>
        public static IEnumerable<ItemDrop.ItemData> RestoreMeads(List<ItemDrop.ItemData> items, bool eitr) => items
            .Where(it => it.m_shared.m_consumeStatusEffect is SE_Stats se && VillagerFood.Restores(se, eitr) > 0f);

        /// <summary>0.124.0: the stamina (or eitr) a mead gives, all of it.</summary>
        public static float MeadRestore(ItemDrop.ItemData mead, bool eitr) =>
            mead != null && mead.m_shared.m_consumeStatusEffect is SE_Stats se ? VillagerFood.Restores(se, eitr) : 0f;

        private static bool TwoHanded(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
             || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
             || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow);

        private static void Equip(Humanoid h, ItemDrop.ItemData it)
        {
            if (it != null && !h.IsItemEquiped(it)) h.EquipItem(it, false);
        }

        /// <summary>Melee weapon, plus a shield when the weapon leaves a hand free.</summary>
        public static bool EquipMelee(Villager v) => EquipMelee(v, null);

        public static bool EquipMelee(Villager v, ItemDrop.ItemData skip)
        {
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            ItemDrop.ItemData w = BestMeleeFor(items, Effective(v), skip);
            if (w == null) return false;
            Equip(v.m_humanoid, w);
            if (!TwoHanded(w)) Equip(v.m_humanoid, BestShield(items));
            return true;
        }

        public static bool EquipRanged(Villager v)
        {
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            ItemDrop.ItemData w = BestRanged(items);
            if (w == null) return false;
            Equip(v.m_humanoid, w);
            Equip(v.m_humanoid, AmmoFor(items, w));
            return true;
        }

        public static bool EquipStaff(Villager v, Skills.SkillType skill)
        {
            ItemDrop.ItemData w = BestStaff(v.Pack.GetAllItems(), skill);
            if (w == null) return false;
            Equip(v.m_humanoid, w);
            return true;
        }

        /// <summary>The eitr one cast of the held weapon costs (0 for anything else).</summary>
        public static float EitrCost(ItemDrop.ItemData w)
        {
            if (w == null || w.m_shared.m_attack == null) return 0f;
            return w.m_shared.m_attack.m_attackEitr;
        }
    }
}
