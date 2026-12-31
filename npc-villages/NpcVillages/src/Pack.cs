using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>A player's pack, and what things are and are worth.</summary>
    internal static class Pack
    {
        private static ItemDrop.ItemData.SharedData Shared(string prefab)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData.m_shared : null;
        }

        public static bool Known(string prefab) => Shared(prefab) != null;

        /// <summary>Its name as the player reads it.</summary>
        public static string Name(string prefab)
        {
            string n = Shared(prefab)?.m_name;
            return n == null ? prefab : Localization.instance != null ? Localization.instance.Localize(n) : n;
        }

        public static int Food(string prefab)
        {
            ItemDrop.ItemData.SharedData s = Shared(prefab);
            return s == null ? 0 : VillageRules.FoodWorth(s.m_food, s.m_foodStamina, s.m_foodEitr);
        }

        /// <summary>What a creature is called.</summary>
        public static string Creature(string prefab)
        {
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            Character c = go != null ? go.GetComponent<Character>() : null;
            return c == null ? prefab : Localization.instance != null ? Localization.instance.Localize(c.m_name) : c.m_name;
        }

        private static IEnumerable<ItemDrop.ItemData> Free(Player p, string prefab) => Free(p.GetInventory(), prefab);
        private static IEnumerable<ItemDrop.ItemData> Free(Inventory inv, string prefab) =>
            inv.GetAllItems().Where(i => !i.m_equipped && i.m_dropPrefab != null && (prefab == null || i.m_dropPrefab.name == prefab));

        public static int Count(Player p, string prefab) => Count(p.GetInventory(), prefab);
        public static int Count(Inventory inv, string prefab) => Free(inv, prefab).Sum(i => i.m_stack);

        /// <summary>Room for all of it, counted in whole empty slots: rather a little too careful than something lost.</summary>
        public static bool Room(Inventory inv, List<Goods> goods) =>
            goods.Sum(g => (g.Count + Most(g.Prefab) - 1) / Most(g.Prefab)) <= inv.GetEmptySlots();

        private static int Most(string prefab) => Math.Max(1, Shared(prefab)?.m_maxStackSize ?? 1);

        /// <summary>Puts things in a chest there's room in (Room).</summary>
        public static void Put(Inventory inv, string prefab, int count)
        {
            for (int left = count, most = Most(prefab); left > 0; left -= most)
            {
                ItemDrop.ItemData item = Fresh(prefab, Math.Min(left, most));
                if (item == null) return;
                if (!inv.AddItem(item)) Plugin.Log.LogWarning($"{item.m_stack} {prefab} didn't fit in a crate");
            }
        }

        private static ItemDrop.ItemData Fresh(string prefab, int n)
        {
            GameObject go = ObjectDB.instance.GetItemPrefab(prefab);
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            if (d == null) { Plugin.Log.LogWarning($"This game has no {prefab}: {n} of it couldn't be handed out"); return null; }
            ItemDrop.ItemData item = d.m_itemData.Clone();
            item.m_dropPrefab = go;
            item.m_stack = n;
            item.m_durability = item.GetMaxDurability();
            return item;
        }

        public static void Drop(string prefab, int count, Vector3 at)
        {
            for (int left = count, most = Most(prefab); left > 0; left -= most)
                if (Fresh(prefab, Math.Min(left, most)) is ItemDrop.ItemData item) ItemDrop.DropItem(item, item.m_stack, at, Quaternion.identity);
        }

        /// <summary>Everything in the pack that isn't worn, by prefab.</summary>
        public static List<Offered> All(Player p) =>
            Free(p, null).GroupBy(i => i.m_dropPrefab.name).Select(g => new Offered(g.Key, g.Sum(i => i.m_stack), Food(g.Key))).ToList();

        /// <summary>Takes up to this many out; says how many it was.</summary>
        public static int Take(Player p, string prefab, int count) => Take(p.GetInventory(), prefab, count);
        public static int Take(Inventory inv, string prefab, int count)
        {
            int left = count;
            foreach (ItemDrop.ItemData i in Free(inv, prefab).OrderBy(i => i.m_stack).ToList())
            {
                if (left <= 0) break;
                int n = Math.Min(left, i.m_stack);
                if (inv.RemoveItem(i, n)) left -= n;
            }
            return count - left;
        }

        /// <summary>Puts things in the pack; what doesn't fit lands at the player's feet.</summary>
        public static void Give(Player p, string prefab, int count)
        {
            for (int left = count, most = Most(prefab); left > 0; left -= most)
            {
                int n = Math.Min(left, most);
                ItemDrop.ItemData item = Fresh(prefab, n);
                if (item == null) return;
                if (p.GetInventory().CanAddItem(item, n) && p.GetInventory().AddItem(item)) continue;
                if (item.m_stack > 0) ItemDrop.DropItem(item, item.m_stack, p.transform.position + p.transform.forward + Vector3.up, Quaternion.identity);
            }
        }
    }
}
