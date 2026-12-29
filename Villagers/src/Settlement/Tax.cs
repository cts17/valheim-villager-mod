using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The spring tax (SpringTax, off by default; needs the Seasons mod). The bill comes on the first morning of spring, for each
    /// worker and each building sign, and there's all spring to pay it: from the settlement's chests, then your own coins. A
    /// Steward pays it on the last day if the chests have enough. The arithmetic is in TaxRules.
    ///
    /// Kept on the settlement stone (vlg_tax) and written only by the game that holds the stone. Coins from a player's pack go
    /// there with their message, and what wasn't owed any more comes back, as with wages.
    /// </summary>
    internal static class Tax
    {
        internal const string PayRpc = "VLG_TaxPay";
        private const string AnswerRpc = "VLG_TaxAnswer", Coins = "$item_coins";
        private static readonly int K_Book = "vlg_tax".GetStableHashCode();
        private const float DrawFor = 20f; // seconds to go on taking from the chests: one that changes hands takes a second

        private static float s_at;

        private class Seen { public string Text; public TaxRules.Book Book; public double LookAt = -1.0; public float NextAt, DrawUntil; public bool Steward; }
        private static readonly Dictionary<SettlementBanner, Seen> s_books = new Dictionary<SettlementBanner, Seen>();

        internal static void ResetWorld() { s_at = 0f; s_books.Clear(); }

        public static bool Wanted => VillagerConfig.SpringTax != null && VillagerConfig.SpringTax.Value;

        public static bool On(out YearRules.Now now)
        {
            now = default(YearRules.Now);
            return Wanted && Seasons.Year(out now, out _);
        }

        // ---------- the book ----------

        private static Seen SeenOf(SettlementBanner b)
        {
            if (!s_books.TryGetValue(b, out Seen k)) s_books[b] = k = new Seen();
            string text = b.NView != null && b.NView.IsValid() ? b.NView.GetZDO().GetString(K_Book, "") : "";
            if (k.Book == null || !string.Equals(k.Text, text, StringComparison.Ordinal)) { k.Text = text; k.Book = TaxRules.Book.Read(text); }
            return k;
        }

        /// <summary>As it stands on the stone. Read it, never change it.</summary>
        internal static TaxRules.Book BookOf(SettlementBanner b) => b != null ? SeenOf(b).Book : new TaxRules.Book();

        private static void Save(SettlementBanner b, Seen k)
        {
            string text = k.Book.Write();
            if (text == k.Text) return;
            k.Text = text;
            b.NView.GetZDO().Set(K_Book, text);
        }

        private static bool Mine(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner();

        // ---------- the amount ----------

        internal static int RateOf(SettlementBanner b) => TaxRules.Rates(VillagerConfig.TaxRates.Value)[Mathf.Clamp(Tiers.Of(b), 0, Tiers.Top)];
        internal static int WorkersOf(SettlementBanner b) => Tiers.Workers(b).Count(v => !v.IsChild && !v.IsResident);
        internal static int BuildingsOf(SettlementBanner b) => Settlement.For(b.transform.position, b.Range).Signs.Count(s => s);
        /// <summary>What a spring would ask for as the settlement is now, without what's owed from before.</summary>
        internal static int BillOf(SettlementBanner b) => TaxRules.Bill(WorkersOf(b), BuildingsOf(b), RateOf(b));

        /// <summary>For the season's length: both amounts are written for ten days.</summary>
        internal static int Reward(YearRules.Now now) => YearRules.Scaled(Mathf.Max(0, VillagerConfig.TaxPaid.Value), now.LengthOf(YearRules.Spring));
        internal static int Penalty(YearRules.Now now) => YearRules.Scaled(Mathf.Max(0, VillagerConfig.TaxUnpaid.Value), now.LengthOf(YearRules.Spring));

        // ---------- the chests ----------

        /// <summary>The Market's chests first, then the Storehouse's, then the others, as for wages. Not a villager's own.</summary>
        private static List<Container> Purses(Settlement s)
        {
            int Rank(Container c)
            {
                RoleSign b = s.BuildingOfChest(c);
                return b != null && b.CurrentRole == RoleSign.Role.Market ? 0 : b != null && b.CurrentRole == RoleSign.Role.Storehouse ? 1 : 2;
            }
            return s.Chests().Where(c => c && c.GetInventory() != null && c.GetInventory().CountItems(Coins) > 0).OrderBy(Rank).ToList();
        }

        /// <summary>The coins the tax may come from, over what the Stock tab keeps back.</summary>
        internal static int InChests(SettlementBanner b)
        {
            Settlement s = Settlement.For(b.transform.position, b.Range);
            return Mathf.Min(Purses(s).Sum(c => c.GetInventory().CountItems(Coins)), StockControl.SpareOf(s, "Coins"));
        }

        private static int Draw(SettlementBanner b, int want)
        {
            Settlement s = Settlement.For(b.transform.position, b.Range);
            want = Mathf.Min(want, InChests(b));
            int got = 0;
            foreach (Container c in Purses(s))
            {
                if (got >= want) break;
                if (!ChestUtil.Claim(c)) continue;
                int n = Mathf.Min(c.GetInventory().CountItems(Coins), want - got); // counted once it's ours
                if (n <= 0) continue;
                c.GetInventory().RemoveItem(Coins, n);
                got += n;
            }
            if (got > 0) s.StockChanged();
            return got;
        }

        // ---------- the stone's game ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 2f;
            if (!On(out YearRules.Now now) || ZNet.instance == null) return;
            foreach (SettlementBanner gone in s_books.Keys.Where(x => !x).ToList()) s_books.Remove(gone);
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (!Mine(b) || !Kept.Ready || !Net.AreaLoaded(b.transform.position, Mathf.Min(b.Range, 64f))) continue;
                try { Look(b, now); }
                catch (Exception e) { VLog.Once("tax", "Couldn't look after a settlement's tax: " + e.Message); }
            }
        }

        private static double Clock => ZNet.instance.GetTimeSeconds();

        private static void Look(SettlementBanner b, YearRules.Now now)
        {
            Seen seen = SeenOf(b);
            TaxRules.Book k = seen.Book;
            if (seen.DrawUntil > 0f && Time.time < seen.DrawUntil && k.Open && k.Left > 0)
            {
                Paid(b, seen, now, Draw(b, k.Left), seen.Steward ? "Your Steward" : "");
                Save(b, seen);
            }
            if (Time.time < seen.NextAt) return;
            seen.NextAt = Time.time + 10f;
            bool lived = Year.SomebodyIn(b);
            string place = b.NameOr("Settlement");

            int owed = k.Left;
            if (TaxRules.Close(k, now, Winter.Amounts.LeastLooks) == TaxRules.News.Overdue)
            {
                Reputation.Taxed(b, -Penalty(now));
                Saga.Note(b.transform.position, $"The spring tax went unpaid, {owed} coins of it");
                Year.Tell(b, $"{place}: the tax wasn't paid\n{owed} coins are added to next spring's", true);
            }
            if (lived && WorkersOf(b) > 0) // the bill waits for somebody to hear of it
                switch (TaxRules.Begin(k, now, BillOf(b)))
                {
                    case TaxRules.News.Billed:
                        k.Told = now.World;
                        Year.Tell(b, $"{place}: the spring tax is {k.Total} coins\nPay it before summer, on the Year page", true);
                        break;
                    case TaxRules.News.Free:
                        Year.Tell(b, $"{place}: no tax this first spring", false);
                        break;
                }

            if (Clock >= seen.LookAt + 60.0 || Clock < seen.LookAt) // one look a minute, as for winter
            {
                seen.LookAt = Clock;
                if (k.Open && lived) k.Lived++;
            }
            if (k.Open && k.Left > 0 && lived)
            {
                if (!k.Sent) k.Sent = Collector.Send(b);
                if (now.Left == 1 && Time.time >= seen.DrawUntil && VillagerConfig.TaxSteward.Value && StewardJob.Present(b.transform.position, b.Range) && InChests(b) >= k.Left)
                {
                    seen.DrawUntil = Time.time + DrawFor;
                    seen.Steward = true;
                }
                else if (k.Told != now.World && now.Left <= VillagerConfig.TaxWarnDays.Value && now.Left != now.Length)
                {
                    k.Told = now.World;
                    Year.Tell(b, $"{place}: {k.Left} coins of tax still to pay, {(now.Left == 1 ? "today is the last day" : $"{now.Left} days left")}", true);
                }
            }
            Save(b, seen);
        }

        private static void Paid(SettlementBanner b, Seen seen, YearRules.Now now, int coins, string by)
        {
            int took = TaxRules.Pay(seen.Book, coins, out bool done);
            if (took <= 0 || !done) return;
            seen.DrawUntil = 0f;
            Reputation.Taxed(b, Reward(now));
            Saga.Note(b.transform.position, $"The spring tax was paid, {seen.Book.Total} coins");
            Year.Tell(b, $"{b.NameOr("Settlement")}: {(by.Length > 0 ? by + " paid the tax" : "the tax is paid")}, {seen.Book.Total} coins", true);
        }

        // ---------- paying ----------

        /// <summary>Whoever may raise the settlement may pay for it.</summary>
        internal static bool MayPay(Player p, SettlementBanner b) => Tiers.CanRaise(p, b);

        /// <summary>From the Year page, on your game: the chests pay what they can, your own coins the rest, as far as they go.</summary>
        internal static void Pay(Player p, SettlementBanner b)
        {
            if (p == null || b == null || b.NView == null || !b.NView.IsValid() || !On(out YearRules.Now now)) return;
            TaxRules.Book k = BookOf(b);
            if (!k.Open || k.Left <= 0) { p.Message(MessageHud.MessageType.Center, "Nothing to pay"); return; }
            if (!MayPay(p, b)) { p.Message(MessageHud.MessageType.Center, "Builder or employers only"); return; }
            int chests = InChests(b), pack = p.GetInventory().CountItems(Coins), mine = TaxRules.FromPack(k.Left, chests, pack);
            if (chests + mine <= 0) { p.Message(MessageHud.MessageType.Center, $"No coins ({k.Left} to pay)"); return; }
            if (!b.NView.HasOwner()) b.NView.ClaimOwnership();
            if (mine > 0) p.GetInventory().RemoveItem(Coins, mine);
            b.NView.InvokeRPC(PayRpc, p.GetPlayerID(), mine);
        }

        /// <summary>On the stone's game: their coins first, since they're here already, then the chests for the rest.</summary>
        internal static void RPC_Pay(SettlementBanner b, long sender, long player, int coins)
        {
            if (b == null || b.NView == null || !b.NView.IsValid() || coins < 0) return;
            int took = 0;
            // a message that comes here after the stone has changed hands is answered all the same: the coins go back
            if (Mine(b) && On(out YearRules.Now now) && Net.SentBy(sender, player) && Year.PlayersOf(b).Contains(player))
            {
                Seen seen = SeenOf(b);
                int before = seen.Book.Paid;
                Paid(b, seen, now, coins, "");
                took = seen.Book.Paid - before;
                if (seen.Book.Open && seen.Book.Left > 0) { seen.DrawUntil = Time.time + DrawFor; seen.Steward = false; s_at = 0f; }
                Save(b, seen);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, AnswerRpc, coins - took);
        }

        internal static void Register() => ZRoutedRpc.instance.Register<int>(AnswerRpc, RPC_Answer);

        private static void RPC_Answer(long sender, int back)
        {
            Player p = Player.m_localPlayer;
            if (p == null || back <= 0) return;
            TraderMarket.Give(p, "Coins", back);
            p.Message(MessageHud.MessageType.Center, $"{back} coins back");
        }

        // ---------- vlg_year, for testing ----------

        internal static string Report(SettlementBanner b, YearRules.Now now)
        {
            TaxRules.Book k = BookOf(b);
            return $"Tax: {(k.Open ? $"this spring {k.Tax}, from before {k.Debt}, paid {k.Paid}" : k.Debt > 0 ? $"nothing now, {k.Debt} carried over" : "nothing now")}. "
                + $"A spring would ask {BillOf(b)}: {WorkersOf(b)} workers, {BuildingsOf(b)} buildings, {RateOf(b)} each.{(k.Met ? "" : " The first spring is free.")}";
        }

        /// <summary>On the stone's game, for an admin: a bill for this spring now.</summary>
        internal static void Test(SettlementBanner b, string what)
        {
            if (what != "tax" || !Mine(b) || !On(out YearRules.Now now) || now.Season != YearRules.Spring) return;
            Seen seen = SeenOf(b);
            TaxRules.Book k = seen.Book;
            k.Met = true;
            k.Open = false;
            k.Tax = k.Paid = 0;
            TaxRules.Begin(k, now, BillOf(b));
            Year.Tell(b, $"{b.NameOr("Settlement")}: the spring tax is {k.Total} coins", true);
            Save(b, seen);
        }
    }
}
