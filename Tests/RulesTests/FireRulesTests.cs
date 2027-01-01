using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Food a cook has on the fire.</summary>
    internal static class FireRulesTests
    {
        private static void Gaps()
        {
            T.True(FireRules.Cooks(1f, 10) == 1f, "a second is a second");
            T.True(FireRules.Cooks(3600f, 10) == FireRules.GapCounts, "an hour away: a cook's food doesn't burn");
            T.True(FireRules.Cooks(3600f, 1000) == 3600f, "put on long before: whatever's on there is a player's");
        }

        private static void Stays()
        {
            T.True(FireRules.StaysFor(25f) > 25f, "until it's done, with time to take it off");
            T.True(FireRules.StaysFor(50f) < FireRules.Theirs, "but not for good");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("fire: a gap doesn't burn a cook's food", Gaps));
            to.Add(new KeyValuePair<string, Action>("fire: how long a cook stays by it", Stays));
        }
    }
}
