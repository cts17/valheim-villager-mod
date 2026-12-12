using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// 0.33.0: the gear you pick for a villager in the villager panel. Each slot is Auto (they pick the best, as before)
    /// or one item: whenever that item is in their pack (and not broken) they wear or hold it. A chosen weapon wins over
    /// their fighting role's pick, except while they hold a work tool. A chosen shield isn't used with a two-handed weapon.
    /// Kept on the villager as prefab names, so it still works after the item is repaired, swapped for a better copy of
    /// the same item, or they come back after dying.
    /// </summary>
    internal static class GearLocks
    {
        public enum Slot { Weapon = 0, Shield = 1, Helmet = 2, Chest = 3, Legs = 4, Cape = 5, Utility = 6 }
        public const int Count = 7;
        public static readonly string[] Names = { "Weapon", "Shield", "Helmet", "Chest", "Legs", "Cape", "Utility" };
        internal const string Rpc = "VLG_SetLock";

        public static string Key(Slot s) => "vlg_lock" + (int)s;

        public static string Of(Villager v, Slot s) => v.IsValid ? v.Zdo.GetString(Key(s), "") : "";

        public static bool Fits(Slot s, ItemDrop.ItemData it)
        {
            if (it == null) return false;
            var t = it.m_shared.m_itemType;
            switch (s)
            {
                case Slot.Weapon:
                    return t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                        || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || t == ItemDrop.ItemData.ItemType.Bow;
                case Slot.Shield: return t == ItemDrop.ItemData.ItemType.Shield;
                case Slot.Helmet: return t == ItemDrop.ItemData.ItemType.Helmet;
                case Slot.Chest: return t == ItemDrop.ItemData.ItemType.Chest;
                case Slot.Legs: return t == ItemDrop.ItemData.ItemType.Legs;
                case Slot.Cape: return t == ItemDrop.ItemData.ItemType.Shoulder;
                case Slot.Utility: return t == ItemDrop.ItemData.ItemType.Utility;
            }
            return false;
        }

        /// <summary>The choices for a slot: "" (Auto) then each kind of item in their pack that fits, by name.</summary>
        public static List<string> Options(Villager v, Slot s)
        {
            var list = new List<string> { "" };
            if (!v.IsValid) return list;
            Inventory inv = v.Pack;
            if (inv == null) return list;
            list.AddRange(inv.GetAllItems().Where(it => Fits(s, it)).Select(it => ItemUtil.PrefabName(it)).Distinct()
                .OrderBy(p => UiKit.ItemName(p)));
            string cur = Of(v, s);
            if (cur.Length > 0 && !list.Contains(cur)) list.Add(cur); // chosen, but not in the pack right now
            return list;
        }

        /// <summary>The item to use for a chosen slot: the best copy in the pack that isn't broken.</summary>
        private static ItemDrop.ItemData Pick(Villager v, Slot s)
        {
            string want = Of(v, s);
            if (want.Length == 0) return null;
            return v.Pack.GetAllItems()
                .Where(it => ItemUtil.PrefabName(it) == want && Fits(s, it) && !(it.m_shared.m_useDurability && it.m_durability <= 0f))
                .OrderByDescending(it => it.m_quality).ThenByDescending(it => it.m_durability).FirstOrDefault();
        }

        /// <summary>The chosen weapon, if any and in the pack. True when it's now in their hand.</summary>
        public static bool ApplyWeapon(Villager v)
        {
            if (!v.PackReady || v.HoldingJobTool) return false;
            ItemDrop.ItemData it = Pick(v, Slot.Weapon);
            if (it == null) return false;
            Humanoid h = v.m_humanoid;
            if (!h.IsItemEquiped(it)) h.EquipItem(it, false);
            return h.IsItemEquiped(it);
        }

        /// <summary>After their own pick (EquipBest): puts on whatever you chose.</summary>
        public static void Apply(Villager v)
        {
            if (!v.PackReady) return;
            Humanoid h = v.m_humanoid;
            ApplyWeapon(v);
            for (int i = 1; i < Count; i++)
            {
                var s = (Slot)i;
                ItemDrop.ItemData it = Pick(v, s);
                if (it == null || h.IsItemEquiped(it)) continue;
                if (s == Slot.Shield && h.m_rightItem != null
                    && (h.m_rightItem.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                        || h.m_rightItem.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft)) continue;
                h.EquipItem(it, false);
            }
        }

        /// <summary>Only the villager's owner, through the PC that runs them.</summary>
        public static bool Set(Player p, Villager v, Slot s, string prefab)
        {
            if (p == null || v == null || !v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild) return false;
            v.SendLock((int)s, prefab ?? "");
            return true;
        }
    }
}
