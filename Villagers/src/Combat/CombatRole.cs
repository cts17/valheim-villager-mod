using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 6: a villager's fighting role. You pick it (RoleKey, default U), but the gear in their pack decides whether
    /// they can play it: a Tank needs a shield, an Archer a bow or crossbow and ammo, a Mage a staff and eitr from food,
    /// a Healer healing meads or a support staff. Without the gear they fight as Melee, and the hover says why.
    /// </summary>
    internal static class CombatRole
    {
        public enum Role { Melee = 0, Tank = 1, Archer = 2, Mage = 3, Healer = 4 }
        public const int Count = 5;
        internal static readonly int K_Role = "vlg_crole".GetStableHashCode();   // "vlg_role" is the building sign's key

        public static Role Chosen(Villager v) => v.IsValid ? (Role)Mathf.Clamp(v.Zdo.GetInt(K_Role, 0), 0, Count - 1) : Role.Melee;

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

        public static ItemDrop.ItemData AmmoFor(List<ItemDrop.ItemData> items, ItemDrop.ItemData weapon) => items
            .FirstOrDefault(it => it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo && it.m_shared.m_ammoType == weapon.m_shared.m_ammoType);

        public static bool IsRanged(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_skillType == Skills.SkillType.Bows || it.m_shared.m_skillType == Skills.SkillType.Crossbows);

        public static bool IsStaff(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_skillType == Skills.SkillType.ElementalMagic || it.m_shared.m_skillType == Skills.SkillType.BloodMagic);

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
                if (!it.IsWeapon() || it.m_shared.m_skillType != skill || !Usable(it)) continue;
                float score = GearUtil.WeaponScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        public static ItemDrop.ItemData BestMelee(List<ItemDrop.ItemData> items)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (!it.IsWeapon() || !Usable(it) || IsRanged(it) || IsStaff(it)
                    || it.m_shared.m_skillType == Skills.SkillType.Pickaxes || !string.IsNullOrEmpty(it.m_shared.m_ammoType)) continue;
                float score = GearUtil.WeaponScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        public static IEnumerable<ItemDrop.ItemData> HealingMeads(List<ItemDrop.ItemData> items) => items
            .Where(it => it.m_shared.m_consumeStatusEffect is SE_Stats se && VillagerFood.Heals(se));

        private static bool TwoHanded(ItemDrop.ItemData it) => it != null &&
            (it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
             || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
             || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow);

        private static void Equip(Humanoid h, ItemDrop.ItemData it)
        {
            if (it != null && !h.IsItemEquiped(it)) h.EquipItem(it, false);
        }

        /// <summary>Melee weapon, plus a shield when the weapon leaves a hand free.</summary>
        public static bool EquipMelee(Villager v)
        {
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            ItemDrop.ItemData w = BestMelee(items);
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
