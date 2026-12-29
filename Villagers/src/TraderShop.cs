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
    /// <summary>One thing a villager trader has for sale.</summary>
    internal class ShopLine
    {
        public ItemDrop Drop;
        public string Prefab;
        public int Stack;
        public int Price;
        public float Exact;     // the same before rounding
        public TraderShop.Source From;
        public string Key;      // the sales-book key: the prefab, "week:" + prefab, or "store:" + prefab
        public int Left = -1;   // how many more can be bought today (this week for the item of the week); -1 = no limit
        public string Name => Drop != null ? Localization.instance.Localize(Drop.m_itemData.m_shared.m_name) : Prefab;
    }

    /// <summary>
    /// What a working Trader villager sells, and the purchase itself. The mod's own trade window
    /// (TradeWindow) shows it; the game's shop window is kept as a fallback, which needs a Trader component,
    /// so each villager gets one on an inactive child object (inactive: the vanilla Trader code never runs on it).
    /// </summary>
    internal static class TraderShop
    {
        private const string ChildName = "VillagerStall";

        /// <summary>Where a line in the shop comes from.</summary>
        public enum Source { Stock, Weekly, Storehouse }

        private static readonly Dictionary<Trader.TradeItem, ShopLine> s_sales = new Dictionary<Trader.TradeItem, ShopLine>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_sales.Clear();
        }


        /// <summary>Talking to a working trader: the trade window, else the game's shop window.</summary>
        public static void Open(Villager v, Player p)
        {
            if (!OpenNow(v, p)) return;
            if (VillagerConfig.TraderWindow.Value && TradeWindow.Open(v, p, null)) return;
            OpenStoreGui(v, p);
        }

        /// <summary>
        /// A trader trades only at their stall in the Market, during their shift as a trader. Outside it the
        /// shop is shut; away from the stall (walking there, storing coins) they send you to it.
        /// </summary>
        public static bool OpenNow(Villager v, Player p)
        {
            if (v == null) return false;
            if (v.IsResident)
            {
                if (v.ResidentRole != Residents.Trader) return false;
                if (ResidentOpen()) return true;
                p?.Message(MessageHud.MessageType.Center, "Closed until morning");
                return false;
            }
            if (!v.OnDuty(Villager.JobType.Trader))
            {
                p?.Message(MessageHud.MessageType.Center, v.Shifts.Day == ShiftRules.Trader ? "Closed until morning"
                    : "Open in the evening");
                return false;
            }
            // anywhere at the Market will do, not only the exact spot by the stall
            if (!AtMarket(v))
            {
                p?.Message(MessageHud.MessageType.Center, "Only at the Market");
                return false;
            }
            return true;
        }

        /// <summary>The trader of another mod's village sells by day, wherever they are.</summary>
        public static bool ResidentOpen() => ResidentRules.Open(Routine.DayFraction(), VillagerConfig.WakeAt.Value, Routine.NightAt);

        /// <summary>What that trader sells: only the list their village sets, each line so many times a day.</summary>
        private static List<ShopLine> ResidentLines(Villager v)
        {
            var items = new List<ShopLine>();
            foreach (ResidentGood g in ResidentRules.Goods(v.Zdo.GetString(Residents.K_Goods, "")))
            {
                ItemDrop drop = Drop(g.Prefab);
                if (drop == null) { VLog.Once("stock-" + g.Prefab, $"a village's trader: no item called {g.Prefab}"); continue; }
                string prefab = drop.gameObject.name;
                int left = g.Daily > 0 ? g.Daily - TraderBook.Sold(v, prefab) : -1;
                if (g.Daily > 0 && left <= 0) continue; // sold out until tomorrow morning
                float price = g.Price * TraderBook.Markup(v, prefab);
                items.Add(new ShopLine { Drop = drop, Prefab = prefab, Stack = g.Stack, Price = Mathf.Max(1, Mathf.RoundToInt(price)), Exact = price, From = Source.Stock, Key = prefab, Left = left });
            }
            return items;
        }

        /// <summary>
        /// The trader is at the market: at the stall, inside the Market building or within 12 m of its sign (or of
        /// its seat); with no Market sign, within 12 m of where it stands to trade (the settlement stone).
        /// </summary>
        public static bool AtMarket(Villager v)
        {
            if ((v.Status ?? "").StartsWith("open for trade")) return true;
            Vector3 me = v.transform.position;
            Chair seat = Seats.SeatOf(v);
            if (seat != null && Vector3.Distance(seat.transform.position, me) <= 12f) return true;
            RoleSign market = Settlement.For(v.Center, v.Radius).SignOf(RoleSign.Role.Market);
            if (market != null) return market.Covers(me) || Vector3.Distance(market.transform.position, me) <= 12f;
            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            return b != null && Vector3.Distance(b.transform.position, me) <= 12f;
        }

        /// <summary>The game's own shop window (buying only; selling is by using an item on the trader).</summary>
        public static void OpenStoreGui(Villager v, Player p)
        {
            if (StoreGui.instance == null) return;
            Trader trader = GetOrCreate(v);
            trader.m_name = v.VName;
            trader.m_items = BuildStock(v, p, out string weekly);
            if (trader.m_items.Count == 0)
            {
                p.Message(MessageHud.MessageType.Center, "Nothing today");
                return;
            }
            StoreGui.instance.Show(trader);
            if (weekly.Length > 0) p.Message(MessageHud.MessageType.TopLeft, $"{v.VName}'s item of the week: {weekly}");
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

        public static ItemDrop Drop(string prefab)
        {
            GameObject go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            return go ? go.GetComponent<ItemDrop>() : null;
        }

        private static List<Trader.TradeItem> BuildStock(Villager v, Player p, out string weeklyName)
        {
            var items = new List<Trader.TradeItem>();
            s_sales.Clear();
            foreach (ShopLine l in Lines(v, p, out weeklyName))
            {
                var ti = new Trader.TradeItem
                {
                    m_prefab = l.Drop,
                    m_stack = l.Stack,
                    m_price = l.Price,
                    m_requiredGlobalKey = "" // already checked, for world and per-player keys alike
                };
                items.Add(ti);
                s_sales[ti] = l;
            }
            return items;
        }

        /// <summary>
        /// What the trader has for sale right now:
        /// - TraderStock lines whose age you've reached (the line's boss and the item's TraderItemAges boss both beaten),
        ///   leaving out anything the settlement holds or its workers make;
        /// - each line can be bought TraderDailyStock times a day, refilled every morning;
        /// - prices rise 10% a purchase (up to +50%) and ease back a step a day;
        /// - One item of the week from the newest age you've reached, at TraderWeeklyPrice, changing every 7 days;
        /// - for other players, the Storehouse's surplus (above the stock targets) from ages they've reached, paid into the treasury chest.
        /// </summary>
        public static List<ShopLine> Lines(Villager v, Player p, out string weeklyName)
        {
            var items = new List<ShopLine>();
            weeklyName = "";
            if (v.IsResident) return ResidentLines(v);
            Settlement s = Settlement.For(v.Center, v.Radius);
            Dictionary<string, int> held = s.Stock();
            HashSet<string> made = Produced(s);
            int daily = VillagerConfig.TraderDailyStock.Value;
            // the trader's biome list from villagers.traders.yaml, each line gated as the file says.
            List<VillagerConfig.StockLine> lines = TraderBiomes.Lines(TraderBiomes.IdOf(v));
            List<VillagerConfig.StockLine> open = lines.Where(l => TraderBiomes.Open(l, p)).ToList();

            void Add(ItemDrop drop, int stack, float price, Source from, string key, int left)
            {
                items.Add(new ShopLine
                {
                    Drop = drop,
                    Prefab = drop.gameObject.name,
                    Stack = Mathf.Max(1, stack),
                    Price = Mathf.Max(1, Mathf.RoundToInt(price)),
                    Exact = price,
                    From = from,
                    Key = key,
                    Left = left
                });
            }

            foreach (VillagerConfig.StockLine line in open)
            {
                ItemDrop drop = Drop(line.Prefab);
                if (drop == null) { VLog.Once("stock-" + line.Prefab, $"{TraderConfig.FileName}: no item called {line.Prefab}"); continue; }
                string prefab = drop.gameObject.name;
                if (VillagerConfig.TraderSkipsOwnGoods.Value && ((held.TryGetValue(prefab, out int n) && n > 0) || made.Contains(prefab))) continue;
                int left = daily > 0 ? daily - TraderBook.Sold(v, prefab) : -1;
                if (daily > 0 && left <= 0) continue; // sold out until tomorrow morning
                Add(drop, line.Stack, line.Price * TraderBook.Markup(v, prefab), Source.Stock, prefab, left);
            }

            VillagerConfig.StockLine? weekly = WeeklyItem(open);
            if (weekly != null)
            {
                ItemDrop drop = Drop(weekly.Value.Prefab);
                string key = "week:" + (drop ? drop.gameObject.name : "");
                int left = drop != null ? VillagerConfig.TraderWeeklyStock.Value - TraderBook.Sold(v, key) : 0;
                if (drop != null && left > 0)
                {
                    float share = Mathf.Clamp(VillagerConfig.TraderWeeklyPrice.Value, 0.05f, 10f);
                    Add(drop, weekly.Value.Stack, weekly.Value.Price * share * TraderBook.Markup(v, drop.gameObject.name), Source.Weekly, key, left);
                    weeklyName = Localization.instance.Localize(drop.m_itemData.m_shared.m_name);
                }
            }

            if (VillagerConfig.TraderSellsStorehouse.Value && !v.IsMine(p)) AddStorehouse(v, s, held, Add);
            return items;
        }

        private delegate void Adder(ItemDrop drop, int stack, float price, Source from, string key, int left);

        private static void AddStorehouse(Villager v, Settlement s, Dictionary<string, int> held, Adder add)
        {
            Dictionary<string, int> targets = s.Targets(out _);
            // with a Market list, only the listed goods, from every chest (what the settlement holds), above
            // the larger of the stock target and the amount kept back.
            Dictionary<string, int> market = KeepLists.SignList(s, RoleSign.Role.Market);
            // What a sale takes is gone from the chests, so the sales book isn't taken off again here (10 spare sold out after 5).
            var inStore = new Dictionary<string, int>();
            foreach (Container c in SoldFrom(s))
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    if (Pickup.Reserved(it) || !AsNew(it)) continue;
                    string n = ItemUtil.PrefabName(it);
                    inStore.TryGetValue(n, out int x);
                    inStore[n] = x + it.m_stack;
                }
            if (market.Count > 0)
            {
                foreach (var kv in market)
                {
                    if (!ItemAge.Reached(kv.Key, "")) continue;
                    targets.TryGetValue(kv.Key, out int target);
                    held.TryGetValue(kv.Key, out int all);
                    inStore.TryGetValue(kv.Key, out int there);
                    string key = "store:" + kv.Key;
                    int left = Mathf.Min(Mathf.Min(there, all - Mathf.Max(target, kv.Value)), StockControl.SpareOf(s, kv.Key)); // nor below the Stock tab's minimum
                    if (left <= 0) continue;
                    float price = SellPrice(kv.Key);
                    if (price <= 0f) continue;
                    ItemDrop drop = Drop(kv.Key);
                    if (drop == null) continue;
                    add(drop, 1, price * VillagerConfig.StorehouseMarkup.Value * TraderBook.Markup(v, kv.Key), Source.Storehouse, key, left);
                }
                return;
            }
            foreach (var kv in inStore)
            {
                if (!ItemAge.Reached(kv.Key, "")) continue; // the buyer hasn't reached that age yet
                targets.TryGetValue(kv.Key, out int keep);
                held.TryGetValue(kv.Key, out int all);
                string key = "store:" + kv.Key;
                int left = Mathf.Min(Mathf.Min(kv.Value, all - keep), StockControl.SpareOf(s, kv.Key));
                if (left <= 0) continue;
                float price = SellPrice(kv.Key);
                if (price <= 0f) continue;
                ItemDrop drop = Drop(kv.Key);
                if (drop == null) continue;
                add(drop, 1, price * VillagerConfig.StorehouseMarkup.Value * TraderBook.Markup(v, kv.Key), Source.Storehouse, key, left);
            }
        }

        /// <summary>
        /// The chests the settlement's own goods are sold from: with a list on the Market sign, all it may use (as it counts
        /// them); else the Storehouse's.
        /// </summary>
        private static List<Container> SoldFrom(Settlement s) =>
            KeepLists.SignList(s, RoleSign.Role.Market).Count > 0 ? s.Chests() : s.ChestsIn(RoleSign.Role.Storehouse);

        /// <summary>Takes one of the settlement's goods out of a chest for a buyer, and has what's left counted again at once.</summary>
        private static bool TakeSold(Villager v, string prefab)
        {
            Settlement s = Settlement.For(v.Center, v.Radius);
            // not from a chest another game was using a moment ago: this takes it over, so a second try goes through
            if (!ChestUtil.TakeOne(SoldFrom(s), prefab, only: AsNew)) return false;
            s.StockChanged();
            return true;
        }

        /// <summary>
        /// As it was made: not upgraded, and nothing another mod keeps on it (Epic Loot's enchantment, for one). A buyer gets a
        /// new one of the same kind, so anything better stays in the chest.
        /// </summary>
        private static bool AsNew(ItemDrop.ItemData it) => it.m_quality <= 1 && (it.m_customData == null || it.m_customData.Count == 0);

        /// <summary>What one of an item is worth: its TraderBuys price, else the game's own value.</summary>
        public static float SellPrice(string prefab)
        {
            foreach (VillagerConfig.StockLine l in VillagerConfig.ParseBuys())
                if (l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase)) return l.Price;
            float each = TraderValues.BuyEach(prefab);
            ItemDrop d = Drop(prefab);
            return Mathf.Max(each, d != null ? d.m_itemData.m_shared.m_value : 0f);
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

        /// <summary>
        /// The item of the week comes from the newest age you've reached: the stock lines of the last boss you've
        /// beaten (or the lines with no boss, before Eikthyr).
        /// </summary>
        private static VillagerConfig.StockLine? WeeklyItem(List<VillagerConfig.StockLine> lines)
        {
            if (!VillagerConfig.TraderItemOfTheWeek.Value) return null;
            List<VillagerConfig.StockLine> open = lines; // already gated
            List<VillagerConfig.StockLine> pool = null;
            for (int i = ItemAge.Order.Length - 1; i >= 0 && (pool == null || pool.Count == 0); i--)
            {
                string key = ItemAge.Order[i];
                if (!Progression.Has(key)) continue;
                pool = open.Where(l => ItemAge.Later(l.GlobalKey, ItemAge.KeyOf(l.Prefab)) == key).OrderByDescending(l => l.Price).ToList();
            }
            if (pool == null || pool.Count == 0) pool = open.OrderByDescending(l => l.Price).ToList();
            if (pool.Count == 0) return null;
            int seed = ZNet.instance != null ? (int)(ZNet.instance.GetWorldUID() & 0x7fff) : 0;
            return pool[(TraderBook.Week + seed) % pool.Count];
        }

        /// <summary>
        /// What this line costs after 'more' further purchases: each one puts the price up a little.
        /// </summary>
        public static int PriceAfter(Villager v, ShopLine line, int more) =>
            Mathf.Max(1, Mathf.RoundToInt(line.Exact / TraderBook.Markup(v, line.Prefab) * TraderBook.Markup(v, line.Prefab, more)));

        /// <summary>
        /// A purchase in the trade window: checks coins and room, takes Storehouse goods out of their chest,
        /// takes the coins, gives the item and books the sale. Returns what to tell the buyer.
        /// </summary>
        public static bool Buy(Villager v, Player p, ShopLine line, out string message)
        {
            message = "";
            Inventory inv = p.GetInventory();
            ItemDrop coin = Drop("Coins");
            if (coin == null || line == null || line.Drop == null) { message = "Not for sale now"; return false; }
            string coinName = coin.m_itemData.m_shared.m_name;
            if (inv.CountItems(coinName) < line.Price) { message = $"Costs {line.Price}"; return false; }
            if (!inv.CanAddItem(line.Drop.gameObject, line.Stack)) { message = "Pack full"; return false; }

            if (line.From == Source.Storehouse)
            {
                if (!TakeSold(v, line.Prefab))
                {
                    message = "Chest in use, try again";
                    return false;
                }
            }

            inv.RemoveItem(coinName, line.Price);
            TraderMarket.Give(p, line.Prefab, line.Stack);
            Booked(v, line, line.Price, p);
            message = $"{line.Stack} {line.Name}, -{line.Price} coins";
            return true;
        }

        /// <summary>After a purchase in the game's shop window: book it, pay the right place, and refresh the list.</summary>
        public static bool Bought(Villager v, Trader trader, Trader.TradeItem item, Player buyer)
        {
            if (!s_sales.TryGetValue(item, out ShopLine line))
                line = new ShopLine { From = Source.Stock, Key = item.m_prefab.gameObject.name, Prefab = item.m_prefab.gameObject.name, Drop = item.m_prefab };
            if (line.From == Source.Storehouse)
            {
                if (!TakeSold(v, line.Prefab))
                {
                    // The game's window has already handed it over and taken the coins. Without the chest's copy that
                    // made one from nothing: take it back and return the coins.
                    if (!UndoPurchase(buyer, item))
                        Plugin.Log.LogWarning($"[Villagers] sold {line.Prefab} from the settlement's chests but couldn't take it out of a chest, nor back from the buyer");
                    buyer?.Message(MessageHud.MessageType.Center, "Chest in use, try again. Coins back");
                    trader.m_items = BuildStock(v, buyer, out _);
                    return false;
                }
            }
            Booked(v, line, item.m_price, buyer);
            trader.m_items = BuildStock(v, buyer, out _);
            return true;
        }

        /// <summary>Takes a purchase back out of the buyer's inventory and refunds it. False when it isn't there any more.</summary>
        private static bool UndoPurchase(Player buyer, Trader.TradeItem item)
        {
            if (buyer == null || item == null || item.m_prefab == null) return false;
            Inventory inv = buyer.GetInventory();
            ItemDrop.ItemData like = item.m_prefab.m_itemData;
            int stack = Mathf.Max(1, item.m_stack);
            var stacks = ItemUtil.SameLoose(inv, like);
            int have = 0;
            foreach (ItemDrop.ItemData it in stacks) have += it.m_stack;
            if (have < stack) return false;
            ItemUtil.RemoveFrom(inv, stacks, stack);
            if (item.m_price > 0) TraderMarket.Give(buyer, "Coins", item.m_price);
            return true;
        }

        /// <summary>Books a sale and pays the treasury (Storehouse goods) or the owner (another player's purchase).</summary>
        private static void Booked(Villager v, ShopLine line, int price, Player buyer)
        {
            TraderBook.Bought(v, line.Key, line.Prefab);
            bool vanish = TraderConfig.Current == null || TraderConfig.Current.CoinsVanish; // the coins go off with the goods

            if (vanish) { }
            else if (line.From == Source.Storehouse)
            {
                Settlement s = Settlement.For(v.Center, v.Radius);
                Container treasury = Treasury(s);
                int stored = treasury != null ? ChestUtil.Put(treasury, "Coins", price, wait: false) : 0; // what really went in
                if (stored < price)
                    v.SendTradeIncome(price - stored); // no treasury chest, or it's full: the trader carries the rest as before
            }
            else if (VillagerConfig.TraderPaysOwner.Value && !v.IsMine(buyer) && !v.IsResident)
            {
                v.SendTradeIncome(price);
            }

            int daily = v.IsResident ? 0 : VillagerConfig.TraderDailyStock.Value; // a village's own list says it in the window
            if (line.From == Source.Stock && daily > 0)
            {
                int left = daily - TraderBook.Sold(v, line.Key);
                buyer?.Message(MessageHud.MessageType.TopLeft, left > 0 ? $"{left} left today" : "Sold out until tomorrow");
            }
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

    /// <summary>
    /// Which age each item belongs to (TraderItemAges), so a trader never sells something from an age you
    /// haven't reached, whatever its TraderStock line says. An item's age opens when its boss is beaten.
    /// </summary>
    internal static class ItemAge
    {
        /// <summary>Boss keys in the order the game's ages open up.</summary>
        public static readonly string[] Order = new[] { "" }.Concat(BiomeInfo.BossKeys).ToArray();

        /// <summary>The boss key an item's age opens with, or "" when it isn't listed (the ages list in villagers.traders.yaml).</summary>
        public static string KeyOf(string prefab)
        {
            Dictionary<string, string> ages = VillagerConfig.ParseAges();
            return prefab != null && ages.TryGetValue(prefab.ToLowerInvariant(), out string k) ? k : "";
        }

        /// <summary>The later of two boss keys. A key that isn't a boss key (a custom game key) wins, since it can't be placed.</summary>
        public static string Later(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            int ia = System.Array.IndexOf(Order, a), ib = System.Array.IndexOf(Order, b);
            if (ia < 0) return a;
            if (ib < 0) return b;
            return ia >= ib ? a : b;
        }

        /// <summary>True when both the line's own boss and the item's age boss are beaten.</summary>
        public static bool Reached(string prefab, string lineKey)
        {
            return Progression.Has(lineKey) && Progression.Has(KeyOf(prefab));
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
            var item = __args != null && __args.Length > 0 ? __args[0] as Trader.TradeItem : null;
            bool sold = item == null || TraderShop.Bought(v, __instance, item, buyer);
            if (sold && buyer != null) buyer.Message(MessageHud.MessageType.TopLeft, $"{v.VName}: Thank you!");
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
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"To sell, close this and use the item on {v.VName}, or turn TraderWindow on");
            return false;
        }
    }
}
