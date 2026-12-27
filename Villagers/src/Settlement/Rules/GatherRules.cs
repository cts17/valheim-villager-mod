using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>When gathering an item stops, and whether a tree, rock or animal is worth starting on. No game is in here, so the tests can run it.</summary>
    internal static class GatherRules
    {
        /// <summary>An item has chests labelled for it, and none of them has room. Without a labelled chest it's never full.</summary>
        public static bool Full(int labelled, int withRoom) => labelled > 0 && withRoom <= 0;

        /// <summary>Stone and the like, which comes along with better things.</summary>
        public static bool Filler(string prefab) => prefab == "Stone" || CampRules.Filler(prefab);

        /// <summary>
        /// What a source is worked for: of what it gives, what this job stores, and the stone that comes along with ore
        /// (filler) only when there's nothing else.
        /// </summary>
        public static List<string> WorkedFor(IEnumerable<string> gives, Func<string, bool> stored, Func<string, bool> filler)
        {
            var main = new List<string>();
            var rest = new List<string>();
            foreach (string item in gives)
            {
                if (!stored(item)) continue;
                List<string> to = filler(item) ? rest : main;
                if (!to.Contains(item)) to.Add(item);
            }
            return main.Count > 0 ? main : rest;
        }

        /// <summary>Nothing it's worked for is wanted: left alone. One that gives nothing known isn't.</summary>
        public static bool LeaveIt(ICollection<string> main, Func<string, bool> unwanted)
        {
            foreach (string item in main) if (!unwanted(item)) return false;
            return main.Count > 0;
        }

        /// <summary>The items there's a fair amount of (a fifth of the most there is of one), so a forest counts for its wood, not its seeds.</summary>
        public static List<string> Plenty(IDictionary<string, float> amounts)
        {
            float most = 0f;
            foreach (float n in amounts.Values) most = Math.Max(most, n);
            var list = new List<string>();
            foreach (KeyValuePair<string, float> kv in amounts) if (kv.Value > 0f && kv.Value >= most / 5f) list.Add(kv.Key);
            return list;
        }
    }
}
