using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A dining table: one of the game's own tables with room for 8 to 16 things, a quarter of it for drinks. What's in it is
    /// seen on it (TableShow). The Tavern wants one: the cook sets it with food and drink, and once a settlement has a table its hungry workers eat only from its tables, so they no longer look
    /// through every chest. A table is never a store: nothing else is put in or taken out of it.
    /// </summary>
    internal class DiningTable : MonoBehaviour
    {
        public const string PrefabName = "vlg_dining_table";
        public int m_setting; // which of TableSetting.All it's laid as

        public static readonly List<DiningTable> All = new List<DiningTable>();

        public Container Box { get; private set; }

        private void Awake()
        {
            Box = GetComponent<Container>();
            All.Add(this);
            if (!TableShow.Draws) return;
            m_show = new TableShow(this);
            InvokeRepeating(nameof(Show), Random.Range(0.5f, 1.5f), 1f);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            m_show?.Clear();
        }

        private TableShow m_show;

        private void Show()
        {
            if (Box == null || Box.m_nview == null || !Box.m_nview.IsValid() || Box.GetInventory() == null) return; // one that's still being placed
            m_show.Tick();
        }

        public static bool Is(Container c) => c != null && c.GetComponent<DiningTable>() != null;

        /// <summary>A table the settlement has: built (not still in someone's hands), in reach, not behind another player's ward.</summary>
        private static bool Stands(DiningTable t, Settlement s, Vector3 center, float radius) =>
            t && ChestUtil.IsChest(t.Box) && Vector3.Distance(t.transform.position, center) <= radius && !(s != null && s.IsWarded(t.Box));

        /// <summary>Usable tables within the settlement's reach (not open, not behind another player's ward).</summary>
        public static List<Container> In(Settlement s, Vector3 center, float radius)
        {
            var list = new List<Container>();
            foreach (DiningTable t in All)
            {
                if (Stands(t, s, center, radius) && !ChestUtil.IsOpen(t.Box)) list.Add(t.Box);
            }
            return list;
        }

        /// <summary>
        /// True when there's at least one table in the settlement (then hungry workers eat only from tables). The same tables
        /// as In, with those a player has open: a look at the table doesn't send anyone to the chests.
        /// </summary>
        public static bool Any(Settlement s, Vector3 center, float radius)
        {
            foreach (DiningTable t in All)
                if (Stands(t, s, center, radius)) return true;
            return false;
        }

        /// <summary>Of these tables, the nearest holding something that passes pred.</summary>
        public static Container NearestWith(List<Container> tables, System.Func<ItemDrop.ItemData, bool> pred, Vector3 from)
        {
            Container best = null;
            float bestD = float.MaxValue;
            foreach (Container c in tables)
            {
                float d = (c.transform.position - from).sqrMagnitude;
                if (d >= bestD) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (pred(it)) { best = c; bestD = d; break; }
            }
            return best;
        }

        /// <summary>A drink for the table: a beer or a mead.</summary>
        public static bool IsDrink(ItemDrop.ItemData it) =>
            it != null && !ItemUtil.IsFood(it) && (Needs.IsDrink(it) || ItemUtil.PrefabName(it).StartsWith("Mead", System.StringComparison.Ordinal));

        /// <summary>Whether another stack of food, or of drink, may be set on this table.</summary>
        public static bool RoomFor(Container table, bool drink)
        {
            Inventory inv = table.GetInventory();
            int drinks = 0, all = 0;
            foreach (ItemDrop.ItemData it in inv.GetAllItems()) { all++; if (IsDrink(it)) drinks++; }
            return TableSetting.RoomFor(drink, inv.GetWidth() * inv.GetHeight(), all - drinks, drinks);
        }

        // ---------- the pieces ----------

        /// <summary>One for each of the game's tables that seats a few people, with that table's own price and station.</summary>
        public static void RegisterPieces()
        {
            Register(0, PrefabName, "Dining table", "A table for the Tavern", new[] { "piece_table", "piece_table_oak" }, 2, CraftingStations.Workbench, Need("Wood", 8));
            Register(1, "vlg_dining_table_round", "Round dining table", "A big round table for the Tavern", new[] { "piece_table_round" }, 3, CraftingStations.Workbench,
                Need("FineWood", 10), Need("Tar", 2), Need("IronNails", 20));
            Register(2, "vlg_dining_table_long", "Long dining table", "A long, heavy table for a full Tavern", new[] { "piece_table_oak" }, 4, CraftingStations.Workbench,
                Need("FineWood", 20), Need("Tar", 2), Need("IronNails", 20));
            Register(3, "vlg_dining_table_marble", "Marble dining table", "A stone table for the Tavern", new[] { "piece_blackmarble_table" }, 3, CraftingStations.Stonecutter,
                Need("BlackMarble", 6), Need("Copper", 3));
            Register(4, "vlg_dining_table_runed", "Runed dining table", "A long table of carved frostwood for the Tavern", new[] { "piece_table_runed" }, 4, CraftingStations.Workbench,
                Need("Frostwood", 20), Need("Tar", 2), Need("IronNails", 20));
        }

        private static RequirementConfig Need(string item, int amount) => new RequirementConfig { Item = item, Amount = amount, Recover = true };

        private static void Register(int setting, string prefab, string name, string what, string[] from, int rows, string station, params RequirementConfig[] needs)
        {
            string model = System.Array.Find(from, x => PrefabManager.Cache.GetPrefab<GameObject>(x) != null);
            if (model == null) { Plugin.Log.LogWarning($"No {name}: the game's {from[0]} wasn't found"); return; }
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefab, model);
            Container box = go.GetComponent<Container>() ?? go.AddComponent<Container>();
            box.m_name = name;
            box.m_width = 4;
            box.m_height = rows;
            box.m_privacy = Container.PrivacySetting.Public;
            box.m_checkGuardStone = true;
            box.m_autoDestroyEmpty = false;
            // The wooden chest's background and sounds for the table's window.
            Container chest = PrefabManager.Cache.GetPrefab<GameObject>("piece_chest_wood")?.GetComponent<Container>();
            if (chest != null)
            {
                box.m_bkg = chest.m_bkg;
                box.m_openEffects = chest.m_openEffects;
                box.m_closeEffects = chest.m_closeEffects;
            }
            go.AddComponent<DiningTable>().m_setting = setting;
            var config = new PieceConfig
            {
                Name = name,
                Description = $"Room for {rows * 4}. Workers eat from it once it stands.",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = station,
                Requirements = needs
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        internal static void ResetWorld()
        {
            All.RemoveAll(t => !t);
            ItemLook.ResetWorld();
        }
    }
}
