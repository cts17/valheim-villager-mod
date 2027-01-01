using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Where things from a drop-off chest go.</summary>
    internal static class DropOffRulesTests
    {
        private static void Order()
        {
            int labelled = DropOffRules.Rank(true, false, false, 0), holds = DropOffRules.Rank(false, true, false, 1),
                store = DropOffRules.Rank(false, false, true, 1), other = DropOffRules.Rank(false, false, false, 1),
                last = DropOffRules.Rank(false, false, true, 2);
            T.True(labelled < holds, "chosen for it before one that holds it");
            T.True(holds < store, "one that holds it before an empty one in the Storehouse");
            T.True(store < other, "the Storehouse before the rest");
            T.True(other < last, "a chest of one other thing last");
        }

        private static void Never()
        {
            T.Eq(DropOffRules.Nowhere, DropOffRules.Rank(false, true, true, -1), "chosen for other things, even with some of it inside");
        }

        private static void Words()
        {
            T.Eq("Sorting the drop-off", StatusWords.Short("emptying the drop-off chest"), "fetching");
            T.Eq("Putting away Wood", StatusWords.Short("putting away Wood"), "carrying");
            T.Eq("Storing goods", StatusWords.Short("putting away what a portal won't take"), "the other one is as it was");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("drop-off: which chest first", Order));
            to.Add(new KeyValuePair<string, Action>("drop-off: never where it doesn't belong", Never));
            to.Add(new KeyValuePair<string, Action>("drop-off: what the lists say", Words));
        }
    }
}
