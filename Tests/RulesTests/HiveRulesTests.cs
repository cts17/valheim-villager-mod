using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>When a hive or nest is emptied.</summary>
    internal static class HiveRulesTests
    {
        private static void Ready()
        {
            T.False(HiveRules.Ready(0, 4), "empty");
            T.False(HiveRules.Ready(1, 4), "one of four can wait");
            T.True(HiveRules.Ready(2, 4), "half full");
            T.True(HiveRules.Ready(1, 1), "one that holds a single thing");
            T.False(HiveRules.Ready(0, 0), "holds nothing");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to) =>
            to.Add(new KeyValuePair<string, Action>("hives: when one is worth the walk", Ready));
    }
}
