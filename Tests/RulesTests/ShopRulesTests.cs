using System;
using System.Collections.Generic;
using Doing = Villagers.ShopRules.Doing;

namespace Villagers.Tests
{
    /// <summary>What a trader does between customers.</summary>
    internal static class ShopRulesTests
    {
        private static void Varied()
        {
            var rng = new Random(7);
            var seen = new HashSet<Doing>();
            Doing now = Doing.Wait;
            for (int i = 0; i < 300; i++)
            {
                Doing next = ShopRules.Next(now, true, true, true, rng);
                T.True(next != now, "never the same twice in a row");
                seen.Add(now = next);
            }
            T.Eq(4, seen.Count, "all of them come round");
        }

        private static void OnlyWhatsThere()
        {
            var rng = new Random(7);
            foreach (Doing last in Enum.GetValues(typeof(Doing)))
                for (int i = 0; i < 50; i++)
                {
                    T.Eq(Doing.Wait, ShopRules.Next(last, false, false, false, rng), "an empty shop");
                    T.True(ShopRules.Next(last, true, false, false, rng) <= Doing.Tidy, "no chests, no chair");
                    Doing d = ShopRules.Next(last, false, false, true, rng);
                    T.True(d == Doing.Wait || d == Doing.Accounts, "only a chair");
                }
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("shop: something else each time", Varied));
            to.Add(new KeyValuePair<string, Action>("shop: only what there are things for", OnlyWhatsThere));
        }
    }
}
