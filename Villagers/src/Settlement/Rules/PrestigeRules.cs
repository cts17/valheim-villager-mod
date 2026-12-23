using System;

namespace Villagers
{
    /// <summary>
    /// The other way to raise a settlement: a companion's prestige instead of the checklist. Prestige I is enough for the
    /// first four tiers (up to Hamlet), and each prestige after it for one more, together with that tier's boss. No game in
    /// here, so the tests can run it. Tiers are 0 (Camp) to 6 (Town), as in Tiers.
    /// </summary>
    internal static class PrestigeRules
    {
        public const int First = 3; // the tier Prestige I reaches: Hamlet
        public const int Top = 6;

        /// <summary>The highest tier a companion of this prestige can raise a settlement to (0 = none past a Camp).</summary>
        public static int Reach(int prestige) => prestige <= 0 ? 0 : Math.Min(Top, First - 1 + prestige);

        /// <summary>The prestige needed to raise a settlement to this tier.</summary>
        public static int Needed(int tier) => Math.Max(1, tier - First + 1);

        /// <summary>Whether this tier's boss must be beaten too.</summary>
        public static bool BossToo(int tier) => tier > First;

        /// <summary>
        /// The settlement tier the next prestige needs. Prestige I asked for a Hamlet, which nobody going this way has
        /// before it: so never more than the prestige they have now can reach.
        /// </summary>
        public static int TierForNext(int prestige, int setting, bool on) => on ? Math.Min(setting, Reach(prestige)) : setting;
    }
}
