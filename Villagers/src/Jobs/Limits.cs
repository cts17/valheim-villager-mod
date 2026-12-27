using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What workers leave alone. An item that has chests labelled for it is gathered until those are full, whatever room other
    /// chests have. One without a labelled chest is gathered until no chest has room. There's no limit by number. An item the
    /// Stock tab says never to is left too. A tree, rock, bush, crop, animal or fishing spot is passed over when nothing it's
    /// worked for is wanted, and loose items of a full kind stay on the ground. What's already in a pack still goes to any
    /// chest that takes it. When no chest has room, a worker drops what's junk from its pack (JunkItems, and anything they're
    /// never to gather) so it doesn't stand still with a full pack, and doesn't pick those up again for 10 minutes.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        /// <summary>The Stock tab says never to this item. Its other amounts are for crafting and don't stop anyone gathering.</summary>
        protected bool Never(string prefab) => StockRules.Never(StockControl.Max(Here, prefab));

        protected int Stocked(string prefab) { Here.Stock().TryGetValue(prefab, out int n); return n; }

        /// <summary>Every chest labelled for this item is full.</summary>
        protected bool Full(string prefab) => Here.LabelsFull(prefab);

        /// <summary>Not to be gathered now.</summary>
        protected bool Unwanted(string prefab) => Never(prefab) || Full(prefab);

        /// <summary>What a tree, log, rock or stump drops when it breaks itself, or null if unknown.</summary>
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

        private static readonly List<string> s_gives = new List<string>();

        private static void Gives(DropTable t)
        {
            if (t?.m_drops == null) return;
            foreach (DropTable.DropData d in t.m_drops) if (d.m_item != null) s_gives.Add(d.m_item.name);
        }

        /// <summary>What a tree or rock gives when it breaks, into s_gives. A tree gives its wood as the logs it falls into, so those count, not its seeds.</summary>
        private static void GivesOf(Component c)
        {
            s_gives.Clear();
            GameObject log = c is TreeBase t ? t.m_logPrefab : null;
            for (int depth = 0; log != null && depth < 3; depth++)
            {
                TreeLog l = log.GetComponent<TreeLog>();
                if (l == null) break;
                Gives(l.m_dropWhenDestroyed);
                log = l.m_subLogPrefab;
            }
            if (s_gives.Count == 0) Gives(DropsOf(c));
            // a deposit nobody has hit yet gives nothing itself: the first blow turns it into the rock that does
            if (s_gives.Count == 0 && c is Destructible whole && whole.m_spawnWhenDestroyed)
            {
                Component rock = whole.m_spawnWhenDestroyed.GetComponentInChildren<MineRock5>(true);
                if (!rock) rock = whole.m_spawnWhenDestroyed.GetComponentInChildren<MineRock>(true);
                if (rock) Gives(DropsOf(rock));
            }
        }

        /// <summary>Why the last target a scan passed over was left, for the idle reason.</summary>
        protected string m_skipped = "";

        /// <summary>For scans: true when a tree or rock may be worked; remembers why one was passed over.</summary>
        protected bool MayGather(Component c, ICollection<string> stored)
        {
            GivesOf(c);
            return MayGather(s_gives, stored);
        }

        /// <param name="stored">What this job picks up. The rest of what a source gives doesn't count.</param>
        protected bool MayGather(IEnumerable<string> gives, ICollection<string> stored)
        {
            List<string> main = GatherRules.WorkedFor(gives, stored.Contains, GatherRules.Filler);
            if (!GatherRules.LeaveIt(main, Unwanted)) return true;
            m_skipped = WhyNot(main.FirstOrDefault(Full) ?? main[0]);
            return false;
        }

        protected string WhyNot(string prefab) =>
            Full(prefab) ? $"every chest labelled for {UiKit.ItemName(prefab)} is full" : $"the Stock tab says never to {UiKit.ItemName(prefab)}";

        /// <summary>The idle reason when a scan found nothing: why something was passed over, else the usual reason.</summary>
        protected string NothingLeft(string usual) => m_skipped.Length > 0 ? $"{m_skipped} ({usual} otherwise)" : usual;

        // ---------- dropping junk when every chest is full ----------

        private static readonly Dictionary<string, float> s_junked = new Dictionary<string, float>();

        /// <summary>Recently dropped as junk: not picked up again for 10 minutes.</summary>
        protected static bool Junked(string prefab) => s_junked.TryGetValue(prefab, out float until) && Time.time < until;

        protected bool IsJunk(ItemDrop.ItemData it)
        {
            string p = ItemUtil.PrefabName(it);
            return VillagerConfig.JunkSet.Contains(p) || Never(p);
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
                JobReport.Problem(V, $"every chest is full: dropped {string.Join(", ", names)}{(stacks > 3 ? "..." : "")} (junk, or never to be gathered)");
            }
            return stacks;
        }

        internal static void ResetLimits() => s_junked.Clear();
    }
}
