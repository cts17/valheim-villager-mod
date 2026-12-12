using System.Linq;
using UnityEngine;

namespace Villagers
{
    internal static class ItemUtil
    {
        public static string PrefabName(ItemDrop.ItemData it)
        {
            return it.m_dropPrefab ? it.m_dropPrefab.name : it.m_shared.m_name;
        }

        public static string PrefabName(ItemDrop drop)
        {
            return Utils.GetPrefabName(drop.gameObject);
        }

        public static bool IsFood(ItemDrop.ItemData it)
        {
            return it != null && it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable && it.m_shared.m_food > 0f;
        }

        /// <summary>Adds amount new items, a stack at a time. True only when all of them went in.</summary>
        public static bool Add(Inventory inv, string prefabName, int amount) => AddCount(inv, prefabName, amount) >= Mathf.Max(1, amount);

        /// <summary>
        /// 0.60.1: adds up to amount new items, a stack at a time, and returns how many went in. Up to 0.60.0 Add put in at most
        /// one stack whatever the amount, so callers asking for more (a quest hand-in of 100 wood, over 999 coins) lost the rest.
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

        /// <summary>0.60.1: adds coins (or anything) to a villager's pack; what doesn't fit is dropped at their feet, not lost.</summary>
        public static void AddOrDrop(Inventory inv, string prefabName, int amount, Vector3 at)
        {
            if (amount <= 0) return;
            int rest = amount - AddCount(inv, prefabName, amount);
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
