using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: the dining table. The game's wooden table with room for 8 things. The Tavern wants one: the cook sets it
    /// with food, and once a settlement has a table its hungry workers eat only from its tables, so they no longer look
    /// through every chest. A table is never a store: nothing else is put in or taken out of it.
    /// </summary>
    internal class DiningTable : MonoBehaviour
    {
        public const string PrefabName = "vlg_dining_table";
        public const int Slots = 8;

        public static readonly List<DiningTable> All = new List<DiningTable>();

        public Container Box { get; private set; }

        private void Awake()
        {
            Box = GetComponent<Container>();
            All.Add(this);
        }

        private void OnDestroy() => All.Remove(this);

        public static bool Is(Container c) => c != null && c.GetComponent<DiningTable>() != null;

        /// <summary>Usable tables within the settlement's reach (not open, not behind another player's ward).</summary>
        public static List<Container> In(Settlement s, Vector3 center, float radius)
        {
            var list = new List<Container>();
            foreach (DiningTable t in All)
            {
                if (!t || t.Box == null || !ChestUtil.IsUsableChest(t.Box)) continue;
                if (Vector3.Distance(t.transform.position, center) > radius) continue;
                if (s != null && s.IsWarded(t.Box)) continue;
                list.Add(t.Box);
            }
            return list;
        }

        /// <summary>True when there's at least one table in the settlement (then hungry workers eat only from tables).</summary>
        public static bool Any(Vector3 center, float radius)
        {
            foreach (DiningTable t in All)
                if (t && Vector3.Distance(t.transform.position, center) <= radius) return true;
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

        public static void RegisterPiece()
        {
            string from = PrefabManager.Cache.GetPrefab<GameObject>("piece_table") != null ? "piece_table" : "piece_table_oak";
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, from);
            Container box = go.GetComponent<Container>() ?? go.AddComponent<Container>();
            box.m_name = "Dining table";
            box.m_width = 4;
            box.m_height = 2;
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
            go.AddComponent<DiningTable>();
            var config = new PieceConfig
            {
                Name = "Dining table",
                Description = "A table for the Tavern with room for 8 things. The cook sets it with food, and once a settlement " +
                              "has one its hungry workers eat only from its tables instead of looking through every chest.",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 8, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Dining table registered");
        }

        internal static void ResetWorld() => All.RemoveAll(t => !t);
    }
}
