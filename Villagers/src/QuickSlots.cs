using System;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager's quick slots: foods and meads you choose for them to keep at hand, as your own quick slots do.
    /// Set them in the gear view beside the villager's pack (drop a food or mead on a slot; right-click clears it).
    ///  - Each slot names an item (by prefab). A stack of it sits in the slot itself, a cell of the pack that its grid
    ///    doesn't show (GearSlots.FileQuick), topped up from the pack. Only what's over one stack is in the pack's grid.
    ///  - The villager eats and drinks quick-slot items before others of the same use.
    ///  - At work, a quick-slot food or mead they've run out of becomes a request to the Cook or Brewer for that item.
    /// Kept on the villager's saved data ("vlg_quick", prefab names split by ';'), set by the game that runs it.
    /// </summary>
    internal static class QuickSlots
    {
        public const int Max = GearSlots.QuickCells; // as many as fit beside the gear on its second row
        internal const string K_QuickName = "vlg_quick"; // by name, for Carry
        private static readonly int K_Quick = K_QuickName.GetStableHashCode();
        public const string Rpc = "VLG_SetQuick";

        /// <summary>How many quick slots the gear view shows: the config, or AzuEPI's count, or 4.</summary>
        public static int Count
        {
            get
            {
                int n = VillagerConfig.VillagerQuickSlots.Value;
                if (n <= 0)
                {
                    int azu = AzuEpi.QuickSlotCount();
                    n = azu > 0 ? azu : 4;
                }
                return Mathf.Clamp(n, 1, Max);
            }
        }

        /// <summary>The item set in each slot ("" for an empty one), always Max long.</summary>
        public static string[] Of(Villager v)
        {
            var slots = new string[Max];
            for (int i = 0; i < Max; i++) slots[i] = "";
            if (v == null || !v.IsValid) return slots;
            return Read(v.Zdo, slots);
        }

        /// <summary>The same, read straight from a villager's saved data (for one that isn't loaded here).</summary>
        public static string[] OfZdo(ZDO z)
        {
            var slots = new string[Max];
            for (int i = 0; i < Max; i++) slots[i] = "";
            return Read(z, slots);
        }

        internal static string[] Read(ZDO z, string[] slots)
        {
            string raw = z != null ? z.GetString(K_Quick, "") : "";
            if (raw.Length == 0) return slots;
            string[] parts = raw.Split(';');
            for (int i = 0; i < Max && i < parts.Length; i++) slots[i] = parts[i] ?? "";
            return slots;
        }

        /// <summary>True when this item is in one of the villager's quick slots.</summary>
        public static bool Has(Villager v, ItemDrop.ItemData it)
        {
            if (it == null || v == null || !v.IsValid) return false;
            string raw = v.Zdo.GetString(K_Quick, "");
            if (raw.Length == 0) return false;
            string prefab = ItemUtil.PrefabName(it);
            return raw.Split(';').Contains(prefab);
        }

        /// <summary>
        /// This stack is their own to eat or drink: it sits in one of their quick slots, or is about to (it isn't filed there
        /// yet). More of the same in the pack's grid isn't, so a cook who makes what's in their own slot still stores it.
        /// </summary>
        public static bool Keeps(Villager v, ItemDrop.ItemData it)
        {
            if (!Has(v, it)) return false;
            if (GearSlots.QuickAt(it.m_gridPos) >= 0) return true;
            string prefab = ItemUtil.PrefabName(it);
            foreach (ItemDrop.ItemData x in v.Pack.GetAllItems())
                if (GearSlots.QuickAt(x.m_gridPos) >= 0 && ItemUtil.PrefabName(x) == prefab) return false;
            return true;
        }

        /// <summary>Only foods and drinks that do something can go in a quick slot.</summary>
        public static bool Fits(ItemDrop.ItemData it) =>
            it != null && it.m_shared != null && (ItemUtil.IsFood(it) || it.m_shared.m_consumeStatusEffect is SE_Stats);

        /// <summary>Asks the villager's runner to set one slot ("" clears it). Only your own villagers.</summary>
        public static bool Set(Player p, Villager v, int slot, string prefab)
        {
            if (p == null || v == null || !v.IsValid || !v.IsMine(p) || slot < 0 || slot >= Max) return false;
            v.m_nview.InvokeRPC(Rpc, slot, prefab ?? "");
            return true;
        }

        /// <summary>On the game that runs the villager.</summary>
        internal static void RPC_Set(Villager v, long sender, int slot, string prefab)
        {
            if (v == null || !v.IsValid || !v.m_nview.IsOwner() || slot < 0 || slot >= Max) return;
            prefab = (prefab ?? "").Replace(";", "");
            if (prefab.Length > 0 && (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(prefab) == null)) return;
            string[] slots = Of(v);
            slots[slot] = prefab;
            int last = Array.FindLastIndex(slots, s => s.Length > 0);
            v.Zdo.Set(K_Quick, last < 0 ? "" : string.Join(";", slots.Take(last + 1)));
        }

        /// <summary>How many of this item the pack holds.</summary>
        public static int CountIn(Inventory inv, string prefab)
        {
            if (inv == null || string.IsNullOrEmpty(prefab)) return 0;
            int n = 0;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
                if (ItemUtil.PrefabName(it) == prefab) n += it.m_stack;
            return n;
        }

        /// <summary>For requests: the first quick-slot item of this kind that the pack has none of, or null.</summary>
        internal static string Missing(Villager v, Inventory inv, bool food)
        {
            foreach (string prefab in Of(v))
            {
                if (prefab.Length == 0 || CountIn(inv, prefab) > 0) continue;
                GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                bool isFood = ItemUtil.IsFood(d.m_itemData);
                bool isMead = !isFood && d.m_itemData.m_shared.m_consumeStatusEffect is SE_Stats;
                if (food ? isFood : isMead) return prefab;
            }
            return null;
        }
    }
}
