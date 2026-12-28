using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Stacking your things into a companion's pack.</summary>
    internal static class PackRulesTests
    {
        private static void Takes()
        {
            T.Eq(30, PackRules.Takes(30, 100, 300f, 2f), "all of it");
            T.Eq(12, PackRules.Takes(30, 12, 300f, 2f), "as many as there's room for");
            T.Eq(5, PackRules.Takes(30, 100, 11f, 2f), "as many as they can carry");
            T.Eq(10, PackRules.Takes(30, 100, 1f, 0.1f), "exactly the weight that's left");
            T.Eq(0, PackRules.Takes(30, 100, -20f, 2f), "carrying too much already");
            T.Eq(0, PackRules.Takes(30, 0, 300f, 2f), "a full pack");
            T.Eq(30, PackRules.Takes(30, 100, -20f, 0f), "weighs nothing");
        }

        private static void Stacks()
        {
            T.True(PackRules.Stacks(50, false, false, true), "wood on wood");
            T.False(PackRules.Stacks(50, false, false, false), "they have none");
            T.False(PackRules.Stacks(1, false, false, true), "a second sword");
            T.False(PackRules.Stacks(100, false, true, true), "arrows you have ready");
            T.False(PackRules.Stacks(50, true, false, true), "a quest item");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("stacking: how many go in", Takes));
            to.Add(new KeyValuePair<string, Action>("stacking: what goes in", Stacks));
        }
    }
}
