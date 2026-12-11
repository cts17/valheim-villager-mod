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

        public static bool Add(Inventory inv, string prefabName, int amount)
        {
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null)
            {
                Plugin.Log.LogWarning($"Unknown item in config: {prefabName}");
                return false;
            }
            ItemDrop.ItemData data = drop.m_itemData.Clone();
            data.m_dropPrefab = prefab;
            data.m_quality = 1;
            data.m_stack = Mathf.Clamp(amount, 1, data.m_shared.m_maxStackSize);
            data.m_durability = data.GetMaxDurability();
            return inv.AddItem(data);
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
