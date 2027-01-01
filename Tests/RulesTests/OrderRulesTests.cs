using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>What goes into ordered food, all the way down.</summary>
    internal static class OrderRulesTests
    {
        private static Way How(string item)
        {
            switch (item)
            {
                case "Bread": return new Way(1, new Ingredient("Dough", 1));
                case "Dough": return new Way(2, new Ingredient("Flour", 10));
                case "Flour": return new Way(1, new Ingredient("Barley", 1));
                case "FishBread": return new Way(1, new Ingredient("RawFishBread", 1));
                case "RawFishBread": return new Way(1, new Ingredient("Fish", 1), new Ingredient("Dough", 2));
                case "Stew": return new Way(1, new Ingredient("CookedDeer", 1), new Ingredient("Carrot", 1));
                case "CookedDeer": return new Way(1, new Ingredient("Deer", 1));
                case "Egg": return new Way(1, new Ingredient("Hen", 1));
                case "Hen": return new Way(1, new Ingredient("Egg", 1));
                default: return null;
            }
        }

        private static Dictionary<string, int> Need(string orders, string held = "", string max = "")
        {
            Dictionary<string, int> P(string s)
            {
                var d = new Dictionary<string, int>();
                foreach (string f in s.Split(',', StringSplitOptions.RemoveEmptyEntries)) d[f.Split(':')[0]] = int.Parse(f.Split(':')[1]);
                return d;
            }
            Dictionary<string, int> h = P(held), m = P(max);
            return OrderRules.Need(P(orders), i => h.TryGetValue(i, out int n) ? n : 0, How, i => m.TryGetValue(i, out int n) ? n : -1);
        }

        private static int Of(Dictionary<string, int> d, string item) => d.TryGetValue(item, out int n) ? n : 0;

        private static void Chain()
        {
            var d = Need("Bread:5");
            T.Eq(5, Of(d, "Dough"), "a dough for each bread");
            T.Eq(30, Of(d, "Flour"), "flour for three batches of two");
            T.Eq(30, Of(d, "Barley"), "barley for the mill");
        }

        private static void Held()
        {
            T.Eq(0, Of(Need("Bread:5", "Bread:5"), "Dough"), "enough bread: nothing goes into it");
            var d = Need("Bread:5", "Bread:1,Dough:3");
            T.Eq(4, Of(d, "Dough"), "dough for what's missing");
            T.Eq(10, Of(d, "Flour"), "flour for the one dough more");
        }

        private static void Shared()
        {
            var d = Need("Bread:3,FishBread:2");
            T.Eq(7, Of(d, "Dough"), "dough for both dishes");
            T.Eq(40, Of(d, "Flour"), "whole batches over both, not each");
            T.Eq(d["Flour"], Need("FishBread:2,Bread:3")["Flour"], "in either order");
        }

        private static void Cooked()
        {
            var d = Need("Stew:4,CookedDeer:10", "CookedDeer:10");
            T.Eq(14, Of(d, "CookedDeer"), "on top of what's ordered of it");
            T.Eq(4, Of(d, "Deer"), "raw meat for what's missing");
        }

        private static void Limits()
        {
            var d = Need("Bread:5", "", "Dough:0");
            T.Eq(0, Of(d, "Dough"), "never means never");
            T.Eq(0, Of(d, "Flour"), "and nothing for it");
            T.Eq(10, Of(Need("Bread:5", "", "Dough:2"), "Flour"), "a maximum holds");
            T.Eq(1, Of(Need("Egg:1"), "Hen"), "a ring of recipes ends");
        }

        public static void Register(List<KeyValuePair<string, Action>> t)
        {
            void Add(string n, Action a) => t.Add(new KeyValuePair<string, Action>("order rules: " + n, a));
            Add("down to the grain", Chain);
            Add("what's there counts", Held);
            Add("two dishes share", Shared);
            Add("cooked meat for a stew", Cooked);
            Add("maximums and rings", Limits);
        }
    }
}
