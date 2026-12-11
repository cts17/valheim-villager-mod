using System.Collections.Generic;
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

        public static void Open(Villager v, Player p)
        {
            if (StoreGui.instance == null) return;
            Trader trader = GetOrCreate(v);
            trader.m_name = v.VName;
            trader.m_items = BuildStock();
            if (trader.m_items.Count == 0)
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} has nothing to sell");
                return;
            }
            StoreGui.instance.Show(trader);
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

        private static List<Trader.TradeItem> BuildStock()
        {
            var items = new List<Trader.TradeItem>();
            foreach (VillagerConfig.StockLine line in VillagerConfig.ParseStock())
            {
                if (!Progression.Has(line.GlobalKey)) continue; // not unlocked yet
                GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(line.Prefab) : null;
                ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    Plugin.Log.LogWarning($"TraderStock: no item called {line.Prefab}");
                    continue;
                }
                items.Add(new Trader.TradeItem
                {
                    m_prefab = drop,
                    m_stack = line.Stack,
                    m_price = line.Price,
                    m_requiredGlobalKey = "" // already checked above, for world and per-player keys alike
                });
            }
            return items;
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
            if (item != null && VillagerConfig.TraderPaysOwner.Value && !v.IsMine(buyer))
                v.SendTradeIncome(item.m_price);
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
