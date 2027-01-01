using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>How an item is made: what goes in, for how many. Baked, cooked and milled things are one from one.</summary>
    internal sealed class Way
    {
        public readonly int Makes;
        public readonly Ingredient[] Needs;
        public Way(int makes, params Ingredient[] needs) { Makes = Math.Max(1, makes); Needs = needs; }
    }

    /// <summary>
    /// What ordered food takes, all the way down: a pie on the menu is an order for the raw pie, and for the flour in
    /// that too. No game is in here, so the tests can run it.
    /// </summary>
    internal static class OrderRules
    {
        /// <summary>
        /// How many of each item there should be for these orders: the orders' own amounts, plus what goes into whatever
        /// is still missing. How gives null for what villagers don't make (it's in there all the same). Max is the Stock tab's
        /// maximum (below 0: none); nothing is asked for past it, so what's never made has nothing made for it either.
        /// </summary>
        public static Dictionary<string, int> Need(IEnumerable<KeyValuePair<string, int>> orders, Func<string, int> held, Func<string, Way> how, Func<string, int> max)
        {
            var need = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var path = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(string item, int n)
            {
                if (n <= 0 || !path.Add(item)) return; // something made out of itself goes round once
                need.TryGetValue(item, out int before);
                int most = max(item);
                int after = most < 0 ? before + n : Math.Max(before, Math.Min(before + n, most));
                if (after > before)
                {
                    need[item] = after;
                    Way way = how(item);
                    if (way != null)
                    {
                        int has = held(item);
                        int batches = Batches(after - has, way.Makes) - Batches(before - has, way.Makes);
                        foreach (Ingredient i in way.Needs) Add(i.Item, i.Amount * batches);
                    }
                }
                path.Remove(item);
            }

            foreach (KeyValuePair<string, int> o in orders) Add(o.Key, o.Value);
            return need;
        }

        private static int Batches(int missing, int makes) => missing <= 0 ? 0 : (missing + makes - 1) / makes;
    }
}
