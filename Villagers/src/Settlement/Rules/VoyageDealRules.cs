// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    /// <summary>One kind of goods a trader has agreed to buy: how many, and what all of them bring.</summary>
    internal sealed class DealLine
    {
        public string Item = "";
        public int Units;
        public float Coins;
    }

    /// <summary>What a fishing boat catches and a trade ship is paid, in sums. No game code here.</summary>
    internal static class VoyageDealRules
    {
        /// <summary>What the crew could catch in these days, if there's bait and room for it.</summary>
        public static int Fish(int aDay, int days, int fishers, float mead) =>
            (int)Math.Floor(Math.Max(0, aDay) * Math.Max(0, days) * Math.Max(0, fishers) * mead + 0.001f);

        /// <summary>Seconds a trade ship lies there: some to trade, and the walk from the shore and back.</summary>
        public static float Lie(float shore) => CargoRules.LieSeconds + 2f * Math.Max(0f, shore) / TripPlanRules.CartSpeed;

        /// <summary>"Amber:12:60,Ruby:3:60", and back.</summary>
        public static string Pack(IEnumerable<DealLine> deal) =>
            string.Join(",", deal.Where(d => d.Units > 0).Select(d => $"{d.Item}:{d.Units}:{d.Coins.ToString("0.###", CultureInfo.InvariantCulture)}"));

        public static List<DealLine> Parse(string text)
        {
            var l = new List<DealLine>();
            foreach (string part in (text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = part.Split(':');
                if (f.Length == 3 && int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0
                    && float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float c) && c >= 0f && c < 1e7f)
                    l.Add(new DealLine { Item = f[0], Units = n, Coins = c });
            }
            return l;
        }

        /// <summary>What the trader pays for what's still aboard, in whole coins; sold says what changes hands.</summary>
        public static int Pay(List<DealLine> deal, Func<string, int> aboard, Dictionary<string, int> sold)
        {
            double coins = 0;
            foreach (DealLine d in deal)
            {
                int n = Math.Max(0, Math.Min(d.Units, aboard(d.Item)));
                if (n == 0) continue;
                sold.TryGetValue(d.Item, out int had);
                sold[d.Item] = had + n;
                coins += (double)d.Coins * n / d.Units;
            }
            return (int)Math.Floor(coins + 0.001);
        }
    }
}
