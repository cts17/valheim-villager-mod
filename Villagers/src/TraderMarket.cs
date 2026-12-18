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
    /// Prices fall as you sell. Each item has a base price and a demand (TraderBuys). Every unit you sell
    /// uses up one unit of demand, and the price of the next unit is base x (1 - used / demand), so after
    /// 'demand' units it's worth nothing. Used demand recovers in a straight line over MarketRecoveryDays.
    /// The record is kept per player and per world, in the character file.
    /// Phase 5: items not on TraderBuys sell at the game's own value, and trophies at TrophyPrice.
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
            public int Units;
            public int Coins;
            public float Until;
        }

        private static Offer s_offer;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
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
        /// Called from Villager.UseItem when the villager is a working trader. 0.14.0: opens the trade window with that
        /// item at the top of the Sell side; the old offer-then-use-again way is kept for when the window is off or fails.
        /// </summary>
        public static void UseItemOn(Villager v, Player p, ItemDrop.ItemData item)
        {
            if (!TraderShop.OpenNow(v, p)) return; // 0.124.4: only at the stall, during the day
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
            int carried = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == item.m_shared.m_name).Sum(it => it.m_stack);
            if (carried <= 0) return;

            Dictionary<string, Entry> market = Load(p);
            float used = UsedNow(market, prefab, line.Value.Stack);
            int units = QuoteLine(line.Value, used, carried, Change(p), out int coins, out float left);

            if (units <= 0)
            {
                p.Message(MessageHud.MessageType.Center, carried < Lot(line.Value)
                    ? $"{v.VName} buys {itemName} {Lot(line.Value)} at a time"
                    : $"{v.VName} has bought all the {itemName} they want for now");
                return;
            }

            // Second use of the same item on the same trader, soon after the offer: sell.
            int id = v.GetInstanceID();
            if (s_offer != null && s_offer.VillagerId == id && s_offer.Prefab == prefab && Time.time < s_offer.Until)
            {
                s_offer = null;
                inv.RemoveItem(item.m_shared.m_name, units);
                if (coins > 0) GiveCoins(p, coins);
                SetChange(p, left);
                market[prefab] = new Entry { Used = used + units, At = Now };
                Save(p, market);
                p.Message(MessageHud.MessageType.Center, $"Sold {units} {itemName} to {v.VName} for {coins} coins");
                return;
            }

            s_offer = new Offer { VillagerId = id, Prefab = prefab, Units = units, Coins = coins, Until = Time.time + 6f };
            string part = units < carried ? $" {units} of your" : "";
            p.Message(MessageHud.MessageType.Center,
                $"{v.VName} offers {coins} coins for{part} {units} {itemName}\nUse it on them again to sell");
        }

        /// <summary>
        /// What a trader pays for an item: its TraderBuys line, else (Phase 5) the game's own value for anything that has one
        /// (gems, amber, necklaces...) and TrophyPrice for trophies, with the default demand. Null when they don't buy it.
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
                // 0.126.0: buyShare of what it's worth (TraderValues), for what traders deal in; trophies by biome and
                // rarity; valuables (anything else with a value in the game) at that value.
                ItemDrop.ItemData.SharedData sh = item.m_shared;
                float each = 0f;
                if (sh.m_itemType == ItemDrop.ItemData.ItemType.Trophy)
                {
                    if (VillagerConfig.TraderBuysValuables.Value) each = TraderValues.TrophyPrice(prefab);
                }
                else
                {
                    if (TraderValues.Sellable(sh)) each = TraderValues.BuyEach(prefab);
                    if (VillagerConfig.TraderBuysValuables.Value && sh.m_value > each) each = sh.m_value;
                }
                if (each > 0f)
                    line = new VillagerConfig.StockLine { Prefab = prefab, Price = Mathf.Max(1, Mathf.CeilToInt(each)), Each = each, Stack = VillagerConfig.MarketDefaultDemand.Value, GlobalKey = "" };
            }
            if (line != null) { VillagerConfig.StockLine l = line.Value; l.Stack = Limit; line = l; } // 0.61.2: one limit for every item
            return line;
        }

        /// <summary>0.126.0: something worth less than a coin is bought ten at a time (at least ten, in tens).</summary>
        public const int SmallLot = 10;
        internal static int Lot(VillagerConfig.StockLine l) => Each(l) < 1f ? SmallLot : 1;

        /// <summary>0.126.0: what one is worth to the trader, a fraction of a coin included.</summary>
        private static float Each(VillagerConfig.StockLine l) => l.Each > 0f ? l.Each : l.Price;

        /// <summary>0.61.2: sales of one item (sellLimit, 500 since 0.126.0) that take its price to nothing; they recover steadily over sellLimitDays (10).</summary>
        private static int Limit => Mathf.Max(1, VillagerConfig.MarketSellLimit.Value);

        /// <summary>One thing you carry that the trader will buy, with what they'd pay right now.</summary>
        public class SellLine
        {
            public string Prefab;
            public string SharedName;   // the $item_ name, for counting and removing
            public string Name;         // as the game shows it
            public int Carried;         // how many you carry, not counting equipped items
            public int OneCoins;        // what the next one would fetch
            public int FiveUnits, FiveCoins; // 0.61.1: five of them (fewer if you carry fewer, or they want fewer)
            public int OneUnits;        // 0.61.1: 1, or 0 when they want no more
            public int AllUnits;        // how many of what you carry they'd take
            public int AllCoins;        // what those would fetch together
            public bool Dropped;        // 0.121.0: the price is down from earlier sales (it recovers over a few days)
            public int Lot = 1;         // 0.126.0: bought this many at a time (10 for what's worth less than a coin)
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
                int carried = inv.GetAllItems().Where(x => !x.m_equipped && x.m_shared.m_name == it.m_shared.m_name).Sum(x => x.m_stack);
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
                    OneUnits = oneUnits,
                    FiveUnits = fiveUnits,
                    FiveCoins = five,
                    AllUnits = units,
                    AllCoins = all,
                    Dropped = used > 0.01f,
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
            if (item == null) { message = "You don't have that any more"; return false; }
            string itemName = Localization.instance.Localize(item.m_shared.m_name);
            VillagerConfig.StockLine? line = BuyLine(item);
            if (line == null || !Progression.Has(line.Value.GlobalKey)) { message = $"{v.VName} doesn't buy {itemName}"; return false; }

            int carried = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == item.m_shared.m_name).Sum(it => it.m_stack);
            Dictionary<string, Entry> market = Load(p);
            float used = UsedNow(market, prefab, line.Value.Stack);
            float change = Change(p);
            int units = QuoteLine(line.Value, used, Mathf.Min(count, carried), change, out int coins, out float left);
            if (units <= 0)
            {
                message = Mathf.Min(count, carried) < Lot(line.Value) ? $"{v.VName} buys {itemName} {Lot(line.Value)} at a time"
                    : $"{v.VName} has bought all the {itemName} they want for now";
                return false;
            }

            inv.RemoveItem(item.m_shared.m_name, units);
            if (coins > 0) GiveCoins(p, coins);
            SetChange(p, left); // 0.61.1: part of a coin is kept for next time, so selling one at a time pays the same as all at once
            market[prefab] = new Entry { Used = used + units, At = Now };
            Save(p, market);
            message = coins > 0 ? $"Sold {units} {itemName} to {v.VName} for {coins} coin{(coins == 1 ? "" : "s")}"
                : $"Sold {units} {itemName} to {v.VName} (part of a coin; it adds up)";
            return true;
        }

        /// <summary>0.121.0: what selling 'count' of an item you carry would fetch now (whole coins, with your change),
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
            int carried = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == item.m_shared.m_name).Sum(it => it.m_stack);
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
            int units = 0, lotUnits = 0;
            lot = Mathf.Max(1, lot);
            for (int i = 0; i < count; i++)
            {
                float value = 1f - (used + i) / demand;
                if (value <= 0f) break;
                total += price * value;
                units++;
                if (units % lot == 0) { lotUnits = units; atLot = total; } // 0.126.0: whole lots only
            }
            units = lotUnits;
            total = atLot;
            total += change;
            coins = (int)System.Math.Floor(total);
            left = Mathf.Clamp((float)(total - coins), 0f, 0.999f);
            return units;
        }

        // 0.61.1: the part of a coin you're owed from earlier sales, kept on your character.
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

        private static void GiveCoins(Player p, int coins) => Give(p, "Coins", coins);

        /// <summary>Puts 'count' of an item into the player's inventory, in full stacks; what doesn't fit is dropped at their feet.</summary>
        public static void Give(Player p, string prefabName, int count)
        {
            GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return;
            Inventory inv = p.GetInventory();
            while (count > 0)
            {
                ItemDrop.ItemData data = drop.m_itemData.Clone();
                data.m_dropPrefab = prefab;
                data.m_stack = Mathf.Min(count, Mathf.Max(1, data.m_shared.m_maxStackSize));
                count -= data.m_stack;
                if (!inv.AddItem(data))
                    ItemDrop.DropItem(data, data.m_stack, p.transform.position + p.transform.forward + Vector3.up, Quaternion.identity);
            }
        }

        // ---------- saved record: "prefab=used@time" lines ----------

        private static Dictionary<string, Entry> Load(Player p)
        {
            var result = new Dictionary<string, Entry>();
            if (p == null || !p.m_customData.TryGetValue(DataKey, out string data) || string.IsNullOrEmpty(data)) return result;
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

        private static void Save(Player p, Dictionary<string, Entry> market)
        {
            // Drop entries that have fully recovered, so the record stays small.
            var rows = new List<string>();
            foreach (KeyValuePair<string, Entry> kv in market)
            {
                float used = Mathf.Max(0f, kv.Value.Used - (float)(MaxDemandOf(kv.Key) * System.Math.Max(0.0, Now - kv.Value.At) / RecoverySeconds));
                if (used <= 0f) continue;
                rows.Add(string.Format(CultureInfo.InvariantCulture, "{0}={1}@{2}", kv.Key, used, Now));
            }
            if (rows.Count == 0) p.m_customData.Remove(DataKey);
            else p.m_customData[DataKey] = string.Join("\n", rows);
        }

        private static int MaxDemandOf(string prefab)
        {
            return Limit; // 0.61.2
        }
    }
}
