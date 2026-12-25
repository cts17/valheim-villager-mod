using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Knowing when to stop. Gatherers, woodcutters, miners, hunters and fishers leave a tree, rock, bush, animal or
    /// fishing spot alone once the settlement's chests hold StockLimit of everything it gives (StockLimits sets amounts per
    /// item). When no chest has room, a worker drops what's junk from its pack (JunkItems, and anything already at its limit)
    /// so it doesn't stand still with a full pack, and doesn't pick those up again for 10 minutes.
    /// Idea from Offline Companions Reborn (MIT, Maddhattr), which stops gathering at 500 of an item; our own code.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        /// <summary>The most of this item a settlement keeps by the config: StockLimits' amount for it, else StockLimit. 0 = no limit.</summary>
        internal static int ConfigLimit(string prefab)
        {
            if (VillagerConfig.StockLimitMap.TryGetValue(prefab, out int n)) return n;
            return Mathf.Max(0, VillagerConfig.StockLimit.Value);
        }

        protected int Stocked(string prefab) { Here.Stock().TryGetValue(prefab, out int n); return n; }

        /// <summary>The limit that counts here: the maximum set on the settlement's Stock tab, else the config's.</summary>
        private int LimitFor(string prefab)
        {
            int max = StockControl.Max(Here, prefab);
            return max >= 0 ? max : ConfigLimit(prefab);
        }

        protected bool AtLimit(string prefab)
        {
            int max = StockControl.Max(Here, prefab);
            if (max >= 0) return StockRules.Full(Stocked(prefab), max); // 0 here means none at all
            int l = ConfigLimit(prefab);
            return l > 0 && Stocked(prefab) >= l;
        }

        /// <summary>True when the table drops something and every item it drops is at its limit.</summary>
        protected bool AllAtLimit(DropTable t)
        {
            if (t == null || t.m_drops == null) return false;
            bool any = false;
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item == null) continue;
                any = true;
                if (!AtLimit(d.m_item.name)) return false;
            }
            return any;
        }

        /// <summary>What a tree, log, rock or stump drops when it breaks, or null if unknown.</summary>
        protected static DropTable DropsOf(Component c)
        {
            switch (c)
            {
                case TreeBase t: return t.m_dropWhenDestroyed;
                case TreeLog l: return l.m_dropWhenDestroyed;
                case MineRock5 r5: return r5.m_dropItems;
                case MineRock r: return r.m_dropItems;
            }
            DropOnDestroyed dd = c ? c.GetComponent<DropOnDestroyed>() : null;
            return dd != null ? dd.m_dropWhenDestroyed : null;
        }

        /// <summary>True when the settlement already keeps enough of everything this target gives.</summary>
        protected bool TargetAtLimit(Component c) => VillagerConfig.StockLimit.Value > 0 || VillagerConfig.StockLimitMap.Count > 0 || StockControl.Rules(Here).Count > 0
            ? AllAtLimit(DropsOf(c)) : false;

        /// <summary>The last target a scan passed over because of the stock limit, for the idle reason.</summary>
        protected string m_limitSkipped = "";

        /// <summary>For scans: true when the target may be worked; remembers one skipped for the limit.</summary>
        protected bool UnderLimit(Component c)
        {
            if (!TargetAtLimit(c)) return true;
            m_limitSkipped = Clean(c.name);
            return false;
        }

        /// <summary>The idle reason when a scan found nothing: the limit if that's why, else the usual reason.</summary>
        protected string NothingLeft(string usual) => m_limitSkipped.Length > 0
            ? $"the chests hold the stock limit of everything {m_limitSkipped} and the like give ({usual} otherwise)" : usual;

        /// <summary>For idle reasons: "500 Wood".</summary>
        protected string LimitText(string prefab) => $"{LimitFor(prefab)} {prefab}";

        // ---------- dropping junk when every chest is full ----------

        private static readonly Dictionary<string, float> s_junked = new Dictionary<string, float>();

        /// <summary>Recently dropped as junk: not picked up again for 10 minutes.</summary>
        protected static bool Junked(string prefab) => s_junked.TryGetValue(prefab, out float until) && Time.time < until;

        protected bool IsJunk(ItemDrop.ItemData it)
        {
            string p = ItemUtil.PrefabName(it);
            return VillagerConfig.JunkSet.Contains(p) || AtLimit(p);
        }

        /// <summary>
        /// No chest has room: drops junk among the items this job stores. Returns how many stacks it dropped.
        /// Equipped items, food and anything not matching pred are kept.
        /// </summary>
        protected int DropJunk(Func<ItemDrop.ItemData, bool> pred)
        {
            if (!VillagerConfig.DropJunk.Value) return 0;
            int stacks = 0;
            var names = new List<string>();
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems().ToList())
            {
                if (it.m_equipped || !pred(it) || !IsJunk(it)) continue;
                string prefab = ItemUtil.PrefabName(it);
                ItemDrop.DropItem(it, it.m_stack, V.transform.position + V.transform.forward * 0.6f + Vector3.up * 0.5f, Quaternion.identity);
                V.Pack.RemoveItem(it);
                s_junked[prefab] = Time.time + 600f;
                stacks++;
                if (names.Count < 3) names.Add(Loc.Of(it.m_shared.m_name));
            }
            if (stacks > 0)
            {
                JobReport.Problem(V, $"every chest is full: dropped {string.Join(", ", names)}{(stacks > 3 ? "..." : "")} (junk or already at the stock limit)");
            }
            return stacks;
        }

        internal static void ResetLimits() => s_junked.Clear();
    }
}
