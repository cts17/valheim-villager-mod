using System.Linq;
using UnityEngine;

namespace Villagers
{
    internal static class ItemUtil
    {
        /// <summary>
        /// An item lying loose, for anyone to pick up. Not one a player set out with a serving tray: that's a piece, there
        /// for show, and villagers leave it alone.
        /// </summary>
        public static bool Loose(ItemDrop d) =>
            d != null && d.m_nview && d.m_nview.IsValid() && !d.IsPiece() && !d.m_nview.GetZDO().GetBool(ZDOVars.s_piece, false);

        public static string PrefabName(ItemDrop.ItemData it)
        {
            return it.m_dropPrefab ? it.m_dropPrefab.name : it.m_shared.m_name;
        }

        public static string PrefabName(ItemDrop drop)
        {
            return Utils.GetPrefabName(drop.gameObject);
        }

        /// <summary>
        /// Raises an item's stack size to what the game's item list says now. Each item can carry its own copy of its stack
        /// size, and one made or spawned from another copy of the item than the one mods change (or before they
        /// changed it) keeps the old size: a stack like that takes no more than 50 where others take 200. Only ever raised:
        /// a mod may give single items more than the list does.
        /// </summary>
        public static void CurrentStackSize(ItemDrop.ItemData it)
        {
            if (it == null || it.m_shared == null || it.m_shared.m_maxStackSize <= 1 || !it.m_dropPrefab || ObjectDB.instance == null) return;
            GameObject prefab = ObjectDB.instance.GetItemPrefab(it.m_dropPrefab.name);
            ItemDrop listed = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (listed != null && listed.m_itemData.m_shared.m_maxStackSize > it.m_shared.m_maxStackSize)
                it.m_shared.m_maxStackSize = listed.m_itemData.m_shared.m_maxStackSize;
        }

        public static bool IsFood(ItemDrop.ItemData it)
        {
            return it != null && it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable && it.m_shared.m_food > 0f;
        }

        /// <summary>
        /// Puts the whole stack in, or none of it. The game's AddItem tops up part-full stacks first and can say no with
        /// part of the stack already in (the item's own count unchanged), so dropping or putting back the item after a
        /// false made copies. Asking CanAddItem first means AddItem either takes it all or isn't called.
        /// </summary>
        public static bool AddWhole(Inventory inv, ItemDrop.ItemData it)
        {
            if (inv == null || it == null || it.m_stack <= 0 || !inv.CanAddItem(it)) return false;
            return inv.AddItem(it);
        }

        /// <summary>The whole stack into the inventory, else all of it on the ground at 'at'.</summary>
        public static void AddWholeOrDrop(Inventory inv, ItemDrop.ItemData it, Vector3 at)
        {
            if (it == null || it.m_stack <= 0) return;
            if (!AddWhole(inv, it)) ItemDrop.DropItem(it, it.m_stack, at, Quaternion.identity);
        }

        /// <summary>
        /// The unequipped stacks of the same item and quality as 'like', for handing over or selling exactly what was
        /// counted (the game's RemoveItem by name takes any quality, worn ones too).
        /// </summary>
        public static System.Collections.Generic.List<ItemDrop.ItemData> SameLoose(Inventory inv, ItemDrop.ItemData like)
        {
            var list = new System.Collections.Generic.List<ItemDrop.ItemData>();
            if (inv == null || like == null) return list;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
                if (!it.m_equipped && it.m_shared.m_name == like.m_shared.m_name && it.m_quality == like.m_quality) list.Add(it);
            return list;
        }

        /// <summary>Removes up to n of these stacks' items (from SameLoose); returns how many came out.</summary>
        public static int RemoveFrom(Inventory inv, System.Collections.Generic.List<ItemDrop.ItemData> stacks, int n)
        {
            int left = n;
            foreach (ItemDrop.ItemData it in stacks)
            {
                if (left <= 0) break;
                int take = Mathf.Min(left, it.m_stack);
                if (take <= 0) continue;
                inv.RemoveItem(it, take);
                left -= take;
            }
            return n - left;
        }

        /// <summary>Adds amount new items, a stack at a time. True only when all of them went in.</summary>
        public static bool Add(Inventory inv, string prefabName, int amount) => AddCount(inv, prefabName, amount) >= Mathf.Max(1, amount);

        /// <summary>
        /// Adds up to amount new items, a stack at a time, and returns how many went in (more than one stack when
        /// needed: a quest hand-in of 100 wood, over 999 coins).
        /// </summary>
        public static int AddCount(Inventory inv, string prefabName, int amount)
        {
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null)
            {
                Plugin.Log.LogWarning($"Unknown item in config: {prefabName}");
                return 0;
            }
            // Counted before and after: the game's AddItem tops up existing stacks first and can return false with part of
            // the stack already in, so its result alone can't say how many went in.
            string name = drop.m_itemData.m_shared.m_name;
            int before = inv.CountItems(name);
            int left = Mathf.Max(1, amount);
            int stack = Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize);
            while (left > 0)
            {
                ItemDrop.ItemData data = drop.m_itemData.Clone();
                data.m_dropPrefab = prefab;
                data.m_quality = 1;
                data.m_stack = Mathf.Min(left, stack);
                data.m_durability = data.GetMaxDurability();
                left -= data.m_stack;
                if (!inv.AddItem(data)) break;
            }
            return Mathf.Max(0, inv.CountItems(name) - before);
        }

        /// <summary>Adds coins (or anything) to a villager's pack; what doesn't fit is dropped at their feet, not lost.</summary>
        public static void AddOrDrop(Inventory inv, string prefabName, int amount, Vector3 at)
        {
            if (amount <= 0) return;
            int rest = inv != null ? amount - AddCount(inv, prefabName, amount) : amount; // no inventory: all on the ground
            if (rest <= 0) return;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return;
            int stack = Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize);
            while (rest > 0)
            {
                ItemDrop.ItemData data = drop.m_itemData.Clone();
                data.m_dropPrefab = prefab;
                data.m_stack = Mathf.Min(rest, stack);
                rest -= data.m_stack;
                ItemDrop.DropItem(data, data.m_stack, at + Vector3.up, Quaternion.identity);
            }
        }

        /// <summary>A random hair or beard style from the game's own customization items.</summary>
        public static string RandomCustomization(string prefix)
        {
            var options = ObjectDB.instance.m_items
                .Where(go => go != null && go.name.StartsWith(prefix) && !go.name.EndsWith("None"))
                .Where(go =>
                {
                    ItemDrop d = go.GetComponent<ItemDrop>();
                    return d != null && d.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Customization;
                })
                .Select(go => go.name)
                .ToList();
            return options.Count == 0 ? "" : options[Random.Range(0, options.Count)];
        }
    }
}
