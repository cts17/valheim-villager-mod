using System;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// The spring tax: a settlement is billed on the first morning of spring for each worker and each building, at its tier's
    /// rate, and has all spring to pay. What's still owed when summer comes is added to the next bill. The first spring is
    /// free. No game in here, so the tests can run it.
    ///
    /// A spring nobody lived there in brings no bill and costs nothing, so nobody comes home to two taxes.
    /// </summary>
    internal static class TaxRules
    {
        private static readonly int[] s_rates = { 10, 15, 20, 25, 30, 35, 40 };

        /// <summary>Coins for each worker and building by tier, Camp first. One that's missing or can't be read keeps its default.</summary>
        public static int[] Rates(string text)
        {
            var rates = (int[])s_rates.Clone();
            string[] parts = (text ?? "").Split(',');
            for (int t = 0; t < rates.Length && t < parts.Length; t++)
                if (int.TryParse(parts[t].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) rates[t] = Math.Min(10000, Math.Max(0, n));
            return rates;
        }

        public static int Bill(int workers, int buildings, int rate) => (Math.Max(0, workers) + Math.Max(0, buildings)) * Math.Max(0, rate);

        /// <summary>What a settlement keeps, on its stone.</summary>
        public sealed class Book
        {
            /// <summary>It has seen a spring with the tax on: the next one is billed.</summary>
            public bool Met;
            /// <summary>A spring's bill is still open, and the world day that spring began.</summary>
            public bool Open;
            public int Spring = -1;
            /// <summary>The world day it was billed. The count may still rise that day: people load in, or come home.</summary>
            public int Billed = -1;
            /// <summary>For this spring, brought over from before, and paid so far.</summary>
            public int Tax, Debt, Paid;
            /// <summary>Looks this spring, one a minute, with one of its people in the world.</summary>
            public int Lived;
            /// <summary>The last day its people were reminded.</summary>
            public int Told = -1;
            /// <summary>This spring's collector was sent.</summary>
            public bool Sent;

            public int Total => Tax + Debt;
            public int Left => Math.Max(0, Total - Paid);
            /// <summary>There was something to pay this spring and it's all paid.</summary>
            public bool Settled => Open && Total > 0 && Left == 0;

            public string Write() => string.Join(";", new[] { 1, Met ? 1 : 0, Open ? 1 : 0, Spring, Billed, Tax, Debt, Paid, Lived, Told, Sent ? 1 : 0 }.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray());

            public static Book Read(string text)
            {
                var k = new Book();
                string[] f = (text ?? "").Split(';');
                if (f.Length < 10 || f[0] != "1") return k;
                int I(int i, int none) => int.TryParse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : none;
                k.Met = f[1] == "1";
                k.Open = f[2] == "1";
                k.Spring = I(3, -1);
                k.Billed = I(4, -1);
                k.Tax = Math.Max(0, I(5, 0));
                k.Debt = Math.Max(0, I(6, 0));
                k.Paid = Math.Max(0, I(7, 0));
                k.Lived = Math.Max(0, I(8, 0));
                k.Told = I(9, -1);
                k.Sent = f.Length > 10 && f[10] == "1"; // not there before 1.11.0
                return k;
            }
        }

        /// <summary>What a look at the calendar brought.</summary>
        public enum News { None, Free, Billed, Overdue }

        /// <summary>
        /// Closes a spring that's over. least: the looks it needs before not paying is held against anybody; from a spring
        /// nobody lived through, only what was owed from before is brought over.
        /// </summary>
        public static News Close(Book k, YearRules.Now now, int least)
        {
            // a season's days can shift by one or two when it waits for you to sleep, so it's another spring only a season later
            if (!k.Open || (now.Season == YearRules.Spring && now.Began - k.Spring <= now.LengthOf(YearRules.Spring))) return News.None;
            int owed = k.Left;
            bool lived = k.Lived >= least;
            k.Debt = lived ? owed : Math.Max(0, k.Debt - k.Paid);
            k.Open = false;
            k.Tax = k.Paid = k.Lived = 0;
            return owed > 0 && lived ? News.Overdue : News.None;
        }

        /// <summary>
        /// Bills a spring that has begun, once. bill: what it asks for as things stand. It may still rise that same day, while
        /// nothing is paid: people load in, or come home.
        /// </summary>
        public static News Begin(Book k, YearRules.Now now, int bill)
        {
            if (now.Season != YearRules.Spring) return News.None;
            if (k.Open)
            {
                if (k.Billed == now.World && k.Paid == 0) k.Tax = Math.Max(k.Tax, bill);
                return News.None;
            }
            k.Open = true;
            k.Sent = false;
            k.Spring = now.Began;
            k.Tax = k.Paid = k.Lived = 0;
            if (!k.Met) { k.Met = true; k.Billed = -1; return News.Free; }
            k.Billed = now.World;
            k.Tax = Math.Max(0, bill);
            return k.Total > 0 ? News.Billed : News.None;
        }

        /// <summary>Takes a payment. Returns what was taken; done: that settled the bill.</summary>
        public static int Pay(Book k, int coins, out bool done)
        {
            done = false;
            if (!k.Open || coins <= 0) return 0;
            int took = Math.Min(coins, k.Left);
            k.Paid += took;
            done = took > 0 && k.Left == 0;
            return took;
        }

        /// <summary>From your own coins, when the chests don't have it all.</summary>
        public static int FromPack(int left, int chests, int pack) => Math.Min(Math.Max(0, pack), Math.Max(0, left - Math.Max(0, chests)));
    }
}
