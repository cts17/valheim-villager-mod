using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Repairs worn gear the way a workbench or forge would, but for a whole inventory at once.
    /// An item is repaired only if the settlement has the station it's repaired at, at a high enough level.
    /// </summary>
    internal static class RepairUtil
    {
        public static bool NeedsRepair(ItemDrop.ItemData it)
        {
            return it != null && it.m_shared.m_useDurability && it.m_shared.m_canBeReparied
                && it.m_durability < it.GetMaxDurability();
        }

        /// <summary>Worn right through: no durability left.</summary>
        public static bool IsBroken(ItemDrop.ItemData it) => NeedsRepair(it) && it.m_durability <= 0f;

        public static bool CanRepair(ItemDrop.ItemData it, List<CraftingStation> stations)
        {
            if (!NeedsRepair(it) || ObjectDB.instance == null) return false;
            Recipe recipe = ObjectDB.instance.GetRecipe(it);
            if (recipe == null) return false;
            string needed = recipe.m_repairStation ? recipe.m_repairStation.m_name
                : recipe.m_craftingStation ? recipe.m_craftingStation.m_name : null;
            if (needed == null) return false;
            int quality = Mathf.Min(it.m_quality, 4);
            foreach (CraftingStation s in stations)
                if (s.m_name == needed && s.GetLevel() >= quality) return true;
            return false;
        }

        public static List<CraftingStation> StationsIn(Vector3 center, float radius)
        {
            var list = new List<CraftingStation>();
            foreach (CraftingStation s in CraftingStation.m_allStations)
                if (s && Vector3.Distance(s.transform.position, center) <= radius) list.Add(s);
            return list;
        }

        /// <summary>Repairs what it can in the inventory (brokenOnly: only what's fully broken). Returns how many items were repaired.</summary>
        public static int RepairInventory(Inventory inv, Vector3 center, float radius, bool brokenOnly = false)
        {
            if (inv == null) return 0;
            List<CraftingStation> stations = StationsIn(center, radius);
            if (stations.Count == 0) return 0;
            int n = 0;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
            {
                if (!CanRepair(it, stations) || (brokenOnly && !IsBroken(it))) continue;
                it.m_durability = it.GetMaxDurability();
                n++;
            }
            if (n > 0) inv.Changed();
            return n;
        }
    }
}
