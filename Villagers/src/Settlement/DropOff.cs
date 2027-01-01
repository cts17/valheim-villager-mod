using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Drop-off chests: you empty your pack into one, and whoever has nothing to do (the Bard between errands too) carries it
    /// to the chests it belongs in. Workers take what they need from it like from any other, but store nothing in it.
    /// The choice is on the chest (ChestLabels.Who.DropOff); the carrying is in VillagerJob (Jobs/SortErrand).
    ///
    /// What's being carried has a mark with the carrier's id (vlg_sort), so they don't eat it, wear it, or mix it with their
    /// own. It stays with the item if they are cut short or another game takes them over.
    /// </summary>
    internal static class DropOff
    {
        private const string K_Carried = "vlg_sort";

        // ---------- what's being carried ----------

        public static bool Carried(ItemDrop.ItemData it) => it?.m_customData != null && it.m_customData.ContainsKey(K_Carried);

        /// <summary>From a drop-off chest, by this villager. A mark left by someone else means nothing.</summary>
        public static bool CarriedBy(ItemDrop.ItemData it, string id) =>
            it?.m_customData != null && it.m_customData.TryGetValue(K_Carried, out string who) && who == id;

        public static void Unmark(ItemDrop.ItemData it) => it?.m_customData?.Remove(K_Carried);

        /// <summary>A worker is only bringing this somewhere: not theirs to eat or wear.</summary>
        public static bool NotTheirs(Villager v, ItemDrop.ItemData it) =>
            Carried(it) && v.CurrentMode == Villager.Mode.Work && CarriedBy(it, Pickup.IdText(v));

        /// <summary>Carrying gear that isn't theirs to wear.</summary>
        public static bool HasGear(Villager v)
        {
            foreach (ItemDrop.ItemData it in v.Pack.GetAllItems()) if (it.IsEquipable() && NotTheirs(v, it)) return true;
            return false;
        }

        /// <summary>Whole stacks out of the chest, each in a slot of its own in the pack.</summary>
        public static int Collect(Container c, Villager v, Func<ItemDrop.ItemData, bool> wanted)
        {
            if (!ChestUtil.Claim(c)) return 0;
            ChestUtil.MergeStacks(c);
            Inventory chest = c.GetInventory(), pack = v.Pack;
            string id = Pickup.IdText(v);
            int n = 0;
            foreach (ItemDrop.ItemData it in chest.GetAllItems().ToList())
            {
                if (n >= DropOffRules.Stacks || v.PackNearlyFull()) break;
                if (Pickup.Reserved(it) || !wanted(it)) continue;
                Vector2i slot = pack.FindEmptySlot(true);
                if (slot.x < 0) break;
                ItemDrop.ItemData copy = it.Clone();
                copy.m_equipped = false;
                copy.m_gridPos = slot;
                if (copy.m_customData == null) copy.m_customData = new Dictionary<string, string>();
                copy.m_customData[K_Carried] = id;
                if (!chest.RemoveItem(it)) continue;
                pack.m_inventory.Add(copy);
                pack.Changed();
                n++;
            }
            return n;
        }

        // ---------- where it goes ----------

        private static readonly List<ItemDrop.ItemData> s_one = new List<ItemDrop.ItemData>();

        /// <summary>The best chest with room for this stack, the nearest of equals, or null.</summary>
        public static Container HomeFor(Settlement s, ItemDrop.ItemData it, Vector3 near, Func<Container, bool> skip = null)
        {
            s_one.Clear();
            s_one.Add(it);
            Container best = null;
            int bestRank = DropOffRules.Nowhere;
            float bestD = float.MaxValue;
            string prefab = ItemUtil.PrefabName(it);
            foreach (Container c in s.Chests())
            {
                if (!ChestUtil.IsUsableChest(c) || ChestLabels.IsDropOff(c) || (skip != null && skip(c))) continue;
                RoleSign b = s.BuildingOfChest(c);
                int rank = DropOffRules.Rank(ChestLabels.Labels(c).Contains(prefab), c.GetInventory().HaveItem(it.m_shared.m_name),
                    b != null && b.CurrentRole == RoleSign.Role.Storehouse, ChestLabels.Fit(c, s_one));
                if (rank == DropOffRules.Nowhere || rank > bestRank) continue;
                float d = (c.transform.position - near).sqrMagnitude;
                if (rank == bestRank && d >= bestD) continue;
                if (!c.GetInventory().CanAddItem(it)) continue;
                best = c; bestRank = rank; bestD = d;
            }
            s_one.Clear();
            return best;
        }

        // ---------- what can go and what can't ----------

        internal sealed class Plan
        {
            public float Until;
            public readonly HashSet<string> Goes = new HashSet<string>();  // $names some chest has room for
            public readonly List<string> Stuck = new List<string>();       // prefab names none has
        }

        private static readonly Dictionary<Container, Plan> s_plans = new Dictionary<Container, Plan>();
        internal static void ResetWorld() => s_plans.Clear();

        /// <summary>Of what's in this drop-off chest: what has a place to go. Worked out every 3 s at most.</summary>
        public static Plan PlanOf(Container c, Settlement s)
        {
            if (s_plans.TryGetValue(c, out Plan p) && Time.time < p.Until) return p;
            if (s_plans.Count > 50) s_plans.Clear();
            s_plans[c] = p = new Plan { Until = Time.time + 3f };
            var seen = new HashSet<string>();
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
            {
                if (Pickup.Reserved(it) || !seen.Add(it.m_shared.m_name)) continue;
                if (HomeFor(s, it, c.transform.position) != null) p.Goes.Add(it.m_shared.m_name);
                else p.Stuck.Add(ItemUtil.PrefabName(it));
            }
            return p;
        }

        /// <summary>For the chest's panel and hover text: what's in it that no chest has room for (prefab names).</summary>
        public static List<string> Stuck(Container c)
        {
            SettlementBanner stone = SettlementBanner.FindCovering(c.transform.position);
            return stone != null ? PlanOf(c, Settlement.For(stone.transform.position, stone.Range)).Stuck : new List<string>();
        }

        /// <summary>The nearest drop-off chest with something in it that can be put away.</summary>
        public static Container Next(Settlement s, Vector3 near, Func<Container, bool> free)
        {
            Container best = null;
            float bestD = float.MaxValue;
            foreach (Container c in s.Chests())
            {
                if (!ChestLabels.IsDropOff(c) || c.GetInventory().NrOfItems() == 0 || !ChestUtil.IsUsableChest(c)) continue;
                float d = (c.transform.position - near).sqrMagnitude;
                if (d >= bestD || !free(c) || PlanOf(c, s).Goes.Count == 0) continue;
                best = c;
                bestD = d;
            }
            return best;
        }
    }
}
