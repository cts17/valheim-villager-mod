using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Stock tab's rules: for each item, how many villagers leave in the chests and how many they craft up to.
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
        private static readonly int K_Defaults = "vlg_stock_defaults".GetStableHashCode();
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
        public static int StampOf(Settlement s) => Of(s).Text.GetHashCode() * 2 + (Defaults(s) ? 1 : 0);

        // ---------- the default crafts ----------

        /// <summary>For idle reasons, when nothing they could make is turned on.</summary>
        public const string OffWhy = "nothing to make is turned on (see the Stock tab, or turn on Auto-craft)";

        /// <summary>
        /// Crafters here make their usual things by themselves (home dishes, beers, bars, gear). Off until a player turns it on: then
        /// they make only what a player approved, put on a building's list, or gave an amount on the Stock tab.
        /// </summary>
        public static bool Defaults(SettlementBanner b) =>
            b != null && b.NView != null && b.NView.IsValid() && b.NView.GetZDO().GetBool(K_Defaults, false);

        public static bool Defaults(Settlement s) => s != null && Defaults(SettlementBanner.FindAtHome(s.Center));

        /// <summary>The default crafts are off and no item has been given an amount.</summary>
        public static bool NothingOn(Settlement s)
        {
            if (Defaults(s)) return false;
            foreach (KeyValuePair<string, StockRule> kv in Rules(s)) if (kv.Value.Max > 0) return false;
            return true;
        }

        /// <summary>The jobs the default crafts are for.</summary>
        public static bool IsCrafter(Villager v) => v.Holds(Villager.JobType.Cook) || v.Holds(Villager.JobType.Brewer) || v.Holds(Villager.JobType.Apothecary)
            || v.Holds(Villager.JobType.Blacksmith) || v.Holds(Villager.JobType.Tanner) || v.Holds(Villager.JobType.Stoker);

        /// <summary>The stone of the settlement a crafter works at, or null when they aren't one or don't work at any.</summary>
        public static SettlementBanner CraftsAt(Villager v) =>
            v != null && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome && IsCrafter(v) ? SettlementBanner.FindAtHome(v.HomePos) : null;

        private static readonly RoleSign.Role[] s_craftLists = { RoleSign.Role.Tavern, RoleSign.Role.Apothecary, RoleSign.Role.Blacksmith, RoleSign.Role.Tannery };

        /// <summary>A player put this item on the Tavern's, Apothecary's, Blacksmith's or Tannery's list.</summary>
        public static bool Listed(Settlement s, string prefab)
        {
            if (s == null || prefab == null) return false;
            foreach (RoleSign sign in s.Signs)
                if (sign && sign.TargetsText.Length > 0 && Array.IndexOf(s_craftLists, sign.CurrentRole) >= 0 && sign.ListOrDefault().ContainsKey(prefab)) return true;
            return !s.HasRole(RoleSign.Role.Apothecary) && KeepLists.SignList(s, RoleSign.Role.Apothecary).ContainsKey(prefab); // the drinks on the Tavern's sign
        }

        /// <summary>Whether crafters here make this crafted item without being asked for it.</summary>
        public static bool MayMake(Settlement s, string prefab) =>
            StockRules.MayMake(Max(s, prefab), true, Listed(s, prefab), Usual(Defaults(s), prefab));

        /// <summary>Whether the default crafts, when on, cover this item. Of food and drink that's only what the config names.</summary>
        public static bool Usual(bool defaults, string prefab)
        {
            if (!defaults) return false;
            StockItem i = StockItems.Of(prefab);
            return StockRules.Usual(true, Feasts.IsFeast(prefab) ? StockKind.Food : i != null ? i.Kind : StockKind.Other, VillagerConfig.DefaultMeals.ContainsKey(prefab) || VillagerConfig.DefaultBeers.ContainsKey(prefab));
        }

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

        /// <summary>A slider or a typed number: the amount itself. A maximum below 0 takes it off.</summary>
        public static void RequestSet(SettlementBanner b, string prefab, bool max, int to)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, $"{prefab}:{(max ? "setmax" : "setmin")}:{to}");
        }

        /// <summary>The "never" button: a maximum of 0, or none set again.</summary>
        public static void RequestNever(SettlementBanner b, string prefab, bool never)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, $"{prefab}:never:{(never ? 1 : 0)}");
        }

        /// <summary>The default crafts, on or off.</summary>
        public static void RequestDefaults(SettlementBanner b, bool on)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, $"{AnyItem}:defaults:{(on ? 1 : 0)}");
        }

        /// <summary>The switch in a villager's window: turns the default crafts of their settlement on or off.</summary>
        public static void ToggleDefaults(Villager v)
        {
            SettlementBanner b = CraftsAt(v);
            Player p = Player.m_localPlayer;
            if (b == null || p == null) return;
            if (!PrivateArea.CheckAccess(b.transform.position, 0f, true, false))
            {
                p.Message(MessageHud.MessageType.Center, "Warded");
                return;
            }
            bool on = !Defaults(b);
            RequestDefaults(b, on);
            p.Message(MessageHud.MessageType.Center, on ? "Auto-craft on" : "Auto-craft off");
        }

        private const string AnyItem = "*";

        /// <summary>On the game that owns the stone.</summary>
        internal static void RPC_Set(SettlementBanner b, string text)
        {
            ZNetView nv = b != null ? b.NView : null;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            string[] f = (text ?? "").Split(':');
            if (f.Length != 3 || !int.TryParse(f[2], out int by)) return;
            if (f[0] == AnyItem && f[1] == "defaults") { nv.GetZDO().Set(K_Defaults, by != 0); return; }
            if (StockItems.Of(f[0]) == null) return;
            by = Mathf.Clamp(by, -StockRules.Top, StockRules.Top);
            Dictionary<string, StockRule> rules = StockRules.Parse(nv.GetZDO().GetString(K_Rules, ""));
            if (!rules.TryGetValue(f[0], out StockRule r)) r = StockRule.None;
            if (f[1] == "setmax") r.Max = StockRules.SetMax(by);
            else if (f[1] == "never") r.Max = by != 0 ? 0 : StockRule.NoMax;
            else if (f[1] == "setmin") r.Min = StockRules.SetMin(by);
            else return;
            rules[f[0]] = r;
            nv.GetZDO().Set(K_Rules, StockRules.ToText(rules));
            s_last = null;
        }
    }
}
