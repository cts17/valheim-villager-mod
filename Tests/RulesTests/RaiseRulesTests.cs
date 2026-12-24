using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Raising the fallen: where they stand up.</summary>
    internal static class RaiseRulesTests
    {
        private static void Place()
        {
            T.True(RaiseRules.Where(false, true, true) == RaiseRules.Stand.Follow, "with you");
            T.True(RaiseRules.Where(false, true, false) == RaiseRules.Stand.Wait, "your party is full: waits there");
            T.True(RaiseRules.Where(true, true, true) == RaiseRules.Stand.Work, "fell at home: back to work");
            T.True(RaiseRules.Where(true, false, true) == RaiseRules.Stand.Work, "whoever paid");
            T.True(RaiseRules.Where(false, false, true) == RaiseRules.Stand.AsUsual, "a friend paid, far from the owner: never left alone in the wild");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("raising: where they stand up", Place));
        }
    }
}
