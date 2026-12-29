using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Selling to a villager trader: use an item on a working trader to get an offer for all of that item you carry,
    /// and use it again within a few seconds to accept.
    ///
    /// Prices fall as you sell. Every unit you sell uses up one unit of demand. The first sellGrace (100) go at the full
    /// price; after that each fetches less, down to nothing at sellLimit (500; MarketRules). Used demand recovers in a
    /// straight line over MarketRecoveryDays.
    /// The record is kept per player and per world, in the character file.
    /// Items not on TraderBuys sell at the game's own value, and trophies by CreatureWorth.
    /// </summary>
    internal static class TraderMarket
    {
        private class Entry
        {
            public float Used;   // demand used up, as of At
            public double At;    // world time in seconds
        }

        private class Offer
        {
            public int VillagerId;
            public string Prefab;
            public int Coins;
            public float Until;
        }

        private static Offer s_offer;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_offer = null;
        }


        private static string DataKey => "Villagers.Market." + ZNet.instance.GetWorldUID();
        private static double Now => ZNet.instance.GetTimeSeconds();

        private static float RecoverySeconds
        {
            get
            {
                float day = EnvMan.instance ? (float)EnvMan.instance.m_dayLengthSec : 1800f;
                return Mathf.Max(60f, VillagerConfig.MarketRecoveryDays.Value * day);
            }
        }

        /// <summary>
        /// Called from Villager.UseItem when the villager is a working trader. Opens the trade window with that
        /// item at the top of the Sell side; the old offer-then-use-again way is kept for when the window is off or fails.
        /// </summary>
        public static void UseItemOn(Villager v, Player p, ItemDrop.ItemData item)
        {
            if (!TraderShop.OpenNow(v, p)) return; // only at the stall, during the day
            if (VillagerConfig.TraderWindow.Value && TradeWindow.Open(v, p, ItemUtil.PrefabName(item))) return;

            string prefab = ItemUtil.PrefabName(item);
            VillagerConfig.StockLine? line = BuyLine(item);
            string itemName = Localization.instance.Localize(item.m_shared.m_name);

            if (line == null || !Progression.Has(line.Value.GlobalKey))
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} doesn't buy {itemName}");
                return;
            }

            Inventory inv = p.GetInventory();
            // only loose ones of this very quality: those are counted, priced and taken (never worn or better ones)
            List<ItemDrop.ItemData> stacks = ItemUtil.SameLoose(inv, item);
            int carried = stacks.Sum(it => it.m_stack);
            if (carried <= 0) return;

            Dictionary<string, Entry> market = Load(p);
            float used = UsedNow(market, prefab, line.Value.Stack);
            int units = QuoteLine(line.Value, used, carried, Change(p), out int coins, out float left);

            if (units <= 0)
            {
                p.Message(MessageHud.MessageType.Center, carried < Lot(line.Value)
                    ? $"Sold by {Lot(line.Value)}"
                    : $"Full: no more {itemName}");
                return;
            }

            // Second use of the same item on the same trader, soon after the offer: sell.
            int id = v.GetInstanceID();
            if (s_offer != null && s_offer.VillagerId == id && s_offer.Prefab == prefab && Time.time < s_offer.Until)
            {
                s_offer = null;
                units = ItemUtil.RemoveFrom(inv, stacks, units);
                if (coins > 0) GiveCoins(p, coins);
                SetChange(p, left);
                market[prefab] = new Entry { Used = used + units, At = Now };
                Save(p, market);
                p.Message(MessageHud.MessageType.Center, $"Sold {units} {itemName} to {v.VName} for {coins} coins");
                return;
            }

            s_offer = new Offer { VillagerId = id, Prefab = prefab, Coins = coins, Until = Time.time + 6f };
            string part = units < carried ? $" {units} of your" : "";
            p.Message(MessageHud.MessageType.Center,
                $"{v.VName} offers {coins} coins for{part} {units} {itemName}\nUse it on them again to sell");
        }

        /// <summary>
        /// What a trader pays for an item: its TraderBuys line, else the game's own value for anything that has one
        /// (gems, amber, necklaces...) and CreatureWorth's price for trophies, with the default demand. Null when they don't buy it.
        /// </summary>
        private static VillagerConfig.StockLine? BuyLine(ItemDrop.ItemData item)
        {
            string prefab = ItemUtil.PrefabName(item);
            if (prefab == "Coins") return null;
            // a buys: line in the trader file says it outright
            VillagerConfig.StockLine? line = VillagerConfig.ParseBuys()
                .Where(l => l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase))
                .Select(l => (VillagerConfig.StockLine?)l).FirstOrDefault();
            if (line != null) { VillagerConfig.StockLine l0 = line.Value; l0.Each = l0.Price; line = l0; }
            else
            {
                // buyShare of what it's worth (TraderValues), for what traders deal in; trophies by the
                // creature that drops them (CreatureWorth); valuables (anything else with a value in the game) at that value.
                ItemDrop.ItemData.SharedData sh = item.m_shared;
                float each = 0f;
                if (sh.m_itemType == ItemDrop.ItemData.ItemType.Trophy)
                {
                    if (VillagerConfig.TraderBuysValuables.Value) each = CreatureWorth.Trophy(prefab);
                }
                else
                {
                    if (TraderValues.Sellable(sh)) each = TraderValues.BuyEach(prefab);
                    if (VillagerConfig.TraderBuysValuables.Value && sh.m_value > each) each = sh.m_value;
                }
                if (each > 0f)
                    line = new VillagerConfig.StockLine { Prefab = prefab, Price = Mathf.Max(1, Mathf.CeilToInt(each)), Each = each, Stack = VillagerConfig.MarketDefaultDemand.Value, GlobalKey = "" };
            }
            if (line != null) { VillagerConfig.StockLine l = line.Value; l.Stack = Limit; line = l; } // one limit for every item
            return line;
        }

        /// <summary>Something worth less than a coin is bought ten at a time (at least ten, in tens).</summary>
        public const int SmallLot = 10;
        internal static int Lot(VillagerConfig.StockLine l) => Each(l) < 1f ? SmallLot : 1;

        /// <summary>What one is worth to the trader, a fraction of a coin included.</summary>
        private static float Each(VillagerConfig.StockLine l) => l.Each > 0f ? l.Each : l.Price;

        /// <summary>Sales of one item that don't lower its price yet (sellGrace, 100).</summary>
        private static int Grace => Mathf.Max(0, VillagerConfig.MarketSellGrace.Value);

        /// <summary>Sales of one item (sellLimit, 500) that take its price to nothing; they recover steadily over sellLimitDays (10).</summary>
        private static int Limit => Mathf.Max(1, VillagerConfig.MarketSellLimit.Value);

        /// <summary>How many more of an item the trader takes with each day that passes (50).</summary>
        internal static int RoomPerDay => Mathf.Max(1, Mathf.RoundToInt(Limit / Mathf.Max(0.1f, VillagerConfig.MarketRecoveryDays.Value)));

        /// <summary>One thing you carry that the trader will buy, with what they'd pay right now.</summary>
        public class SellLine
        {
            public string Prefab;
            public string SharedName;   // the $item_ name, for counting and removing
            public string Name;         // as the game shows it
            public int Carried;         // how many you carry, not counting equipped items
            public int OneCoins;        // what the next one would fetch
            public int FiveCoins; // five of them (fewer if you carry fewer, or they want fewer)
            public int AllUnits;        // how many of what you carry they'd take
            public int Room;            // how many more of it they'd take now, whatever you carry
            public int Limit;           // ...of this many when you've sold none lately
            public bool Dropped;        // the price is down from earlier sales (it recovers over a few days)
            public int Lot = 1;         // bought this many at a time (10 for what's worth less than a coin)
        }

        /// <summary>What you carry that the trader buys, for the trade window's Sell side, in inventory order.</summary>
        public static List<SellLine> SellLines(Player p)
        {
            var result = new List<SellLine>();
            if (p == null) return result;
            Dictionary<string, Entry> market = Load(p);
            var seen = new HashSet<string>();
            Inventory inv = p.GetInventory();
            foreach (ItemDrop.ItemData it in inv.GetAllItems().OrderBy(i => i.m_gridPos.y).ThenBy(i => i.m_gridPos.x))
            {
                if (it.m_equipped) continue;
                string prefab = ItemUtil.PrefabName(it);
                if (!seen.Add(prefab)) continue;
                VillagerConfig.StockLine? line = BuyLine(it);
                if (line == null || !Progression.Has(line.Value.GlobalKey)) continue;
                int carried = ItemUtil.SameLoose(inv, it).Sum(x => x.m_stack); // what Sell would take
                if (carried <= 0) continue;
                float used = UsedNow(market, prefab, line.Value.Stack);
                float change = Change(p);
                int lot = Lot(line.Value);
                int oneUnits = QuoteLine(line.Value, used, lot, change, out int one);
                int fiveUnits = QuoteLine(line.Value, used, Mathf.Min(5 * lot, carried), change, out int five);
                int units = QuoteLine(line.Value, used, carried, change, out int all);
                result.Add(new SellLine
                {
                    Prefab = prefab,
                    SharedName = it.m_shared.m_name,
                    Name = Localization.instance.Localize(it.m_shared.m_name),
                    Carried = carried,
                    OneCoins = one,
                    FiveCoins = five,
                    AllUnits = units,
                    Room = MarketRules.Room(used, line.Value.Stack, lot),
                    Limit = line.Value.Stack,
                    Dropped = MarketRules.Share(used, Grace, line.Value.Stack) < 1f,
                    Lot = lot
                });
            }
            return result;
        }

        /// <summary>Sells up to 'count' of an item you carry to a trader, at the falling price. Returns what to tell the seller.</summary>
        public static bool Sell(Villager v, Player p, string prefab, int count, out string message)
        {
            message = "";
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData item = inv.GetAllItems().FirstOrDefault(it => !it.m_equipped && ItemUtil.PrefabName(it) == prefab);
            if (item == null) { message = "None left"; return false; }
            string itemName = Localization.instance.Localize(item.m_shared.m_name);
            VillagerConfig.StockLine? line = BuyLine(item);
            if (line == null || !Progression.Has(line.Value.GlobalKey)) { message = $"{v.VName} doesn't buy {itemName}"; return false; }

            List<ItemDrop.ItemData> stacks = ItemUtil.SameLoose(inv, item); // loose ones of this quality only
            int carried = stacks.Sum(it => it.m_stack);
            Dictionary<string, Entry> market = Load(p);
            float used = UsedNow(market, prefab, line.Value.Stack);
            float change = Change(p);
            int units = QuoteLine(line.Value, used, Mathf.Min(count, carried), change, out int coins, out float left);
            if (units <= 0)
            {
                message = Mathf.Min(count, carried) < Lot(line.Value) ? $"Sold by {Lot(line.Value)}"
                    : $"Full: no more {itemName}";
                return false;
            }

            ItemUtil.RemoveFrom(inv, stacks, units);
            if (coins > 0) GiveCoins(p, coins);
            SetChange(p, left); // part of a coin is kept for next time, so selling one at a time pays the same as all at once
            market[prefab] = new Entry { Used = used + units, At = Now };
            Save(p, market);
            message = coins > 0 ? $"Sold {units} {itemName}, {coins} coin{(coins == 1 ? "" : "s")}"
                : $"Sold {units} {itemName}, part of a coin";
            return true;
        }

        /// <summary>What selling 'count' of an item you carry would fetch now (whole coins, with your change),
        /// and how many of them the trader would take. 0 units when they take none.</summary>
        public static int QuoteFor(Player p, string prefab, int count, out int coins)
        {
            coins = 0;
            if (p == null || count <= 0) return 0;
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData item = inv.GetAllItems().FirstOrDefault(it => !it.m_equipped && ItemUtil.PrefabName(it) == prefab);
            if (item == null) return 0;
            VillagerConfig.StockLine? line = BuyLine(item);
            if (line == null || !Progression.Has(line.Value.GlobalKey)) return 0;
            int carried = ItemUtil.SameLoose(inv, item).Sum(it => it.m_stack); // what Sell would take
            float used = UsedNow(Load(p), prefab, line.Value.Stack);
            return QuoteLine(line.Value, used, Mathf.Min(count, carried), Change(p), out coins);
        }

        private static int QuoteLine(VillagerConfig.StockLine l, float used, int count, float change, out int coins) =>
            Quote(Each(l), l.Stack, used, count, change, Lot(l), out coins, out _);

        private static int QuoteLine(VillagerConfig.StockLine l, float used, int count, float change, out int coins, out float left) =>
            Quote(Each(l), l.Stack, used, count, change, Lot(l), out coins, out left);

        /// <summary>How many of 'count' units the trader takes, and what they pay in whole coins (with the change carried
        /// from earlier sales); left is the part of a coin carried on.</summary>
        private static int Quote(float price, int demand, float used, int count, float change, int lot, out int coins, out float left)
        {
            double total = 0, atLot = 0;
            int units = 0, lotUnits = 0, grace = Grace;
            lot = Mathf.Max(1, lot);
            for (int i = 0; i < count; i++)
            {
                float value = MarketRules.Share(used + i, grace, demand);
                if (value <= 0f) break;
                total += price * value;
                units++;
                if (units % lot == 0) { lotUnits = units; atLot = total; } // whole lots only
            }
            units = lotUnits;
            total = atLot;
            total += change;
            coins = (int)System.Math.Floor(total);
            left = Mathf.Clamp((float)(total - coins), 0f, 0.999f);
            return units;
        }

        // the part of a coin you're owed from earlier sales, kept on your character.
        private static string ChangeKey => DataKey + ".change";

        private static float Change(Player p) =>
            p != null && p.m_customData.TryGetValue(ChangeKey, out string s)
            && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? Mathf.Clamp(f, 0f, 0.999f) : 0f;

        private static void SetChange(Player p, float f)
        {
            if (f <= 0.0001f) p.m_customData.Remove(ChangeKey);
            else p.m_customData[ChangeKey] = f.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static float UsedNow(Dictionary<string, Entry> market, string prefab, int demand)
        {
            if (!market.TryGetValue(prefab, out Entry e)) return 0f;
            double elapsed = System.Math.Max(0.0, Now - e.At);
            float recovered = (float)(demand * elapsed / RecoverySeconds);
            return Mathf.Max(0f, e.Used - recovered);
        }

        // ---------- traders out in the world, by ship (trade voyages) ----------

        // each of them has a demand of their own, apart from your villagers' at home: the same prices, falling the same way
        private static string Far(string trader) => ".far." + trader;

        /// <summary>Something a far trader buys. Room: how many they'd take now. One: what the next one (or ten) fetches.</summary>
        public class FarLine { public string Prefab = ""; public int Room, Lot = 1; public float One; }

        /// <summary>Which of these a far trader buys now. Goods that stack only: nobody ships gear by the piece.</summary>
        public static List<FarLine> FarLines(Player p, string trader, IEnumerable<string> goods)
        {
            var l = new List<FarLine>();
            if (p == null) return l;
            Dictionary<string, Entry> market = Load(p, Far(trader));
            foreach (string prefab in goods)
            {
                if (!FarBuy(prefab, out VillagerConfig.StockLine line)) continue;
                float used = UsedNow(market, prefab, line.Stack);
                int lot = Lot(line);
                Quote(Each(line), line.Stack, used, lot, 0f, lot, out int one, out float left);
                l.Add(new FarLine { Prefab = prefab, Room = MarketRules.Room(used, line.Stack, lot), Lot = lot, One = one + left });
            }
            return l;
        }

        private static bool FarBuy(string prefab, out VillagerConfig.StockLine line)
        {
            ItemDrop.ItemData it = UiKit.ItemData(prefab);
            VillagerConfig.StockLine? l = it != null && it.m_shared.m_maxStackSize > 1 ? BuyLine(it) : null;
            line = l ?? default(VillagerConfig.StockLine);
            return l != null && Progression.Has(line.GlobalKey);
        }

        /// <summary>What a far trader gives for this load now.</summary>
        public static List<DealLine> FarDeal(Player p, string trader, Dictionary<string, int> load)
        {
            var deal = new List<DealLine>();
            Dictionary<string, Entry> market = Load(p, Far(trader));
            foreach (KeyValuePair<string, int> kv in load)
            {
                if (!FarBuy(kv.Key, out VillagerConfig.StockLine line)) continue;
                int n = Quote(Each(line), line.Stack, UsedNow(market, kv.Key, line.Stack), kv.Value, 0f, Lot(line), out int coins, out float left);
                if (n > 0) deal.Add(new DealLine { Item = kv.Key, Units = n, Coins = coins + left });
            }
            return deal;
        }

        /// <summary>The ship has left with these: they count as sold.</summary>
        internal static void SoldFar(Player p, string trader, List<DealLine> deal)
        {
            if (p == null || deal.Count == 0) return;
            Dictionary<string, Entry> market = Load(p, Far(trader));
            foreach (DealLine d in deal) market[d.Item] = new Entry { Used = UsedNow(market, d.Item, Limit) + d.Units, At = Now };
            Save(p, market, Far(trader));
        }

        private static void GiveCoins(Player p, int coins) => Give(p, "Coins", coins);

        /// <summary>Puts 'count' of an item into the player's inventory, in full stacks; what doesn't fit is dropped at their feet.</summary>
        public static void Give(Player p, string prefabName, int count)
        {
            if (p == null || count <= 0) return;
            // counted in and out (AddOrDrop): the game's AddItem can take part of a stack and still say no, and
            // dropping the whole stack then made copies
            ItemUtil.AddOrDrop(p.GetInventory(), prefabName, count, p.transform.position + p.transform.forward);
        }

        // ---------- saved record: "prefab=used@time" lines ----------

        private static Dictionary<string, Entry> Load(Player p, string far = "")
        {
            var result = new Dictionary<string, Entry>();
            if (p == null || !p.m_customData.TryGetValue(DataKey + far, out string data) || string.IsNullOrEmpty(data)) return result;
            foreach (string row in data.Split('\n'))
            {
                int eq = row.IndexOf('='), at = row.IndexOf('@');
                if (eq <= 0 || at <= eq) continue;
                if (float.TryParse(row.Substring(eq + 1, at - eq - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float used)
                    && double.TryParse(row.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double time))
                    result[row.Substring(0, eq)] = new Entry { Used = used, At = time };
            }
            return result;
        }

        private static void Save(Player p, Dictionary<string, Entry> market, string far = "")
        {
            // Drop entries that have fully recovered, so the record stays small.
            var rows = new List<string>();
            foreach (KeyValuePair<string, Entry> kv in market)
            {
                float used = Mathf.Max(0f, kv.Value.Used - (float)(MaxDemand() * System.Math.Max(0.0, Now - kv.Value.At) / RecoverySeconds));
                if (used <= 0f) continue;
                rows.Add(string.Format(CultureInfo.InvariantCulture, "{0}={1}@{2}", kv.Key, used, Now));
            }
            if (rows.Count == 0) p.m_customData.Remove(DataKey + far);
            else p.m_customData[DataKey + far] = string.Join("\n", rows);
        }

        private static int MaxDemand()
        {
            return Limit;
        }
    }
}
