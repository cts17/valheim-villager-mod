using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Stock tab's rules: for each item, how many villagers leave in the chests and how many they make or gather up to.
    /// Kept on the settlement stone, so everyone's game has them. Players change them by a step at a time, sent to whichever
    /// game owns the stone: two players at the same item, or quick clicks, add up.
    ///
    /// The minimum is held where villagers look for things in the chests and where they take them (ChestUtil, CraftUtil), so
    /// it counts for every job, meal and errand. Carrying goods from one settlement chest to another isn't using them. A
    /// villager's own chest, a dining table and what's set aside for someone are outside it.
    /// </summary>
    internal static class StockControl
    {
        private static readonly int K_Rules = "vlg_stock_rules".GetStableHashCode();
        public const string Rpc = "VLG_StockRule";

        private sealed class Book
        {
            public string Text = "";
            public Dictionary<string, StockRule> Rules = new Dictionary<string, StockRule>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, int> MinByShared = new Dictionary<string, int>();
        }

        private static readonly Book s_empty = new Book();
        private static readonly Dictionary<ZDOID, Book> s_books = new Dictionary<ZDOID, Book>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld() { s_books.Clear(); s_lastFor = null; s_last = null; }

        // ---------- reading ----------

        private static Settlement s_lastFor;
        private static int s_lastFrame = -1;
        private static Book s_last;

        private static Book Of(Settlement s)
        {
            if (s == null) return s_empty;
            if (s_last != null && ReferenceEquals(s, s_lastFor) && s_lastFrame == Time.frameCount) return s_last;
            s_lastFor = s;
            s_lastFrame = Time.frameCount;
            return s_last = Of(SettlementBanner.FindAtHome(s.Center));
        }

        private static Book Of(SettlementBanner b)
        {
            ZNetView nv = b != null ? b.NView : null;
            if (nv == null || !nv.IsValid()) return s_empty;
            ZDO z = nv.GetZDO();
            string text = z.GetString(K_Rules, "");
            if (text.Length == 0) return s_empty;
            if (s_books.TryGetValue(z.m_uid, out Book had) && had.Text == text) return had;
            var book = new Book { Text = text, Rules = StockRules.Parse(text) };
            foreach (KeyValuePair<string, StockRule> kv in book.Rules)
            {
                if (kv.Value.Min <= 0) continue;
                ItemDrop.ItemData it = UiKit.ItemData(kv.Key);
                if (it != null) book.MinByShared[it.m_shared.m_name] = kv.Value.Min;
            }
            s_books[z.m_uid] = book;
            return book;
        }

        /// <summary>Every rule of this settlement. Shared: read it, never change it.</summary>
        public static Dictionary<string, StockRule> Rules(Settlement s) => Of(s).Rules;

        /// <summary>Changes whenever a rule does, for plans that wait until something is different.</summary>
        public static int StampOf(Settlement s) => Of(s).Text.GetHashCode();

        public static StockRule RuleOf(Settlement s, string prefab) =>
            prefab != null && Of(s).Rules.TryGetValue(prefab, out StockRule r) ? r : StockRule.None;

        /// <summary>The maximum set for this item (prefab), or StockRule.NoMax.</summary>
        public static int Max(Settlement s, string prefab) => RuleOf(s, prefab).Max;

        /// <summary>The settlement holds the maximum set for this item, counting what's on its way.</summary>
        public static bool AtMax(Settlement s, string prefab)
        {
            int max = Max(s, prefab);
            if (max < 0) return false;
            s.Stock().TryGetValue(prefab, out int held);
            return StockRules.Full(held, max);
        }

        /// <summary>How many more of this item (prefab) may be made.</summary>
        public static int Room(Settlement s, string prefab)
        {
            int max = Max(s, prefab);
            if (max < 0) return int.MaxValue;
            s.Stock().TryGetValue(prefab, out int held);
            return StockRules.Room(held, max);
        }

        /// <summary>The minimum by an item's $name (0: none).</summary>
        public static int MinOf(Settlement s, string shared) =>
            shared != null && Of(s).MinByShared.TryGetValue(shared, out int n) ? n : 0;

        /// <summary>The minimums by $name. Shared: read it, never change it.</summary>
        public static Dictionary<string, int> Minimums(Settlement s) => Of(s).MinByShared;

        // ---------- what may be used ----------

        /// <summary>
        /// How many of an item ($name) villagers may still take out of the settlement's chests, counted now
        /// (int.MaxValue when it has no minimum). A chest somebody has open counts towards the minimum.
        /// </summary>
        public static int Spare(Settlement s, string shared)
        {
            int min = MinOf(s, shared);
            if (min <= 0) return int.MaxValue;
            int held = 0;
            foreach (Container c in s.Chests()) held += Count(c, shared);
            foreach (Container c in s.OpenChests()) held += Count(c, shared);
            return StockRules.Spare(held, min);
        }

        public static int SpareOf(Settlement s, string prefab)
        {
            if (Of(s).MinByShared.Count == 0) return int.MaxValue;
            ItemDrop.ItemData it = UiKit.ItemData(prefab);
            return it == null ? int.MaxValue : Spare(s, it.m_shared.m_name);
        }

        /// <summary>Villagers may take this from the settlement's chests: there are more than the minimum.</summary>
        public static bool MayUse(Settlement s, ItemDrop.ItemData it) => it != null && Spare(s, it.m_shared.m_name) > 0;

        /// <summary>The settlement whose minimums count for this chest, or null: it has none, or the chest isn't one of its stores.</summary>
        public static Settlement Guarding(Container c)
        {
            if (!c) return null;
            SettlementBanner b = SettlementBanner.FindCovering(c.transform.position);
            if (b == null || Of(b).MinByShared.Count == 0) return null;
            Settlement s = Settlement.For(b.transform.position, b.Range);
            return s.Chests().Contains(c) || s.OpenChests().Contains(c) ? s : null;
        }

        /// <summary>There are some in the chests, all of them kept back.</summary>
        public static bool HeldBack(Settlement s, string shared) =>
            MinOf(s, shared) > 0 && CraftUtil.InChests(s, shared) > 0 && Spare(s, shared) <= 0;

        private static int Count(Container c, string shared)
        {
            int n = 0;
            if (!c || c.GetInventory() == null) return 0;
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                if (it.m_shared.m_name == shared && !Pickup.Reserved(it)) n += it.m_stack;
            return n;
        }

        // ---------- changing ----------

        /// <summary>A click on + or -: the minimum or the maximum of one item, by this much.</summary>
        public static void Request(SettlementBanner b, string prefab, bool max, int by)
        {
            if (b == null || b.NView == null || !b.NView.IsValid() || by == 0) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, $"{prefab}:{(max ? "max" : "min")}:{by}");
        }

        /// <summary>The "never" button: a maximum of 0, or none set again.</summary>
        public static void RequestNever(SettlementBanner b, string prefab, bool never)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, $"{prefab}:never:{(never ? 1 : 0)}");
        }

        /// <summary>On the game that owns the stone.</summary>
        internal static void RPC_Step(SettlementBanner b, string text)
        {
            ZNetView nv = b != null ? b.NView : null;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            string[] f = (text ?? "").Split(':');
            if (f.Length != 3 || !int.TryParse(f[2], out int by) || StockItems.Of(f[0]) == null) return;
            by = Mathf.Clamp(by, -StockRules.Top, StockRules.Top);
            Dictionary<string, StockRule> rules = StockRules.Parse(nv.GetZDO().GetString(K_Rules, ""));
            if (!rules.TryGetValue(f[0], out StockRule r)) r = StockRule.None;
            if (f[1] == "max") r.Max = StockRules.StepMax(r.Max, by, StockItems.NormalMax(f[0]));
            else if (f[1] == "never") r.Max = by != 0 ? 0 : StockRule.NoMax;
            else if (f[1] == "min") r.Min = StockRules.StepMin(r.Min, by);
            else return;
            rules[f[0]] = r;
            nv.GetZDO().Set(K_Rules, StockRules.ToText(rules));
            s_last = null;
        }
    }
}
