using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>How a trader's price falls as you sell.</summary>
    internal static class MarketRulesTests
    {
        private static double Fetch(int from, int count)
        {
            double sum = 0;
            for (int i = 0; i < count; i++) sum += MarketRules.Share(from + i, 100, 500);
            return sum;
        }

        private static void Grace()
        {
            T.Eq(1f, MarketRules.Share(0f, 100, 500), "the first");
            T.Eq(1f, MarketRules.Share(99f, 100, 500), "the hundredth");
            T.Eq(100.0, Fetch(0, 100), "a hundred at the full price");
            T.True(MarketRules.Share(101f, 100, 500) < 1f, "it falls after that");
        }

        private static void Falls()
        {
            T.Eq(0.5f, MarketRules.Share(300f, 100, 500), "half way down");
            T.True(MarketRules.Share(499f, 100, 500) > 0f, "the last one still pays");
            T.Eq(0f, MarketRules.Share(500f, 100, 500), "no more after the limit");
            T.Eq(0f, MarketRules.Share(600f, 100, 500), "nor past it");
        }

        private static void OddSettings()
        {
            T.Eq(0.5f, MarketRules.Share(250f, 0, 500), "no grace: it falls from the first");
            T.Eq(1f, MarketRules.Share(499f, 500, 500), "grace as long as the limit: never falls");
            T.Eq(0f, MarketRules.Share(500f, 900, 500), "a longer grace doesn't raise the limit");
        }

        private static void HowManyMore()
        {
            T.Eq(500, MarketRules.Room(0f, 500, 1), "none sold");
            T.Eq(300, MarketRules.Room(200f, 500, 1), "200 sold");
            T.Eq(350, MarketRules.Room(150f, 500, 1), "a day later");
            T.Eq(0, MarketRules.Room(500f, 500, 1), "had enough");
            T.Eq(0, MarketRules.Room(700f, 500, 1), "more than enough, after a lower setting");
            T.Eq(340, MarketRules.Room(155.5f, 500, 10), "bought ten at a time");
            // what the count says is what they really take
            foreach (float used in new[] { 0f, 0.4f, 150f, 499.5f, 500f })
            {
                int n = 0;
                while (MarketRules.Share(used + n, 100, 500) > 0f) n++;
                T.Eq(n, MarketRules.Room(used, 500, 1), "as many as they pay for, at " + used);
            }
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("trader: the first hundred sell at the full price", Grace));
            to.Add(new KeyValuePair<string, Action>("trader: then the price falls to nothing at the limit", Falls));
            to.Add(new KeyValuePair<string, Action>("trader: no grace, or more than the limit", OddSettings));
            to.Add(new KeyValuePair<string, Action>("trader: how many more they take", HowManyMore));
        }
    }
}
