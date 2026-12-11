using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    internal static class GearUtil
    {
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
                float score = it.GetDamage().GetTotalDamage();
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

            ItemDrop.ItemData shield = items
                .Where(it => it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield && (!it.m_shared.m_useDurability || it.m_durability > 0f))
                .OrderByDescending(it => it.m_shared.m_blockPower)
                .FirstOrDefault();
            if (shield != null && !h.IsItemEquiped(shield)) h.EquipItem(shield, false);
        }

        public static void EquipBestArmor(Humanoid h, List<ItemDrop.ItemData> items)
        {
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Helmet);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Chest);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Legs);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Shoulder);
            EquipBestOfType(h, items, ItemDrop.ItemData.ItemType.Utility);
        }

        private static void EquipBestOfType(Humanoid h, List<ItemDrop.ItemData> items, ItemDrop.ItemData.ItemType type)
        {
            ItemDrop.ItemData best = items
                .Where(it => it.m_shared.m_itemType == type && (!it.m_shared.m_useDurability || it.m_durability > 0f))
                .OrderByDescending(it => it.GetArmor())
                .FirstOrDefault();
            if (best != null && !h.IsItemEquiped(best)) h.EquipItem(best, false);
        }

        private static ItemDrop.ItemData FindAmmo(List<ItemDrop.ItemData> items, ItemDrop.ItemData weapon)
        {
            return items.FirstOrDefault(it => it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo
                && it.m_shared.m_ammoType == weapon.m_shared.m_ammoType);
        }
    }
}
