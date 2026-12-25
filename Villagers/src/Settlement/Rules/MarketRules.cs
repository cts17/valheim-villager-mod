namespace Villagers
{
    /// <summary>How a trader's price for one item falls as you sell. No game is in here, so the tests can run it.</summary>
    internal static class MarketRules
    {
        /// <summary>
        /// The share of the full price paid for the next one, with 'used' sold already (less what has recovered): all of it
        /// for the first 'grace', then steadily less, to nothing at 'limit'.
        /// </summary>
        public static float Share(float used, int grace, int limit)
        {
            if (used >= limit) return 0f;
            if (used <= grace) return 1f;
            return 1f - (used - grace) / (limit - grace); // here grace < used < limit
        }
    }
}
