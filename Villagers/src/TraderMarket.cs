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

        /// <summary>Called from Villager.UseItem when the villager is a working trader.</summary>
        public static void UseItemOn(Villager v, Player p, ItemDrop.ItemData item)
        {
            string prefab = ItemUtil.PrefabName(item);
            VillagerConfig.StockLine? line = VillagerConfig.ParseBuys()
                .Where(l => l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase))
                .Select(l => (VillagerConfig.StockLine?)l).FirstOrDefault();
            string itemName = Localization.instance.Localize(item.m_shared.m_name);

            // Phase 5: anything with a value sells too, at the game's own value (gems, amber, necklaces...),
            // and trophies at TrophyPrice, with the default demand.
            if (line == null && VillagerConfig.TraderBuysValuables.Value)
            {
                int price = item.m_shared.m_value;
                if (price <= 0 && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy) price = VillagerConfig.TrophyPrice.Value;
                if (price > 0)
                    line = new VillagerConfig.StockLine { Prefab = prefab, Price = price, Stack = VillagerConfig.MarketDefaultDemand.Value, GlobalKey = "" };
            }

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
            int units = Quote(line.Value.Price, line.Value.Stack, used, carried, out int coins);

            if (coins <= 0)
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} has bought all the {itemName} they want for now");
                return;
            }

            // Second use of the same item on the same trader, soon after the offer: sell.
            int id = v.GetInstanceID();
            if (s_offer != null && s_offer.VillagerId == id && s_offer.Prefab == prefab && Time.time < s_offer.Until)
            {
                s_offer = null;
                inv.RemoveItem(item.m_shared.m_name, units);
                GiveCoins(p, coins);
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

        /// <summary>How many of 'count' units the trader takes, and what they pay in total.</summary>
        private static int Quote(int price, int demand, float used, int count, out int coins)
        {
            double total = 0;
            int units = 0;
            for (int i = 0; i < count; i++)
            {
                float value = 1f - (used + i) / demand;
                if (value <= 0f) break;
                total += price * value;
                units++;
            }
            coins = (int)System.Math.Floor(total);
            return units;
        }

        private static float UsedNow(Dictionary<string, Entry> market, string prefab, int demand)
        {
            if (!market.TryGetValue(prefab, out Entry e)) return 0f;
            double elapsed = System.Math.Max(0.0, Now - e.At);
            float recovered = (float)(demand * elapsed / RecoverySeconds);
            return Mathf.Max(0f, e.Used - recovered);
        }

        private static void GiveCoins(Player p, int coins)
        {
            GameObject prefab = ObjectDB.instance.GetItemPrefab("Coins");
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return;
            Inventory inv = p.GetInventory();
            while (coins > 0)
            {
                ItemDrop.ItemData data = drop.m_itemData.Clone();
                data.m_dropPrefab = prefab;
                data.m_stack = Mathf.Min(coins, data.m_shared.m_maxStackSize);
                coins -= data.m_stack;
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
            foreach (VillagerConfig.StockLine l in VillagerConfig.ParseBuys())
                if (l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase)) return l.Stack;
            return VillagerConfig.MarketDefaultDemand.Value;
        }
    }
}
