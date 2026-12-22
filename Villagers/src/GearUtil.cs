using System.Collections.Generic;

namespace Villagers
{
    internal static class GearUtil
    {
        // ---------- one score per kind of item, shared by every gear pick ----------

        /// <summary>A weapon's damage, with a small tie-breaker for Epic Loot durability or indestructible.</summary>
        public static float WeaponScore(ItemDrop.ItemData it) =>
            (EpicLootEffects.On ? EpicLootEffects.Damage(it, it.GetDamage(), false) : it.GetDamage()).GetTotalDamage() * EpicLoot.WearFactor(it);

        /// <summary>An armor piece's armor (GetArmor already counts Epic Loot's armor %), with the same tie-breaker.</summary>
        public static float ArmorScore(ItemDrop.ItemData it) => it.GetArmor() * EpicLoot.WearFactor(it);

        /// <summary>A shield's block power at its quality, with the same tie-breaker.</summary>
        public static float ShieldScore(ItemDrop.ItemData it) => it.GetBaseBlockPower() * EpicLootEffects.BlockFactor(it) * EpicLoot.WearFactor(it);

        private static bool Usable(ItemDrop.ItemData it) => !it.m_shared.m_useDurability || it.m_durability > 0f;

        /// <summary>The usable shield with the highest score, or null.</summary>
        public static ItemDrop.ItemData BestShield(List<ItemDrop.ItemData> items)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (it.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield || !Usable(it)) continue;
                float score = ShieldScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        public static void EquipBestWeapon(Humanoid h, List<ItemDrop.ItemData> items)
        {
            ItemDrop.ItemData best = null;
            float bestScore = 0f;
            foreach (ItemDrop.ItemData it in items)
            {
                if (!it.IsWeapon()) continue;
                if (it.m_shared.m_skillType == Skills.SkillType.Pickaxes) continue;
                if (it.m_shared.m_useDurability && it.m_durability <= 0f) continue;
                if (!string.IsNullOrEmpty(it.m_shared.m_ammoType) && FindAmmo(items, it) == null) continue;
                float score = WeaponScore(it);
                if (score > bestScore) { bestScore = score; best = it; }
            }

            if (best != null && !h.IsItemEquiped(best)) h.EquipItem(best, false);

            if (best != null && !string.IsNullOrEmpty(best.m_shared.m_ammoType))
            {
                ItemDrop.ItemData ammo = FindAmmo(items, best);
                if (ammo != null && !h.IsItemEquiped(ammo)) h.EquipItem(ammo, false);
            }

            bool twoHanded = best != null && (best.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || best.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                || best.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow);
            if (twoHanded) return;

            ItemDrop.ItemData shield = BestShield(items);
            if (shield != null && !h.IsItemEquiped(shield)) h.EquipItem(shield, false);
        }

        public static void EquipBestArmor(Humanoid h, List<ItemDrop.ItemData> items)
        {
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Helmet);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Chest);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Legs);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Shoulder);
            // the utility slot is chosen with trinket, ring and belt (Villager.EquipExtras).
        }

        private static void EquipBestOfType(Humanoid h, List<ItemDrop.ItemData> items, ItemDrop.ItemData.ItemType type)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (it.m_shared.m_itemType != type || !Usable(it)) continue;
                float score = ArmorScore(it);
                if (best == null || score > bestScore) { bestScore = score; best = it; }
            }
            if (best != null && !h.IsItemEquiped(best)) h.EquipItem(best, false);
        }

        private static ItemDrop.ItemData FindAmmo(List<ItemDrop.ItemData> items, ItemDrop.ItemData weapon)
        {
            foreach (ItemDrop.ItemData it in items)
                if (it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo && it.m_shared.m_ammoType == weapon.m_shared.m_ammoType)
                    return it;
            return null;
        }
    }
}
