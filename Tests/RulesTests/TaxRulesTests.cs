using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The spring tax: the bill, paying it in parts, what's carried over, and springs nobody saw.</summary>
    internal static class TaxRulesTests
    {
        private const int Least = 10;

        /// <summary>A world day, in a year that starts with spring on day 1 and has seasons of this length.</summary>
        private static YearRules.Now On(int world, int len = 10) => new YearRules.Now
            { World = world, Season = (world - 1) / len % 4, Day = (world - 1) % len + 1, Lengths = new[] { len, len, len, len } };

        private static TaxRules.News Look(TaxRules.Book k, YearRules.Now n, int bill)
        {
            TaxRules.News a = TaxRules.Close(k, n, Least), b = TaxRules.Begin(k, n, bill);
            return a != TaxRules.News.None ? a : b;
        }

        /// <summary>A settlement that has had its free spring, on the first day of the next.</summary>
        private static TaxRules.Book Second()
        {
            var k = new TaxRules.Book();
            Look(k, On(1), 100);
            Look(k, On(11), 100);
            Look(k, On(41), 100);
            return k;
        }

        private static void Amount()
        {
            T.Eq("10,15,20,25,30,35,40", string.Join(",", TaxRules.Rates("")), "the default");
            T.Eq("10,15,20,25,30,35,40", string.Join(",", TaxRules.Rates(null)), "null");
            T.Eq("0,15,7,25,30,35,40", string.Join(",", TaxRules.Rates("-4, x ,7")), "read as far as it goes");
            T.Eq(1400, TaxRules.Bill(21, 14, 40), "a full Town");
            T.Eq(50, TaxRules.Bill(3, 2, 10), "a Camp");
        }

        private static void FirstIsFree()
        {
            var k = new TaxRules.Book();
            T.Eq(TaxRules.News.None, Look(k, On(35), 100), "turned on in winter");
            T.Eq(TaxRules.News.Free, Look(k, On(41), 100), "its first spring");
            T.Eq(0, k.Total, "nothing to pay");
            T.False(k.Settled, "nor anything to be thanked for");
            k.Lived = 99;
            T.Eq(TaxRules.News.None, Look(k, On(42), 100), "nor the day after");
            T.Eq(0, k.Total, "still nothing");
            T.Eq(TaxRules.News.None, Look(k, On(51), 100), "summer: nothing was owed");
            T.Eq(TaxRules.News.Billed, Look(k, On(81), 100), "the second");
            T.Eq(100, k.Left, "in full");
        }

        private static void PaidInParts()
        {
            TaxRules.Book k = Second();
            T.Eq(100, k.Left, "billed");
            T.Eq(30, TaxRules.Pay(k, 30, out bool done), "some");
            T.False(done, "not all of it");
            T.Eq(70, TaxRules.Pay(k, 500, out done), "no more than what's left");
            T.True(done, "now it is");
            T.Eq(0, TaxRules.Pay(k, 10, out done), "nothing more to take");
            T.False(done, "and it's settled once");
            k.Lived = 99;
            T.Eq(TaxRules.News.None, Look(k, On(51), 100), "summer");
            T.Eq(0, k.Debt, "nothing carried over");
            T.Eq(0, TaxRules.Pay(k, 10, out _), "no tax in summer");
        }

        private static void CarriedOver()
        {
            TaxRules.Book k = Second();
            TaxRules.Pay(k, 40, out _);
            k.Lived = Least;
            T.Eq(TaxRules.News.Overdue, Look(k, On(51), 100), "summer");
            T.Eq(TaxRules.News.None, Look(k, On(52), 100), "told once");
            T.Eq(60, k.Debt, "what was left");
            T.Eq(TaxRules.News.Billed, Look(k, On(81), 120), "next spring");
            T.Eq(180, k.Left, "both, no interest");
        }

        private static void NobodyThere()
        {
            // on the first morning somebody looked in for a minute, then nobody came until fall
            TaxRules.Book k = Second();
            k.Lived = Least - 1;
            T.Eq(TaxRules.News.None, Look(k, On(75), 100), "no blame");
            T.Eq(0, k.Debt, "and no debt");
            // away for two whole years: one tax
            k = Second();
            T.Eq(TaxRules.News.Billed, Look(k, On(121), 100), "home in a later spring");
            T.Eq(100, k.Left, "one tax, not three");
            // the same after a spring that was lived in: that one is owed, the ones nobody saw aren't
            k = Second();
            k.Lived = Least;
            T.Eq(TaxRules.News.Overdue, Look(k, On(161), 100), "two years on");
            T.Eq(200, k.Left, "that spring's, and this one's");
            // what was owed from before stays owed over a spring nobody saw, less what was paid of it
            k = Second();
            k.Debt = 50;
            TaxRules.Pay(k, 20, out _);
            Look(k, On(60), 100);
            T.Eq(30, k.Debt, "the old debt");
        }

        private static void RisesTheFirstDay()
        {
            TaxRules.Book k = Second();
            Look(k, On(41), 140);
            T.Eq(140, k.Left, "more people loaded in");
            Look(k, On(41), 90);
            T.Eq(140, k.Left, "sending them off doesn't help");
            TaxRules.Pay(k, 1, out _);
            Look(k, On(41), 200);
            T.Eq(139, k.Left, "fixed once a coin is paid");
            k = Second();
            Look(k, On(42), 200);
            T.Eq(100, k.Left, "and the day after");
        }

        private static void SeasonsThatShift()
        {
            // the last day of winter waited for you to sleep, or a day's length was changed: still the same spring
            TaxRules.Book k = Second();
            YearRules.Now n = On(42);
            n.Day = 1;
            T.Eq(TaxRules.News.None, Look(k, n, 100), "began a day later");
            T.Eq(100, k.Left, "one bill");
            for (int len = 1; len <= 12; len++)
            {
                // a bill each spring but the first, whatever the season's length
                k = new TaxRules.Book();
                int bills = 0;
                for (int d = 1; d <= len * 40; d++) if (Look(k, On(d, len), 10) == TaxRules.News.Billed) { bills++; TaxRules.Pay(k, 99, out _); }
                T.Eq(9, bills, $"ten years of {len} day seasons");
            }
        }

        private static void Pack()
        {
            T.Eq(0, TaxRules.FromPack(100, 100, 500), "the chests have it");
            T.Eq(40, TaxRules.FromPack(100, 60, 500), "the rest");
            T.Eq(10, TaxRules.FromPack(100, 60, 10), "as far as it goes");
            T.Eq(0, TaxRules.FromPack(0, 0, 10), "nothing to pay");
        }

        private static void Text()
        {
            TaxRules.Book k = Second();
            TaxRules.Pay(k, 33, out _);
            k.Lived = 7; k.Debt = 5; k.Told = 44;
            T.Eq(k.Write(), TaxRules.Book.Read(k.Write()).Write(), "there and back");
            foreach (string bad in new[] { null, "", "2;1", "1;x;y;z;a;b;c;d;e;f" }) T.Eq(0, TaxRules.Book.Read(bad).Total, "nothing owed by a book that can't be read");
        }

        private static void OneCollector()
        {
            TaxRules.Book k = Second();
            T.False(k.Sent, "none yet");
            k.Sent = true;
            T.True(TaxRules.Book.Read(k.Write()).Sent, "remembered");
            TaxRules.Pay(k, k.Left, out _);
            T.True(k.Sent, "paying doesn't bring another");
            T.False(TaxRules.Book.Read("1;1;1;41;41;50;0;0;3;41").Sent, "a book from 1.10.0 had none");
            T.Eq(50, TaxRules.Book.Read("1;1;1;41;41;50;0;0;3;41").Left, "and is still read");
            k.Open = false;
            TaxRules.Begin(k, new YearRules.Now { Season = YearRules.Spring, Day = 1, World = 400, Lengths = new[] { 10, 10, 10, 10 } }, 60);
            T.False(k.Sent, "the next spring has its own");
        }

        public static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action a) => to.Add(new KeyValuePair<string, Action>(name, a));
            Add("tax: the amount", Amount);
            Add("tax: the first spring is free", FirstIsFree);
            Add("tax: paid in parts", PaidInParts);
            Add("tax: carried over", CarriedOver);
            Add("tax: one collector a spring", OneCollector);
            Add("tax: springs nobody saw", NobodyThere);
            Add("tax: may rise on the first day", RisesTheFirstDay);
            Add("tax: one bill a spring", SeasonsThatShift);
            Add("tax: from your own coins", Pack);
            Add("tax: kept as text", Text);
        }
    }
}
