using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.33.0: what a villager was paid to join, and (optional) a daily wage.
    ///
    /// The hire price and day are noted when you hire them. With DailyWage above 0, each new game day a worker at a
    /// settlement is owed that many coins and takes them from the settlement's chests (a Market chest first). The coins
    /// are theirs: they leave the chests and aren't put back. What they can't find stays owed; once they're owed
    /// WageStrikeDays days of wages they stop working until they're paid. Followers and waiting villagers earn nothing.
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

        /// <summary>0.60.4: this villager's daily wage (thrifty and greedy).</summary>
        public static int WageOf(Villager v) => Wage <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(Wage * Traits.WageFactor(v)));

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

        /// <summary>0.58.0: the steward pays a worker in person; runs on the worker's owner.</summary>
        internal const string PaidRpc = "VLG_Paid";

        internal static void RPC_Paid(Villager v, int coins)
        {
            if (!v.IsRunHere || coins <= 0) return;
            ZDO z = v.Zdo;
            int owed = z.GetInt(K_Owed, 0);
            z.Set(K_Owed, Mathf.Max(0, owed - coins));
            z.Set(K_Paid, z.GetInt(K_Paid, 0) + coins);
            if (VLog.On) VLog.Job(v, "wage", $"the steward paid {coins} coins, {Mathf.Max(0, owed - coins)} still owed");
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
            int wage = WageOf(v); // 0.60.4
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
            if (v.Job != Villager.JobType.Steward && StewardJob.Present(v.Center, v.Radius)) return; // 0.58.0: the steward pays
            int got = TakeCoins(v, owed);
            if (got <= 0) return;
            z.Set(K_Owed, owed - got);
            z.Set(K_Paid, z.GetInt(K_Paid, 0) + got);
            if (VLog.On) VLog.Job(v, "wage", $"took {got} coins of wages from the chests, {owed - got} still owed");
        }

        private static int TakeCoins(Villager v, int want)
        {
            Settlement s = Settlement.For(v.Center, v.Radius);
            List<Container> chests = s.Chests();
            int Rank(Container c)
            {
                if (!s.HasSigns) return 1;
                RoleSign b = s.BuildingAt(c.transform.position);
                return b != null && b.CurrentRole == RoleSign.Role.Market ? 0 : b != null && b.CurrentRole == RoleSign.Role.Storehouse ? 1 : 2;
            }
            int got = 0;
            foreach (Container c in chests.OrderBy(Rank))
            {
                if (got >= want) break;
                Inventory inv = c.GetInventory();
                int have = inv.CountItems("$item_coins");
                if (have <= 0 || !ChestUtil.Claim(c)) continue;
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
            if (price < 0) return "Hired before 0.33.0 (price not known)";
            string what = z.GetString(K_HireWhat, "coins");
            string paid = what == "coins" ? $"{price} coins" : $"{price} {UiKit.ItemName(what)}";
            int day = z.GetInt(K_HireDay, 0);
            return $"Hired for {paid} on day {day + 1}";
        }
    }
}
