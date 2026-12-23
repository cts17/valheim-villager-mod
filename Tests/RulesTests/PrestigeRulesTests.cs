using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Raising a settlement by a companion's prestige.</summary>
    internal static class PrestigeRulesTests
    {
        private static void Reaches()
        {
            int[] want = { 0, 3, 4, 5, 6, 6 }; // none: a Camp; I: Hamlet (tier 4 of 7) ... IV: Town (7 of 7)
            for (int n = 0; n < want.Length; n++) T.Eq(want[n], PrestigeRules.Reach(n), "prestige " + n);
        }

        private static void NeededMatchesReach()
        {
            for (int tier = 1; tier <= PrestigeRules.Top; tier++)
            {
                int n = PrestigeRules.Needed(tier);
                T.True(PrestigeRules.Reach(n) >= tier, $"prestige {n} reaches tier {tier}");
                if (n > 1) T.True(PrestigeRules.Reach(n - 1) < tier, $"prestige {n - 1} doesn't reach tier {tier}");
                T.Eq(tier >= 4, PrestigeRules.BossToo(tier), "boss for tier " + tier);
            }
        }

        private static void NoDeadEnd()
        {
            int[] setting = { 3, 4, 5, 6 }; // PrestigeTiers' default, 0-based
            int tier = 0;
            for (int n = 0; n < setting.Length; n++)
            {
                T.True(PrestigeRules.TierForNext(n, setting[n], true) <= tier, $"prestige {n + 1} can be taken at tier {tier}");
                tier = PrestigeRules.Reach(n + 1);
            }
            T.Eq(PrestigeRules.Top, tier, "ends as a Town");
            T.Eq(3, PrestigeRules.TierForNext(0, 3, false), "switched off: the setting as it is");
            T.Eq(1, PrestigeRules.TierForNext(3, 1, true), "a lower setting stays");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("prestige: how far each one raises a settlement", Reaches));
            to.Add(new KeyValuePair<string, Action>("prestige: what each tier needs", NeededMatchesReach));
            to.Add(new KeyValuePair<string, Action>("prestige: from Camp to Town with no checklist", NoDeadEnd));
        }
    }
}
