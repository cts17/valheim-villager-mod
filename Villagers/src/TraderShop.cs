using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A working Trader villager opens the game's own shop window.
    /// The window needs a Trader component, so each villager gets one on an inactive child object:
    /// inactive means the vanilla Trader code (greetings, animations) never runs on it.
    /// </summary>
    internal static class TraderShop
    {
        private const string ChildName = "VillagerStall";

        /// <summary>Where a line in the shop comes from.</summary>
        private enum Source { Stock, Weekly, Storehouse }

        private class Sale
        {
            public Source From;
            public string Key;     // the sales-book key: the prefab, "week:" + prefab, or "store:" + prefab
            public string Prefab;
        }

        private static readonly Dictionary<Trader.TradeItem, Sale> s_sales = new Dictionary<Trader.TradeItem, Sale>();

        public static void Open(Villager v, Player p)
        {
            if (StoreGui.instance == null) return;
            Trader trader = GetOrCreate(v);
            trader.m_name = v.VName;
            trader.m_items = BuildStock(v, p);
            if (trader.m_items.Count == 0)
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} has nothing to sell today");
                return;
            }
            StoreGui.instance.Show(trader);
            if (s_weeklyName.Length > 0) p.Message(MessageHud.MessageType.TopLeft, $"{v.VName}'s item of the week: {s_weeklyName}");
        }

        private static Trader GetOrCreate(Villager v)
        {
            Transform t = v.transform.Find(ChildName);
            if (t != null && t.TryGetComponent(out Trader existing)) return existing;
            var go = new GameObject(ChildName);
            go.SetActive(false); // before AddComponent, so Trader.Awake/Start never run
            go.transform.SetParent(v.transform, false);
            go.transform.localPosition = Vector3.zero;
            return go.AddComponent<Trader>();
        }

        private static ItemDrop Drop(string prefab)
        {
            GameObject go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            return go ? go.GetComponent<ItemDrop>() : null;
        }

        private static string s_weeklyName = "";

        // Boss keys in the order the game's biomes open up.
        private static readonly string[] s_keyOrder =
            { "", "defeated_eikthyr", "defeated_gdking", "defeated_bonemass", "defeated_dragon", "defeated_goblinking", "defeated_queen", "defeated_fader" };

        /// <summary>
        /// Phase 5 stock:
        /// - TraderStock lines whose boss is beaten, leaving out anything the settlement holds or its workers make;
        /// - each line can be bought TraderDailyStock times a day, refilled every morning;
        /// - prices rise 10% a purchase (up to +50%) and ease back a step a day;
        /// - one item of the week from the next biome (the first boss not yet beaten), at double price, changing every 7 days;
        /// - for other players, the Storehouse's surplus (above the stock targets), paid into the treasury chest.
        /// </summary>
        private static List<Trader.TradeItem> BuildStock(Villager v, Player p)
        {
            var items = new List<Trader.TradeItem>();
            s_sales.Clear();
            s_weeklyName = "";
            Settlement s = Settlement.For(v.Center, v.Radius);
            Dictionary<string, int> held = s.Stock();
            HashSet<string> made = Produced(s);
            int daily = VillagerConfig.TraderDailyStock.Value;
            List<VillagerConfig.StockLine> lines = VillagerConfig.ParseStock();

            void Add(ItemDrop drop, int stack, float price, Source from, string key)
            {
                var ti = new Trader.TradeItem
                {
                    m_prefab = drop,
                    m_stack = Mathf.Max(1, stack),
                    m_price = Mathf.Max(1, Mathf.RoundToInt(price)),
                    m_requiredGlobalKey = "" // already checked, for world and per-player keys alike
                };
                items.Add(ti);
                s_sales[ti] = new Sale { From = from, Key = key, Prefab = drop.gameObject.name };
            }

            foreach (VillagerConfig.StockLine line in lines)
            {
                if (!Progression.Has(line.GlobalKey)) continue; // not unlocked yet
                ItemDrop drop = Drop(line.Prefab);
                if (drop == null) { VLog.Once("stock-" + line.Prefab, $"TraderStock: no item called {line.Prefab}"); continue; }
                string prefab = drop.gameObject.name;
                if (VillagerConfig.TraderSkipsOwnGoods.Value && ((held.TryGetValue(prefab, out int n) && n > 0) || made.Contains(prefab))) continue;
                if (daily > 0 && TraderBook.Sold(v, prefab) >= daily) continue; // sold out until tomorrow morning
                Add(drop, line.Stack, line.Price * TraderBook.Markup(v, prefab), Source.Stock, prefab);
            }

            VillagerConfig.StockLine? weekly = WeeklyItem(lines);
            if (weekly != null)
            {
                ItemDrop drop = Drop(weekly.Value.Prefab);
                string key = "week:" + (drop ? drop.gameObject.name : "");
                if (drop != null && TraderBook.Sold(v, key) < VillagerConfig.TraderWeeklyStock.Value)
                {
                    Add(drop, weekly.Value.Stack, weekly.Value.Price * 2f * TraderBook.Markup(v, drop.gameObject.name), Source.Weekly, key);
                    s_weeklyName = Localization.instance.Localize(drop.m_itemData.m_shared.m_name);
                }
            }

            if (VillagerConfig.TraderSellsStorehouse.Value && !v.IsMine(p)) AddStorehouse(v, s, held, Add);
            return items;
        }

        private delegate void Adder(ItemDrop drop, int stack, float price, Source from, string key);

        private static void AddStorehouse(Villager v, Settlement s, Dictionary<string, int> held, Adder add)
        {
            Dictionary<string, int> targets = s.Targets(out _);
            var inStore = new Dictionary<string, int>();
            foreach (Container c in s.ChestsIn(RoleSign.Role.Storehouse))
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    string n = ItemUtil.PrefabName(it);
                    inStore.TryGetValue(n, out int x);
                    inStore[n] = x + it.m_stack;
                }
            foreach (var kv in inStore)
            {
                targets.TryGetValue(kv.Key, out int keep);
                held.TryGetValue(kv.Key, out int all);
                int surplus = Mathf.Min(kv.Value, all - keep);
                string key = "store:" + kv.Key;
                if (surplus - TraderBook.Sold(v, key) <= 0) continue;
                float price = SellPrice(kv.Key);
                if (price <= 0f) continue;
                ItemDrop drop = Drop(kv.Key);
                if (drop == null) continue;
                add(drop, 1, price * VillagerConfig.StorehouseMarkup.Value * TraderBook.Markup(v, kv.Key), Source.Storehouse, key);
            }
        }

        /// <summary>What one of an item is worth: its TraderBuys price, else the game's own value.</summary>
        public static float SellPrice(string prefab)
        {
            foreach (VillagerConfig.StockLine l in VillagerConfig.ParseBuys())
                if (l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase)) return l.Price;
            ItemDrop d = Drop(prefab);
            return d != null ? d.m_itemData.m_shared.m_value : 0f;
        }

        /// <summary>Items the settlement's workers make (JobProducts for every job they have).</summary>
        private static HashSet<string> Produced(Settlement s)
        {
            var set = new HashSet<string>();
            foreach (Villager o in Villager.Instances)
            {
                if (!o || !o.IsValid || o.CurrentMode != Villager.Mode.Work) continue;
                if (Vector3.Distance(o.transform.position, s.Center) > s.Radius) continue;
                foreach (Villager.JobType j in o.JobList)
                    if (VillagerConfig.Products.TryGetValue(j, out List<string> list)) foreach (string x in list) set.Add(x);
            }
            return set;
        }

        /// <summary>The item of the week: from the stock lines of the first boss not yet beaten, a different one each week.</summary>
        private static VillagerConfig.StockLine? WeeklyItem(List<VillagerConfig.StockLine> lines)
        {
            if (!VillagerConfig.TraderItemOfTheWeek.Value) return null;
            string next = s_keyOrder.FirstOrDefault(k => !Progression.Has(k));
            if (next == null) return null;
            List<VillagerConfig.StockLine> pool = lines.Where(l => l.GlobalKey == next).OrderByDescending(l => l.Price).ToList();
            if (pool.Count == 0) return null;
            int seed = ZNet.instance != null ? (int)(ZNet.instance.GetWorldUID() & 0x7fff) : 0;
            return pool[(TraderBook.Week + seed) % pool.Count];
        }

        /// <summary>After a purchase from a villager: book it, pay the right place, and refresh the list.</summary>
        public static void Bought(Villager v, Trader trader, Trader.TradeItem item, Player buyer)
        {
            if (!s_sales.TryGetValue(item, out Sale sale)) sale = new Sale { From = Source.Stock, Key = item.m_prefab.gameObject.name, Prefab = item.m_prefab.gameObject.name };
            TraderBook.Bought(v, sale.Key, sale.Prefab);

            if (sale.From == Source.Storehouse)
            {
                Settlement s = Settlement.For(v.Center, v.Radius);
                if (!ChestUtil.TakeOne(s.ChestsIn(RoleSign.Role.Storehouse), sale.Prefab))
                    Plugin.Log.LogWarning($"[Villagers] sold {sale.Prefab} from the Storehouse but couldn't take it out of a chest (in use?)");
                Container treasury = Treasury(s);
                if (treasury == null || !ChestUtil.AddTo(treasury, "Coins", item.m_price))
                    v.SendTradeIncome(item.m_price); // no treasury chest: the trader carries the coins as before
            }
            else if (VillagerConfig.TraderPaysOwner.Value && !v.IsMine(buyer))
            {
                v.SendTradeIncome(item.m_price);
            }

            int daily = VillagerConfig.TraderDailyStock.Value;
            if (sale.From == Source.Stock && daily > 0)
            {
                int left = daily - TraderBook.Sold(v, sale.Key);
                buyer?.Message(MessageHud.MessageType.TopLeft, left > 0 ? $"{v.VName}: {left} more of those today" : $"{v.VName}: that's the last of those until tomorrow");
            }
            trader.m_items = BuildStock(v, buyer);
        }

        /// <summary>The treasury: a chest in the Market, else a Storehouse chest that already holds coins, else any Storehouse chest.</summary>
        public static Container Treasury(Settlement s)
        {
            Container c = s.ChestsIn(RoleSign.Role.Market).FirstOrDefault();
            if (c != null) return c;
            List<Container> store = s.ChestsIn(RoleSign.Role.Storehouse);
            return store.FirstOrDefault(x => x.GetInventory().CountItems("$item_coins") > 0) ?? store.FirstOrDefault();
        }

        /// <summary>The villager behind a Trader component, or null for real traders like Haldor.</summary>
        public static Villager VillagerOf(Trader t)
        {
            if (t == null || t.gameObject.name != ChildName || t.transform.parent == null) return null;
            return t.transform.parent.GetComponent<Villager>();
        }
    }

    /// <summary>Boss progression, for both world keys and the per-player keys some world settings use.</summary>
    internal static class Progression
    {
        public static bool Has(string key)
        {
            if (string.IsNullOrEmpty(key)) return true;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(key)) return true;
            Player p = Player.m_localPlayer;
            return p != null && p.HaveUniqueKey(key);
        }
    }

    [HarmonyPatch(typeof(Trader), nameof(Trader.OnBought))]
    internal static class Trader_OnBought_Patch
    {
        // __args instead of a named parameter, so a renamed parameter can't break patching.
        private static bool Prefix(Trader __instance, object[] __args)
        {
            Villager v = TraderShop.VillagerOf(__instance);
            if (v == null) return true;

            Player buyer = Player.m_localPlayer;
            if (buyer != null) buyer.Message(MessageHud.MessageType.TopLeft, $"{v.VName}: Thank you!");

            var item = __args != null && __args.Length > 0 ? __args[0] as Trader.TradeItem : null;
            if (item != null) TraderShop.Bought(v, __instance, item, buyer);
            return false; // skip the vanilla animation and voice line, which need parts a villager doesn't have
        }
    }

    [HarmonyPatch(typeof(Trader), nameof(Trader.OnSold))]
    internal static class Trader_OnSold_Patch
    {
        private static bool Prefix(Trader __instance)
        {
            return TraderShop.VillagerOf(__instance) == null;
        }
    }

    [HarmonyPatch(typeof(StoreGui), nameof(StoreGui.SellItem))]
    internal static class StoreGui_SellItem_Patch
    {
        private static bool Prefix(StoreGui __instance)
        {
            // Selling to a villager goes through TraderMarket (use an item on them), with falling prices.
            Villager v = TraderShop.VillagerOf(__instance.m_trader);
            if (v == null) return true;
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"To sell, close this and use the item on {v.VName}");
            return false;
        }
    }
}
