using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a villager was paid to join, and (optional) a daily wage.
    ///
    /// The hire price and day are noted when you hire them. With DailyWage above 0, each new game day a worker at a
    /// settlement is owed that many coins and takes them from the settlement's chests (a Market chest first). The coins
    /// are theirs: they leave the chests and aren't put back. What they can't find stays owed; once they're owed
    /// WageStrikeDays days of wages they stop working until they're paid (a Steward who hasn't got to them by then isn't
    /// waited for: they take it themselves). Followers and waiting villagers earn nothing.
    /// You can also pay what's owed from your own coins, with the button in the villager panel.
    /// </summary>
    internal static class Wages
    {
        internal const string K_HirePrice = "vlg_hireprice"; // coins, or food count with K_HireWhat
        internal const string K_HireWhat = "vlg_hirewhat";   // "coins", or the food's prefab
        internal const string K_HireDay = "vlg_hireday";
        internal const string K_Paid = "vlg_paid";           // wages paid so far, in coins
        internal const string K_Owed = "vlg_owed";
        internal const string K_PayDay = "vlg_payday";       // last game day wages were counted

        internal const string HiredRpc = "VLG_Hired";

        public static int Today
        {
            get
            {
                if (ZNet.instance == null) return 0;
                // A game day is EnvMan's day length in seconds (1800 by default).
                float len = EnvMan.instance != null ? Mathf.Max(60f, (float)EnvMan.instance.m_dayLengthSec) : 1800f;
                return (int)(ZNet.instance.GetTimeSeconds() / len);
            }
        }

        public static int Wage => Mathf.Max(0, VillagerConfig.DailyWage.Value);

        /// <summary>This villager's daily wage (thrifty and greedy). An evening job is half a day more, unless the evening is their trade (a Bard).</summary>
        public static int WageOf(Villager v) => Wage <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(Wage * Traits.WageFactor(v) * (Late(v) ? 1.5f : 1f)));

        private static bool Late(Villager v) => v.Shifts.Evening >= 0 && !v.EveningsOff && !v.EveningIsTheirTrade;

        /// <summary>On the PC that runs the villager, from the hire RPC.</summary>
        public static void Hired(ZDO z, int price, string what)
        {
            z.Set(K_HirePrice, price);
            z.Set(K_HireWhat, what ?? "coins");
            z.Set(K_HireDay, Today);
            z.Set(K_PayDay, Today);
        }

        public static int Owed(Villager v) => v.IsValid ? v.Zdo.GetInt(K_Owed, 0) : 0;
        public static int Paid(Villager v) => v.IsValid ? v.Zdo.GetInt(K_Paid, 0) : 0;

        /// <summary>The steward pays a worker in person; runs on the worker's owner.</summary>
        internal const string PaidRpc = "VLG_Paid";

        internal static void RPC_Paid(Villager v, int coins)
        {
            if (!v.IsRunHere || coins <= 0) return;
            ZDO z = v.Zdo;
            int owed = z.GetInt(K_Owed, 0);
            z.Set(K_Owed, Mathf.Max(0, owed - coins));
            z.Set(K_Paid, z.GetInt(K_Paid, 0) + coins);
        }

        // ---------- paid by you, from the villager panel ----------

        internal const string PayRpc = "VLG_PayWages";
        internal const string PayAnswerRpc = "VLG_PayWagesAnswer";

        /// <summary>Your game: pays your villager what they're owed from your own coins, or as much of it as you carry.
        /// The game that runs them answers with what they took; coins they weren't owed any more come back to you.</summary>
        public static void PayFromPack(Player p, Villager v)
        {
            if (p == null || v == null || !v.IsMine(p)) return;
            int owed = Owed(v);
            if (owed <= 0) { p.Message(MessageHud.MessageType.Center, $"{v.VName} isn't owed any wages"); return; }
            if (!v.m_nview.HasOwner()) return; // no game runs them just now, so nobody could take the coins
            Inventory inv = p.GetInventory();
            int pay = Mathf.Min(owed, inv.CountItems("$item_coins"));
            if (pay <= 0) { p.Message(MessageHud.MessageType.Center, $"You have no coins on you. {v.VName} is owed {owed}"); return; }
            inv.RemoveItem("$item_coins", pay);
            v.m_nview.InvokeRPC(PayRpc, pay);
        }

        /// <summary>On the game that runs the villager. The chests or the steward may have paid them in the meantime, so
        /// they take only what's still owed.</summary>
        internal static void RPC_Pay(Villager v, long sender, int coins)
        {
            if (coins <= 0 || !v.IsValid) return;
            int took = v.IsRunHere && Net.SentBy(sender, v.OwnerId) ? Mathf.Min(coins, Owed(v)) : 0;
            if (took > 0) RPC_Paid(v, took);
            v.m_nview.InvokeRPC(sender, PayAnswerRpc, took, coins - took);
        }

        /// <summary>Back on your game.</summary>
        internal static void RPC_PayAnswer(Villager v, int took, int back)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (back > 0) TraderMarket.Give(p, "Coins", back);
            p.Message(MessageHud.MessageType.Center, took > 0
                ? $"You paid {v.VName} {took} coins" + (back > 0 ? $". They weren't owed the other {back}, so you have those back" : "")
                : $"{v.VName} took no wages. Your {back} coins are back");
        }

        public static bool OnStrike(Villager v)
        {
            int wage = WageOf(v);
            int days = Traits.StrikeDays(v, VillagerConfig.WageStrikeDays.Value);
            return wage > 0 && days > 0 && Owed(v) >= wage * days;
        }

        /// <summary>Every 10 s on the PC that runs a working villager.</summary>
        public static void Tick(Villager v)
        {
            if (!v.IsRunHere || v.CurrentMode != Villager.Mode.Work || !v.HasHome) return;
            ZDO z = v.Zdo;
            int wage = WageOf(v);
            int today = Today;
            int last = z.GetInt(K_PayDay, -1);
            if (last < 0 || last > today) { z.Set(K_PayDay, today); return; }
            if (wage <= 0) { if (last != today) z.Set(K_PayDay, today); return; }
            if (today > last)
            {
                int days = Mathf.Min(today - last, 5); // a long absence doesn't pile up more than 5 days
                z.Set(K_Owed, z.GetInt(K_Owed, 0) + days * wage);
                z.Set(K_PayDay, today);
            }
            int owed = z.GetInt(K_Owed, 0);
            if (owed <= 0) return;
            if (!PayRules.TakesOwn(v.Holds(Villager.JobType.Steward), StewardJob.Present(v.Center, v.Radius), OnStrike(v))) return; // the steward pays
            int got = TakeCoins(v, owed);
            if (got <= 0) return;
            z.Set(K_Owed, owed - got);
            z.Set(K_Paid, z.GetInt(K_Paid, 0) + got);
        }

        private static int TakeCoins(Villager v, int want)
        {
            Settlement s = Settlement.For(v.Center, v.Radius);
            List<Container> chests = s.Chests();
            IEnumerable<Container> others = s.OtherPayChests(); // the last resort
            int Rank(Container c)
            {
                if (!s.HasSigns) return 1;
                RoleSign b = s.BuildingOfChest(c);
                return b != null && b.CurrentRole == RoleSign.Role.Market ? 0 : b != null && b.CurrentRole == RoleSign.Role.Storehouse ? 1 : 2;
            }
            int got = 0;
            foreach (Container c in chests.OrderBy(Rank).Concat(others).ToList())
            {
                if (got >= want) break;
                Inventory inv = c.GetInventory();
                if (inv.CountItems("$item_coins") <= 0 || !ChestUtil.Claim(c)) continue;
                int have = inv.CountItems("$item_coins"); // counted once it's ours: another game may just have taken some
                int take = Mathf.Min(have, want - got);
                inv.RemoveItem("$item_coins", take);
                got += take;
            }
            return got;
        }

        public static string HireText(Villager v)
        {
            ZDO z = v.Zdo;
            int price = z.GetInt(K_HirePrice, -1);
            if (price < 0) return "Price not known";
            string what = z.GetString(K_HireWhat, "coins");
            string paid = what == "coins" ? $"{price} coins" : $"{price} {UiKit.ItemName(what)}";
            int day = z.GetInt(K_HireDay, 0);
            return $"Hired for {paid} on day {day + 1}";
        }
    }
}
